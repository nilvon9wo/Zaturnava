#!/usr/bin/env python3
"""An arena: does a challenger bot do better than a baseline? Played through the BotRunner, as the tournaments are.

The request is a JSON file, as queued for the background run (artifacts/background/queue/*.json):

    {"bots": ["sage-trap-wary", "sage"], "ruleset": "grand-legions-medium", "games": 400, "maxSteps": 4000,
     "botAssembly": "self", "starts": "games.jsonl", "pieces": 8}

Only "bots" (challenger, then baseline) and "ruleset" are needed. The games are paired (the user, 2026-12-12: "We
need to run at least the minimum (e.g. 400 not 80) ... to measure the distinction"): each seed is played twice, the
challenger's team moving first in one game and second in the other, on the same dice, so that luck cancels out of
each pair. With "starts", a file of games played before, each game is played on from one of them where it first came
down to "pieces" pieces or fewer: a scenario, not a whole game (the user, 2026-12-12: "We need to test scenarios,
not necessarily entire games").

With "mixed": true, "bots" names four different bots or more, and each chunk of games draws two teams of two of them
at random (by "seed"), so that bots partner others than themselves (the user, 2026-12-11: "there might be
interesting/powerful synergies when bots have different pieces or different strategies"). Each partnership's score is
set against what its bots' ratings (shipped at the ruleset, or the request's "ratings") expect of it, each team rated
as its two bots' mean; the difference per game is its synergy, notable only when its 95% interval excludes nought.

Games are played in chunks of CHUNK, each kept in --keep (default: the request's name beside it, .games) once all its
games have ended, so that an arena stopped mid-way goes on from the chunks already played (a chunk cut short is
played again whole); every HEARTBEAT seconds it says how many games have ended, those in chunks still playing
included, and the score of those kept. The result, written to --out, is a list of one, as the arena test writes it:
won, lost and drawn, the pairs the challenger won, lost or split, and a verdict, clear only when the 95% interval of
its share excludes even.

Usage: arena.py RUNNER REQUEST.json [--out results.json] [--keep folder] [--jobs N] [--self-assembly path.dll]
"""

import argparse
import importlib
import json
import math
import os
import random
import subprocess
import sys
import threading
import time
from concurrent.futures import ThreadPoolExecutor

# Games of each half played by one BotRunner process: small, so that a stopped arena loses little
CHUNK = 10
# How often, in seconds, the arena says how far it has got (the user, 2026-12-12: "at least every five minutes")
HEARTBEAT = 300
LIVE_SHOWN = 12  # games still playing shown at each heartbeat, at most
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


def matchups(request, chunks):
    """Mixed teams: each chunk's two teams of two, four different bots drawn from the request's at random by its seed,
    the first team at seats 0 and 2 in half 0, at 1 and 3 in half 1; the same draw each run, so that a stopped
    tournament goes on with the same teams."""
    rng = random.Random(request.get("seed", BASE_SEED))
    drawn = []
    for _ in range(chunks):
        a, b, c, d = rng.sample(request["bots"], 4)
        drawn.append(((a, b), (c, d)))
    return drawn


def seats_of(request, chunk, half, drawn):
    """The bots at the four seats, for the chunk's half: the challenger's team, or a mixed matchup's first team, moving
    first in half 0 and second in half 1."""
    if drawn:
        (a, b), (c, d) = drawn[chunk]
        return (a, c, b, d) if half == 0 else (c, a, d, b)
    first, second = request["bots"]
    return (first, second, first, second) if half == 0 else (second, first, second, first)


def play_chunk(runner, request, keep, chunk, half, size, drawn=None):
    """One half of a chunk of paired games: the challenger's team (or a mixed matchup's first) first (half 0) or
    second (half 1), on the chunk's seed; played again whole if a stop cut it short."""
    path = chunk_path(keep, chunk, half)
    if len(read_games(path)) >= size:
        return
    seats = seats_of(request, chunk, half, drawn)
    part = path + ".part"
    command = [*runner, "--ruleset", request["ruleset"], "--bots", ",".join(seats), "--games", str(size),
               "--max-steps", str(request.get("maxSteps", 4000)), "--seed", str(BASE_SEED + chunk),
               "--out", part, "--live", path + ".live"]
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


def playing(keep, chunks):
    """The games ended so far in the chunks still playing, and how many chunks those are: each chunk's games are kept
    only once all have ended, but the runner writes each to the chunk's .part file as it ends (the user, 2026-12-23:
    a large arena said "0/200 games" for over an hour, its sixteen chunks each still playing its first games)."""
    games = running = 0
    for chunk in range(chunks):
        for half in (0, 1):
            part = chunk_path(keep, chunk, half) + ".part"
            if os.path.exists(part):
                running += 1
                games += len(read_games(part))
    return games, running


def live(keep, chunks):
    """How each game still playing stands, as its runner last told it in its chunk's .live file (the user, 2026-12-26:
    the heartbeat "doesn't suggest anything ... it could be useful to see current scores, number of pieces left,
    collective value of piece left for both each team and broken down per player"): its turn, the turns since a
    capture, each team's points and pieces and their worth, and each seat's: the header's names, and a row of values
    for each game, its chunk first."""
    header, rows = None, []
    for chunk in range(chunks):
        for half in (0, 1):
            path = chunk_path(keep, chunk, half) + ".live"
            try:
                with open(path, encoding="utf-8") as source:
                    lines = [line.rstrip("\n").split("\t") for line in source if line.strip()]
            except OSError:
                continue
            if lines:
                header = header or ["chunk"] + lines[0]
                rows += [[f"{chunk}.{half}"] + line for line in lines[1:]]
    return header, rows


def table(header, rows):
    """The rows as a table, its columns lined up under a header of two lines (the user, 2026-12-26: "rows in a table
    with headers saying which value is what"): above, the team or seat a column is of, said once over its columns;
    below, what it is (pts, pcs, worth)."""
    groups = [name.rsplit(" ", 1)[0] if name.startswith(("team ", "seat ")) else "" for name in header]
    fields = [name.rsplit(" ", 1)[1] if group else name for name, group in zip(header, groups)]
    widths = [max(len(field), *(len(row[at]) for row in rows if at < len(row))) for at, field in enumerate(fields)]
    above = []
    at = 0
    while at < len(header):
        span = 1
        while at + span < len(header) and groups[at + span] == groups[at]:
            span += 1
        width = sum(widths[at:at + span]) + 2 * (span - 1)
        above.append(groups[at].center(width))
        at += span
    lines = ["  ".join(above).rstrip(), "  ".join(field.rjust(width) for field, width in zip(fields, widths))]
    lines += ["  ".join(value.rjust(width) for value, width in zip(row, widths)) for row in rows]
    return lines


def expected(ratings, team, other):
    """The share the team is expected to score against the other, by Elo, each team rated as its two bots' mean (so
    that a bot paired with itself is rated as it is)."""
    mine = sum(ratings[bot] for bot in team) / 2
    theirs = sum(ratings[bot] for bot in other) / 2
    return 1 / (1 + 10 ** ((theirs - mine) / 400))


def synergies(keep, drawn, sizes, ratings):
    """Each partnership's games so far: how it scored (a draw half), against what its bots' ratings expect of it, and
    the difference per game, its synergy, with its 95% interval; the strongest first."""
    scored = {}
    for chunk, (first, second) in enumerate(drawn):
        halves = [read_games(chunk_path(keep, chunk, half)) for half in (0, 1)]
        for half, seats in ((0, (0, 2)), (1, (1, 3))):
            for game in halves[half][:sizes[chunk]]:
                mine, theirs = margin(game, seats)
                share = 1.0 if mine > theirs else 0.0 if mine < theirs else 0.5
                for team, other, got in ((first, second, share), (second, first, 1 - share)):
                    key = "+".join(sorted(team))
                    games, score, expect = scored.get(key, (0, 0.0, 0.0))
                    scored[key] = (games + 1, score + got, expect + expected(ratings, team, other))
    found = []
    for key, (games, score, expect) in scored.items():
        low, high = interval(score, games)
        found.append({"team": key, "games": games, "score": score, "expected": round(expect, 2),
                      "synergy": round((score - expect) / games, 3), "low": round(low - expect / games, 3),
                      "high": round(high - expect / games, 3)})
    return sorted(found, key=lambda each: -each["synergy"])


def interval(score, games):
    """The 95% (Wilson) interval of a share of score in games: honest at 0% and 100%, where the usual one shrinks to
    nothing (2026-12-12: 20 games of 20 won read as certain)."""
    z = 1.96
    share = score / games
    centre = (share + z * z / (2 * games)) / (1 + z * z / games)
    half_width = z * math.sqrt(share * (1 - share) / games + z * z / (4 * games * games)) / (1 + z * z / games)
    return max(0.0, centre - half_width), min(1.0, centre + half_width)


def verdict(won, lost, drawn):
    """Clear only when the 95% interval of the challenger's share (a draw half a win) excludes even."""
    games = won + lost + drawn
    if games == 0:
        return "no games"
    share = (won + drawn / 2) / games
    low, high = interval(won + drawn / 2, games)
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
    mixed = bool(request.get("mixed"))
    bots = request.get("bots", [])
    if not request.get("ruleset") or (len(set(bots)) < 4 or len(set(bots)) < len(bots) if mixed else len(bots) != 2):
        sys.exit("The request needs a ruleset, and two bots (challenger, baseline), or, mixed, four different bots "
                 "or more.")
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
    ratings = {}
    if mixed:
        # each bot's shipped rating at the ruleset, or the request's ("ratings", for a challenger not shipped)
        ratings = {**importlib.import_module("rate-bots").shipped(request["ruleset"]), **request.get("ratings", {})}
        unrated = [bot for bot in bots if bot not in ratings]
        if unrated:
            sys.exit(f"No rating at {request['ruleset']} for {', '.join(unrated)}: give it in the request's ratings")
    games = int(request.get("games", 400))
    pairs = games // 2
    chunks = math.ceil(pairs / CHUNK)
    sizes = [min(CHUNK, pairs - chunk * CHUNK) for chunk in range(chunks)]
    drawn_teams = matchups(request, chunks) if mixed else None
    keep = options.keep or os.path.splitext(options.request)[0] + ".games"
    os.makedirs(keep, exist_ok=True)
    first, second = ("mixed", "teams") if mixed else bots
    title = f"mixed teams of {', '.join(bots)}" if mixed else f"{first} against {second}"
    print(f"arena: {title}, {request['ruleset']}, {2 * pairs} games in pairs"
          f"{', from scenarios in ' + request['starts'] if request.get('starts') else ''}; kept in {keep}",
          flush=True)
    started = time.monotonic()
    stopped = threading.Event()

    def heartbeat():
        while not stopped.wait(HEARTBEAT):
            won, lost, drawn, *_ = tally(keep, chunks, sizes)
            kept = sum(len(read_games(chunk_path(keep, chunk, half))) for chunk in range(chunks) for half in (0, 1))
            ended, running = playing(keep, chunks)
            score = "" if mixed else f"; of those kept, {first} won {won}, lost {lost}, drawn {drawn}"
            print(f"   ... {time.strftime('%H:%M')}, {kept + ended}/{2 * pairs} games ended ({kept} kept, "
                  f"{ended} in the {running} chunks of {CHUNK} still playing){score}; "
                  f"{(time.monotonic() - started) / 60:.0f} min", flush=True)
            header, rows = live(keep, chunks)
            if header:
                for line in table(header, rows[:LIVE_SHOWN]):
                    print(f"       {line}", flush=True)
            if len(rows) > LIVE_SHOWN:
                print(f"       and {len(rows) - LIVE_SHOWN} more games playing", flush=True)

    threading.Thread(target=heartbeat, daemon=True).start()
    try:
        with ThreadPoolExecutor(options.jobs) as pool:
            list(pool.map(lambda job: play_chunk(runner, request, keep, job[0], job[1], sizes[job[0]], drawn_teams),
                          [(chunk, half) for chunk in range(chunks) for half in (0, 1)]))
    finally:
        stopped.set()
    if mixed:
        teams = synergies(keep, drawn_teams, sizes, ratings)
        notable = [team["team"] for team in teams if team["low"] > 0 or team["high"] < 0]
        result = [{
            "mixed": True,
            "ruleset": request["ruleset"],
            "bots": bots,
            "verdict": f"teams better or worse than their ratings: {', '.join(notable)}" if notable
            else "no team clearly better or worse than its bots' ratings",
            "teams": teams,
            "scenarios": request.get("starts"),
            "seconds": round(time.monotonic() - started),
        }]
        write(result, options.out)
        return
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
    write(result, options.out)


def write(result, path):
    """The result, its verdict said, written to path, or printed if none."""
    text = json.dumps(result, indent=2) + "\n"
    print(f"arena: {result[0]['verdict']}", flush=True)
    if path:
        with open(path, "w", encoding="utf-8", newline="\n") as out:
            out.write(text)
    else:
        print(text, end="")


if __name__ == "__main__":
    main()
