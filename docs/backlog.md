# Backlog

Only what is left to do, one row per item, most pressing first within each part. The detail lives where the link
points; what is already done, and the history of items done in part, is in [done.md](done.md); questions waiting on
the designer are in [open-questions.md](open-questions.md). An item moves out of here with the change that finishes
it. The order is *Proposed*: the user may reorder it.

| Status | Meaning |
|---|---|
| To do | Nothing built yet |
| Begun | Some of it built; the row says only what is left |
| Check | Built; waiting to be seen working (live, or over the ratings) |
| Waiting | Waiting on the designer |
| Idea | Stated as an idea or low priority; not planned yet |

Sources: a playtest's number (**25**, **N29**), the [2026-11-15 specification](playtesting/2026-11-15-specification.md)'s
id (**D2**, **X4**; [traceability](playtesting/traceability.md)), a stage of the
[Grand Legions roadmap](grand/roadmap.md), or the date asked.

## 1. Bots (first of all)

The user, 2026-11-27: "Intelligent bots and especially high quality AI bots are MUCH more important than the
lifts... the difference between having a playable game or not." The plans:
[ai-assessment.md](bots/ai-assessment.md) (learned bots), [strategy-plan.md](bots/strategy-plan.md) (mechanical).

| Item | Status | What is left | Source |
|---|---|---|---|
| Three hard bots at every size | To do | A defect, to fix, not keep (the user, 2026-12-04: "the correct solution is to fix the gap!"). Grand Legions medium and large offer Sage alone as hard. Live on 2026-12-04, the rating job has rated Tactician (2453) and Pythia (2440) at medium, unconfirmed, over the hard mark (2423), so they are offered as hard by their rating if the player asks; nothing new is rated at large yet. Left: confirm them (ship ratings from `wsl-rate.sh` once the overnight run allows), rate them at large, and teach Athena those boards (the row below). Pinned by `GameApiTest`'s `GapsStillOpen`: strike each gap off as it closes. The server files a bug report from the lobby for each gap as it starts | 2026-12-04 |
| Commanding an ally's army | To do | The user's large game of 2026-12-04 (670d48b8): Naresuan, given command of the user's army by its field promotion, first promoted the user's guard on its exposed throne to Silver General ("incredibly stupid": the throne is exposed, and it "immediately broke N's ability to coordinate our pieces and increase the tempo"); then, the new leader lost, moved most of the user's heavies "to useless positions where they were immediately taken", while playing its own, nearly whole army as "a coward". Done: a thinking bot makes a field promotion only for what the piece would do (`Playable.IsTimely`: never one that loses it an army it may move; one that wins it command; else a weapon or a longer reach, not attacked), pinned by `ReportedBlundersTest` on the game's history. Left: why it then threw the user's heavies away; why its own army hangs back; value the command itself in the appraisal, beyond promotions | 2026-12-04 |
| Ratings from games against people | Idea | The user (2026-12-04): a bot unrated is medium "until we have enough data -- including from played games -- to prove otherwise". Bots are rated only by games between them, so far; count people's games too | 2026-12-04 |
| Athena for Grand Legions | Begun | The small board's network shipped (2026-11-28: three rounds from 4,000 seed games, the last beating Sage 114–83–3, 57.8% over 200 games; confirm over 400). Left: the medium and large boards, and custom sizes, which a network tied to one board cannot play | 2026-11-27 |
| Athena's view of the board | To do | Athena sees each piece by its exact kind, not its class (the user, 2026-11-29: "Before I go into the water, I need to know if the fish is a guppy or shark"); add what generalises across kinds and boards: each piece's attack vectors (step, slide, leap, each way, a Queen a Rook's and a Bishop's both), and each square's attackers and defenders by side, X-rays besides; measured against the network as it is | 2026-11-29 |
| Athena, further | To do | The kind of ending as a third prediction; people's games mixed in as they accumulate; search with the network (row 4 of the assessment: MCTS, policy + value) | ai-assessment |
| Sage presses home | Check | See over the ratings whether Sage now finishes off a beaten army (game 3b5d749e, turn 22); if not, weigh a capture made ready | 2026-11-20 |
| Reported blunders | To do | Replay each as a test and fix. #433, a Boat parked in the way. Bots forcing their human ally into something terrible (the user, 2026-12-03: "that's happened many times"): at #434, Athena, as Yellow commanding the user's Red army, stepped Red's Elephant where Black's attacked it, leaving the user to move it away or lose it; replayed now, every bot steps elsewhere (pinned by a test). Athena, Pythia and Croesus now make no move that gives away a piece of the team's, an ally's they command included, if they have another; Athena and Pythia, further, no move that leaves any piece of the team, the one moved or one it uncovers, where an enemy would win the exchange on it and would not before (`Careful.Exposes`: guarded only by cheaper pieces counts). Arena 2026-12-04 (Grand Legions small, 25 games each way): Athena 22–26 `athena-lenient` (the old guard, only the moved piece), pairs 5–7, 13 even: within chance; against Sage 29–21 (pairs 6–2) to the lenient's 29–18 (9–3). The guard stops the blunders reported, for no strength it can be shown to cost. Left: a threat short of losing (a piece attacked evenly that the ally must still mind); see in games whether any are left | issues |
| A bird in the hand | Begun | Sage, Tactician, Athena, Pythia and the bots playing as they do roll only if the roll promises more than three times what it risks of their best sure move (the user, 2026-12-03, on #434); all four now take the sure capture at #434 (pinned). The user (2026-12-03): that preference is their own bias, not right for every bot alike, nor one weight for every board and state of the game. Each bot now has its own weight (`Hand`), and challengers weigh it otherwise (`sage-gambling` at 1, `sage-prudent` at 5, `tactician-gambling` at 1). Arena 2026-12-03 (Chaturaji 2027, 20 games each way): `sage-gambling` beat Sage 25–14, pairs of games 7–1, 12 even, and Metis 24–16: weighing a roll at its average looks the better play for Sage. Confirmed over 30 games each way: Sage and `sage-gambling` even (31–28, pairs 9–8), Sage and `sage-prudent` even (30–30), `sage-gambling` far ahead of `sage-prudent` (43–16, pairs 15–1); over both runs, Sage 45, gambling 53. So rolling seldom (5) does worse; between 1 and 3 there is no clear difference yet, and the shipped weight stays. Left: `tactician-gambling` against Tactician; a weight between, or one by the stakes; a weight by the stakes (points at risk, the lead, how far the game has gone); see in games whether the bots roll too seldom | 2026-12-03 |
| Points against position | Begun | The user (2026-12-03) fears the bots weigh points over position too much: bots playing for position alone as a baseline, then the balance between tuned. Metis, Sage weighing no points, shipped as the first. Arena 2026-12-03 (Chaturaji 2027, 20 games each way): Sage beat Metis 23–17, pairs of games 4–1, 15 even: weighing no points at all costs little, if anything. Challengers `sage-half-points` and `sage-double-points` weigh points at half and twice what Sage learned; Sage beat both, 26–14 (pairs 6–0) and 25–15 (pairs 7–2), and half beat double 26–14 (pairs 7–1): Sage's learned weight is near the best, and more weight on points does worse, not better. Overnight 2026-12-03 (20 games each way): Sage 19–21 Metis, 20–20 half-points; Metis 22–18 half-points. Over both runs Sage 42, Metis 38: playing for position alone costs almost nothing, and half the points weight is even with Sage. Left: Metis's rating (the rating job); a position-only Tactician or network bot | 2026-12-03 |
| Leaders and heavies kept safe further ahead | Begun | The user (2026-12-03, on small games): bots must think more about the moves to come, to keep their leaders and heavies safe, not only the next reply. `Careful.TrapThreat` counts an enemy move, before the team's next turn, that newly attacks a leader or heavy: in full if it would have nowhere safe to flee, else as likely as a lucky second move; challenger `sage-trap-wary`. Arena 2026-12-03 (Grand Legions small, 10 games each way, five bots): `sage-trap-wary` 11–9 Sage, 38–41 over all its games; no case yet. Arena 2026-12-04 (Grand Legions small, 25 games each way): `sage-trap-wary` 27–19 Sage, pairs 7–2, 16 even; against Athena, 20–26 to Sage's 21–29. Over both runs 38–28 against Sage. Confirming, 2026-12-04 (50 games each way): Sage 48–45 `sage-trap-wary`, 7 drawn, pairs 12–12, 26 even. Over all three runs, `sage-trap-wary` 83–76: no gain beyond chance, so Sage stays as it is. Left: a sharper measure (the threat as the bot's search sees it, not one enemy move ahead), then another arena | 2026-12-03 |
| Traps set deliberately | Begun | The user (2026-12-03): "bots that deliberately set traps rather than just luck into them". A trap already set counts as a threat the enemy cannot flee; `Careful.TrapChance` counts one the team could set next, at half; challengers `sage-trapping`, and `sage-trap-wise` with both sides. Arena 2026-12-03 (Grand Legions small, 10 games each way, five bots): `sage-trapping` 10–8 Sage, 40–33 over all; `sage-trap-wise` 7–11 Sage, 30–43, the worst. Over 25 games each way, `sage-trapping` lost to Sage 21–26 (pairs 5–6, 14 even): the 10-game lead was noise. Left: a sharper measure (a trap counted only when the bot's next move can spring it, or at a share learned from play) before another arena | 2026-12-03 |
| Leader captures and command | Begun | The user (2026-12-03): taking a leader hands its army to the leader's ally, who moves it on two turns a round, "improved coordination and a faster tempo", so whether and when to take one needs weighing; and bots may bait a capture of their own leader for that. Challenger `sage-commanding` weighs the ruleset's `commanded` measure (pieces a seat commands of other armies) at half a point a piece, each side alike, where Sage weighs it at nothing. Arena 2026-12-03 (Grand Legions small, 10 games each way, five bots): 10–10 Sage, 43–34 over all, the best of the five; but over 25 games each way it lost to Sage 17–29, pairs 0–8, 17 even: half a point a piece is likely far too much, and on the ally's side it may reward giving up the bot's own leader too readily. Then at a fifth of a point, the enemy's command alone: 24–24 against Sage over 25 games each way (pairs 3–3, 19 even), so it neither helps nor hurts. Left: let training learn the weight; whether a leader's army moving twice a round is worth more than its pieces' count; whether a leader's army moving twice a round is worth more than its pieces' count | 2026-12-03 |
| Bots joining the training unasked | Idea | The user (2026-12-03): the overnight training should take in new bots as they ship, without being restarted | 2026-12-03 |
| Partners that suit each other | Begun | The user (2026-12-03), perhaps premature: measure which bots pair well, their strategies or preferred armies complementing each other; and scenarios no bot expects, to see how others respond. The arena now seats teams of two allies against one bot ([self-play.md](bots/self-play.md)). Left: run pairings and report; the scenarios no bot expects | 2026-12-03 |
| Tactician's speed | Begun | Its deadline holds, 30 s a decision (the user, 2026-12-02), and what it judged is kept from decision to decision and turn to turn, so a position met again is judged at once (#458; measured 2026-12-02 at 1–8 s a decision on the small Grand Legions board, locally, the appraisal of a crowded board the cost). Left: make the appraisal itself cheaper | #444 (closed) |
| Safe captures taken | Check | In positions built for it, every strong bot takes an enemy Elephant threatening an ally and a safe enemy Raja (Pawns facing away read rightly); Pythia had passed the Raja over, its network crediting points taken less than points at risk, now counted alike. See in games whether any are still left | **X5** |
| No pointless sacrifices | Check | Every strong bot leaves a guarded Pawn rather than give a Rook for it (X6), and steps its Raja aside from before an ally's Pawn about to promote (F1); both pinned in `StrategicPositionsTest`. See in games whether either recurs | **X6, F1** |
| Promotion by command | Begun | The choice by who will command the piece, beside safety and worth | **F2–F4** |
| Promotion races | Begun | An enemy Pawn up to four steps from promoting counts against the team, as likely as its turns and lucky rolls get it there, by what the piece it becomes would attack and defend ([done.md](done.md)). The team's own Pawns count for it the same way, so taking the piece blocking one pays. Left: the weapon counted beyond the attacks it makes at once; the promotion measure, which weighs nothing yet; see in games that the Pawn is now taken | 2026-11-28 |
| No meandering | Begun | Clean up a near-empty board rather than wander. In an endgame the bots pressed a hunted piece only once they attacked it or its escapes, so a piece far off gained nothing by drawing nearer. `Hunting.Approach` now counts each step between a hunted piece and the team's nearest piece against the team; challengers `sage-closing` and `tactician-closing` weigh it at a tenth of a point a step. Arena overnight 2026-12-03 (20 games each way): `sage-closing` 19–21 Sage, 23–17 Metis, 20–20 half-points: even, no case to adopt it. Left: endgame starts, where closing in should tell; `tactician-closing` against Tactician | **X3** |
| Trades that prolong | Check | A decided game prolonged by ransoms, if one is seen | **X4** |
| Resigning by judgement | Begun | A leader or heavy piece now gives hope only if it could still come to take something, not one shut in a palace or behind a river (F6). Left: hope against the points in play; a second reason (a leader, a heavy, a Pawn about to promote) per temper; see in games whether bots now end such games | **F6**, strategy-plan |
| Command and empires | To do | Sage weighs command and empires fully, and the enemy's reply; then taking its own piece to save a better one (rules §6.4) | 2026-10-29 |
| Sage's newer measures | To do | Promotion, reach, retreat, leaders attacked, thrones in danger, armies commanded start at no weight: tune them, teach Athena them | strategy-plan |
| Trusting the ally | Idea | The ally's rating as a feature, ally weights growing with a strong ally | 2026-11-05 |
| Shared command | Idea | Handing the turn to a better regent; giving up a leader so an ally commands; learned rather than written | 2026-11-05 |
| Tactician, deeper | To do | Ten times its search budget, measured against itself | 2026-11-27 |
| Grand Legions endgames | To do | Hand-set endgame starts for Grand Legions, as Chaturaji 2027 has | 2026-11-27 |
| Bot ratings | Begun | Every bot rated at every ruleset; the large board's fit (*Proposed*: rate from pairs both sides sometimes win; bots by bot games alone) | **D2**, **M1–M5** |
| New bots' ratings | Check | The leaderboard now puts every size on one scale (#485); live on 2026-12-04, Sage (2523) and Athena (2505) lead by Elo, unrated bots at 1500. A new bot is still fitted from 2 games a pair against a single prior draw: watch whether one newly rated jumps above Sage on a lucky win (the user, 2026-12-03); if so, more games before it ranks, or a stronger prior | 2026-12-03 |
| Fairy-Stockfish's rating | To do | It plays; rate it | 2026-11-12 |
| Hiring to deny | Check | Built for Sage and the bots that play as it does (clearly ahead after paying, no capture to be had, a mercenary reaching a King's 8 squares or more: [done.md](done.md)); see in games whether the thresholds hold; vary them by bot and by how big a threat the mercenary is (the user, 2026-11-29); teach Athena it | 2026-11-28 |
| Army strategies | To do | Later, after bots that play well (the user, 2026-12-04). Bots drafting their own way (many cheap, few dear, balanced; one origin, sliders); answering what others pick and place; or better dealing. The user's guidance for then: leaders and heavies make poor cannon fodder (dear to buy, many points to the enemy who takes them: "don't use generals to do a pawns job!"), while some cavalry may make better fodder than infantry, e.g. a cheap piece between a screen a Cannon would jump and one's own dear pieces | **E4**, Stage 4, 2026-12-04 |
| Bots that spend | To do | Buying upgrades, promotions and lifts in play, once those exist | Stage 5 |
| OpenSpiel | Idea | Evaluate an adapter: many players, chance, MCTS, AlphaZero, CFR | 2026-11-12 |
| A bot that likes to roll | Idea | A mechanical bot that rolls rather than always moving without dice | — |

## 2. Grand Legions rules

Detail in the [roadmap](grand/roadmap.md).

| Item | Status | What is left | Source |
|---|---|---|---|
| Buying lifts, made plain | To do | Buy a lift with its piece, in the draft, seeing what it does and costs; on the card, "With lifts" beside "Pieces in the way", the drawing alone changing on click | 2026-11-27 |
| Purchases in play | To do | Upgrades, promotions and lifts bought in a palace with one's own leader on its throne, lowering the score | Stage 5 |
| Four-throne bonus | To do | Once for each set of leaders | Stage 5 |
| Recruiting in play | To do | Fully specified ([roadmap](grand/roadmap.md#stage-5--points-to-spend)); bots must recruit, guard and spoil | 2026-11-27 |
| Player out when leaderless | Waiting | Designer thinking it over: whether its prisoners may escape back, and whether a leader brought back brings the player back | 2026-11-25 |
| Saved settings | To do | Named, shared and copied to edit ([spec §2.1](grand/specification.md#21-saved-settings)) | Stage 2 |
| Kingdoms placed by the players | To do | A creator's setting, before palace, throne and pieces, kept near the corners | 2026-11-12 |
| Playtest | To do | Then act on it: the Chaturaji 2027 bonuses, the leader bonus of 60, the Pawns' promotion premiums | **Q14**, Stage 7 |
| What taking several is worth | To do | Count chains of captures (Checkers, Tafl) in real games, and in games of a bot that seeks them; price them as an expert would use them, not a layman | 2026-11-28 (P9) |
| Forcing a won game | To do | What rules §10 calls giving up one's turns is the leading team *forcing* its victory, when the other side has no reasonable comeback and could only drag the game out, boring the others and throwing off the ratings (the user, 2026-11-28: "give up" is confusing, it sounds like conceding). Rename it so. Judge it by more than a points lead: points, material on the board, turns without any score changing, and turns where everyone or almost everyone just passes (the idle, quiet and repeat rounds of the safety nets already end some such games). The margins relative to the game: 10 may suit Chaturaji 2027, not alone; Grand Legions' is 100 (× 10), to check against its piece values | 2026-11-28 (P14) |

## 3. Look, feel and players

| Item | Status | What is left | Source |
|---|---|---|---|
| Cards to explore | To do | A piece's card shows only where it stands now, so a Guard off the palace's corners and centre (a red one, large Grand Legions board) showed no moves along the palace lines; the card should teach what the piece can do at any time. For every piece: drag the piece within the illustration to another square, and drag the throne (so the palace and its lines move), without touching the board or caring what is legal there, the moves and captures redrawn for it; a Reset to the default. If not too hard: a larger view with an editor to place Red, Green, Yellow and Black pieces, to see hypothetical custody and conversion (the user, 2026-12-04) | 2026-12-04 |
| Janggi Soldier's card | Check | Palace diagonals should now show; check in the next live game dealt one | 2026-11-25 |
| Lift badges | To do | A badge above a piece's symbol for each restriction lifted, in play | **N25** |
| Rating systems, further | Begun | The design's extensions (dice and army luck, dice offset, deviation over time away); comparing how well each predicts; grouping strengths by the chosen system | [design](ratings-design.md) |
| Pieces under their own game's names | Idea | Family bots' armies named by their game ([roadmap](grand/roadmap.md#stage-7--looks)) | 2026-11-26 |
| One person, one identity | To do | One person playing several seats of a team, as themselves | **29** |
| Panels placed by each player | Idea | Draft list, turn panel, log and talk resized and moved | 2026-11-12 |
| Pieces as pictures | Idea | Drawn pieces, beyond the chess glyphs | **2** |
| Encyclopedia of pieces | Idea | Each piece's names, games, variants and moves | **N29** |
| Bot grades | Check | Each bot is offered at the grade its rating bears out at each game (#498), unrated ones as medium unless left out; a strength with no bot left is an error the player must fix. Check the live lobby: family bots weak on the small board (Desdemona, Palamedes) show as easy there | issues #445, #447 |
| Hard bots for the small board | To do | On Grand Legions' small board the ratings bunch together (Sage 2027, Random 1000; on the large, Sage 2929) and several bots built hard play as medium: find why that board plays so differently, whether its grade scale needs adjusting, and make bots that are hard there (the user, 2026-12-02). The designer's conjectures (2026-12-03): pieces hemmed by a palace or a river, and leapers that land in an enemy kingdom at once, are no longer dealt on the small and medium boards; see whether the ratings now spread | 2026-12-02 |

## 4. Developers, outside AIs and writing

| Item | Status | What is left | Source |
|---|---|---|---|
| Bring your own AI, next | To do | A push channel; the engine and bot interface as packages (Athena's network among them); replaying a history without .NET | — |
| Article on AI in Zaturnava | To do | What was tried and worked; hybrids; Chaturaji 2027 against Grand Legions; whether the game could be solved | **O1–O5** |
| .NET 11 | Waiting | Once MonsterASP hosts it | 2026-11-12 |

## 5. Later

| Item | Status | What is left | Source |
|---|---|---|---|
| **Zaturnine Zphere**, a third game | Idea | Hexes over an icosahedral sphere, persistent, many players, shifting alliances, fog of war ([roadmap](grand/roadmap.md#later)) | 2026-11-25 |
| Playable scenarios | Idea | A creator's starting position played as a real game; no faked dice; no Elo farming | 2026-11-19 |
| Games made by others, as data | Idea | Games described in JSON or XML from the engine's building blocks | 2026-10-31 |
| Custom pieces | Idea | Pieces described in a file, priced by the sheet's rules | 2026-11-25 |
| Custom pricing | Idea | Prices set by the creator, or moving with how pieces are bought and fare | 2026-11-25 |
| A market in the draft | Idea | Prices rising with each piece bought, capped or limited editions; bulk, frequent-buyer, family and leader discounts. Not wanted now: too much weight on the draft; perhaps for Zaturnine Zphere | 2026-11-29 |
| Secondary palaces | Idea | Not before purchases in play ([roadmap](grand/roadmap.md#later)) | **N1–N5** |
| More kingdoms, pieces; no palaces | Idea | More than four or unequal kingdoms; games with bare thrones | Roadmap |
| Fairy-Stockfish's pieces | Idea | Fold its variants' missing pieces into the catalogue | 2026-11-12 |
| Combat by dice | Idea | Captures rolled for, as in Loka; only with dice on | 2026-11-19 |
| Mercenary and berserk prices | Idea | Whether their liabilities should lower their price | 2026-11-19 |
| Private team chat | Idea | And bots planning through it; moot while bots do not talk | 2026-11-05 |
