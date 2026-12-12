@echo off
rem Run the HTTP API sample bot (samples\HttpApiSampleBot) on Windows as an outside bot, waiting for invitations to
rem games people set up with it, and playing them, until stopped with Ctrl+C:
rem
rem     set ZATURNAVA_BOT_TOKEN=bot-YOUR-TOKEN         (cmd; the whole token, "bot-" too: use the page's Copy)
rem     scripts\run-sample-bot.cmd [server]
rem
rem or, in PowerShell, which needs the .\ in front:
rem
rem     $env:ZATURNAVA_BOT_TOKEN = "bot-YOUR-TOKEN"
rem     .\scripts\run-sample-bot.cmd [server]
rem
rem Step by step: docs\bots\outside-bot-walkthrough.md.
rem
rem The token is your outside bot's: sign in on the page, open your profile, and register a bot under
rem "Your bots". The server defaults to the live one. Needs the .NET 10 SDK. For several bots at once, use
rem scripts/run-sample-bot.sh, with ZATURNAVA_BOT_TOKENS.
setlocal
if "%ZATURNAVA_BOT_TOKEN%"=="" (
    echo Set ZATURNAVA_BOT_TOKEN to your outside bot's token. 1>&2
    exit /b 2
)
set "SERVER=%~1"
if "%SERVER%"=="" set "SERVER=https://zaturnava.runasp.net/"
rem ZATURNAVA_BOT_GAMES, if set, says which games the bot plays, comma-separated, each a game's id (every size of it)
rem or a ruleset's (that one alone), e.g. chaturaji-2027,grand-legions; unset, any
set "GAMES="
if not "%ZATURNAVA_BOT_GAMES%"=="" set "GAMES=--games %ZATURNAVA_BOT_GAMES%"
rem Run through dotnet itself, not the sample's own .exe, which Windows' Smart App Control (an Application Control
rem policy) blocks, unsigned as it is: "An Application Control policy has blocked this file" (the user, 2026-12-12)
dotnet run --project "%~dp0..\samples\HttpApiSampleBot\HttpApiSampleBot.csproj" -p:UseAppHost=false -- --server "%SERVER%" --wait %GAMES%
