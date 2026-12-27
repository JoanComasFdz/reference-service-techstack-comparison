"""Tests for check_service_readmes.py, and the check itself against this repository.

Run from the repository root: python3 -I -m unittest discover -s .github/scripts -p '*_test.py'
"""

import importlib.util
import os
import unittest

_SPEC = importlib.util.spec_from_file_location(
    "check_service_readmes", os.path.join(os.path.dirname(os.path.abspath(__file__)), "check_service_readmes.py")
)
checker = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(checker)


class ReadmeTests(unittest.TestCase):
    def test_a_readme_with_a_deviations_section_passes(self):
        readme = "# Go\n\nIntro.\n\n## Deviations\n\nNone.\n\n## Configuration\n"
        self.assertEqual([], checker.find_readme_problems("go", readme))

    def test_a_readme_without_a_deviations_section_is_listed(self):
        readme = "# Go\n\nIt follows the rules without deviation.\n\n## Configuration\n"
        problems = checker.find_readme_problems("go", readme)
        self.assertEqual(1, len(problems))
        self.assertIn("implementations/go/README.md", problems[0])

    def test_a_service_without_a_readme_is_listed(self):
        self.assertEqual(["implementations/go: no README.md"], checker.find_readme_problems("go", None))


class CountTests(unittest.TestCase):
    def test_a_count_that_matches_passes(self):
        readme = "written 2 times in 2 languages ... badge/implementations-2-informational"
        self.assertEqual([], checker.find_count_problems(["bun", "go"], readme))

    def test_a_count_that_is_behind_is_listed_twice(self):
        readme = "written 2 times ... badge/implementations-2-informational"
        self.assertEqual(2, len(checker.find_count_problems(["bun", "go", "rust"], readme)))


class RepositoryTests(unittest.TestCase):
    def test_every_service_readme_records_its_deviations_and_the_count_matches(self):
        self.assertEqual([], checker.find_problems(checker.ROOT))


if __name__ == "__main__":
    unittest.main()
