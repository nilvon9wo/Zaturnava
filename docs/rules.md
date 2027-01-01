# Chaturaji 2027 — Rules Specification (v0.1 draft)

Canonical, unambiguous ruleset for the base configuration: 4 players, teams of 2
seated opposite each other, standard 8×8 board, traditional piece set. This is
the reference the engine is built against. Anything marked **[toggle]** is a
named configuration switch — see [§12 Configuration Toggles](#12-configuration-toggles)
for the summary table. Broader variant support (different team topologies,
board shapes/sizes, army counts, etc.) is an architecture concern, covered in
[architecture.md](architecture.md), not a rules concern — this document
describes one concrete, fully-specified configuration.

Source material: the original [rules write-up](origins/chaturaji.md) and
[score sheet](origins/score-sheet.md), clarified and corrected through design
discussion on 2026-09-11 and 2026-09-12. Where this document and the originals
disagree, this document is authoritative — the discrepancies were deliberate corrections,
not accidents (see inline notes marked *(clarified)*).

## Implementation status

What the `chaturaji-2027` ruleset (`Zaturnava.Games.Chaturaji2027`) enforces so far.
Everything else here is specified but not yet played by the engine.

| Section | Status |
|---|---|
| §2 Board & setup | Implemented: the 8×8 board, the pinwheel setup, teams of opposite seats, thrones. |
| §3 Pieces & movement | Implemented, captures included, and the back-to-back Pawn swap. A piece moved for another army moves the way its own army faces; what it may take is §6.4. |
| §4 Turns & dice | Implemented: the opening plays the die that won the roll-off, then a deliberate move, a pass or two dice, clockwise from the roll-off's winner; an unusable die is forfeit. Doubles let one piece move twice, or a prisoner escape (§7). The dice profile is the weighted d6 one; a d4 profile exists but cannot yet be chosen. |
| §5 Captures & scoring | Implemented: captures score by piece, with both throne bonuses, the empire and commanding every piece, as clarified below; the ransom's points are in §8. |
| §6 Throne control | Implemented: the expanded pool (§6.1, both triggers), voluntary regency (§6.2, as stated below) and the forced shared turn (§6.3). |
| §6.4 Taking one's own team's pieces | Implemented: only while an enemy holds that piece's throne; the safety is the page's; bots never do. |
| §7 Escape | Implemented, as clarified below: the escape takes the place of the double move and ends the turn. |
| §8 Promotion & ransom | Implemented, as clarified below: promotion into any captured piece (`promotion.pawns` a constructor argument; `promotion.pool` fixed at `unrestricted`), and ransom with its timed protocol, including the receiving player's choice among equidistant squares, and the release of one's own team's pieces. |
| §9 Boat triumph | Implemented, as stated below: the triumph made by a Boat moved, escaping or promoted (not ransomed) onto the square, the other team's Boats taken and scored three times over, the capturing Boats shared. |
| §10 Game end | Implemented: elimination (a seat with no pieces, and no prisoners in play, is skipped), Raja retirement and a team left only retired Rajas, honourable peace, team elimination, ending by agreement (as stated and proposed below), a team that has all given up its turns, and the three safety nets (below). |
| §11 Setup roll-off | Implemented. |
| §12 Toggles | None per game yet: the defaults are fixed. |

## 1. Overview

Chaturaji 2027 is a modern 4-player chaturaji variant, the first game played on the Zaturnava
engine. Unlike chess, the objective is not
to checkmate but to accumulate points by capturing pieces; a raja (king) being
captured does not end the game, and captured rajas can be returned to play.
Played in teams of 2, with teammates seated opposite each other on the board.

## 2. Board & Setup

- 8×8 square board, traditionally unchequered (no alternating colors required).
- Four armies, one per corner, arranged with 4-fold rotational symmetry
  (a "pinwheel"). Each army occupies a 2×4 rectangle at its corner.
- Within that rectangle, the back rank runs along the *outer* board edge, in
  this order from the corner inward toward the board center:
  **Boat, Horse, Elephant, Raja** — so the Raja always starts on the square
  closest to the board's center, and the Boat on the outermost corner square.
  The 4 Pawns fill the adjacent rank/file, directly in front of their
  corresponding back-rank piece.
- Each player's starting Raja square is that player's **throne**. In this
  base configuration the throne is simply the fixed starting square for the
  whole game. *(Stated 2026-11-06)* Chaturaji 2027 has no plan to vary where
  the Raja starts, so a throne never needs to follow it. (In Grand Legions, a
  kingdom set up for the player always starts its one leader on its throne.)
- Each army: 1 Raja, 1 Horse, 1 Elephant, 1 Boat, 4 Pawns (8 pieces, 32 total
  on the board at start).
- Traditional colors: black, yellow, green, red (no gameplay significance).

## 3. Pieces & Movement

| Piece | Movement |
|---|---|
| **Raja** (king) | One square in any direction. |
| **Elephant** | Any number of squares orthogonally (like a rook); blocked by intervening pieces. |
| **Horse** (knight) | Standard knight L-move; jumps over intervening pieces. |
| **Boat** | Exactly two squares diagonally, in any of the 4 diagonal directions; jumps over whatever occupies the intervening square (friend or foe) without capturing it. Lands on and, if occupied by an enemy, captures whatever is on the destination square. |
| **Pawn** | One square in its army's "forward" direction (see below); captures one square diagonally forward. No initial double-step, no en passant. |

**Forward direction** is not a single global direction — each army's pawns
move straight toward the board's center, i.e. forward is rotated 90° between
each adjacent army. (Confirmed from the original document's move diagram.)

### Back-to-back swap

*(Stated 2026-10-28)* Two allied Pawns facing each other, back to back, may
swap places. The swap uses up a Pawn's move.

- *(Proposed)* So it needs a die that moves a Pawn, which it uses up, or is
  the turn's deliberate move (§4).
- *(Proposed)* "Facing each other" means each stands on the square the other
  moves to: the square straight ahead of each is the other's. With teams of
  opposite seats, that is any allied Pawn of the other army straight ahead.
- *(Proposed)* Whoever may move one of the two Pawns may swap it, an army they
  command included (§6); the other Pawn goes along, whoever controls it.
- *(Proposed)* Nothing is captured and nothing scores.
- *(Stated 2026-10-28)* A Pawn that comes to the far edge by swapping may be
  promoted, as by any move (§8). The player who swapped chooses the promotion
  only if they take it then; if they leave it for later, whoever controls the
  Pawn's army at the time chooses, whenever they take it.
- *(Proposed)* The board marks a square a picked-up Pawn may swap to with a
  dashed ring, apart from the solid ring of a capture.

### Captures

All pieces except the Pawn capture the same way they move, by landing on an
occupied square. The Pawn captures only diagonally forward, never straight.

## 4. Turns & Dice

Turn order is clockwise around the board, starting from whichever player wins
the opening roll-off (each player rolls once; highest wins; re-roll ties).
The opening move is special only in that the first player doesn't get the
usual deliberate-move-vs-dice choice: they play the single die that won them
the roll-off (they do not roll again) and may move the indicated piece
category, with no second move. *(Clarified, 2026-10-25)* Every later turn,
including every other player's first, is an ordinary one. *(Clarified)*
Moving it is still not mandatory — nothing ever is, see below — and if the
indicated category has no legal move at all, no move happens. In particular,
rolling the Elephant category (3 or 4 on the default profile) on the opening
move is always a no-op: the Elephant starts fully blocked by its own Pawn and
has no legal move yet.

On every subsequent turn, the player either:

- **Moves deliberately**: picks any one legal piece to move, no dice involved; or
- **Rolls two dice**: each die indicates a piece *category* to move (see dice
  table below); the player may move a piece from each category rolled (one
  move per die), in either order, or decline either or both moves. If both
  dice show the same value ("doubles"), see [§7 Doubles & Escape](#7-doubles--escape).
- If a rolled category has no legal move available, that die's move is
  forfeit (forced skip) for that category only — this is *not* a full-turn
  skip unless both dice come up unusable.

Both the "which piece" (direct move) and "whether to take an offered move" are
always the player's choice — movement is simply never mandatory, full stop,
including the opening move.

### Dice profile **[toggle: `dice.profile`]**

The original game used two 4-sided dice; in practice most players don't own
d4s, so the *default* profile below uses two ordinary d6 with a weighted
mapping. A pure d4 profile is also supported as an alternative (historically
"correct," but its probability distribution has never actually been
playtested — this is exactly the kind of thing the engine should let you swap
without touching code).

**Default profile — `2d6-weighted`:**

| Die value | Piece category |
|---|---|
| 1 | Boat |
| 2 | Horse |
| 3 or 4 | Elephant |
| 5 or 6 | Pawn or Raja (player's choice which) |

**Alternative profile — `2d4-uniform`:**

| Die value | Piece category |
|---|---|
| 1 | Boat |
| 2 | Horse |
| 3 | Elephant |
| 4 | Pawn or Raja (player's choice which) |

## 5. Captures & Scoring

Points are awarded for the *act* of capturing, not for permanently holding
the piece — a returned/ransomed piece keeps the original captor's points, and
if it's captured *again* later (by anyone), that capture scores again too.
Points are never subtracted or returned when a piece is given back.

| Captured piece | Points |
|---|---|
| Pawn | 1 |
| Boat | 2 |
| Horse | 3 |
| Elephant | 4 |
| Raja | 5 |

**Shared captures**: when two allies both take part in a capture, they share its points. That
happens when a player moves an ally's piece to take, or closes a custody on an ally's custodian. Each gets half;
an odd point goes to the player who moved, so no point is made or lost and the team's total is the same. The
captor still holds the prisoner. The user, 2026-12-18: "when both players are somehow involved in a capture, not
only from custody but also allies moving each other's pieces, perhaps the points should be somehow divided between
the players so they can be reflected in the players statistics ... no points should be added or lost to rounding".
The bonuses below are not shared.

### Bonus points

- **+1** each time a player's Raja *enters* an opponent's throne square
  (leaving and re-entering scores again, but may be poor strategy). The engine
  reads "opponent" as an enemy: entering an ally's throne scores nothing.
- **+2** if a player captures an opponent's Raja *on that opponent's own
  throne square* (separate from, and in addition to, any entry bonus scored
  when moving onto that square).
- *(Stated 2026-12-24)* **+1** if a player captures an
  opponent's Raja on any throne square but its own: the captor undoes what
  that Raja won by entering it.
- **"Creating the empire"**: a player who is currently commanding allied
  pieces (i.e. has [Controlled Armies](architecture.md#24-controlled-armies--the-unifying-primitive) that
  include an ally's army — see §6) at a moment when **both enemy rajas are
  simultaneously off the board** (captured and not yet returned) triggers:
  - **+1** for creating the empire,
  - **+2** additionally if this player personally captured the last
    surviving enemy Raja to cause this state,
  - **+4** instead of the +2 if that last enemy Raja was captured on its own
    throne square.
  - *(Clarified)* This bonus is **edge-triggered and repeatable, never
    reversed**: it fires again every time the "both enemy rajas currently
    off the board" state is freshly re-entered (i.e. after at least one of
    the enemy rajas has returned to play and been captured again), and prior
    awards are never clawed back even if a captured raja is later ransomed
    back.
  - *(Stated 2026-10-26)* The bonus is reckoned only when the last enemy
    Raja is taken, never later. Every player of the capturing team who then
    commands an ally's army scores the +1; the +2 (or +4) goes only to the
    one who took that Raja, if they also command an ally. A player commands
    an ally's army, for this, whoever's turn it is: their Raja sits on the
    ally's throne, or the ally has no Raja while they have one (§6.1).
  - *(Stated 2026-10-26)* The +2 for taking a Raja on its own throne is
    scored as well as the empire's +4: taking the last enemy Raja on its
    throne while commanding an ally scores 5 + 2 + 1 + 4.
- *(Stated 2026-10-29)* **Commanding every piece**: **+2** to a player who,
  on their own turn, commands every piece on the board: as when their Raja,
  the only one left, sits on one enemy's throne, the other enemy has no
  pieces, and their ally has no Raja (§6.1a and b). It is scored once, and
  can't be scored again unless the game returns to a state where all four
  players are on the board. It is not an outright win: the occupied enemy
  still takes the first move of its own turn (§6.3), and may free its throne
  with it.
  - *(Stated 2026-10-29)* A retired Raja (§10) is left out, both of
    "every piece" and of the players "on the board", but only a Raja whose
    player has chosen to retire with it as their only piece. A player who
    still plays on — rolling to escape, ransoming, or otherwise — is not
    retired, and their Raja must be taken. (This is what retirement already
    means, §10.) While all four players are on the board, no one can command
    every piece, since a Raja holds only one throne.
  - *(Stated 2026-10-29)* It is reckoned as the game sees which pieces a
    player commands on their own turn: if they may move every piece on the
    board (bar any blocked by their own pieces or the board's edges), they
    score it. The engine looks after each action, at the player then deciding
    on their own turn: so a move that leaves dice to use scores at once, and
    one that ends the turn scores at the player's next turn, if it still
    holds. A regent playing an ally's turn, or a player answering an offer or
    a proposal, is not on their own turn.
  - *(Proposed)* A name for it: *Chakravartin*, Sanskrit for the universal
    ruler, the king whose wheel rolls everywhere unopposed.
- *(Stated 2026-10-29)* **Farming a throne** — stepping a Raja on and off an
  enemy throne over and over, scoring its entry each time — is allowed: it
  risks the Raja to an escape, or to losing command when another piece
  escapes. But its points are at risk:
  - A player is farming while their Raja steps off a throne and back on
    without their moving anything else, and without the step off attacking
    or defending any piece. The entry points so scored are farmed.
  - As soon as the player does anything else — moves another piece, or steps
    off to attack or defend one — what they farmed is safe. (Farm 3, move a
    Pawn, farm 2 more: only the 2 are at risk.)
  - If the Raja is taken while farming, its player loses the points at risk,
    and the captor scores twice as much, besides the Raja's 5. Taken by its
    own team, no one scores them.
  - *(Proposed)* How the engine plays it: a Raja steps off idly when it
    takes nothing and, from where it lands, attacks or guards no piece. Its
    next entry onto an enemy throne is farmed, if its player has moved
    nothing else since; a turn passed or rolled away without moving breaks
    nothing. An escape the player makes stops their farming too. The first
    entry, coming from anything else, is never farmed.
  - *(Stated 2026-10-29)* A Raja that stays off the throne for several
    turns, its player doing nothing else, is still farming when it steps
    back on. Staying off may have strategic value, against an escape, but
    each turn off also risks losing control of the throne; weighing the
    position instead would be hard to explain and to test. To revisit after
    playtesting.

## 6. Throne Control

Every seat has one throne (its player's starting Raja square). Throne
occupation by a *foreign* Raja (ally's or enemy's) changes both the occupier's
and the occupied player's turns. There are three distinct mechanics here —
treat them as separate rules, not one generic "occupation" rule:

### 6.1 Expanded pool (on the owning player's own turn)

A player's legal piece pool for their own turn can be expanded beyond their
own army by **either** of two independent triggers — they stack if both
apply:

(a) **Throne occupation**: whenever a player's Raja currently sits on **any**
other seat's throne (ally's or enemy's), the throne-owner's army is added to
their pool for that turn.

(b) **Raja-less ally regency**: *(clarified)* whenever a player's ally
currently has **no Raja on the board at all** — the same condition as §6.2
case (b) below — that ally's army is added to the player's pool for that
turn too, **even if the player isn't occupying that ally's throne**. This is
distinct from §6.2: §6.2 is about the ally taking over the *Raja-less
player's own turn*; this is about the Raja-having player's *own separate
turn* automatically reaching into the Raja-less ally's army, with no
delegation, consent step, or throne-sitting required — it's a standing
consequence of the ally having no Raja to call their own pieces' shots for
them.

Either way, turn structure is unchanged (still one direct move, or dice as
normal) — only the pool of pieces eligible to be moved is expanded.

*This "expanded pool" is a property of the specific player whose Raja is
sitting on the foreign throne, or who is regenting a Raja-less ally — it
belongs to them personally, not to whichever player happens to be making a
given move.* This matters for §6.2 and §6.3 below.

### 6.2 Voluntary regency (on the occupied player's own turn, ally case)

If, on a player's own turn, **either** (a) their ally's Raja currently
occupies their throne, **or** (b) they currently have no Raja on the board at
all (regardless of who if anyone occupies their throne) — then their ally
*may* take that turn on their behalf, using only the occupied player's own
native army (**not** the ally's expanded pool from §6.1 — the expanded-pool
privilege does not transfer to a delegated decision-maker).

*(Clarified)* This regency is only possible while the ally themself currently
has their own Raja on the board — an ally with no Raja of their own has
nothing to be regent *with* and cannot act as regent for anyone (they may
still be on the *receiving* end of case (b) themself, waiting for their own
ally to act for them).

Case (b) above also triggers §6.1(b): the Raja-holding ally gets that
Raja-less ally's army folded into their own expanded pool on their own
separate turn, automatically and without a consent step — a standing effect,
not a per-turn delegation like this section's handoff.

This handoff requires the occupied player's consent each time, and is
**granular**: the occupied player can delegate the whole turn, or only part
of it (e.g. let the ally decide direct-move-vs-dice, or roll it themself and
hand off only the piece selection, or make the first of two dice-moves
themself and hand off only the second).

*(Stated 2026-10-26)* How the engine plays it:

- Consent is the occupied player's own choice: "Let Green take over",
  offered whenever they decide their own turn - before rolling, once rolled,
  or between two dice-moves. The ally does not have to agree first.
- The handoff is for the rest of the turn: the regent cannot hand it back.
  So the occupied player delegates "only part of it" by making their part
  first, then handing over.
- The regent may do all the occupied player could with their native army:
  roll, move, promote, escape, or pass (which ends the turn). What the
  regent's moves take, the regent holds and scores, as for any piece moved
  for another army.
- If an enemy Raja also sits on the occupied player's throne (case (b) with
  §6.3), the regent takes the occupied player's first move only; the
  occupier takes the second, as §6.3 says.
- Bots never hand their turns over.

### 6.3 Forced shared turn (on the occupied player's own turn, enemy case)

If, on a player's own turn, an **enemy's** Raja currently occupies their
throne:

1. The occupied player **must roll dice** — no direct-move option.
2. The occupied player takes the first move themself if they want it.
   *(Clarified)* If the occupied player themself currently qualifies for an
   [expanded pool](#61-expanded-pool-on-the-owning-players-own-turn) (§6.1) —
   because they're occupying some *other* throne (§6.1a), or because their
   own ally currently has no Raja on the board (§6.1b) — they take this first
   move from that expanded pool rather than being restricted to just their
   native army; that privilege is theirs regardless of whose turn triggered
   it. Movement is still optional; declining means the occupier gets both
   dice-moves instead of one: *(Stated 2026-11-06)* it is up to the occupied
   player to move something if they do not want the occupier to make two
   moves. The log says that the occupied player passed. The occupier may not
   use the dice for an escape (§7), which the occupied player rolled.
   - *(Clarified)* If this first move **liberates the occupied player's own
     throne** — i.e. one of the occupied player's own pieces (native army, or
     expanded pool per the case above) captures the enemy Raja sitting on
     their throne — the occupied player gets the **second** move back too:
     the throne is no longer enemy-occupied, so the forced-shared-turn
     condition that gave the occupier a move no longer holds for the rest of
     this turn.
3. Otherwise, the occupying enemy then takes the second move, using only the
   occupied player's native army (never their own separate army — that's a
   different turn, covered by §6.1 when it comes around).
4. *(Stated 2026-10-28)* If the occupying enemy passes on that move, the
   occupied player may still make it.
   - *(Proposed)* Every die the occupier leaves unused goes back to the
     occupied player, who may use it or pass; the occupier moves for them no
     more that turn. That holds even if the occupied player passed on their
     own first move, leaving the occupier both.

Aside from the expanded-pool exception in step 2 above, neither side moves
their own separate army during this shared turn — it is otherwise entirely
about the occupied player's army for that turn.

### 6.4 Taking one's own team's pieces

*(Stated 2026-10-29)* Any piece a player moves — of their own army, an
ally's, or an enemy army they command — takes that player's enemies, and
may take a piece of the player's **own team** too, but only while an enemy
holds that piece's throne: then the enemy commands that army, and the player
may need to protect themselves from it. *(Proposed)* "Holds" as for command
(§6.1a): an enemy Raja on the throne.

*(Stated 2026-10-29)* Keeping a player from taking their own team's pieces is
not a rule of the game but a setting of each player's own page, like its
theme or sound: the **safety**, on by default, and shown in red, at the table
too, while it is off.

*(Proposed)* The bots never take their own team's pieces, until a bot weighs
the enemy's reply, and so can see when giving up a piece saves a better one
(backlog). *(History: from 2026-10-25 a game toggle,
`control.enemyArmyCaptures`, let only a commanded enemy army take the
commanding player's own team's pieces, and by default not even that, after a
player took their own Pawn so, and could never ransom it back from
themselves.)*

Taking a piece of one's own team scores no one: no points
for the piece, and no on-throne bonus. The piece is still taken prisoner, by
the player who made the move: whoever moves a piece holds what it takes, and
the log says so when the piece was another army's.

## 7. Doubles & Escape

When a player rolls dice and both dice show the same value ("doubles"), two
things become available, and the player freely chooses between them (not
forced into either):

- **Double move**: if the indicated category has a piece currently on the
  board within the player's [controlled armies](architecture.md#24-controlled-armies--the-unifying-primitive)
  for this turn, the player *may* (never must — see below) make two moves
  instead of one from that category. *(Clarified)* Choosing to use the double
  move does not obligate moving the *same* piece twice: if more than one
  piece of the indicated category is available across the player's controlled
  armies (e.g. two Pawns, or a Pawn plus an ally's Pawn via an expanded pool),
  the two moves may be split between different pieces of that category,
  player's choice.
- **Escape**: if there is a *valid captured piece* of the indicated category
  currently held prisoner, belonging to **any army currently within the
  player's controlled-armies scope for this decision** (their own army; an
  ally's army they currently have regency over per §6.2; or an army whose
  throne they're occupying per §6.1) — that piece returns unconditionally to
  its own starting square, **no ransom consent required**:
  - If an enemy piece occupies that starting square, the escaping piece still
    lands there and captures it (scored normally).
  - If an ally's piece occupies it, the escaping piece instead goes where a
    piece given back by ransom would (§8): a free starting square of its
    kind's, else the free squares fewest king's steps from its own. *(Stated
    2026-10-25)* When it may go to more than one, the player letting it
    escape chooses, as part of choosing the escape.
  - *(Stated 2026-11-28, the user's report: "How did Green's Amazon escape
    from me into the c5 square in my palace rather than its own kingdom?!")*
    In a game whose armies are drafted into kingdoms (Grand Legions; not
    Chaturaji 2027's own setup), those nearest squares are its own army's
    kingdom's; when the kingdom is full,
    those in no other army's kingdom or palace ("it would be a rare edge case
    where not only is nothing available in either the kingdom but outside the
    kingdom but not in my palace"); and only when those are full too, any. A
    piece bound to its palace looks in its palace first.
  - *(The user's reports of 2026-12-21 and 2026-12-22, 38e3ee80 and 83f9b455:
    "Any piece which ever returns or escapes, should always return or escape
    to the kingdom it now belongs to, even if it has been hired, converted, or
    defected")* A piece that changed sides, hired, converted, taken in by an
    enemy or naturalized by an ally, counts as its own starting square the
    square it stood on as it changed sides, if that is in its new army's
    kingdom or palace; if not, it goes to the free square of that kingdom
    nearest it, as above.
  - *(Stated 2026-10-26)* The escape is instead of the double move, and the
    player chooses between them: it uses both dice, and the turn ends. It is
    offered only while both dice of the doubles are unused. What the escaping
    piece takes is the escaping player's, scored as any capture is (§5).
  - *(Stated 2026-11-06)* Never for an occupier moving for the player whose
    throne it holds (§6.3), even with both of that player's dice: an escape is
    only for doubles one rolled oneself, or a regent's for its ally (§6.2).

If multiple valid captured pieces qualify (e.g. both the player's own captured
Raja and an ally's captured Raja qualify under a "5 or 6" roll), the player
chooses which one escapes.

*(Clarified)* This is deliberately open to tactical abuse in both directions:
a player may escape an **ally's** captured piece (because they currently hold
regency over that ally) to strengthen the team, or may escape an **enemy's**
captured piece (because they're occupying that enemy's throne) specifically
so an ally can re-capture it on the ally's very next turn for extra points,
before the enemy gets a chance to move it to safety.

## 8. Promotion & Ransom

*(Clarified)* Promotion and Ransom are two **independent** mechanics that
happen to both involve the shared captured-piece pool — they are not two
flavors of one "release a captured piece" rule:

- **Promotion never requires anyone's consent.** A promoting Pawn simply
  consumes an eligible captured piece from the pool unconditionally.
- **Ransom always requires mutual consent** — both parties must agree to the
  specific trade. This is a fixed rule, not a toggle.

### Promotion

If a Pawn reaches the board's far edge (the edge opposite its own army's
starting edge), it may be promoted — but **only if there is a valid captured
piece for it to become**; a Pawn that reaches the far edge with no eligible
captured piece available simply cannot move again until one becomes
available (via a future capture, by anyone).

- **[toggle: `promotion.pool`]** — Default: **unrestricted**. The Pawn may
  become *any* currently-captured piece, belonging to any player's captured
  stock, not just a piece that started on the same file/column. *(Clarified:
  the original file/column restriction is preserved as an optional toggle,
  but is off by default — in practice a Pawn rarely reached the far edge at
  all, and when it did, restricting the reward to whatever specific piece
  started on that file was often either unavailable or impractically weak,
  e.g. forced into a Boat.)*
- If the captured piece the Pawn is promoted into belonged to a **different**
  player than the promoting Pawn's owner, the resulting piece belongs to
  *that other player*, not to the promoting player. (Promotion consumes a
  captured piece from the shared captured-piece pool; it does not
  manufacture a new piece for the promoter's own army unless the piece being
  consumed was already theirs.)
- Promotion is not mandatory the instant a Pawn qualifies — it may be
  deferred indefinitely. When deferred, the choice of *when* and *into what*
  belongs to whichever player currently controls that Pawn's army on a given
  turn (the owner normally, or an ally/enemy currently controlling that army
  under §6). No one's consent is needed to consume the captured piece it's
  promoted into, regardless of who currently holds that piece prisoner.
- *(Clarified 2026-10-25)* A Pawn on the far edge is one with nowhere
  forward left to go. Whoever originally owned the captured piece commands it
  once it is back on the board, in the promoted Pawn's place — so an enemy
  holding the Pawn's army's throne (§6.1a, §6.3) may promote it into their own
  team's piece, or into the Pawn owner's own piece, to take it again for the
  points.
- *(Clarified 2026-10-25)* Promoting a Pawn of one's own team (one's own, or
  a Raja-less ally's) is its own decision, at any time during one's turn:
  before rolling, or between moves. It uses no die, and the turn goes on.
  Promoting an **enemy's** Pawn — whose throne one's Raja holds — that was
  already waiting on the far edge takes a die that moves a Pawn, which it uses
  up, as a Pawn's move would.
- *(Clarified 2026-10-25; Stated 2026-11-06)* A Pawn that has just come to
  the far edge, if it may be promoted, is offered at once to the player who
  brought it there, whoever's Pawn it is: the player promotes it, using no
  die, or leaves it for later, before the turn goes on. Later, the player
  picks the Pawn up to promote it: its owner (or their team) without a die,
  an enemy holding its throne with one.
- *(Stated 2026-12-23)* A Pawn becomes a captured piece only on the last
  row: one that steps away, or is taken and comes back, keeps no such chance
  ("Promotions to captured pieces should only happen on the last row (as if
  they infantry was assisting/trading their way out of prison)"). A piece
  keeps only its own promotions: one that has stood its turns on a throne
  keeps them off it, and while taken. A
  promotion only kept never stops the turn: the game waits on a promotion
  only where a move has just brought the piece; a kept one waits on the board,
  the piece ringed, until its player picks the piece up and promotes it ("I
  shouldn't need to actively decline it every time -- I just need a way to see
  it is promotable").
- **[toggle: `promotion.pawns`]** — Default: `otherArmies`. A Pawn may be
  promoted into another army's captured Pawn, which then moves the way its
  own army faces (and may reach another edge, and be promoted again);
  `never` rules Pawns out. A Pawn is never promoted into a Pawn of its own
  army, which would change nothing.
- *(Clarified 2026-10-25)* Captured pieces alike — the same kind, of the same
  army, held by the same player — are one choice: the first captured is the
  one used. Alike pieces held by different players are separate choices, since
  which is used changes what each holder can offer as ransom.

### Ransom

*(Clarified)* Ransom is a general trade mechanic for captured pieces — it is
**not** specific to the Raja, and it is a separate concept from Promotion
(§8 above already covers that distinction).

- On a player's turn — either before or after their move for that turn — if
  they currently hold prisoner one or more pieces belonging to another
  player, they may offer that player an exchange of captured pieces.
- The exchange is negotiated freely: the number and point-value of pieces
  offered on each side does **not** need to match.
- The trade only happens if **both players agree** to that specific offer —
  ransom always requires mutual consent, with no toggle to make it automatic
  or one-sided (contrast Promotion, which never needs consent from anyone).
- Each piece returned by a ransom goes back as close as possible to its own
  home/starting square. If that exact square is occupied, the *receiving*
  player chooses among the equidistant free squares — landing on and
  capturing whatever occupies the home square is **not** an option for a
  returning piece.
- Releasing a piece via ransom never returns the points already scored for
  capturing it, and if the released piece is captured again by anyone, that
  capture scores again.
- *(Stated 2026-10-29)* **Releasing one's own team's pieces.** Pieces of
  one's own team, taken while an enemy held their throne (§6.4), are not
  ransomed but given back, with the same mechanic as a gift:
  - One's own pieces go home at once; an ally's go home at once too, unless
    an enemy holds the ally's throne: then the ally must accept, so as to be
    ready for how that may shift the game.
  - *(Stated 2026-10-29)* A player may also offer an ally a trade, asking
    back prisoners of their own the ally holds: a reminder to the ally that
    they have pieces to release, and a sign that now would be a good time.
    The ally must accept a trade, whoever holds their throne. Nothing may be
    asked of oneself. *(Stated 2026-10-29)* A trade within a team scores no
    one: the ransom's points are for sending an enemy's pieces home.
  - A piece taken by its own team stays prisoner for a whole round: it may
    go home only once every seat has had a turn since it was taken, so that
    it cannot be caught and released in the same turn. An enemy's prisoner
    may still be ransomed at once.
  - Going home, a released piece takes nothing, as any piece given back.
    *(Stated 2026-10-29: taking an enemy on its starting square, under its
    Raja on its throne, was considered and dropped, as open to abuse: to
    knock an enemy off a throne, or take a well-placed piece.)*
- *(Stated 2026-10-28, from the original score sheet)* The player who
  **accepts** a ransom scores **+1 for each piece returned**: an incentive to
  keep games going rather than win by attrition, and a balance to otherwise
  questionable offers (a rook back for a pawn). The value may be revisited, or
  made configurable.
  - *(Stated 2026-10-29)* "Each piece returned" counts only the prisoners the
    accepting player sends home, not those given back to them: a Rook back
    for a Horse scores the accepting player 1, and a gift scores them
    nothing.
  - *(Stated 2026-10-29)* Sending home a **Raja** scores **+2** instead of 1.
- *(Clarified 2026-10-25)* The turn-timing protocol:
  - A player may offer on their own turn: before rolling, or with dice left,
    but not while moving for another seat (§6.3).
  - Once their turn is over, a player holding any other seat's pieces
    prisoner gets a short window to offer more, which they may end at once
    ("Done"). The turn passes when it ends.
  - *(Stated 2026-10-26)* The window is only for a turn that ended without
    the player choosing to end it (the last die used, or none usable): a
    player who passes, when they could have offered first, gets none.
  - An offer gives back one or more prisoners the offerer holds of the
    receiver's, and asks for any number (none makes it a gift) of the
    prisoners the receiver holds of the offerer's team.
  - The game waits for the receiver's answer. Either way, the offerer then
    decides again.
  - Accepted, the prisoners given go home first, then those asked for. Each
    goes to its own starting square if that is free; else to a free starting
    square of its kind's (for a Pawn, any of its army's Pawns' squares); else
    to the free squares fewest king's steps from its own. *(Stated
    2026-10-25)* When it may go to more than one, the piece's owner (the
    player receiving it back) chooses, and the game waits on that choice,
    timed as an answer is (`Games:Timers:ransom-return`). A player out of
    time, or a bot that cannot tell them apart, gets the one nearest the
    piece's own square; then the one on its own starting row; else the one
    nearest its army's back rank; then the one nearest its army's left.
  - The window and the answer are timed: 30 seconds each by default, set by
    the host (`Games:Timers:ransom-window`, `Games:Timers:ransom-answer`).
    When the window runs out, it closes; when the answer runs out, the offer
    is declined.
  - The same offer may not be made twice in one turn.
  - Bots answer at once, and offer whenever the rules let them, during their
    turn as well as once it is over *(Stated 2026-11-07)*: one offer a turn at
    most, the first that suits them. Of an enemy they ask no more worth than
    they give back, and once a seat declines one of their offers they offer it
    nothing for three rounds, unless the board changes by a tenth
    *(Proposed)*, so that nearly every offer a player sees is worth reading
    *(Stated 2026-11-12: at least nine in ten)*.

### Raja Return

A captured Raja can return to play **three** ways:

1. **Escape**: on a doubles roll, an eligible Raja returns unconditionally,
   no consent from anyone required — see [§7 Doubles & Escape](#7-doubles--escape).
2. **Ransom exchange**: if a player holds an opponent's captured Raja and
   that opponent holds a piece belonging to the first player (Raja or
   otherwise), either side may propose a ransom trade per the general Ransom
   mechanic above — requires mutual consent, need not be Raja-for-Raja in
   value or kind. Each returned Raja goes back to its own starting square,
   or — if occupied — the closest free square, chosen by the *receiving*
   player when multiple squares are equidistant.
3. **Promotion**: a Pawn reaching the far edge may be promoted into a
   captured Raja, per §8 above — no consent required from whoever currently
   holds that Raja prisoner.

## 9. Boat Triumph

If all 4 Boats — from all 4 armies — occupy the four cells of the same 2×2
square simultaneously, the player who made the move that completed this
formation captures **every other army's Boat** in that square. (Their own
Boat, and an ally's Boat if present in the square, are unaffected.)

After a Boat Triumph, until the capturing Boat(s) are themselves captured,
both the triumphing player and their ally may move each other's Boat.

- *(Stated 2026-11-26)* It is the *capturing* Boats, the triumphing team's
  in the square, that both may move; each until it is captured. *(Proposed)*
  On either seat's own turn, on a die that moves a Boat, as its own.
  *(Stated 2026-11-26)* A Boat captured and later freed (by ransom, escape
  or promotion) is no longer shared.
- *(Stated 2026-11-26)* So rare a feat scores more than the captures alone:
  between them, the triumphing player and their ally score three times what
  the captured Boats would score taken one by one: the triumphing player
  twice (the captures themselves, and as much again), their ally once.

  | Boats taken (Boat worth 2) | Triumphing player | Ally | Team |
  |---|---|---|---|
  | 2 | 8 | 4 | 12 |

- *(Stated 2026-11-26)* A Boat moved, escaping or promoted onto the square
  makes a triumph; one placed back by a ransom does not, as a ransom
  captures nothing. A Boat ransomed home onto the square must be moved out
  and back in to make it (a player rolling double Boats might ransom one
  home and then do just that, in one turn).

## 10. Game End

- **Elimination**: if a player loses every piece, their ally continues playing
  alone for the rest of the game.
  - *(Stated 2026-11-04)* A player with no pieces on the board still takes
    their turns while any of their pieces is held prisoner, or while they
    hold prisoners: they may roll to let a piece escape (§7), offer their
    prisoners for ransom, or propose ending the game, until the game is
    over. Bots do too. As every piece but a promoted Pawn is either on the
    board or held prisoner, that is nearly always; only a player whose last
    pieces were Pawns promoted away, holding no prisoners, is skipped.
- **Voluntary Raja retirement**: a player reduced to only their Raja may
  choose to end their own participation; no points are ever awarded for
  capturing that Raja from then on.
  - *(Proposed)* How the engine plays it:
    - "Reduced to only their Raja" means their Raja is their only piece on
      the board. They may retire at the start of their own turn, before
      rolling (also when an enemy holds their throne), but not as someone's
      regent. Retiring ends that turn.
    - From then on their turns are skipped, as an eliminated player's are.
      Their Raja stays where it is, and no one may move it, nor command
      their army through their throne. Nor does it command anything: on a
      throne, it gives no command and forces no shared turn (§6), and a
      retired player commands no ally.
    - *(Stated 2026-11-04)* An ally may promote a Pawn into one of the
      retired player's captured pieces (§8). Their ally then commands that
      piece if, and only if, the ally still has a Raja of their own, as a
      regent does for a player whose Raja was taken (§6.1b). The retired
      player may come out of retirement (the **Rejoin game** button) to
      play it themselves, which ends that regency.
    - *(Proposed)* They may rejoin only while they have a piece besides
      their Raja on the board, so that retiring cannot shield a Raja for a
      while; once rejoined, their Raja scores again when taken.
    - Taking their Raja scores nothing, not even the throne bonus, and it
      does not count for the empire: the empire is created when the last
      enemy Raja that has not retired is taken. A retired player creates no
      empire, and is offered no ransom.
    - A bot retires only to save a draw: when retiring ends the game at once
      as a draw (below) and the enemies have more pieces on the board than
      its team. Playing on, a lone Raja could then only lose the draw.
      (Bots never retired till 2026-11-27, when the user reported Tactician
      playing on alone, after its ally retired with the scores level, until
      the enemy pulled ahead on points.)
  - *(Stated 2026-11-04)* Once a team's only pieces left on the board are
    retired Rajas, the game is over, as no one is left to play against: a
    draw if that team has as many points as the other or more, else the
    other team wins. So neither retiring nor taking a retired Raja (which
    scores nothing) hands the win to a team behind on points. This applies
    as soon as a Raja retires, or a capture leaves a team so (the enemy
    taking the ally's last piece, say).
  - *(Stated 2026-11-04)* Retiring is not ending the game (below). A team
    that has not retired, with only Rajas left, may still win by points
    when everyone agrees to end the game.
- *(Stated 2026-10-29)* **How bots end a game.**
  - A bot follows a resting ally: when an ally has given up their turns with
    a clear lead (on points and on the board both), and no one else in
    the game is a person, the bot gives up its turns too, so the game ends.
  - Asked to end the game, a bot agrees if its team leads on points, or if
    its game is hopeless: behind by more than it could hope to take back
    (the weighing below). Merely trailing by a clear lead is a long shot, not
    hopeless: such a team can still come back.
  - *(Proposed 2026-11-06)* But not once an ally has given up their turns:
    then the team trailing by a clear lead on points has conceded, and a bot
    playing on alone would only keep everyone waiting for a game already
    lost. So, when an ally has given up their turns and the team trails by a
    clear lead on points, the bot agrees to end the game if asked; and, if no
    one else in the game is a person, gives up its turns too, which ends the
    game (a team that trails ends it by giving up, §10).
  - *(Proposed 2027-01-01)* A bot whose team is clearly ahead, on points and
    on the board, against an enemy with no hope left, proposes the end; once
    a proposal of its team's has been refused, it gives up its turns as it
    proposes again, unless a person plays on its team, so that an enemy who
    will not concede cannot keep the game going (below: a team that gives up
    with such a lead ends the game). Its bot allies follow.
  - *(Proposed 2026-11-06)* "A clear lead" is the game's own: 10 in
    Chaturaji 2027, 100 in Grand Legions, whose points are ten times as many.
    *(Stated 2026-11-06)* In Grand Legions, ×10 suits the bonuses but not
    when to give up, which should follow what is left on the board: whether
    the team still has leaders, and heavies, and whether, with the pieces it
    has, it could take enough to catch up within about ten rounds. *(Stated
    2026-11-06)* These are weighed together, not each alone: a team may play on
    without leaders or heavies, but not against a team far ahead when what it
    has left could not take enough back (Infantry far from any enemy, say, or
    worth too little). Where pieces stand matters too: a leader steps from an
    unguarded enemy throne may win that seat's pieces to fight with.
    *(Stated 2026-11-06, to try)* The weighing: **the gap** is how many points
    the team trails the leading team by; **the hope** is what it could take
    back within ten rounds, the sum, over each of its pieces, of the most
    valuable enemy piece it could reach, worth × (1 − moves needed ÷ moves it
    can expect in ten rounds, by how often its class is rolled), nothing if
    farther; a leader within such reach of an unguarded enemy throne adds, so
    discounted, the worth of that seat's pieces it would come to command. The
    team gives up when the gap is greater than the hope. Bots err on the side
    of hope, but not by much: *(Proposed)* the hope is counted at 125%.
    Built, in every game, for every bot. *(Proposed)* The pieces in the way
    are taken as they stand; a piece is reached only by moves that take
    nothing on the way; and two pieces hoping for the same enemy piece both
    count it.
  - *(Proposed 2026-11-27, on the user's games)* A bot proposes no defeat while its team keeps a
    hope as the user put it for the enemy (2026-11-26): a leader, a heavy
    piece, or a Pawn a step or two from its promotion. The weighing above
    takes pieces where they stand, which in the opening, boxed in, is next to
    nothing: Argus and Sage proposed defeat with a Raja and a Rook left.
- **Honourable peace**: if only Rajas remain on the board (across all
  players), the game is a draw.
- **Team elimination win**: if only one team still has any pieces on the
  board at all, that team wins outright and accumulated points are
  disregarded.
- **Ordinary end — by agreement**: *(clarified)* otherwise, there is no
  single hard-coded end condition. The game is expected to end when the
  players agree it should — either agreeing one team has won (e.g. the point
  gap is large enough, and the trailing team has no realistic path back given
  remaining pieces) or agreeing to a draw. This is comparable to how Go games
  end by mutual agreement rather than forced checkmate.
  - *(Stated 2026-10-26)* How a player proposes it: a distinctive red **End
    game** button, set apart from the buttons a turn usually needs, asks
    whether to wait for the others to agree, or to pass on all their
    remaining turns. Either way, the other players are at once asked whether
    they agree, with a reasonable time to answer; no answer counts as no. If
    everyone agrees, the game ends at once, and points decide who won (a
    draw if the teams are level). If anyone disagrees, the game goes on. A
    player who chose not to wait passes on all their turns from then on,
    unless, and until, their ally may be their regent (§6.2), who then takes
    those turns for them.
  - *(Stated 2026-11-26)* The button says what ending now would mean for the
    player's team, by points alone: **Declare Victory**, **Propose Draw** or
    **Concede Defeat**. It is pale amber while the game is open, going
    towards bright green for a victory, or red for a defeat, as far as the
    others are likely to agree, by points and pieces left together; a sure
    thing (*Proposed*: ten times the points and ten times the pieces' worth)
    flashes. A player asked is asked as it is for them: **Accept Victory?**,
    **Accept Draw?** or **Accept Defeat?**
  - *(Stated 2026-10-26)* Once they have given up their turns, the end
    button becomes a green **Rejoin game** button, which takes their turns
    back: they are in the game again, playing their own turns.
  - *(Stated 2026-11-04)* A player who has given up their turns is still
    offered ransoms, and answers them; accepting one rejoins the game, as
    the Rejoin game button does.
  - *(Stated 2026-10-28)* Once every player of a team has given up their
    turns, the game ends at once, as if all had agreed: points decide.
  - *(Stated 2026-10-29)* But a team must not collect wins by giving up its
    turns the moment it leads: a team ahead that gives up ends the game only
    with a substantial lead, and an advantage in material, over the other.
    - *(Proposed)* The game ends when the team giving up is behind on points,
      or at least **10** ahead both on points and on the board (what each
      team's pieces left would score if taken, §5; a retired Raja not
      counted). Otherwise the game goes on: that team passes, the other team
      plays on, and the game ends as soon as the team that gave up is behind,
      the other team then winning. Being level is not enough. The team that
      gave up may rejoin, or the others may propose an end, as ever.
    - *(Stated 2026-10-29)* Both margins are needed: 10 points more scored,
      and 10 more on the board (an Elephant, a Raja and a Pawn, say). Try 10,
      and raise it (perhaps to 20) if it proves open to abuse.
    - *(Stated 2026-10-29)* Agreement still ends the game at any margin: the
      lead is only needed to force the end. As long as someone on each team
      wants to keep going, nothing forces an end; a team behind may always
      concede. The Guide says so.
    - *(Proposed)* "Every player" means every one still playing (§10: not
      retired, with pieces left, or prisoners in play); giving up by missing turns while away (below)
      counts too; a proposal still waiting for answers ends with the game.
  - *(Proposed)* The details:
    - Any player still playing may propose it at any time, on anyone's turn,
      except while the dice are awaited (the roll-off included) or another
      proposal waits.
    - The game pauses while the others answer, one at a time, clockwise from
      the proposer, each with 60 seconds (the `end-answer` timer). A player
      who has given up their turns is not asked: they want the game over
      already. On a refusal, the game resumes exactly where it was.
    - A player who has given up their turns passes on whatever is left to
      them that no clock decides: their turn, or their part of someone
      else's (§6.3). What a clock decides (answering an offer of ransom, or
      where a piece goes home) the clock still decides. They do not get the
      window to offer ransoms once their turn is over (§8).
    - At the start of their turn, their ally takes it as regent if they may
      (§6.2); otherwise the turn passes.
    - Rejoining may be done on anyone's turn, but not while a proposal waits
      for its answers. A turn already handed to the regent stays with them
      to its end. Having given up their turns, a player cannot propose again
      until they rejoin.
    - Bots agree as "How bots end a game" (above) says.
- **A player away**: someone may leave a game unattended, with no clock to
  decide for them.
  - *(Stated 2026-10-26)* The other players may then vote that the absent
    player has passed. After three such turns in a row (a configurable
    number), it is as if the absent player had chosen to pass on all their
    turns. On the absent player's first such turn, the vote opens only after
    two minutes; on the turns that follow, it opens at once. It takes every
    other human player: bots do not vote. Each vote is a standing choice,
    **Keep waiting** or **Stop waiting**, which a player may change at any
    time, and which holds from turn to turn.
  - *(Stated 2026-10-26)* Once the others first play on without them, the
    absent player's page says so at once, with a flashing green **Rejoin
    game** button, which they may press at any time, on anyone's turn. It
    changes nothing in play, but gives them their two minutes again. If they
    then do not play on their next turn and are voted past again, it is as
    if they had never pressed it.
  - *(Proposed)* The details:
    - The two minutes are a server setting (`Games:AwayGraceSeconds`, 120);
      the number of turns is a `chaturaji-2027` constructor argument (3), not yet a
      per-game toggle.
    - The voters are the human players still playing, other than the absent
      one. Keep waiting may be chosen at any time; Stop waiting only once
      the vote is open. When all have chosen Stop waiting, the absent
      player's turn passes, and that turn counts as missed.
    - Playing (moving, passing, proposing an end, offering a ransom...)
      clears the count of missed turns, and everyone's Stop waiting votes
      for that player. Rejoining does not clear the count: it only gives the
      two minutes back.
    - At the last missed turn the player gives up their turns, as in the
      ordinary end above, and may rejoin the same way.
    - Once an absent player has missed a turn, the others see the vote on
      them on anyone's turn, not only on the absent player's, until the
      absent player says they are back: so that they may have a bot play for
      them at any time, as their page offers. Stop waiting never seats a bot:
      it only lets the absent player's turns pass.
    - A player who has given up their turns, whose turn it is to say
      whether to offer a ransom (§8), now passes on it, rather than leaving
      the game waiting for them.
  - **[toggle group: `gameEnd.safetyNet.*`]** — because unattended games
    (bot vs. bot, or an abandoned async game) can't rely on human judgment to
    "agree," the engine should support optional supplementary auto-end
    conditions layered on top of the agreement mechanic — e.g. a move-count
    cap, or "every remaining player passed on their last turn." These are
    off by default for human games and are an architecture/engine concern
    (see architecture.md) more than a core rules concern. Which ones, and
    their limits: below.
  - *(Stated 2026-11-06)* The safety nets are not settings the creator of a game
    chooses; their limits are the server's, in its settings file. Each ends the
    game, the team with more points winning (a draw if the teams are level):
    - **Three rounds of passing**: every seat still playing passes its turn
      three rounds in a row. Rolling and then passing counts as passing, as if
      it had passed without rolling. Players are warned in the last round that
      if everyone passes, the game ends. Reasonable, as one player moving
      resets the count; to revisit after playtesting. *(Stated 2026-11-06)*
      Anything else that changes the board or the prisoners resets the count
      too: a ransom accepted, an escape, a promotion, a piece going home.
      *(Stated 2026-11-20)* A turn that ends with the board and the prisoners
      as it began, a piece moved there and back, is effectively a pass and
      counts as one.
    - **Three rounds of repetition**: all four players repeat their moves for
      three rounds. Players are warned in the last round. *(Proposed)* A turn
      repeats when it ends in a position the game has been in before since a
      piece was last taken, with the same prisoners and the same seat to play;
      three rounds of such turns in a row end the game. A turn passed without
      moving is left to the passing net: it neither counts nor resets.
    - **Fifty moves without a capture**. Players are warned as the limit nears.
      *(Stated 2026-11-06)* Fifty rounds, as chess counts fifty moves of each
      player: ample time for something to change, by choice or by chance, and
      players who tire of it may agree to end the game sooner. *(Proposed)*
      Warned with ten rounds left, and with one. A conversion counts as a
      capture. *(Stated 2026-12-26)* A promotion, a hire, a ransom accepted or
      an escape is not a fresh start, but gives the players time to make use
      of it: *(Proposed)* five rounds off the count, never below none.
  - Built: all three, each with its warnings, told in the game's log; their
    limits are `Games:SafetyNets` in the server's `appsettings.json`
    (`IdleRounds`, `QuietRounds`, `RepeatRounds`).

## 11. Setup Roll-off

Each player rolls one die (matching whatever dice profile is configured) to
determine seating/turn order; highest goes first, re-rolling to break ties
(only the tied players roll again). The winner's die is their opening move
(§4).

## 12. Configuration Toggles

Summary of every named toggle introduced above. Defaults reflect the base
configuration this document describes.

| Toggle | Default | Description |
|---|---|---|
| `dice.profile` | `2d6-weighted` | Dice count/sides and value→piece-category mapping. Alternative: `2d4-uniform`. |
| `promotion.pool` | `unrestricted` | Whether a promoting Pawn may become any captured piece, or only one that started on the same file/column. |
| `promotion.pawns` | `otherArmies` | Whether a promoting Pawn may become another army's captured Pawn, or never a Pawn (§8). |
| `gameEnd.safetyNet.*` | off | Optional auto-end conditions (move cap, universal-pass, etc.) layered on top of end-by-agreement, mainly for unattended/bot games. |
| `scoring.points.pawn` | `1` | Points awarded for capturing a Pawn. |
| `scoring.points.boat` | `2` | Points awarded for capturing a Boat. |
| `scoring.points.horse` | `3` | Points awarded for capturing a Horse. |
| `scoring.points.elephant` | `4` | Points awarded for capturing an Elephant. |
| `scoring.points.raja` | `5` | Points awarded for capturing a Raja. |
| `scoring.bonuses.throneEntry` | `1` | Bonus for a Raja entering an opponent's throne square (§5). |
| `scoring.bonuses.rajaCapturedOnThrone` | `2` | Additional bonus for capturing an opponent's Raja on that opponent's own throne square (§5). |
| `scoring.bonuses.foreignThroneCapture` | `1` | Additional bonus for capturing an opponent's Raja on any throne square but its own (§5). |
| `scoring.bonuses.empireCreated` | `1` | "Creating the empire" base bonus (§5). |
| `scoring.bonuses.empireCreatedByCapture` | `2` | Additional empire bonus when the player personally captured the triggering Raja (§5). |
| `scoring.bonuses.empireCreatedByThroneCapture` | `4` | Replaces the previous bonus when that capture happened on the enemy Raja's own throne (§5). |
| `scoring.bonuses.everyPieceCommanded` | `2` | Commanding every piece on the board, on one's own turn (§5). |
| `pieceSet.naming` | `traditional` | Display naming only, no movement change: `traditional` (Pawn/Boat/Horse/Elephant/Raja) vs. `modern` (Pawn/Boat/Knight/Rook/King). The Boat stays the Boat in both (*Stated 2026-11-06*; see [§13](#13-open-items--deferred)). |

*(Clarified)* There is deliberately no `ransom.requiresCapturerConsent` (or
similar) toggle: consent behavior for Promotion (never required) and Ransom
(always required, mutual) are both fixed rules described in §8, not
configurable — see that section for why they're kept as two independent,
non-toggleable mechanics.

*(This table will grow as the architecture doc's broader configuration
surface — board topology, team graph, army count, etc. — gets implemented;
those are structural/architectural choices rather than per-game rule toggles,
and are tracked in [architecture.md](architecture.md) instead.)*

## 13. Open Items / Deferred

Nothing rules-level is currently blocking. Noted for later attention:

- Whether team membership can ever change *during* a game (a future variant
  idea raised during design discussion) is explicitly out of scope for now —
  team assignment is fixed at game creation.
- **Piece naming/set**: *(updated)* traditional-vs-chess-standard naming is
  now the `pieceSet.naming` toggle in §12, rather than a one-time decision —
  players can pick either label set (Pawn/Boat/Horse/Elephant/Raja vs.
  Pawn/Boat/Knight/Rook/King) per game. *(Stated 2026-11-06)* The Boat stays
  the Boat: it is traditional, and helps those who know the traditional game.
  Should another game (Grand Legions, say) want it, it may come there as a new
  piece, with a name and symbol of its own if need be.
- Hosting is not a rules concern; see
  [architecture.md §8](architecture.md#8-tech-stack--hosting).
