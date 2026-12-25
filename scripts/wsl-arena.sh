#!/usr/bin/env bash
# Plays an arena (scripts/arena.py) under WSL with the Release bot runner the background run builds: a challenger
# against a baseline, in paired games, kept as they end, saying how far it has got every five minutes.
#
#     wsl -d Ubuntu -- bash scripts/wsl-arena.sh REQUEST.json [--out results.json] [--keep folder] [--jobs N]
#
# REQUEST.json as queued for the background run, e.g. {"bots": ["sage-trap-wary", "sage"], "ruleset":
# "grand-legions-medium", "games": 400}. Builds the runner first if it is not there; while the background run is
# going, queue the request in artifacts/background/queue instead, so that the two do not fight over the processor.
set -u
cd "$(dirname "$0")/.." || exit 1
runner=artifacts/wsl-release/bin/Zaturnava.BotRunner/release/Net.NowhereAtAll.Zaturnava.BotRunner
if [ ! -x "$runner" ]; then
    dotnet build src/Bots/Zaturnava.BotRunner -c Release -p:UseArtifactsOutput=true \
        "-p:ArtifactsPath=$PWD/artifacts/wsl-release" -nologo || exit 1
fi
# "botAssembly": "self" names the challengers' assembly (tests/Bots/Zaturnava.BotRunner.Test, Challengers.cs),
# built in Release as the arena test was; built every time, so that a challenger added since is in it (2026-12-12:
# tactician-trap-wary, queued before it was built); the build does nothing if nothing changed
challengers=artifacts/wsl/bin/Zaturnava.BotRunner.Test/release/Net.NowhereAtAll.Zaturnava.BotRunner.Test.dll
if grep -q '"botAssembly": *"self"' "$1"; then
    dotnet build tests/Bots/Zaturnava.BotRunner.Test -c Release -p:UseArtifactsOutput=true \
        "-p:ArtifactsPath=$PWD/artifacts/wsl" -nologo || exit 1
fi
exec python3 -u scripts/arena.py "$runner" "$@" --self-assembly "$challengers"
