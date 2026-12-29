#!/usr/bin/env python3
"""
The test projects a change can affect, so that CI runs only those (the user, 2026-12-29: skip the games' tests for a
change to the bots, and the bots' for one to the games, "based on where the changes are and not just rely on
conventions in branch names or in tags").

Each file changed since BASE belongs to the project whose folder holds it. A test project is affected if it, or any
project it references, directly or not (ProjectReference, or a file it links in from another project's folder), has
changed. A file in no project's folder changes every test, unless it is one nothing builds or tests: Markdown, the
docs, the spreadsheets, the sample bots (built and checked apart). With no BASE, every test project is affected.

Writes a solution of the affected test projects to --out, for `dotnet test --solution` (built already, by the whole
solution's build), and prints their names. With GITHUB_OUTPUT set, also writes `count=N` there, so that CI may skip
its test steps when nothing is affected.

Usage: affected-tests.py [BASE] [--out artifacts/affected.slnx] [--solution Zaturnava.slnx]
    py -3 scripts/affected-tests.py origin/main
"""
import argparse
import os
import posixpath
import re
import subprocess
import sys
import xml.etree.ElementTree as ElementTree

# Files nothing builds or tests: a change to them alone runs no test.
UNTESTED = re.compile(r"(^docs/|^samples/|\.md$|\.xlsx$|^LICENSE$|^llms\.txt$|^\.github/ISSUE_TEMPLATE/)")
# A path a project file names in Include="..." with ".." in it: a project referenced, or a file linked in.
INCLUDED = re.compile(r'Include="([^"]*\.\.[^"]*)"')


def projects_of(solution: str) -> list:
    """The projects the solution lists, as paths from the repository's root, with forward slashes."""
    root = ElementTree.parse(solution).getroot()
    return sorted((element.get("Path") or "").replace("\\", "/") for element in root.iter("Project"))


def folder_of(project: str) -> str:
    return posixpath.dirname(project) + "/"


def owner_of(path: str, folders: dict):
    """The project whose folder holds the path, the deepest if several; none, if no project's does."""
    owners = [project for project, folder in folders.items() if path.startswith(folder)]
    return max(owners, key=len) if owners else None


def references_of(project: str, folders: dict) -> set:
    """The projects the project references, or links files in from."""
    with open(project, encoding="utf-8") as text:
        included = INCLUDED.findall(text.read())
    paths = (posixpath.normpath(posixpath.join(folder_of(project), each.replace("\\", "/"))) for each in included)
    return {owner for path in paths if (owner := owner_of(path, folders)) and owner != project}


def closure(project: str, references: dict) -> set:
    """The project and every project it depends on, directly or not."""
    seen, waiting = set(), [project]
    while waiting:
        each = waiting.pop()
        if each not in seen:
            seen.add(each)
            waiting.extend(references[each])
    return seen


def changed_since(base: str) -> list:
    out = subprocess.run(["git", "diff", "--name-only", f"{base}...HEAD"], check=True, capture_output=True, text=True)
    return [line for line in out.stdout.splitlines() if line]


def affected(projects: list, changed, folders: dict, references: dict) -> list:
    """The test projects the changed files (every one, if none are given) may affect."""
    tests = [project for project in projects if project.startswith("tests/")]
    if changed is None:
        return tests
    touched = set()
    for path in changed:
        owner = owner_of(path, folders)
        if owner:
            touched.add(owner)
        elif not UNTESTED.search(path):
            print(f"{path} is in no project: every test runs", file=sys.stderr)
            return tests
    return [test for test in tests if closure(test, references) & touched]


def main() -> int:
    parser = argparse.ArgumentParser(description="The test projects a change can affect.")
    parser.add_argument("base", nargs="?", help="what the change is measured from; none, every test")
    parser.add_argument("--out", default=os.path.join("artifacts", "affected.slnx"))
    parser.add_argument("--solution", default="Zaturnava.slnx")
    options = parser.parse_args()
    projects = projects_of(options.solution)
    folders = {project: folder_of(project) for project in projects}
    references = {project: references_of(project, folders) for project in projects}
    chosen = affected(projects, changed_since(options.base) if options.base else None, folders, references)
    os.makedirs(os.path.dirname(options.out) or ".", exist_ok=True)
    beside = os.path.dirname(options.out) or "."
    with open(options.out, "w", encoding="utf-8", newline="\n") as out:
        out.write("<Solution>\n")
        for project in chosen:
            path = os.path.relpath(project, beside).replace("\\", "/")
            out.write(f'  <Project Path="{path}" />\n')
        out.write("</Solution>\n")
    for project in chosen:
        print(posixpath.basename(folder_of(project).rstrip("/")))
    print(f"{len(chosen)} of {sum(p.startswith('tests/') for p in projects)} test projects affected", file=sys.stderr)
    if os.environ.get("GITHUB_OUTPUT"):
        with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
            output.write(f"count={len(chosen)}\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
