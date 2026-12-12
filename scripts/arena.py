#!/usr/bin/env python3
"""An arena: does a challenger bot do better than a baseline? Played through the BotRunner, as the tournaments are.

The request is a JSON file, as queued for the overnight run (artifacts/overnight/queue/*.json):

    {"bots": ["sage-trap-wary", "sage"], "ruleset": "grand-legions-medium", "games": 400, "maxSteps": 4000,
     "botAssembly": "self", "starts": "games.jsonl", "pieces": 8}

Only "bots" (challenger, then baseline) and "ruleset" are needed. The games are paired (the user, 2026-12-12: "We
need to run at least the minimum (e.g. 400 not 80) ... to measure the distinction"): each seed is played twice, the
challenger's team moving first in one game and second in the other, on the same dice, so that luck cancels out of
each pair. With "starts", a file of games played before, each game is played on from one of them where it first came
down to "pieces" pieces or fewer: a scenario, not a whole game (the user, 2026-12-12: "We need to test scenarios,
not necessarily entire games").

Every game is kept as it ends, in --keep (default: the request's name beside it, .games), so that an arena stopped
mid-way goes on from the games already played; every HEARTBEAT seconds it says how far it has got, and the score so
far. The result, written to --out, is a list of one, as the arena test writes it: won, lost and drawn, the pairs the
challenger won, lost or split, and a verdict, clear only when the 95% interval of its share excludes even.

Usage: arena.py RUNNER REQUEST.json [--out results.json] [--keep folder] [--jobs N] [--self-assembly path.dll]
"""

import argparse
import json
import math
import os
import subprocess
import sys
import threading
import time
from concurrent.futures import ThreadPoolExecutor

# Games of each half played by one BotRunner process: small, so that a stopped arena loses little
CHUNK = 10
# How often, in seconds, the arena says how far it has got (the user, 2026-12-12: "at least every five minutes")
HEARTBEAT = 300
BASE_SEED = 1000


def margin(game, seats):
    """How the seats' team came out, against the other: by who won, if the game ended so; else by points."""
    outcome = game["outcome"]
    if outcome and outcome["winners"]:
        return (1, 0) if outcome["winners"][0] in seats else (0, 1)
    if outcome:
        return 0, 0
    mine = sum(seat["score"] for seat in game["seats"] if seat["id"] in seats)
    theirs = sum(seat["score"] for seat in game["seats"] if seat["id"] not in seats)
    return mine, theirs


def read_games(path):
    """The games the file holds, one to a line; a line cut short, by a run stopped as it wrote it, left out."""
    games = []
    if os.path.exists(path):
        with open(path, encoding="utf-8") as lines:
            for line in lines:
                try:
                    games.append(json.loads(line))
                except ValueError:
                    pass
    return games


def chunk_path(keep, chunk, half):
    return os.path.join(keep, f"chunk-{chunk:04d}-{half}.jsonl")


def play_chunk(runner, request, keep, chunk, half, size):
    """One half of a chunk of paired games: the challenger's team first (half 0) or second (half 1), on the chunk's
    seed; played again whole if a stop cut it short."""
    path = chunk_path(keep, chunk, half)
    if len(read_games(path)) >= size:
        return
    first, second = request["bots"]
    seats = (first, second, first, second) if half == 0 else (second, first, second, first)
    part = path + ".part"
    command = [*runner, "--ruleset", request["ruleset"], "--bots", ",".join(seats), "--games", str(size),
               "--max-steps", str(request.get("maxSteps", 4000)), "--seed", str(BASE_SEED + chunk),
               "--out", part]
    if request.get("starts"):
        command += ["--starts", request["starts"], "--pieces", str(request.get("pieces", 8))]
    if os.path.exists(part):
        os.remove(part)
    subprocess.run(command, check=True, stdout=subprocess.DEVNULL)
    os.replace(part, path)


def tally(keep, chunks, sizes):
    """The challenger's games and pairs so far: won, lost, drawn; pairs won, lost, even."""
    won = lost = drawn = pairs_won = pairs_lost = pairs_even = 0
    for chunk in range(chunks):
        halves = [read_games(chunk_path(keep, chunk, half)) for half in (0, 1)]
        for index in range(sizes[chunk]):
            results = []
            for half, seats in ((0, (0, 2)), (1, (1, 3))):
                if index < len(halves[half]):
                    mine, theirs = margin(halves[half][index], seats)
                    result = (mine > theirs) - (mine < theirs)
                    results.append(result)
                    won += result > 0
                    lost += result < 0
                    drawn += result == 0
            if len(results) == 2:
                both = sum(results)
                pairs_won += both > 0
                pairs_lost += both < 0
                pairs_even += both == 0
    return won, lost, drawn, pairs_won, pairs_lost, pairs_even


def verdict(won, lost, drawn):
    """Clear only when the 95% interval of the challenger's share (a draw half a win) excludes even."""
    games = won + lost + drawn
    if games == 0:
        return "no games"
    share = (won + drawn / 2) / games
    half_width = 1.96 * math.sqrt(max(share * (1 - share), 0.25 / games) / games)
    low, high = max(0.0, share - half_width), min(1.0, share + half_width)
    span = f"share {share:.1%}, 95% from {low:.1%} to {high:.1%}, over {games} games"
    if low > 0.5:
        return f"the first is better: {span}"
    if high < 0.5:
        return f"the second is better: {span}"
    return f"no clear difference: {span}"


def main():
    parser = argparse.ArgumentParser(description="Does a challenger bot do better than a baseline?")
    parser.add_argument("runner")
    parser.add_argument("request")
    parser.add_argument("--out")
    parser.add_argument("--keep")
    parser.add_argument("--jobs", type=int, default=os.cpu_count())
    parser.add_argument("--self-assembly", help='the assembly "botAssembly": "self" names, with the challengers')
    options = parser.parse_args()
    with open(options.request, encoding="utf-8") as source:
        request = json.load(source)
    if len(request.get("bots", [])) != 2 or not request.get("ruleset"):
        sys.exit("The request needs two bots (challenger, baseline) and a ruleset.")
    assembly = request.get("botAssembly")
    assembly = options.self_assembly if assembly == "self" else assembly
    runner = [options.runner] + (["--bot-assembly", assembly] if assembly else [])
    # the server's bots (--list bots names those only); an assembly's are checked by the runner, which refuses one
    # it does not know (2026-12-12: arena 20 spun for two hours on a bot that did not exist)
    known = subprocess.run([*runner, "--ruleset", request["ruleset"], "--list", "bots"], check=True,
                           capture_output=True, text=True).stdout.split()
    missing = [bot for bot in request["bots"] if bot not in known]
    if missing and not assembly:
        sys.exit(f"There is no {', '.join(missing)} bot for {request['ruleset']}: the bots are {', '.join(known)}")
    games = int(request.get("games", 400))
    pairs = games // 2
    chunks = math.ceil(pairs / CHUNK)
    sizes = [min(CHUNK, pairs - chunk * CHUNK) for chunk in range(chunks)]
    keep = options.keep or os.path.splitext(options.request)[0] + ".games"
    os.makedirs(keep, exist_ok=True)
    first, second = request["bots"]
    print(f"arena: {first} against {second}, {request['ruleset']}, {2 * pairs} games in pairs"
          f"{', from scenarios in ' + request['starts'] if request.get('starts') else ''}; kept in {keep}",
          flush=True)
    started = time.monotonic()
    stopped = threading.Event()

    def heartbeat():
        while not stopped.wait(HEARTBEAT):
            won, lost, drawn, *_ = tally(keep, chunks, sizes)
            print(f"   ... {time.strftime('%H:%M')}, {won + lost + drawn}/{2 * pairs} games: {first} won {won}, "
                  f"lost {lost}, drawn {drawn}; {(time.monotonic() - started) / 60:.0f} min", flush=True)

    threading.Thread(target=heartbeat, daemon=True).start()
    try:
        with ThreadPoolExecutor(options.jobs) as pool:
            list(pool.map(lambda job: play_chunk(runner, request, keep, job[0], job[1], sizes[job[0]]),
                          [(chunk, half) for chunk in range(chunks) for half in (0, 1)]))
    finally:
        stopped.set()
    won, lost, drawn, pairs_won, pairs_lost, pairs_even = tally(keep, chunks, sizes)
    result = [{
        "first": first,
        "second": second,
        "verdict": verdict(won, lost, drawn),
        "won": won,
        "lost": lost,
        "drawn": drawn,
        "pairs": {"won": pairs_won, "lost": pairs_lost, "even": pairs_even},
        "scenarios": request.get("starts"),
        "seconds": round(time.monotonic() - started),
    }]
    text = json.dumps(result, indent=2) + "\n"
    print(f"arena: {result[0]['verdict']}", flush=True)
    if options.out:
        with open(options.out, "w", encoding="utf-8", newline="\n") as out:
            out.write(text)
    else:
        print(text, end="")


if __name__ == "__main__":
    main()
