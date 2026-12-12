"""Lists the repository's open GitHub issues (not pull requests), one line each.

Fetch them first:
  curl -s "https://api.github.com/repos/nilvon9wo/Zaturnava/issues?state=open&per_page=100" -o artifacts/issues.json
Then:  py -3 scripts/list-issues.py [file]
"""

import json
import re
import sys

PATH = sys.argv[1] if len(sys.argv) > 1 else "artifacts/issues.json"
REPORT = re.compile(r"Report \| `([0-9a-f]{8})")


def read(path: str) -> str:
    with open(path, encoding="utf-8") as source:
        return source.read()


def main() -> None:
    with open(PATH, encoding="utf-8") as source:
        issues = [each for each in json.load(source) if "pull_request" not in each]
    done, backlog = read("docs/done.md"), read("docs/backlog.md")
    print(f"{len(issues)} open issues; where each report is mentioned (done.md, backlog.md)")
    for issue in issues:
        body = issue.get("body") or ""
        found = REPORT.search(body)
        report = found.group(1) if found else "--------"
        where = ("done " if report in done else "     ") + ("backlog" if report in backlog else "")
        title = issue["title"].removeprefix("Bug report: ")[:70]
        print(f"#{issue['number']} {report} {where:12} {title}")


if __name__ == "__main__":
    main()
