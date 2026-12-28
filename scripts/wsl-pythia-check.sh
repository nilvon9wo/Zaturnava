#!/usr/bin/env bash
# One small round of Pythia's self-play (scripts/pythia-rounds.py) by the background run's bot runner, into throwaway
# folders under artifacts/reports, to see whether it plays at all and why not if it does not (2026-12-28: the
# background run marked her rounds done with no game kept).
# Usage: wsl -d Ubuntu -- bash scripts/wsl-pythia-check.sh [RULESET]
set -u
cd "$(dirname "$0")/.."
ruleset="${1:-chaturaji-2027}"
runner=artifacts/wsl-release/bin/Zaturnava.BotRunner/release/Net.NowhereAtAll.Zaturnava.BotRunner
python3 -u scripts/pythia-rounds.py "$runner" --ruleset "$ruleset" --games 2 --jobs 1 --max-steps 60 \
    --athena "artifacts/reports/pythia-check/athena" --folder "artifacts/reports/pythia-check/pythia" 2>&1 | tail -n 30
