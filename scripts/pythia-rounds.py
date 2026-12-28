#!/usr/bin/env python3
"""Rounds of Pythia's self-play at --ruleset, for the network she and Athena both judge by (the user, 2026-12-26,
asked whether Pythia should be trained too: "Yes").

Pythia searches (Monte Carlo tree search) where Athena looks one move ahead, so the positions her games reach, and how
they end, are better play than Athena's own to learn from, as AlphaZero learns from its searches. Each round:
1. plays: Pythia, judging by the newest network Athena's rounds have learned (round-N.json in Athena's folder; the
   network shipped, if they have learned none), plays Sage --games games, her team moving first in half, in --jobs
   processes at once;
2. keeps the games in Athena's folder, as games-pythia-N.jsonl, so that Athena's next round learns from them too
   (athena-rounds.py learns from every games-*.jsonl there), and ships the network only past Athena's own bar;
3. tells how Pythia did: won, lost and drawn, and her share, a draw counting half, a line of --folder's rounds.jsonl.

Usage: pythia-rounds.py RUNNER [--rounds 1] [--games 20] [--max-steps 2000] [--jobs N]
                               [--ruleset chaturaji-2027] [--folder artifacts/background/pythia/RULESET]
                               [--athena ATHENAS-FOLDER]
"""

import argparse
import glob
import importlib
import json
import os
import re
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor, wait

rate_bots = importlib.import_module("rate-bots")
athena_rounds = importlib.import_module("athena-rounds")

HEARTBEAT = 30
SIDES = ((("pythia", "sage", "pythia", "sage"), (0, 2)), (("sage", "pythia", "sage", "pythia"), (1, 3)))


def newest_network(athena_folder):
    """The network of Athena's last round, or nothing, if she has learned none there yet."""
    rounds = [
        (int(match.group(1)), path)
        for path in glob.glob(os.path.join(athena_folder, "round-*.json"))
        if (match := re.fullmatch(r"round-(\d+)\.json", os.path.basename(path))) and os.path.getsize(path) > 0
    ]
    return max(rounds)[1] if rounds else None


def play(runner, network, seats, games, max_steps, out):
    """So many games of the seats' bots, Pythia judging by the network if one is given, written to the file."""
    subprocess.run(
        [*runner, *(["--network", network] if network else []), "--bots", ",".join(seats), "--games", str(games),
         "--max-steps", str(max_steps), "--out", out],
        check=True,
    )


def played(parts):
    """How many games the parts' files hold so far."""
    count = 0
    for _, _, path in parts:
        if os.path.exists(path):
            with open(path, encoding="utf-8") as lines:
                count += sum(1 for line in lines if line.strip())
    return count


def round_number(athena_folder):
    """The next round's number: one more than the Pythia games Athena's folder keeps."""
    return len(glob.glob(os.path.join(athena_folder, "games-pythia-*.jsonl"))) + 1


def main():
    parser = argparse.ArgumentParser(description="Rounds of Pythia's self-play, for Athena's network to learn from.")
    parser.add_argument("runner")
    parser.add_argument("--rounds", type=int, default=1)
    parser.add_argument("--games", type=int, default=20)
    parser.add_argument("--max-steps", type=int, default=2000)
    parser.add_argument("--jobs", type=int, default=os.cpu_count())
    parser.add_argument("--ruleset", default=athena_rounds.CHATURAJI)
    parser.add_argument("--folder")
    parser.add_argument("--athena", help="Athena's rounds' folder, for her networks and to keep the games in")
    options = parser.parse_args()
    options.folder = options.folder or os.path.join("artifacts", "background", "pythia", options.ruleset)
    os.makedirs(options.folder, exist_ok=True)
    athena_folder = options.athena or athena_rounds.folder_for(options.ruleset)
    os.makedirs(athena_folder, exist_ok=True)
    runner = [options.runner, "--ruleset", options.ruleset]
    # a network learned before the ruleset's pieces changed cannot be played by (2026-12-28: every Grand Legions
    # round of hers failed so): Athena's rounds set aside, to start afresh, and she plays by the network shipped
    athena_rounds.set_aside_if_stale(runner, athena_folder)
    for _ in range(options.rounds):
        number = round_number(athena_folder)
        network = newest_network(athena_folder)
        parts = []
        for side, (seats, _) in enumerate(SIDES):
            share, rest = divmod(options.games // len(SIDES), options.jobs)
            for job in range(options.jobs):
                games = share + (job < rest)
                if games:
                    parts.append((seats, games, os.path.join(options.folder, f"part-{number}-{side}-{job}.jsonl")))
        total = sum(games for _, games, _ in parts)
        print(f"round {number}: Pythia plays Sage {total} games by {network or 'the network shipped'}", flush=True)
        started = time.monotonic()
        with ThreadPoolExecutor(max(1, len(parts))) as pool:
            running = [pool.submit(play, runner, network, seats, games, options.max_steps, out)
                       for seats, games, out in parts]
            while running and not wait(running, timeout=HEARTBEAT).done == set(running):
                minutes = (time.monotonic() - started) / 60
                print(f"  ... {played(parts)} of {total} games played, {minutes:.0f} min so far", flush=True)
            for future in running:
                future.result()
        won = lost = drawn = 0
        kept = os.path.join(athena_folder, f"games-pythia-{number}.jsonl")
        # written aside, then put in place whole, so that Athena never learns from half a file
        with open(kept + ".part", "w", encoding="utf-8", newline="\n") as out:
            for seats, _, path in parts:
                pythia = SIDES[0][1] if seats == SIDES[0][0] else SIDES[1][1]
                with open(path, encoding="utf-8") as lines:
                    for line in lines:
                        if not line.strip():
                            continue
                        out.write(line if line.endswith("\n") else line + "\n")
                        mine, theirs = rate_bots.margin(json.loads(line), pythia)
                        won += mine > theirs
                        lost += mine < theirs
                        drawn += mine == theirs
                os.remove(path)
        os.replace(kept + ".part", kept)
        share = (won + drawn / 2) / max(1, won + lost + drawn)
        record = {"round": number, "network": network, "won": won, "lost": lost, "drawn": drawn,
                  "share": round(share, 4)}
        with open(os.path.join(options.folder, "rounds.jsonl"), "a", encoding="utf-8", newline="\n") as log:
            log.write(json.dumps(record) + "\n")
        print(f"round {number}: won {won}, lost {lost}, drawn {drawn}; share {share:.1%}; games kept in {kept}",
              flush=True)


if __name__ == "__main__":
    sys.exit(main())
