"""Deletes local probes: files under a Probes folder of a test project, and nothing else.

A probe is a throwaway test, kept out of the repository, that a developer (or an AI agent) writes to look into a
report or a question, in a folder named Probes inside a test project (tests/**/Probes/, which .gitignore ignores).
This script deletes only such files, each named explicitly, and refuses anything else:

- the path must resolve, links followed, inside tests/ of this repository, with a folder named exactly Probes
  between tests/ and the file;
- it must be a regular file, not a folder nor a link;
- git must not track it.

Usage: py -3 scripts/delete-probe.py FILE [FILE ...]
Exit 0 if every file named was deleted, 1 if any was refused (those that pass are still deleted), 2 on bad usage.
"""

import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TESTS = ROOT / "tests"
FOLDER = "Probes"


def refusal(named: str) -> str | None:
    """Why the file named may not be deleted, or None if it may."""
    given = Path(named)
    path = given if given.is_absolute() else ROOT / given
    if path.is_symlink():
        return "is a link"
    resolved = path.resolve()
    try:
        inside = resolved.relative_to(TESTS)
    except ValueError:
        return "is not under tests/"
    if FOLDER not in inside.parts[:-1]:
        return f"is not in a {FOLDER} folder"
    if not resolved.is_file():
        return "is not a file"
    tracked = subprocess.run(
        ["git", "ls-files", "--error-unmatch", str(resolved)],
        cwd=ROOT,
        capture_output=True,
        check=False,
    )
    if tracked.returncode == 0:
        return "is tracked by git"
    return None


def main(names: list[str]) -> int:
    if not names:
        print(__doc__)
        return 2
    refused = False
    for named in names:
        why = refusal(named)
        if why is not None:
            print(f"refused: {named} {why}")
            refused = True
            continue
        path = Path(named) if Path(named).is_absolute() else ROOT / named
        os.remove(path.resolve())
        print(f"deleted: {named}")
    return 1 if refused else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
