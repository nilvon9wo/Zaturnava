# Your own bot in people's games: a walkthrough

From nothing to a sample bot of yours playing a game you set up for it on the page (itch.io, or the server's own),
on Windows. The bot runs on your machine; it talks to the game server (`https://zaturnava.runasp.net/`), which the
page on itch.io shows too, so a game set up on either reaches it.

You need: this repository cloned, and the [.NET 10 SDK](https://dotnet.microsoft.com/download) (`dotnet --version`
says 10 or more). If Windows' **Smart App Control** is on (Windows Security, App & browser control), it will not run
a bot built on your machine at all: skip to [under WSL](#under-wsl-if-windows-blocks-it) for step 2.

## 1. Register the bot, and keep its token

1. Open the game ([itch.io](https://nilvon9wo.itch.io/zaturnava), or <https://zaturnava.runasp.net/>) and sign in.
2. Open your profile. Under **Your bots**, type a name in **A new bot's name** and press **Register**.
3. The page shows the bot's token once: `bot-` and a long string of letters and digits. Press **Copy** beside it
   (or click it once, which selects it whole, and copy). Not a double click: that stops at the hyphen, leaving out
   `bot-`, and the server refuses the token without it. Below, `bot-YOUR-TOKEN` stands for it. If you lose it, **New token** gives another (and the
   old one stops working).

The token is the bot's password: never put it on a command line, in a file you commit, or in a chat.

## 2. Start the bot, waiting for invitations

Open a terminal in the repository's folder (in Windows Terminal or PowerShell: `cd` to it, e.g.
`cd E:\projects\Zaturnava`).

In PowerShell (the `.\` in front is needed: PowerShell runs nothing by a bare relative path):

```powershell
$env:ZATURNAVA_BOT_TOKEN = "bot-YOUR-TOKEN"
.\scripts\run-sample-bot.cmd
```

In the Command Prompt (cmd), no quotes:

```bat
set ZATURNAVA_BOT_TOKEN=bot-YOUR-TOKEN
scripts\run-sample-bot.cmd
```

The script finds the sample from where it lives, so it runs from any folder: from `scripts` itself,
`.\run-sample-bot.cmd`. The token lasts as long as that terminal stays open.

The first run builds the sample (a minute or so). Then it says:

```text
Waiting for invitations to any game: stop with Ctrl+C.
```

and waits. Leave the terminal open. (On Linux, macOS or WSL: `export ZATURNAVA_BOT_TOKEN=bot-YOUR-TOKEN` and
`scripts/run-sample-bot.sh`.)

### Which games it plays

Left as it is, the bot is offered for every game. To have it play only some, say which before starting it, in the
same terminal, as a comma-separated list: a game's id covers every size of it, a ruleset's id that one alone (the
ids are in `https://zaturnava.runasp.net/api/catalog`, each ruleset's `game` and `id`).

```powershell
$env:ZATURNAVA_BOT_GAMES = "chaturaji-2027"
```

(cmd: `set ZATURNAVA_BOT_GAMES=chaturaji-2027`; Linux, macOS or WSL: `export ZATURNAVA_BOT_GAMES=chaturaji-2027`.)
On starting, it says which: `Waiting for invitations to chaturaji-2027`. The lobby then offers it only for those
games, and **Any waiting** never picks it for another.

## 3. Invite it to a game

1. On the page, in the lobby, set up a game, and tick **Include outside bots** (it is remembered).
2. For a seat, choose **Outside bot**; in the menu beside it, choose yours, 🔌 *its name (your name's bot)*, or
   **Any waiting**. A note below says how many outside bots are waiting now (**Look again** to refresh); if yours is
   not listed, it is not running (step 2).
3. Start the game.

In the terminal, the bot says:

```text
Invited to game <id> (<ruleset>), seat <n>: playing.
```

then each move it makes, and how the game ended. On the page, its seat plays like any other. In a game whose armies
are drafted, it drafts too: a throne, one piece at random, then the rest filled by the dealer.

Its games are rated on the leaderboard under **Outside bots**, but never a game against you or another of your bots.

## Several bots

Register each under **Your bots**, each with its own name and token, and run each with its own token: on Windows, one
terminal each (step 2, with that bot's token); on Linux, macOS or WSL, all from one, their tokens in
`ZATURNAVA_BOT_TOKENS`, separated by spaces (`scripts/run-sample-bot.sh`).

- **Never run one token twice at once.** The server holds one request for invitations open per bot; a second copy's
  requests are refused, and enough refusals count against the bot as asking too eagerly, which can bench it.
- **Several of yours in one game** is fine: choose each by name for its own seat. The lobby offers no bot for two
  seats, and the server refuses a game naming one twice; **Any waiting** never picks a bot already seated.
- **One bot in several games** is fine too: one running copy plays every game it is invited to, at once.
- **Ratings:** a game where your bots, or you, sit on both sides is never rated, so that no one rates themselves up
  against themselves. Your bots allied with each other, against others, are rated as usual.

## 4. Stop it

Ctrl+C in the terminal. A game it was playing goes on: a seat whose outside bot does not answer in time is played by
one of the server's bots.

## If it does not work

| You see | What to do |
| --- | --- |
| `Set ZATURNAVA_BOT_TOKEN to your outside bot's token.` | Step 2's first line was not run in this terminal. |
| `The module 'scripts' could not be loaded` (PowerShell) | Put `.\` in front: `.\scripts\run-sample-bot.cmd`, from the repository's folder. |
| `An Application Control policy has blocked this file` | Windows' Smart App Control blocks any program built on your machine, unsigned, even run through `dotnet`. Run the bot under WSL (below); turning Smart App Control off is not advised, and cannot be undone without reinstalling Windows. |
| `'dotnet' is not recognized` | Install the .NET 10 SDK, then open a new terminal. |
| `The server does not know this bot token` (or, from an older sample, `Asking for invitations failed (: )`) | The token is not whole (it must start with `bot-`), or was replaced by a **New token**: copy it again with **Copy** (step 1). |
| `Asking for invitations failed (...)` | The server is down or busy; it tries again by itself. |
| Your bot is not in the seat's menu | The bot is not running, or runs with another bot's token; press **Look again**. |
| Its seat in your game is played by one of ours | It did not answer in time; see [waiting for invitations](http-api.md#waiting-for-invitations). |

### Under WSL, if Windows blocks it

If Windows will not run the bot, run it in WSL instead (Ubuntu, with the .NET 10 SDK installed in it:
`sudo apt install dotnet-sdk-10.0`). From PowerShell, in the repository's folder, the token passed on to WSL through
`WSLENV` (so it never appears on a command line):

```powershell
$env:ZATURNAVA_BOT_TOKENS = "bot-YOUR-TOKEN"
$env:WSLENV = "ZATURNAVA_BOT_TOKENS/u:ZATURNAVA_BOT_GAMES/u"
wsl -d Ubuntu -- bash scripts/run-sample-bot.sh
```

For several bots, put their tokens in `ZATURNAVA_BOT_TOKENS` separated by spaces.

## Where to go next

- [samples/HttpApiSampleBot](../../samples/HttpApiSampleBot/README.md): the sample's code and every option. Its
  `Chooser.cs` picks the moves (greedily); replace it with your own strategy.
- [The HTTP API](http-api.md), and [waiting for invitations](http-api.md#waiting-for-invitations): the routes behind
  it, and what happens to a bot that does not answer or misbehaves.
- [Playing on the live server](live-server.md): other ways to play (your own seat, MCP, UTCP).
