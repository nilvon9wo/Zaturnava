@echo off
rem The perpetual background run: holds the arenas queued and the bots' tournaments, and trains the AI (Athena's
rem networks and Sage's weights), at the lowest priority, so that it yields to anything else the computer is doing.
rem Double-click this file, or type run-in-background in a terminal in this folder. No switches are needed.
rem Stop it any time with Ctrl+C or by closing the window; started again, it goes on where it stopped.
rem From elsewhere (another terminal, or Claude): write pause, run, restart or stop into artifacts\background\control.
rem Arenas queued as artifacts\background\queue\*.json are played first, in name order: details in the script.
rem Ratings, networks and weights it ships land in src\Bots\Zaturnava.Bots for the next commit; details:
rem scripts\wsl-background.sh.
cd /d "%~dp0"
wsl -d Ubuntu -- nice -n 19 bash scripts/wsl-background.sh %*
pause
