# The grand game — Pieces

The pieces of the [grand game](specification.md), as listed in the designer's spreadsheet,
[`pieces.xlsx`](pieces.xlsx) (till 2026-12-20 `docs/Other Potential Pieces.xlsx`, from when it listed pieces still
proposed), grouped by class (within a class, not necessarily most valuable first). The spreadsheet is the source;
this page is a readable copy of it, and the two are changed together. Its columns keep related things together (from
2026-12-23): the piece and its moves (A–G), its promotion (H–J), the parts of its value (K–Q), what it costs and how
often it is dealt (R–U), and its lifts (V–W). The **Columns** sheet says what each one is. Its column T, the price, is
one formula for every row: a piece marked a mercenary in column R costs its value less MercenaryShare of it, and one
naming a loyal twin in column S at least 1 less than that twin, so the rows may be sorted in any order, every column
together.

## Value

A piece's value is the sum of the sheet's columns (`=K+L+M+N`, the base value, column O, plus the premium, P):

| Part | What it counts |
|---|---|
| Leader bonus | 60 for a leader; 50 for a piece that may promote into one ([below](#leader-promotion-bonus)); else 0 |
| Reach | the cells it could move to or capture on from d4, on an empty 8 × 8 board |
| Promotion premium | what the chance of promoting is worth ([below](#promotion-premium)) |
| Special-power bonus | what its powers are worth, where reach does not count them |
| Limitation devaluation | what its restrictions take off |

Reach replaced a direction bonus and a speed bonus (counted twice), which overvalued long leaps and
hops, and undervalued a piece that moves along many lines at once. Reach follows the values chess
players use (Queen 27, Rook 14, Bishop 13, Knight 8, King 8, against 9, 5, 3, 3) and a compound
piece is worth about its parts (Chancellor 22 = Rook 14 + Knight 8).

- Reach counts the moves a piece's rules allow, wherever they are allowed: a piece with palace
  lines counts them, and an infantry piece forward as up the board.
- A hopper needs a piece to hop, and on an empty board has none: its reach is counted with a piece
  on every cell next to it (the Grasshopper 8, the Janggi Cannon 10). The Xiangqi Cannon moves as a
  Rook does (14), but takes only by hopping (−4).
- A power that reach does not see is a special-power bonus: the Xiangqi General's flying-general
  capture is worth 7. The Western Pawn's start-row powers are worth 3 (*Proposed*, 2026-11-05; 1
  before *en passant* was widened to take any enemy piece moving against the pawn, past it): 1 for the
  double first step, 2 for an *en passant* that may now, now and then, take a heavy piece. To be
  settled by playtesting (**Q14**).
- The sheet counts reach on 8 × 8, and every game, on any board, plays at that price
  ([Prices for each game](#prices-for-each-game)).

### Limitation devaluation

A restriction is devalued only for what reach does not already count (*Stated* 2026-11-12, after the
Xiangqi Elephant was found priced as the Alfil though it is the weaker piece; *Proposed*: the points):

- a [binding](#binding): −1 for half the board, −2 for a quarter or less;
- a palace: −2;
- a leap that a piece on the way can block: −1;
- a move or area restriction that takes something away: −1 (a Western or Makruk Pawn cannot take
  straight ahead, so a piece there stops it dead; a Soldier may not go back).

A restriction that only restates how the piece moves costs nothing, as for the Rook or the
Knightrider: a slider blocked by a piece in its path (the Lance), a piece that takes what is straight
ahead (the Shogi Pawn), a hopper that must hop (the Grasshopper, whose reach is already counted with
pieces to hop). Each had −1 before, now gone.

### Promotion premium

*Stated* (2026-11-28, the Lance priced 34 on the small board, dearer than any other heavy piece): "promotion
seems relatively rare so I don't think it should weigh much into the price as it asks players to pay a lot for
something which may never actualize. I don't think promotion potential should ever cost more than 5 points ...
probably 1 or 2 points is much more balanced and reasonable"; and scaling rather than dividing. *Done*: in play, a
premium is what the promoted piece *does* more (a leader's worth as a target, its 60, left out, as the leader
promotion bonus is) over the 8 × 8 board's length, never over the rows to the zone, and never more than 5; on every
board alike since 2026-11-29 ([Prices for each game](#prices-for-each-game)):

| Piece | Promotes to | Gain | Premium | Price | Before |
|---|---|---|---|---|---|
| Lance (Shogi) | Gold General | 2 | 0 | 4 | 20 |
| Knight (Shogi) | Gold General | 4 | 1 | 3 | 18 |
| Rook (Shogi) | Dragon King | 4 | 1 | 15 | — |
| Bishop (Shogi) | Dragon Horse | 5 | 1 | 13 | — |
| Pawn (Shogi) | the far edge (Rook) | 13 | 2 | 3 | 17 |
| Pawn (Western) | Queen | 22 | 3 | 8 | 9 |
| Pawn (Berolina) | Queen | 25 | 3 | 5 | 6 |
| Pawn (Makruk), Soldier (Xiangqi) | the far edge (Rook) | 12 | 2 | 4 | 4 |
| Noble, Soldier (Janggi), Minister, Courtier, Courier | the far edge (Rook) | 6 to 11 | 1 | 6, 6, 5, 4, 9 | 7, 7, 6, 5, 9 |
| Man | King (Checkers); the far edge (Rook) | 8; 10 | 1 | 5 | 13 |

The gain is the promoted piece's value less a leader's 60 and less the piece's own value without its premium; the
premium is the gain over 8, rounded. Every Infantry piece not confined to its palace may also promote at the far edge
into any captured piece, which is not known when the army is bought, so that option is priced as a promotion into a
stand-in, the Rook; such a piece pays the higher of its own premium and this one. The value is also what the piece
scores when captured, so a piece taken before it promotes hands its captor the premium too.

The workbook has it so since 2026-11-29 (its values are the prices again, and `Values/` with them), its settings on
a sheet of their own (Settings), to be tuned by playtesting: `PremiumFactor` (1), `PremiumLength` (8),
`MostPremium` (5), `FarEdgeTarget` (the Rook) and `LeaderPromotionBonus` (0); `FarEdgeDistance` is no longer used.

Before, the premium was the gain over the rows the piece had to cross and survive, counted on 8 × 8 from row 2 for
Infantry and row 1 for the rest, the far edge over 6 rows, with no ceiling (a premium factor of 1 broke even if one
in "distance" such pieces got through). It gave the Shogi Pawn 16, the Shogi Knight 13 and the Lance 12.

The sheet's formulas name what they look up (`PieceNames`, column B; `BaseValues`, column O) and its settings, so
that sorting the rows breaks none of them (*Stated* 2026-11-25), and a row added below is found as well. The settings
once sat beside the first rows of pieces (Z1:AA5), so that a sort carried them off with those rows, and every
promotion's premium then looked up the wrong cells; on their own sheet, no sort of the pieces reaches them
(2026-11-27).

### Leader promotion bonus

None, *Stated* (2026-11-25): "it throws the pieces way out of balance and makes them unplayable". A piece that may
promote into a leader is priced as any other, its promotion by its premium alone: the Lance is worth 4 (reach 4 +
premium 0), the Shogi Pawn 3 (1 + 2), the Shogi Knight 3 (2 + 1), the Man 4 (reach 2 + powers 4 − limits 2). The
setting stays on the sheet, at 0, should it be wanted again.

Before, from 2026-10-31, such a piece started from a bonus of 50, as a leader starts from 60, since the premium
assumes the whole distance crossed, where a Lance with an open file may reach the far three ranks on its first move.
It made them the dearest pieces bar the leaders (the Lance 56, dearer than the Amazon). Changed in place: a game
already dealt keeps the armies it was dealt, but prices and scores them anew.

### Prices for each game

The sheet prices every piece on an 8 × 8 board, and every game plays at that price, whatever its board. *Stated*
(2026-11-29): "Let's simplify to the 8x8 price on every board. Making it more expensive either means the game gets
slow, we need to increase the budget (which begs the question why we raised the price), or users need to do the
work of raising the budget when they create the games" (and: "A Ferari doesn't cost more if the owner buys it where
they have access to highways"). *Done*: a piece's price is its sheet value, its promotion premium counted again as
[the premium](#promotion-premium) has it, on 8 × 8, less its sheet premium (kept, as the sheet has it, in
`Values/grand-legions-premiums.json`; the two the same, since the workbook was brought in step); never below 1
(*Proposed*). The price is what the piece costs in a quick
army and what taking it scores. The quick games' budgets, a formula over the prices, follow them: small 122,
medium 136, large 214 (since the pieces were [repriced](#consistent-prices); 123, 137 and 217 before).

Before, from 2026-11-06 (*Stated* then: each game's pieces priced on its own board, from its actual dimensions),
reach was counted again from the centre of the game's board and the premium over its length, so the riders grew
dearer with the board:

| Piece | Sheet | Small (6 × 6), before | Large (12 × 12), before | Every board, now |
|---|---|---|---|---|
| Knight | 8 | 8 | 8 | 8 |
| Knightrider | 12 | 8 | 20 | 12 |
| Rook | 14 | 10 | 22 | 14 |
| Queen | 27 | 19 | 43 | 27 |
| Amazon | 37 | 29 | 53 | 35 (since [repriced](#consistent-prices)) |
| Pawn (Western) | 9 | 9 | 7 | 8 |
| Giraffe | 4 | 1 | 8 | 4 |

### Binding

Some pieces can never leave part of the board, whatever is paid: a piece that moves only diagonally
keeps to one colour, half the board; the War Engine keeps to a quarter, the Alfil and the Xiangqi
Elephant to an eighth, the Threeleaper to a ninth. Whatever stands on the rest, a leader above all,
is safe from it. Such a piece's limitation devaluation is set by the share of the board it can
reach, apart from any other restriction it has:

| Reaches | Devaluation | Pieces |
|---|---|---|
| a half | −1 | Bishop, Camel, Courtier, King (Checkers), Man |
| a quarter or less | −2 | War Engine, Alfil, Threeleaper |

The Xiangqi Elephant has −3 in all: −2 for its binding, as the Alfil, and −1 for its blocked leg.
The river binds it further (it keeps to its own half, where it reaches seven cells), but a quarter or
less already costs the most a binding costs, so the river adds nothing. It was −2, priced as the
Alfil, though it is the weaker piece (2026-11-12). The
Advisor has −2 for its palace, which binds it more than its colour does. A bound piece is not
worthless: two Bishops on opposite colours cover the board between them, which is why the
devaluation is a point or two, and not a fraction of the value.

The value is what the piece costs in the draft, what a promotion into it costs in play, and what
capturing it scores ([specification §6.2](specification.md#62-points-scoring-and-spending)).

## Catalogue

"Lifts" gives the cost of lifting the movement restriction and the area restriction, in that
order; "—" means there is none to buy. A restriction that the piece's own move imposes (a piece
that moves only diagonally never leaves its colour) cannot be bought off, and has no lift.

**What each lift does** (*Stated*, 2026-11-26, the designer accepting every proposal of open question Q-L). A lift
is priced at what it adds to the piece's value, as the value is counted ([Value](#value)), plus a point: the
Horse's 2 is its −1 for a blocked leg, plus 1, and makes it a Knight costing a point more than a Knight bought
outright.

| Piece | Lifted | It then |
|---|---|---|
| Horse (Xiangqi) | Movement, 2 | leaps as the Knight |
| Elephant (Janggi) | Movement, 2 | leaps 3+2 freely, as the Zebra |
| Elephant (Xiangqi) | Movement, 2 | leaps 2+2 freely, as the Alfil |
| Elephant (Xiangqi) | Area, 3 | crosses rivers, and stands in them |
| Knightrider | Movement, 3 | leaps on past an occupied landing |
| Soldier (Xiangqi), Soldier (Janggi) | Movement, 2 | also steps straight back |
| Soldier (Xiangqi) | Area, 3 | steps sideways anywhere, not only across a river |
| Soldier (Janggi) | Area, 3 | steps diagonally forward anywhere, not only along palace lines |
| Pawn (Western), Pawn (Makruk) | Movement, 2 | also takes the piece straight ahead |
| Pawn (Berolina) | Movement, 2 | also takes diagonally ahead |
| Lance (Shogi) | Movement, 2 | slides forward through its own army's pieces, stopping on or before another's |
| Cannon (Janggi) | Movement, 3 | may hop a Cannon, and take one |
| Grasshopper | Movement, 9 | also steps one square any way, as the King |
| Generals, Guard (Janggi), Advisor (Xiangqi) | Area, 5 | leaves its palace |

Two prices changed with these moves (2026-11-26, *Proposed*, by the same count): the Grasshopper's, 3 to 9, as the
King's steps add eight cells; the Janggi Soldier's area lift, 2 to 3, as its forward diagonals add two. Taking a
piece scores what its lifts cost, as well as its value (*Stated*, 2026-11-26), so that what was paid for it is
not lost to its captor.

The dice name a class, not a piece ([specification §6.1](specification.md#61-the-chaturaji-2027-rules)).

### Leaders

| Piece | Moves | Restrictions | Powers / promotion | Value | Lifts |
|---|---|---|---|---|---|
| Dragon King (Shogi) | Any distance orthogonally, or one square diagonally | — | — | 78 | — / — |
| Fairy General (custom) | One square in any direction, or leaps 2+1 | — | — | 76 | — / — |
| King (Tafl) | Any distance orthogonally; captures by custody, with a second piece | — | [Custody](#jumping-and-custody) | 68 | — / — |
| King (Western) | One square in any direction | — | Castling | 70 | — / — |
| King (Shogi) | One square in any direction | — | A mercenary, as every Shogi piece; no castling, so 2 less than the Western King | 68 | — / — |
| General (Xiangqi) | One square orthogonally | Area: its 3 × 3 palace | Flying-general capture | 70 | — / 5 |
| General (Janggi) | One square orthogonally, or diagonally along palace lines | Area: its 3 × 3 palace | Leader face-off; palace lines | 66 | — / 5 |
| Gold General (Shogi) | One square orthogonally, or diagonally forward | — | — | 66 | — / — |
| Silver General (Shogi) | One square diagonally, or straight forward | — | → Gold General in the far three ranks | 65 | — / — |
| King (Checkers) | One square diagonally; takes only by [jumping](#jumping-and-custody) a piece next to it | One colour (by its move) | [Jump chains](#jumping-and-custody) | 63 | — / — |
| King (Draughts) | Any distance diagonally; takes only by jumping, [flying](#jumping-and-custody) | One colour (by its move) | [Jump chains](#jumping-and-custody) | 72 | — / — |
| King (Turkish) | Any distance orthogonally; takes only by jumping, [flying](#jumping-and-custody) | — | [Jump chains](#jumping-and-custody) | 90 | — / — |
| Evangelist | One square in any direction; never takes | — | [Conversion](#the-evangelist) | 70 | — / — |
| Missionary | Any distance orthogonally; never takes | — | [Conversion](#the-evangelists-kin) | 76 | — / — |
| Abbot | Any distance diagonally; never takes | One colour (by its move) | [Conversion](#the-evangelists-kin) | 74 | — / — |
| Apostle | One square in any direction, or leaps 2+1; never takes | — | [Conversion](#the-evangelists-kin) | 78 | — / — |
| Prophet | Any distance in any direction; never takes | — | [Conversion](#the-evangelists-kin) | 89 | — / — |

### Infantry

| Piece | Moves | Restrictions | Powers / promotion | Value | Lifts |
|---|---|---|---|---|---|
| Pawn (Shogi) | One square forward | Move: blocked straight ahead | → Gold General in the far three ranks | 3 | 2 / — |
| Pawn (Western) | One square forward; captures one square diagonally forward | Move: blocked straight ahead | First move two squares; *en passant*, of any enemy piece moving two squares or more against it, past it, from two squares away; → Queen, Rook, Bishop or Knight on the last rank | 8 | 2 / — |
| Guard (Janggi) | One square orthogonally, or diagonally along palace lines | Area: its 3 × 3 palace | Palace lines | 4 | — / 5 |
| Noble (Makruk) | One square diagonally, or straight forward | — | — | 6 | — / — |
| Soldier (Janggi) | One square forward or sideways (diagonally forward along palace lines) | Move: may not go back; Area: palace diagonals only | Palace lines | 4 | 2 / 3 |
| Minister | One square orthogonally | — | — | 5 | — / — |
| Courtier | One square diagonally | One colour (by its move) | — | 4 | — / — |
| Pawn (Makruk) | One square forward; captures one square diagonally forward | Move: blocked straight ahead | → Courtier on the sixth rank | 4 | 2 / — |
| Soldier (Xiangqi) | One square forward, or sideways | Move: no sideways before crossing the river, never back | — | 4 | 2 / 3 |
| Advisor (Xiangqi) | One square diagonally | Area: its 3 × 3 palace | — | 2 | — / 5 |
| Courier | One square in any direction | — | — | 9 | — / — |
| Pawn (Berolina) | One square diagonally forward; captures one square straight forward | Move: blocked diagonally ahead | → Queen, Rook, Bishop or Knight on the last rank | 5 | 2 / — |
| Man (Checkers) | One square diagonally forward; captures by [jumping](#jumping-and-custody), diagonally forward | One colour (by its move) | → King (Checkers) or King (Draughts) on the last rank | 4 | — / — |
| Man (Draughts) | One square diagonally forward; captures by [jumping](#jumping-and-custody), diagonally forward or backward | One colour (by its move) | → King (Checkers) or King (Draughts) on the last rank | 5 | — / — |
| Man (Turkish) | One square straight forward or sideways; captures by [jumping](#jumping-and-custody), straight forward or sideways, never back | — | → King (Turkish) on the last rank | 9 | — / — |
| Witness | One square in any direction; never takes | — | [Conversion, one piece each way](#the-witness) | 8 | — / — |

Any Infantry piece that reaches the far edge may also be promoted into any captured piece, as in
Chaturaji 2027.

The Man is infantry, *Stated* (2026-12-18: "Maybe they should be infantry, as per their
normal movement instead of cavalry/artillary as per their abnormal capture movement ... Let's make it infantry"):
it moves as a Pawn does, and its capture, a hop over the piece taken, is a power, priced as one. So it moves on the
infantry's die, stands with the infantry, and may be promoted at the far edge into a captured piece; that premium
(the Rook's 14 less its 4, over 8: 1) makes it 5. Before, it was artillery, at 4.

### Heavy / Slider

| Piece | Moves | Restrictions | Powers / promotion | Value | Lifts |
|---|---|---|---|---|---|
| Lance (Shogi) | Any distance straight forward | Move: blocked by pieces in its path | → Gold General in the far three ranks | 4 | 2 / — |
| Amazon | Any distance in any direction, or leaps 2+1 | — | — | 35 | — / — |
| Queen (Western) | Any distance in any direction | — | — | 27 | — / — |
| Manchu Chariot | Any distance orthogonally, or leaps 2+1 | — | Captures also by hopping one piece, at any distance beyond, orthogonally | 24 | — / — |
| Chancellor | Any distance orthogonally, or leaps 2+1 | — | — | 22 | — / — |
| Dragon Bishop (custom) | Any distance diagonally, or leaps 2+1 | — | — | 21 | — / — |
| Dragon Horse (Shogi) | Any distance diagonally, or one square orthogonally | — | — | 17 | — / — |
| Rook (Shogi) | Any distance orthogonally | — | → Dragon King in an enemy kingdom | 15 | — / — |
| Chariot (Janggi) | Any distance orthogonally | — | Slides along a palace's lines too | 15 | — / — |
| Rook (Western) | Any distance orthogonally | — | — | 14 | — / — |
| Bishop (Shogi) | Any distance diagonally | One colour (by its move) | → Dragon Horse in an enemy kingdom | 13 | — / — |
| Bishop (Western) | Any distance diagonally | One colour (by its move) | — | 12 | — / — |
| Swede (Tafl) | Any distance orthogonally; captures by custody, with a second piece | — | [Custody](#jumping-and-custody) | 7 | — / — |
| Preacher | Any distance in any direction; never takes | — | [Conversion, one piece each way](#the-witnesss-kin) | 26 | — / — |
| Friar | Any distance orthogonally, or leaps 2+1; never takes | — | [Conversion, one piece each way](#the-witnesss-kin) | 21 | — / — |

Shogi has its own Rook and Bishop, *Stated* (the user, 2026-12-19, report 2e56492e: "If
shogi should have a rook-like piece and a bishop-like piece, we need to create additional pieces for this because
all shogi pieces should be mercenaries but the ones we have should not be mercenaries"; and "include suitable
promotions from Bishop (Shogi) to Dragon Horse and from Rook (Shogi) to Dragon King"). Each is priced as the Western piece it moves as, with
its premium: the Rook's gain, the Dragon King's 78 less a leader's 60 less 14, is 4, over 8 rounding to 1; the
Bishop's, the Dragon Horse's 17 less 12, is 5, also 1. Shogi has its own King too, the Western King not Shogi's,
*Stated* (the user, 2026-12-19: "If we need to be able to deal the piece, then it needs its
own since it needs to start as a mercenary and be valued accordingly"): see [Leaders](#leaders). A mercenary stays one
whatever it is promoted into.

The Shogi Rook and Bishop promote in an enemy kingdom, as the Makruk Pawn does, not in
the far three ranks, which on the small board are half of it; and a piece that has stood where its own promotion may
be taken keeps it wherever it goes, from the move that took it there or away on: so it may promote on a move leaving
its zone, as in Shogi, or at any later time. *Stated* (the user, 2026-12-19, open question Q1: "(b) an enemy kingdom,
as the Makruk Pawn"; "(b) as Shogi"; Q2, the promotion never lost: "I'm okay with that, as long as we are
consistent"), for every piece with a promotion of its own. That the Dragon King is a leader, so that a Shogi Rook promoted
gives its army one more, is intended, *Stated* (the same day: "We already stripped away the premium for the potential
to promote to new leader. This is also consistent with Lance which is a cheap mercenary which can quickly become a new
leader"). Their prices stay as they are.

Janggi has its own Chariot, *Stated* (the user, 2026-12-20, open question Q3: "The Janggi Chariot needs its own
piece"): it slides as the Rook does, and along a palace's lines too, wherever the throne stands
([specification §5](specification.md)); the Janggi Cannon hops along those lines as well. *Proposed*: priced as the Rook, with 1
for the palace lines, which a piece uses only in a palace: 15. The Janggi Cannon's hops along the same lines went
unpriced, leaving it at the Grasshopper's 8 (the user, 2026-12-20: "we added capability to the Cannon (J) --
specifically moving on the diagonals -- but we didn't adjust its price which is still equal to grasshopper"); now
they are priced as the Chariot's, at 1: 9 (the sheet's R31). It stays core, between the Grasshopper (8) and the
Xiangqi Cannon (10), which is strong. The Janggi General, Guard and Soldier had their palace
lines from the first; the Guard's were tried in play and found worth nothing more ([below](#the-guards-palace-lines)).

### Cavalry / Leaper

| Piece | Moves | Restrictions | Value | Lifts |
|---|---|---|---|---|
| Knightrider | Repeats 2+1 leaps in one direction | Move: each landing cell short of the last must be empty | 12 | 3 / — |
| Zebra | Leaps 3+2 | — | 8 | — / — |
| Knight | Leaps 2+1 | — | 8 | — / — |
| Knight (Shogi) | Leaps 2+1, only forward: two squares straight forward and one to either side; → Gold General in the far three ranks | — | 3 | — / — |
| Camel | Leaps 3+1 | One colour (by its move) | 7 | — / — |
| Horse | Leaps 2+1 | Move: the first square of the two-square leg must be empty | 7 | 2 / — |
| Elephant (Janggi) | Leaps 3+2, as the Zebra, but along a bent path: one orthogonal step, then two diagonal steps outward | Move: each cell on the way must be empty | 7 | 2 / — |
| Giraffe | Leaps 4+1 | — | 4 | — / — |
| Elephant (Alfil) | Leaps 2+2 diagonally | One cell in eight (by its move) | 2 | — / — |
| Threeleaper | Leaps three squares orthogonally | One cell in nine (by its move) | 2 | — / — |
| Elephant (Xiangqi) | Two squares diagonally | Move: the square between must be empty; Area: may not cross the river; one cell in eight (by its move) | 1 | 2 / 3 |
| War Engine | Leaps two squares orthogonally | One cell in four (by its move) | 2 | — / — |
| Pilgrim | Leaps 2+1; never takes, [converting one piece each way](#the-witnesss-kin) | — | 7 | — / — |

### Specialty / Artillery

| Piece | Moves | Captures | Restrictions | Value | Lifts |
|---|---|---|---|---|---|
| Cannon (Xiangqi) | Any distance orthogonally | By hopping one piece, at any distance beyond | — | 10 | — / — |
| Cannon (Janggi) | Over exactly one piece, to any cell beyond, orthogonally, and along a palace's lines | Same | Move: must hop exactly one piece; may neither hop nor capture a Cannon of either kind | 9 | 3 / — |
| Grasshopper | Along any line, over the first piece met, to the cell just beyond | Same | Move: must hop, landing just beyond | 8 | 9 / — |
| Herald | Any distance orthogonally, or over one piece to any empty cell beyond | Never: it [converts one piece each way](#the-witnesss-kin) | — | 16 | — / — |

### Jumping and custody

Four pieces, rows 41 to 44 of the sheet (added by the designer, 2026-11-13; the columns they left open filled in
by the program's rules, *Proposed*), come from Checkers and Tafl and take in ways no other piece does.

**Two of each** (*Stated*, the user, 2026-12-23: "rather than complete replacing the old checker pieces with more
power pieces ... we actually want to suppliment them"). Checkers has two Men and two Kings: the Man (Checkers), core,
and King (Checkers), cheap, as English Checkers has them; and the Man (Draughts) and King (Draughts), both strong, as
International Draughts has them. Either Man promotes into either King, its player choosing; a flying King strikes further, but is a dearer piece
to lose. Palamedes, the Checkers purist, may be dealt all four.

**Turkish draughts** (*Stated*, the user, 2026-12-23: "Should we allow the checker player to also have checkers from
Turkish checkers which I understand move orthogonally?"; "Please do"). The Man (Turkish) steps and jumps straight forward or sideways, never back, and the King (Turkish) slides and flies along
rows and columns. Moving orthogonally, they reach both colours, as no other Checkers piece does. The Man (Turkish)
promotes into the King (Turkish) alone, and the diagonal Men never into it (the user, 2026-12-23: "somehow the
Turkish variants seem too different... like going from janitor to CEO"). As with our other Checkers pieces, nothing forces a capture, though Turkish draughts' own rules force
the largest.

**Jumping** (the Kings and the Men). The piece takes a piece next to it, diagonally, by jumping over it
to the empty cell just beyond; from there it may jump again, as often as it can. *Proposed*:

- nothing forces a capture (*Stated*, 2026-11-13): the piece may stop after any jump; it need not take all it
  could, nor take at all;
- each jump is picked apart (*Stated*, 2026-11-13: "The player needs to pick each jump individually"): the first
  uses a die, as any move does; then, while the piece can jump on, its player picks the next jump, using no die, or
  stops (*Stop jumping*). So where two ways end on one cell, the player picks which pieces are taken;
- the Man (Draughts) jumps either way diagonally, forward or backward, though it steps only forward (*Stated*,
  the user's issue #742, 2026-12-22: "Ordinary checker men should be permitted to capture enemy pieces both forward
  and backward", "Ordinary movement remains forward-only"); the Man (Checkers) only forward, as it steps.

**Flying** (the Draughts King; *Stated*, issue #742: "Checker kings should adopt the flying-king movement rules used
in International Draughts"). Inspired by International Draughts'
king, as the game plays it: it slides any distance diagonally onto empty cells, and jumps the first piece on a
diagonal, next to it or any number of empty cells away, landing on any empty cell beyond it, up to the next piece; then, as any jumper, it may jump again,
changing direction. Each jump is a move of its own, and the piece it took is gone before the next. Where it could
reach a cell both by sliding and by jumping, the move there jumps. The Checkers King steps one cell diagonally and
jumps only a piece next to it.

**Custody** (the Tafl King and the Swede). Both capture, though not by landing on the piece taken: each needs a
second piece to cooperate. Moving next to an enemy piece, orthogonally, with a cooperating piece just beyond that
one, it captures it; every piece so held about it at once. The cooperating piece may be:

- one of its player's own pieces;
- a piece of an army they command;
- an ally's piece (*Stated*, playtest 2026-11-15, B7).

**The edge and the corners** (*Stated*, the user's issue #741, 2026-12-22: "An enemy piece can be
captured when it is trapped between a moving friendly Tafl piece and ... The board boundary on the opposite side";
"Corners can also serve as hostile supporting positions"). A custodian that moves next to an enemy with the board's
edge just beyond it, or an empty corner cell, takes it, as if a cooperating piece stood there. The edge holds only for
the custodian that moves: it "does not become an independently hostile square", so a piece of its team closing on a
custodian standing still needs the custodian on the far side.

**The shieldwall** (*Stated*, issue #741, "inspired by traditional Hnefatafl shieldwall
captures"). A custodian that moves takes, all at once, two enemy pieces or more in an unbroken row along an edge
when:

- each end of the row has a piece of its team just beyond it, or one end has and the other is the board's corner
  (the row reaching the corner, or a corner cell, whatever stands on it, beyond it);
- each enemy in the row has a piece of its team just inward of it;
- the custodian is one of those pieces, at an end or inward.

Its player takes them. A piece custody takes in the same move is taken once.

**Capture in place** (*Stated*, issues #741 and #742). Called *execution* until 2026-12-24, when
the user renamed it (*Stated*: "we are taking captives, not killing them. They can still ransom or be escaped";
"'capture' offers the most clarity and offers the best consistancy. We can include the prepositional 'in place' when
needed for clarity, but the UI should prefer being concise when this is unambiguous"; no outside bot needed the old
name kept). An enemy is hemmed in when every neighbour that counts is off the board or holds a piece of the family of
the player's team:

| Family | Pieces | Neighbours that count | Pieces needed |
|---|---|---|---|
| Tafl | Tafl King, Swede | the four orthogonal | one at least (a corner leaves two) |
| Checkers | the Men and Kings of Checkers, Draughts and Turkish draughts | the four diagonal, or the four orthogonal | two at least of the ring; the rest of it any pieces of the team |

A Checkers piece keeps to one colour, and a cell's diagonal neighbours are of its colour, its orthogonal ones of the
other; on the diagonal ring alone, an army of one colour could never hem in an enemy on the other (*Stated*, the
user, 2026-12-23: "a player could have hundreds on dark and none left on light and then just be completely
destroyed"; "allow for encirclement which is orthogonal as well as diagonal"). So either ring, whole, hems in; a mix
of the two does not, nor does a ring at a distance, whose gaps the enemy could step into (*Proposed*). And four
Checkers pieces about one enemy would be rare, so any pieces of the team close the ring, so long as two of it are
Checkers pieces, and only those capture (*Stated*: "maybe we should count other pieces if at least 2 are checker
pieces").

**Trapped.** Every take without moving, a capture in place, Tafl's or Checkers', or a conversion without moving
([Othello](#converting-by-the-edge-converting-leaders-and-converting-without-moving)), is only of an enemy that is
trapped: one with no move of its own to an empty cell next to it (*Stated*, the user, 2026-12-25, on report 6387f69a,
where two Men on the inner diagonals of a Rook on the board's edge captured it though the cell beside it was empty:
"the checker pieces shouldn't be able to somehow trap everyone; they should normally need to capture and work together
to keep pieces safe. If they create or allow a hallway by which a rook can come in and take a King and haven't opened
anywhere for the king to escape, I'm not sure we should create a rule to compensate for that"; and "we need comparable
rules for Tafl and Othello pieces which can do moveless captures and conversions"). So a leaper, which never moves next
to itself, is caught by a whole ring; a Rook, a Bishop or a leader beside an empty cell it could move to steps out,
unless that cell too is held. A conversion by a move is unchanged.

**Trapped.** Every take without moving, a capture in place, Tafl's or Checkers', or a conversion without moving
([Othello](#converting-by-the-edge-converting-leaders-and-converting-without-moving)), is only of an enemy that is
trapped: one with no move of its own to an empty cell next to it (*Stated*, the user, 2026-12-25, on report 6387f69a,
where two Men on the inner diagonals of a Rook on the board's edge captured it though the cell beside it was empty:
"the checker pieces shouldn't be able to somehow trap everyone; they should normally need to capture and work together
to keep pieces safe. If they create or allow a hallway by which a rook can come in and take a King and haven't opened
anywhere for the king to escape, I'm not sure we should create a rule to compensate for that"; and "we need comparable
rules for Tafl and Othello pieces which can do moveless captures and conversions"). So a leaper, which never moves next
to itself, is caught by a whole ring; a Rook, a Bishop or a leader beside an empty cell it could move to steps out,
unless that cell too is held. A conversion by a move is unchanged.

The Turkish Man and King keep to no colour, but they too take only by jumping, so they capture in place as the other
Checkers pieces do (*Stated*, the user, 2026-12-24, #786: if "they capture by jumping... they should still be able
to capture by surrounding like we allowed the other checker pieces"; were they to take as a Soldier does, it would
be "overpowered").

Only pieces of that family count; a ring of mixed families hems in nothing. As its move, one of the ring, of an
army the player commands, may take the enemy where it stands: nothing moves, and the piece need not be able to move
itself. It uses a die that moves its kind, or is the turn's move without dice; each piece captures so once a turn
at most, so two dice may capture twice by two pieces. It is never automatic. The action `capture` (`execute` until
2026-12-24; the games kept were renamed by a migration, *Stated*: "a data migration or just scrapping the games")
names the piece acting (`cell`) and the enemy (`target`).

**Complete encirclement** (*Stated*, issue #741, §4, and open question Q6, 2026-12-23: "as
Copenhagen Hnefatafl"). After a move, and after what custody and a shieldwall take in it, each region next to the
piece that moved is looked at: its empty cells and the pieces of the mover's enemies, joined orthogonally. If no
route through the region reaches a cell on the board's edge, the edge never part of the wall, and at least half the
pieces walling it in are custodians (the user: "Maybe 50%?"), every enemy piece in it is taken at once, by the
mover's player, as the move's own capture; no action is spent. The wall is the pieces of the mover's team; only
friend and enemy count, a berserk custodian "counting for both": it walls in anyone's enemies, and is itself taken
in a region it is enclosed in (*Proposed*, as the user's "berserkers counting for both"). Any piece of the team may
close the wall, as any may close on a custodian; it looks only at the regions next to the piece that moved, as only
that move can have closed one.

**Berserk** (*Stated*, B7): while an enemy holds the custodian's throne, it captures any piece,
friend or foe, held so between it and any other piece.

**Closing on a custodian** (*Stated*, 2026-12-04): the custodian need not move itself. If one already flanks an
enemy and any piece of the team arrives on the opposite flank, the enemy is taken, as if the two had traded roles;
only one of the two need be a custodian. A piece that moves in between two pieces already standing is not taken.
When not berserk, it never takes an ally's piece.

**A berserk custodian standing** (*Stated*, 2026-12-04): "colour maneuvered into place shouldn't matter and
whatever is in between is captured", making it "a dangerous trap for everyone". Any piece, of any seat, arriving on
the far side of whatever stands next to a berserk custodian takes it.

**Who takes** (*Stated*, 2026-12-04): a piece taken by custody is taken by the King Tafl or Swede, berserk or not,
"not the piece which just moved". When the custodian stands, its player scores the piece and holds the prisoner,
and the custodian's count towards defecting starts again. An ally whose move closed the custody
shares the points, the larger half to the one who moved ([rules.md](../rules.md#5-captures--scoring)).

Their values, by the sheet's columns:

| Piece | Leader | Reach | Premium | Powers | Limits | Value |
|---|---|---|---|---|---|---|
| King (Tafl) | 60 | 14 | 0 | +4 | −10 | 68 |
| King (Checkers) | 60 | 4 | 0 | +5 | −6 | 63 |
| King (Draughts) | 60 | 13 | 0 | +5 | −6 | 72 |
| King (Turkish) | 60 | 14 | 0 | +21 | −5 | 90 |
| Man (Checkers) | 0 | 2 | 1 | +4 | −3 | 4 |
| Man (Draughts) | 0 | 2 | 1 | +5 | −3 | 5 |
| Man (Turkish) | 0 | 3 | 3 | +5 | −2 | 9 |
| Swede | 0 | 14 | 0 | +4 | −11 | 7 |

The limits are those [measured in play](#the-tafl-and-checkers-prices-measured) (2026-12-18); the reasoning below
gave the ones before. The flying King (Draughts) reaches as the Bishop does, 13 cells, not 4: 72, against the
stepping King (Checkers)'s 63; the Man (Draughts), jumping backward too, +5 for its powers, not +4: 5, against the
Man (Checkers)'s 4 (*Proposed*, issue #742).

The Draughts King's tier comes from that price, not the other way round (*Proposed*; the user, 2026-12-23: "evaluate
whether that makes sense if the piece is given a price which represents its abilities -- which we still need to
remember limits it to one colour square"). Its 13 cells are the Bishop's, one colour's only, and the limits count that
colour (−1) and its taking only by jumping (−1). At 72 it is dearer than any core leader (70 at most) and the
cheapest of the strong (72 to 78), just below the Abbot (74), which also slides diagonally on one colour, never
taking but converting. Part of its −6 was measured on the stepping King, not the flying one; until the Draughts King
is measured in play itself, its price, and so its tier, is a reasoned guess (backlog: Checkers: measure the Draughts
pieces). Each Man is tiered by its price too (*Stated*, the user, 2026-12-23: "If we are keeping checks man at 4, it
should stay core. If draughts man is 5, it should be stong ... to keep pricing and tiers consistent"): the Man
(Checkers), 4, core, as the other core infantry; the Man (Draughts), 5, strong, beside the Minister (5).

The Turkish pieces (*Proposed*, 2026-12-23), by the same columns: neither keeps to one colour, so neither has that
limit (−1). The King (Turkish) reaches as the Rook does, 14 cells. At first it was 74 and strong, two above the
King (Draughts). It was 82 and rare from 2026-12-23, *Stated* (the user, 2026-12-23: "it certainly should be higher
than King (Draughts) which can't get to half the board ... one of the most expensive leaders (probably rare)"), and
is 90 since 2027-01-02 (the user, seeing one play: "terrifying how quickly it can move, how much it can take, how
little can stop it"; 90 "sounds reasonable", though perhaps still not enough). Its powers are +21, not +5:

- +13 for the jump chains: not only several pieces in one move, but at any distance along its lines, turning
  corners, and twice in a turn the dice give two moves; only a piece with no empty cell beyond it, against the edge
  or backed on the line, is safe from it;
- +8 for what d4 reach hides: a diagonal slider's 13 cells from d4 fall to about 9 near an edge and cover only one
  colour, while a Rook's 14 hold anywhere and cover both, so the King (Turkish) flies over every file and rank to any
  square.

That makes it the dearest leader, above the Prophet (89), and still a reasoned guess until measured in play.

The Man (Turkish) reaches three cells, not two, and jumps three ways: 6 before its premium. The premium follows the
King it promotes into: 1 when that King was 74 (7 on the board), 2 at 82 (8), 3 at 90 (9). That is dearer than the
Man (Draughts), as the user expected (2026-12-23: "I expect Man (Turkish) will be stronger than Man (Draughts)"),
and strong. Both prices, and so both tiers, are reasoned guesses
until measured in play (backlog: Checkers: measure the Draughts and Turkish pieces).

- Reach counts the cells a piece moves to or takes on. A jump takes on the cell next to the jumper, which its
  step reaches already, so a jump adds no reach.
- Powers: taking several pieces in one move, whose worth is guessed below. A jump chain can go on and on: +5
  for the King, +4 for the Man, which jumps only forward. Custody takes up to the three pieces about the cell
  (+4).
- Limits: a Checkers piece keeps to one colour (−1, [Binding](#binding)) and takes only by jumping, which
  needs the cell beyond empty (−1). A custodian captures by custody, which needs a second piece. That costs
  what taking only by hopping costs the Xiangqi Cannon (−4).
- The Man may promote into the Checkers King (either Man into either King), a leader, but with no
  [leader promotion bonus](#leader-promotion-bonus). Its [premium](#promotion-premium) is what the King does
  more (67, less a leader's 60, less its own 4: 3) over 8: none. Before 2026-11-28, the 63 promotion would gain
  (67 less 4), over 7 rows: 9, and a value of 13.
- The sheet also says the Tafl King "can permanently escape the game". **Escape**, *Stated* (2026-11-13): on its
  own army's far corner (the right-hand corner of the far row, as the army faces; z26 for Black on the largest board),
  and only there, the Tafl King may leave the board, by a deliberate move or on a die that moves it; and, *Stated*
  (2026-11-19), at once, with no die, on the move it gets there; and, *Stated* (2026-11-20), as a piece is promoted:
  at any point of its own turn, with no die, the turn going on, staying the default. Off the board
  no one can take it. It comes back only as a prisoner escapes, on doubles that move it, to its home.
  *Proposed*: while it is away its army plays on as one whose leader was taken, and a fled King, like a prisoner,
  holds no ground: if it was its team's last piece on the board, the game ends as when a team is left alone.
  The escape is unpriced: its worth is an [open question](../open-questions.md).

**What taking several is worth**, *Proposed* (2026-11-13). The designer asked for a guess, first for custody,
noting that both its pieces are held back by not taking alone, then for the jump chain. Custody was first priced
at +1, as taking at most three pieces at once, and the jump chain at +2. Both undervalue it. A guess at what each
adds, over the one piece a move takes:

| Factor | Custody | Jump chain (King) | Jump chain (Man) |
|---|---|---|---|
| A chance, in a move, of a capture of two or more pieces | 1 in 10 | 1 in 10 | 1 in 15 (forward only) |
| The dice letting the piece move then | 1 in 2 | 1 in 2 | 1 in 2 |
| The player seeing it and choosing it | 4 in 5 | 9 in 10 (a chain is plain to see) | 9 in 10 |
| The worth of the extra pieces taken, on average | 10 points | 12 points (a chain may take more than two) | 12 points |
| Times it may happen in a game | 10 | 10 | 10 |
| Product | 4.0 | 5.4 | 3.6 |
| Powers | +4 | +5 | +4 |

From 2026-11-13:

| Piece | Value before | Value from 2026-11-13 |
|---|---|---|
| King (Tafl) | 71 | 74 |
| Swede | 11 | 14 |
| King (Checkers) | 64 | 67 |
| Man | 54 | 56 (13 since 2026-11-25, 4 since 2026-11-28) |

These were later measured in play (below).

#### The Tafl and Checkers prices, measured

The user, 2026-12-18: "prioritizing checking the values for both the Tafl and checker pieces"; "The outliers are
defined by their price which should follow their value as pieces." So, *Proposed*, their prices follow what they
earned in 200 mixed games on the medium board (Ragnar, Palamedes, Philidor, Sage and Tactician; per piece and game
it was dealt in, the points it took, and how often it was taken; a piece taken by custody credited to the
custodian that moved, the points of those whose partner moved, 1,607 in all, to neither):

| Piece | Price before | Points taken | Lost | Earns as | Price from 2026-12-18 |
|---|---|---|---|---|---|
| Swede | 14 | 7.4 | 72% | the Noble (6), 6.2, and the Zebra (8), 8.4; the Rook, at 14, 58.6 | 7 |
| King (Tafl) | 74 | 11.6 | 89% | the Western King (70), 10.3, lost 65% | 68 |
| King (Checkers) | 67 | 3.7 | 99% | below the Silver General (65), 4.6; the Gold (66), 13.7 | 63 |
| Man | 5 | 4.1 | 53% | the Makruk Pawn (4), 4.9, and the Courtier (4), 5.4 | 4 |

The difference is taken from their limits: a custodian, which never takes alone, and a jumper, which needs the cell
beyond empty, are held back more than first guessed. The Man stays an outlier among the infantry, by its price.

### The Berolina Pawn, the Manchu Chariot and the Courier

Three pieces, rows 45 to 47 of the sheet (added by the designer, 2026-11-13, with their names, classes and
moves; the columns they left open filled in by the program, *Proposed*):

- **Pawn (Berolina)**, from Berolina chess: the Western Pawn turned about, moving one square diagonally forward
  and taking one square straight forward. It promotes as the Western Pawn does, on the last rank. Without its
  double first step or *en passant*, which Berolina chess also has.
- **Manchu Chariot**, from Manchu chess, where it is the one piece of its side that combines three: it moves as a
  Rook, leaps as a Knight (not as a Xiangqi Horse, whose leap may be blocked: the sheet says "Knight-like"), and
  also takes as the Xiangqi Cannon does, by hopping one piece. A heavy piece, as the Chariot it grows from is
  (the designer, 2026-11-27; artillery before, as the sheet had it).
- **Courier**: moves exactly as the Western King does, one square in any direction, without a leader's standing
  (*Stated*, 2026-11-13). Its symbol is a winged hat.

All three are **Fairy** pieces, as the Chancellor, of Capablanca chess, is: each is of a chess variant, not of
Western chess or Xiangqi itself, so a Western or Xiangqi purist (Philidor, Sun Tzu) is never dealt or drafts one
(the user, 2026-12-12, report fe5753b8: "The only infantry a western purist should have is the Pawn (Western)";
purists "should only have pieces from the EXACT game which inspire them"). The Berolina Pawn still promotes on the last rank, as the Western Pawn does.

Their values, by the sheet's columns:

| Piece | Leader | Reach | Premium | Powers | Limits | Value |
|---|---|---|---|---|---|---|
| Manchu Chariot | 0 | 22 | 0 | +2 | 0 | 24 |
| Courier | 0 | 8 | 1 | 0 | 0 | 9 |
| Pawn (Berolina) | 0 | 3 | 3 | 0 | −1 | 5 |

- The Chariot's reach is the Chancellor's; the Cannon's capture adds +2.
- The Berolina Pawn's premium is the Western Pawn's, a Queen, over 8 (25 ÷ 8, about 3; before 2026-11-28, over
  6 rows, 4); unlike that Pawn,
  it has no first-move powers (the Western Pawn's +3). Its move is blocked diagonally, as the Western Pawn's is
  straight ahead (−1).
- The Courier's premium is the far edge's, a Rook, over 8 ((14 − 8) ÷ 8, about 1).

### The Evangelist

A leader, row 48 of the sheet. The designer added it on 2026-11-19, with its name, class, move and power; the
program filled in the columns left open (*Proposed*). It steps as the Western King does, one square in any
direction, but never takes.

**Conversion**, inspired by Othello, which has no such piece. After it moves, each unbroken line of enemy pieces that runs from next to it
to another of its player's pieces becomes its player's. A line runs in any of the eight directions, and its pieces
stay where they stand (*Stated*: the sheet). A line converts only if:

- all its pieces belong to one enemy;
- none of them is a leader (*Stated*), unless the Othello pieces about it are as many as
  [converting leaders](#converting-by-the-edge-converting-leaders-and-converting-without-moving) asks (*Stated*,
  2026-12-24, not yet built).

*Proposed*:

- **Who it converts for:** the pieces become the Evangelist's own player's, whoever moved it (an army's
  commander, say).
- **What counts as an enemy:** any seat not on its team. An ally's pieces are never converted.

*Stated* (2026-12-04):

- **Closing on an Evangelist:** the Evangelist need not move itself. Any other piece of its own player's that
  arrives to close a line on an Evangelist standing converts the line, as if the two had traded roles. An ally's
  piece does not: that "would be inconsistent with how the Evangelist worked when it moved before and also be
  ambiguous towards the resulting conversion". So, as before, the piece ending a line must be the Evangelist's own
  player's.
- **Conversion before custody:** where a piece would be both converted and taken by custody (an Evangelist with a
  King Tafl or a Swede), it is converted.
- **The points:** a converted piece is no prisoner. Converting an enemy's piece scores its new player twice what
  taking it would (*Stated*, 2027-01-02: for "the difficulty, investment, and material swing", two pieces aligned
  that cannot capture alone, no ally's help, dear converters); a piece of a retired seat scores nothing, as taking
  it does. It keeps its kind and its promotions. It now faces as its new army does: a converted Pawn moves towards
  its new player's far edge.
- **The quiet-game count:** a conversion resets the count of turns without a capture, as taking a piece does.

Its symbol is a cross, its letters "Ev". It came on 2026-11-19.

Its value, by the sheet's columns:

| Piece | Leader | Reach | Premium | Powers | Limits | Value |
|---|---|---|---|---|---|---|
| Evangelist | 60 | 8 | 0 | +6 | −4 | 70 |

- **Reach:** the Western King's.
- **Limits:** it never captures at all; conversion is its only way to win pieces. A custodian is held back for
  needing a second piece to capture (−4). The Evangelist needs one of its player's own pieces to close a line, and
  cannot capture even then, so it is limited at least as much (−4).
- **Powers:** worth what [taking several](#jumping-and-custody) is, by the same factors. The chance, in a move, of
  a line to convert is 1 in 8. The dice let it move 1 time in 2. Its player sees the line 4 times in 5. A line
  converted averages 15 points, since it is gained as well as lost to the enemy (valued before conversion scored
  half its points). A
  leader risked so near the enemy has it about 8 times a game. The product is 6.0, so +6.

### The Evangelist's kin

Four leaders added on 2026-12-17 at the designer's word: "variations on the Evangelist ... Both convert instead of
capture. Both will also be leaders. (Everything the same as Evangelist except movement)", the first two sliding as the
Rook and the Bishop do, and others that "combine jumping or leaping". All are Othello's, so Desdemona drafts and is
dealt them, as the Evangelist. Names and symbols are *Proposed*:

| Piece | Moves as | Symbol | Letters |
|---|---|---|---|
| Missionary | the Rook | a cross, arrow-tipped | Ms |
| Abbot | the Bishop, keeping to one colour | a saltire (a diagonal cross) | Ab |
| Apostle | the Fairy General: the King's step or the Knight's leap | the Evangelist's cross with the Knight's horseshoe | Ap |
| Prophet | the Queen | both crosses at once | Pr |

Their values, by the sheet's columns:

| Piece | Leader | Reach | Premium | Powers | Limits | Value |
|---|---|---|---|---|---|---|
| Missionary | 60 | 14 | 0 | +6 | −4 | 76 |
| Abbot | 60 | 13 | 0 | +6 | −5 | 74 |
| Apostle | 60 | 16 | 0 | +6 | −4 | 78 |
| Prophet | 60 | 27 | 0 | +6 | −4 | 89 |

- **Reach:** the Rook's, the Bishop's, the Fairy General's and the Queen's, as each moves.
- **Powers and limits:** the Evangelist's, conversion +6 and never taking −4, unchanged by the move, as the Tafl King's
  custody is priced as the Swede's whatever their reach. The Abbot's colour binding takes 1 more, as the Bishop's does
  ([Binding](#binding)). So each costs 2 more than a leader moving as it does with no power: the Apostle (78) than
  the Fairy General (76), the Missionary (76) than the Tafl King (74), whose custody nets nothing (+4 −4); as the
  Evangelist (70) stands to the Western King (70), whose castling is worth 2.
- The Prophet, at 89, is now the dearest piece, so a game's budget cap (every square of a kingdom at the dearest
  piece's price) rises with it: from 78 a square to 89.

### The Witness

An infantry piece added on 2026-12-22 at the designer's word (issue #740): "some weak 'Othello' pieces, only able to
convert one piece at a time". Othello-inspired, as the Evangelist is, so Desdemona drafts and is dealt it; it is row 58
of the sheet. *Stated*:

- it steps as the King does, onto an empty square, and never takes;
- an enemy piece directly between it and a piece of its own player's is converted: one piece in each direction, never
  a line of two or more, though several directions may convert at once;
- only pieces that are not leaders are converted; they keep their moves and powers, and a conversion sets off no
  other.

As the Evangelist's, any other piece of its own player's that moves to hold an enemy against a Witness standing
converts that enemy just the same (*Proposed*: "Everything the same" held for the Evangelist's kin). Its symbol is an
eye, its letters "Wi".

Its value, by the sheet's columns:

| Piece | Leader | Reach | Premium | Powers | Limits | Value |
|---|---|---|---|---|---|---|
| Witness | 0 | 8 | 1 | +3 | −4 | 8 |

- **Reach:** the King's; **premium:** the far-edge promotion every infantry piece has.
- **Limits:** the Evangelist's: it never takes, and needs a piece of its own player's to convert (−4).
- **Powers:** the Evangelist's factors, but a single piece converted, about half a line's 15 points: 1 in 8 × 1 in 2 ×
  4 in 5 × 7 × 8 = 2.8, so +3 (*Proposed*).
- At 8 it costs what the Western Pawn does, and less than the Courier (9), which steps as it does and takes. It is
  dealt as a strong piece of the infantry (the designer: "a core (or maybe strong) infantry piece"), as dearer than the
  core's 3 to 4.

### The Witness's kin

Three pieces added on 2026-12-25 at the designer's word (report bf4f745c): "at least one othello-piece for each class
(e.g. heavy, artillary, cavalary). If/as they are not leaders, like the witness they should only be able to convert
immediately adjacent pieces ... they should be priced as strong pieces; I leave the particulars of their movement and
exact pricing to you." Each converts as the Witness does, one piece in each direction, never takes, and is
Othello's, so Desdemona drafts and is dealt it; rows 63 to 66 of the sheet. Each moves as one of its class's
pieces does, its name, move and symbol *Proposed*:

| Piece | Class | Moves as | Symbol | Letters |
|---|---|---|---|---|
| Preacher | Heavy | the Queen | the Queen, with an eye | Pc |
| Friar | Heavy | the Chancellor | the Rook, with an eye and the Knight's horseshoe | Fr |
| Pilgrim | Cavalry | the Knight | the Knight, with an eye | Pg |
| Herald | Artillery | the Rook, sliding orthogonally, or the Janggi Cannon, hopping one piece to any empty cell beyond | a cannon, with an eye | He |

Each is drawn as the piece it moves as, with an eye at its upper left for the Witness's conversion, outlined in the
piece's colour over what it overlaps (the designer, 2026-12-26, of the first, smaller one: "too close to the border
and too small to see clearly even on my 24 inch screen"; and before, when each was an eye alone, they "look almost
the same even though their movement is ... quite different"); the Herald as the
artillery it is, a cannon, not the Rook it slides as (the designer: its "illustrations looks like illustrations for a
heavy, not for artillery").

The Friar is a second, cheaper heavy, so that an Othello army may afford two (the designer, 2026-12-25: "another
heavy othello-piece with a price around 21 so Desdemonia might afford a second heavy; you can decide the appropriate
weaknesses"). Its weakness is that it never slides diagonally, as the Preacher does.

Their values, by the sheet's columns:

| Piece | Leader | Reach | Premium | Powers | Limits | Value |
|---|---|---|---|---|---|---|
| Preacher | 0 | 27 | 0 | +3 | −4 | 26 |
| Friar | 0 | 22 | 0 | +3 | −4 | 21 |
| Pilgrim | 0 | 8 | 0 | +4 | −4 | 8 |
| Herald | 0 | 17 | 0 | +3 | −4 | 16 |

- **Reach:** the Queen's, the Chancellor's, the Knight's and the Rook's, as each moves.
- **Powers and limits:** the Witness's, conversion +3 and never taking −4, unchanged by the move, as the Evangelist's
  kin keep the Evangelist's; but the Pilgrim's conversion +4 (the designer, 2026-12-26: "I think Pilgrim as core
  makes them too common. Unless you really think 7 is the correct price for them, make them 8 and change them to
  strong"): a leaper finds the cell beside an enemy, with a partner beyond, over any piece in between, and a
  conversion gains a piece where a capture only takes one. Only infantry has the far-edge premium.
- So the Preacher and the Friar cost a point less than the piece each moves as, which takes: the Preacher 26 against
  the Queen's 27, the Friar 21 against the Chancellor's 22; the Pilgrim 8, as the Knight.
- The Herald hops, as artillery must (the designer, 2026-12-27: "Artillary must hop or it is not artillary! And the
  conversion needs to be by sandwiching a piece between another of its same colour ... it should be a strong piece
  and priced accordingly"): it slides orthogonally, or hops one piece of either side, a Cannon too, to any empty cell
  beyond; then converts as the Witness does, an enemy sandwiched between it and another of its player's. Its reach,
  17, is the Rook's slide with the Janggi Cannon's landings beyond a screen that a slide cannot reach; so 16, dearer
  than the Rook (14), which takes but never hops, and than either Cannon (10 and 9).
- Each is dealt in the tier its price falls in (the designer, 2026-12-25: "the tier should follow the price"). The
  Preacher's 26 and the Friar's 21 sit among the strong heavies (21 to 27), and the Herald's 16 above the strong
  Xiangqi Cannon: all three strong; and the Pilgrim's 8, beside the strong Zebra and Knight, strong too.

### Converting by the edge, converting leaders, and converting without moving

Asked in #759 (the user's report 4cbdd80b: "Like Tafl and Checkers capturing pieces without moving, othello pieces
also needs to be able perform to perform conversions when a piece is against an edge or surrounded") and answered on
2026-12-24, and built that day (`Conversion`; the action `convert`). *Stated*, unless marked:

- **Terms:** an *Othello leader* is any of Othello's converting leaders (the Evangelist and its kin); an *Othello
  piece* is any of them, a Witness, or one of [the Witness's kin](#the-witnesss-kin), each of which converts as a
  Witness does. A piece is *adjacent* to a line on any of the eight cells around one of its
  pieces, not on the line. The *edge* closes a line where the cell beyond its far end is off the board, at a side or
  a corner.
- **What it takes**, each line from an Othello piece, or from an Othello leader where the table says so:

  | Line | Its far cap | Also needed |
  |---|---|---|
  | One piece, not a leader | the edge | nothing more |
  | One piece, a leader | the edge | a second Othello piece adjacent to the leader |
  | Several, no leader, from an Othello leader | the edge | a second Othello piece adjacent to the line |
  | Several, a leader among them | the edge | a second Othello piece adjacent to that leader, or a third adjacent to the line |
  | A leader among them, from an Othello leader | any Othello piece | nothing more |
  | A leader among them, from an Othello leader | any other piece of its player's, or the edge | a second Othello leader adjacent to the line, an Othello piece adjacent to the leader, or two other Othello pieces adjacent to the line |

- **Several leaders in a line** (the user, 2026-12-24: "if the line contains multiple leaders to convert and there
  isn't an Othello piece besides each leader, maybe it's not adequate. We should increase the number of othello
  pieces by one for each leader who doesn't have an Othello piece immediately next to him"): where the table asks
  for Othello pieces adjacent to a line holding leaders, it asks for one, and one more for each leader with none of
  them next to it. A second Othello leader adjacent to the line counts one fewer, never under one, which keeps the
  table as it was for one leader (*Stated*, the user agreeing, 2026-12-24).
- **Back ranks:** a piece still in its own kingdom needs one more adjacent Othello piece than the table says, when
  the edge closes its line.
- **Leaders, the Tafl King too,** convert as any piece does once these hold: the Tafl King is no harder to take, so no
  harder to convert, and keeps its escape to a corner. A converted leader is as a Shogi leader hired away: its throne
  and kingdom stay its old player's, and it unsettles that kingdom only as any enemy leader does, by taking the
  throne.
- **Turns:** a conversion by the edge happens on the move that brings the last Othello piece it needs into place, as
  any conversion does.
- **Without moving:** an enemy that steps between Othello pieces is not converted for stepping there. But a single
  piece, never a line, standing between them as the table asks (an Othello piece on one side, an Othello piece or the
  edge on the other; a leader, one more adjacent) may be converted without anything moving, as Tafl and Checkers
  pieces [capture in place](#jumping-and-custody): never automatically, but as one of the player's actions on one of
  those Othello pieces, with a die that moves its kind or the turn's move without dice. So a piece that stepped in is
  safe until the Othello player's next turn. From 2026-12-25, only an enemy that is
  [trapped](#jumping-and-custody), with no move of its own to an empty cell next to it (*Stated*: "we need comparable
  rules for Tafl and Othello pieces which can do moveless captures and conversions").
- **No cap:** each action is one piece's, a move or a conversion without moving, and either may convert several
  pieces. A player with two actions may spend both on one piece, converting without moving and then moving on to
  convert more where it arrives: whatever is legal is allowed, and the enemy must watch for it.
- **Throne bonus:** converting a leader on its own throne scores 20, on another's 10, as taking it there scores
  and entering an enemy throne does, on top of the half of its points that any conversion scores.
- **A Witness converting a leader:** with the Witness on one side of the leader, the cell opposite holds:
  - an Othello leader; or
  - any Othello piece, with a third adjacent to the leader; or
  - any other piece of the Witness's player's, with a second and a third Othello piece adjacent to the leader.

  Each edge at the leader (two, in a corner) stands for one of those adjacent Othello pieces, but for the edge
  opposite the Witness, which stands for the other piece of the last case. So a leader against one edge needs two
  more Othello pieces about it, one more than an Othello leader needs there; in a corner, one.

### The Shogi Knight

Shogi's Keima, row 49 of the sheet, added on 2026-11-20 at the designer's word, the one piece of the families'
games the catalogue lacked: every other moves as a piece already in it, and counts as that game's own. It leaps as
the Knight does, but only the two leaps furthest forward, and promotes as Shogi's pieces do, into the Gold
General, in the far three ranks. The program filled in its columns, by the sheet's rules (*Proposed*):

| Piece | Leader | Reach | Premium | Powers | Limits | Value |
|---|---|---|---|---|---|---|
| Knight (Shogi) | 0 | 2 | 1 | 0 | 0 | 3 |

- **Leader:** it may promote into a leader, but has no [leader promotion bonus](#leader-promotion-bonus), as no
  piece has since 2026-11-25 (before, 50, and a value of 55).
- **Reach:** its two leaps, on any board.
- **Premium:** what the Gold General does more, its 66 less a leader's 60 less its own 2, is 4, over 8: 0.5, so 1
  ([Promotion premium](#promotion-premium)), on every board. Before 2026-11-28, the 63 the Gold General would gain
  it over the 5 rows to the far three ranks: 13, and up to 66 on the small board.
- **Limits:** none. That it goes only forward is its move, which reach counts, as the Lance's; its leap cannot be
  blocked. Unlike the Lance and the Pawns, it does not swap back to back: it can leap out of the way (Stated
  2026-11-25).
- **Mercenary:** as every Shogi piece, it is a [mercenary](specification.md#65-mercenaries). No Shogi piece's
  value counts that, neither as a gain (it may be hired back) nor as a loss (an enemy may hire it), so neither does
  this one's.

Its symbol is the Knight's, with an arrow pointing ahead; its letters "Ke".

### Rule changes

Rules and prices change in place: every game, whenever it was started, is dealt, priced and played by the catalogue
and the rules as they are now (the user, 2026-12-25: "editions which are like flags that never get removed"). There
are no rule editions. If a reported game could only be understood by its old rule, a short-lived feature flag may keep
that rule while the report is diagnosed, and is removed once it is understood. No test preserves an old version of
the game, "only functionality we want to preserve".

### Mercenaries' prices

A mercenary (every Shogi piece, [specification §6.5](specification.md#65-mercenaries)) may be hired by whoever
takes it, so it costs less than a loyal piece, *Stated* (the user, 2026-12-19: "I don't think it
makes sense for there to be no change in cost between a piece which starts as a mercenary and a piece that does not.
Why would someone ever choose the mercenary which is not guaranteed loyalty then?"). How much is *Proposed*: a
twentieth of its price, to the nearest point, at least 1 (`BoardPrices.MercenaryShare`; the sheet's `MercenaryShare`
and its Price column). A tenth, first, was *Stated* too much: "10% seems a bit too cheap... especially if you consider
how it makes several leaders drop below 60 and Dragon King goes down to 70". Its value, what it does, is as it was, so that the promotion premiums counted from it are too; its
price, and what taking it scores, are less:

| Piece | Value | Price |
|---|---|---|
| Dragon King (Shogi) | 78 | 74 |
| King (Shogi) | 68 | 65 |
| Gold General (Shogi) | 66 | 63 |
| Silver General (Shogi) | 65 | 62 |
| Dragon Horse (Shogi) | 17 | 16 |
| Rook (Shogi) | 15 | 13 |
| Bishop (Shogi) | 13 | 11 |
| Lance (Shogi) | 4 | 3 |
| Pawn (Shogi) | 3 | 2 |
| Knight (Shogi) | 3 | 2 |

A mercenary moving as a loyal piece does costs at least 1 less than it, whatever its own promotion adds, *Stated*
(the user, 2026-12-19: "it still doesn't make great sense that these pieces should have identical prices to their
western loyal counterparts. Perhaps their pieces should each drop by 1?"): the Rook (Shogi) 13 to the Rook's 14, the
Bishop (Shogi) 11 to the Bishop's 12; the King (Shogi), 65, below the Western King's 70 already. So all three, below
the core leaders and heavies, are cheap outliers in dealing.

### The Guard's palace lines

The Guard (Janggi) steps as the Minister does, one square orthogonally, but only in its palace, where it also
steps diagonally along the palace's lines. The sheet had priced those lines at +1 (its special powers), so the
Guard at 7 and the Minister at 6. Whether they are worth more than the Minister's freedom to leave the palace was
tried in play (*Proposed*, 2026-11-13): Sage bots, on the medium board with palaces at the edge, armies with
Guards against armies with Ministers.

| Games | Guards won | Ministers won | Drawn |
|---|---|---|---|
| 80 | 39 | 41 | 0 |

They are worth the same. So the lines add nothing (the sheet's R28, 0), and the Guard is worth 6, as the
Minister is.

The Minister fell to 5 when the [premium](#promotion-premium) was capped (2026-11-28: its far-edge premium 2 to
1), the Guard, which has none, staying at 6: dearer than the piece that roams the board and may promote (the
designer, 2026-11-29: "Why should the guard who can't leave the palace be more expensive than the minister"). Since,
4: [Consistent prices](#consistent-prices).

### Consistent prices

*Stated* (2026-11-29, the designer, on the Guard above): every piece checked against the sheet's rules, and fixed
where they were applied unevenly ("Please fix the prices as you suggested"); in place.

- **A piece confined to its palace** had its reach counted from d4 on an open board, as though it roamed, less a
  flat −2 for its confinement: the Guard's 8 counted the palace diagonals it has only from the palace's centre. Its
  reach is now the average over the palace cells it may stand on, with no flat −2 (the sheet's P column):
- **The Janggi Soldier** had its forward diagonals, which it has only in a palace, counted three times: in its reach
  (5), as a power (+1) and as a limitation (−1). The palace lines proved worth nothing in the Guard's games above, so
  it is counted as it moves outside a palace: reach 3.
- **The Amazon** had a +2 special-power bonus for no power: it is the Queen and the Knight, 27 + 8, as the
  Chancellor is the Rook and the Knight with none.

| Piece | Reach | Powers | Limits | Premium | Price | Before |
|---|---|---|---|---|---|---|
| Guard (Janggi) | 8 → 4 (3.6) | 0 | −3 → 0 | 0 | 4 | 6 |
| Advisor (Xiangqi) | 4 → 2 (1.6, on its 5 points) | 0 | −2 → 0 | 0 | 2 | 2 |
| General (Xiangqi) | 4 → 3 (2.7) | +7 | −2 → 0 | 0 | 70 | 69 |
| General (Janggi) | 8 → 4 (3.6) | +2 | −2 → 0 | 0 | 66 | 68 |
| Soldier (Janggi) | 5 → 3 | +1 → 0 | −1 → 0 | 1 | 4 | 6 |
| Amazon | 35 | +2 → 0 | 0 | 0 | 35 | 37 |

The quick games' budgets follow: small 122, medium 136, large 214, a custom 12 × 10 board 179. Left as it is: the
binding of the War Engine, to one cell in four, costs −2 as the Alfil's, to one in eight, does.

## Review notes

### Settled (2026-10-25)

- The Silver and Gold Generals are **Leaders** (the sheet had them as Infantry).
- The **Dragon King** moves as in Shogi: any distance orthogonally, or one square diagonally.
- The **Archbishop** moves any distance diagonally, or leaps 2+1 (its description had been the
  Amazon's). (Since gone: it was the Dragon Bishop, which stays; see the review of 2026-11-06.)
- The Met, which the sheet had called the **Private**, moves exactly as the **Courtier** does: the
  Makruk Pawn promotes to the Courtier, and the Private is gone.
- The Xiangqi General's flying-general capture is priced in: once as a speed of 7, now as a
  special-power bonus of 7.
- A colour binding that a piece's move imposes cannot be bought off: the Bishop's, Courtier's and
  Alfil's lifts are gone. So is the War Engine's, for the same reason.
- The **Camel**'s and **Threeleaper**'s bindings are listed, without a lift.
- A bound piece's devaluation is set by the share of the board it can reach ([Binding](#binding)).
- *(Stated 2026-11-19)* A piece's card tells its bindings as **weaknesses**, its own move's, which
  nothing lifts, apart from its **restrictions**, which the rules impose and a lift may remove.
- Direction counts are what the value rests on, and are corrected where the move was mistold: the
  **Silver General** and the **Noble** (the Makruk Khon) step diagonally or straight forward (5;
  the Noble's bonus was 8, its value is now 5); the **Janggi Soldier** steps forward or sideways,
  and diagonally forward along palace lines (5, not 6; value unchanged).
- A Horse whose restriction is lifted (7 + 2) costs a point more than a Knight bought outright
  (8): meant, as the price of not buying the Knight.
- Lifts for the three movement restrictions that had none: the **Knightrider** 3 (it may leap on
  past an occupied landing cell), each **Soldier** 2 (it may step back). Lift prices stay as they
  were set, beside the new values.
- **Cannon (Janggi)**: as in Janggi, it may neither jump over nor capture a Cannon, of either kind;
  its devaluation is −2 for it. Every Cannon is the safer for it.
- The **Minister** and **Courtier** are **Infantry** (the sheet had them as Cavalry / Leaper).
- The **Zebra** has no colour restriction: its leap changes colour every time.
- Value counts **reach** in place of a direction bonus and a speed bonus ([Value](#value)).
- A promotion is priced as an option, and every Infantry piece holds one on the far edge
  ([Promotion premium](#promotion-premium)). A Shogi Pawn or Lance promotes into a Gold General,
  which is a leader: high risk, high reward, priced to match.

### Still open

Together, **Q20** of the [specification](specification.md#9-open-questions).

- **Intended (Stated 2026-11-06): the Shogi Pawn costs more than the Western Pawn.** It is the
  weaker piece on its own, but it may be promoted into a leader (the Gold General), which its premium
  prices (17 to 9; with the [leader promotion bonus](#leader-promotion-bonus), until 2026-11-25, 55). A
  discrepancy between a piece's price and its strength is not wrong in itself (it may be a good or a bad
  investment), but it should be intended, not an accident of the formula. Overtaken (2026-11-28) by the
  [premium](#promotion-premium)'s ceiling, which the designer set: promotion "should [never] cost more than 5
  points"; the Shogi Pawn is now 3, the Western 8.

### Review of the catalogue (2026-11-06)

The catalogue gone through for other discrepancies between a piece's price and its strength (backlog N30).
What was found, and what is made of it:

- **Weaker pieces dearer for their promotions.** The Western Pawn (9) costs more than the Noble (7) or the
  Minister (6), which move better; the Lance (then 56) more than the Amazon (37), the strongest piece that is not a
  leader. Both are the Shogi Pawn's case: the price is mostly the option to promote (into a Queen; into a Gold
  General, a leader). *Proposed*: intended, by the same reasoning as the Shogi Pawn's. The Lance's price was
  brought down to 16 on 2026-11-25, without the [leader promotion bonus](#leader-promotion-bonus), and to 4 on
  2026-11-28, by the [premium](#promotion-premium)'s ceiling.
- **What taking such a piece scores.** A piece's value is also what taking it scores, so taking a Lance or a Shogi
  Pawn (then 56 and 55) scored more than taking a Queen (27); no longer, since 2026-11-25. *Proposed*: intended, as
  it follows from two Stated rules (price is value; value is the score); a player who buys the option puts it at
  risk.
- **The Dragon Bishop was the Archbishop.** Both moved any distance diagonally or leapt 2+1, and both were
  worth 21, perhaps one piece under two games' names. *Stated*: the Dragon Bishop stays, in keeping with the
  other Dragons, and the Archbishop is gone, from the catalogue and the sheet.
- **Values are counted on 8 × 8, but the quick games are 6 × 6, 8 × 8 and 12 × 12.** On the small board a
  slider reaches less and a long leaper far less: the Giraffe (4+1) cannot move at all from the four centre
  cells, yet costs what it does on 8 × 8; on the large board sliders and leapers reach more. The Makruk Pawn's
  premium rests on four rows to its sixth rank, but it now promotes on entering an enemy kingdom: one row
  ahead on the small board; on the medium and large boards three and four rows ahead on the files that lead
  into one, and on the others only by taking aside. *Stated* (2026-11-29):
  [Prices for each game](#prices-for-each-game) settles it, the 8 × 8 price on every board (each game's pieces were
  priced on its own board from 2026-11-06 till then).
- **Hoppers are counted at their best.** A hopper's reach is counted with a piece on every cell next to it, the
  most it could reach; on an emptying board it may have nothing to hop, so the Grasshopper (8 since 2026-11-12; 7
  then) and the Janggi Cannon (8) may be dear beside the Knight (8). *Proposed*: kept as it is, for playtesting to settle.
- Nothing else stands out: leaders differ by their reach and powers (the Dragon King 78 above the Fairy
  General 76 above the Western King 70), compound pieces are about the sum of their parts, and the bound
  pieces lose a point or two, as [Binding](#binding) sets.

### Names the program keeps apart

The grand **Horse** (blockable) and **Elephants** move differently from the Chaturaji 2027 Horse (a
Knight) and Elephant (a Rook), and there are four Pawns and four Kings (`checkers-king`, `tafl-king`…). The program gives each its own key
(`western-pawn`, `xiangqi-elephant`…), whatever the page calls it: `GrandLegionsPieces`, in
`Zaturnava.Games.GrandLegions`, holds the whole catalogue, each piece with its class, its tradition
(Western, Xiangqi, Janggi, Shogi, Makruk, Checkers, Tafl, or fairy), its value, its moves, its restrictions and their
lifts, and its promotions.
