"""Checks a performance tester report of a real reference service against what the service logged itself.

Usage: check_real_service_run.py <results folder> <service log> <service name>

The folder holds one report (test-report-*.json). Every reference service logs one "Saved instrument status" line per
row it stores: per event it answers and per write it confirms, in the warmup too. So the log must hold exactly the
warmup's events and writes, the event test's events, and the write test's successful writes, plus at most one per
worker (a write in flight when k6 stopped isn't counted by k6). Exits 1, naming each mismatch, when the report and the
log disagree.
"""

import glob
import json
import os
import sys

SAVED = "Saved instrument status"


def saved_rows(log_text):
    """The rows the service logged as stored."""
    return sum(1 for line in log_text.splitlines() if SAVED in line)


def mismatches(report, saved, service):
    """What doesn't add up between the report and the service's count of stored rows, empty when everything does."""
    found = []
    results = report["results"]
    workers = report["configuration"]["api_concurrent_workers"]
    events = report["configuration"]["num_events"]
    warmup = results["phase0_warmup"]
    read = results["phase3_api"]
    write = results["phase4_write_api"]

    name = report["monitored_process"]["name"]
    if name.lower() != service.lower():
        found.append(f"monitored process is {name}, not {service}")
    if warmup["mode"] != "fixed":
        found.append(f"warmup mode is {warmup['mode']}: the log can only be counted with a fixed warmup")
    if results["phase2_consume"]["events_stored"] != events:
        found.append(f"{results['phase2_consume']['events_stored']} events stored, not the {events} published")
    for phase, api in (("read", read), ("write", write)):
        if api["total_requests"] <= 0:
            found.append(f"the {phase} API test made no requests")
        if api["error_count"] != 0:
            found.append(f"the {phase} API test had {api['error_count']} failed requests")
        if api.get("was_aborted"):
            found.append(f"the {phase} API test was aborted: {api.get('abort_reason')}")
        if not api.get("cpu_seconds"):
            found.append(f"the {phase} API test recorded no CPU time")
    rows = write.get("rows_stored")
    if rows is None or not write["success_count"] <= rows <= write["success_count"] + workers:
        found.append(f"{rows} rows stored by the write test, for {write['success_count']} successful writes")

    expected = warmup["events"] + warmup["write_api_calls"] + events + write["success_count"]
    if not expected <= saved <= expected + workers:
        found.append(
            f"the service logged {saved} stored rows; the report accounts for {expected} "
            f"({warmup['events']} warmup events + {warmup['write_api_calls']} warmup writes + {events} events "
            f"+ {write['success_count']} writes)"
        )
    return found


def main(argv):
    if len(argv) != 4:
        print(__doc__)
        return 2
    folder, log_path, service = argv[1:]
    reports = glob.glob(os.path.join(folder, "test-report-*.json"))
    if len(reports) != 1:
        print(f"Expected one report in {folder}, found {len(reports)}")
        return 1
    with open(reports[0], encoding="utf-8") as file:
        report = json.load(file)
    with open(log_path, encoding="utf-8") as file:
        saved = saved_rows(file.read())
    found = mismatches(report, saved, service)
    for mismatch in found:
        print(f"MISMATCH: {mismatch}")
    if found:
        return 1
    print(f"The report agrees with the service: {saved} stored rows logged, every one accounted for")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
