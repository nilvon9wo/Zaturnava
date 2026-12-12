#!/usr/bin/env bash
# Whether the overnight run (scripts/wsl-overnight.sh) is alive and working, read from the processes themselves, so
# that a long silence can be told apart from a stall without its terminal (the user, 2026-12-12: "This process should
# be something you can check"). It changes nothing: it lists the run and every process under it, with how long each
# has run and the CPU time it has used, samples that CPU time twice a few seconds apart to say whether the step is
# working or idle, and shows the control file and the arena queue.
#
#     wsl -d Ubuntu -- bash scripts/wsl-overnight-status.sh [seconds to sample, default 10]
set -u -o pipefail
cd "$(dirname "$0")/.." || exit 1
sample="${1:-10}"

say() { echo "[$(date '+%Y-%m-%d %H:%M:%S')] $*"; }

runs="$(pgrep -f 'bash scripts/wsl-overnight.sh' || true)"
if [ -z "$runs" ]; then
    say "the overnight run is NOT running"
else
    for run in $runs; do
        say "the overnight run is running: process $run, for $(ps -o etime= -p "$run" | tr -d ' ')"
    done
fi

echo "control file: $(tr -d '[:space:]' < artifacts/overnight/control 2>/dev/null || echo '(none: run)')"
echo "queued arenas: $(find artifacts/overnight/queue -maxdepth 1 -name '*.json' -printf '%f ' 2>/dev/null)"
[ -e artifacts/arena/request.json ] && echo "arena request in play: $(tr -d '\n' < artifacts/arena/request.json)"
echo "latest done: $(ls -t artifacts/overnight/queue/done 2>/dev/null | head -n 1)"
echo "latest failed: $(ls -t artifacts/overnight/queue/failed 2>/dev/null | head -n 1)"
[ -n "$runs" ] || exit 0

# Every process under the run: its own, its step's, and theirs.
descendants() {
    local child
    for child in $(pgrep -P "$1"); do
        echo "$child"
        descendants "$child"
    done
}
tree=""
for run in $runs; do tree="$tree $(descendants "$run")"; done
tree="$(echo $tree)"
if [ -z "$tree" ]; then
    say "no step is running under it (between steps, waiting, or paused)"
    exit 0
fi

echo
echo "processes under it (elapsed, CPU time, command):"
ps -o pid=,etime=,time=,args= -p "${tree// /,}" | cut -c 1-200

# The CPU time, in clock ticks, of every process under the run, now.
ticks() {
    local total=0 pid fields
    for pid in $tree; do
        [ -r "/proc/$pid/stat" ] || continue
        # utime and stime, the 14th and 15th fields after the command, which may hold spaces
        fields="$(sed 's/^.*) //' "/proc/$pid/stat")"
        total=$((total + $(echo "$fields" | awk '{ print $12 + $13 }')))
    done
    echo "$total"
}
before="$(ticks)"
sleep "$sample"
after="$(ticks)"
hz="$(getconf CLK_TCK)"
used=$(( (after - before) * 100 / hz ))
echo
if [ "$used" -gt 0 ]; then
    say "WORKING: the step used $((used / 100)).$(printf '%02d' $((used % 100))) s of CPU in the last ${sample} s"
else
    say "IDLE: the step used no CPU in the last ${sample} s (waiting, or stuck)"
fi
