#!/usr/bin/env python3
"""Rounds of Athena's learning at --ruleset (default chaturaji-2027), each one command's work, kept in --folder
(default artifacts/athena for Chaturaji 2027, else artifacts/athena-RULESET; git-ignored).

Each round:
1. learns: a network goes on from the last round's (round-N.json), or starts judging as Sage does, and learns
   from every game the rounds have played (games-*.jsonl) and any --seed files of games (each may be a pattern,
   such as artifacts/athena/games-*.jsonl, or a folder, for its games-*.jsonl, else all its .jsonl), by temporal differences (--lambda), in --epochs passes, through the
   BotRunner's --learn; a network started afresh sees the board as --view says: summed up, or square by square
   too (board);
2. measures: Athena, playing by the new network, plays Sage --games games with her team moving first
   (athena,sage,athena,sage) and as many with Sage's, in --jobs processes at once; those games are kept,
   for the rounds after it to learn from;
3. tells how she did: won, lost and drawn (a game that reached --max-steps going to the team with more
   points), and her share, a draw counting half. Each round is a line of rounds.jsonl; the network with the
   best share so far is copied to best.json. A share of at least 55% over 400 games is the bar for calling
   her stronger than Sage, or 50% at a ruleset with no network shipped yet, so that she plays it at all: a round of
   fewer games that meets it plays on to 400, to confirm it;
4. with --ship, a network that meets the bar, and beats the one these rounds last shipped (shipped.json), is
   shipped (scripts/ship-network.py) for the next build, and the background run told to rebuild its runner
   (artifacts/background/rebuild), so that its tournament rates her by it. A network shipped by hand, with no
   shipped.json here, is left for a person to replace.

Usage: athena-rounds.py RUNNER [--rounds 1] [--games 200] [--epochs 4] [--lambda 0.8] [--rate 0.1]
                               [--hidden 32] [--view summed|board] [--seed games.jsonl,more-*.jsonl]
                               [--seed-games N]
                               [--max-steps 2000] [--jobs N]
                               [--ruleset chaturaji-2027] [--folder artifacts/athena] [--ship]
"""

import argparse
import glob
import importlib
import json
import os
import shutil
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor, wait

rate_bots = importlib.import_module("rate-bots")
ship_network = importlib.import_module("ship-network")

BAR = 0.55
# The bar at a ruleset with no network shipped at all: holding even with Sage, so that Athena plays it and is rated
# there (the user, 2026-12-17, of Athena never offered at Grand Legions medium and large: "Why ... hasn't she been
# playing at those size?"); a network replacing one shipped still has to meet BAR.
FIRST_BAR = 0.5
# The games a share must hold to meet the bar: a round of fewer that meets it plays on to so many (confirming it).
BAR_GAMES = 400
# Left for the background run, once a network is shipped: it rebuilds its bot runner before its next step.
REBUILD = os.path.join("artifacts", "background", "rebuild")
HEARTBEAT = 30
SIDES = ((("athena", "sage", "athena", "sage"), (0, 2)), (("sage", "athena", "sage", "athena"), (1, 3)))
CHATURAJI = "chaturaji-2027"


def folder_for(ruleset):
    """Where a ruleset's rounds are kept unless --folder says: artifacts/athena for Chaturaji 2027, as ever."""
    return os.path.join("artifacts", "athena" if ruleset == CHATURAJI else f"athena-{ruleset}")


def rounds_done(folder):
    """How many rounds the folder holds the networks of: an empty file, left by a run stopped as it wrote
    (2026-11-20: round-5.json, which every night after failed to go on from), is no round's, and is learned again."""
    return len([path for path in glob.glob(os.path.join(folder, "round-*.json")) if os.path.getsize(path) > 0])


def newest_round(folder):
    """The network of the folder's last round, or nothing, if it holds none."""
    rounds = [
        (int(name[len("round-"):-len(".json")]), path)
        for path in glob.glob(os.path.join(folder, "round-*.json"))
        if (name := os.path.basename(path))[len("round-"):-len(".json")].isdigit() and os.path.getsize(path) > 0
    ]
    return max(rounds)[1] if rounds else None


def set_aside_if_stale(runner, folder):
    """Moves the folder's rounds (networks, best.json, rounds.jsonl and their games) into stale-TIME/, if the last
    round's network no longer fits the ruleset's positions (2026-12-28: Grand Legions' catalog grew after rounds
    there were learned, so every round after failed to go on from them, and Pythia's to play by them), so that the
    rounds start afresh; nothing is deleted. Tells whether it did."""
    newest = newest_round(folder)
    if newest is None:
        return False
    probe = os.path.join(folder, "fits.probe.jsonl")
    tried = subprocess.run(
        [*runner, "--network", newest, "--bots", "sage,sage,sage,sage", "--games", "1", "--max-steps", "1",
         "--out", probe],
        capture_output=True, text=True,
    )
    if os.path.exists(probe):
        os.replace(probe, probe + ".done")
    if tried.returncode == 0 or "holds no network judging" not in tried.stdout + tried.stderr:
        return False
    aside = os.path.join(folder, "stale-" + time.strftime("%Y%m%d-%H%M%S"))
    os.makedirs(aside)
    for pattern in ("round-*.json", "best.json", "rounds.jsonl", "games-*.jsonl"):
        for path in glob.glob(os.path.join(folder, pattern)):
            os.replace(path, os.path.join(aside, os.path.basename(path)))
    print(f"{newest} no longer fits the ruleset's positions: its rounds set aside in {aside}, to start afresh",
          flush=True)
    return True


def learn(runner, folder, number, options):
    """The round's network, learned from every game played so far, going on from the last round's."""
    games = sorted(glob.glob(os.path.join(folder, "games-*.jsonl")))
    seeds = [seed for seed in options.seed.split(",") if seed] if options.seed else []
    seeded = [path for seed in seeds for path in seed_files(seed)]
    games += [sampled(folder, seeded, options.seed_games)] if options.seed_games and seeded else seeded
    if not games:
        games = [os.path.join(folder, "games-0.jsonl")]
        open(games[0], "w", encoding="utf-8").close()
    network = os.path.join(folder, f"round-{number}.json")
    previous = os.path.join(folder, f"round-{number - 1}.json")
    start = (["--from", previous] if os.path.exists(previous)
             else ["--hidden", str(options.hidden), "--view", options.view])
    # written aside, then put in place whole, so that a run stopped as it writes leaves no half a network
    writing = network + ".part"
    subprocess.run(
        [*runner, "--learn", ",".join(games), *start, "--epochs", str(options.epochs),
         "--lambda", str(options.lambda_), "--rate", str(options.rate), "--out", writing],
        check=True,
    )
    os.replace(writing, network)
    return network


def sampled(folder, paths, count):
    """So many of the files' games, spread evenly over them all, written once to the folder's seed-COUNT.jsonl and
    learned from in place of them (2026-11-28: a tournament's 47,600 Grand Legions games, some 11 million positions
    encoded, more than the machine's memory). Drawn again once the files grow (a tournament played since), as
    seed-COUNT-of-LINES.jsonl."""
    lines = [line for path in paths for line in open(path, encoding="utf-8") if line.strip()]
    out = os.path.join(folder, f"seed-{count}-of-{len(lines)}.jsonl")
    if os.path.exists(out):
        return out
    step = max(1, len(lines) / count)
    with open(out, "w", encoding="utf-8", newline="\n") as written:
        written.writelines(lines[int(index * step)] for index in range(min(count, len(lines))))
    print(f"seeded with {min(count, len(lines))} of {len(lines)} games, in {out}", flush=True)
    return out


def seed_files(seed):
    """The files of games a --seed names: a folder's games-*.jsonl, or, if it has none, every .jsonl in it (a
    tournament's, named by its pairings); a pattern's matches; or the file itself. (A pattern given through
    `wsl -- bash` is expanded by the shell on the way, too long a command line for a tournament's 476 files.)"""
    if os.path.isdir(seed):
        return sorted(glob.glob(os.path.join(seed, "games-*.jsonl"))) or sorted(
            glob.glob(os.path.join(seed, "*.jsonl"))
        )
    # a pattern that matches nothing yet (a tournament not played) adds nothing; a plain name is taken as it is
    return sorted(glob.glob(seed)) or ([] if glob.has_magic(seed) else [seed])


def play(runner, network, seats, games, max_steps, out):
    """So many games of the seats' bots, Athena playing by the network, written to the file."""
    subprocess.run(
        [*runner, "--network", network, "--bots", ",".join(seats), "--games", str(games),
         "--max-steps", str(max_steps), "--out", out],
        check=True,
    )


def measure(runner, folder, number, network, options):
    """Athena's wins, losses and draws against Sage, each team moving first in half the games; the games kept."""
    parts = []
    for side, (seats, _) in enumerate(SIDES):
        share, rest = divmod(options.games, options.jobs)
        for job in range(options.jobs):
            games = share + (job < rest)
            if games:
                parts.append((seats, games, os.path.join(folder, f"part-{number}-{side}-{job}.jsonl")))
    total = sum(games for _, games, _ in parts)
    print(f"round {number}: Athena plays Sage {total} games, in {len(parts)} processes", flush=True)
    started = time.monotonic()
    with ThreadPoolExecutor(len(parts)) as pool:
        running = [pool.submit(play, runner, network, seats, games, options.max_steps, out)
                   for seats, games, out in parts]
        while not wait(running, timeout=HEARTBEAT).done == set(running):
            minutes = (time.monotonic() - started) / 60
            print(f"  ... {played(parts)} of {total} games played, {minutes:.0f} min so far", flush=True)
        for future in running:
            future.result()
    won = lost = drawn = 0
    with open(os.path.join(folder, f"games-{number}.jsonl"), "w", encoding="utf-8", newline="\n") as kept:
        for seats, _, path in parts:
            athena = SIDES[0][1] if seats == SIDES[0][0] else SIDES[1][1]
            with open(path, encoding="utf-8") as lines:
                for line in lines:
                    if not line.strip():
                        continue
                    kept.write(line if line.endswith("\n") else line + "\n")
                    mine, theirs = rate_bots.margin(json.loads(line), athena)
                    won += mine > theirs
                    lost += mine < theirs
                    drawn += mine == theirs
            os.remove(path)
    return won, lost, drawn


def played(parts):
    """How many games the parts' files hold so far."""
    count = 0
    for _, _, path in parts:
        if os.path.exists(path):
            with open(path, encoding="utf-8") as lines:
                count += sum(1 for line in lines if line.strip())
    return count


def bar_for(ruleset):
    """The share a network must hold to ship at the ruleset: FIRST_BAR if none is shipped there yet, else BAR."""
    return BAR if os.path.exists(os.path.join(ship_network.NETWORKS, ruleset + ".json")) else FIRST_BAR


def confirmed(runner, folder, number, network, options, won, lost, drawn):
    """
    The round's wins, losses and draws, played on to BAR_GAMES if its share meets the bar on fewer: the background
    run's rounds play 200 games each, which alone could never meet it (the user, 2026-12-09: train every size).
    """
    games = won + lost + drawn
    if (won + drawn / 2) / max(1, games) < bar_for(options.ruleset) or games >= BAR_GAMES:
        return won, lost, drawn
    more = argparse.Namespace(**vars(options))
    more.games = -(-(BAR_GAMES - games) // len(SIDES))
    print(f"round {number}: {games} games meet the bar so far; playing on to {BAR_GAMES} to confirm", flush=True)
    also_won, also_lost, also_drawn = measure(runner, folder, f"{number}-confirm", network, more)
    return won + also_won, lost + also_lost, drawn + also_drawn


def shipped_share(folder):
    """The share of the network these rounds last shipped (shipped.json), or nothing."""
    path = os.path.join(folder, "shipped.json")
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as record:
        return json.load(record)["share"]


def shipped(folder, ruleset, number, network, share):
    """
    Ships the network if it meets the bar and beats the one these rounds last shipped; a network already shipped by
    hand, with no record here, is left for a person to replace. On shipping, asks the background run to rebuild the
    bot runner (REBUILD), so that its tournament rates Athena by the new network. Whether it shipped.
    """
    before = shipped_share(folder)
    by_hand = os.path.exists(os.path.join(ship_network.NETWORKS, ruleset + ".json")) and before is None
    if by_hand or (before is not None and share <= before):
        return False
    ship_network.ship(network)
    with open(os.path.join(folder, "shipped.json"), "w", encoding="utf-8", newline="\n") as record:
        json.dump({"round": number, "share": round(share, 4)}, record)
    if os.path.isdir(os.path.dirname(REBUILD)):
        open(REBUILD, "w", encoding="utf-8").close()
    return True


def best_share(folder):
    """The best share any round so far has had, or nothing."""
    path = os.path.join(folder, "rounds.jsonl")
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as lines:
        return max((json.loads(line)["share"] for line in lines if line.strip()), default=None)


def main():
    parser = argparse.ArgumentParser(description="Rounds of Athena's learning, measured against Sage.")
    parser.add_argument("runner")
    parser.add_argument("--rounds", type=int, default=1)
    parser.add_argument("--games", type=int, default=200)
    parser.add_argument("--epochs", type=int, default=4)
    parser.add_argument("--lambda", dest="lambda_", type=float, default=0.8)
    parser.add_argument("--rate", type=float, default=0.1)
    parser.add_argument("--hidden", type=int, default=32)
    parser.add_argument("--view", choices=("summed", "board"), default="summed")
    parser.add_argument("--seed")
    parser.add_argument("--seed-games", type=int, help="learn from only so many of the seed games, spread evenly")
    parser.add_argument("--max-steps", type=int, default=2000)
    parser.add_argument("--jobs", type=int, default=os.cpu_count())
    parser.add_argument("--ruleset", default=CHATURAJI)
    parser.add_argument("--folder")
    parser.add_argument("--ship", action="store_true",
                        help="ship a network that meets the bar and beats the one last shipped (shipped.json)")
    options = parser.parse_args()
    options.folder = options.folder or folder_for(options.ruleset)
    os.makedirs(options.folder, exist_ok=True)
    runner = [options.runner, "--ruleset", options.ruleset]
    set_aside_if_stale(runner, options.folder)
    for _ in range(options.rounds):
        number = rounds_done(options.folder) + 1
        print(f"round {number}: Athena learns from the games played so far", flush=True)
        network = learn(runner, options.folder, number, options)
        won, lost, drawn = measure(runner, options.folder, number, network, options)
        won, lost, drawn = confirmed(runner, options.folder, number, network, options, won, lost, drawn)
        share = (won + drawn / 2) / max(1, won + lost + drawn)
        best = best_share(options.folder)
        record = {"round": number, "won": won, "lost": lost, "drawn": drawn, "share": round(share, 4),
                  "lambda": options.lambda_, "epochs": options.epochs, "rate": options.rate}
        with open(os.path.join(options.folder, "rounds.jsonl"), "a", encoding="utf-8", newline="\n") as log:
            log.write(json.dumps(record) + "\n")
        if best is None or share > best:
            shutil.copyfile(network, os.path.join(options.folder, "best.json"))
        meets = share >= bar_for(options.ruleset) and won + lost + drawn >= BAR_GAMES
        verdict = "meets the bar" if meets else "below the bar"
        print(f"round {number}: won {won}, lost {lost}, drawn {drawn}; share {share:.1%}, {verdict}", flush=True)
        if meets and options.ship and shipped(options.folder, options.ruleset, number, network, share):
            print(f"round {number}: shipped, for the next build", flush=True)


if __name__ == "__main__":
    sys.exit(main())
