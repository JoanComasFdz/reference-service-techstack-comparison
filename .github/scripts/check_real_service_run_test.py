"""Tests for check_real_service_run.py.

Run from the repository root: python3 -I -m unittest discover -s .github/scripts -p '*_test.py'
"""

import copy
import importlib.util
import os
import unittest

_SPEC = importlib.util.spec_from_file_location(
    "check_real_service_run", os.path.join(os.path.dirname(os.path.abspath(__file__)), "check_real_service_run.py")
)
checker = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(checker)

SERVICE = "goReferenceService"


def api(requests, rows=None):
    results = {
        "total_requests": requests,
        "success_count": requests,
        "error_count": 0,
        "was_aborted": False,
        "cpu_seconds": 0.9,
    }
    if rows is not None:
        results["rows_stored"] = rows
    return results


# The shape of a real run's report (Go service, 22 Dec 2026), with only the fields the checker reads.
REPORT = {
    "monitored_process": {"name": SERVICE, "pid": 3033, "port": 8094},
    "configuration": {"num_events": 200, "api_concurrent_workers": 1},
    "results": {
        "phase0_warmup": {"mode": "fixed", "events": 200, "api_calls": 200, "write_api_calls": 200},
        "phase2_consume": {"events_stored": 200},
        "phase3_api": api(3352),
        "phase4_write_api": api(1536, rows=1536),
    },
}
# 200 warmup events + 200 warmup writes + 200 events + 1,536 writes.
SAVED = 2136


def changed(path, value):
    report = copy.deepcopy(REPORT)
    target = report
    for key in path[:-1]:
        target = target[key]
    target[path[-1]] = value
    return report


class SavedRowsTest(unittest.TestCase):
    def test_counts_only_the_lines_of_stored_rows(self):
        log = "\n".join(
            [
                "2026/12/22 22:07:36 Service is ready",
                "2026/12/22 22:07:37 Saved instrument status to database with ID: 1",
                "2026/12/22 22:07:37 Saved instrument status to database with ID: 2",
            ]
        )
        self.assertEqual(2, checker.saved_rows(log))


class MismatchesTest(unittest.TestCase):
    def test_a_run_that_adds_up_has_none(self):
        self.assertEqual([], checker.mismatches(REPORT, SAVED, SERVICE))

    def test_a_write_in_flight_when_k6_stopped_is_allowed(self):
        report = changed(("results", "phase4_write_api", "rows_stored"), 1537)
        self.assertEqual([], checker.mismatches(report, SAVED + 1, SERVICE))

    def test_more_rows_logged_than_the_report_counts(self):
        found = checker.mismatches(REPORT, SAVED + 2, SERVICE)
        self.assertEqual(1, len(found))
        self.assertIn("logged 2138 stored rows", found[0])

    def test_fewer_rows_logged_than_the_report_counts(self):
        found = checker.mismatches(REPORT, SAVED - 1, SERVICE)
        self.assertEqual(1, len(found))
        self.assertIn("accounts for 2136", found[0])

    def test_events_not_stored(self):
        report = changed(("results", "phase2_consume", "events_stored"), 199)
        self.assertIn("199 events stored, not the 200 published", checker.mismatches(report, SAVED, SERVICE))

    def test_failed_requests(self):
        report = changed(("results", "phase3_api", "error_count"), 3)
        self.assertIn("the read API test had 3 failed requests", checker.mismatches(report, SAVED, SERVICE))

    def test_another_process_measured(self):
        report = changed(("monitored_process", "name"), "dotnet")
        self.assertIn(f"monitored process is dotnet, not {SERVICE}", checker.mismatches(report, SAVED, SERVICE))

    def test_a_warmup_that_stopped_when_steady_cant_be_counted(self):
        report = changed(("results", "phase0_warmup", "mode"), "until-steady")
        found = checker.mismatches(report, SAVED, SERVICE)
        self.assertTrue(any("fixed warmup" in mismatch for mismatch in found))


if __name__ == "__main__":
    unittest.main()
