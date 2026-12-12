@echo off
rem Run the HTTP API sample bot (samples\HttpApiSampleBot) on Windows as an outside bot, waiting for invitations to
rem games people set up with it, and playing them, until stopped with Ctrl+C:
rem
rem     set ZATURNAVA_BOT_TOKEN=bot-...
rem     scripts\run-sample-bot.cmd [server]
rem
rem The token is your outside bot's: sign in on the page, open your profile, and register a bot under
rem "Your outside bots". The server defaults to the live one. Needs the .NET 10 SDK. For several bots at once, use
rem scripts/run-sample-bot.sh, with ZATURNAVA_BOT_TOKENS.
setlocal
if "%ZATURNAVA_BOT_TOKEN%"=="" (
    echo Set ZATURNAVA_BOT_TOKEN to your outside bot's token. 1>&2
    exit /b 2
)
set "SERVER=%~1"
if "%SERVER%"=="" set "SERVER=https://zaturnava.runasp.net/"
dotnet run --project "%~dp0..\samples\HttpApiSampleBot\HttpApiSampleBot.csproj" -- --server "%SERVER%" --wait
