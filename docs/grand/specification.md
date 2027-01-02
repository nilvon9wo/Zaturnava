# The grand game — Specification (v0.8 draft)

[Chaturaji 2027](../rules.md) is one small part of a larger design, **the grand game**. Its name is
**Grand Legions** (chosen by the designer, 2026-10-31, in place of "The Grand Draft", which put the
drafting before the play); the program calls it so (`Zaturnava.Games.GrandLegions`). Chaturaji
2027 stays available, unchanged, as a variant of its own.

Sources: the designer's notes and answers of 2026-10-25, and the designer's spreadsheet of pieces,
listed in [pieces.md](pieces.md). How the work is to be done, in stages, is in
[roadmap.md](roadmap.md).

Every rule below is marked by where it stands:

- **Stated**: the designer has said so.
- **Proposed**: a choice made to fill a gap, without the designer's word. It stands, and waits on no answer;
  the designer may overrule it whenever they like, and it then becomes *Stated*.
- **Q*n***: an open question, listed in full in [§9](#9-open-questions); every one still open is also in
  [open questions](../open-questions.md).

## 1. Overview

**Stated.** One player creates a game, choosing (or leaving to chance) the board and how the armies
face each other. Each player, on joining, spends a budget of points on an army of their own: which
pieces, which of their restrictions to buy off, where their palace and throne stand, and where
every piece starts. Play then follows the Chaturaji 2027 rules, with dice naming a class of piece rather
than a piece, and with points won in play to be spent on upgrades and promotions.

## 2. Creating a game

**Stated.** The creator *may* set each of these; whatever they leave unset is chosen at random.

| Setting | Values | Notes |
|---|---|---|
| Board size | width × length | Need not be square. |
| Kingdom size | width × depth | Set apart from the board's size; one **kingdom** in each corner, as in Chaturaji 2027 (an 8 × 8 board with kingdoms of 4 × 2). |
| Team game | yes / no | No: everyone for themselves. |
| Allies | any two of the four seats | In a team game, the creator picks two seats as allies; the other two are allies by implication. |
| Kingdoms' facing | pinwheel / top and bottom | Pinwheel (the default): each kingdom turned a quarter from the last, so that each army's back rank lies along a different edge. Top and bottom: every back rank along the top or bottom edge. |
| Rivers | none, halving the board vertically or horizontally, or both | Drawn on the board where present. Later, perhaps: a path of the creator's own, or a random one. |
| River's course | through kingdoms / around kingdoms | Only for a kingdom reaching past the middle of the board (§2). |
| Army points | a number | What each player has to spend on their army. |
| Drafting | in secret, all at once / in turn, in view | How players build and place their armies (§3). |

- **Stated.** For now, the four kingdoms (the ground each army starts on) are of one size, and each
  lies in a corner of the board. More kingdoms, kingdoms of unequal size, or kingdoms elsewhere may
  come later.
- **Stated (2026-11-04).** The **armies** are not alike: each is chosen apart, whether at random (a
  quick game) or by its player, so they differ. A game may be set to give all four the same army,
  chosen at random or by the creator; that is a setting, never the default.
- **Stated.** With the kingdom's size set apart from the board's, the setup can keep every
  army a distance from the enemy, and from any promotion zone.
- **Stated.** The smallest game is a 6 × 6 board with four 3 × 2 kingdoms (**Stated** 2026-11-26: a
  3 × 3 kingdom, of 9 cells, held as many pieces as the medium game's 4 × 2, of 8). Kingdoms may not
  overlap.
- **Stated.** There need be no largest board in the rules: some players may want 100 × 100 with
  12 × 12 kingdoms. **Stated:** the first version allows up to 26 × 26 (cells named a to z, and
  the whole board on one screen); larger boards wait for a page that zooms and scrolls, and for
  playtesting to show what bots and players can manage.
- **Stated.** Which way the kingdoms lie in their corners is a setting: Chaturaji 2027's pinwheel by
  default, or every back rank along the top or bottom edge.
- **Stated.** A river halves the board, or two rivers quarter it, as the game is set, and the page
  shows them with blue lines, wherever they run. A river matters only to the pieces whose rules name
  it: those that may not cross it (the Xiangqi Elephant), or that change when they have crossed it
  (the Xiangqi Soldier). Later, a river might wind, along a path the creator draws or one drawn at
  random.
- **Stated (2026-10-31).** The blue lines come with the rivers, from the first version that has
  rivers: players should never have to remember, or guess, where a river is.
- **Stated (2026-10-31).** On a side with an even number of cells, a river runs between the two
  middle rows of cells, so no cell is on it. On an odd side, it runs through the middle row, cutting
  its cells in half: a piece that may not cross the river may not enter those cells.
- **Stated (2026-10-31).** Where a kingdom reaches past the middle of the board, the creator chooses
  whether the river runs through the kingdom, or follows its outline, so that no move within the
  kingdom crosses it.
  - **Stated (2026-10-31).** A cell is across a river from a kingdom when the river lies between the
    cell and the kingdom's corner. Across means fully clear of the river: a cell the river cuts in
    half is not yet across.
- **Stated (2026-10-31).** Later, perhaps: bridges, and pieces that build them; wide rivers, which
  some pieces cannot cross in a single move.
- **Stated (2026-10-31).** The creator picks the allies on a picture: four coloured squares arranged
  as the seats are, of which they choose two; the other two are allied by implication. Naming them
  "same side" or "top and bottom" would confuse, since the board effectively spins.
  - **Stated (2026-10-31).** Later, perhaps: one player with an ally while the others have none;
    alliances made and broken during play; and games with other numbers of players, two the easiest.
- **Stated.** With two rivers, a kingdom in a corner has a river on two sides. A piece
  that may not cross *the* river may cross *neither*: the Xiangqi Elephant keeps to its own quarter.
  A piece changed by crossing it is changed by crossing *either*: the Xiangqi Soldier steps sideways
  once it is across a river from its kingdom. With no river at all, neither rule has anything to
  apply to: the Elephant goes anywhere, and the Soldier never steps sideways.
- **Stated.** Random values range over: board 8 × 8 to 16 × 16; kingdom 3 × 3 to half
  the board; army points 120 to 240, so that a leader is always within reach, and two sometimes.
- **Stated (2026-11-06).** In a quick game the rivers are decided at random, each layout as likely as
  the others: none, one north–south, one east–west, or both; and, either equally likely, through the
  kingdoms or around them. The lobby need not filter games by their rivers, but a game's description
  tells them. Playing again with the same armies keeps the rivers too. *Done* (2026-11-06).
- **Stated (2026-11-19).** In a custom game the creator may choose the rivers instead: none, one
  bisecting the board (either way), or both quartering it; and whether they flow through the kingdoms
  or around them. Either left "At random" is decided as above. *Done* (2026-11-20).

### 2.1 Saved settings

- **Stated (2026-10-31).** With this many settings, setting them all every time is tedious. A player
  may name a set of settings, save it, pick it to start a game, and edit it before playing.
- **Stated (2026-10-31).** Other players may search and browse the saved settings. They may not
  edit someone else's set, but they may copy it, and edit the copy.
- **Stated (2026-11-06), answering Q26.** A game already played is in the past: editing a set changes
  nothing about it. An edit matters only to games started from the set afterwards. Two sets with the
  same settings are never merged: either owner editing one later would otherwise surprise the other,
  or need the sets split again. *Proposed*: a game takes a copy of its settings when it is created,
  so an edit reaches only games created after it; a player who wants a set kept as it is copies it
  (as above). The designer's earlier thoughts (2026-10-31):
  - A player who picks a set its owner has since edited may be frustrated to find it changed; but
    no one should have to remember version numbers, or dig through the details to see what changed.
    Perhaps a player may keep a set they played and liked in their own list, so it stays as they
    played it.
  - Duplicate sets, and sets never played, take up storage. Sets (or versions of them) not played
    for a while, a month say (a setting of the server), might be purged. Keeping them longer might
    one day be a premium offer, but for now nobody pays anybody for anything.

## 3. Joining: building an army

**Stated.** Each player, on joining, sees the board and its rivers, and then:

1. **Places a palace**: a 3 × 3 square within their kingdom.
2. **Places a throne** on any cell of the palace; it need not be the centre.
3. **Drafts pieces** from the [catalogue](pieces.md) (and perhaps more pieces later), each at its
   **Piece Value**, **buying upgrades** for them as they go (paying a piece's lift cost removes a
   restriction on it; movement restrictions and area restrictions are priced apart), and **places**
   each on a cell of their kingdom.

(**Stated, 2026-11-04**: in this order; the palace and throne first, so that the pieces are drafted
and placed knowing where they stand.)

- **Stated.** A player may draft as many leaders as they can afford. Leaders are dear (60 points
  and more), and some pieces promote into further leaders.
- **Stated.** Points not spent on the army are kept: the player starts the game with them as their
  score.
- **Stated.** Whether players draft and place in secret and all at once, or in turn and in view of
  each other, is a setting of the game (§2). **Stated (2026-11-13):** in secret, whether allies are
  shown each other's armies is a setting of the game too; unless it hides them, a team drafts
  together. **Stated (2026-11-13):** in secret, the seats draft all at once, not in turn, and may
  change their minds until done: take a piece back, its points refunded, or move their palace and
  throne. **Proposed (2026-11-13):** a palace may move only where it still holds the throne and every
  piece that only a palace may hold; a seat is done only once it says so, never for having spent
  everything; a game drafted in secret before this was drafted in turn, and replays so.
- **Stated.** An infantry piece's **forward** is toward the enemy; with the kingdoms in a pinwheel,
  its place on the pinwheel sets it, as in Chaturaji 2027 (rules.md §3). That is, forward is away
  from its kingdom's back rank.
- **Stated.** Start-row powers make up for the distance to cross, and speed the game. An infantry
  piece placed beyond its army's first two rows has been brought forward already, and has none of
  them: a Western Pawn on row 3 may not step two squares on its first move.
  **Stated (2026-11-04, made plain 2026-11-05):** *en passant* is the Western Pawn's own power,
  widened to be of more use, and not a start-row power: where the pawn started, or stands, does not
  matter. What matters is where the piece that just moved stood beside the pawn, and which way and how
  far it moved. If any enemy piece, standing exactly two squares away, moves at least two squares
  against the pawn's forward, passing the pawn, the pawn may take it *en passant*; so a pawn might,
  now and then, take a Rook so. Which way the moving piece's own army faces, or which other ways it
  could have moved, does not matter; only the way it did move. It must have passed through the square
  next to where it started, one it could have stopped on: a piece that leapt or hopped over it, as a
  Knight or a Cannon might, may not be taken so. With the pawn on b4, facing a1: a piece
  moving from a2 to a4, or on to a5, a6 or as far as it goes (two is the least, not the only distance),
  may be taken; one starting on a1 may not, as it started too far away, nor one on a3, too close. With
  the pawn on b3, a piece moving from a1 to a3 may be taken; with it on b5, one from a3 to a5, or from
  c3 to c5 or c7; and so on, on either side, in any column, and around the pinwheel. **Stated
  (2026-11-06, replacing "until its own seat's turn comes round again"):** with four players, the
  board can change much between the passing and the pawn's next turn. So the pawn may take it at
  once, out of turn, as a leader face-off is called: while anyone else decides, the player sees a
  flashing button, and taking so uses no die. On their own turn, taking it is an ordinary Infantry
  move (without rolling, or for a 5 or 6). The chance ends when the piece is no longer where it
  stopped (it moved on, or someone else took it), or when the player's own next turn ends without
  taking it. It is any player's who commands a pawn that may take it, as with the face-off.
  *Proposed*: a player deciding, even for an ally as regent, takes only as an ordinary move; a pawn
  taking out of turn onto the far edge waits for its owner's promotion as any pawn there would.
  **Stated:** a pawn that
  could also simply move onto the square passed takes the piece there *en passant*. **Stated
  (2026-11-05):** "two squares away" is counted in king's steps; the pawn takes it by moving onto the
  square of its first step, diagonally beside the pawn (a3, in the first example).
  **Stated:** how many rows count as start rows (2) may be a setting of the game.
  **Stated:** a piece that starts without them never gains them.
- **Stated.** An army may have no leader, as an army in Chaturaji 2027 may lose its Raja and play
  on. A player who starts without one plays as one whose leader has been captured, except that
  there is no leader of theirs to ransom or to escape. **Stated (2026-11-04):** they may still gain
  one: some pieces that are not leaders may be promoted into leaders (and pieces that can are dear
  to start with).
- **Stated.** A player may draft any pieces the budget allows: several leaders, and several of one
  kind, leaders included.
- **Q5.** *Answered (2026-11-19):* yes, later, as a game option, by settling a piece
  ([playtest N](../playtesting/2026-11-15-specification.md#n-future-roadmap-secondary-palaces-oq7));
  not before promotions and lifts can be bought. *Proposed* price: the settler, consumed, and as many
  points again as it was worth. What follows is why it waited.
  A palace without a throne gives little (a few more moves for few pieces, and a cage for others);
  a palace is worth its place as the seat of a leader, which its throne gives pieces a reason to
  guard. A second throne would raise who rules when two thrones of one army are held by different
  players.

## 4. Pieces

The catalogue is in [pieces.md](pieces.md). Each piece has a **class** (Leader, Infantry,
Cavalry / Leaper, Heavy / Slider, Specialty / Artillery), a move, a capture (most capture as they
move), and perhaps:

- a **movement restriction**, part of how the piece itself moves (a Horse's leg may be blocked),
  which a price lifts;
- an **area restriction**, on where it may go (only its palace, one colour of square, its own side
  of the river), which another price lifts;
- **special powers** (castling, the flying-general capture…);
- a **promotion**: what it may become, and when.

**Stated.** A restriction that the piece's own move imposes (a piece that moves only diagonally
never leaves its colour) is listed, but cannot be bought off.

**Stated.** The Chaturaji 2027 pieces do not join the grand catalogue, which already has their moves: the
Raja moves as the King (without castling), its Elephant as the Rook, its Horse as
the Knight, the Boat as the Alfil, its Pawn as the Makruk Pawn (without its own promotion).
They may be added later. The program keeps their keys apart from the grand pieces' all the same.

## 5. Palaces and thrones

- **Stated.** Each army has one palace (3 × 3, inside its kingdom) holding its throne.
- **Stated.** In the first version a kingdom is at least 3 × 3, so that a palace always fits.
- **Stated.** Later, a kingdom too small for a palace (Chaturaji 2027's 4 × 2) lets the palace stand
  partly outside it, on the open board, if the palace lies along the board's edge and most of it
  is inside (with a 4 × 2 kingdom: 6 cells in, 3 out). Shrinking the palace, or letting it stand off
  the board, were the other choices: the first would break palace lines and confinement, written
  for 3 × 3, and the second the board's rectangle, which rivers and drawing assume. *Done* (2026-11-13).
  *Proposed*: the palace's back row along the edge the kingdom's back row lies on, never standing on another
  army's kingdom; a throne, and any piece drafted, only on its cells inside the kingdom.
- **Stated.** Later still, palaces may be turned off, leaving bare thrones. The pieces bound to a
  palace (confined to it, or with powers in it) are then left out of the draft.
- **Stated (2026-11-12).** The palace is seen on the board, as the river and the throne are: its edge
  drawn with lines reminiscent of crenellation, a castle wall's battlements.
- **Stated.** Every palace has a line from each of its cells to its throne, and the page draws
  them. A piece with the power "can move diagonally along marked palace lines" may follow them,
  even in a direction it could not otherwise take.
- **Stated.** A step along a line goes to any cell one step away that the line passes through
  (touching a cell's corner is not passing through it), toward the throne or away from it. A line
  from a cell a knight's move from the throne (a corner, when the throne is in the middle of an
  edge) passes through two cells side by side on the way, and a piece at its end may step into
  either. **Stated (2026-12-12, report 0382dcf8):** "If a square is on that line and one step
  away, the piece should be able to step into it", however the line slants: from a2, with the
  throne on c1, both b2 and b1. Counting only the cells whose centres the line passes through (so
  that such a line is one step, straight to the throne) may be a setting of the game.
- **Stated.** A piece confined to a palace must start in one: since a player places their army in
  their own kingdom, at most nine such pieces fit, in their own palace. **Stated (2026-11-04):** the
  limit is only the palace's nine cells, not a rule about those kinds: a piece whose confinement is
  bought off at draft is not confined, so an army may have more than nine of them.
- **Stated.** A confined piece is confined to the palace it is in. Only one that has left its
  palace (the Xiangqi General, by its flying-general capture) or bought off its confinement can
  ever be in another, and one that bought it off is not confined in any palace.
- **Stated (2026-12-21, the designer's comment on #722) — Desperation.** An army
  whose pieces on the board are all confined to a palace (none bought off) is in Desperation, for
  good: whatever comes back to it later, by escape, ransom, hire, conversion, defection or
  promotion, it stays so. Its confined pieces may then leave the palace and go anywhere, but one
  within two king's steps of a leader of its army stays within two of that leader when it moves;
  a leader further off, or none, holds it to nothing. No leader is held near its pieces: once it
  is more than two king's steps from one, that piece is free. Desperation scores nothing.
- **Stated (2026-12-02).** Pieces and diagonals in a palace fall into three cases (the designer's
  sheet); the catalogue has pieces in the first two:

  | Case | Pieces | In a palace |
  |---|---|---|
  | Moves diagonally, confined to the palace | Advisor (Xiangqi) | any diagonal step within it; lines do not matter |
  | Also steps along the palace's lines | General and Guard (Janggi); Soldier (Janggi), forward only | along each line to the throne, diagonally too |
  | Also steps diagonally anywhere in the palace | none | — |
  | Also slides or hops along the palace's lines | Chariot (Janggi) slides; Cannon (Janggi) hops | along each line, past the throne only straight on |

  The throne is seldom the palace's centre, so its lines are seldom the familiar X. The cards of
  these cases draw the lines, with the throne in the centre, in a corner and on a side; a hopper's
  with a piece on the palace's middle to hop over.
- **Stated (2026-11-13).** A piece moving along a palace line takes along it too, as it moves: a
  step onto an enemy takes it. (So it already was played.) Its card draws it on the throne of a
  palace, with the palace's lines and the steps along them.
- **Stated (2026-12-20) — sliding and hopping along the lines.** The Janggi Chariot, its own piece,
  slides along the palace lines as well as along its files, and the Janggi Cannon hops along them
  ("We should have Janggi variants who can correctly follow the lines -- regardless of where the
  throne is in the palace (center, corner, edge)"). A slide follows one line, either way, and goes
  on past the throne only onto a line that runs straight on: so a centre throne makes Janggi's X,
  and a corner throne's lines end at it. Where a line passes two cells side by side, it goes on
  only if both are empty: "if there is anyone on the line or a square the line goes through, that
  should be blocking further movements (unless of course the rook can take the piece, but even
  then it is the end of the line". The Cannon hops along the same paths, over exactly one piece,
  never a Cannon, as on its files.
- **Stated (2026-11-13).** A confined piece that comes back to the board (ransomed, or escaping on
  doubles) while its palace has no free square is put elsewhere: as any piece coming back is, on
  the free square nearest its own starting square. Outside every palace it moves freely until it
  enters one, which then holds it. *Proposed*: that nearest square is not kept to its kingdom, so
  that the squares offered for a stored game's returns do not change.

## 6. Play

### 6.1 The Chaturaji 2027 rules

**Stated.** Play follows the Chaturaji 2027 rules ([rules.md](../rules.md)), and those still being worked
on, with what follows in place of the Raja-and-dice parts.

- **Stated (2026-10-28) — what carries over.** Everything Chaturaji 2027 has is in the grand game too:
  thrones, command, the empire, ransom, escape, and the rest. The grand game only adds to it. The one
  thing missing is the Boat, and with it the Boat triumph (rules.md §9). So a bot's sense of
  Chaturaji 2027 (what thrones, command, the empire and ransom are worth) serves both games, and the
  grand game's bots add their own for the catalogue's pieces and powers.
- **Stated (2026-10-29) — the back-to-back swap.** All three Pawns (Shogi, Western, Makruk) may swap
  places back to back, as two Chaturaji 2027 Pawns may (rules.md §3): they share its forward-only
  move.
  - **Stated (2026-10-29).** By the same reason, so may any other piece whose normal move is
    forward only, such as the Lance; no piece that may move sideways or back.
  - **Stated (2026-10-29).** Any two pieces that may swap back to back may swap with each other,
    whatever their kinds or classes: a Shogi Pawn with a Western Pawn, a Pawn with a Lance.
  - **Stated (2026-11-25).** By the pieces' normal moves, not by the square: a capture, possible or
    made, does not count, so a Pawn that could take diagonally still swaps. The Shogi Knight has two
    landing cells, so two of them do not truly block each other, and do not swap. The Xiangqi Soldier
    swaps, and keeps the swap once over a river. The swap's worth is strategic: a blocked piece goes
    forward, a Pawn nearer its promotion, a Lance freed to strike a high-value piece; each bot judges
    whether and when to swap as its strength allows (backlog §2).
  - **Stated (2026-11-25) — a trap left open.** Two Shogi Knights near the edge may block each
    other, neither having a landing cell left on the board; they still do not swap. A rare case,
    with so many pieces and so much freedom where to place them: not worth solving for now, an
    unlikely trap.

- **Stated — dice.** A die names a **class** of piece (Leader, Cavalry, Heavy, Infantry,
  Artillery), not a kind: the player may move any piece of that class.
  - **Stated.** On the default two six-sided dice, as Chaturaji 2027's faces map: 1 Artillery,
    2 Cavalry, 3–4 Heavy, 5–6 Infantry or Leader (the player's choice).
- **Stated — throne control.** What the Chaturaji 2027 rules say of a Raja holds of every leader. A
  player whose leaders sit on several thrones commands (or is made to share the turn of) each of
  those armies, as in rules.md §6.
- **Stated — a leaderless army.** A player with no leader left, whose ally has one, is commanded by
  that ally, as in rules.md §6.1.
- **Stated — promotion at the far edge.** Any Infantry piece that reaches the far edge may be
  promoted into any captured piece, as a Chaturaji 2027 Pawn is (rules.md §8).
  - **Stated (2026-11-13) — at the right-hand edge too, if asked.** A game's creator may choose,
    in the lobby, that infantry is promoted on reaching the edge to its right, as its army faces,
    "similar to getting to the top". Off by default; the lobby remembers it as last set, as it
    does the game's other choices.
  - **Proposed.** At the right-hand edge, only the far edge's promotion into a captured piece is
    offered; a piece's own promotion (the Western Pawn's Queen, the Shogi far three rows) still
    needs the far edge. Prices are unchanged by the option (BoardPrices's promotion premium counts
    the far edge alone).
- **Stated — the end.** The game ends as Chaturaji 2027 does (rules.md §10). Points decide it,
  unless the end itself does: a team with no opposition left wins.

### 6.2 Points: scoring and spending

- **Stated (2026-11-26, replacing "upgrades bought for it add nothing").** Capturing a piece scores its value as
  listed in the catalogue, and what the lifts bought for it cost. A promoted piece scores as what it was promoted
  into, not what it was. *Stated (2026-11-26)*: a promoted piece keeps a lift where it makes sense, that is, where
  the kind it becomes has a restriction of the same sort (on how it moves, or on where it goes) to be bought off;
  the rest go with what it was. *Proposed*: a kept lift is then worth what that kind's lift costs.
- **Stated.** Points may be spent, in play, on:
  - **upgrades** for an upgradable piece, lifting its restrictions;
  - **promotions** for a promotable piece, at the full value of the piece it becomes (nothing off
    for what it was).
- **Stated.** Either only while that piece is in a palace whose throne holds one of its player's
  own leaders; the palace need not be the player's own.
- **Stated.** Spending lowers the player's score: if the score decides the game, what is spent is
  lost to it.
- **Stated.** A player whose own leaders sit on all four thrones at once wins a bonus, once for
  each set of leaders that does it: not again for walking the same leaders off and back on. It
  was **60**; *(Stated 2026-12-24)* it is **80**, so that one player's empire is a prize of its
  own, above a team's ("one player on all four thrones seems worthy of a more distinctive prize of
  its own... change it to 80 if all four are occupied by the same player").
  *(Stated 2026-12-23)* On the way there, milestones: a player placing their own leaders on a
  second and a third throne scores for each ("it makes sense to have smaller milestone bonuses as
  the single player on his way to getting leaders on all four thrones places leaders on the second
  and third throne"; the first, an enemy's, already scores the throne entry), the amounts left to
  the program. *(Proposed)* **20** for a player's own leaders on two thrones at once, **40** on
  three, then the stated **80** on all four, each once for each set of leaders that reaches it.
  *(Stated 2026-12-23)* A team's leaders together on all four thrones may score too, but less than
  one player's, "because then there isn't an empire". *(Stated 2026-12-24)* **60** to the team
  ("We can leave it at 60 for shared"): *(Proposed)* **30** to each of its two players, whose
  leaders, of both, sit on all four thrones at once, once for each set of leaders; not when one
  player's leaders alone hold all four, which scores the 80.
- **Stated — a piece's own promotion.** A piece that meets its own promotion condition (a Shogi
  piece in the far three ranks, a Makruk Pawn on the sixth rank, a Western Pawn on the last rank)
  is promoted free. *(Stated 2026-11-06)* Here the Makruk Pawn's sixth rank is any enemy kingdom
  it enters, which follows the board's and kingdoms' sizes. *(Stated 2026-12-19)* So is the Shogi
  Rook's and Bishop's zone; and a piece that has stood where it may be promoted keeps its
  promotion wherever it goes, from the move that took it there or away on: "no piece ever looses
  the option to promote once it gets it".
- **Stated.** Every promotion is optional, and may be put off for as long as its condition holds
  (a piece's own promotion, from 2026-12-19, for good once reached):
  a player who expects the piece to be captured at once need not hand its captor the dearer score.
- **Stated.** An Infantry piece with a promotion of its own (a Western Pawn) chooses, at the far
  edge, between that promotion and becoming any captured piece.
- **Stated (2026-11-25) — promotion in the field.** A piece, not a leader, that has stood on an
  enemy throne for 10 turns may, if its player chooses, become a Silver General there, free; its
  player then scores the bonus for a leader entering an enemy throne. *(Stated 2026-11-25)* Only
  its own army's turns count towards the 10: the piece must sit there a while to earn it.
  *(Stated 2026-12-03)* Any throne earns it, its own army's and an ally's as well as an enemy's:
  holding one that long is an accomplishment, as the board changes and the enemy attacks, and an
  ally's throne may be a long journey away. Only an enemy's scores the bonus, as only an enemy's
  does for a leader entering it. *(Stated 2026-12-22)* A piece that has stood its turns keeps
  its promotion off the throne; *(Stated 2026-12-23)* and while taken: the opportunity "reflects
  the piece's experience". *(Stated 2026-12-25)* An Othello piece, not a leader (the Witness,
  and every such converter to come), becomes an Evangelist instead: "The field promotion for an
  othello-piece who spends long enough on the throne should be to an Evangelist instead of a
  General". An Infantry piece becomes a captured
  piece only on the last row, never after it steps away or is taken: it keeps only its own
  promotions ("Promotions to captured pieces should only happen on the last row").
- **Stated (2026-12-03) — naturalization.** A piece that spends 20 uninterrupted rounds in an
  allied kingdom may petition for naturalization: if both its player and the ally agree, it
  becomes the ally's piece. It may leave the kingdom and stay eligible only on a roll whose first
  move takes it out and whose second brings it back.
  *(Proposed)* Only the piece's own army's turns count, each one that ends with the piece in the
  ally's kingdom, so that a piece out and back within one turn loses nothing; a piece ending a turn
  anywhere else, or taken, starts again from nothing. Leaders may be naturalized as any piece
  may (*Stated* 2026-12-04: an army need never have a leader). The player
  petitions on their own turn, the play waiting while the ally answers; one refused may not ask
  again that turn, but may on a later one. An ally that does not answer in time refuses. No
  ending may be proposed while a petition waits.
- **Stated (2026-12-03) — defection.** A piece that spends rounds in an enemy's kingdom without
  capturing any piece may defect to that enemy. Its own player has no say; the kingdom's owner
  does, and may turn it away, as when it is a high-value target it cannot put to use. Turned away,
  its count starts again, so it may not offer to defect again until as many rounds more have passed.
  20 rounds, as for naturalization (*Stated* 2026-12-04: "keep it at 20 for now", the 10 first
  stated perhaps too few). *(Proposed)* Counted as naturalization is, its army's turns that end in the same enemy's kingdom; a
  piece ending a turn elsewhere, or in another enemy's kingdom, starts again, and one that captures
  anything starts again from nothing. Leaders may defect as any piece may (*Stated* 2026-12-04).
  *Stated (2027-01-02):* except a leader on an enemy's throne; and while a leader stands on an
  enemy's throne, the count of every piece of its player's or its allies' is reset to 0 and paused,
  each starting again from 0 once the leader leaves the throne (a count at 6 must climb from 0 to
  6 again before it reaches 7).
  The offer is made as its army's turn
  ends, the play waiting while the enemy answers; an enemy that does not answer in time turns it
  away, and one that no longer plays, has retired or has given up its turns is never asked. No
  ending may be proposed while an offer waits.

### 6.3 Other Chaturaji 2027 scores

The Chaturaji 2027 bonuses (entering an enemy throne, taking a leader on its own throne, the empire,
commanding every piece, a ransom's point for each prisoner, 2 for a Raja) were reckoned against pieces worth
1 to 5.

- **Stated (2026-10-29).** In the Grand game every one of them is **multiplied by 10**, so that they
  keep their meaning beside captures worth up to 75: entering an enemy throne scores 10, taking a
  leader on its own throne 20, the empire 10 (plus 20, or 40 on the throne, for its captor),
  commanding every piece 20, and each prisoner a ransom sends home 10, or 20 for any leader. Piece
  values stay as they are: dividing them by 10 instead would need fractions.
- **Stated (2026-12-24).** Taking a leader on any throne but its own scores 10, as entering an
  enemy throne does (1 in Chaturaji 2027); and converting a leader on a throne scores 20 on its
  own, 10 on another's ([Othello conversions](pieces.md#converting-by-the-edge-converting-leaders-and-converting-without-moving)).
- **Stated (2027-01-02).** Converting an enemy's piece scores twice what taking it would, in both
  games, besides any throne bonus, "because of the difficulty, investment, and material swing" (2.5
  tempting, but gaining the piece is already part of the reward); a piece of a retired seat scores
  nothing. (Half, from 2026-12-26, was "likely a mistake".)
- **Stated (2026-11-04).** No game's scoring should be written into its code: piece values and
  bonuses, Chaturaji 2027's and Grand Legions' alike, belong in tables that can be edited apart
  from the program.
- **Stated.** Playtesting may still adjust any bonus on its own; so too the leader bonus of 60,
  which is meant to make players guard their leaders even when they are not using them to take
  thrones.

### 6.4 Leaders' powers

- **Stated — Xiangqi General, flying-general capture.** The General may capture any leader by the
  flying-general capture. Once he is outside every palace his confinement is suspended; it returns
  as soon as he enters any palace. Only a visit to a palace whose throne holds another of his
  player's leaders lets that player buy off the confinement; he cannot buy it off by himself.
  - **Stated.** As in Xiangqi: along an open orthogonal line, of any length, with
    nothing between the two; the General moves onto the captured leader's cell. It is the General's
    move, so a Leader die allows it, or a move made without rolling.
- **Stated — Janggi General, leader face-off.** The General may call a leader face-off against any
  enemy leader, even when it is not his turn: each leader is captured by the other's side at once,
  and both players score the capture. Neither need be in a palace: the General may have bought off
  his confinement, and the other leader may never have had one.
  - **Stated.** As Janggi's *bikjang*: when the General and an enemy leader face each other along
    an open orthogonal line, with nothing between. It is a choice, not automatic.
  - **Stated (2026-11-04).** The chance lasts as long as the two face each other, however many moves
    are made meanwhile. So as not to hold the game up asking, the game does not wait: while the
    chance holds, the General's player sees a flashing button saying the General may call the
    face-off, and clicking it does. If the other leader moved away first, they are told kindly that
    it is too late. A setting of the game may also pause it (30 seconds, say, itself a setting) when
    the chance first comes, so that the player has it explicitly before anything else happens; but
    either way the face-off may be called for as long as the chance holds. A bot decides at once.
- **Stated — Western King, castling.** The King may castle with "the Rook": nothing between them,
  the two in one orthogonal line, and not castling across check. The King steps two squares toward
  the Rook, and the Rook goes to the King's far side. Castling is allowed even after either piece
  has moved, or castled before.
  - **Stated.** Only with a Western Rook: a player who has none, never bought or since lost, cannot
    castle. A Rook gained by promotion (a Western Pawn's) counts as any other.
  - **Stated.** There is no check in this game (a leader is simply captured), so "not
    across check" means that the King may not start on, pass over, or land on a cell an enemy piece
    could capture on. Castling is the King's move, so a Leader die allows it, or a move made without
    rolling.

### 6.5 Mercenaries

- **Stated (2026-11-13, and 2026-11-19 for leaders).** Every Shogi piece is a mercenary, its leaders
  too. A player who holds a mercenary prisoner may, on their turn, spend points to hire it: it
  becomes their own piece. Then, on a later step, they place it on a free square of their own
  palace.
- **Stated.** Hiring costs 110% of what the piece cost last: the first time, 110% of its value (a
  Dragon Horse of 17 costs 19); the next, 110% of that (21); and so on. *Proposed*: rounded up.
  The cost is the piece's own: another of its kind costs what its own past makes it.
- **Stated.** Taking a mercenary still scores its kind's value, whatever it was hired for.
- **Stated (2026-12-19), the share Proposed.** A mercenary is priced below a loyal piece, as it
  may be hired away: a twentieth of its price off, at least 1, and at least 1 below a loyal piece it moves as ([pieces.md](pieces.md#mercenaries-prices)). Its price is
  its value in play, so what taking it scores and what hiring it first costs are counted from that price.
- **Stated.** A mercenary stays one when promoted, whatever it becomes: a leader, another game's
  piece, a piece of another army. Promotion never lowers its cost; promoted into a piece worth
  more than what it last cost, it costs 110% of that piece's value next.
- **Stated.** Hiring and placing are two steps, not necessarily in the same turn. Each is a turn's
  deliberate action, or uses a die that moves the piece's kind: two dice for its class hire and
  place it in one turn.
- *Proposed*: hiring lowers the hirer's score, as any spending does (§6.2), and is open only to
  the prisoner's holder, playing for themselves. A hired piece waiting to be placed can be taken by
  no one. A player with no palace places it on a free square of the 3 × 3 square about their
  throne.
- **Stated (2026-12-11).** A mercenary once hired goes home, if ransomed or escaping, to the square
  where its hirer placed it, not where it started: an enemy's piece hired from that enemy's throne
  must not escape back onto the throne and hand its hirer that army ("unintuitive", the user's
  word, of a Dragon King hired from Yellow that escaped to Yellow's throne).

## 7. Upgrades and restrictions

- **Stated.** A restriction may be lifted at draft time, at its listed cost, and later in play,
  under §6.2; one that the piece's own move imposes, never.
- **Stated.** A piece bound to one colour (or a smaller share of the board) by its own move can
  never reach the rest, however it is moved: a leader that keeps to the other colour is safe from
  it. Its value shows that, by the share of the board it can reach ([pieces.md](pieces.md#binding)).
- **Stated.** A piece whose restriction is lifted stays the piece it was: it keeps its kind, and
  only has more legal moves, the restriction no longer applying to it.
- **Stated (2026-11-26).** Lifts may be bought for pieces they were not first designed for, where they make
  sense. *Proposed*, as read: a lift belongs to a restriction, not to the kind first given it; any piece whose kind
  has a restriction of that sort may buy it off, as one promoted into such a kind does (§6.2).
- **Stated (2026-11-26).** A piece's card draws how it moves with its lifts, unless the player turns that off; the
  card remembers the player's last choice.

## 8. The page

- **Stated.** Every kind of piece looks different from every other, even if only slightly.
- **Stated.** A player may click any piece, their own or anyone's, to see what it is and what it can
  do.
- **Stated 2026-10-31, subject to playtesting.** The reminder is a card built from the catalogue: name, class, how it moves and
  captures, restrictions still on it (and bought off), powers, what it may promote to, and its
  value; with the cells it could reach marked on the board, as the page does now for the player's
  own pieces.
- **Stated 2026-11-06, replacing the outlines of 2026-10-31.** Each kind has a symbol of its own in the
  middle of the piece: the chess symbols for the pieces named as chess's, the elephant for the
  elephants; pieces sharing a name (the Pawns) may share one. Beneath it, small, its class's emblem, so
  that the class can be told at a glance (and with it, which die moves it), and beside that its
  abbreviation, every piece its own. Above it, a badge for each restriction lifted. A class's emblem
  and letters alone are not playable.
- **Stated 2026-11-06.** Like pieces have like symbols, though not the same: the Generals share a star; the
  Dragons are their chess piece (King, Bishop, Knight) with a dragon's wings either side; the Amazon is the
  Queen's symbol varied (and the Archbishop the Bishop's, before it went: *Stated* 2026-11-06, it was the
  Dragon Bishop under another name); the Knightrider, Zebra and Xiangqi Horse the Knight's.
  Each class has an emblem unlike any piece's symbol. The abbreviations stand, until playtesting says
  otherwise. The badges for lifts are one per kind of restriction (movement, area, binding), until
  playtesting says otherwise. *Proposed*: the Chancellor is the Rook's symbol varied, as the Amazon the
  Queen's; the class emblems are each a thing of its own outline (the Leader a flag, Infantry crossed swords,
  Cavalry a stirrup, Heavy a weight, Artillery a bomb), replacing on 2026-11-06 the frames of a map of armies,
  which were too alike and too abstract to tell apart so small (*Stated*); Infantry's is a sword or shield
  (*Stated*), crossed swords as the Soldier's is a sword and the Guard's a shield. The Courtier is a hat, as
  other pieces are (*Stated*): a plumed cap.

## 9. Open questions

Answered on 2026-10-25, and folded in above: dice, leaders and throne control, scoring and
spending, unspent points, promotion at the far edge and its price, drafting in secret or in view.
The numbers stay as they are; answered questions are marked so.

1. **Q1** *Answered:* the smallest and largest games, and the random ranges (§2).
2. **Q2** *Answered:* rivers and a corner kingdom; no river at all (§2).
3. **Q3** *Answered:* start rows, and a piece placed beyond them (§3).
4. **Q4** *Answered:* an army may have no leader, and pieces may be drafted more than once (§3).
5. **Q5** *Answered:* a second palace, later, by settling a piece; its price *Proposed* (§3).
6. **Q6** *Answered:* forward is away from the kingdom's back rank (§3).
7. **Q7** *Answered:* the Chaturaji 2027 pieces do not join the catalogue, for now (§4).
8. **Q8** *Answered:* a step along a palace line (§5).
9. **Q9** *Answered:* confinement, to the palace the piece is in (§5).
10. **Q10** *Answered:* which die faces name which class (§6.1).
11. **Q11** *Answered:* how the game ends, and how it is won (§6.1).
12. **Q12** *Answered:* the four-throne bonus, once for each set of leaders (§6.2).
13. **Q13** *Answered:* promotion by a piece's own condition is free, optional and may wait (§6.2).
14. **Q14** *Closed until playtesting reopens it (2026-11-06):* the Chaturaji 2027 bonuses, ×10, and the leader
    bonus of 60 (§6.3).
15. **Q15** *Answered:* the flying-general capture (§6.4).
16. **Q16** *Answered:* the leader face-off (§6.4).
17. **Q17** *Answered:* castling, only with a Western Rook (§6.4).
18. **Q18** *Answered:* castling, "across check" without check (§6.4).
19. **Q19** *Answered:* a piece with a restriction lifted stays itself, with more moves (§7).
20. **Q20** *Answered:* the catalogue's own questions ([pieces.md](pieces.md#still-open)).
21. **Q21** *Answered:* a bound piece's value, by the share of the board it can reach (§7).
22. **Q22** *Answered:* the Makruk Pawn promotes to the Courtier; the Private is gone.
23. **Q23** *Answered:* a palace that does not fit its kingdom (§5).
24. **Q24** *Answered:* which way a kingdom lies in its corner is a setting (§2).
25. **Q25** *Answered (2026-10-29):* every piece whose normal move is forward only may make the
    back-to-back swap, with any other such piece (§6.1).
26. **Q26** *Answered (2026-11-06):* an edit to saved settings reaches only later games; duplicates are not
    merged (§2.1).
