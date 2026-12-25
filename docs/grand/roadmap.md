# The grand game — Roadmap

How the [grand game](specification.md) is to be built, in stages that can each be played, or at
least tested, on their own. As with Chaturaji 2027, it is played locally against bots before it
is hosted. Chaturaji 2027 stays playable, and its tests passing, at every stage.

The order is agreed (2026-10-26); nothing is scheduled. The design's questions are answered, but
for versions of saved settings (**Q26**, for later) and what playtesting is to settle (**Q14**)
([specification §9](specification.md#9-open-questions)).

## Stage 0 — Finish what the grand game inherits

The grand game plays by the Chaturaji 2027 rules, so the rules it inherits come first, built once,
and written for a *leader* rather than a Raja, so that they carry over unchanged.

- **Smarter bots**: before moving, a bot weighs what its opponents could take in reply (and how
  the exchange on that cell would end), and counts a piece left unguarded, or a throne under threat,
  against what the move gains. Still one move deep, so still fast on a large board; looking further
  ahead, across the dice, comes later. Every playtest of either game needs this. *Done*: Argus.
- Escape on doubles (rules.md §7), the empire bonus (§5), voluntary regency (§6.2). *Done*: all three.
- Ending the game by agreement (§10). *Done*.

Not first, and blocking nothing: boat triumph (Chaturaji 2027 only, and a near-impossible condition, so a
nice-to-have; *done* 2026-11-26, [rules §9](../rules.md#9-boat-triumph)); games that survive a restart, identities, statistics and chat (part of going
online, not of either game's rules).

The grand game is named **Grand Legions** (chosen 2026-10-31).

## Stage 1 — The catalogue as data

A new variant project (working name `Zaturnava.Variants.Grand`), holding every piece of
[pieces.md](pieces.md) as data, with its class. The engine's movement grammar (`MovementRule`:
step, slide, leap, move-only, capture-only) already covers most of them. It grows to cover the
rest, each a few lines of data once the grammar knows how:

- **Lame leapers**: Horse, the Janggi and Xiangqi Elephants (a leap blocked by a cell on the way).
- **Hoppers**: the Cannons, the Grasshopper (a move or capture that needs a piece to jump).
- **Riders**: the Knightrider (a slide by leaps).
- **Area rules**: palace, river, colour — kept as a piece's restrictions, so that those that may be
  bought off can be.

The piece-information card (§8 of the specification) can come here too, and serve Chaturaji 2027
at once.

Nothing here waits on an open question.

*Done (2026-10-31)*: the grammar's leapers, lame leaps, hoppers and riders
([architecture §2.2](../architecture.md#22-piece-catalog-and-movement-grammar)), and the catalogue in
`Zaturnava.Games.GrandLegions` (`GrandLegionsPieces`), each piece's reach checked against its value. Still
to come: the area rules (palace, river), which belong with the board (Stage 2) and the palaces
(Stage 3); and the piece-information card.

## Stage 2 — The board and the dice

- A board and a kingdom size (at least 3 × 3), set apart; a kingdom in each corner, lying as the
  game is set (pinwheel, or top and bottom); rivers drawn on the board in blue, from the first
  version with rivers in it.
- Forward away from each kingdom's back rank.
- Rivers between or through the middle cells, through or around kingdoms, and what they mean to the
  pieces that care.
- A team game, with any two seats allied, picked on a picture of the four seats; or everyone for
  themselves.
- Dice that name a class: 1 Artillery, 2 Cavalry, 3–4 Heavy, 5–6 Infantry or Leader.
- The lobby's game-creation form, with "at random" for every setting; boards up to 26 × 26.
- To be playable before the draft exists: each army a fixed one, set by the program.

*Begun (2026-10-31)*: the board as a game is set (`GrandBoard`): its kingdoms in their corners, by
pinwheel or top and bottom, each with its forward; whether the setting fits (sides up to 26, kingdoms
at least 3 × 3, none overlapping); which cells a river cuts, and which are across it from a kingdom,
with the river through or around kingdoms. The dice (`ClassDice`); teams (`Alliances`). Still to come:
what rivers mean to the pieces, the lobby's form (with the allies' picture), fixed armies, and the
ruleset that plays them.

*Playable (2026-11-01)*: quick games, as the game's author set them, offered in the lobby's Game list
beside Chaturaji 2027, each at easy, medium or hard:

| Size | Board | Kingdom | Budget | At least |
|---|---|---|---|---|
| Small | 6 × 6 | 3 × 2 (3 × 3 until 2026-11-26) | 110 | 1 leader, 1 heavy, 1 cavalry, 3 infantry |
| Medium | 8 × 8 | 4 × 2 | 125 | 1 leader, 1 heavy, 1 cavalry, 1 artillery, 4 infantry |
| Large | 12 × 12 | 6 × 3 (6 along the edge, 3 deep, a pinwheel as in Chaturaji) | 200 | 1 leader, 3 heavy, 2 cavalry, 2 artillery, 8 infantry |

How a quick game's armies are chosen and placed (*Stated*, 2026-11-01 and 2026-11-04):

- **Each army apart.** Each seat's army is picked on its own, at random, so the four differ, and
  differ from game to game. (A setting may give all four one army, chosen at random or by the
  creator; never the default.) Pieces are picked one at a time, at random, from the most expensive
  classes down: the leader first (a quick game has exactly one), then heavy, artillery, cavalry, and
  infantry last, until the minimums are met. If the budget cannot buy the minimum army, the dearer
  pieces are exchanged for cheaper ones until it can. With budget and room in the kingdom left, more
  pieces, of any class; with budget still left, lifts, at random across the army.
- **Pieces an area holds.** A piece confined to a palace is picked only in a game with palaces; one
  that only gains a power there, such as a move along palace lines, is picked in any game
  (2026-11-05). One that depends on a river (the Xiangqi Elephant and Soldier), only in a game with a river. This holds
  for armies picked at random: a player building their own army may buy them regardless, though they
  are no priority until palaces and rivers, respectively, are in the game.
- **Placing them.** Where the kingdoms touch, with no ground between them (the small game: two
  kingdoms of 3 fill a side of 6), the leader stands on its throne at the board's outer corner. In
  every other quick game, the leader, heavy, artillery and cavalry are placed in the back rank(s) in a
  random order, the leader on its throne; infantry in random order in front of them. So each army is
  laid out differently, unless the creator chose a symmetrical game. In a game not quick, each player
  places all their pieces.
- **The rules.** Every Chaturaji 2027 rule applies (rules.md), but the Boat triumph, as there are no
  boats; each piece moves as the catalogue describes it, which may or may not map easily onto Chaturaji
  2027's. One leader, if an army has any, starts on the throne. Every kind of infantry may be promoted
  into any captured piece at the far edge, besides any promotion of its own. The Chaturaji 2027
  bonuses are × 10 (specification §6.3).
- **Looks.** Every piece has a symbol, shared if need be, with letters over it to tell apart pieces
  that share one, so that every piece can always be told from every other by its symbol and letters
  together. First letters alone are not enough: they are not unique.

What the program does so far (2026-11-04), and the gaps against the above:

- Each game is dealt its own armies: its first action carries a seed (`ScenarioStart.Dealt`), from which
  `QuickArmy` picks and places each seat's army apart, at random, as above; each leader's start is its
  throne, and each piece's its home for ransom. Games begun before this replay as the first seed deals
  them. How the minimum is kept within the budget is *Proposed* (2026-11-05), in one pass: the
  minimum's slots are filled in a random order, each piece drawn evenly from those of its class the
  budget can still pay for, leaving enough for the slots still to fill at their classes' cheapest.
  Dear pieces come seldom, as they seldom fit (Stated: as players will seldom spend so much on them),
  but every class has its turn to draw first, and no piece comes the more for being next cheaper.
  (Making the dearest piece one step cheaper, as before, turned every Shogi Pawn into a Western Pawn,
  so that Western Pawns came twice as often as any other infantry.)
  From 2026-11-13, each slot may spend only an even share of what is left; and (*Stated*, the same day)
  the budget is the designer's formula, each class's average price times the least an army has of it, summed,
  with a tenth more left over (*Proposed*). Every piece of a class counts in its average, whatever it may promote
  into (the user, 2026-11-28: "Potential for promotion should not disqualify selection"; the Shogi Pawn, the Lance
  and the Man were left out till then, which left a Checkers army's infantry averaging 0, and Palamedes dealt a
  King and two Men). What an army dealt leaves of its budget starts its score, as a drafted army's does (the user,
  2026-11-28: "it is the same game! Points should not magically disappear"). Each slot may then
  spend its class's share of what is left, in proportion to the class's average price. Pieces added past the
  minimums cost no more than their class's average and a tenth (dropped 2026-11-28, below). Measured over 2,000
  armies of each size:

  | Size | Budget before | Budget from 2026-11-13 | Average heavy before | Average heavy from 2026-11-13 |
  |---|---|---|---|---|
  | Small | 110 | 127 | 9.0 | 12.4 |
  | Medium | 125 | 151 | 13.0 | 17.6 |
  | Large | 200 | 288 | 20.4 | 26.5 |

  The Manchu Chariot counted heavy, not artillery (the designer, 2026-11-27), moves both classes' averages, and so
  the budgets from then on, measured on the current catalogue:

  | Size | Budget, the Chariot artillery | Budget, the Chariot heavy | Budget, every piece eligible | Promotion 5 at most | 8 × 8 prices | Repriced |
  |---|---|---|---|---|---|---|
  | Small | 124 | 125 | 136 | 117 | 123 | 122 |
  | Medium | 151 | 147 | 152 | 137 | 137 | 136 |
  | Large | 288 | 279 | 272 | 256 | 217 | 214 |

  The fifth, from 2026-11-28: promotion premiums of 5 at most, scaled over the board's length
  ([pieces.md](pieces.md#promotion-premium)), lower the pieces that promote, and the averages with them. The last,
  from 2026-11-29: every board at the 8 × 8 price ([pieces.md](pieces.md#prices-for-each-game)), the small board's
  riders dearer, the large board's cheaper. Repriced, 2026-11-29: the palace pieces, the Janggi Soldier and the
  Amazon ([pieces.md](pieces.md#consistent-prices)), the Amazon 2 cheaper. From 2026-12-03, each class priced as
  its core pieces are dealt (below): small 121, medium 134, large 211.

  Every piece is eligible (the user, 2026-11-28), but for one a palace or a river holds where there is none, and no
  price cap bars any. Each class has core pieces, named by the designer (Stated, 2026-12-03: "I expect 80% of all
  Cavalry to be ..."), dealt 80% of the time; the rest are its outliers, the cheap and the dear alike, dealt seldom
  but never not at all ("seldom is not never!"):

  From 2026-12-20, five tiers (the user, that day: "some pieces which are much more powerful and much more
  expensive"; "the most expensive of these pieces should be showing up at around 5% ... the rest should be more common
  and should bite into that 80%"; "let's make that 45 / 25 / 25 / 5"; then a fifth "to distinguish between merely
  inexpensive verse 'bargain basement'", which "should only be about 5%", its share taken from the cheap, Proposed).
  No outlier is dealt more often than a core piece of its class; what it would have past that goes to the core
  (Proposed, agreed the same day). A class with no piece of a tier shares that tier's draws among the others, as the
  infantry, all of whose cheap pieces are weak, does:

  | Class | Core (45%) | Strong (25%) | Cheap (20%) | Rare (5%) | Weak (5%) |
  |---|---|---|---|---|---|
  | Leader | Tafl King, Western King, Xiangqi General, Evangelist, Janggi General | Abbot, Dragon King, Missionary, Fairy General, Apostle, Draughts King | the rest | Prophet | Silver General |
  | Heavy | Dragon Horse, Rook, Janggi Chariot (cheap at first, for want of a tier named when it came, the user, 2026-12-20: "Why is Chariot (Janggi) showing up as cheap when it costs more and is more capable of Rook (Western)?") | Queen, Manchu Chariot, Chancellor, Dragon Bishop | the rest | Amazon | Lance |
  | Infantry | Janggi Guard, Janggi Soldier, Courtier, Makruk Pawn, Xiangqi Soldier, Man | Noble, Minister, Berolina Pawn, Witness | — | Courier, Western Pawn | Shogi Pawn, Xiangqi Advisor |
  | Cavalry | Camel, Horse, Janggi Elephant | Zebra, Knight | the rest | Knightrider | Xiangqi Elephant |
  | Artillery | Janggi Cannon, Grasshopper | Xiangqi Cannon (the user, 2026-12-20: "let's go ahead and make Cannon (X) strong instead of 'core'") | the rest | — | — |

  As no outlier is dealt more often than a core piece of its class, the Xiangqi Cannon, a strong tier of one beside a
  core of two, is still a third of the artillery's draws at the budget recommended (25% would be more than the 22.5%
  each core piece has, so the three share 70% alike); being strong, it is no longer what a core piece rises to.

  The budget prices a class's piece at what one drawn of it costs on average, each tier at its share; that is a
  little less than at the core's price, but the purists' budgets, which are larger, set the recommended ones as
  before (129, 137, 211, 179).

  Before 2026-12-20, each class had core pieces, dealt 80% of the time, and outliers, cheap and dear:

  | Class | Core (80%) | Outliers |
  |---|---|---|
  | Leader | Tafl King, Western King, Xiangqi General, Evangelist, Janggi General | the cheaper (the Checkers King, since 2026-12-18) and the dearer |
  | Infantry | Minister, Berolina Pawn, Janggi Guard, Janggi Soldier, Courtier, Makruk Pawn, Xiangqi Soldier, Man (infantry, and core, since 2026-12-18) | Noble and Shogi Pawn (left open by the designer; outliers, Proposed), the rest |
  | Heavy | Chancellor, Dragon Bishop, Dragon Horse, Rook | Bishop (left open; an outlier, Proposed), the Swede (since 2026-12-18), the rest |
  | Cavalry | Zebra, Knight, Camel, Horse, Janggi Elephant | Giraffe and Shogi Knight (left open; outliers, Proposed), the rest |
  | Artillery | Janggi Cannon, Grasshopper, Xiangqi Cannon (left open; core, Proposed, or artillery would have two) | the rest |

  After the Tafl and Checkers pieces were repriced by what they earned, the user, 2026-12-18: the Tafl
  King and the Man core, the Checkers King and the Swede cheap outliers, "given what they can and can't do in this
  game compared to the rest of their class".

  Each draw takes a core piece 80% of the time, an outlier the rest, evenly within each, among those the slot can
  pay for. The budget and each class's share of it are reckoned at the price such a draw expects, 80% the core's
  average and 20% the outliers', so that a slot can pay for its core pieces (the designer, 2026-12-03: "you may not
  be reserving enough for spending within each class"), and the bit left over, a tenth, on top. Once the kingdom is
  full, the dealer spends what is left on making pieces dearer, a step at a time, spread through the classes (no
  piece rises twice till every other that can has risen once), a core piece only to a core piece and an outlier
  only to an outlier, so that the share the draw gave stays, then on lifts, dearest first, keeping only the few
  points no step fits. Filling a drafted army deals only what is left, balancing
  the classes around what was drafted, which is never replaced.

  A budget above the recommended one buys dearer pieces, and the dealer strives to exhaust it, whether dealing a
  whole army or finishing a draft (the user's rules of 2026-12-04, Stated): first on pieces, then on lifts; at least
  one leader per 20 pieces, a floor and not a ceiling, but no more leaders than an "equally insane" budget needs;
  half infantry; the rest even among heavies, cavalry and artillery, the surplus spread the same way; at least 80% of
  the kingdom filled. Where the three do not divide evenly, heavies are never the fewest: what does not divide by
  three goes to the heavies first, then to the cavalry or the artillery alike, and in at most a third of armies does
  either outnumber the heavies (the user, 2026-12-23, #781, Stated: "To the extent they aren't actually equal, err on
  the side of heavy being the most common of the 3"). Past the 80%, while squares are free and the budget allows, the
  rest of the kingdom goes first to the heavies, cavalry or artillery, whichever the army has fewest of, then to
  infantry if none of those can be afforded, a leader for each 20 pieces always (the user, 2026-12-23, Stated); one
  of the three the army has more of only when nothing else fits. And what is still left goes to dearer pieces even if the classes skew, kept as balanced as can
  be without leaving it unspent. The core and outliers describe what predominates at the recommended budget; above
  it, a piece rises to its class's dearer outliers as readily as to its core (the user, 2026-12-04). In order:
  rises within each class, spread evenly; past a few points (10; the user: "10 is still suspect, but sounds
  reasonable"), rises from a core piece to an outlier at the recommended budget too; then, with every piece its class's dearest, the cheapest piece
  becomes a dearer piece of another class, whichever leaves the army nearest its aimed composition, a leader only
  when no other class will take the budget; then two pieces swapped at once, when no single step fits what is left.
  On a small board, the points freed by the swaps that keep pieces out of enemy kingdoms are spent again the same
  way. The most a game's creator may set is the dearest piece's price for every square of the kingdom.

  From 2026-12-16 (the user's issue 668: pieces raised to their class's dearest, the cheap ones all but
  gone, armies alike), an army is dealt by weight. Its aim is 80% of its kingdom, rounded up: leaders a twentieth
  (at least one), infantry half, the rest a third heavies, a third cavalry and the remainder artillery, the counts
  shared among those three at random for each army, so that a remainder falls to each as often. The budget is that
  aim at each class's core average price, with no tenth on top; but the first leader at its core's dearest (the
  Tafl King, 74) and a remainder of the three at the dearest of them, so that whichever leader and class an army is
  dealt, its other pieces are paid for as averaged (measured: otherwise a small army's heavy was all but never a
  Dragon Bishop or a Chancellor). The dealer deals the leaders first, then the heavies, cavalry and artillery in a
  random order, then the infantry, so that any squeeze on what is left falls on the class whose core prices differ
  least (4 or 5). Each piece is drawn by group first: core 80%, cheap outliers 15% and dear outliers 5% (dear: above
  the core's average price). Then it draws a piece of the group evenly, each the less likely the more of it the army
  holds. Each piece spends no more than leaves the pieces still to come their classes' cheapest, not counting those a
  palace holds. A group that has no piece the slot can pay for passes its turn to another. Squares still free take a
  piece only of a class short of its share, and only of the group drawn, unless the army is short of 80%. What is
  left goes to lifts, which a purist never buys. Only if the kingdom is full does what the lifts cannot take make
  pieces dearer, within their group. On a small board, the points the exchanges free are no longer spent again.
  Measured over 2,000 armies of each size, any game's pieces:

  | Size | Budget, 21 | Budget, 22 | Core | Cheap outliers | Dear outliers | Occupancy (least) | Infantry |
  |---|---|---|---|---|---|---|---|
  | Small, 3 × 2 | 121 | 105 | 79% | 16% | 5% | 95% (83%) | 53% |
  | Medium, 4 × 2 | 135 | 118 | 78% | 17% | 5% | 94% (88%) | 53% |
  | Custom 10 × 10, 4 × 3 | 159 | 147 | 79% | 17% | 4% | 96% (83%) | 50% |
  | Large, 6 × 3 | 211 | 176 | 79% | 17% | 4% | 90% (83%) | 52% |
  | Custom 20 × 20, 8 × 4 | 382 | 265 | 80% | 16% | 4% | 87% (81%) | 51% |

  The teams' armies, lifts included, differ by under 4 points on average.

  The deal before it dealt the core 76–80% too, but piled each class onto a few pieces (the Minister and the Berolina Pawn
  each nearly a fifth of all pieces; the Rook, the Swede, the Camel and most core infantry next to none; the Tafl
  King most leaders). From 22 each core piece of a class comes about as often as another, on a small board within
  three to one (the Rook and the Chancellor). A purist whose game's pieces are dear cannot fill 80% of its kingdom on
  this budget, and is dealt as it is, on the same budget as every seat, fewer and dearer pieces worth as much
  (*Stated*, the user, 2026-12-16: "leave them as they are. Every seat gets the same budget, and a dear game fields
  fewer pieces"). Over 500 deals of
  each size, occupancy before and after: Tafl 65–75% to 44–50% (a King of 74, then Swedes at 14), Western
  83–100% to 71–83% (a King of 70; Pawns and Knights at 8), Fairy 86–100% to 81–87% (its only leader costs 76).
  Othello's army of one or two Evangelists is expected (*Stated*, the user, 2026-12-16: "Maybe we'll consider
  giving her some weaker, non-leader pieces later").

  On a small board, kingdoms two ranks deep (the small and medium games; Proposed), the designer's conjectures of
  2026-12-03 (Stated): a piece whose movement is overly restricted ("can't leave palace, can't cross river") is
  never dealt at random; nor is one that can leap into an enemy kingdom from where it starts ("e.g. Giraffe"): such
  a piece is placed only where it cannot, swapped with another, or else exchanged for a piece of its class that
  cannot, the points freed spent again. Only dealing and filling at random leave them out; a player may still draft
  them. Left so for now (the user, 2026-12-20, once every game had palaces and any could have rivers: "let's leave
  it alone for now"). Perhaps later, river-hindered pieces such as the Xiangqi Elephant dealt there when the board
  has rivers ("Small boards should sometimes have rivers so it should be possible to have a Xiangqi Elephant
  _sometimes_ on a small board"), or only when rivers quarter it; still never where one could leap onto a piece at
  once, which would make it rarer there.

  How much of each class's pieces are core pieces (500 armies a board, with palace pieces, at the budget dealt;
  measured 2026-12-03):

  | Class | Small | Medium | Large |
  |---|---|---|---|
  | Leader | 80.7% | 80.3% | 81.9% |
  | Infantry | 79.1% | 79.2% | 79.7% |
  | Heavy | 80.7% | 81.2% | 79.7% |
  | Cavalry | 81.2% | 81.1% | 80.3% |
  | Artillery | — | 80.7% | 80.4% |

  (2,000 armies a board, by seeds spread apart: seeds in a row draw alike at first, and 500 armies give only 500
  leaders.) Read: the designer's 80% in each class ("90% is already showing red flags", 2026-12-03). Three things had
  pushed it off: an upgrade let an outlier rise to a core piece but never the reverse (95–99% core), so each now
  rises within its group; a slot whose share was below its class's cheapest core piece (the leaders, 67 to 74,
  beside outliers of 65 and 66) drew an outlier, so the group is drawn first and its cheapest taken if what is left
  pays for it; and on the small board, a core leaper that could reach an enemy kingdom was exchanged for an outlier
  (cavalry 68% once placed), so it is exchanged for a core piece moved where it may stand (81% placed). Points
  left unspent: 1.8 on the small and medium boards, 0.3 on the large, on average (at most 8–11), for lifts.
- Pieces confined to a palace are left out, as quick games have no palaces; a piece with powers along
  palace lines, such as the Janggi Soldier, is not (Stated, 2026-11-05). River pieces are left out
  unless the game has rivers (each area restriction says which terrain it is about, `Terrain`, and
  whether it confines the piece to it, `IsConfining`).
- *Gap*: lifts are not bought with what is left of the budget, as nothing plays a lifted restriction yet.
- Done: all four armies alike, one picked at random for every seat and laid out as each seat's own, so
  symmetrically. A game over offers to play again with the same armies (dealt by the same seed, alike if they
  were; drafted again as they were drafted) or, as before, new ones. *Stated* (2026-11-06): it may be an
  option of a game set up by hand too, the creator then crafting all four kingdoms as they craft their own.
  *Done* (2026-11-12): the custom set-up asks how the armies come to be, one choice of four (*Stated*): each
  player drafting their own (the default where the game is draftable), the creator drafting one army that every
  seat then has, laid out alike in its own kingdom, every army at random (the default elsewhere), or one army at
  random for everyone. A drafted game may set the points each seat spends (`DraftBudget`; the box starts at the
  ruleset's own). *Stated* (2026-11-12): no army may have more to spend than its kingdom's squares, each filled
  with the dearest piece on offer (`DraftBudgetLimit`); a budget set higher is held to it, and the lobby's box
  goes no higher. What a seat keeps unspent starts its score in the game, but counts in no one's points or
  experience (`GameState.Unspent`, `EarnedBy`). The standings were counted again from the games themselves
  (migration `RecountStandings`, *Proposed*, accepted by the user 2026-11-12): every standing cleared and every game over rated again, in the
  order the games ended, so that the points and experience given away before are gone. While the creator
  drafts for everyone, the other open seats are held back (`HeldSeat`): no one may claim them, and the lobby does not list the game as waiting for players, until the draft is over.
  *Done* (2026-12-17, the user's issue 675): an army dealt at random chooses what its points left over do
  (`CreateGameRequest.Surplus`, the lobby's "Armies dealt for": *More diverse armies* or *More powerful pieces*;
  *Stated* 2026-12-18: sold as that choice, "not more starting points"). *Diverse*, the default, fills its kingdom
  with pieces, then buys lifts, and only then keeps up to its most starting points as score rather than make its
  pieces dearer; and it never trades up the last piece of a kind (*Stated*, 2026-12-18), which
  *stronger* does. *Stated* (2026-12-17): "points should only be kept as score if they can't be spent on any pieces
  or lifts that the player is allowed to have"; "Lifts should be bought LAST, not first, only after there is no more
  space for pieces"; a purist, who gets no lifts, keeps its reserve whole. *Done* (2026-12-18): the
  budget recommended is the larger of a mixed army's (`QuickArmy.TargetBudget`) and what the dearest-needing family's
  army costs with one of each of its pieces but its leaders, where its kingdom holds them, else its class's dearest in
  a slot, the rest of its kingdom filled to 80% at its classes' cheapest (`QuickArmy.PuristBudget`; Othello left out, all
  leaders then, and since the Witness's kin, *Stated* (2026-12-25): "I don't think Othello should be driving prices.
  Like the Fairy Chess, there is no tradition to uphold"; and Tafl, whose King and Swedes would have made the large board's 270, *Stated*: "It should
  probably be set aside", and Fairy, no one game's fixed army, *Stated*: "As long as the army is diverse and all the
  pieces show up at least 1% of the time, it is enough"): 129 on small, 137 on medium and 211 on large, all
  Western's. A family army is dealt
  at least one of each of its pieces but its leaders where the kingdom holds them, else as many kinds as it has
  slots, at random, and a slot for each class it has while there is room, those pieces paid for before the rest.
  The most starting points (`MostStartingPoints`, `RulesetDto.RecommendedStartingPoints`) default to the gap between
  those two budgets and the few points an army may be left, 10 (`QuickArmy.FewLeft`; a tenth more, at first, left a
  few armies on the small and medium boards keeping more than it), so that a mixed army keeps that as
  score rather than turn its pieces dear; a most above it is warned of in amber. Every piece is at least 1% of its
  class's draws in mixed armies. Before, the default was briefly one less than the cheapest piece (report a5338989:
  "something less than the least expensive piece", never shipped), and before that a fifth of the recommended budget,
  which left 70 of a 211-point army as score. Measured, with that earlier default, over 1,600 mixed armies per
  size: at the recommended budget, scores average 0.1–1.8; at 1.5× and 2×, the core stays at 80–81% and the dear at
  4–5%, the rest kept as score (about 48 at 1.5× on small, 125 at 2× on large), where a fifth alone had let the
  core fall to 6–34%. *Stronger* spends it all, as before; *random* flips one coin for every army, *random-each* a
  coin per army, and *surprise* rolls a d4 among the four. The server's dice decide, and the deal records each
  seat's reserve (`reserves`), so a game replays as dealt; alike armies all keep the first seat's.
  *Done* (2026-12-17): the classes' shares are the least of each, not the most (*Stated*: "Those are
  for the minimum numbers of pieces of each class filling the 80%. For the other 20%, armies can have more of any
  class to fill the excess space and spend down the budget"; "Try to keep a comparable disposition in the last
  20%"): beyond its aim, an army adds pieces of the classes furthest short of their share first, then of any class,
  till its kingdom is full or nothing fits (mixed armies left a square free with the points for a piece: 13–28%
  before, none now). An upgrade never takes a class below the least the army was dealt, not only the infantry
  ("The main thing to be sure of with high budgets is that the army fills the minimimum amount of space and has the
  suggested minimum number of pieces for each class").
- The Chaturaji 2027 bonuses are × 10, as is the lead a team needs to win by giving up its turns
  (*Proposed*: 100), each read from a table (`Scoring/grand-legions.json`; Chaturaji 2027's own in
  `Scoring/chaturaji-2027.json`) that can be changed apart from the code. Piece values, each piece's
  price and what taking it scores, are read from tables too (`Values/grand-legions.json`,
  `Values/chaturaji-2027.json`), as specification §6.3 asks.
- A river keeps a Xiangqi Elephant on its own side (`RiverCrossing`). *Done* (2026-11-13): the Xiangqi Soldier
  steps sideways once it stands across a river from its kingdom, either river where there are two
  (specification §2); never before, nor where there is no river. Prices are unchanged: its sideways reach counts
  alike on every board. *Stated* (2026-11-06), *done*: a quick game's rivers
  are decided at random, each layout equally likely (none, north–south, east–west, both), through
  the kingdoms or around them equally likely (`QuickTerrain`, kept as the game's terrain); they are
  drawn in blue on the board and told beside the game's name, the armies are picked for them (river
  pieces only with a river), and playing again with the same armies keeps them (specification §2).
  *Proposed*: they are dealt by the same seed as the armies, so a game replays with them; a game
  dealt before rivers were has none.
- The Medium kingdom, 4 × 2, is below the 3 × 3 a palace needs. *Done* (2026-11-13): in every game dealt from then
  on (its first action says so: `edge-palaces`), its palace stands partly outside it, as specification §5 states:
  its back row along the board's edge, 6 squares in the kingdom and 3 on the open board in front
  (`PalaceSquares.EdgeCentres`), never on another army's kingdom. A throne, and any piece drafted, stands only on
  the palace's squares in the kingdom; so do the pieces a palace holds in dealt armies and fills at random, no more
  than its five squares in the kingdom besides the throne.
- Every Infantry piece, not only the three Pawns, may be promoted into a captured piece at the far
  edge (2026-11-06), as specification §6.1 states. Only the Pawns swap back to back; the bots' measure
  of how far an army's pawns have come counts every piece promoted at the far edge.
- Pieces are drawn each by a symbol of its own (2026-11-06; see Stage 7).
- Choosing a quick setup for one's own kingdom in a game set up by hand: *done*, with the draft (Stage 4;
  found so 2026-11-26). A player drafting their own army may, at any point, have the rest filled ("Fill the rest
  of my army at random, and be done"); from an empty kingdom, that is the army a quick game would deal them
  (`QuickDraft.Filled`), and from a part-drafted one, what the budget still pays for, toward the same mix.

Saved settings ([specification §2.1](specification.md#21-saved-settings)), named, shared, and copied
to edit, wait for players to sign in and for storage that lasts.

## Stage 3 — Palaces, thrones and leaders

- A palace (3 × 3) and its throne, per army; palace lines drawn, and steps along them;
  confinement to a palace.
  - Done (2026-11-12): each army's palace, about its throne, in every game dealt from then on whose kingdom has
    room for one (a small or large game, or a custom one at least 3 × 3; a medium game's 4 × 2 too, since
    2026-11-13, its palace partly outside the kingdom). A dealt army's palace is the one nearest its
    throne. In a drafted game each player places theirs first, about a square of their kingdom, then their
    throne in it; where the kingdom has room for one palace only, it is placed for them. The page draws each
    palace's wall battlemented, and a line from each of its cells to its throne.
  - Done (2026-11-13): confinement (`PalaceConfinement`). A confined piece in a palace stays in that palace, whosever
    it is; one outside every palace moves freely until it enters one; only the Xiangqi General's flying-general
    capture, onto a leader, takes it out.
  - Done (2026-11-13): a drafted game offers the pieces a palace holds (the Generals, the Guard and the Advisor),
    each placed only on a free square of the player's own palace (`Drafting.PalaceBound`).
  - Done (2026-11-13): steps along its lines (`PalaceSteps`), once its throne is set: the Janggi General, Guard and
    Soldier, in a palace, may step along any line through their cell to the next cell it passes through, toward the
    throne or away; the Soldier only toward its front. A line from a knight's move off the throne passes two cells on
    the way, so takes three steps (specification §5).
  - Done (2026-11-13, *Stated*): the pieces a palace holds in quick armies dealt by the program and in armies filled
    at random, in every game dealt from then on (its first action says so: `palace-pieces`), so that games begun
    before replay as they were dealt. A leader confined to one stands on its throne, as any leader; the others, no
    more than the palace's eight squares besides the throne, on its squares furthest back, then nearest the throne's
    file (*Proposed*). A pinned digest of earlier deals and fills (`QuickArmyReplayTest`) guards the replays.
- Several leaders in one army: throne control, and everything the Chaturaji 2027 rules say of "the Raja",
  said of leaders. *Done* (checked 2026-11-26): every such rule asks of any leader
  ([done](../done.md#asked-2026-11-26)).
- Scoring by piece value, with the Chaturaji 2027 bonuses multiplied by 10 until playtesting says
  otherwise (**Q14**); the game ends as Chaturaji 2027 does, and points decide it. *Done*, but for the playtest.

## Playtest — fixed armies

Before the draft is built: a playtest of stages 1–3, with armies the program sets, and each piece
drawn simply, a shape for its class and a letter for its kind.

## Stage 4 — The draft

- A setup phase before play: each player places their palace and throne (done, in turn:
  2026-11-12), then drafts within the budget, buying lifts and placing each piece, in secret or in
  turn as the game is set; a "fill at random" for each step. Points not spent start the player's
  score.
- Infantry placed beyond the start rows (2, or as the game is set), without start-row powers. *Done*: a piece
  drafted anywhere in its kingdom has its two-square first move only if it starts within its army's start rows
  (`StartRowMoves`), so not on the Large kingdom's third row.
- Pieces confined to a palace placed in it.
- Bots draft too: Random at random, Midas by value, Solomon… evenly.
- Prices for each game: the 8 × 8 price on every board (*Stated* 2026-11-29, in place of each game's own board's
  dimensions, *Stated* 2026-11-06; [pieces.md](pieces.md#prices-for-each-game)). *Done*, in the armies, the draft
  and the scores.
- *Done* (2026-11-12, #225), a first step: in turn and in view, for the quick games, without
  palaces or lifts. Each player sets a throne in their kingdom, then buys pieces one at a time at the
  game's prices, placing each on a free square, until done or the rest is filled at random; points
  left start their score. Bots have their armies filled at random for now. Still to come: drafting
  in secret, palaces, lifts, infantry beyond the start rows, and bots drafting their own way.
- *Done* (2026-11-13): drafting in secret, a choice in the lobby when each player drafts their own army.
  Until every army is drafted, each player is shown only their own team's palaces, thrones, pieces, points
  left and drafting in the log; the API and MCP show it so to the holder of a seat's token, and no army at
  all to anyone else. Still in turn: the seats draft a step each in seat order, as in view; all at once is
  still to come. The server's own bots see everything, as they always do.
- *Done* (2026-11-13): whether allies see each other's armies while drafting in secret, a choice in the lobby
  (and `isDraftHiddenFromAllies` in the API); hidden from allies too, each player is shown only their own.
- *Done* (2026-11-13): drafting in secret is all at once. Each player takes their steps whenever they like, and
  until done may take a piece back (its points refunded) or move their throne or palace; the server's bots draft
  theirs at once. A secret game begun before this replays in turn, as it was played.

## Stage 5 — Points to spend

- Upgrades and promotions bought in play, in a palace with the player's own leader on its throne,
  lowering the score.
- Lifts bought in the draft, and kept in the game. *Begun* (2026-11-26, `LiftAction`, `GameState.Lifts`): while
  drafting, a player may buy off the **area** restriction of a piece they placed, at its catalogue lift: a palace's
  confinement (the Generals, the Guard, the Advisor) or a river's (the Xiangqi Elephant, which then crosses rivers
  and stands in them; the Xiangqi Soldier, which then steps sideways anywhere). The lift stays with the piece while
  it is that kind; a piece promoted into another has the new kind's restrictions. Taking the piece back refunds its
  lift too; an army drafted for all gives each copy its lifts. Each lifted restriction is badged on the piece and
  listed on its card. *Proposed*: a piece a palace holds is still placed in the palace, as it is bought before its
  lift. *Done* (2026-11-26, *Stated*): every **movement** lift, and the Janggi Soldier's palace lines, each moving as
  [pieces](pieces.md#catalogue) tables it (`LiftedMoves`; the Lance's through its own pieces by
  `MovementRule.PassesOwn`); and taking a piece scores its lifts' cost as well as its value. Still to come: lifts
  bought in play.
- Promotion by a piece's own condition, free; Infantry promoting at the far edge, into its own
  promotion or any captured piece; every promotion optional, and able to wait while its condition
  holds. *Done* (2026-11-06, `PromoteOwnAction`, `OwnPromotion`): a Western Pawn on the last row may
  become a Queen, Rook, Bishop or Knight; a Shogi Pawn, Lance or Silver General in the far three rows
  a Gold General, a leader, so an army may gain leaders; a Makruk Pawn a Courtier. The piece stays
  itself, its army's, and scores as what it became. Rows are counted along the army's forward, as
  the far edge is. *Stated (2026-11-06), done*: the Makruk Pawn promotes in an enemy kingdom (any
  seat's its army is not allied with), which follows the board's and kingdoms' sizes; the other
  pieces keep their own rows. A piece that moves to where it may be promoted waits on that
  choice, as a Pawn come to the far edge does ("Promote later" puts it off); otherwise a promotion
  may be taken at the start of a turn, or between moves. Promoting a piece of an enemy army one
  commands takes a die that moves it, as the far-edge promotion does. A retired seat's piece is not
  promoted. Greedy bots promote into the most valuable kind; the others weigh it as any action.
- The four-throne bonus, once for each set of leaders.
- Bots that spend.
- *(Stated 2026-11-27)* **Recruiting in play**, a game option, off by default. A player with the points may recruit
  a fresh piece of any kind in the catalogue, while one of their leaders sits on a throne (anyone's) whose palace
  has room. Recruiting takes the whole turn and costs the piece's price.
  - *Infantry*: one, placed at once on an eligible cell the player picks.
  - *Any other class*: the player names the exact piece (no lifts while it trains), and a marker stands on its cell.
    The piece is lost, points and all, if the leader leaves the throne or any piece moves onto the marker before it
    is ready.
  - *Two at once, by dice*: with two free palace cells (in one palace or two, if several leaders hold thrones) and the
    points, the player may roll instead, and must name pieces of the classes the dice show; slower or unwanted
    classes are the risk.
  - *Rushed training*, instead of a move or a roll: two dice for one piece in training. Both show its class: it is
    ready and may move now (twice, on doubles). One shows it: it is placed, to move next turn. Neither: it is lost,
    points and all.

  | Class | Ready on the player's |
  |---|---|
  | Infantry | this turn |
  | Cavalry, Artillery | next turn (2nd) |
  | Heavy | 3rd turn |
  | Leader | 4th turn |

  *Stated* (the user, 2026-11-27, answering Q-R):

  | Point | Answer |
  |---|---|
  | "Never drafted" | A fresh piece, of any kind in the catalogue: not a prisoner, nor one recycled, escaped, promoted or out of the game for any other reason |
  | Dice for two trainings show 5 or 6 (Infantry or Leader) | The player picks which |
  | Who spoils a training by stepping onto its marker | Any piece, the player's own or an enemy's |
  | The marker on the board | Blocks moves as a piece would; a piece that jumps may jump over it |
  | The points spent | Lower the score at once, as other purchases in play |

  Bots must recruit, guard trainings and spoil the enemy's (stepping onto a marker, driving a leader off a throne).

## Stage 6 — Special powers

- Start-row powers: the two-square first move, *en passant*, which may take any enemy piece that
  moves two squares or more against the pawn's forward, past it, from two squares away
  (specification §3). *Done*
  (2026-11-05) for the Western Pawn, with start rows 2 for the double step, and *en passant* wherever
  the pawn started (`StartRowMoves`); its special-power bonus is
  3, its value 9 (*Proposed*, [pieces.md](pieces.md#value)). *Done* (2026-11-25): start rows as a setting, from 1
  to 6 (*Proposed*), in *New game*.
  *Done* (2026-11-06): *en passant* out of turn, as a chance like the face-off, for no die, and on
  the player's own turn as an ordinary move; open to each player until their own next turn ends, or
  the piece moves on (`Passage.Closed`).
- Castling (specification §6.4). *Done* (2026-11-05) for the Western King with a Western Rook
  (`Castling`): the King steps two cells toward a Rook of its own in one orthogonal line, at least
  three away with nothing between, and the Rook goes to the cell the King passed over; not where an
  enemy piece could capture on the King's start, the cell it passes or where it lands. As the Rook
  then stands on the cell passed, the King is never taken *en passant* for it.
- The flying-general capture (specification §6.4). *Done* (2026-11-05) for the Xiangqi General
  (`FlyingCapture`): it may take a leader along an open orthogonal line of any length, nothing
  between, moving onto its cell; bots see it as an attack, and a King may not castle across such a
  line. *Done* with palaces: the General's confinement, suspended outside every palace.
- The leader face-off: a decision out of turn, open for as long as the two leaders face each other;
  a flashing button while it is open, and optionally a pause when it first opens (specification §6.4).
  *Done* (2026-11-05) for the Janggi General (`FaceOff`), but for the pause: the rules offer each
  seat its chances (`ChancesOf`), the table shows each as a flashing button, and a bot is asked
  after every action whether to seize one (`IDeciding.Seize`). *Proposed*: no chance is open while
  the game waits on something else (dice, a promotion, an offer or a proposal, the roll-off), nor
  for a seat retired or against a retired seat's leader; and the bots call a face-off only when it
  widens their side's lead. *Done* (2026-11-26): the optional pause, a setting of the game's creator, from 5 to
  120 seconds (*Proposed*), once for each chance a person's General first has; meanwhile only that player may act,
  and no bot decides.

## Stage 7 — Looks

- Every kind its own look, in both piece sets; the class told at a glance (spec §8). *Done* (2026-11-06):
  each kind has a symbol of its own, the chess symbols for the pieces named as chess's, the elephant for the
  elephants; like pieces have like symbols (the Generals a star, the Dragons their piece winged, the Amazon
  and Chancellor varied Queen and Rook, the Knight's kin varied Knights). Beneath the symbol, its class's
  emblem, small and unlike any piece's symbol, and beside it the piece's abbreviation, every piece its own
  (all Stated; the emblems' looks *Proposed*). Still to come: above the symbol, a badge for each kind of
  restriction lifted (Stated), once lifts are kept in the game.
- Telling a player what a piece is and does. *Done* (2026-11-06): hovering over a piece names it, its
  owner and its class; clicking on any piece, the player's or not, tells of it at the side of the
  window: as labelled facts, its owner, square, class and value; a diagram of where it moves and
  captures, turned as the board shows its army, an arrow at its forward edge; its powers, those every
  piece of its sort has (common: every leader leads its army) apart from its own (special: castling,
  say); and what holds it back (`IRulesApplying.GuideOf`, `GameViewDto.Kinds`, `PieceCard`). *Proposed*:
  the diagram is found by the game's own move generator (`MoveDiagrams`): the piece alone on the
  centre of an empty 9 × 9 board, facing up, a dot where it may move, as the board marks one, a ring
  in the danger colour where it may capture, an enemy put on each square in turn; a piece that hops
  has a piece two squares ahead to hop over. What the board or the rules add (a river, the two-cell
  first move) is left to the powers and restrictions. The moves are told in words as well
  (`MovementText`), for clients that draw nothing; the powers come from the rules the game plays, and
  the restrictions as the catalogue words them, without what lifting them costs, as quick games lift
  none.
- **Pieces under their own game's names** (asked 2026-11-26, low priority, "nice to have"): a family bot (Naresuan,
  say) playing an army of its game's pieces shows them by that game's names (the Western Rook as Makruk's Ruea), and
  the card makes clear the name is an alias. Makruk is only the example (the user, 2026-11-26: "there are likely
  similar gaps for pieces for other games"): seven pieces are played by other games too (`.Also` in
  `GrandLegionsPieces`: the Western King by Makruk, the Rook by Makruk, Xiangqi and Janggi (Shogi has its own King,
  Rook and Bishop, as its pieces are mercenaries), the
  Knight, the Courtier, the Xiangqi Horse by Janggi, and others), and every family's names are wanted. The pieces'
  data knows only which other games play a piece (`PieceGuide.AlsoIn`), not what they call it; only Makruk's Khun,
  Met, Ma and Ruea are named, in a comment. Also to check: pieces left out as redundant that some game plays and are
  not yet marked so, which would leave its bot without them; and pieces kept twice, as each game's own: Makruk's
  Noble (the Khon) steps as Shogi's Silver General does, the Silver alone promoting. *(Proposed)*: `AlsoIn`
  becomes each game's name for the piece, with its source; the game's view names each army's pieces by its family,
  if it has one; the card heads the alias, the piece's own name beneath ("Ruea, Makruk's name for the Rook"). Only
  the family bots' armies are named so; a person's army keeps the common names. Its size (2026-11-26): the client
  shows piece names in 13 components, and the server's game log writes them into its lines, each to name by army.
- Playtest, as Chaturaji 2027 was, and act on what it asks for: among other things, the Chaturaji 2027
  bonuses, the leader bonus of 60, and the Pawns' promotion premiums
  ([pieces.md](pieces.md#still-open)) (**Q14**).

## Later

- More kingdoms than four, or of unequal size.
- More pieces.
- Secondary palaces (**Q5**), as the playtest of 2026-11-15 details them
  ([N1 to N5](../playtesting/2026-11-15-specification.md#n-future-roadmap-secondary-palaces-oq7)): a game
  option; a piece settles, consumed, at the centre of a free 3 × 3 footprint, the player choosing where in it the
  local throne, plainer than a primary throne, stands; recruiting into it, perhaps at a premium; all but mercenary
  placement needing its throne held, a Raja there commanding only its pieces; razing, perhaps, later. Not before
  promotions and lifts can be bought. *Proposed* price: the settler and as many points again as it was worth.
  Which pieces may settle, and whether friendly neighbours may stand round the footprint, are left to that time.
- Kingdoms smaller than 3 × 3, with the palace partly outside the kingdom. *Done* for kingdoms 2 deep (see Stage 2).
- Games without palaces: bare thrones, and no palace-bound pieces in the draft.
- Custom pricing (asked 2026-11-25, not needed now): a game's creator sets the pieces' prices, or prices move with
  how often each piece is bought and how it fares (dynamic pricing).
- Custom pieces (asked 2026-11-25, not needed now): pieces described in a file (JSON or XML), their moves, powers
  and promotions, priced by the sheet's rules.
- **Zaturnine Zphere**, a third game (asked 2026-11-25, not needed now): a board of hexes over an icosahedral sphere,
  persistent, with many players, alliances made and broken as it goes, and fog of war. Left open: how turns pass
  among many players (in rounds, or each on their own clock), and what terrain there is and what it does.
  The user's ideas of 2026-12-05:
  - **Resources on squares**, needed to build, ransom and hire pieces and to raise palaces and other buildings: iron,
    gold, horses, elephants, camels, giraffes, zebras, grasshoppers, and so on.
  - **Buildings** needed to train, upgrade and imprison.
  - **Prisons of limited room**: so many captives a square, so players must build more prisons, ransom, hire or free
    pieces to make room; prisons may be upgraded to hold more. The most dangerous pieces may need solitary
    confinement, at the cost of special technology and more room, to lower their chance of escaping. Prisoners may
    riot, killing guards or escaping in numbers.
  - **Technology to learn**: a player new to the map has little (forward movement, say), and must learn the rest,
    by research, trade or purchase from other players (orthogonal, diagonal, capturing, jumping, leaping, sliding),
    to make stronger pieces and gain special powers: a 4X-style technology tree.
