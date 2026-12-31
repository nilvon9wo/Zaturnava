"""Whether the live server stays within its host's limits, from its own figures (api/status).

MonsterASP has no API for its Resource page (the user, 2026-12-31), so the server reports on its own process: when it
started, the CPU time it has used, and its memory now and at its peak. This reads them twice, a while apart, and
fails, writing why to --report, if:

- its memory, at its peak or now, comes near the host's limit (256 MB on the free plan);
- it used much CPU between the two readings, or on average since it started;
- it started again between them (a crash or a recycle);
- it cannot be reached.

Usage: server-monitor.py [--url https://zaturnava.runasp.net] [--gap 120] [--report monitor.md]
Exits 0 if all is well, 1 if a limit is near or broken, 2 if the server cannot be read.
"""

import argparse
import json
import sys
import time
import urllib.request
from datetime import datetime

MB = 1024 * 1024
# the host's limit, and how near it counts as too near
MEMORY_LIMIT = 256 * MB
MEMORY_WARN = 200 * MB
# a share of one processor: over the gap between readings (players may be on), and since the process started
CPU_WARN_NOW = 0.5
CPU_WARN_AVERAGE = 0.1
# an average over less than this says little (a start's own work is most of it)
AVERAGE_AFTER = 30 * 60


def read(url):
    request = urllib.request.Request(url + "/api/status", headers={"User-Agent": "zaturnava-monitor"})
    with urllib.request.urlopen(request, timeout=60) as response:
        return json.load(response)


def when(text):
    return datetime.fromisoformat(text.replace("Z", "+00:00"))


def judged(first, second):
    """What is wrong, if anything, and the figures, as lines for the report."""
    wrong = []
    for name, value in (("peak working set", second["peakWorkingSet"]), ("private bytes", second["privateBytes"])):
        if value >= MEMORY_WARN:
            wrong.append(f"{name} {value / MB:.0f} MB, near the {MEMORY_LIMIT / MB:.0f} MB limit")
    restarted = when(second["started"]) > when(first["started"])
    if restarted:
        wrong.append(f"the server started again between the readings, at {second['started']}")
    else:
        seconds = (when(second["at"]) - when(first["at"])).total_seconds()
        now = (second["cpuSeconds"] - first["cpuSeconds"]) / seconds if seconds > 0 else 0
        if now >= CPU_WARN_NOW:
            wrong.append(f"{now:.0%} of a processor over the {seconds:.0f} s between readings")
    uptime = (when(second["at"]) - when(second["started"])).total_seconds()
    average = second["cpuSeconds"] / uptime if uptime > 0 else 0
    if uptime >= AVERAGE_AFTER and average >= CPU_WARN_AVERAGE:
        wrong.append(f"{average:.0%} of a processor on average over {uptime / 3600:.1f} h since it started")
    figures = [
        "| Figure | Value |",
        "|---|---|",
        f"| Started | {second['started']} |",
        f"| Up | {uptime / 3600:.1f} h |",
        f"| CPU since start | {second['cpuSeconds']:.0f} s ({average:.1%} of a processor) |",
        f"| Working set | {second['workingSet'] / MB:.0f} MB |",
        f"| Peak working set | {second['peakWorkingSet'] / MB:.0f} MB |",
        f"| Private bytes | {second['privateBytes'] / MB:.0f} MB |",
        f"| Managed heap | {second['heapBytes'] / MB:.0f} MB |",
    ]
    return wrong, figures


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--url", default="https://zaturnava.runasp.net")
    parser.add_argument("--gap", type=int, default=120)
    parser.add_argument("--report", default=None)
    options = parser.parse_args()
    try:
        first = read(options.url)
        time.sleep(options.gap)
        second = read(options.url)
    except Exception as error:  # unreachable, refused, or not the status expected: each is worth an issue
        lines = [f"The server's status could not be read at {options.url}/api/status: {error}"]
        code = 2
    else:
        wrong, figures = judged(first, second)
        lines = ([f"- {each}" for each in wrong] or ["All within limits."]) + [""] + figures
        code = 1 if wrong else 0
    text = "\n".join(lines) + "\n"
    print(text)
    if options.report:
        with open(options.report, "w", encoding="utf-8") as report:
            report.write(text)
    return code


if __name__ == "__main__":
    sys.exit(main())
