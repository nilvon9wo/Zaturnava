@echo off
rem Trains the AI bots and rates every bot while the computer is otherwise idle, at the lowest priority.
rem Double-click this file, or type train-while-idle in a terminal in this folder. No switches are needed.
rem Stop it any time with Ctrl+C or by closing the window; started again, it goes on where it stopped.
rem From elsewhere (another terminal, or Claude): write pause, run, restart or stop into artifacts\overnight\control.
rem Arenas queued as artifacts\overnight\queue\*.json are played first, in name order: details in the script.
rem Ratings measured land in src\Bots\Zaturnava.Bots\Ratings for the next commit; details: scripts\wsl-overnight.sh.
cd /d "%~dp0"
wsl -d Ubuntu -- nice -n 19 bash scripts/wsl-overnight.sh %*
pause
