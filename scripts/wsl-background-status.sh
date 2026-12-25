#!/usr/bin/env bash
# Whether the background run (scripts/wsl-background.sh) is alive and working, read from the processes themselves, so
# that a long silence can be told apart from a stall without its terminal (the user, 2026-12-12: "This process should
# be something you can check"). It changes nothing: it lists the run and every process under it, with how long each
# has run and the CPU time it has used, samples that CPU time twice a few seconds apart to say whether the step is
# working or idle, and shows the control file and the arena queue.
#
#     wsl -d Ubuntu -- bash scripts/wsl-background-status.sh [seconds to sample, default 10]
#
# Or it waits for a queued arena to end, so that a watcher run in the background is told the moment it does: it
# returns when the arena's results are in done, or the arena is in failed or cancelled, or the run is gone, or the
# hours given (default 12) have passed, and prints which.
#
#     wsl -d Ubuntu -- bash scripts/wsl-background-status.sh --wait <arena number or name> [hours, default 12]
set -u -o pipefail
cd "$(dirname "$0")/.." || exit 1

say() { echo "[$(date '+%Y-%m-%d %H:%M:%S')] $*"; }

if [ "${1:-}" = "--wait" ]; then
    arena="${2:?the arena number or name to wait for}"
    deadline=$(( $(date +%s) + ${3:-12} * 3600 ))
    queue=artifacts/background/queue
    while :; do
        for found in "$queue"/done/"$arena"*.results.json "$queue"/failed/"$arena"*.json \
            "$queue"/cancelled/"$arena"*.json; do
            if [ -e "$found" ]; then
                say "arena $arena ended: $found"
                [ "${found%.results.json}" != "$found" ] && cat "$found"
                exit 0
            fi
        done
        if ! pgrep -f 'bash scripts/wsl-background.sh' > /dev/null; then
            say "the background run is NOT running; arena $arena has not ended"
            exit 3
        fi
        if [ "$(date +%s)" -ge "$deadline" ]; then
            say "arena $arena has not ended in ${3:-12} hours"
            exit 4
        fi
        sleep 60
    done
fi
sample="${1:-10}"

runs="$(pgrep -f 'bash scripts/wsl-background.sh' || true)"
if [ -z "$runs" ]; then
    say "the background run is NOT running"
else
    for run in $runs; do
        say "the background run is running: process $run, for $(ps -o etime= -p "$run" | tr -d ' ')"
    done
fi

echo "control file: $(tr -d '[:space:]' < artifacts/background/control 2>/dev/null || echo '(none: run)')"
echo "queued arenas: $(find artifacts/background/queue -maxdepth 1 -name '*.json' -printf '%f ' 2>/dev/null)"
[ -e artifacts/arena/request.json ] && echo "arena request in play: $(tr -d '\n' < artifacts/arena/request.json)"
echo "latest done: $(ls -t artifacts/background/queue/done 2>/dev/null | head -n 1)"
echo "latest failed: $(ls -t artifacts/background/queue/failed 2>/dev/null | head -n 1)"
echo "latest cancelled: $(ls -t artifacts/background/queue/cancelled 2>/dev/null | head -n 1)"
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

# Why a step may use less CPU than it could: each process's state (R running, S sleeping, D waiting on the disk),
# memory and threads; and the machine's load, cores, memory and swap, as WSL sees them.
echo
echo "state, memory and threads of each (pid, state, resident MB, threads, command):"
for pid in $tree; do
    [ -r "/proc/$pid/status" ] || continue
    awk -v pid="$pid" '/^State:/ { state = $2 } /^VmRSS:/ { mb = int($2 / 1024) } /^Threads:/ { threads = $2 }
        END { printf "%s %s %s MB %s threads ", pid, state, mb, threads }' "/proc/$pid/status"
    tr '\0' ' ' < "/proc/$pid/cmdline" | cut -c 1-80
done
# The threads of the process using the most CPU: how many are in each state, and the busiest, with what each waits on
# (the kernel's wait channel), to tell games played in parallel from one thread working and the rest waiting.
busiest="$(ps -o pid= --sort=-time -p "${tree// /,}" | head -n 1 | tr -d ' ')"
if [ -n "$busiest" ] && [ -d "/proc/$busiest/task" ]; then
    echo "threads of $busiest by state: $(cat /proc/"$busiest"/task/*/stat 2>/dev/null | sed 's/^.*) //' \
        | awk '{ print $1 }' | sort | uniq -c | tr '\n' ' ')"
    echo "its busiest threads (tid, state, CPU s, waiting in):"
    for task in /proc/"$busiest"/task/*; do
        fields="$(sed 's/^.*) //' "$task/stat" 2>/dev/null)" || continue
        echo "$(basename "$task") $(echo "$fields" | awk -v hz="$(getconf CLK_TCK)" '{ printf "%s %d", $1, ($12 + $13) / hz }') $(cat "$task/wchan" 2>/dev/null)"
    done | sort -k 3 -n -r | head -n 8
fi
echo "load (1, 5, 15 min): $(cut -d ' ' -f 1-3 /proc/loadavg); cores: $(nproc)"
free -m | awk 'NR > 1 { printf "%s %s MB used of %s MB\n", $1, $3, $2 }'
