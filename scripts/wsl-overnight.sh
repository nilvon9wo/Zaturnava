#!/usr/bin/env bash
# Train and rate the bots while no one is working, under Linux, from Windows through WSL, in this checkout itself.
# The simplest way: double-click train-while-idle.cmd in the repository's root (or run it from a terminal). It runs
#
#     wsl -d Ubuntu -- nice -n 19 bash scripts/wsl-overnight.sh
#
# with no switches at all. Stop it any time with Ctrl+C (or by closing its window); started again, it goes on where
# it stopped. At the lowest priority, so that it yields to anything else the computer is doing.
#
# Options, none needed:
#     [--fresh] [--cycles N] [--rulesets a,b] [--rounds N] [--games N] [--continue [artifacts/overnight/<started>]]
#     [--no-ship]
#
# By default, it goes on with the latest run in artifacts/overnight (as --continue does), if there is one; with
# --fresh, it starts a new one. Going on, it writes into that run's folder, numbered on from the cycle it stopped
# in: a ruleset whose tournament that cycle had finished is done; one whose tournament had begun goes on with it,
# without Athena's rounds again, from the pairs of bots it had finished (M2) and the games it had played of the
# others.
#
# Each tournament holds the bots already shipped at their shipped ratings and ships what it measures of the others
# (scripts/rate-bots.py --hold-shipped --ship, M4): into src/Bots/Zaturnava.Bots/Ratings/<ruleset>.json, each
# measurement kept in docs/bots/rating-history.jsonl, for whoever commits them next; that commit, deployed, is how
# they reach the live site. With --no-ship, nothing leaves artifacts/. Athena's networks stay in
# artifacts/overnight/athena/<ruleset>/ until shipped (scripts/ship-network.py).
#
# Each cycle, for each ruleset in turn: rounds of Athena's learning (scripts/athena-rounds.py, kept in
# artifacts/overnight/athena/<ruleset>/, so that each run goes on from the last), then an Elo tournament of every
# bot (scripts/rate-bots.py), its ratings written to artifacts/overnight/<started>/<ruleset>-<cycle>.json. It goes on
# for --cycles cycles (0, the default: until stopped). Every line it prints says when; the tournaments and rounds
# report as they go, so a long silence means it is stuck.
#
# It can be steered from elsewhere, from another terminal or by Claude, through the control file
# artifacts/overnight/control, read every few seconds while a step runs and before each starts:
#     pause      stop the step going (as Ctrl+C would) and wait; it goes on where it stopped once the file says run
#     restart    stop the step going, rebuild the bot runner from the code checked out now, and go on as started
#     run        (or no file) go on
set -u -o pipefail
cd "$(dirname "$0")/.." || exit 1
args=("$@")

say() { echo "[$(date '+%Y-%m-%d %H:%M:%S')] $*"; }

control="artifacts/overnight/control"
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
trap 'say "stopped"; stop_step; exit 130' INT TERM HUP

# Runs the command as a step, watching the control file: interrupted is 1 if it stopped the step, else 0 and the
# step's own status is returned.
interrupted=0
watched() {
    interrupted=0
    setsid "$@" &
    step=$!
    while kill -0 "$step" 2>/dev/null; do
        case "$(wanted)" in
            pause | restart)
                say "the control file says $(wanted): stopping this step"
                stop_step
                interrupted=1
                return 0
                ;;
        esac
        sleep 5
    done
    wait "$step"
    local status=$?
    step=0
    return "$status"
}

# Does what the control file says before a step starts: waits while paused; restarts if asked.
obey() {
    case "$(wanted)" in
        pause)
            say "paused: write run into $control to go on"
            while [ "$(wanted)" = pause ]; do sleep 10; done
            obey
            ;;
        restart)
            say "restarting: rebuilding the bot runner from the code checked out now"
            echo run > "$control"
            exec bash scripts/wsl-overnight.sh "${args[@]}"
            ;;
    esac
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
    out="$(find artifacts/overnight -mindepth 1 -maxdepth 1 -type d -name '2*' 2>/dev/null | sort | tail -n 1)"
    [ -n "$out" ] && say "going on with $out (--fresh starts a new run)"
fi

say "building the bot runner (Release)"
dotnet build src/Bots/Zaturnava.BotRunner -c Release -p:UseArtifactsOutput=true \
    "-p:ArtifactsPath=$PWD/artifacts/wsl-release" -nologo 2>&1 | grep -E "error|Build succeeded" | sort -u \
    || { say "the build failed; stopping"; exit 1; }
runner=artifacts/wsl-release/bin/Zaturnava.BotRunner/release/Net.NowhereAtAll.Zaturnava.BotRunner
cycle=1
if [ -z "$out" ]; then
    out="artifacts/overnight/$(date +%Y%m%d-%H%M)"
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
    for ruleset in ${rulesets//,/ }; do
        rated="$out/$ruleset-$cycle.json"
        if [ -e "$rated" ]; then
            say "cycle $cycle, $ruleset: rated already, in $rated"
            continue
        fi
        # again from here, each time the control file stops a step: the tournament goes on where it stopped
        while true; do
            obey
            if [ -e "$rated.pairs.json" ] || [ -e "$rated.games" ]; then
                say "cycle $cycle, $ruleset: going on with its tournament"
            else
                say "cycle $cycle, $ruleset: Athena learns ($rounds rounds of $games games)"
                watched python3 -u scripts/athena-rounds.py "$runner" --ruleset "$ruleset" --rounds "$rounds" \
                    --games "$games" --folder "artifacts/overnight/athena/$ruleset" \
                    || say "ERROR: Athena's rounds failed; going on"
                [ "$interrupted" -eq 1 ] && continue
            fi
            say "cycle $cycle, $ruleset: Elo tournament ($games games)"
            watched python3 -u scripts/rate-bots.py "$runner" --ruleset "$ruleset" --games "$games" \
                --out "$rated" "${ship[@]}" \
                || say "ERROR: the tournament failed; going on"
            [ "$interrupted" -eq 1 ] && continue
            break
        done
        say "cycle $cycle, $ruleset: done"
    done
    cycle=$((cycle + 1))
done
say "done; ratings in $out"
