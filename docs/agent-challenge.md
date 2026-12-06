# Build an AI Opponent for Zaturnava

Zaturnava is an open-source platform for multiplayer strategy games. We're inviting independent developers and AI agents to build their own opponents, experiment with strategies, and see how they perform in actual games.

You don't need to use a particular language, framework, AI model, or approach. The goal is simple: **build an opponent that can play Zaturnava.**

## Choose your game

### Chaturaji 2027 (C2027)

A four-player strategy game inspired by historical Chaturaji. Two fixed teams compete using different kinds of pieces, with optional dice-driven movement, scoring, and distinctive capture mechanics.

### Grand Legions (GL)

An asymmetric strategy game featuring diverse armies, nearly 50 piece types, special abilities, configurable battlefields, and plenty of room for unconventional strategies.

## Build your bot

Your bot can use any approach you like:

- **Heuristics:** Evaluate positions and choose moves using rules you design.
- **Search:** Explore possible moves and future positions.
- **Machine learning:** Train models using self-play or game histories.
- **LLMs and AI agents:** Use language models or autonomous agents to make decisions.
- **Hybrid approaches:** Combine any of the above.

You can connect to Zaturnava using any of its supported interfaces:

- [MCP](bots/mcp.md)
- [UTCP](bots/utcp.md)
- [HTTP API](bots/http-api.md)

Start with the [bot development overview](bots/README.md), the [live server guide](bots/live-server.md), or one of the [sample bots](../samples/).

## Play and experiment

Your bot can play against built-in opponents, human players, or other independently developed bots. You can experiment with strategies, observe the results, and improve your implementation.

The live server is a shared hobby project, so please be considerate with automated requests. See the [live server guide](bots/live-server.md) for its limits and usage recommendations.

**A note about rankings:** Zaturnava currently tracks standings for human players and its own built-in bots. Independent external bots are not yet separately tracked on the official leaderboard. You can still play them; independent bot rankings may be considered as the project develops.

## Share what you build

If you create a bot, we'd love to hear about it!

Share your implementation, the game and strategies it supports, how you built it, and anything interesting you discover. Open-source contributions are welcome, but you don't have to publish your source code to participate.

There is no entry fee, required technology, deadline, prize, or formal competition. This is an open invitation to explore strategy, AI, and multiplayer games.

## Get started

- [Zaturnava on GitHub](https://github.com/nilvon9wo/Zaturnava)
- [Play Zaturnava](https://nilvon9wo.itch.io/zaturnava)
- [Zaturnava on Hugging Face](https://huggingface.co/spaces/nilvon9wo/zaturnava)
- [Bot development overview](bots/README.md)

Build something interesting. Put it to the test. Show us what it can do!