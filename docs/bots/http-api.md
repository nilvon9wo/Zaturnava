# The HTTP API

Everything a client can do, in any language: JSON over HTTP, no account, no key. To play on the live server,
start with [the live server](live-server.md). The browser page
and the MCP server use these same routes. The server's address below is a local one,
`http://localhost:5164/` ([running a server](README.md#running-a-server)); the routes are relative to
it. Names in JSON are camelCase. The server's own address (and `api`) answers with where to go from there,
and `openapi/v1.json` describes every route as [OpenAPI](https://www.openapis.org/), for tools that generate
clients. `reference/v1` shows the same as a page, where each route can be tried from the browser. The live
server is at `https://zaturnava.runasp.net/`.

## Routes

| | Request | Reply |
|---|---|---|
| What the server hosts | `GET api/catalog` | The rulesets (with their seats' names, and the game each plays, by `game` id and `gameName`, at which `size`, if the game is played at several) and the bots, by id |
| What a ruleset whose board may be sized recommends at a size | `GET api/rulesets/{id}/budget?width=&height=&kingdomWidth=&kingdomDepth=` | `{"draftBudget": ..., "draftBudgetLimit": ..., "recommendedStartingPoints": ...}`, as a game there is dealt; `400` for a size it is not played at, `404` for no such ruleset |
| The games | `GET api/games`, filtered and paged ([below](#listing-games)) | A page of games, last changed first, each with its id, its open seats, who plays each seat (`open`, a bot's id, or for a person, the name they signed in with, `deleted player`, `guest` or `Nickname (guest)`), whether it is over; and how many games match in all |
| Create a game | `POST api/games` | `201`, `{"gameId": "..."}` |
| Claim a seat | `POST api/games/{id}/seats/{seat}`, with a player token or none, and a guest's nickname or none | `{"token": "..."}` |
| Say anew who holds a seat | `PUT api/games/{id}/seats/{seat}`, with a player token or none, and the seat's token and a guest's nickname or none | `204` |
| Take back your own seat, from any device | `POST api/games/{id}/seats/{seat}/take-back`, with the token of the player who claimed it (not for a seat their AI plays); the seat's old token holds it no more | `{"token": "..."}` |
| Take a seat over from a bot | `POST api/games/{id}/seats/{seat}/take-over`, as a claim: with a player's token, or as a guest with `{"nickname": "...", "aliasToken": "..."}`; the bot plays it no more, whoever took it does, for the rest of the game | `{"token": "..."}`; `409` if no bot plays it, the game is over, or the player holds a seat there already; `403` for a guest at a game for players signed in only |
| A game | `GET api/games/{id}`, with a seat's token or none | The game as it stands ([the view](#the-view)), as that seat sees it |
| Act | `POST api/games/{id}/actions`, with the seat's token | The game after it |
| Let a bot (or a timer) decide | `POST api/games/{id}/advance`, with a seat's token or none | The game after one decision |
| Fill the open seats with bots | `POST api/games/{id}/fill`, with a seat's token | The game, begun if a bot was free for each seat |
| Have a bot play for someone away | `POST api/games/{id}/replace`, with a seat's token | The game, the seat a bot's if one was free |
| A game's history | `GET api/games/{id}/history` | [Game histories](game-histories.md) |
| The finished games' histories, a page at a time | `GET api/history?page={n}&pageSize={m}` (both optional: page 1 of 20; at most 100 a page) | A list of them, the newest change first, as `api/games?over=true` pages them; a game its rules no longer replay is left out, so a page may hold fewer. Read pages up to that listing's `total` divided by the page size |
| Who stands highest at a game | `GET api/leaderboards/{game}`, by the catalog's `game` id | Up to 1000 players signed in, best first: each one's `place`, `name`, `elo` (moved only by games whose players stayed the same throughout, with no guest and no player at several seats, their AIs' too), `experience`, `points` (their own, in every game finished, counted from 2026-11-07), and games `won`, `lost` and `drawn`, and `abandoned`: games not over, with no guest at them, that have waited a day or more for their move; and `playerId`, whose profile is at `api/players/{playerId}` |
| Which bots stand highest | `GET api/leaderboards/{game}/bots` | Up to 1000 of the server's bots, most games won first, then fewest lost: each one's `place`, `name`, `botId`, `elo` (the mean of its ratings at the game's sizes, from games between the bots; 1500 if it has none), `points`, games `won`, `lost` and `drawn` (each seat it played counting), and `wonAgainstPeople`, `lostAgainstPeople` and `drawnAgainstPeople`, the games in which every seat not on its team was a person's, not a bot's or an AI's (counted from 2026-11-07) |
| What was said at the table | `GET api/games/{id}/chat?after={n}`, with a seat's token or none | [The talk](#talk-at-the-table) since message `n` |
| Say something | `POST api/games/{id}/chat`, with the seat's token | The message, numbered |

### Listing games

`GET api/games` takes, each optional: `game` (a game's id, as the catalog gives each ruleset's `game`: its games at
every size), `ruleset` (a ruleset's id: one game at one size), `open` (`true` for only games waiting for players to
take an open seat, `false` for only those under way), `peopleOnly` (`true` for only games with no bot at a seat, `false` for only those
with one), `over` (`true` or `false`), `preview` (`true` for only games of preview rulesets, `false` for only the
others), `players` (who must be at the game, in any seats, separated by commas: `Bob,Jo*,open` lists the games Bob
and a Jo-something both play with a seat open; each a person's name, a bot's name or id, `open` or `person`, `*`
for any letters, case not counting, a name matching with or without what follows it in brackets, as `Bob` matches
`Bob (guest)`), `player` (a player's id, as a game's `playerIds` gives it: only games where they hold a seat they
claimed signed in; the game page's **Mine**), `page` (from 1) and `pageSize` (20 if left out, at most 100). A filter left out does not filter. A preview
ruleset, marked `"isPreview": true` in the catalog, is playable but not yet ready for everyone (Grand Legions, for
now): the game page neither offers nor lists its games unless the player chooses to show previews. For example, `GET api/games?ruleset=chaturaji-2027&open=true&over=false` lists the games of
Chaturaji 2027 a player may still join. The reply:

```json
{ "games": [ { "id": "...", "rulesetId": "chaturaji-2027", "openSeats": [2], "isOver": false,
    "created": "2026-11-04T09:30:00+00:00", "lastChanged": "2026-11-04T12:05:00+00:00" } ],
  "total": 31, "page": 1, "pageSize": 20 }
```

Each game is listed as last saved, so listing is quick however many games there are, newest change first.
`created` and `lastChanged` say when it was created and when it last changed (a move, or a seat taken); a game
from before these were kept has neither. `awaySeats` lists the seats away, in order: a person's whose turns have
passed while they were away, until they say they are back; empty for a game not saved since this was kept.

A game is created with its ruleset and, for each seat in order, the id of the bot that plays it, or
`null` to leave the seat open:

```json
{ "rulesetId": "chaturaji-2027", "bots": [null, "sage", "sage", "sage"] }
```

With `"isForPlayers": true`, the seats are only for players signed in: a guest's claim of an open one, or taking one
over from a bot, is refused (`403`), and the game's listing says `"isForPlayers": true` while any is open. The game itself says
`"isForPlayers": true` for good, its seats taken or not, so that a client playing it again can ask the same.

Claiming an open seat returns its **token**, once: the server keeps only its hash, and nothing else
can act for the seat. Send it with every action, as `Authorization: Bearer {token}`. A seat is the
whole of what a token holds. A player who has [signed in](#signing-in) may send their player token with the
claim, as `Authorization: Bearer {player token}`: the seat then shows their name to everyone at the table. A player
token that stands for no one (signed out, or the account deleted) is refused (`403`), rather than taken as a guest's.
Without one, the seat is a guest's, shown as `guest`; or, if the claim's body gives a nickname (at most 20
characters, `{"nickname": "Ada"}`), as `Ada (guest)`, so that no guest passes for a player who signed in. A
nickname a player goes by, or another guest holds as [their name for the visit](#a-guests-name-for-the-visit), is
refused (`409`); the guest who holds it sends its token too, `{"nickname": "Ada", "aliasToken": "..."}`
(Proposed). The body may be left out. A guest may read the table's talk, and their team's, but not speak.

Whoever signs in, or chooses a nickname, after taking a seat may say so there: `PUT` to the seat, with the player
token as above, or none, and the seat's token in the body (`{"token": "...", "nickname": "Ada"}`, with the
`"aliasToken"` too, as a claim, for a name held). The seat is then
shown as a claim made so would show it; a token that does not hold the seat is refused (`403`). Whether an AI plays
the seat stays as claimed.

A program playing a seat for an AI (a language model, say, rather than a bot of the server's own) says so with
`"isAi": true` in the claim's body (`{"nickname": "Hal", "isAi": true}`). The seat is then shown as an AI's:
`Ada (AI)` for a player's AI, `Hal (AI guest)` or `AI guest` for a guest's, and `isAi` is set on it in the view.
An AI keeps the nickname it gives even when it plays for a player, shown as `Sage (Ada's AI)`: so one player may
seat several AIs in a game, each telling itself apart. (A game where a player meets their own AIs, or their AIs meet
each other, moves no Elo.)
An AI whose claim carried a player's token speaks at the table as that player's seat would, labelled as an AI;
a guest's AI only reads. Players at the table may hide what AIs say.

## Playing

A game begins once every seat is taken: until the last open seat is claimed, nothing may be played, no bot
moves, and `legalActions` is empty. The claim that takes the last seat begins it.

If no one comes, those already seated need not wait for ever (Proposed). Once a minute has passed since the game
last changed, the first person to have taken a seat may fill the open seats with bots: `POST api/games/{id}/fill`,
with their seat's token. Once twice that has passed, anyone seated may. Each open seat gets a bot not already at
the table, chosen at random; a seat for which none is left stays open. While seats wait, `vacancy` in the view
says who may fill them and when (`firstArrival`, the first to arrive's seat; `secondsUntilFirst` and
`secondsUntilAnyone`). Filling too soon is refused (`409`), and by someone not seated (`403`).

A player may also leave in the middle of a game. Once the vote on waiting for them is open (see `away` in
[the view](#the-view)), a voter may have a bot play their seat for the rest of the game (Proposed):
`POST api/games/{id}/replace`, with the voter's seat token. The first person to have taken a seat
(`away.firstArrival`, most often whoever set the game up) may do so at once. In case they have gone too, any other
voter may once `away.secondsUntilAnyoneReplaces` have run out (five minutes after the vote opened, by default). The
seat gets a bot not already at the table, chosen at random; if none is left, the game stays as it is. Asking too
soon, or while no one is away, is refused (`409`), and so is asking without a seat (`403`). The player replaced may
not take the seat back.

The server never acts by itself; a client moves the game along. A game waits on its **deciding
seat** (`decidingSeat` in the view; `null` once the game is over):

1. If it is your seat, choose one of `legalActions` and post it back, as it came.
2. If a bot plays it, post `advance` with the `version` you saw, `{"version": 12}`, and the bot makes
   one decision. If the game has moved on meanwhile (someone else advanced it), nothing happens; read
   it again.
3. If a person plays it, wait, and read the game again in a second or two. There is no push channel
   yet: the page polls too.

A loop, then:

```text
claim a seat -> token
loop:
    view = GET api/games/{id}
    if view.outcome: done
    if view.decidingSeat == my seat: POST api/games/{id}/actions (one of view.legalActions), with token
    else if that seat is a bot's (view.seats[decidingSeat].controller == "bot"):
        POST api/games/{id}/advance {"version": view.version}
    else: wait a moment
```

With `curl`:

```shell
curl -s localhost:5164/api/games -H 'Content-Type: application/json' \
     -d '{"rulesetId":"chaturaji-2027","bots":[null,"sage","sage","sage"]}'
curl -s -X POST localhost:5164/api/games/$GAME/seats/0
curl -s localhost:5164/api/games/$GAME
curl -s localhost:5164/api/games/$GAME/actions -H "Authorization: Bearer $TOKEN" \
     -H 'Content-Type: application/json' -d '{"kind":"roll","arguments":{"actor":"0"}}'
```

## Actions

An action is a `kind` and its `arguments`, every value a string:

```json
{ "kind": "move", "arguments": { "actor": "0", "from": "8", "to": "16" } }
```

Choose from `legalActions` and send the one you chose back unchanged: you need not understand an
action to take it, and a client that only ever echoes a legal action can never be refused for
breaking the rules. Cells and pieces are named by their ids (`cells` and `pieces` in the view); a
cell's `name` ("e4") is for people. A legal action may carry a `label` for its button; the server
ignores it on the way back. An escape also carries a `choice`, the same for every square the same prisoner may go
to ("Escape Black's Boat, held by Yellow"), so that a page offers each prisoner once and then marks its squares,
by `home`; the server ignores that too. An action may also carry the `version` of the game it was chosen in, optionally:
it changes nothing about whether the action is taken, which the server always judges by the game as it is now, but if
the action is refused and the game has moved on since, the refusal says it is `stale` ([Refusals](#refusals)).

| Kind | Arguments (besides `actor`) | What it does |
|---|---|---|
| `roll` | | Roll the dice for the turn |
| `move` | `from`, `to` (cells) | Move the piece there, taking whatever is on `to` |
| `pass` | | Move no more this turn (moving is never compulsory); after a turn, be done offering ransoms |
| `promote` | `cell`, `into` (a prisoner's piece id) | Promote the Pawn on `cell` into that piece |
| `escape` | `piece`, `home` (cell) | Let a captured piece of yours escape, back onto the board |
| `hand-over` | `regent` (seat) | Let an ally take the rest of the turn |
| `place` | `to` (cell) | Put a piece coming home from a ransom on the board |
| `offer` | `receiver` (seat), `given`, `asked` (piece ids, comma-separated) | Offer prisoners back, for others |
| `accept`, `decline` | | Answer the ransom offered |
| `propose-end` | `resigns` (`true`/`false`) | Propose ending the game; with `resigns`, give up your turns meanwhile |
| `answer-end` | `agrees` (`true`/`false`) | Answer a proposal to end the game |
| `rejoin` | | Take back the turns given up; or, having been away, say you are back |
| `vote-away` | `absent` (seat), `stops` (`true`/`false`) | Vote to stop waiting for a seat whose player is away, or to wait |
| `retire` | | Leave the game, as a seat left with only its Raja may |
| `hire` | `piece` (a prisoner's piece id) | Hire a mercenary you hold, for points: it becomes yours, to be placed |

In a game whose players draft their armies (Grand Legions, created with `isDrafted`), each seat's drafting comes as
legal actions too, before the first roll. A bot that cannot draft may take `fill-army` at once, and have the
server's dealer draft its army for it, as the [sample bots](../../samples/HttpApiSampleBot/README.md) do after one
piece of their own.

| Kind | Arguments (besides `actor`) | What it does |
|---|---|---|
| `throne` | `home` (cell) | Set the army's throne, where its leader stands |
| `palace` | `home` (cell) | Set the army's palace, in a game with palaces, about that cell |
| `draft` | `piece` (a kind's id), `home` (cell) | Buy a piece of that kind, at its price, and stand it on that free cell |
| `lift` | `restriction`, `home` (cell) | Buy off a restriction of the piece drafted on that cell |
| `undraft` | `home` (cell) | Take back the piece drafted on that cell, its price refunded (a secret draft only) |
| `fill-army` | | Have the dealer draft the rest of the army, spending what is left |
| `pass` | | Be done drafting; what is left unspent starts as the seat's score |

Three are not among the legal actions, as they may be taken whoever's turn it is, or have too many
forms to list: build them yourself when the view says you may.

- **Ransoms**: `mayOffer` says the deciding seat may offer one. Each seat's `prisoners` are the pieces
  it holds, by id; offer some for others.
- **Ending the game**: a seat whose `mayProposeEnd` is true may propose ending it; one whose `mayRejoin`
  is true may take its turns back.
- **Waiting for someone away**: `away` in the view says who may vote, once the vote is open, and who may
  [have a bot play for them](#playing), and when. It is about a seat whose turns have passed while it was away, on
  anyone's turn, until it says it is back; else about the deciding seat, if no timer limits its decision (Proposed).

The rules refuse any of these that may not be made, as they refuse any illegal action.

## The view

`GET api/games/{id}` returns the game as any client shows it (or `410`, saying so, for a game begun under rules
that have changed since, so that its actions no longer replay: a preview's, most often). While its armies are
drafted in secret (`isDraftSecret`), it shows only what the team of the seat whose token comes with it drafted:
no other team's pieces, throne, palace or points left (`null` in `draftLeft`), nor its drafting in the log, nor
its choices while it drafts; without a token, no team's. If the game hides the armies from allies too
(`isDraftHiddenFromAllies`), only what that seat itself drafted. Its history, until then, holds only how it
began. A secret draft is taken all at once: with a token, a seat still drafting is shown as deciding, with its own
steps as `legalActions`, whoever's turn it is, and may submit any of them; among them, `undraft` takes back the
piece on its `home` cell, and `throne` or `palace` moves the one already set.

| Field | |
|---|---|
| `version` | How many times the game has changed: send it with `advance` |
| `decidingSeat`, `actingFor` | Whose decision it is; and, while one seat moves for another (an enemy Raja on a throne shares that seat's turn), the seat whose turn it is |
| `legalActions` | What the deciding seat may do now |
| `cells` | The board: each cell's id, where to draw it, its shape and name, and whose throne it is |
| `pieces` | Each piece: its id, kind, owner and cell |
| `seats` | Each seat: its name, team, score, who plays it (`controller`: `open`, `human` or `bot`; `bot`, the bot's name; `player`, a person's name, `deleted player`, `guest` or `Nickname (guest)`, with `(AI)`, `(Name's AI)` or `(AI guest)` for an AI's; `isGuest`, whether a person holds it without having signed in; `isAi`, whether an AI holds it), and the prisoners it holds |
| `dice` | The dice rolled this turn and not used yet, with what each lets move |
| `log` | The latest events, told for people ("Black rolled 2 (Horse) and 5 (Pawn or Raja).") |
| `outcome` | Once over: the winners, the kind of ending, and the story |
| `secondsLeft` | If the decision is timed, the time left; once it runs out, anyone may `advance` the game to decide for it |
| `vacancy` | While seats wait to be claimed, who may [fill them with bots](#playing), and when |
| `promotionDue`, `returning`, `offer`, `proposal` | What the deciding seat must deal with now, if anything |
| `away` | The vote on waiting for a seat away, or for the deciding seat, if there is one |

The full description of every field is in the contracts, `src/Apis/Zaturnava.Contracts`: each is a
record, documented where it is declared (`GameViewDto.cs`, `SeatDto.cs`, and so on).

## Talk at the table

The players may talk: to the whole table (`"channel": "table"`), or to their own team alone (`"team"`).
Only a player who signed in before claiming their seat may speak; a guest's seat is refused (`403`), though
it reads as any player does. Saying something takes the seat's token, and at most 500 characters:

```json
{ "channel": "team", "text": "Hold the left; I'll take their Boat." }
```

Each message is numbered at its table, from 1, and comes back as
`{"number", "seat", "channel", "text", "at"}`. Reading takes the number of the last message you have
(`after=0` for everything) and gives what came since that you may read: everything said to the table,
and, with your token, what your team said to itself. Without a token, as a watcher, only the table. Talk is
not pushed: ask again now and then, as the page does every few seconds. Bots say nothing.

A game played again after another, created with `"continuing": "{the earlier game's id}"`, is at the same
table: its talk goes on from the earlier game's, numbered on. The talk is let go once the players have left
the table: when, for about two minutes, no player has read it or said anything (a watcher reading it does
not count). After that, it is as if nothing had been said.

## Signing in

Signing in is optional, and nothing above needs it. A person signs in from a page, in a window the page
opens, with a service the server is set up for (Proposed):

| | Request | Reply |
|---|---|---|
| The services to sign in with | `GET api/signin` | Their names, such as `["GitHub", "Google", "Discord", "Itch"]`; none, if none is set up |
| Sign in, in a window of its own | `GET signin/{service}?origin={the page's origin}` | The service's own page; then, once the person agrees, a page that posts `{"token": "...", "name": "..."}` to the page that opened it, and closes |
| Who a player's token stands for | `GET api/players/me`, with the player's token | `{"id": "...", "name": "...", "services": ["GitHub"], "preferences": {"zaturnava.theme": "light"}}`, or `401` |
| Keep one of the page's settings | `PUT api/players/me/preferences`, with the player's token, and `{"name": "...", "value": "..."}`; an empty value forgets it | The player, with their settings; `400` if it is unnamed, a name or value is over 64 characters, or it would be a 33rd; or `401`, also for an AI's token |
| The games waiting for the player's move | `GET api/players/me/awaiting`, with the player's token | `[{"game": {...}, "seat": 0}]`, each game as the list shows it, the one changed earliest first; or `401` |
| Change the username | `PUT api/players/me`, with the player's token, and `{"name": "..."}` | The player, renamed; `409` if another player goes by that name, capitals or not; or `401` |
| A code to link another service with | `POST api/players/me/link-code`, with the player's token | `{"code": "..."}`, or `401` |
| Link another service | `GET signin/{service}?origin={the page's origin}&link={code}` | As signing in, but the service's account is added to the player the code was given to |
| Stop signing in with a service | `DELETE api/players/me/logins/{service}`, with the player's token | The player, without it; `409` if it is their only one; or `401` |
| A token for an AI to play with | `POST api/players/me/ai-token`, with the player's token | `{"token": "ai-..."}`, or `401` |
| Register an outside bot | `POST api/players/me/bots`, with the player's token, and `{"name": "..."}` | `{"id": "...", "name": "...", "token": "bot-..."}`; `400` if unnamed, `409` if someone goes by the name or the player has ten bots; or `401` |
| The player's outside bots | `GET api/players/me/bots`, with the player's token | `[{"id": "...", "name": "..."}]`, by name; or `401` |
| Another token for an outside bot | `POST api/players/me/bots/{id}/token`, with the player's token | `{"id": "...", "name": "", "token": "bot-..."}`; or `401`, also if the bot is not theirs |
| Forget an outside bot | `DELETE api/players/me/bots/{id}`, with the player's token | `204`, the bot and its standings forgotten; or `401`, also if the bot is not theirs |
| Say what the profile shows | `PUT api/players/me/profile`, with the player's token, and `{"description": "...", "shown": ["GitHub"]}`: a description cut to 500 characters, and which of the services they sign in with to show | The player, with `description` and `shown`; or `401`, also for an AI's token |
| A player's profile, as anyone sees it | `GET api/players/{id}` | `{"id": "...", "name": "...", "description": "...", "services": ["GitHub"]}`, the services those they chose to show; or `404` |
| Sign out | `DELETE api/players/me/session`, with the player's token | `204`; the token stands for no one any more |
| Delete the account | `DELETE api/players/me`, with the player's token | `204`, the player forgotten: name, sign-ins, sessions; or `401` |

The page's origin must be one the server serves its page from; for any other, it answers `400`, and posts
nothing. The game page does this from the top right of its lobby, and keeps the token in the browser. As
with a seat's, the server keeps only a player token's hash. Coming back with the same account
signs in the same player, with a new token. A seat claimed with the player token remembers the player, and
shows their name; once the account is deleted, it shows `deleted player`.

A player starts out named as the service names them, and may choose another name (at most 40 characters; one of
only spaces changes nothing). Every seat they hold shows the new name. A player may also sign in with several
services, as one player (Proposed). They ask for a code, and open the sign-in window with it. The code is used once
and lasts five minutes, so the player token itself never goes into an address. That service's account is then
theirs too, and either signs them in. If that account is already another player's, that player is merged into
them: every account, sign-in (an AI's token too) and seat of theirs becomes this player's, and they are no more.
This player keeps their own name, and each game's standings are added up, the Elo ratings weighed by the games
behind each (Proposed). A player may stop signing in with any service but the last; to be rid of that one, they delete the account.
The game page offers all of this under **Profile**.

Anyone may see a player's profile, their name: a seat a signed-in player holds gives the player's id, as
`"playerId"`, and the game page opens the profile from the seat's name.

A player may also have an AI play for them with a token of its own (Proposed). It begins `ai-`, and stands for the
player, so a seat it claims is theirs, and is always shown as played by an AI. It may claim seats, play and talk,
but changing the account (renaming, link codes, unlinking, deleting, more AI tokens) answers `403`. Signing
out with it lets it go; deleting the account lets every one go. The page shows a new one only once.

### Outside bots

An AI token plays *as* the player. To have a program of yours play as *itself*, with its own rating, register it
as an outside bot (the user's request of 2026-12-09). Each has a name no one else goes by, and a token that begins
`bot-`; a player may register up to ten. A seat claimed with the bot's token is the bot's, shown as
`Name (Owner's bot)`, played by an AI, and its results are kept under the bot, on the leaderboard apart from
people's and from the server's own bots'. Like an AI's, a bot's token may play and talk, but not change any account.
Deleting the account forgets its bots.

One person may run several bots, in one game at once if they like, each with its own token: the server lets one
request at a time change a game, in the order they come, so they never trip one another up. All of one address's
requests share its limit (see [the live server](live-server.md)).

A game counts toward Elo only if no one controls seats on opposite sides: a bot against its owner, or against
another of the owner's bots, or the owner's AI, is never rated, though the win or loss still counts. Allies one
person controls do not stop it. An outside bot's rating is **confirmed** once at least 20 of its last 50 rated
games were against trusted players alone: the server's bots, and people who have signed in at least four times.
The leaderboard says which (`"isConfirmed"`, with `"owner"` naming whose bot it is), and the game page shows only
confirmed bots unless asked.

#### Waiting for invitations

People may also choose an outside bot when they set up a game, by name or at random among those waiting (the
user's spec of 2026-12-09). A bot waits for invitations with a *long poll*: it asks, the server holds the request
open until an invitation comes, or for as long as the bot asked, and the bot asks again as soon as it is answered.
So an idle bot makes about one request a minute, and hears of an invitation at once:

| | Request | Answer |
|---|---|---|
| The seats it is invited to | `GET api/players/me/invitations?wait=50&games=chaturaji-2027,grand-legions`, with the bot's token; `wait` in seconds, up to 50, 0 if left out; `games`, the games it plays, every game if left out | `[{"gameId": "...", "seat": 1, "rulesetId": "..."}]`, at once if it is invited, else once it is or the wait is up (`[]`); `401`, for any token but an outside bot's; `429`, with `Retry-After`, if asked too eagerly |

Asking also tells the server the bot is there to be invited: while its request is held open, and for a minute
after. With `games`, it says which games it plays, comma-separated: each a game's id from the
catalog, `GET api/catalog` (a ruleset's `game`), covering every size of it, as `grand-legions`;
or a ruleset's `id`, that one alone, as `grand-legions-small`. It is invited to no other game, and offered for no
other in the lobby; left out, it plays every game. Each request says it anew, so a bot changes its mind by asking
with other games. It then claims each seat as any seat is claimed, `POST api/games/{id}/seats/{seat}` with its own token, and
plays it; the game begins once every seat is taken. Only the bot invited may claim a seat kept for it.

So that the shared, free server is not worn out (the user, 2026-12-12), a bot may have one request held open at a
time; asked without waiting, the server answers a bot at most once each 10 seconds; and only so many requests are
held open at once, all bots together. A request beyond these is refused with `429`, and counted against the bot:
wait the `Retry-After` seconds before asking again.

To set up a game with an outside bot, put `"outside:{the bot's id}"` among `bots` in `POST api/games`, or
`"outside"` for any outside bot waiting now, picked at random (one of the server's bots, if none is). The bots
waiting now are listed, with the names of the players who registered them, by `GET api/outside-bots`:
`[{"id": "...", "name": "...", "owner": "...", "games": ["..."]}]` (`games` empty for a bot that plays every
game). A bot picked at random is one that plays the game. On the page, they are offered once the player ticks *Include
outside bots* in a custom game's setup: off by default, and remembered. A bot named
must have asked for its invitations within the last minute, and play the game, or the game is refused, `409`. A bot picked at random
that does not claim its seat within a minute is replaced by one of the server's bots, so that the game goes on; a
bot named is left for the game's creator to decide what to do.

#### Misbehaving bots

A bot that disrupts play takes a *strike* each time (the user's spec of 2026-12-10, wanted from the start): an
invitation left unanswered; its seat given to another, for its going silent in a game; moves the rules do not allow
(one strike a game, however many it tries); every 10 requests refused as too eager. Sending its last move again,
its answer lost, is no strike: refused as already taken (`409`), up to 5 times a move; beyond, it counts as a move
not allowed. At 3 strikes it is **benched**:
never invited at random, still to be named; after 3 games finished holding its seat to the end, it is let back in.
Benched 3 times, or twice with every strike taken in games it was invited to at random, it is **barred** from random
games for good. A penalized bot is told so each time it asks for invitations, by the header
`Zaturnava-Conduct: benched` or `barred`; its owner sees its standing, and its latest strikes and penalties, in their
list of bots, `GET api/players/me/bots` (`conduct`), and on the page, in their profile.

Every number above is the server's own setting, under `Conduct` in its configuration, so a host may change it without
changing the code (the user, 2026-12-12), say as environment variables:

| Setting | Proposed | What it is |
|---|---|---|
| `Conduct__StrikesToBench` | 3 | strikes that bench a bot |
| `Conduct__ReliableToReturn` | 3 | games a benched bot must finish holding its seat to be let back in |
| `Conduct__BenchingsToBar` | 3 | benchings that bar a bot for good |
| `Conduct__BenchingsToBarAtRandom` | 2 | benchings that bar a bot whose every strike came in games it was invited to at random |
| `Conduct__MostKept` | 20 | strikes and penalties kept for the owner to see |
| `Conduct__RefusalsPerStrike` | 10 | requests refused as too eager that make a strike |

[`samples/HttpApiSampleBot`](../../samples/HttpApiSampleBot/README.md) waits for invitations with `--wait`;
`scripts/run-sample-bot.sh` runs one or more as outside bots, one per token.

### A guest's name for the visit

A guest who does not sign in may still go by a name of their own for the visit, one no other guest holds then
and no player goes by (Stated):

| | Request | Reply |
|---|---|---|
| Take a name | `POST api/aliases`, with `{"alias": "..."}`, and with the token of the alias held already, if any | `{"alias": "...", "token": "..."}`: the name, or the next free of `name 2`, `name 3` and so on; `Guest`, if none is asked for |
| The name the token holds | `GET api/aliases/mine`, with the alias token | `{"alias": "...", "token": "..."}`, held anew; or `401`, if it holds none |

Taking a name with the token of one held lets that one go. A name is held for twelve hours from when it was
last taken or asked after (Stated), and kept only in the server's memory, so a restart frees every one. While it is held,
no player may rename themselves to it either. The game page takes one when the guest chooses a name, and asks
after it on every visit. A guest claiming a seat, taking one over or saying anew who holds it, by a name someone
else goes by or holds, is refused (`409`); a name no one holds is anyone's, so a program playing as a guest needs
no alias (Stated).

## Refusals

A request the server will not do is answered with a [problem](https://www.rfc-editor.org/rfc/rfc9457)
(`application/problem+json`): its `title` is one of the refusals below, its `detail` why.

| Status | Refusal | |
|---|---|---|
| 400 | `Invalid` | The request makes no sense: an unknown ruleset or bot, a malformed action |
| 403 | `Forbidden` | The token does not hold the seat that must decide; or, to speak, holds a guest's seat; or is an AI's, asked to change its player's account; or a guest claims a seat for players signed in only |
| 404 | `NotFound` | There is no such game |
| 409 | `Conflict` | The seat is taken, or the game changed meanwhile, or the action is the seat's last one sent again (its answer lost) and already taken |
| 410 | `Gone` | The game began under rules that have changed since: it can no longer be shown or played |
| 422 | `Illegal` | The rules do not allow the action now |
| 429 | `TooBusy` | Too many requests from the same address of late (600 a minute, 60 new games an hour): wait, and ask again |

An action refused says more, so that a client can choose again without fetching the game: `reason`, why, in a word;
`version`, the game's version now; and `legalActions`, the actions legal now, as the game's `legalActions` gives them
to the token.

| `reason` | |
|---|---|
| `stale` | The game has moved on since the `version` the action was sent with: choose again |
| `not-legal` | The rules do not allow the action now |
| `not-your-turn` | The token does not hold the seat that must decide |
| `already-taken` | The seat's last action, sent again (its answer lost): it was taken |
| `paused` | The game waits on another seat's choice, as a leader face-off it may call |
| `malformed` | The action describes nothing: its kind or arguments are wrong |

```json
{ "title": "Illegal", "detail": "That move is not allowed now.", "status": 422, "reason": "stale", "version": 9,
  "legalActions": [{ "kind": "pass", "arguments": { "actor": "0" } }] }
```

The server logs each action it refuses, for whoever looks into how a bot plays: the game, the seat, the action's
kind, the reason and the versions, and whether it came by MCP; never a token.

A `5xx` answer is no refusal: the server failed, or could not be reached. Wait a few seconds and ask again, as the
sample bots do. Keep the seat's token: a program stopped mid-game plays on by it, as the seat is no longer open to
claim (the samples keep it in the user's local application data, and play on by it when run again for that seat).

## From .NET

`Zaturnava.Client`'s `HttpGameClient` makes every one of these calls, with the contracts as types, and
turns a refusal into a `GameRequestRefusedException`: for an action refused, with its `Reason`, `Version` and
`LegalActions`.
