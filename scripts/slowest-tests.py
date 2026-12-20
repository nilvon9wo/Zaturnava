#!/usr/bin/env python3
"""
The slowest tests of each test project's latest TRX report, as scripts/wsl-test.sh writes them
(artifacts/wsl/bin/<project>/debug/TestResults/*.trx), to find what makes the suite slow.

Usage: slowest-tests.py [how many, 25 if none] [project name ...]
    py -3 scripts/slowest-tests.py 40 Zaturnava.BotRunner.Test
"""
import glob
import os
import re
import sys
import xml.etree.ElementTree as ElementTree

NAMESPACE = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "artifacts", "wsl", "bin")


def seconds(duration: str) -> float:
    hours, minutes, rest = duration.split(":")
    return int(hours) * 3600 + int(minutes) * 60 + float(rest)


def latest_report(project: str):
    reports = glob.glob(os.path.join(ROOT, project, "*", "TestResults", "*.trx"))
    return max(reports, key=os.path.getmtime) if reports else None


def main(arguments: list) -> int:
    count = int(arguments[0]) if arguments and arguments[0].isdigit() else 25
    projects = [name for name in arguments if not name.isdigit()] or sorted(
        os.path.basename(path) for path in glob.glob(os.path.join(ROOT, "*.Test"))
    )
    for project in projects:
        report = latest_report(project)
        if report is None:
            continue
        results = ElementTree.parse(report).getroot().iter(NAMESPACE + "UnitTestResult")
        timed = sorted(
            ((seconds(result.get("duration", "0:0:0")), result.get("outcome"), result.get("testName"))
             for result in results),
            reverse=True,
        )
        total = sum(time for time, _, _ in timed)
        print(f"== {project}: {len(timed)} tests, {total:.0f} s in all ({os.path.basename(report)})")
        for time, outcome, name in timed[:count]:
            print(f"{time:8.1f} s  {outcome:8}  {re.sub(r'^Net.NowhereAtAll.Zaturnava.', '', name or '')}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
