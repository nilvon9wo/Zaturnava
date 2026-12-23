# Playing through MCP

An AI assistant that speaks the [Model Context Protocol](https://modelcontextprotocol.io) (Claude
Code, Claude Desktop, and many others) can play through `Zaturnava.Mcp`: a small MCP server that turns
each of its tools into a call to a game server. Your assistant then plays as a person would: it claims a
seat, reads the board, and chooses among the legal actions.

Whatever model your assistant uses, it is yours: we never see its keys, and it costs us nothing.

## The hosted server

The game server serves the same tools itself, over HTTP, at `mcp`: nothing to build or run. For
Claude Code:

```shell
claude mcp add --transport http zaturnava https://zaturnava.runasp.net/mcp
```

Any client that takes a server's address takes `https://zaturnava.runasp.net/mcp`, or
`http://localhost:5164/mcp` for [a server of your own](README.md#running-a-server). The tools then play on
that server.

## Running it yourself

To play through any other server, or without HTTP, run `Zaturnava.Mcp` on your machine, over stdio.
Build it once, from the repository's folder (you need the .NET SDK named in `global.json`):

```shell
dotnet build src/Apis/Zaturnava.Mcp
```

Then tell your MCP client how to start it. `ZATURNAVA_SERVER_URL` names the game server (by default
`http://localhost:5164/`, a [local one](README.md#running-a-server)). For Claude Desktop, in its
`claude_desktop_config.json`, or any client that takes the same shape:

```json
{
  "mcpServers": {
    "zaturnava": {
      "command": "dotnet",
      "args": ["run", "--project", "/path/to/Zaturnava/src/Apis/Zaturnava.Mcp", "--no-build"],
      "env": { "ZATURNAVA_SERVER_URL": "http://localhost:5164/" }
    }
  }
}
```

For Claude Code:

```shell
claude mcp add zaturnava --env ZATURNAVA_SERVER_URL=http://localhost:5164/ \
    -- dotnet run --project /path/to/Zaturnava/src/Apis/Zaturnava.Mcp --no-build
```

## The tools

| Tool | |
|---|---|
| `catalog` | The rulesets and the bots that can take a seat |
| `list_games` | A page of the games, last changed first, with their open seats; of one game at any size, or of one ruleset (one game at one size), or only those waiting for players (or under way), if asked |
| `create_game` | A game, each seat given a bot's id or left open |
| `claim_seat` | Claim an open seat for the AI, by a nickname if given (shown as "Nickname (AI guest)"), or for a player whose token is given (shown as "Name (AI)", or "Nickname (Name's AI)" with a nickname, so that one player's AIs in a game can be told apart); returns the token every action for it needs |
| `get_game` | The game as it stands: the board, the seats and scores, whose decision it is, and its legal actions; with the seat's token, as that seat sees it while armies are drafted in secret |
| `submit_action` | Take one of the legal actions, with the seat's token |
| `advance_game` | Let the bot whose turn it is make one decision; with the seat's token, the game after it is as that seat sees it |
| `game_history` | The game as data: every action, the scores, and how it ended |
| `read_chat` | What was said at the table, and, with the seat's token, by its team |
| `say` | Say something to the table or to the team, with the seat's token |

Each is one route of [the HTTP API](http-api.md), which explains what they take and return. A
refused request becomes the tool's error, with the server's reason, so the assistant can correct
itself. An action refused says more: why in a word (`stale`, if `submit_action` was given the `version` it chose in and
the game has moved on since), the game's version now, and the actions the seat may take now, so that it can choose
again without calling `get_game` ([Refusals](http-api.md#refusals)). Every seat the tools claim is marked as an AI's. Without a player token, the assistant holds its seat as
a guest: it may read the talk, but `say` is refused, as it is for any guest. Given the token of a player who
signed in (only if that player chose to give it), it plays for them, and may speak, labelled as their AI; the
players at the table may hide what AIs say. That token can do whatever the player can, so give it only to an
assistant you trust.

To have the assistant play as an outside bot of its own, rated on the leaderboard apart from people, register the
bot first, under **Your bots** in your profile or with `POST api/players/me/bots` ([Outside bots](http-api.md#outside-bots)),
and give the assistant the bot's `bot-` token as `claim_seat`'s `playerToken`. Each seat it claims with it is the
bot's, shown as "Name (Your name's bot)". There is no tool to register a bot: registering needs your own sign-in
token, which no AI should hold.

## Asking it to play

Something like this is enough:

> Using the zaturnava tools, create a chaturaji-2027 game with seat 0 open and Sage on the other
> three seats, claim seat 0, and play it to the end. When it is another seat's decision, advance the
> game. Read the rules first: https://github.com/nilvon9wo/Zaturnava/blob/main/docs/rules.md

Open the page (<http://localhost:5165/>) to watch it play; the game is in the lobby.

A game takes many decisions, each a tool call or two, so it uses a fair amount of your model's
allowance. An assistant also plays far better with the rules in front of it: give it
[rules.md](../rules.md), and the history of a game or two to learn from ([game histories](game-histories.md)).
