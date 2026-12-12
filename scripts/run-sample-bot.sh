#!/usr/bin/env bash
# Run the HTTP API sample bot (samples/HttpApiSampleBot) as one or more outside bots, each waiting for invitations
# to games people set up with it, and playing them, until stopped with Ctrl+C:
#
#     ZATURNAVA_BOT_TOKENS="FIRST-TOKEN SECOND-TOKEN" bash scripts/run-sample-bot.sh [server]
#
# Each token is one outside bot's: sign in on the page, open your profile, and register a bot under "Your bots"
# to get one; use it as the page shows it, nothing added. Tokens go in the environment, never on the command line, where others may see them. The server
# defaults to the live one, https://zaturnava.runasp.net/. Needs the .NET 10 SDK. From Windows, through WSL:
#
#     wsl -d Ubuntu -- env ZATURNAVA_BOT_TOKENS="YOUR-TOKEN" bash scripts/run-sample-bot.sh
#
# Run it from anywhere; it builds once, to artifacts/run-sample-bot/ (git-ignored), then starts one bot per token.
set -u
cd "$(dirname "$0")/.." || exit 1
server="${1:-https://zaturnava.runasp.net/}"
tokens="${ZATURNAVA_BOT_TOKENS:-${ZATURNAVA_BOT_TOKEN:-}}"
if [ -z "$tokens" ]; then
    echo "Set ZATURNAVA_BOT_TOKENS to your outside bots' tokens, separated by spaces." >&2
    exit 2
fi

project=samples/HttpApiSampleBot/HttpApiSampleBot.csproj
built=("-p:UseArtifactsOutput=true" "-p:ArtifactsPath=$PWD/artifacts/run-sample-bot")
dotnet build "$project" "${built[@]}" -v quiet || exit 1

pids=()
trap 'kill "${pids[@]}" 2>/dev/null' INT TERM
for token in $tokens; do
    ZATURNAVA_BOT_TOKEN="$token" dotnet run --no-build --project "$project" "${built[@]}" -- \
        --server "$server" --wait &
    pids+=("$!")
done
wait
