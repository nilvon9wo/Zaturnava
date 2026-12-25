#!/usr/bin/env python3
"""Rounds of tuning Sage's weights at --ruleset (default chaturaji-2027), kept in --folder (default
artifacts/background/sage/RULESET; git-ignored). Sage's weights are what Sage, Tactician, Metis, every family bot,
and Athena and Pythia wherever they have no network, play by (the user, 2026-12-25: "there is still an important gap
for training the other AI").

Each round:
1. tunes: the BotRunner's --train, from the weights shipped for the ruleset, --rounds passes over every weight, each
   nudge tried over --games games a side (Training: kept only if it wins clearly), written to tuned-N.json;
2. weighs: Sage by the tuned weights plays Sage by the shipped ones, --weigh-games games a side (the BotRunner's
   --weigh), written to weighed-N.json;
3. tells how they did, as a line of rounds.jsonl;
4. with --ship, weights that win clearly (more than they lose by twice the square root of the games won or lost, as
   Training keeps a nudge) are shipped into src/Bots/Zaturnava.Bots/Weights/RULESET.json, for the next build and
   commit, and the background run told to rebuild its runner (artifacts/background/rebuild), so that its tournament
   rates every bot by them (the user, 2026-12-25: tuned weights "that are self shipping").

Usage: sage-rounds.py RUNNER [--ruleset chaturaji-2027] [--rounds 1] [--games 20] [--weigh-games 200]
                             [--max-steps 2000] [--folder artifacts/background/sage/RULESET] [--ship]
"""

import argparse
import glob
import json
import math
import os
import shutil
import subprocess
import sys

WEIGHTS = os.path.join("src", "Bots", "Zaturnava.Bots", "Weights")
# Left for the background run, once weights are shipped: it rebuilds its bot runner before its next step.
REBUILD = os.path.join("artifacts", "background", "rebuild")
# How many times the square root of the games won or lost the tuned weights must win by (as Training keeps a nudge).
SPREADS = 2


def rounds_done(folder):
    """How many rounds the folder holds the record of."""
    path = os.path.join(folder, "rounds.jsonl")
    if not os.path.exists(path):
        return 0
    with open(path, encoding="utf-8") as lines:
        return sum(1 for line in lines if line.strip())


def written(runner, arguments, out):
    """Runs the runner with the arguments, its output written aside, then put in place whole, so that a run stopped
    as it writes leaves no half a file."""
    writing = out + ".part"
    subprocess.run([*runner, *arguments, "--out", writing], check=True)
    os.replace(writing, out)
    return out


def is_clear(won, lost):
    """Whether so many games won and lost are a clear win."""
    return won - lost > SPREADS * math.sqrt(won + lost)


def ship(tuned, ruleset):
    """The tuned weights, put where the next build reads them; the background run asked to rebuild its runner."""
    shutil.copyfile(tuned, os.path.join(WEIGHTS, ruleset + ".json"))
    if os.path.isdir(os.path.dirname(REBUILD)):
        open(REBUILD, "w", encoding="utf-8").close()


def main():
    parser = argparse.ArgumentParser(description="Rounds of tuning Sage's weights, weighed against those shipped.")
    parser.add_argument("runner")
    parser.add_argument("--ruleset", default="chaturaji-2027")
    parser.add_argument("--rounds", type=int, default=1, help="passes over every weight, each round")
    parser.add_argument("--games", type=int, default=20, help="games a side for each nudge")
    parser.add_argument("--weigh-games", type=int, default=200, help="games a side, the tuned against the shipped")
    parser.add_argument("--max-steps", type=int, default=2000)
    parser.add_argument("--folder")
    parser.add_argument("--ship", action="store_true", help="ship tuned weights that win clearly")
    options = parser.parse_args()
    folder = options.folder or os.path.join("artifacts", "background", "sage", options.ruleset)
    os.makedirs(folder, exist_ok=True)
    runner = [options.runner, "--ruleset", options.ruleset, "--max-steps", str(options.max_steps)]
    number = rounds_done(folder) + 1
    print(f"round {number}: Sage's weights tuned ({options.rounds} passes, {options.games} games a nudge)", flush=True)
    tuned = written(runner, ["--train", str(options.rounds), "--games", str(options.games)],
                    os.path.join(folder, f"tuned-{number}.json"))
    print(f"round {number}: the tuned weights play the shipped ones, {options.weigh_games} games a side", flush=True)
    weighed = written(runner, ["--weigh", tuned, "--games", str(options.weigh_games)],
                      os.path.join(folder, f"weighed-{number}.json"))
    with open(weighed, encoding="utf-8") as result:
        outcome = json.load(result)
    won, lost = outcome["won"], outcome["lost"]
    clear = is_clear(won, lost)
    shipped = clear and options.ship
    if shipped:
        ship(tuned, options.ruleset)
    record = {"round": number, "won": won, "lost": lost, "games": 2 * options.weigh_games, "clear": clear,
              "shipped": shipped}
    with open(os.path.join(folder, "rounds.jsonl"), "a", encoding="utf-8", newline="\n") as log:
        log.write(json.dumps(record) + "\n")
    verdict = "shipped, for the next build" if shipped else "a clear win" if clear else "no clear win; kept aside"
    print(f"round {number}: won {won}, lost {lost}; {verdict}", flush=True)
    for leftover in glob.glob(os.path.join(folder, "*.part")):
        print(f"(a part left by a run stopped before: {leftover})", flush=True)


if __name__ == "__main__":
    sys.exit(main())
