"""Tests for select-dotnet-projects.py against this repository's real projects.

Run from the repository root: python3 -I -m unittest discover -s .github/scripts -p '*_test.py'
"""

import importlib.util
import os
import subprocess
import tempfile
import unittest

_SPEC = importlib.util.spec_from_file_location(
    "select_dotnet_projects", os.path.join(os.path.dirname(os.path.abspath(__file__)), "select-dotnet-projects.py")
)
selector = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(selector)

SRC = selector.SRC


def project(name: str) -> str:
    return f"{SRC}/{name}/{name}.csproj"


class DecideTests(unittest.TestCase):
    def test_golden_report_selects_the_project_that_reads_it(self):
        mode, projects, _ = selector.decide(
            [f"{SRC}/PerformanceTester.Reporting.IntegrationTests/GoldenFiles/three-runs/"
             "test-report-20261217_090707-summary.md"]
        )

        self.assertEqual("partial", mode)
        self.assertIn(project("PerformanceTester.Reporting.IntegrationTests"), projects)

    def test_project_readme_selects_only_the_document_checks(self):
        mode, projects, _ = selector.decide([f"{SRC}/PerformanceTester.Reporting/README.md"])

        self.assertEqual(("partial", sorted(selector.ALWAYS_BUILT)), (mode, projects))

    def test_tester_document_outside_projects_selects_only_the_document_checks(self):
        mode, projects, _ = selector.decide([f"{selector.TESTER}/README.md"])

        self.assertEqual(("partial", sorted(selector.ALWAYS_BUILT)), (mode, projects))

    def test_source_file_selects_its_project_and_dependents(self):
        mode, projects, _ = selector.decide([f"{SRC}/PerformanceTester.Reporting/Files/ReportFiles.cs"])

        self.assertEqual("partial", mode)
        for name in ("PerformanceTester.Reporting", "PerformanceTester.Reporting.Tests",
                     "PerformanceTester.Cli", "PerformanceTester.Cli.E2E"):
            self.assertIn(project(name), projects)
        self.assertNotIn(project("PerformanceTester.DockerMonitoring"), projects)

    def test_file_moved_between_projects_selects_both_sides(self):
        mode, projects, _ = selector.decide([
            f"{SRC}/PerformanceTester.DockerMonitoring/Moved.cs",
            f"{SRC}/PerformanceTester.ProcessMonitoring/Moved.cs",
        ])

        self.assertEqual("partial", mode)
        self.assertIn(project("PerformanceTester.DockerMonitoring.Tests"), projects)
        self.assertIn(project("PerformanceTester.ProcessMonitoring.Tests"), projects)

    def test_shared_input_builds_everything(self):
        mode, _, _ = selector.decide([f"{selector.TESTER}/global.json"])

        self.assertEqual("full", mode)

    def test_analyzer_change_builds_everything(self):
        mode, _, _ = selector.decide([f"{SRC}/PerformanceTester.Analyzers/AnalyzerReleases.Unshipped.md"])

        self.assertEqual("full", mode)

    def test_tester_file_outside_any_project_builds_everything(self):
        mode, _, _ = selector.decide([f"{SRC}/Directory.Build.props"])

        self.assertEqual("full", mode)

    def test_other_implementations_skip(self):
        mode, _, _ = selector.decide(["implementations/dotnet9.events/Events.cs", "README.md"])

        self.assertEqual("skip", mode)


class SolutionTests(unittest.TestCase):
    def test_solution_holds_only_tester_projects(self):
        outside = [path for path in selector.solution_projects() if not path.startswith(f"{SRC}/")]

        self.assertEqual([], outside)


class GlobPatternTests(unittest.TestCase):
    def test_wildcards(self):
        pattern = selector.glob_pattern("a/GoldenFiles/**/*.md")

        self.assertTrue(pattern.match("a/GoldenFiles/x.md"))
        self.assertTrue(pattern.match("a/GoldenFiles/one/two/x.md"))
        self.assertFalse(pattern.match("a/GoldenFiles/x.md.bak"))
        self.assertFalse(pattern.match("a/Other/x.md"))


class ChangedFilesTests(unittest.TestCase):
    def test_moved_file_is_listed_at_both_paths(self):
        with tempfile.TemporaryDirectory() as repository:
            def git(*arguments):
                subprocess.run(["git", "-c", "user.name=t", "-c", "user.email=t@t", *arguments],
                               cwd=repository, check=True, capture_output=True)

            git("init", "-q")
            os.makedirs(os.path.join(repository, "a"))
            with open(os.path.join(repository, "a", "f.cs"), "w", encoding="utf-8") as file:
                file.write("class F { }\n" * 20)
            git("add", ".")
            git("commit", "-q", "-m", "base")
            git("checkout", "-q", "-b", "change")
            os.makedirs(os.path.join(repository, "b"))
            git("mv", "a/f.cs", "b/f.cs")
            git("commit", "-q", "-m", "move")

            changed = selector.changed_files("HEAD~1", "HEAD", repository)

        self.assertEqual(["a/f.cs", "b/f.cs"], changed)

    def test_unknown_base_returns_none(self):
        self.assertIsNone(selector.changed_files("0" * 40, "HEAD"))


if __name__ == "__main__":
    unittest.main()
