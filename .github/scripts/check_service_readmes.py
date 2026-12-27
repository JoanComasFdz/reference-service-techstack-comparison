"""Checks that every reference service's README records its deviations, and that the root README counts every service.

Run from the repository root: python3 -I .github/scripts/check_service_readmes.py
Exits 1 and lists the problems when there are any.
"""

import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
IMPLEMENTATIONS = os.path.join(ROOT, "implementations")


def list_services(implementations: str) -> list[str]:
    """The service folders: every folder under implementations/ but the shared event libraries (`*.events`)."""
    return sorted(
        name for name in os.listdir(implementations)
        if os.path.isdir(os.path.join(implementations, name)) and not name.endswith(".events")
    )


def find_readme_problems(service: str, readme: str | None) -> list[str]:
    """What is wrong with one service's README text (None when it has none)."""
    if readme is None:
        return [f"implementations/{service}: no README.md"]
    if not re.search(r"^## Deviations$", readme, re.MULTILINE):
        return [f"implementations/{service}/README.md: no '## Deviations' section (write None when there is none)"]
    return []


def find_count_problems(services: list[str], root_readme: str) -> list[str]:
    """Whether the root README's count of implementations (its intro and its badge) matches the service folders."""
    count = len(services)
    problems = []
    if f"written {count} times" not in root_readme:
        problems.append(f"README.md: the intro doesn't say the service is written {count} times")
    if f"implementations-{count}-" not in root_readme:
        problems.append(f"README.md: the badge doesn't show {count} implementations")
    return problems


def read(path: str) -> str | None:
    if not os.path.isfile(path):
        return None
    with open(path, encoding="utf-8") as file:
        return file.read()


def find_problems(root: str) -> list[str]:
    implementations = os.path.join(root, "implementations")
    services = list_services(implementations)
    problems = [
        problem
        for service in services
        for problem in find_readme_problems(service, read(os.path.join(implementations, service, "README.md")))
    ]
    root_readme = read(os.path.join(root, "README.md")) or ""
    return problems + find_count_problems(services, root_readme)


if __name__ == "__main__":
    found = find_problems(ROOT)
    for problem in found:
        print(problem, file=sys.stderr)
    sys.exit(1 if found else 0)
