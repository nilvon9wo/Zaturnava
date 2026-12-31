#!/usr/bin/env bash
# The perpetual background run: plays the arenas queued, trains the AI and rates the bots, at the lowest priority,
# under Linux, from Windows through WSL, in this checkout itself (named so on 2026-12-25, the user: it is "a perpetual
# background process which should be both holding tournaments and training AI"; it was wsl-overnight.sh, started by
# train-while-idle.cmd, kept in artifacts/overnight, which it moves to artifacts/background on its first start).
# The simplest way: double-click run-in-background.cmd in the repository's root (or run it from a terminal). It runs
#
#     wsl -d Ubuntu -- nice -n 19 bash scripts/wsl-background.sh
#
# with no switches at all. Stop it any time with Ctrl+C (or by closing its window); started again, it goes on where
# it stopped. At the lowest priority, so that it yields to anything else the computer is doing.
#
# Options, none needed:
#     [--fresh] [--cycles N] [--rulesets a,b] [--rounds N] [--games N] [--continue [artifacts/background/<started>]]
#     [--no-ship]
#
# By default, it goes on with the latest run in artifacts/background (as --continue does), if there is one; with
# --fresh, it starts a new one. Going on, it writes into that run's folder, numbered on from the cycle it stopped
# in: a ruleset whose tournament that cycle had finished is done; one whose tournament had begun goes on with it,
# without Athena's rounds again, from the pairs of bots it had finished (M2) and the games it had played of the
# others.
#
# Each tournament holds the bots already shipped at their shipped ratings and ships what it measures of the others
# (scripts/rate-bots.py --hold-shipped --ship, M4): into src/Bots/Zaturnava.Bots/Ratings/<ruleset>.json, each
# measurement kept in docs/bots/rating-history.jsonl, for whoever commits them next; that commit, deployed, is how
# they reach the live site. Athena's networks, learned in artifacts/background/athena/<ruleset>/, are shipped the
# same way, into src/Bots/Zaturnava.Bots/Networks, once one meets the bar against Sage over 400 games and beats the
# one shipped before (scripts/athena-rounds.py --ship); the bot runner is then rebuilt, so that the tournament rates
# her by it. Sage's weights, tuned in artifacts/background/sage/<ruleset>/, are shipped into
# src/Bots/Zaturnava.Bots/Weights once the tuned weights beat those shipped clearly (scripts/sage-rounds.py --ship),
# and the runner rebuilt the same way. With --no-ship, nothing leaves artifacts/.
#
# Each cycle, for each ruleset in turn: a round of Pythia's games against Sage, by the newest network, kept beside
# Athena's for her to learn from (scripts/pythia-rounds.py; the user, 2026-12-26, asked whether Pythia should be
# trained too: "Yes"); rounds of Athena's learning (scripts/athena-rounds.py, kept in
# artifacts/background/athena/<ruleset>/, so that each run goes on from the last), then a round of tuning Sage's
# weights, which Sage, Tactician, Metis, every family bot, and Athena and Pythia wherever they have no network play by
# (scripts/sage-rounds.py; the user, 2026-12-25: "there is still an important gap for training the other AI"), then
# an Elo tournament of every
# bot (scripts/rate-bots.py), its ratings written to artifacts/background/<started>/<ruleset>-<cycle>.json. It goes on
# for --cycles cycles (0, the default: until stopped). Every line it prints says when; the tournaments and rounds
# report as they go, so a long silence means it is stuck.
#
# It can be steered from elsewhere, from another terminal or by Claude, through the control file
# artifacts/background/control, read every few seconds while a step runs and before each starts:
#     pause      stop the step going (as Ctrl+C would) and wait; it goes on where it stopped once the file says run
#     restart    stop the step going and start this script again, read anew from disk, with the same options: it
#                rebuilds the bot runner from the code checked out now and goes on where it stopped
#     stop       stop the step going and end the run (the user, 2026-12-12: the run is endless, and Claude should be
#                able to stop it); the file is set to run again, so that the next start goes on where it stopped
#     queue      stop the tournament or Athena's rounds going (they go on where they stopped, later) and play the
#                arenas queued now; an arena going is not stopped by it. The file is set to run again
#     run        (or no file) go on
# Before each step and each arena it also restarts by itself if anything under src/ (but the ratings it ships) changed
# since the bot runner was built, so that nothing is ever played by rules, pieces or prices older than the checkout's.
# (the user, 2026-12-18: Claude "should have control over how the training job priorities what it runs... that should
# also include the ability to cancel or replace obsolete runs".)
# To change this script under a run: pause, wait for "paused" (the loop it is in was read whole before it began, so
# the file can change under it), change it, then restart.
#
# Arenas come first (the user, 2026-12-12: "prioritizing the order in which tournaments run"): each request in
# artifacts/background/queue/*.json, as scripts/arena.py takes one (400 paired games by
# default; "starts" for scenarios), is played before the next step of the cycle, in the order of the files' names (so 10-a.json before
# 20-b.json), through the test runner's Release build, from the code checked out now. Played, the request and its
# results move to queue/done/<name>.json and <name>.results.json; one that left no results, to queue/failed/. One
# the control file stops goes on from the games it kept. Queued while a step runs, it waits for that step to end;
# to put it first, write queue into the control file.
#
# A request is cancelled by writing "cancelled": true into it: it moves to queue/cancelled/ unplayed, and if it is
# being played, it is stopped (within seconds), its games kept. A request is replaced by writing another into its
# file: if it is being played, it is stopped and played again from its start; the games kept for it before, which no
# longer answer it, move aside to queue/games/<name>.replaced-<when>, as does the copy of the request they answered
# (queue/games/<name>.request.json). Nothing is deleted.
#
# It does not give up on a broken checkout (the user, 2026-12-04: "handle failures and eventually restart if/as/when
# the solution is restored to a valid state"). If the bot runner will not build, it waits, and builds again once
# anything under src/ changes (or the control file says restart); the runner built before stays as it was. If every
# step of a whole cycle fails, it waits the same way, rebuilds, and plays that cycle again, rather than spinning
# through cycles that do nothing.
set -u -o pipefail
cd "$(dirname "$0")/.." || exit 1
args=("$@")

say() { echo "[$(date '+%Y-%m-%d %H:%M:%S')] $*"; }

# Its folder was artifacts/overnight until 2026-12-25: moved whole, the first time, so that the run goes on there
# (its runs, Athena's rounds, the arenas queued and done, the control file); nothing in it is lost.
if [ -d artifacts/overnight ] && [ ! -e artifacts/background ]; then
    mv artifacts/overnight artifacts/background && say "moved artifacts/overnight to artifacts/background"
fi

control="artifacts/background/control"
wanted() { [ -e "$control" ] && tr -d '[:space:]' < "$control"; }

# The step going, run in a process group of its own (watched), so that it can be stopped whole; 0 if none.
step=0
stop_step() {
    [ "$step" -gt 0 ] || return 0
    kill -INT -- "-$step" 2>/dev/null
    for _ in $(seq 60); do
        kill -0 "$step" 2>/dev/null || break
        sleep 1
    done
    kill -KILL -- "-$step" 2>/dev/null
    wait "$step" 2>/dev/null
    step=0
}
# Ctrl+C stops the step and the run; pressed again while the step winds down, at once (2026-12-12: each press
# started the wait again, saying "stopped", and the window had to be closed)
stopping=0
on_signal() {
    if [ "$stopping" -eq 1 ]; then
        say "stopping at once"
        [ "$step" -gt 0 ] && kill -KILL -- "-$step" 2>/dev/null
        exit 130
    fi
    stopping=1
    say "stopping (up to a minute; Ctrl+C again to stop at once)"
    stop_step
    say "stopped"
    exit 130
}
trap on_signal INT TERM HUP

# The arena request being played, and the copy of it as it began; none while no arena is played.
playing=""
played_as="artifacts/arena/request.json"

# How long a turn of the tournament lasts, in seconds, before the training and the arenas queued get theirs: it goes on
# where it stopped next turn (the user, 2026-12-29: "it should alternate between training and the other queues, so
# everything can progress").
turn=3600
# A step watched with slice set, in seconds, is stopped once it has run so long, and yielded is then 1.
slice=""
yielded=0

# Runs the command as a step, watching the control file, and, for an arena, its request: interrupted is 1 if it stopped
# the step, else 0 and the step's own status is returned.
interrupted=0
watched() {
    interrupted=0
    yielded=0
    local began=$SECONDS
    # each line it prints stamped with the time, as say stamps the run's own (the user, 2026-12-31: nothing stamped for
    # hours while a tournament ran, "making its activity and progress hard to interpret"); pipefail keeps its exit code
    # shellcheck disable=SC2016
    setsid bash -o pipefail -c '"$@" 2>&1 | while IFS= read -r line; do
        printf "[%(%Y-%m-%d %H:%M:%S)T] %s\n" -1 "$line"
    done' watched "$@" &
    step=$!
    while kill -0 "$step" 2>/dev/null; do
        if [ -n "$slice" ] && [ $((SECONDS - began)) -ge "$slice" ]; then
            say "this step's turn is up after $slice s: it goes on where it stopped next turn"
            stop_step
            yielded=1
            return 0
        fi
        case "$(wanted)" in
            pause | restart | stop)
                say "the control file says $(wanted): stopping this step"
                stop_step
                interrupted=1
                return 0
                ;;
            queue)
                if [ -z "$playing" ]; then
                    say "the control file says queue: stopping this step, to play the arenas queued first"
                    stop_step
                    interrupted=1
                    return 0
                fi
                ;;
        esac
        if [ -n "$playing" ] && ! cmp -s "$playing" "$played_as"; then
            say "arena $(basename "$playing" .json): its request was cancelled or replaced: stopping it"
            stop_step
            interrupted=1
            return 0
        fi
        sleep 5
    done
    wait "$step"
    local status=$?
    step=0
    return "$status"
}

# Marks when the code was last built from, to see when it changes after.
stamp="artifacts/background/.built"

# The first file under src/ changed since the bot runner was built (none if it is up to date), leaving out the ratings
# this run ships itself and any build output.
changed() {
    find src \( -name obj -o -name bin -o -path src/Bots/Zaturnava.Bots/Ratings \) -prune -o -type f \
        -newer "$stamp" -print -quit 2>/dev/null
}

# Does what the control file says before a step starts: waits while paused; restarts if asked, or if the code changed
# since the runner was built (the user, 2026-12-23: every arena from 2026-12-14 to 2026-12-23 played edition 30, the
# rules the runner was built with, though main had moved on to 43; "it should be restarted automatically if it is even
# off-by-one").
obey() {
    local edited
    edited="$(changed)"
    if [ -n "$edited" ] && [ "$(wanted)" != pause ] && [ "$(wanted)" != stop ]; then
        say "the code changed since the bot runner was built ($edited, among others maybe): restarting to rebuild it"
        echo restart > "$control"
    fi
    case "$(wanted)" in
        pause)
            say "paused: write run into $control to go on"
            while [ "$(wanted)" = pause ]; do sleep 10; done
            obey
            ;;
        restart)
            say "restarting: rebuilding the bot runner from the code checked out now"
            echo run > "$control"
            exec bash scripts/wsl-background.sh "${args[@]}"
            ;;
        stop)
            say "stopped by the control file; started again, it goes on where it stopped"
            echo run > "$control"
            exit 0
            ;;
        queue)
            say "the control file says queue: the arenas queued are played now"
            echo run > "$control"
            ;;
    esac
}

# Plays the arenas queued, first to last by name, each after obeying the control file; stops at one the control file
# interrupts, which stays queued (interrupted is then 1).
queue="artifacts/background/queue"
play_queue() {
    local request name aside
    interrupted=0
    while true; do
        request="$(find "$queue" -maxdepth 1 -name '*.json' 2>/dev/null | sort | head -n 1)"
        [ -n "$request" ] || return 0
        obey
        name="$(basename "$request" .json)"
        mkdir -p artifacts/arena "$queue/done" "$queue/failed" "$queue/cancelled" "$queue/games"
        if grep -Eq '"cancelled" *: *true' "$request"; then
            mv "$request" "$queue/cancelled/$name.json"
            say "arena $name: cancelled, moved to $queue/cancelled"
            continue
        fi
        # games kept for another request of the same name no longer answer this one: set aside, never deleted
        if [ -e "$queue/games/$name.request.json" ] && ! cmp -s "$request" "$queue/games/$name.request.json"; then
            aside="$queue/games/$name.replaced-$(date +%Y%m%d-%H%M%S)"
            [ -d "$queue/games/$name" ] && mv "$queue/games/$name" "$aside"
            mv "$queue/games/$name.request.json" "$aside.request.json"
            say "arena $name: replaced; the games kept for it before moved to $aside"
        fi
        cp "$request" "$queue/games/$name.request.json"
        say "arena $name: playing"
        cp "$request" "$played_as"
        rm -f artifacts/arena/results.json artifacts/arena/failure.txt
        # paired games through the bot runner, each kept as it ends in $queue/games/$name, so that an arena stopped
        # goes on where it stopped; how far it has got every five minutes (scripts/arena.py; the user, 2026-12-12)
        playing="$request"
        watched bash scripts/wsl-arena.sh "$request" --out artifacts/arena/results.json --keep "$queue/games/$name" \
            2> >(tee artifacts/arena/failure.txt >&2)
        playing=""
        # stopped as its request was cancelled or replaced: dealt with as the queue is read again
        if [ "$interrupted" -eq 1 ] && [ -e "$request" ] && ! cmp -s "$request" "$played_as"; then
            continue
        fi
        [ "$interrupted" -eq 1 ] && return 0
        if [ -s artifacts/arena/results.json ]; then
            mv "$request" "$queue/done/$name.json"
            cp artifacts/arena/results.json "$queue/done/$name.results.json"
            say "arena $name: done, in $queue/done/$name.results.json"
        else
            mv "$request" "$queue/failed/$name.json"
            [ -e artifacts/arena/failure.txt ] && cp artifacts/arena/failure.txt "$queue/failed/$name.failure.txt"
            say "ERROR: arena $name left no results; moved to $queue/failed"
        fi
    done
}

cycles=0
rulesets="chaturaji-2027,grand-legions-small,grand-legions-medium,grand-legions-large"
rounds=2
games=100
out=""
fresh=0
ship=(--hold-shipped --ship)
while [ $# -gt 0 ]; do
    case "$1" in
        --ship) ship=(--hold-shipped --ship); shift ;;
        --no-ship) ship=(); shift ;;
        --fresh) fresh=1; shift ;;
        --cycles) cycles="$2"; shift 2 ;;
        --rulesets) rulesets="$2"; shift 2 ;;
        --rounds) rounds="$2"; shift 2 ;;
        --games) games="$2"; shift 2 ;;
        --continue)
            if [ $# -gt 1 ] && [ "${2#--}" = "$2" ]; then
                out="${2%/}"; shift 2
            else
                shift
            fi
            ;;
        *) echo "unknown option: $1" >&2; exit 2 ;;
    esac
done

if [ -z "$out" ] && [ "$fresh" -eq 0 ]; then
    # the latest run's (its folders are named by when they started, so sort by name), if any
    out="$(find artifacts/background -mindepth 1 -maxdepth 1 -type d -name '2*' 2>/dev/null | sort | tail -n 1)"
    [ -n "$out" ] && say "going on with $out (--fresh starts a new run)"
fi

# Waits until anything under src/ changes after the last build (and a little more, for the edits to settle), or the
# control file says restart; while paused, waits for that too.
await_change() {
    say "waiting for the code under src/ to change (or for restart in $control)"
    while [ -z "$(changed)" ]; do
        if [ "$(wanted)" = restart ]; then
            echo run > "$control"
            return 0
        fi
        sleep 10
    done
    sleep 30
}

# Builds the bot runner, again and again as the code changes, until it builds.
build() {
    while true; do
        mkdir -p artifacts/background
        touch "$stamp"
        say "building the bot runner (Release)"
        dotnet build src/Bots/Zaturnava.BotRunner -c Release -p:UseArtifactsOutput=true \
            "-p:ArtifactsPath=$PWD/artifacts/wsl-release" -nologo 2>&1 | grep -E "error|Build succeeded" | sort -u \
            && return 0
        say "ERROR: the build failed"
        await_change
    done
}

build
runner=artifacts/wsl-release/bin/Zaturnava.BotRunner/release/Net.NowhereAtAll.Zaturnava.BotRunner
cycle=1
if [ -z "$out" ]; then
    out="artifacts/background/$(date +%Y%m%d-%H%M)"
    say "starting a new run in $out"
else
    # on from the last cycle any tournament had begun: its kept pairs, if it stopped mid-way, are played no more
    for kept in "$out"/*-*.json.pairs.json "$out"/*-*.json; do
        [ -e "$kept" ] || continue
        number="${kept##*-}"
        number="${number%%.*}"
        [ "$number" -gt "$cycle" ] 2>/dev/null && cycle="$number"
    done
fi
mkdir -p "$out"
[ ${#ship[@]} -gt 0 ] && say "ratings measured are shipped into src/Bots/Zaturnava.Bots/Ratings, for the next commit"

while [ "$cycles" -eq 0 ] || [ "$cycle" -le "$cycles" ]; do
    # whether any step of the cycle was played, and whether any of them went well
    played=0
    succeeded=0
    for ruleset in ${rulesets//,/ }; do
        rated="$out/$ruleset-$cycle.json"
        if [ -e "$rated" ]; then
            say "cycle $cycle, $ruleset: rated already, in $rated"
            continue
        fi
        played=1
        # again from here, each time the control file stops a step: the tournament goes on where it stopped
        while true; do
            obey
            play_queue
            [ "$interrupted" -eq 1 ] && continue
            # the cycle's learning steps before its tournament, and before going on with one begun: a tournament takes
            # many hours, and one taken up again skipped them, so Pythia's games were never played (the user,
            # 2026-12-28: "so far as I can tell that never happened")
            {
                # each of the cycle's learning steps marked done ($rated.searched, $rated.learned, $rated.tuned) as it
                # ends, so that one
                # the control file stops later is not played again before it
                # Pythia's games first, by the newest network, so that Athena's rounds learn from her searches too
                if [ ! -e "$rated.searched" ]; then
                    say "cycle $cycle, $ruleset: Pythia plays Sage, for the network to learn from"
                    # few games: each decision of hers is a thousand searches
                    if watched python3 -u scripts/pythia-rounds.py "$runner" --ruleset "$ruleset" --games 8 \
                        --athena "artifacts/background/athena/$ruleset" \
                        --folder "artifacts/background/pythia/$ruleset"; then
                        [ "$interrupted" -eq 0 ] && succeeded=1
                    else
                        say "ERROR: Pythia's rounds failed; going on"
                    fi
                    [ "$interrupted" -eq 1 ] && continue
                    touch "$rated.searched"
                fi
                if [ ! -e "$rated.learned" ]; then
                    say "cycle $cycle, $ruleset: Athena learns ($rounds rounds of $games games)"
                    # she learns from the ruleset's tournament games kept so far too, a sample of them, beside her own
                    # (the user, 2026-12-12: "data can be collected during testing and tournaments to feed the AI")
                    if watched python3 -u scripts/athena-rounds.py "$runner" --ruleset "$ruleset" --rounds "$rounds" \
                        --games "$games" --folder "artifacts/background/athena/$ruleset" ${ship[@]:+--ship} \
                        --seed "artifacts/background/*/$ruleset-*.json.games/*/*.jsonl" --seed-games 5000; then
                        [ "$interrupted" -eq 0 ] && succeeded=1
                    else
                        say "ERROR: Athena's rounds failed; going on"
                    fi
                    [ "$interrupted" -eq 1 ] && continue
                    touch "$rated.learned"
                fi
                # one step of Sage's tuning a turn, each saved as it ends (sage-rounds.py leaves resume.json while its
                # round has steps left), taking turns with the tournament below; the round is done, weighed, once its
                # last step is (the user, 2026-12-29: "save-and-yield after every step")
                if [ ! -e "$rated.tuned" ]; then
                    say "cycle $cycle, $ruleset: a step of tuning Sage's weights"
                    if watched python3 -u scripts/sage-rounds.py "$runner" --ruleset "$ruleset" \
                        --folder "artifacts/background/sage/$ruleset" ${ship[@]:+--ship}; then
                        [ "$interrupted" -eq 0 ] && succeeded=1
                    else
                        say "ERROR: the tuning of Sage's weights failed; going on"
                        touch "$rated.tuned"
                    fi
                    [ "$interrupted" -eq 1 ] && continue
                    [ -e "artifacts/background/sage/$ruleset/resume.json" ] || touch "$rated.tuned"
                fi
                # a network or weights shipped: the runner rebuilt with them, for the tournament to rate by them
                if [ -e artifacts/background/rebuild ]; then
                    rm -f artifacts/background/rebuild
                    build
                fi
            }
            if [ -e "$rated.pairs.json" ] || [ -e "$rated.games" ]; then
                say "cycle $cycle, $ruleset: going on with its tournament"
            fi
            say "cycle $cycle, $ruleset: Elo tournament ($games games), a turn of it"
            # a turn of it, while Sage's round has steps left; to its end, once it has none
            [ -e "$rated.tuned" ] || slice=$turn
            # the games the live server played to rate its bots, saved once by scripts/fetch-matchups.py, counted
            # beside these (the user, 2026-12-31: "integrate our local calculations in")
            server=()
            [ -e artifacts/background/server-matchups.json ] \
                && server=(--server-matchups artifacts/background/server-matchups.json)
            if watched python3 -u scripts/rate-bots.py "$runner" --ruleset "$ruleset" --games "$games" \
                --out "$rated" "${ship[@]}" "${server[@]}"; then
                [ "$interrupted" -eq 0 ] && [ "$yielded" -eq 0 ] && succeeded=1
            else
                say "ERROR: the tournament failed; going on"
            fi
            slice=""
            [ "$interrupted" -eq 1 ] && continue
            [ "$yielded" -eq 1 ] && continue
            break
        done
        say "cycle $cycle, $ruleset: done"
    done
    if [ "$played" -eq 1 ] && [ "$succeeded" -eq 0 ]; then
        say "ERROR: every step of cycle $cycle failed; it is played again once the code is mended"
        await_change
        build
        continue
    fi
    cycle=$((cycle + 1))
done
say "done; ratings in $out"
