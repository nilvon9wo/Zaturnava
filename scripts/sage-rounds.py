#!/usr/bin/env python3
"""Rounds of tuning Sage's weights at --ruleset (default chaturaji-2027), kept in --folder (default
artifacts/background/sage/RULESET; git-ignored). Sage's weights are what Sage, Tactician, Metis, every family bot,
and Athena and Pythia wherever they have no network, play by (the user, 2026-12-25: "there is still an important gap
for training the other AI").

Each round:
1. tunes: the BotRunner's --train, from the weights shipped for the ruleset, --rounds passes over every weight, each
   nudge tried over --games games a side (Training: kept only if it wins clearly), written to tuned-N.json; only
   --steps weights' nudges each run (default 1), the weights so far kept with the step next in resume.json, and the
   run ended there, for the next to go on from, so that the background run may play other work between steps (the
   user, 2026-12-29: training "hoarding all the background resources"; "save-and-yield after every step");
   the round goes on to be weighed once its last step is played;
2. weighs: Sage by the tuned weights plays Sage by the shipped ones, --weigh-games games a side (the BotRunner's
   --weigh), --weigh-batch games a side a run (default 10), each batch's result a line of weighed-N.jsonl as it
   ends, resume.json then saying it goes on weighing, so that the background run plays other work between batches;
3. tells how they did, as a line of rounds.jsonl;
4. with --ship, weights that win clearly (more than they lose by twice the square root of the games won or lost, as
   Training keeps a nudge) are shipped into src/Bots/Zaturnava.Bots/Weights/RULESET.json, for the next build and
   commit, and the background run told to rebuild its runner (artifacts/background/rebuild), so that its tournament
   rates every bot by them (the user, 2026-12-25: tuned weights "that are self shipping").

Usage: sage-rounds.py RUNNER [--ruleset chaturaji-2027] [--rounds 1] [--games 20] [--weigh-games 200]
                             [--max-steps 2000] [--folder artifacts/background/sage/RULESET] [--ship]
                             [--steps 1]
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
# How the runner's tuning paused tells the step to go on from (Training.NextStep).
NEXT_STEP = "paused; next step "
# Where a tuning paused is left to go on from, in the folder.
RESUME = "resume.json"


def rounds_done(folder):
    """How many rounds the folder holds the record of."""
    path = os.path.join(folder, "rounds.jsonl")
    if not os.path.exists(path):
        return 0
    with open(path, encoding="utf-8") as lines:
        return sum(1 for line in lines if line.strip())


def written(runner, arguments, out):
    """Runs the runner with the arguments, its output written aside, then put in place whole, so that a run stopped
    as it writes leaves no half a file. Returns the step a tuning paused said to go on from, if it did."""
    writing = out + ".part"
    next_step = None
    with subprocess.Popen([*runner, *arguments, "--out", writing], stderr=subprocess.PIPE, text=True) as running:
        for line in running.stderr or []:
            sys.stderr.write(line)
            sys.stderr.flush()
            if line.startswith(NEXT_STEP):
                next_step = int(line[len(NEXT_STEP):])
    if running.returncode != 0:
        raise subprocess.CalledProcessError(running.returncode, running.args)
    os.replace(writing, out)
    return next_step


def resumed(folder):
    """The tuning a run paused left to go on from: its weights' file and the step next, if one did."""
    path = os.path.join(folder, RESUME)
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as kept:
        return json.load(kept)


def keep_resume(folder, left):
    """What the next run goes on from, kept in the folder: a step of the tuning, or the weighing."""
    with open(os.path.join(folder, RESUME), "w", encoding="utf-8", newline="\n") as kept:
        json.dump(left, kept)


def weighed_so_far(batches):
    """The games the tuned weights won, lost and played in the batches weighed so far."""
    if not os.path.exists(batches):
        return 0, 0, 0
    with open(batches, encoding="utf-8") as lines:
        kept = [json.loads(line) for line in lines if line.strip()]
    return (sum(each["won"] for each in kept), sum(each["lost"] for each in kept),
            sum(each["games"] for each in kept))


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
    parser.add_argument("--steps", type=int, default=1, help="weights nudged this run; the next goes on from there")
    parser.add_argument("--weigh-batch", type=int, default=10,
                        help="games a side weighed this run, kept as they end; the next goes on from there")
    options = parser.parse_args()
    folder = options.folder or os.path.join("artifacts", "background", "sage", options.ruleset)
    os.makedirs(folder, exist_ok=True)
    runner = [options.runner, "--ruleset", options.ruleset, "--max-steps", str(options.max_steps)]
    number = rounds_done(folder) + 1
    tuned = os.path.join(folder, f"tuned-{number}.json")
    tuning = ["--train", str(options.rounds), "--games", str(options.games), "--steps", str(options.steps)]
    left = resumed(folder)
    # tuned before, by a run stopped as it weighed, or weighing in batches: weighed on, never tuned over (2026-12-30)
    is_tuned = os.path.exists(tuned) and (not left or "weighing" in left)
    if is_tuned:
        print(f"round {number}: Sage's weights tuned before; weighed on", flush=True)
    elif left:
        print(f"round {number}: Sage's weights tuned on, from step {left['step']}", flush=True)
        # the weights so far moved aside first, as the tuning writes over them
        going_on = os.path.join(folder, f"tuning-{number}.json")
        shutil.copyfile(left["from"], going_on)
        tuning += ["--tune-from", going_on, "--first-step", str(left["step"])]
    else:
        passes = f"{options.rounds} passes, {options.games} games a nudge"
        print(f"round {number}: Sage's weights tuned ({passes})", flush=True)
    next_step = None if is_tuned else written(runner, tuning, tuned)
    if next_step is not None:
        keep_resume(folder, {"from": tuned, "step": next_step})
        print(f"round {number}: paused; goes on from step {next_step} next time", flush=True)
        return 0
    # weighed a batch a run, each batch kept as a line once it ends, the run then ended for other work (the user,
    # 2026-12-30: five hours of weighing with nothing saved; "its increments are saved and it shares background
    # resources with the rest of the queue")
    batches = os.path.join(folder, f"weighed-{number}.jsonl")
    won, lost, played = weighed_so_far(batches)
    total = 2 * options.weigh_games
    if played < total:
        batch = min(options.weigh_batch, (total - played) // 2)
        print(f"round {number}: the tuned weights play the shipped ones, {batch} games a side "
              f"({played} of {total} played)", flush=True)
        weighing = os.path.join(folder, f"weighing-{number}.json")
        written(runner, ["--weigh", tuned, "--games", str(batch)], weighing)
        with open(weighing, encoding="utf-8") as result:
            outcome = json.load(result)
        with open(batches, "a", encoding="utf-8", newline="\n") as log:
            log.write(json.dumps({"won": outcome["won"], "lost": outcome["lost"], "games": 2 * batch}) + "\n")
        won, lost, played = won + outcome["won"], lost + outcome["lost"], played + 2 * batch
        if played < total:
            keep_resume(folder, {"weighing": number})
            print(f"round {number}: weighed {played} of {total} so far, won {won}, lost {lost}; goes on next time",
                  flush=True)
            return 0
    if left:
        os.remove(os.path.join(folder, RESUME))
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
