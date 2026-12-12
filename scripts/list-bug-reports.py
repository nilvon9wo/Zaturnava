"""Lists the live server's bug reports, newest first, one short block each.

Fetch them first:  curl -s https://zaturnava.runasp.net/api/bug-reports -o artifacts/bug-reports.json
Then:              py -3 scripts/list-bug-reports.py [how many, default 15] [file]
"""

import json
import sys

COUNT = int(sys.argv[1]) if len(sys.argv) > 1 else 15
PATH = sys.argv[2] if len(sys.argv) > 2 else "artifacts/bug-reports.json"
TIME_KEYS = ("at", "createdAt", "reportedAt", "created", "when")


def when(report: dict) -> str:
    return next((str(report[key]) for key in TIME_KEYS if key in report), "")


def main() -> None:
    with open(PATH, encoding="utf-8") as source:
        reports = json.load(source)
    if isinstance(reports, dict):
        reports = next((value for value in reports.values() if isinstance(value, list)), [])
    print(f"{len(reports)} reports; keys: {sorted(reports[0].keys()) if reports else []}")
    for report in sorted(reports, key=when, reverse=True)[:COUNT]:
        print("-" * 100)
        for key, value in report.items():
            text = value if isinstance(value, str) else json.dumps(value)
            print(f"{key}: {text[:600]}")


if __name__ == "__main__":
    main()
