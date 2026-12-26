#!/usr/bin/env python3
"""
The lines and branches each test project's latest coverage report (artifacts/wsl/bin/<project>/debug/TestResults/
coverage.cobertura.*.xml, as scripts/wsl-test.sh writes them) leaves uncovered, to find what keeps a project below
its 100% threshold.

Usage: uncovered.py project name ...
    py -3 scripts/uncovered.py Zaturnava.Bots.Test
"""
import glob
import os
import sys
import xml.etree.ElementTree as ElementTree

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "artifacts", "wsl", "bin")


def latest_report(project: str):
    reports = glob.glob(os.path.join(ROOT, project, "*", "TestResults", "coverage.cobertura.*.xml"))
    return max(reports, key=os.path.getmtime) if reports else None


def main(projects: list) -> int:
    if not projects:
        print(__doc__)
        return 2
    for project in projects:
        report = latest_report(project)
        if report is None:
            print(f"== {project}: no coverage report")
            continue
        print(f"== {project} ({os.path.basename(report)})")
        seen = set()
        for class_ in ElementTree.parse(report).iter("class"):
            name = class_.get("filename")
            for line in class_.iter("line"):
                number = line.get("number")
                missed = line.get("hits") == "0"
                condition = line.get("condition-coverage", "")
                partial = line.get("branch") == "True" and not condition.startswith("100%")
                if (missed or partial) and (name, number) not in seen:
                    seen.add((name, number))
                    print(f"  {name}:{number} {'not run' if missed else 'branch ' + condition}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
