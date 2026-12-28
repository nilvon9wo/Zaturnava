#!/usr/bin/env bash
# Checks Pythia's self-play (scripts/pythia-rounds.py) by the background run's bot runner, into throwaway folders
# under artifacts/reports, to see whether it plays at all and why not if it does not (2026-12-28: the background run
# marked her rounds done with no game kept).
# Usage: wsl -d Ubuntu -- bash scripts/wsl-pythia-check.sh [RULESET] [NETWORK]
#   with NETWORK (say artifacts/background/athena/RULESET/round-2.json), one short game by the runner itself, judged
#   by that network as the background run's rounds are, its errors shown
set -u
cd "$(dirname "$0")/.."
ruleset="${1:-chaturaji-2027}"
network="${2:-}"
runner=artifacts/wsl-release/bin/Zaturnava.BotRunner/release/Net.NowhereAtAll.Zaturnava.BotRunner
mkdir -p artifacts/reports/pythia-check
if [ "$network" = stale ]; then
    # a copy of Athena's last round there in a folder of its own, for the stale check to set aside, if it must
    trial=artifacts/reports/pythia-check/stale-trial
    mkdir -p "$trial"
    cp "artifacts/background/athena/$ruleset/round-2.json" "$trial/round-1.json"
    python3 -u -c "import sys; sys.path.insert(0, 'scripts'); import importlib; \
print(importlib.import_module('athena-rounds').set_aside_if_stale(['$runner', '--ruleset', '$ruleset'], '$trial'))"
    ls -R "$trial"
    exit 0
fi
if [ -n "$network" ]; then
    "$runner" --ruleset "$ruleset" --network "$network" --bots pythia,sage,pythia,sage --games 1 --max-steps 20 \
        --out artifacts/reports/pythia-check/network-game.jsonl 2>&1 | tail -n 40
    echo "exit code: ${PIPESTATUS[0]}"
    exit 0
fi
python3 -u scripts/pythia-rounds.py "$runner" --ruleset "$ruleset" --games 2 --jobs 1 --max-steps 60 \
    --athena "artifacts/reports/pythia-check/athena" --folder "artifacts/reports/pythia-check/pythia" 2>&1 | tail -n 30
