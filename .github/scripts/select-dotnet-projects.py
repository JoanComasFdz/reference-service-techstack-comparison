#!/usr/bin/env python3
"""Decides what the performance-tester-dotnet workflow builds and tests, from the files a change touches.

Reads changed paths (relative to the repository root, one per line) on stdin, or asks git for them with --diff, and prints:

    mode=skip      nothing the .NET build or the tester's documents read changed (folders this workflow doesn't build)
    mode=full      a shared input changed (workflow, global.json, .editorconfig, the solution, the analyzers) or a file it can't place
    mode=partial   only some projects changed; writes a solution filter with them, every project that depends on them,
                   and the checks that read the whole source tree (ALWAYS_BUILT). Only the tester's documents changed:
                   the filter holds ALWAYS_BUILT alone, whose tests check that every source file a document names exists.

When GITHUB_OUTPUT is set, writes `mode`, `solution` and `e2e` (whether PerformanceTester.Cli.E2E is built, so the
workflow runs its scenarios in a step of their own) there, and a summary to GITHUB_STEP_SUMMARY.
Exit code is 0 in all three modes; any doubt resolves to `full`.

A file inside a project's folder belongs to that project. A document there (a README, how-it-works.html) is only
documentation when no item in the project file names it: a golden `.md` copied to the test output is test input.

Usage: select-dotnet-projects.py --diff BASE HEAD  (git diff --no-renames BASE...HEAD; can't diff: builds everything)
       git diff --name-only --no-renames BASE...HEAD | select-dotnet-projects.py
       select-dotnet-projects.py --all      (build everything: manual runs, or no base to compare with)

Tests: python3 -I -m unittest discover -s .github/scripts -p '*_test.py'
"""

import json
import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ElementTree
from pathlib import PurePosixPath

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TESTER = "performance-tester-dotnet"
SRC = f"{TESTER}/src"
SOLUTION = f"{SRC}/PerformanceTester.sln"
FILTER = f"{SRC}/affected.slnf"

# Files whose change can affect every project.
SHARED_INPUTS = {
    ".github/workflows/performance-tester-dotnet.yml",
    ".github/scripts/select-dotnet-projects.py",
    f"{TESTER}/global.json",
    f"{TESTER}/.editorconfig",
    SOLUTION,
}

# Projects that src/Directory.Build.props loads into every project as analyzers. That reference isn't in any
# project file, so the dependency graph below can't see it: a change to them affects every project.
SHARED_PROJECT_FOLDERS = (f"{SRC}/PerformanceTester.Analyzers/",)

# Projects whose tests read every source file (where each test file sits, for example) instead of referencing the
# projects they check: no change reaches them through the dependency graph, so a partial build always includes them.
# They reference no project, so they add seconds.
ALWAYS_BUILT = {f"{SRC}/PerformanceTester.Architecture.Tests/PerformanceTester.Architecture.Tests.csproj"}

# The end-to-end scenarios measure CPU and throughput, so the workflow runs them alone, after the other tests.
E2E = f"{SRC}/PerformanceTester.Cli.E2E/PerformanceTester.Cli.E2E.csproj"

DOC_SUFFIXES = {".md", ".txt", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg"}
DOC_FILE_NAMES = {"how-it-works.html", "LICENSE"}
# Files under the tester that the build never reads.
IGNORED_UNDER_TESTER = {f"{SRC}/.gitignore"}
IGNORED_TESTER_FOLDERS = (f"{TESTER}/.serena/",)


def is_documentation(path: str) -> bool:
    pure = PurePosixPath(path)
    return pure.suffix.lower() in DOC_SUFFIXES or pure.name in DOC_FILE_NAMES or "docs" in pure.parts[:-1]


# Items that name packages, assemblies or properties, not files in the project's folder.
NOT_FILE_ITEMS = {"ProjectReference", "PackageReference", "InternalsVisibleTo", "Using", "CompilerVisibleProperty"}


def changed_files(base: str, head: str, repository: str = REPO_ROOT) -> list[str] | None:
    """Paths `head` changed since it left `base`, or None when git can't tell.

    --no-renames lists a moved file at both paths: with renames, `git mv a/f.cs b/f.cs` lists only b/f.cs, and the
    projects that depended on a/ would be skipped.
    """
    result = subprocess.run(
        ["git", "diff", "--name-only", "--no-renames", f"{base}...{head}"],
        cwd=repository, capture_output=True, text=True, check=False,
    )
    if result.returncode != 0:
        return None
    return sorted({line.strip() for line in result.stdout.splitlines() if line.strip()})


def solution_projects() -> list[str]:
    """Project paths listed in the solution, relative to the repository root, with forward slashes."""
    with open(os.path.join(REPO_ROOT, SOLUTION), encoding="utf-8-sig") as solution:
        text = solution.read()
    relative = re.findall(r'^Project\("[^"]+"\)\s*=\s*"[^"]+",\s*"([^"]+\.csproj)"', text, re.MULTILINE)
    return [normalize(os.path.join(SRC, path.replace("\\", "/"))) for path in relative]


def normalize(path: str) -> str:
    return os.path.relpath(os.path.normpath(os.path.join(REPO_ROOT, path)), REPO_ROOT).replace(os.sep, "/")


def project_references(project: str) -> list[str]:
    """ProjectReference targets of `project`, relative to the repository root."""
    tree = ElementTree.parse(os.path.join(REPO_ROOT, project))
    folder = os.path.dirname(project)
    return [
        normalize(os.path.join(folder, element.attrib["Include"].replace("\\", "/")))
        for element in tree.iter()
        if element.tag.endswith("ProjectReference") and "Include" in element.attrib
    ]


def item_patterns(project: str) -> list[re.Pattern[str]]:
    """The files the project's items name (Content, None, EmbeddedResource, AdditionalFiles...), as patterns over
    repository-relative paths. Values with MSBuild properties or items in them are left out."""
    tree = ElementTree.parse(os.path.join(REPO_ROOT, project))
    folder = os.path.dirname(project)
    patterns = []
    for element in tree.iter():
        if element.tag.rsplit("}", 1)[-1] in NOT_FILE_ITEMS:
            continue
        for attribute in ("Include", "Update"):
            for value in element.attrib.get(attribute, "").split(";"):
                value = value.strip().replace("\\", "/")
                if value and "$(" not in value and "@(" not in value and "%(" not in value:
                    patterns.append(glob_pattern(normalize(os.path.join(folder, value))))
    return patterns


def glob_pattern(glob: str) -> re.Pattern[str]:
    """An MSBuild glob (`**` any folders, `*` and `?` within one) as a regular expression."""
    parts = re.split(r"(\*\*/|\*\*|\*|\?)", glob)
    wildcards = {"**/": "(?:.*/)?", "**": ".*", "*": "[^/]*", "?": "[^/]"}
    return re.compile("".join(wildcards.get(part, re.escape(part)) for part in parts) + r"\Z")


def named_by_items(path: str, project: str) -> bool:
    return any(pattern.match(path) for pattern in item_patterns(project))


def dependency_graph(roots: list[str]) -> dict[str, list[str]]:
    """Every project reachable from `roots` (including projects outside the solution), with its references."""
    graph: dict[str, list[str]] = {}
    pending = list(roots)
    while pending:
        project = pending.pop()
        if project in graph:
            continue
        graph[project] = project_references(project)
        pending.extend(graph[project])
    return graph


def owning_project(path: str, projects: list[str]) -> str | None:
    """The project whose folder contains `path` (the deepest one), or None."""
    folders = sorted(((os.path.dirname(p) + "/", p) for p in projects), key=lambda item: -len(item[0]))
    return next((project for folder, project in folders if path.startswith(folder)), None)


def dependents_of(changed: set[str], graph: dict[str, list[str]]) -> set[str]:
    """`changed` plus every project that references one of them, directly or not."""
    referenced_by: dict[str, set[str]] = {project: set() for project in graph}
    for project, references in graph.items():
        for reference in references:
            referenced_by.setdefault(reference, set()).add(project)
    affected, pending = set(), list(changed)
    while pending:
        project = pending.pop()
        if project in affected:
            continue
        affected.add(project)
        pending.extend(referenced_by.get(project, ()))
    return affected


def decide(changed_paths: list[str]) -> tuple[str, list[str], list[str]]:
    """Returns (mode, projects to build, reasons)."""
    in_solution = solution_projects()
    graph = dependency_graph(in_solution)
    every_project = list(graph)

    changed_projects: set[str] = set()
    tester_documents: list[str] = []
    for path in changed_paths:
        if path in SHARED_INPUTS or path.startswith(SHARED_PROJECT_FOLDERS):
            return "full", in_solution, [f"shared input changed: {path}"]
        if path in IGNORED_UNDER_TESTER or path.startswith(IGNORED_TESTER_FOLDERS):
            continue
        project = owning_project(path, every_project)
        if is_documentation(path) and (project is None or not named_by_items(path, project)):
            if path.startswith(f"{TESTER}/"):
                tester_documents.append(path)
            continue
        if project is not None:
            changed_projects.add(project)
            continue
        if path.startswith(f"{TESTER}/"):
            return "full", in_solution, [f"file outside any project: {path}"]
        # Anything else (other implementations, scripts, devcontainer) isn't built by this workflow.

    if not changed_projects and tester_documents:
        return "partial", sorted(ALWAYS_BUILT), [f"only documents changed, checked by Architecture.Tests: {tester_documents[0]}"]
    if not changed_projects:
        return "skip", [], ["no build inputs changed"]

    affected = dependents_of(changed_projects, graph) | ALWAYS_BUILT
    to_build = sorted(project for project in affected if project in in_solution)
    reasons = [f"changed: {project}" for project in sorted(changed_projects)]
    return "partial", to_build, reasons


def write_filter(projects: list[str]) -> None:
    solution_folder = os.path.dirname(SOLUTION)
    content = {
        "solution": {
            "path": os.path.basename(SOLUTION),
            "projects": [os.path.relpath(p, solution_folder).replace("/", "\\") for p in projects],
        }
    }
    with open(os.path.join(REPO_ROOT, FILTER), "w", encoding="utf-8") as output:
        json.dump(content, output, indent=2)


def main() -> None:
    arguments = sys.argv[1:]
    if arguments[:1] == ["--diff"] and len(arguments) == 3:
        changed_paths = changed_files(arguments[1], arguments[2])
    elif "--all" in arguments:
        changed_paths = None
    else:
        changed_paths = sorted({line.strip() for line in sys.stdin if line.strip()})

    if changed_paths is None:
        reason = "asked to build everything" if "--all" in arguments else "git couldn't diff the change"
        mode, projects, reasons = "full", solution_projects(), [reason]
    else:
        mode, projects, reasons = decide(changed_paths)

    solution = ""
    if mode == "partial":
        write_filter(projects)
        solution = os.path.basename(FILTER)
    elif mode == "full":
        solution = os.path.basename(SOLUTION)

    names = [os.path.splitext(os.path.basename(p))[0] for p in projects]
    print(f"mode={mode}")
    for reason in reasons:
        print(f"  {reason}")
    for name in names:
        print(f"  build: {name}")

    if output := os.environ.get("GITHUB_OUTPUT"):
        with open(output, "a", encoding="utf-8") as file:
            file.write(f"mode={mode}\nsolution={solution}\ne2e={str(E2E in projects).lower()}\n")
    if summary := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(summary, "a", encoding="utf-8") as file:
            file.write(f"### What this run builds: `{mode}`\n\n")
            file.write("".join(f"- {reason}\n" for reason in reasons))
            if mode == "partial":
                file.write(f"\n{len(names)} of {len(solution_projects())} projects:\n\n")
                file.write("".join(f"- `{name}`\n" for name in names))


if __name__ == "__main__":
    main()
