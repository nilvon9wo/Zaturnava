"""Whether the published server stays within its host's limits under load (the user, 2026-12-31).

MonsterASP's free plan disabled the site on 2026-12-30 for CPU (a core around the clock) and memory (a 3.4 GB peak
against 256 MB). This starts the published server here, never the live one, and measures it from outside, by its
process, as the host does:

1. idle, before any game: the CPU it uses with no one playing must be all but none (a background job, such as the
   bots' rating was, shows here);
2. under load: bots play several games at once, as clients advance them, Chaturaji 2027 and the largest Grand Legions
   board among them; the memory it holds must stay under the host's limit throughout;
3. idle again, once the clients stop and the last bot's thinking is done: the CPU must fall back to all but none.

Usage: py -3 scripts/load-test.py PUBLISHED_FOLDER [--report FILE]
Exits 0 if every limit held, 1 if one did not (the report says which), 2 if the test itself could not run.
Needs psutil (pip install psutil).
"""

from __future__ import annotations

import argparse
import json
import os
import random
import socket
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.request
from pathlib import Path
from typing import Any

import psutil

MEMORY_LIMIT_MB = 256
IDLE_CPU_PERCENT = 5.0  # of one core, averaged over an idle stretch
IDLE_SECONDS = 60
LOAD_SECONDS = 600
SETTLE_SECONDS = 90  # a bot thinks for a minute at most, then the gate is free
CLIENTS = 6
SEED = 2026


def free_port() -> int:
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", 0))
        return probe.getsockname()[1]


class Server:
    def __init__(self, folder: Path) -> None:
        self.port = free_port()
        self.base = f"http://127.0.0.1:{self.port}/"
        dll = folder / "Net.NowhereAtAll.Zaturnava.Server.dll"
        if not dll.exists():
            dll = next(folder.glob("*Zaturnava.Server.dll"))
        env = dict(os.environ)
        env.update({
            "ASPNETCORE_URLS": self.base.rstrip("/"),
            "ASPNETCORE_ENVIRONMENT": "Production",
            "AllowedHosts": "*",
            # the clients here are one address: the limits are the host's, not a player's
            "Limits__RequestsPerMinute": "1000000",
            "Limits__GamesPerHour": "100000",
        })
        self.log = open(folder.parent / "load-test-server.log", "w", encoding="utf-8")
        self.process = subprocess.Popen(
            ["dotnet", str(dll)], cwd=folder, env=env, stdout=self.log, stderr=subprocess.STDOUT
        )
        self.watched = psutil.Process(self.process.pid)

    def wait_until_up(self, seconds: float = 120) -> None:
        deadline = time.monotonic() + seconds
        while time.monotonic() < deadline:
            if self.process.poll() is not None:
                raise RuntimeError(f"the server stopped at start, exit code {self.process.returncode}")
            try:
                request("GET", self.base + "api/catalog")
                return
            except (urllib.error.URLError, ConnectionError, TimeoutError):
                time.sleep(1)
        raise RuntimeError("the server did not answer within two minutes")

    def stop(self) -> None:
        self.process.terminate()
        try:
            self.process.wait(30)
        except subprocess.TimeoutExpired:
            self.process.kill()
        self.log.close()


def request(method: str, url: str, body: object | None = None, timeout: float = 180) -> Any:
    data = None if body is None else json.dumps(body).encode()
    headers = {"Content-Type": "application/json"} if data is not None else {}
    with urllib.request.urlopen(urllib.request.Request(url, data, headers, method=method), timeout=timeout) as answer:
        text = answer.read()
    return json.loads(text) if text else None


class Meter(threading.Thread):
    """The server's memory and CPU, sampled each second, by phase."""

    def __init__(self, server: Server) -> None:
        super().__init__(daemon=True)
        self.server = server
        self.phase = "start"
        self.samples: list[tuple[str, float, float]] = []  # phase, MB held, % of one core
        self.halted = threading.Event()

    def run(self) -> None:
        process = self.server.watched
        process.cpu_percent(None)
        while not self.halted.wait(1):
            try:
                held = process.memory_info().rss / 2**20
                cpu = process.cpu_percent(None)
            except psutil.Error:
                return
            self.samples.append((self.phase, held, cpu))

    def of(self, phase: str) -> list[tuple[str, float, float]]:
        return [sample for sample in self.samples if sample[0] == phase]


def bots_of(catalog: dict) -> list[str]:
    return [bot["id"] for bot in catalog["bots"] if not bot.get("usesAi") and not bot.get("isPaid")]


def rulesets_of(catalog: dict) -> list[dict]:
    # Chaturaji 2027 and every size of Grand Legions, the largest board, the dearest to think on, among them
    return [
        ruleset for ruleset in catalog["rulesets"]
        if ruleset["id"] == "chaturaji-2027" or ruleset.get("game") == "grand-legions"
    ]


def play(server: Server, rulesets: list[dict], bots: list[str], seed: int, stop: threading.Event,
         tally: dict, lock: threading.Lock) -> None:
    rng = random.Random(seed)
    while not stop.is_set():
        ruleset = rulesets[rng.randrange(len(rulesets))]
        seated = [rng.choice(bots) for _ in range(ruleset["seatCount"])]
        try:
            created = request("POST", server.base + "api/games", {"rulesetId": ruleset["id"], "bots": seated})
            game = created["gameId"]
            with lock:
                tally["games"] += 1
            while not stop.is_set():
                view = request("GET", server.base + f"api/games/{game}")
                if view.get("outcome") or view.get("decidingSeat") is None:
                    break
                request("POST", server.base + f"api/games/{game}/advance", {"version": view["version"]})
                with lock:
                    tally["decisions"] += 1
        except (urllib.error.URLError, ConnectionError, TimeoutError, KeyError) as error:
            with lock:
                tally["errors"] += 1
                tally["last error"] = repr(error)
            time.sleep(1)


def summary(meter: Meter, phase: str) -> dict:
    samples = meter.of(phase)
    if not samples:
        return {"samples": 0}
    return {
        "samples": len(samples),
        "peak MB": round(max(held for _, held, _ in samples), 1),
        "mean CPU %": round(sum(cpu for _, _, cpu in samples) / len(samples), 1),
        "peak CPU %": round(max(cpu for _, _, cpu in samples), 1),
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("published", type=Path)
    parser.add_argument("--report", type=Path, default=Path("artifacts/load-test.md"))
    parser.add_argument("--load-seconds", type=int, default=LOAD_SECONDS)
    arguments = parser.parse_args()

    server = Server(arguments.published.resolve())
    try:
        server.wait_until_up()
        catalog = request("GET", server.base + "api/catalog")
        bots = bots_of(catalog)
        rulesets = rulesets_of(catalog)
        if not bots or not rulesets:
            print("no bots or rulesets in the catalog", file=sys.stderr)
            return 2

        meter = Meter(server)
        meter.start()
        meter.phase = "idle"
        time.sleep(IDLE_SECONDS)

        meter.phase = "load"
        stop = threading.Event()
        lock = threading.Lock()
        tally: dict = {"games": 0, "decisions": 0, "errors": 0}
        clients = [
            threading.Thread(target=play, args=(server, rulesets, bots, SEED + each, stop, tally, lock), daemon=True)
            for each in range(CLIENTS)
        ]
        for client in clients:
            client.start()
        time.sleep(arguments.load_seconds)
        stop.set()

        meter.phase = "settling"
        time.sleep(SETTLE_SECONDS)
        meter.phase = "idle after"
        time.sleep(IDLE_SECONDS)
        meter.halted.set()
        meter.join(5)
        alive = server.process.poll() is None
    finally:
        server.stop()

    phases = {phase: summary(meter, phase) for phase in ("idle", "load", "settling", "idle after")}
    peak = max((held for _, held, _ in meter.samples), default=0)
    failures = []
    if not alive:
        failures.append("the server stopped during the test")
    if peak > MEMORY_LIMIT_MB:
        failures.append(f"memory peaked at {peak:.0f} MB, over the host's {MEMORY_LIMIT_MB} MB")
    for phase in ("idle", "idle after"):
        mean = phases[phase].get("mean CPU %", 0)
        if mean > IDLE_CPU_PERCENT:
            failures.append(f"{phase}, the server used {mean}% of a core, over {IDLE_CPU_PERCENT}%")
    if tally["decisions"] == 0:
        failures.append("no bot decided anything: the load never ran")

    lines = [
        "# Load test",
        "",
        f"Clients: {CLIENTS}, for {arguments.load_seconds} s; rulesets: "
        + ", ".join(ruleset["id"] for ruleset in rulesets) + f"; {len(bots)} bots.",
        f"Games begun: {tally['games']}, bot decisions: {tally['decisions']}, client errors: {tally['errors']}"
        + (f" (last: {tally['last error']})" if tally.get("last error") else ""),
        "",
        "| Phase | Seconds | Peak MB | Mean CPU % of a core | Peak CPU % |",
        "|---|---|---|---|---|",
    ]
    for phase, figures in phases.items():
        lines.append(
            f"| {phase} | {figures.get('samples', 0)} | {figures.get('peak MB', '-')} | "
            f"{figures.get('mean CPU %', '-')} | {figures.get('peak CPU %', '-')} |"
        )
    lines += ["", f"Limits: memory {MEMORY_LIMIT_MB} MB throughout; idle CPU {IDLE_CPU_PERCENT}% of a core.", ""]
    lines += ["**Failed:**", *[f"- {failure}" for failure in failures]] if failures else ["**Every limit held.**"]
    arguments.report.parent.mkdir(parents=True, exist_ok=True)
    arguments.report.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines))
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
