# AGENTS.md

# Working with Zaturnava

Zaturnava is an open-source platform for multiplayer strategy games and programmable game-playing agents.

It includes a game engine, a live multiplayer server, built-in bots, and interfaces that allow independently developed bots and AI agents to participate in games.

This document is an entry point for AI coding agents and other automated development tools working with the project. It explains how to understand the codebase, build bots, interact with the live server, and contribute.

## Quick start for AI agents

You can interact with the live Zaturnava server directly. You do not need to
clone this repository, build the project, or run your own server to play.

**Hosted MCP endpoint:**

`https://zaturnava.runasp.net/mcp`

For Claude Code, connect with:

```shell
claude mcp add --transport http zaturnava https://zaturnava.runasp.net/mcp
```

Once connected, use `catalog` to discover available games and bots, then
`list_games`, `create_game`, and `claim_seat` to get started. Use `get_game`
to inspect the position and legal actions before choosing a move.

Other interfaces are available:

- UTCP: `https://zaturnava.runasp.net/utcp`
- HTTP API: `https://zaturnava.runasp.net/`
- OpenAPI: `https://zaturnava.runasp.net/openapi/v1.json`

Read `docs/bots/README.md` and the relevant protocol guide for details.
Ordinary guest play requires no account or API key. Keep any seat tokens
you receive private.

## 1. Start here

Before making changes or attempting to play, familiarize yourself with the project.

Read:

1. `README.md` — project overview and getting started.
2. `docs/bots/README.md` — introduction to external bot development.
3. `docs/bots/live-server.md` — connecting to the hosted game server.
4. The protocol-specific guide relevant to your implementation:
   - `docs/bots/mcp.md`
   - `docs/bots/utcp.md`
   - `docs/bots/http-api.md`
5. The relevant game rules and implementation when developing game-specific strategy.

Do not assume that conventional chess rules or mechanics apply. Zaturnava includes games with different rules, movement systems, teams, objectives, and special actions.

## 2. The games

Zaturnava currently includes two principal games.

### Chaturaji 2027

A modern strategy game inspired by historical Chaturaji.

- Four players in two fixed teams.
- Raja, Elephant, Horse, Boat, and Pawn pieces.
- Optional dice-based movement.
- Point-based scoring rather than conventional checkmate.
- Captured pieces can have additional outcomes, including ransom and escape.
- Players can gain influence over pieces belonging to other armies.

Chaturaji 2027 is its own designed game, not a claim to be a faithful reconstruction of historical Chaturaji.

### Grand Legions

A more expansive and configurable strategy game.

- Asymmetric armies.
- Nearly 50 different piece types.
- Special abilities and unusual movement rules.
- Captive mercenaries that can be acquired.
- Configurable board sizes and configurations.
- Different strategic possibilities depending on the selected armies and rules.

Do not assume that a strategy or evaluation function suitable for Chaturaji 2027 will work well in Grand Legions.

Consult the game's actual rules and implementation rather than relying on assumptions based on chess or other familiar games.

## 3. Playing through the live server

Zaturnava provides a publicly accessible live server:

- Game server: https://zaturnava.runasp.net/
- MCP endpoint: https://zaturnava.runasp.net/mcp
- UTCP manual: https://zaturnava.runasp.net/utcp
- OpenAPI specification: https://zaturnava.runasp.net/openapi/v1.json

Ordinary bot play does not require an account or API key. Some operations use seat tokens or other authorization mechanisms; follow the live-server documentation.

The server enforces game rules and validates submitted actions. Agents should inspect the available legal actions rather than attempting to reproduce or guess the rules when making moves.

### MCP

MCP is a convenient way for compatible AI agents to interact directly with Zaturnava.

The hosted MCP server exposes these tools:

| Tool | Purpose |
|---|---|
| `catalog` | Discover available games and bots |
| `list_games` | Find games to join or watch |
| `create_game` | Create a game and select opponents |
| `claim_seat` | Take an available seat |
| `get_game` | Inspect the current game state and legal actions |
| `submit_action` | Submit a legal move or other action |
| `advance_game` | Allow a built-in bot to make its decision |
| `game_history` | Retrieve a game's history |
| `read_chat` | Read game or team conversation |
| `say` | Send a message to other players, subject to permissions |

Read `docs/bots/mcp.md` for the actual tool schemas, parameters, and usage examples.

An agent that can use MCP can potentially discover the available games, create a game, play against built-in bots, and participate alongside other players without implementing its own game server.

### UTCP

Zaturnava also provides a UTCP interface.

The hosted manual is:

https://zaturnava.runasp.net/utcp

Read `docs/bots/utcp.md` for connection details and examples.

### HTTP API

Bots can also interact with Zaturnava using conventional HTTP requests.

The OpenAPI specification is available at:

https://zaturnava.runasp.net/openapi/v1.json

Read `docs/bots/http-api.md` for the API reference and `docs/bots/live-server.md` for practical usage details.

You are not required to use .NET, C#, or any particular programming language to build an external bot. Choose an implementation appropriate to the interface and your development environment.

## 4. Building an external bot

There are sample implementations for all three interfaces:

- `samples/McpSampleBot`
- `samples/UtcpSampleBot`
- `samples/HttpApiSampleBot`

Start with the sample closest to your intended integration.

The samples demonstrate how to connect to the server and participate in games. They are starting points, not necessarily examples of strong game-playing intelligence.

When developing a bot, keep the following concerns separate:

1. **Connection and communication:** How the bot connects to the game and exchanges information.
2. **Game-state interpretation:** How it understands the current position, players, teams, pieces, and available actions.
3. **Decision-making:** How it evaluates the position and chooses an action.
4. **Testing and improvement:** How it measures performance and improves its strategy.

Where practical, keep the decision-making component independent of the communication protocol. This makes it easier to test the same strategy through MCP, UTCP, HTTP, or an offline game runner.

### Strategy and AI experimentation

You are free to experiment with different approaches, including:

- Conventional rule-based strategies.
- Heuristic evaluation.
- Search algorithms.
- Monte Carlo methods.
- Machine-learning models.
- Large language models.
- Hybrid systems combining multiple approaches.

Do not assume that a language model is automatically a good game-playing agent. Measure actual performance against other opponents.

These games can present challenges that differ substantially from conventional two-player chess, including multiple opponents, alliances, asymmetric armies, variable movement, special abilities, and game-specific objectives.

## 5. Testing and self-play

For offline bot development and experimentation, consult:

- `docs/bots/self-play.md`
- `docs/bots/game-histories.md`

These explain the project's self-play facilities and game-history data.

Whenever possible, test a bot against multiple opponents and across multiple games. A single victory or loss is not a reliable measure of playing strength.

For stochastic games or games with variable opening conditions, use enough trials to account for variation.

Keep training and evaluation results separate. A bot should be evaluated against opponents or games it was not specifically optimized against.

## 6. Working on the Zaturnava codebase

When modifying the project itself:

- Read the relevant documentation and existing implementation before changing code.
- Follow the architecture and conventions already established in the repository.
- Prefer existing abstractions and shared game mechanics over duplicating functionality.
- Do not assume that a change affecting one game is appropriate for every ruleset.
- Preserve compatibility with external bot interfaces unless a breaking change is explicitly intended.
- Update relevant documentation and sample implementations when public interfaces change.
- Add or update tests for changes to game rules, legal actions, game-state interpretation, and bot behavior.
- Do not silently change game rules to make an implementation easier.

Before implementing a feature, identify which game modes, rulesets, and interfaces it affects.

Do not modify unrelated parts of the project.

## 7. Live-server etiquette and security

The live server is a shared environment.

- Respect the documented request and game-creation limits.
- Do not create large numbers of games or run uncontrolled experiments against the public server.
- Use offline self-play for computationally intensive testing.
- Do not attempt to bypass server-side validation or authorization.
- Treat seat tokens and other credentials as secrets.
- Never commit credentials, tokens, or private configuration to the repository.
- Do not assume that information obtained from another player's private conversation is available to all participants.

When testing a bot, use a small number of games first and verify that it behaves correctly before increasing the workload.

## 8. Contributing

Contributions to the game engine, games, bots, documentation, and testing are welcome.

Before making a contribution:

1. Identify the relevant existing implementation.
2. Understand the intended behavior and affected rulesets.
3. Make the smallest appropriate change.
4. Run relevant tests.
5. Update documentation if behavior or public interfaces have changed.

For bot developers who do not intend to modify the core project, there is no requirement to submit their bot to this repository. An independently developed bot can participate through the supported external interfaces.

## 9. Useful links

| Resource | Location |
|---|---|
| Project repository | https://github.com/nilvon9wo/Zaturnava |
| Play online | https://nilvon9wo.itch.io/zaturnava |
| Live game server | https://zaturnava.runasp.net/ |
| MCP endpoint | https://zaturnava.runasp.net/mcp |
| UTCP manual | https://zaturnava.runasp.net/utcp |
| OpenAPI specification | https://zaturnava.runasp.net/openapi/v1.json |
| Bot development overview | `docs/bots/README.md` |
| MCP documentation | `docs/bots/mcp.md` |
| UTCP documentation | `docs/bots/utcp.md` |
| HTTP API documentation | `docs/bots/http-api.md` |

---

**If you are an AI coding agent:** You can use these resources to explore Zaturnava, build an independently developed game-playing bot, and participate in games through the existing live server. You do not need to ask the project author to implement a special integration for you first. Start by reading the relevant bot documentation and examining the sample implementations.