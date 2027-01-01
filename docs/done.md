# Done

What the [backlog](backlog.md) asked for and has been done, kept word for word as the backlog had it, with every
measurement, decision and reason: what was *Stated* (by the user) and what was *Proposed* (by the program).
Numbers are the playtests' own, so that each item can be traced to the note it came from. Where an item was done
only in part, what is left is in the backlog, and its history here. The playtest of 2026-11-15 is tracked apart, in
[playtesting/traceability.md](playtesting/traceability.md).

## Asked 2027-01-01

- **Save each game's state, never replay on the server** (the backlog: "Save the current state with the record
  instead, read it directly, and replay only locally, to debug"; the user, 2027-01-01: "Never assume that
  reconstructing game state from historical moves is an acceptable way to access game information"). A game's state
  is saved as JSON (`GameStateJson`, #958: every one of 713 history states round-trips, a state 17 kB on average, 79 kB
  at most, under a millisecond to write or read) beside its actions, with its log as told so far (`GameTelling`, moved
  from the server into the application), in a table of its own (`SavedGames`, a migration, not a wipe), so that
  listing games never reads it. Every save of a game changed saves its state at its new version; a read takes the
  state as saved and tells only what happened since after the log saved. A game saved before is replayed once, the
  first time it is read, and saved so; the replays once kept in memory (`ReplayedGames`, 16 at most since #957) are
  gone. A page of finished games reads each as saved too.
  This also does the idea **Saved board state** (2026-12-23: "I would think serializing the game would be trivial and
  replay could be a fallback").
- **Report f678d385** (#433, 2026-11-29, game 271e751c, Chaturaji 2027: "He is letting yellow raja get to his throne
  -- he even moved his black boat where it prevents my raja from getting over there to help!"). Black, Argus, its Raja
  gone, a Red Pawn on its throne and Yellow's Raja beside it, moved its Boat into the column Green's Elephant needed
  to attack that Raja. The bots counted a throne with any enemy piece on it as lost, though only a leader holds one
  (rules.md §6.4; #964); and Argus's threat to its throne now counts half when an ally could strike the leader next
  move, so that it keeps out of that ally's way (#965, a test on the game's position).
- **Report a7681ef2** (2026-12-09, game 01083099, Grand Legions medium: Green "attacks the Tafl king that is
  defended, not the one defending it"). Replayed at action 390: Green's Dragon Horse, alone on 25, went to 52,
  attacking Yellow's Tafl King on 45, not to 11, attacking Red's King on 38 beside it. Not a blunder: Red's King
  stepped off to 47, and Black, moving the Horse, took the Tafl King (action 396). Tactician, searching as deep as an
  endgame lets it, scores 52 at +190 and every other move at -105 or worse; a shorter search ranks a block (25 to 43)
  first. The search's scores can now be read (`Tactics.Scores`); a test pins the move on the game's position.

## Asked 2026-12-30

- **Athena, seeded yet unsteady** (the backlog: "Seeded alike, she chose differently on the same code: on Windows CI
  (run 50334065935, 2026-12-18) one of five seeds in `Strong_WhenItsRajaBlocksAnAllysPawnAboutToPromote_StepsAside`
  rolled rather than stepping her Raja aside"). The bots share nothing as they decide (no parallel work, no mutable
  static state but a cache of property lists); the run was two days before the tests stopped the clock deciding
  (`Untimed`, 2026-12-20), so a search cut short by a busy runner decided by how far it got. Since #917 every search
  in the tests ends by its budget, and one that reaches the tests' limit first (`Deadline.Ceiling`) fails, never
  plays on (`Deadline.IsStrict`; the user, 2026-12-30: "NOTHING should be indeterminate"); the test decides at two
  seeds, not five at once.

## Asked 2026-12-27

- **Yellow's early Gold General, report 55a886e8 (#856), is Solomon as built.** Yellow was Solomon, which plays the
  board as greedily as Midas and so promotes whenever it may; the promotion rules of the thoughtful bots already
  leave that promotion (a replay of game e23c0037 to its promotion on 93 passes on main as on #871).
- **A hire is placed only for a use now** (report 989ad5fa, #858, game e23c0037: "Just because green hired the
  general, doesn't mean he needed to place it yet. The general is now a target but is useless as a weapon").
  `Playable.Placed` keeps a placing only when the piece placed attacks an enemy no enemy guards, or the team stands
  less exposed for it, as by blocking an attack; one the bot must make, nothing else left it, it still makes. Pinned
  by a replay of the game to Green's placing on 141, and `PlayableTest`.
- **Yellow's Courtier stepping at the Grasshopper, report 54247df1 (#855), is Solomon as built too.** The backlog
  blamed `Hunting.Forestalls`, which Solomon never consults: it plays `Greedy` with `Teamwork`, moving at random when
  nothing scores.

- **The Herald hops, as artillery** (the user: "Artillary must hop or it is not artillary! And the conversion needs
  to be by sandwiching a piece between another of its same colour ... it should be a strong piece and priced
  accordingly"). It slides orthogonally, or hops one piece to any empty cell beyond, as the Janggi Cannon; it converts
  by sandwiching, as the Witness. Priced 16 (was 13), the sheet and pieces.md in step; its card's text and diagram,
  drawn from its moves, show the hop. An Othello army, short of budget for its aim at that price, now gives a spare
  cavalry or artillery slot to infantry so that it still fills 80% of its kingdom.
- **A promotion needs a reason this turn** (the user, of a Rook made a Dragon King "unnecessary, in danger, and didn't
  really have many choices about where to go": "there should always be a reason, not 'just because I can'").
  `Playable.UseOf` counts only an enemy the promoted piece may take safely this turn, an enemy throne it may reach this
  turn, an attacked ally it newly guards, or a piece freed that reached nothing before; reach on empty cells no longer
  counts, and before the roll nothing is sure. Pinned in `PlayableTest` and the reported positions.

## Asked 2026-12-26

- **Desdemona's converters draw nearer** (the user's reports 32b59836 and f939cd61, "Desdemona still never moves.
  Does she even know she can move the pieces she converted?"). Replayed f939cd61 (game f6faa162): she did move what
  she converted (22 of her 57 moves, 18 by converted Rooks), but her Witnesses went back and forth and, late, she
  passed; a converter's quiet move scored as standing still. *Proposed*, shipped: `Hunting.Converges` in Desdemona
  (`FamilyBot.ConvergeStep`, one a step), on arena 116 (medium, 200 games: 73%, 95% from 66.5% to 78.7%, against
  her as she was); the large arena was dropped, its games too slow to finish. Since 2027-01-01 every bot counts it
  (the user: "All bots should know how to use converters"), and a conversion no longer counts against it (report
  0deea495, game 68cc959b: converting Red's Cannon cost her some seventy steps, the next enemy far off, so she moved a
  Pawn instead).
- **Area control** (the user: "prioritize developing moves and area control since that seems very sorely to be
  missing"; reports aff40b96 and c462e3ed). Found: on the large board nothing weighed reach; mobility weighs none
  everywhere in Grand Legions. *Proposed*, built: `Hunting.Controls` (`Appraisal.Control`), pinned on both reports,
  behind challengers `sage-controlling`, `tactician-controlling` and `metis-controlling`; the rest in the backlog's
  "Area control".
- **Not a bug: Red's Pawn and the Amazon** (report c7bbbc58: "Why did red use a pawn to block the green amazon
  instead of just using a different pawn to take the green amazon?"). Red, Musashi, plays Shogi Pawns, which take
  only straight ahead; none attacked the Amazon. The user: "Your right. My mistake."

- **The piece a seat saves, saved for certain** (from the backlog's "Sage's King flees rather than take a free
  piece", report 8d8fc4f7: Naresuan fled with its King rather than take Green's Dragon Horse beside it). *Proposed*,
  built: `Hunting.SavesSurely`, under which the one piece a seat moves first to save counts as saved for certain, as
  a deliberate move, open at every turn (rules.md §4), always may move it, not only as likely as its dice. Pinned on
  the game; behind challenger `sage-saving-surely`.
- **Bait for a conversion** (the user: "bots should consider sacrificing some of these as bate so that they can use
  other pieces to perform the conversions"; and of the ways: an ally's piece as bait, or Desdemona's piece as bait
  for an ally's capture, "that is also good", a conversion only "if Desdemona has multiple pieces there ready to do
  the conversion"). *Proposed*, built: `Hunting.Lures`, under which a piece of the team that an enemy could take
  counts as guarded by a converter of the team that could then convert the taker where it lands, a retaker risking
  nothing (`Careful.ConvertingRetakers`), so that bait cheaper than its taker costs nothing. The conversion follows
  the rules, never with an ally's pieces. Pinned on a board set up from game 499eaacf; behind challenger
  `desdemona-luring`, which converges too.
- **The Witness's kin's eye, seen** (the user: "in principal, I like adding the eye to the pieces they move like but
  in practice the eye is too close to the border and too small to see clearly even on my 24 inch screen").
  *Proposed*, built: the eye is twice as wide, drawn unshrunk at the piece's upper left, well inside its rim, over
  the piece it moves as, outlined and pupilled in the piece's own colour so that it stands clear of what it
  overlaps (`PieceStyle.EyeBadgeOf`). Only the look changed.
- **A folder for probes** (the user: "Would it be possible for you to create a specific directory where you create
  temporary probes and I can give you permission to delete files which are in that directory"): `tests/**/Probes/`,
  ignored by git, and `scripts/delete-probe.py`, which deletes only untracked files there
  ([local development](contribute/local-development.md)).
- **A converter's partner is a piece of its own army** (the user: "We allow conversions when the other piece is not
  an Othello piece, but it must be a piece of the same color. It only needs to be an Othello piece on both sides when
  you are trying to convert a leader"; "conversion should not work between 2 color-mismatched pieces even if they are
  allies"). `Careful.ConverterSteps` already counted any other piece of Desdemona's army, and no ally's, as a
  converter's partner; now pinned on game 499eaacf, where a piece of hers beside Ragnar's Swedes brings a conversion
  nearer and the same piece of her ally's does not. Still behind challenger `desdemona-converging`.
- **The Witness's kin's cards and icons** (the user: "Some of their cards have very verbose texts. Also some of their
  illustrations are confusing. In particular, Herald's illustrations looks like illustrations for a heavy, not for
  artillery. Also, their icons are too similar ... the icons for almost all the othello-piece non-leaders look almost
  the same even though their movement is (or should be) quite different"). *Proposed*, built: the card's conversion
  text cut from some 120 words to 50, the full rule left to [pieces.md](grand/pieces.md); each kin drawn as the piece
  it moves as, with a small eye for conversion (the Preacher the Queen, the Pilgrim the Knight, the Friar the
  Chancellor's Rook and horseshoe, the Herald a cannon, as the artillery it is). The Herald's move and price stay as
  they were (the user: "I was complaining about the illustration!").
- **Hard, by game and size** (the user, of too many bots offered as hard: "I'm doubtful that Philidor, Pythia, or Argus
  are hard instead of medium. Maybe you should set the bar for hard around 50"; then "Maybe we need a different
  interpretation of hard depending on game and board size", naming the bots worthy of hard at Chaturaji 2027 and at
  each Grand Legions size). *Stated*, built: each ruleset its own mark, halfway between the weakest bot named hard
  there and the strongest left out: in TrueSkill as the leaderboard shows it, about 48 for Chaturaji 2027 and Grand
  Legions large, 39.5 for medium, 32 for small (`BotCatalog.HardMarks`). Easy stays 200 Elo below Solomon.
- **Points for a conversion** (the user: "Maybe there should be some points awarded, but not sure whether it should be
  equal, more, or less than capture ... Open to suggestions"; half suggested, "Agreed."). *Stated*, built: converting an
  enemy's piece scores half what taking it would, rounded down, besides any throne bonus; a retired seat's, nothing.
- **The Herald's diagrams** (the user: "both its move and capture diagrams were poorly representing its movement
  possibilities"; a redraw suggested, "This sounds like the correct solution"). Built: a converter that slides (the
  Herald, the Preacher, the Friar) is drawn converting at the end of a two-cell slide, the cell passed marked, not one
  step ahead. Its move is as it was; new Othello pieces only to make conversion more playable, never to mend a card
  (the user: "not to fix confusing or misleading card texts and illustrations").
- **Training Pythia** (asked whether Pythia should be trained too, the user: "Yes"). *Proposed*, built: the runner's
  `--network` plays Pythia by the network as well as Athena; `scripts/pythia-rounds.py` plays her against Sage by the
  newest network Athena's rounds have learned, keeping the games beside Athena's, so that the network learns from
  Pythia's searches; the background run plays a round of 8 games of it for each ruleset each cycle, before Athena's.

## Asked 2026-12-25

- **Yossarian's untaken Zebra and Grasshopper** (reports 6049b5c9 and dc6b30d7, game 17084401, Grand Legions large:
  "Why didn't Yossarian take the Zebra?"; "Why did Yossarian ignore the grasshopper which already took one of its
  pieces?"). *Found* (replayed at each of Red's decisions): no move of Red's could take either. Red's army is all
  Cannons and a Janggi General. A Cannon takes only over exactly one screen, never beside it, and a Janggi Cannon never
  over another Cannon. The Zebra on k5 stood beside Cannons on k4, k6 and l5, and the Grasshopper on k1 beside those on
  j1, l1 and k2. Every capture Red had to hand is listed by the replay, and neither piece is among them. On action 33 Red
  had two of its pieces attacked and could save one: it moved the Cannon the Amazon attacked on k6, and the Grasshopper
  took the one on k3. Not a fault of the bot. It is the purist army's weakness: an enemy beside a Cannon is safe from it.
- **Yellow and Green out of the game** (report 32b59836, same game, action 189: "Why are yellow and green both staying
  out of the game?"). *Found* (replayed): by action 189 Green (Desdemona) had moved its own Witnesses twice. Its 17
  Witnesses and its Evangelist still stood in its corner. Its other moves were made with Black's pieces, which it
  commanded. Yellow (Equus) had moved 15 times, 9 of them with one Dragon Horse and 5 with Red's Cannons. Its army
  still stood in its corner too. It is the open row *Commanding an ally's army*: a bot given command spends its ally's
  pieces and keeps its own back. Added there, with this game.
- **Bots not offered as they should be** (reports 55ae23ef and 5db270b7, the lobby's warnings). The bots listed are
  those pinned in `GameApiTest.GradesNotYetBorneOut`, whose ratings do not yet bear out the grade they were built for.
  This is known and tracked in *Bots rated below their built grade*; each comes off the list as its bot is fixed.
- **The background run, and training the other AI** (the user: rename the "overnight" script, "a perpetual
  background process which should be both holding tournaments and training AI (or at least Athena... I think there
  is still an important gap for training the other AI"; then "I'll take all your suggestions, including renaming the
  folder, adding the step, and tuned weights that are self shipping"). *Stated*, built: `run-in-background.cmd` runs
  `scripts/wsl-background.sh` (were `train-while-idle.cmd` and `scripts/wsl-overnight.sh`), its status told by
  `scripts/wsl-background-status.sh`, its folder `artifacts/background` (moved from `artifacts/overnight` on its
  first start, nothing lost). The gap: Athena's networks shipped by themselves, but Sage's weights, which Sage,
  Tactician, Metis, every family bot, and Athena and Pythia wherever they have no network play by, were last tuned by
  hand on 2026-12-03, and Grand Legions large had none. Each cycle now tunes them too, after Athena's rounds
  (`scripts/sage-rounds.py`): a pass of `--train` from the weights shipped, then the tuned weights weighed against
  the shipped ones over 400 games (the runner's new `--weigh`), and shipped into `src/Bots/Zaturnava.Bots/Weights`
  only if they win clearly (by more than twice the square root of the games won or lost, as a nudge is kept).
- **Othello pieces for every class** (the user's report bf4f745c, game 146423db: "at least one othello-piece for each
  class (e.g. heavy, artillary, cavalary). If/as they are not leaders, like the witness they should only be able to
  convert immediately adjacent pieces ... they should be priced as strong pieces; I leave the particulars of their
  movement and exact pricing to you"). *Proposed*, built: the Witness's kin, each converting one piece next to where
  it lands, never a line, and taking nothing: the Preacher (heavy, sliding any way, 26), the Pilgrim (cavalry, leaping
  as the Knight, 7) and the Herald (artillery, sliding as the Rook, 13), priced by the sheet's columns, promoted in
  the field into the Evangelist, as the Witness is. Desdemona deals them (the user: "Desdemona isn't using them").
  Each is dealt in the tier its price falls in (the user: "if Pilgrim is 7, it should be core, not strong ... the
  tier should follow the price"): the Pilgrim core, the others strong. And a second heavy, the Friar (the user:
  "another heavy othello-piece with a price around 21 so Desdemonia might afford a second heavy; you can decide the
  appropriate weaknesses"): it moves as the Chancellor, never sliding diagonally as the Preacher does, at 21, strong.
  Othello's army no longer sets the budget recommended, as Fairy's does not (the user: "I don't think Othello should
  be driving prices. Like the Fairy Chess, there is no tradition to uphold"): the budgets stay 129, 137, 211 and 171,
  and an Othello army is balanced across its classes only as far as its heavies fit.

- **An Othello piece's field promotion** (the user: "The field promotion for an othello-piece who spends long enough
  on the throne should be to an Evangelist instead of a General"; and "the new othello-pieces which you are creating
  should also promote to Evangelist"). *Stated*, built: an Othello piece that has stood its turns on a throne may
  become an Evangelist, not a Silver General (`FieldPromotion.ConvertersInto`), scoring as a leader entering the
  throne. It holds for every converter the rules name (`Chaturaji2027Variant.Converters`), so for the new ones too
  once they are added there, as they must be to convert at all. A saved game in which a Witness took the Silver
  General no longer replays, as with any rule changed in place.
- **Equus and Yossarian** (the user: "New Bot: Equus. Under the hood, Equus should have a strong bot (e.g. Sage). His
  army should be entirely horse related pieces (e.g. Horse, Knight, Zebra, Knight Rider, Dragon Horse). Not sure which
  piece(s) should be available for his leader"; and "New Bot: Yossarian. Army is Cannons"). Built as family bots, as
  Desdemona is: Sage's play, its army drafted and dealt of its family's pieces only. A family may now be of no one game
  (`GrandPiece.Themes`, `PieceGuide.Themes`). *Proposed*:
  - **Equus**, the horse purist: the Knight, Shogi Knight, Xiangqi Horse, Knightrider, Zebra and Dragon Horse, led by
    the Fairy General, the one leader that leaps as a Knight does. Not the Chancellor, Amazon or Dragon Bishop, which
    leap so too but are named for no horse.
  - **Yossarian**, the cannon purist: Xiangqi's and Janggi's Cannons, led by those games' Generals. On a board that
    deals no palace-bound piece, any leader the board deals, as Sun Tzu's and Yi Sun-sin's armies are. Not the
    Grasshopper, which hops but is no cannon.
  - Both built hard, unrated until the rating job has rated them.
- **The cannon in the corner** (report 9bbd92aa, game 146423db, Grand Legions large: "Shouldn't Green have been able
  to use the edge to convert the cannon in the corner? And shouldn't black have known that to avoid it?"). *Found*
  (replayed): Black's Janggi Cannon stood on l12 (143) from action 155 to 163, beside Green's Witnesses on k12 and,
  from 160, k11; no move or conversion of Green's would convert it. Not a fault: Black (Sage) and Green (Desdemona)
  are one team, seats 0 and 2, and only an enemy is converted. Against an enemy, a Witness stepping to k11 would have
  converted it by the corner.
- **A Turkish Man to j6** (report a504d099, game 146423db: "red should have moved a Turkish man into J6 to set Yellow
  up to take a Witness on its next turn"). *Found* (replayed at Red's decision, action 43): the Turkish Man from k6 to
  j6 was Palamedes' best sure move by Sage's look (−217.1, against −219.5 for most), the Witness on j7 then threatened
  by the Man itself and held for Yellow's Swede to close on j8. Palamedes rolled instead, on every seed: its Checkers
  King (63) was a prisoner, and only the dice free one. It rolled 6, 6 and the King escaped; a fair gamble, so left as
  it is.
- **Men in reach** (report cb1e6922, game 146423db: "Why is red moving its checkers where it can easily be taken by
  black without any other piece ready to recapture?"). *Found* (replayed): Red's Man jumped from 30 to 4 to take
  Black's Turkish Man (8), and Black took it back (Red's Man, 4); Red won 4 points on the exchange, so the bots
  count it as a good one.
- **A hard bar that is no one bot** (the user: "Having Sage as an absolute bar for [hard] disqualifies multiple other
  very strong bots from playing as [hard] and also may become a self-fulfilling prophecy if other bots are not
  competing in [hard] games any more"). Hard was within 200 of the strongest bot rated at a ruleset, so whichever bot
  topped it set the bar: on the medium board only Sage (2614), Tactician and Naresuan were hard, Oberon (2410),
  Yi Sun-sin, Sun Tzu, Philidor, Metis, Pythia, Musashi and Argus not. And (the user): "the hard/medium/easy
  selection should be matched to whether the user has elo/glicko/trueskill selected, but under the hood we should use
  trueskill to define what these ranges are". Skills are TrueSkill's as it ranks (mean less three deviations),
  counted in performance deviations (β); with each bot's rating sure, as each shipped is for now, a deviation is 200
  Elo. Marks fixed from Random's skill (easy within 3, hard 5 or more above) were tried first, but refitting Chaturaji
  2027 from the overnight run's games of 2026-12-18 showed nearly every bot beating Random almost every game (Echo 198
  to 2, Icarus 200 to 0), which put Icarus and Epimetheus, built easy, among the hard. *Proposed*, the user agreeing
  ("Let's go with your recommendation, though I am a little concerned whether this may allow mediums to play as easy
  or hard"), built: both marks from a middling reference bot, Solomon (`BotGrading.ReferenceBot`), rated in every
  ruleset and built for no grade: hard one deviation or more above it (winning about three games in four against it),
  easy one or more below; medium between, about as wide as before, so that a middling bot stays medium. Every bot is
  medium where Solomon is not rated. An unconfirmed rating no longer moves anyone's grade but its own. Built grades
  not borne out: 12, was 14. The New game dialog already shows each grade's bots by the system the viewer
  chose. Left, in the backlog row "Bots rated by TrueSkill": each bot's own deviation, so that a bot rated on few
  games is graded by the skill it surely has.
- **Ragnar: set up custody** (report fa499e68, game b072d22e, action 187: "Ragnar seems to move its pieces randomly
  rather than think about whether it is creating a position which facilitates or tempts custody"). *Proposed*: what
  the bots' team could take next by custody or jump, beyond where a move goes, counted nowhere, so a Swede's move that
  sets up a custody was worth no more than any other. Now it counts among Sage's chances (`Careful.CustodyChance`),
  the mirror of `Careful.CustodyThreat`, at half (`Careful.ConversionShare`), as the enemy moves first: once Black's
  Amazon has taken Ragnar's Tafl King on 108 (game 499eaacf, report de10137f), Ragnar's Swede on 84, which could step
  to 96 and hold it against the Swede on 120, makes half the Amazon's worth a chance; without the Swede on 120, it does
  not. Nothing, unless a piece on the board takes from afar.
- **A lone Witness** (report aa43889f, game 499eaacf, Grand Legions large, action 100: "Either the pieces are too
  afraid of conversion or there is a problem with the algorithm. The Witness moving towards the center of the board is
  just begging for capture and nobody is paying any attention to it... but there is nobody near it to help with any
  conversion (which is another bug since it allowed itself to move so far away!)"). *Found* (replayed): the Witness
  stood on 89, beside Ragnar's Swedes on 88 and 87. Over the last 60 decisions neither Ragnar nor Palamedes had a move
  that took it: custody on it needed a Swede on 90, or on 77 and 101, and none could reach 90 or 77; at the report
  Ragnar took Black's Janggi Elephant by custody instead. No fear of conversion held anyone back; none of them plans a
  custody two moves off (the row "Ragnar: set up custody"). Desdemona sent it there (Witness #39: 116 → 103 → 102 →
  91 → 78 → 89) because she plays as Sage does, and at each of those moves every Witness move, and standing still,
  was worth exactly the same to Sage: a Witness attacks nothing, so neither mobility nor the chances counted it, the
  ruleset's measures weigh nothing on the large board, and what the team could convert next counted nowhere (only
  what an enemy could). Her Witnesses wandered on ties. What each army of the team could convert next now counts among
  the chances, at twice the worth of what it converts, as an enemy's conversion counts, and at half, the enemy moving
  first (`Careful.ConversionChance`). Pinned on the game itself (`ReportedBlundersTest`): the Witness on 89 alone
  counts nothing; with a partner one step from closing the line on the Swedes, it counts.
- **A heavy blind to custody** (report de10137f, game 499eaacf, Grand Legions large: "Black Amazon should have ran
  away while it still had an exit rather than dug in where it could be captured"). *Found*: the Amazon, Tactician's,
  went 15 → 41 → 96 (taking a Swede) → 108, where it took Ragnar's Tafl King (68, against its own 35); Ragnar's
  Swede then stepped from 84 to 96 and held it in custody against the Swede on 120. What threatens a piece counted
  only the rules' attacks, never a custody or a jump, so a piece among Swedes looked unattacked. It now also counts,
  for each enemy army, the most one of its moves could take of the team beyond where it goes
  (`Careful.CustodyThreat`, asking the rules only of moves to or from a cell beside a piece of the team, and only
  where a piece on the board jumps or holds in custody: `IRulesApplying.TakesFromAfar`). Pinned on the game itself
  (`ReportedBlundersTest`): after the taking, the threat counts the Amazon.
- **Palamedes gave up a game its ally's Tafl army could still turn** (report 3ec50558, game f4d14b27, Grand Legions
  large: "Palamedes gave up too soon ... its teammate has a leader and lot of heavies and both of them have the rare
  ability to take multiple pieces at once"). Red, its Turkish King taken on its throne, its team behind 88 to 114
  after 27 actions, proposed ending the game, and every seat agreed. The fix for report fdd33720 counted a custody
  only when the partner already stood beyond the enemy; here no enemy stood beside any of Ragnar's pieces, so his
  Tafl King and fourteen Swedes counted as able to take nothing. A custody piece now also counts as able to take
  when it can reach a cell beside an enemy and another piece of its team can reach the empty cell beyond, each
  within the rounds a team looks ahead (`Ending.TakesWithPartner`). Pinned on the game itself
  (`ReportedBlundersTest`): Palamedes no longer proposes the end there.
- **An end agreed though Othello pieces could still convert** (report e6ec69fa, game 499eaacf, Grand Legions large:
  "Yellow and red agreed to end the game too soon again"). Black, Tactician, proposed it, its team behind 132 to 151;
  Yellow and Red, ahead, agreed, so winning, as bots ahead do. Black judged its team hopeless: what it could hope to
  take back counted only ordinary captures, 14.9 points against 19, and its ally Desdemona's Witnesses, which convert
  and never capture, counted for nothing, as did custody and jumps. What a team may hope to win now counts every enemy
  piece a move would take beyond where it goes or convert (`Hope.WonBeyond`), and a piece that could convert counts as
  one that could take. Pinned on the game itself (`ReportedBlundersTest`): Tactician no longer proposes the end there.
- **Starting points over the recommended** (found 2026-12-23): at the recommended budget a few mixed armies on the
  small and medium boards kept up to 35 points as score, past the starting points recommended (the gap between the
  purists' budget and a mixed army's, and a tenth more: 30 and 25). Each filled its kingdom with as many kinds, so no
  piece could rise, and cheap draws left a few points past that margin. The margin is now the few points an army may
  be left (`QuickArmy.FewLeft`, 10) rather than a tenth: 37 small, 32 medium, 48 large, 38 custom.
  `QuickArmyTest` holds every quick game to them again.
- **No rule editions** (the user: "Why are you still talking of rule editions? I thought we agreed you would use
  feature flags and not use editions which are like flags that never get removed?"; "Please do the cleanup"). Gone:
  `GameState.Edition`, `Scenario.Edition`, `ScenarioStart.Edition` and the "edition" argument a deal recorded, the
  `edition` parameter of `IRulesApplying.Deal`, the scenarios' `edition` field, and every test setting one. A game
  stored with an "edition" argument still loads, the argument ignored (a test). The docs state the rules as they are,
  dated where history helps, and pieces.md's "Editions" section is now "Rule changes": rules change in place; a
  short-lived feature flag only if a report could not otherwise be understood.
- **A Rook captured in place though not hemmed in** (the user's report 6387f69a, game b072d22e, action 233: "I just
  watched Red capture a black rook as allegedly being hemmed in, but it was not hemmed in"). *Found*: Red's Turkish Man
  and Draughts Man stood on the two diagonals of the Rook inside the board, on its edge, which closed its diagonal ring
  as the rules then stood, though the cell beside it was empty. *Done*: the user chose (open question, answered
  2026-12-25) that a Checkers ring hems in only an enemy with no move of its own to an empty cell next to it, and then
  that the same holds for every take without moving ("we need comparable rules for Tafl and Othello pieces which can
  do moveless captures and conversions"): Tafl's captures in place and Othello's conversions without moving too
  ([pieces.md](grand/pieces.md)).
- **Desdemona converting allies?** (the user's reports dd645e2e and 82a5943d, game b072d22e: "I never saw them get
  surrounded, so I'm not 100% certain they should have been converted"). *Found*, replaying the game: each conversion
  was by the rules, none needing a ring: at action 69 a Witness stepped next to a Turkish Man against the board's edge;
  at 161 a Witness stepped next to a Swede, another Witness beyond it; at 192 Green's Swede, itself converted, closed a
  line from a Witness through a Draughts Man. The Swedes and Men were Yellow's and Red's, walked into reach; the bots
  now fear that (Bots fear conversions, below).

## Asked 2026-12-24

- **Bots fear conversions** (the user, 2026-12-24: "we should have bots which are aware of and try to avoid
  conversions"; "they should fear this more than capture because converts can't escape"). *Done*: the rules tell
  what each army could convert on its next move, by moving (any of its pieces, bringing a converter, a far cap or the
  last support into place) or without moving (`ConvertingOf`); every thinking bot counts the worst conversion each
  enemy army could make of its team as exposed, each piece at twice its worth (`Careful.ConversionCost`, *Proposed*:
  the piece lost, as to a capture, and the enemy's to fight on with). Nothing changes against armies with no Othello
  piece.
- **Just watch: every seat set up alike** (the user's report d6c40662: "When setting up a custom game to just watch
  it is a little weird that the first is supposed to be me. Moreover I can't specify an exact bot for that seat, only
  it's level -- I should be able to specify all four bots and which seats they are each in"). *Done*: while the
  custom game is only watched, the first row says only which seat the player watches from, and every seat, that one
  too, is listed by its name alone, no role, with its strength and its bot, as any other; changing the seat watched
  from changes nothing else.
- **A watched game froze on a capture in place** (the user's report 786a8b62: "This game I created to watch seems
  froze"). The table drew the last move from its two cells, and a capture in place, as a face-off, tells none: every
  page showing the game failed as it loaded, so none asked its bots to play on. *Done*: the page draws only the cells
  told, and the game plays on as soon as it is watched again. And (the user, 2026-12-24: "it might make sense to
  somehow briefly highlight that targeted cell(s) are now vacant/converted") a capture in place now tells the cell it
  emptied, and a conversion the cell it turned, and the board tints them with the last move, until the next; a
  face-off tells (the user: "shouldn't we name the cells of the leaders impacted?") and tints both leaders' cells.
- **Execution renamed capture in place** (the user, 2026-12-24: "we are taking captives, not killing them"; "'capture'
  offers the most clarity and offers the best consistancy. We can include the prepositional 'in place' when needed
  for clarity, but the UI should prefer being concise when this is unambiguous"; no outside bots to keep the old name
  for). *Done*: the action is `capture` (`CaptureAction`; the games kept renamed by the migration
  `RenameExecuteToCapture`, the user: "the extra/branching logic seems likely to be more overhead than value"), the
  event `PieceCapturedInPlace`, the rules' `InPlaceCapture`, the turn's `GameState.InPlaceCaptors`. The
  button reads "Capture Yellow's Horse on d4, hemmed in: no piece moves", the log "Black's Horse on c3 captured
  Yellow's Pawn on d4, hemmed in.", the card "Capture in place: takes a surrounded enemy without moving".
- **Othello: converting by the edge, leaders, and without moving** (the user's report 4cbdd80b, #759; the rules
  answered 2026-12-24, [pieces.md](grand/pieces.md#converting-by-the-edge-converting-leaders-and-converting-without-moving)).
  *Done*: a line runs from an Othello piece to its far cap, another piece of its player's or the board's edge; what
  else it needs, counted in Othello pieces about the line, follows the table: one piece against the edge, nothing; a
  longer line, an Othello leader converting and one more beside it; a line holding a leader, an Othello leader
  converting and an Othello piece closing it, or else one Othello piece beside it and one more for each leader with
  none beside it (the user, 2026-12-24: "increase the number of othello pieces by one for each leader who doesn't
  have an Othello piece immediately next to him"), an Othello leader beside it counting one fewer; a Witness
  converting a leader by what stands opposite, each other edge at the leader standing for a piece beside it; and
  against the edge, a line in its own kingdom one more. A move converts a line only if it brings the last piece the
  line needs (`Conversion`): an enemy that steps in between is safe until the Othello player chooses the new action
  `convert` (`ConvertAction`), a single piece converted where it stands, with a die that moves the converter's kind, or the turn's move without dice, a leader with one more Othello piece beside
  it; no cap on how often. A leader converted on a throne scores as if taken there: 2 on its own, 1 on another's (20
  and 10 in Grand Legions; `LeaderConvertedOnThrone`). A seat whose leader is converted carries on, as if that leader
  were captive (the user, 2026-12-24: "The game has no special provisions for a player without a leader"). The cards
  tell all this. Tests: `OthelloConversionTest`, every row and rule;
  `ApplyLegal_WhenAWitnessHoldsAnEnemyAgainstTheEdgeInItsOwnKingdom_ConvertsItWithOneMoreWitnessBeside`, on the small
  board; the log's line and the action's label.
- **Capture on a foreign throne** (the user, 2026-12-24: "Is there no bonus for capture on a foreign throne? That
  seems like a gap"). *Done*: taking a leader on any throne but its own scores 1 more in Chaturaji 2027, 10 in Grand
  Legions (`foreignThroneCaptureBonus`), logged as "Black took that Raja on Yellow's throne (+1 more)". A game the
  bots played and the tests keep ends one point higher for each of the captor's team. Tests:
  `Apply_WhenTakingARajaOnAnotherSeatsThrone_ScoresTheForeignThroneBonusOnTop`, the log's line.
- **Server tests that time out** (the user, 2026-12-24: "This sounds like some tests may be defective by design.
  Except perhaps some critical e2e tests, I don't think tests should need to rely on external servers"). None did:
  each test class hosts the server in the test process. Why they timed out, five or six of them on every full run
  since 2026-12-23, and the Windows CI job with them: listing the bots asked every ruleset which games its pieces
  come from, which the family bots found by drawing every piece's moves, once for each ruleset, but each test server
  holds rulesets of its own, so each spent three and a half seconds on it, some forty of them at once as the run
  began, and simple requests waited past the client's hundred seconds. *Done*: a ruleset tells its pieces' games from
  their guides, without drawing (`IRulesApplying.Families`); a test server's first catalogue took a quarter of a
  second, not five, and the server tests 45 s, not two and a half minutes. And the test servers play no bots in the
  background unless a test asks (`ZaturnavaServer`). Tests:
  `RulesApplyingTest.Families_WhenTheRulesetSaysNoOther_AreThoseItsGuidesTell`,
  `Chaturaji2027VariantTest.Families_WhenTheVariantTellsWhereSomeKindsComeFrom_AreThoseGamesAlone`, and, on the real
  catalogue, `GrandLegionsRulesTest.Families_WhenOfEachQuickGame_AreThoseItsDrawnGuidesTell`.
- **A chain of jumps drawn as the piece jumps** (the user's report e042adc7, #786: the Turkish Man's card "seems
  sometimes to illustrate checker or draught pieces taking orthagonally instead of diagonally"; 2026-12-24: the
  Turkish pieces' diagrams showed them "capturing diagonally", and "We REALLY need to ensure the illustration,
  including the animations, are clear!"). Why: the card's "Chain of jumps" example was one fixed drawing for every
  jumping kind, two diagonal jumps, so the Turkish pieces, which jump only orthogonally, were drawn jumping as the
  diagonal Men do; and its second jump landed two cells straight ahead of the first landing while the piece it took
  stood diagonally, on no line between. *Done*: the example is drawn from the kind's own jumps
  (`PowerDiagrams.ChainOf`): its first way, ahead and to the left first, then a second way that turns, each piece
  taken halfway along its jump; the Turkish Man and King jump straight ahead, then to the left, the diagonal Men ahead
  to the left, then to the right. Test:
  `GrandLegionsRulesTest.GuideOf_WhenAKindJumps_DrawsItsChainAlongTheWaysItJumps`.
  The Turkish pieces keep execution (*Stated*, [pieces.md](grand/pieces.md#jumping-and-custody)).
- **What an army has to share, by kind** (the user, 2026-12-24, of the one-leader rule: "two other pieces or fewer"
  "really depends on what the pieces are. A shared heavy or artillary which can be moved by both players ... is
  incredibly powerful. Or sharing infantry in a pawn race could make the difference"; "its a different story when all
  the pieces left are weak, far from promotion"; "unless the board is crowded"). *Done*, *Proposed*: a second leader
  is made for an army with little to share (`Playable.HasLittleToShare`): no heavy, no artillery (the rules now tell
  a bot which kinds are, `IRulesApplying.IsArtillery`), no piece within two steps of its promotion; and, on a board
  at least half full, no piece at all. Tests:
  `ReportedBlundersTest.SplitsCommand_WhenAnArmyLeftWeakPiecesHasOneWorthSharing_HoldsThePromotionBack` and the
  little-to-share case of `SplitsCommand_WhenASecondLeaderWouldBeOfUse_DoesNotHoldThePromotionBack`.
- **No leader made only to be taken** (the user, 2026-12-24: a team with no leader making one "really also needs to
  depend on whether the piece is likely to survive capture, otherwise you are just giving the other team points").
  *Done*: a promotion that wins command is no longer timely while an enemy would attack the piece, unless a piece of
  the team guards its cell (`Playable.Use.IsGuarded`: the user of Naresuan's, 2026-12-04, "a good move since his
  piece is well protected", still offered). Left, in the backlog: which leader, a throne within its reach, promotion
  to escape a hire, and reach lost by promoting.
- **No piece let defect** (the user's report c41ee099, #738, game 81ff27f3: "Why did Yi Sun-sin let it's horse
  defect? It had many chances to move the horse but ignored them!"). Green's Xiangqi Horse stood its 20 turns on 96, in
  Yellow's kingdom, taking nothing, and Yellow took it in; no bot knew a piece's stay counted, and none of the Horse's
  moves left the kingdom in one step. *Done*: the rules say how long a piece may stay and in whose kingdom a cell is
  (`IRulesApplying.DefectionTurns`, `DefectionHostOf`); in the last quarter of a piece's stay a bot plays its moves
  out of that kingdom, or taking a piece, or, if none does, nearer the kingdom's edge (`Playable.Undefected`); but
  weighed among them, as more may be at stake (the user, 2026-12-24: "it might be better to let a pawn defect than to
  allow some other piece to capture all your pieces or miss the opportunity to capture a rook"), any capture of a
  piece worth more than the one due to defect, and any move of a piece of its own, attacked, worth more. And the log
  warns, twice a stay, not every turn (the user, 2026-12-24: "the log should also include warning when pieces might
  defect soon, but don't spam the log"): when a quarter of the turns are left (two, at the fewest), and on the last
  (`DefectionWarned`). Tests, besides `DefectionTest` and `GameLogTest`:
  `ReportedBlundersTest.Of_WhenAPieceIsAboutToDefect_OffersOnlyMovesTakingItOut`,
  `PlayableTest.Of_WhenAPieceStandsLongInAnEnemysKingdom_OffersMovesTakingItOutOnceItIsNearlyDueUnlessMoreIsAtStake`.
- **No promotion for an empty threat** (the user's report fa689c74, #710, game 55fd7ef0: "Yellow converted its
  rook to a dragon king too soon ... if he takes the green general, a guard will immediately recapture ... and the
  dragon king is worth more than the general"). The Dragon King would have attacked two enemy pieces and reached two
  cells further, unattacked, so the promotion counted as timely. *Done*: an enemy attacked counts toward timing only
  if taking it would not lose the exchange (unguarded, or worth as much as the promoted piece), and further reach
  does not count those cells either (`Playable.Use.Threats`); every enemy still ranks a piece's promotions. Test:
  `ReportedBlundersTest.Of_WhenARookCouldBecomeADragonKingOnlyToThreatenAGuardedGeneral_WaitsWithIt`.
- **A leader made under attack: risk against reward** (the user, 2026-12-24: "How is the leader being guarded?";
  "If a leader can be taken by cheap infantry, that's a different consideration then if the leader will be taken by
  an expensive heavy"; "How large is the point spread and how urgent is it to close that gap?"; "A player might
  still attack even if he/she shouldn't"). *Done*: a guard on the cell is no longer enough. The bot counts what the
  team would lose at worst, the enemy taking whether it pays or not: the leader's worth, less its cheapest taker's
  if taken back, with no guard counted on an enemy throne (`Playable.RiskedOn`). It makes the leader only at no
  loss, or, trailing by a clear lead, for less than the armies it wins command of are worth
  (`Playable.Use.IsWorthTheRisk`). Tests: `PlayableTest.RiskedOn_...`, `PlayableTest.IsTimely_...`,
  `ReportedBlundersTest.Of_WhenAPromotionWinningCommandLeavesTheLeaderAttackedAndUnguarded_WeighsTheRisk`. Left,
  in the backlog: a throne or regency lost with it, and bait made on purpose.
- **A leader attacked: the sure move, not the dice** (the user's report 8632ffcb, #763, game 1ef493d9: "While it
  might seem great that green rolled and captured the red king, it left its green king where it will be captured
  with temp on my black king!"). Tactician, Green, its Raja on 43 attacked by Yellow's Elephant on 41 (Black's Raja on
  19 behind it, down the column), rolled rather than step its Raja away; the 2,2 rolled moved the Horse alone, which
  took Red's Raja. Sage stepped the Raja to 34. Why: Tactician's search weighed the roll's chances above the one
  sure move that mattered. *Done*: no thoughtful bot rolls while a leader it may move stands attacked and a sure move
  takes every such leader out of attack (`Playable.Unrolled`; the bird in the hand). Test:
  `ReportedBlundersTest.Of_WhenItsLeaderIsAttackedAndASureMoveSavesIt_DoesNotRoll`.

## Asked 2026-12-23

- **No leader behind a mask** (the user's report d93a6be4, #721, game 57a383ca, 2026-12-21: "Why did red run its
  general -- which was not threatened -- to a place attacked by a knight rider -- rather than take the green
  courier"; "That was suicide"). Red's General went from 46 to 35, which no enemy attacked, but only because Green's
  Courier on 58 stood in the line of Green's Knightrider on 127; Green rolled, its Courier took on 47 and its
  Knightrider took the General. Why: the bots weighed only the attacks standing after a move, and, of those a move
  opens, only one an enemy taking on the cell itself opens. *Done*: a thoughtful bot no longer moves a leader to a
  cell no enemy attacks yet but one would once a single enemy piece stepped off its line
  (`Playable.Unmasked`), unless the leader is attacked where it stands and has nowhere else to go. Test:
  `ReportedBlundersTest.Of_WhenALeaderWouldStandWhereOneEnemyStepAsideOpensALineOnIt_GoesElsewhere`.
- **One leader to a team** (the user's reports 291081f4 and 0a86cef7, #787 and #790, game 6db8d9d9: Yi Sun-sin,
  Green, made its Guard a Silver General while the user's Black had its leader, and later, regent of Black, Black's
  Knight a Gold General: "Green is still prematuraly promoting guards to silver generals, breaking coordination
  between pieces"). The user (Stated): "Intelligent bots _really_ need to take advantage of the improved
  coordination and tempo which comes with having only one leader on the team"; and "it isn't ALWAYS bad for a player
  to have multiple leaders, it's just a rule of thumb". Why: a promotion was timely if it gave an army of the team
  back its leader, though that army was its ally's to command. *Done*: a thoughtful bot no longer promotes a piece
  or lets one escape so that a leaderless army of a team led already gets a leader of its own
  (`Playable.SplitsCommand`), unless nothing else is left; and giving an army its leader back is no longer reason
  enough to promote. *Proposed*, from the user's exceptions: it still does so when every leader the team has is
  attacked ("good to have a replacement ready"), when the new leader then attacks an enemy piece and is attacked by
  none ("you can attack and hopefully capture"), or when the army has two other pieces or fewer to share. A team with
  no leader still makes one. Tests: `ReportedBlundersTest`
  (`Of_WhenAPromotionWouldGiveATeamLedAlreadyASecondLeader_WaitsWithIt`, on both reported positions;
  `SplitsCommand_WhenASecondLeaderWouldBeOfUse_DoesNotHoldThePromotionBack`, on each exception).
- **Dormant games stay dormant** (the user's report 989d89de, game 51671a0b: "It says it is my turn to move, but I
  can't actually do anything"; then the lobby frozen, `api/players/me/awaiting` failing with 500 after 46 seconds,
  `api/catalog`, `api/signin` and `api/players/me` 19 seconds each). The user (Stated): "The server should not have to
  play/replay games just to list them"; "IF A GAME IS NOT RECEIVING REQUESTS, I EXPECT IT TO BE DORMANT". Why: the
  list of games waiting for a player replayed every game they held a seat in, from its first action, at each look
  (about a dozen long Grand Legions games), and the clean-up of abandoned games did the same; and every read of a
  game replayed it again, though nothing had changed. *Done*: who decides next, already saved with every game, is
  what the waiting list and the clean-up read, a game replayed only if saved before that was kept. The last state of
  each game is kept in memory (`ReplayedGames`, at most 256 games), good while the game's saved version is the one
  kept. A move carries the game on from it, its new actions alone applied (`GameSnapshot.Continued`; the user: "Why
  can't the system just pick up the game's last state from a cache and move?"), so a game is replayed from its start
  only the first time this host reads it after starting. The face-off a person may call in a game that pauses for
  them is carried on the same way, from the board before and after each new action (the user: "You just need to
  check the current state of the board"). Tests:
  `GameServiceTest` (`Awaiting_WhenAGameWaitsForThePlayer_ListsItAsSavedWithoutReplayingIt`,
  `Get_WhenTheGameIsReadAgainAtTheVersionSaved_GivesTheReplayKeptWithTheRecordRead`), `ReplayedGamesTest`,
  `GameSnapshotTest.Continued_FromTheGameAsItStoodBefore_StandsAsTheGameReplayedFromItsStart`.
- **Heavies the commonest of the three** (the user's report aeb69ea7, #781: "Every time I play as black, I only get
  two heavies where most of the other armies get three or four"). The seat played no part. A mixed army's aim gave
  the remainder of the heavies, cavalry and artillery to artillery, and drew the heavies in a random order, so a
  tight budget squeezed them: dealt 400 times on the large board, 2.5 heavies to 3.0 artillery. The user's rule
  (Stated): "Dividing evenly between heavies, cavalry, and artillary should mean that heavies come up as often as
  cavalry or artillary. Okay if _sometimes_ there is more artillary, but that should only happen 33% of the time. To
  the extent they aren't actually equal, err on the side of heavy being the most common of the 3"; and for the fill,
  "aim first to fill 80% and then if there is leftover budget, use it to fill the other 20% ... first fill this 20%
  with heavies, cavalry, and artillary and then only more infantry if those can't be afforded (also remembering the
  minimum of 1 leader per 20 pieces)". *Done*: what does not divide by three goes to the heavies first, the next to
  the cavalry or the artillery alike (an army draws which once); the three are drawn a round at a time, the heavy
  first. Past the 80%, the fill adds a leader if one is due, else the class of the three the army has fewest of
  (heavies on a tie), then infantry, and one of the three it has more of only when nothing else fits. Measured, 400
  mixed armies each: large 3.00 heavies, 3.00 cavalry, 2.78 artillery, artillery over heavies in 0%, cavalry over
  heavies in 4%; medium 1.00 / 0.98 / 0.97; small 1.00 / 0.53 / 0.46. Fairy armies on the large board, whose heavies
  are dear and whose budget is set aside, still get 2.2 heavies to 3.0 cavalry. The custom board's recommended
  budget falls from 179 to 171, its purists' aim needing less. Tests: `BalancedDealTest` (on the real catalogue,
  300 armies a board), `QuickArmyTest`, `WeightedDealTest`, `QuickDraftTest`.
- **Quick game simpler, and Just watch in Custom** (the user's report f448e6b9, #776: quick "doesn't need to offer
  custom board sizes or toggling the use of unconfirmed bots. If a player cares about such minute details he/she
  should go to custom. Keep 'Just watch...' here ... add 'Just watch...' to custom"). *Done*: Quick lists the
  standard sizes alone and no board inputs, a board of one's own set under Custom standing there for the standard
  size nearest it, as its bots are rated (`GameStarter.RatedAs`), and kept for Custom; no unconfirmed-bots choice,
  quick games offering them as medium, the default. Custom's "You play" row has a Just watch box: a bot of the
  strength chosen (medium, unless chosen) plays the player's seat too, counted against the other seats' strengths,
  and the player watches, free to take any seat over.
- **No sign-in choice without open seats** (the user's report 82b9efdc, #777: "If a custom game is being created
  without seats for other players, we don't need a tab/dialog to customize whether those other players must be
  signed in"). *Done*: the Players tab shows only while another seat is left for a person, and "Signed in only"
  applies only then.
- **A heavy promotion vetoed by a small fork** (the user's report ceaf381a, #771, game 072e46e1, Grand Legions large:
  "Why hasn't yellow moved its draught man into the promotion zone and promoted to a heavy?"). At action 387, Yellow's
  Draughts man (converted from Black) could step 14 to 3, Black's back row, and promote into Red's captured Manchu
  Chariot, worth 24. Tactician rolled instead, threw 4 and 2, and the man could not move; Sage moved a Courtier. Why:
  `Use.IsTimely` counted any rise in the team's exposure as the promoted piece attacked; on 3 the Chariot stands
  forked with Red's Giraffe, worth 4, by Black's Grasshopper, and Red moves before Black, so the exposure rose from 7
  to 10 and the Chariot was dropped, only light promotions left. *Done*: a rise counts only if it is at least what
  the promotion gains (the promoted piece's worth less the promoting piece's); a promoted piece an enemy moving first
  attacks still counts attacked, as before. Sage and Tactician both now step the man to 3 (three seeds each); tests
  in `ReportedBlundersTest` on the real game (Histories/072e46e1.json, kept with `fetch-histories.py --report ID
  --test-history`, new).
- **No Raja in Grand Legions** (the user's report 0a266207, #766: "there is no 'Raja' in Grand Legions"). *Done*: the
  log, the retire button and the retired-team endings name the ruleset's one kind of leader if it has one, the Raja,
  else say "leader"; a throne entered or taken on names the piece itself.
- **Amber's key changing with "Confirmed only"** (the user's report c899d8ba, #761: "the overly verbose text for
  unconfirmed scores changes when 'Confirmed only' is checked"). The box leaves out outside bots only; server bots'
  amber stays. *Done*: the key's amber line is short and always the same, "Unconfirmed: it may change", its full
  meaning for each kind of bot on hovering it, as on each rating.
- **The swap drawn as a capture; gone with lifts** (the user's report 30802921, #773: "It looks like a black piece
  capturing another black piece rather than swapping with a green piece. Also, why should the 'Swap' button disappear
  when the 'With lifts' checkbox is checked?"). *Done*: the swap's ally is drawn in the ally's colour, going where the
  piece was as the piece goes where it was; a piece's lifted moves, and its moves in a palace, are drawn with its
  special powers beside them, as its card's are.
- **Cards too verbose** (the user's report ed8c0cae, #758: "We don't need history or examples, just description, and
  then let the illustration provide the example"). *Done*: every special power is told as its rule alone, with no
  examples and no game it was inspired by (the card's From line says that); berserk is told only as a drawback.
- **Finishing a draft raises a piece into a leader with the throne taken** (found 2026-12-23, QuickDraftTest, a
  kingdom of 15, an infantry piece on the throne, every class its share, one square free, 500 points left: the fill
  bars leaders while the throne holds another piece, but spending what is left raised the piece added into a leader
  off the throne). *Done*: no piece rises into a leader while the army has none (QuickDraft.Spent); the test runs the
  position with 500 points left and with no more than the piece added costs.
- **Stale actions told as such; refusals logged** (the user's issues #769, "make it straightforward for an automated
  client to recognize that its view is stale, fetch or use the latest state, and select another action without having
  to guess what went wrong", and #770, "add structured logging for refused action submissions"). Nothing logged a
  refused action: the refusal handler answered it, and ASP.NET logs no exception a handler answers. *Done*: an action
  may carry the version it was chosen in; a refusal of it says why in a word (stale, not-legal, not-your-turn,
  already-taken, paused, malformed), the game's version now and the actions legal now, over HTTP as the problem's
  extensions and over MCP in the tool's error; and each is logged once, at Information: the game, the seat, the
  action's kind, why, both versions, and HTTP or MCP, never a token. Validation is as it was.
- **A purist's heavies, cavalry and artillery uneven** (found 2026-12-23, the user's game 534bf3c7 dealt now: Yi
  Sun-sin, the Janggi purist, on the large board at 211, dealt 5 Chariots, 2 Cannons, a Horse and an Elephant beside 8
  infantry; the user: "The dealing needs to be balanced in terms of class pieces, tiers, and individual pieces").
  *Done*: once the kingdom was full, the budget left was spent raising pieces, some into dearer pieces of another
  class, held only above the 80% aim's counts (2-2-2 and 8 infantry), not the filled army's (3-3-2 and 9): a third
  Horse and a ninth Soldier rose into Chariots. Each class is now held at what the filled army has, so the surplus
  rises within its class. BalancedDealTest checks the user's game, and 60 armies of every family and mixed on the large
  board at the recommended budget: the three classes within one of each other, infantry half or more. Without the fix
  it failed on the user's game and on Shogi.
- **King (Turkish) dearer; Pawn (Western) strong** (the user: "74 looks very low considering how fast it can move and
  its ability to capture multiple pieces in a single turn. It certainly should be higher than King (Draughts) which
  can't get to half the board ... probably rare"; "I'm not clear why a Pawn (Western) is expected to be more valuable
  than a Man (Turkish); or why Pawn (Wester) is rare but Witness is strong when they are both 8... I would think they
  should both be strong"). *Done*: the King (Turkish) 82 (powers +13: +5 the chains, +8 the whole board a d4 reach
  hides), rare; the Man (Turkish), whose premium follows that King, 8; the Pawn (Western) strong. No edition, as a
  price or tier changes no game kept. A strong pawn drawn more often raises what the mixed army needs, so the small
  board's recommended starting points fall from 31 to 30.
- **The pieces sheet, simplified** (the user: "your headers have become insane"; "We can remove unused and redundant
  columns to simplify the spreadsheet"; "reorder them to keep related information together"). *Done*: short headers,
  their meaning on a new Columns sheet; the columns restating the movement (moves orthogonally, diagonally, jumps,
  directions, speed) and the unused distance to promotion dropped; the rest grouped as the piece and its moves, its
  promotion, its value's parts, its price and tier, its lifts ([pieces.md](grand/pieces.md)).
  `set-pieces-cells.py columns:` reorders and drops columns, moving formulas, names, comments and formats with them.

- **Checkers and Draughts, side by side** (the user, 2026-12-23; edition 39). *Stated*: "rather than complete
  replacing the old checker pieces with more power pieces (as you just did), we actually want to suppliment them, so
  we have two infantry: (Cheap) Standard Man who cannot capture backwards; (Core) Backward-Capturing Man who can
  capture backwards ... and two leaders: Standard King - can move both backwards and forwards (like before); Flying
  King - can move over multiple squares and capture over distance"; "Standard Man and Backward-Capturing Man, when
  eligible for promotion to King can be promoted to either King"; "Palamedes, the checkers purist, can use any checker
  piece"; of the Flying King's tier, "evaluate whether that makes sense if the piece is given a price which represents
  its abilities -- which we still need to remember limits it to one colour square"; then "If we are keeping checks
  man at 4, it should stay core. If draughts man is 5, it should be stong ... to keep pricing and tiers consistent".
  *Done*: the Man and the King (Checkers) move and are priced again as before edition 35 (4 and 63 on the board),
  the Man core, the King a cheap outlier, as then; the new Man (Draughts), 5, and King (Draughts), 72, move as they
  did from 35, both strong, by their prices (the names, after English Checkers and International Draughts, whose
  pieces these are; the user: "Use "Man (Checkers)" and "Man (Draughts)""). Each Man promotes into either King. The
  shipped scenario names the Man `Black Man (Checkers)`; its key, `man`, stays. A promotion's premium counts only
  pieces of the game's edition, so no earlier Man is repriced. Each tier follows its price
  ([pieces.md](grand/pieces.md#jumping-and-custody)); measuring the Draughts pieces in play, and the bots' choice of
  King, are backlog rows.
- **Starting points 31** (the user: "I'm not sure whether/how-much the prices should shift the averages"). The
  budget's averages count only the core, so no new piece moved them: the Man (Checkers), core, back to 4 from 5,
  lowered the core infantry's average, so a mixed army needs a point less and keeps one more back (31; 30 from
  edition 35 to 38, when it cost 5).
- **Old-edition tests** (the user: "I'm still concerned how much tests of old editions break tests"). *Done*: the
  tests this change had added or widened for editions 35 to 38 are gone; the Checkers King's strong tier in those
  editions is a lookup, so coverage needs no test of it.
- **Fewer editions** (the user: "I'm really doubtful we need to be maintaining this many editions ... I leave it to
  your best judgement"). *Done*: an edition is bumped only when a change would make a game kept replay otherwise; a
  change that only adds legal options, or changes prices, tiers, the UI or the bots, needs none.
- **Checkers encirclement on either ring** (the user: "checkers ... are always stuck on one color so a player could
  have hundreds on dark and none left on light"; "do build the "either ring" version"; then "maybe we should count
  other pieces if at least 2 are checker pieces?"). *Done*: an enemy is hemmed in when all four diagonal neighbours,
  or all four orthogonal ones, never a mix, are off the board or hold pieces of the team, two Checkers pieces among
  them at least, which alone execute ([pieces.md](grand/pieces.md#jumping-and-custody)). No edition, as it only adds
  executions.
- **Turkish draughts' Man and King** (the user: "Should we allow the checker player to also have checkers from
  Turkish checkers"; "Please do. I expect Man (Turkish) will be stronger than Man (Draughts) and King (Turkish)
  indeed seems strong, possibly even rare"). *Done* (edition 40): the Man (Turkish) steps and jumps straight forward
  or sideways, 7 on the board; the King (Turkish) slides and flies orthogonally, 74; both strong, both reaching
  either colour; the Turkish Man promotes into the Turkish King alone, the diagonal Men never into it (the user:
  "like going from janitor to CEO"). *Proposed*: 74, not 80, as the Dragon King (78) takes more
  freely; measuring them in play is a backlog row.
- **Q4, the far edge's promotion kept** (the user: "The opportunity for promotion should still be kept if a piece
  reaches the far end but steps away"; taken first, "it makes sense that it would since the opportunity for
  promotion reflects the piece's experience"). *Done* (edition 41): a piece that has stood on the far edge may
  become a captured piece wherever it goes, taken and back too; a piece's throne turns are kept while it is taken.
  A kept promotion no longer stops the turn after each move (the user: "I shouldn't need to actively decline it
  every time"): the board already rings a promotable piece, and picking it up offers its promotions.
- **Q5, Desperation** (the user: "I don't think there should be a cap on how many are dealt"; the spec is the
  user's comment on #722). *Done* (edition 42): an army whose pieces on the board are all palace-bound is in
  Desperation for good, its palace-bound pieces free to leave, those near a leader kept within two king's steps of
  it ([specification](grand/specification.md)). The bots' part is a backlog row.
- **Q6, Tafl's complete encirclement** (the user: "as Copenhagen Hnefatafl"; the wall "a percentage of the pieces.
  Maybe 50%?"; "only ... whether pieces are friends or enemies -- with berserkers counting for both"). The last
  question, whether an ally's piece inside is taken, falls away: an ally is a friend, so part of the wall, never
  inside. *Done* (edition 43, #741 §4): after a move, and after its custody and shieldwall, each region next to the
  piece that moved, of empty cells and the mover's enemies, from which no orthogonal route reaches a cell on the
  edge, is taken whole by the mover's player, if at least half its wall are custodians (`Custody.EnclosedBy`). Any
  piece of the team may close the wall. *Proposed*: a berserk custodian walls in anyone's enemies, and is taken
  itself in a region it is enclosed in, friend's or not.

## Asked 2026-12-22

- **"With lifts" after the card's buttons** (the user's report 4ecb617e, #725; part of "Buying lifts, made plain").
  *Stated*: "It is confusing that the 'With lifts' checkbox appears before the buttons on the cards instead of after
  them". *Done*: it is among the drawing's options, beside "Pieces in the way", after the Moves and Captures buttons;
  checking it changes the drawing alone. Also, en passant's text now says it is inspired by chess's, not chess's own
  rule, as castling's does (the user, 2026-12-22).
- **Tafl and Checkers: execution** (the user's issues #741 and #742; edition 38). *Stated*: an enemy whose "four
  orthogonally adjacent positions are occupied by either: Friendly Tafl pieces; or The board boundary" (Tafl), or
  whose "diagonal escape positions are blocked", "At least TWO friendly checker pieces" (Checkers), may be executed:
  "No pieces move", "One available piece action permits one execution", "Each execution must use a different
  activating" piece, "The ability remains available even when the activating checker is immobilized". *Done*: a new
  action, `ExecuteAction`, offered at the piece acting, as a move of its kind (`Execution`, `Encirclement`); the turn's
  executioners kept in `GameState.Executioners`. "Friendly" is the player's team, as for custody (*Proposed*); the
  piece acting is of an army the player commands.
- **Witness, an Othello-inspired infantry piece** (the user's issue #740; edition 34). *Stated*: "some weak 'Othello'
  pieces, only able to convert one piece at a time ... The Witness moves (like a King) onto an empty square. If an
  opposing piece is directly between the Witness and a friendly piece, it converts that opposing piece. Only one
  opposing piece can be converted per direction. Multiple directions can resolve simultaneously. It cannot capture
  through this ability. Only non-leader opposing pieces can be converted"; priced "as a core (or maybe strong) infantry
  piece". *Done*: the Witness, infantry, Othello's, so Desdemona's; converting as the Evangelist does but only a line
  of one (`Chaturaji2027Variant.ConverterReaches`); priced 8 by the sheet's columns (reach 8, premium 1, powers +3,
  limits −4; row 58), dealt as strong infantry; an eye for its symbol, "Wi" its letters. Its card tells and draws a
  single piece converted.
- **Tafl: shieldwall** (the user's issue #741; edition 37). *Stated*: two enemy pieces or more along an edge,
  "bracketed at both ends by friendly pieces, or by a friendly piece at one end and a board corner at the other",
  each with "a friendly piece occupying the square immediately inward", all taken by the move that completes it.
  *Done*: by a custodian that moves, as one of the brackets or inward pieces (`Custody.ShieldwallTakenBy`); a corner
  cell anchors whatever stands on it (*Proposed*, as Hnefatafl's corners).
- **Tafl: edge and corner custody** (the user's issue #741; edition 36). *Stated*: "An enemy piece can be captured
  when it is trapped between a moving friendly Tafl piece and ... The board boundary on the opposite side"; "Corners
  can also serve as hostile supporting positions". *Done*: a custodian that moves takes an enemy with the edge, or an
  empty corner cell, just beyond it; the edge holds only for the custodian that moves (`Custody.EdgeEdition`).
- **Checkers: backward captures and flying Kings** (the user's issue #742; edition 35). *Stated*: "Ordinary checker
  men should be permitted to capture enemy pieces both forward and backward", "Ordinary movement remains
  forward-only"; "Checker kings should adopt the flying-king movement rules used in International Draughts".
  *Done*: the Man jumps every way diagonally, stepping only forward; the King slides any distance diagonally and
  jumps the first piece on a diagonal however far, landing on any empty cell beyond (`MovementRule.FlyingJump`). A
  piece whose moves changed keeps its old moves in a game of an earlier edition (`GrandPiece.MovedBefore`,
  `Chaturaji2027Variant.EarlierMovementOf`), so old games replay. Repriced by the sheet: the King 72 (reach 13, 4
  before), dealt as a strong leader, cheap before; the Man 5 (+1 for its powers). The encirclement
  execution followed, in edition 38.

- **A piece that changed sides goes home to its new kingdom** (the user's reports 38e3ee80 and 83f9b455; #729,
  #739; edition 33). *Stated*: "Like hiring a mercenary, a converted piece should escape to my palace or at least my
  kingdom"; "Any piece which ever returns or escapes, should always return or escape to the kingdom it now belongs
  to, even if it has been hired, converted, or defected". *Done*: a piece converted, taken in by an enemy or
  naturalized by an ally is billeted where it changed sides, as a hired mercenary is where it was placed; going home,
  by escape or ransom, it goes to its billet or starting square only if that is in its present army's kingdom, else
  to the free square of that kingdom nearest it. Games dealt before replay as they were played.
- **A throne's promotion kept once reached** (open question Q4, half; edition 33). *Stated*: "the promotion option
  should be kept even if/as/when the piece steps off the throne as long as it qualified before it stepped off". *Done*:
  a piece that has stood its turns on a throne keeps them, not counting on, wherever it goes, and may be promoted
  there.
- **Watching hard bots, not always the same** (the user's report 81b4666a, #731). *Stated*: "When I select to create
  a game to watch with 4 hard bots, it is always the same 4 hard bots". The large board has three confirmed hard bots;
  the fourth seat always went to the highest-rated of the rest. *Done*: a seat the strength asked cannot fill goes to
  a rated medium bot, at random, before the highest or lowest rated of the rest.
- **Inspired, not the same** (the user, 2026-12-22: "we should be accurate that these are Othello inspired pieces and
  not actual Othello pieces; we should also clarify similar inaccuracies with western king's castling, en passant,
  etc."). *Done*: the cards say "From: Othello-inspired", and Desdemona is "An Othello-inspired purist"; the
  conversion, castling and *en passant* texts say each is only inspired by its game's rule.

## Asked 2026-12-21

- **The palace on the cards** (the user's reports 294d109a, 4f0c3dce, c75b217b and 36a37f76; #718, #719, #733,
  #732). *Stated*: the Janggi Cannon's card, "In its palace" checked or not, looked the same, "it doesn't look like I
  am seeing neither moves nor captures"; the Janggi Guard's card said it moves diagonally where nothing showed it;
  "you are using the checkboxes like radio buttons... in the center isn't represented... It would be better to just
  simply have a checkbox for displaying it in the palace, which should be checked by default if/as/when it is actually
  in the palace; then there should be a dropdown selector for selecting between center, corner, or side"; a forward
  arrow on the Janggi Chariot's and the Abbot's cards; the Abbot's card made it "look as if this pieces normal
  movement should be diagonal, but it should move orthogonal before it converts". Found: a hopper on the throne in a
  palace's centre can never hop along its lines, nothing lying beyond the corners, so the Cannon was drawn there
  exactly as on an open board. Done: a palace hopper is drawn in a corner of its palace, the throne beside it to hop,
  its straight hops drawn too (none behind the palace's own screen); one checkbox, "In a palace", unchecked for a piece
  standing out of one, and a list for where the throne is, in the centre, in a corner, on a side; the forward arrow
  only for a piece that moves otherwise forward than back, judged on an open board, never by a palace or a power's
  example; where a piece is drawn as it stands in its palace, the key says it moves diagonally only where a line runs
  so; and converting is drawn along a line the piece moves on, diagonally for the Abbot (which moves as a Bishop does;
  it converts in all eight directions).

## Asked 2026-12-20

- **Each tier's pieces dealt alike; the Xiangqi Cannon strong**. *Stated*: "When 'More diverse armies' is selected,
  there should be an equal distribution of members within the tier, so if a tier has 5 members, each should show up
  20% of the time"; "let's go ahead and make Cannon (X) strong instead of 'core'"; "I don't care about budgets over
  recommendation -- that's at player's own risk"; "make 10000 deals and then create a table of how often each piece
  shows up". Measured (10,000 diverse armies on each of the small, medium and large boards, at the budget
  recommended): every piece within about a point of its share of its class (its tier's share over the tier's pieces);
  the furthest, the Amazon, a point short (5.0% expected, 3.7% to 4.5%), where the budget left after the other slots
  cannot pay its 35. Above the budget recommended a core piece rises to the next price up within its tier, so the
  dearest of a tier comes most (the Xiangqi Cannon 49% of the artillery on a large board at twice the budget); left
  as it is, the user's risk. From edition 32 the Xiangqi Cannon is strong. Being a tier of one beside a core of two,
  and no outlier dealt more often than a core piece, it is still a third of the artillery's draws; no core piece
  rises to it. `WeightedDealTest` pins each tier's pieces dealt within a quarter of one another on the real catalogue.
  *Stated*, the same day: "Why is Chariot (Janggi) showing up as cheap when it costs more and is more capable of Rook
  (Western)?" Found: a piece no tier names is cheap, and the Janggi Chariot (15), added in edition 30, was never
  named; from edition 32 it is core, beside the Rook (14) and the Dragon Horse (16). *Stated*: "we added capability
  to the Cannon (J) -- specifically moving on the diagonals -- but we didn't adjust its price which is still equal to
  grasshopper". Found: edition 30 priced the Chariot's palace lines at 1 but not the Cannon's; from edition 32 the
  Janggi Cannon is 9, 8 before, still core. The other Janggi pieces had their palace lines from the first, priced
  then.
- **Just watch**. *Stated*: "a 'just watch' checkbox for the quick game screens which would create a random four bot
  game which a new user can use to just see how the game is played. As all the players will be bots, it can be a
  rated game unless and until the player takes over from any of the bots, which should be allowed." Done: ticked,
  the quick game's Easy, Medium and Hard buttons seat bots of that strength at every seat (`GameStarter.Watch`, each
  bot once, never one paid for), on the board as set, and open the table to watch. Rated as any game of the server's
  bots alone; anyone watching may take a seat over from its bot, as at any game, and a game whose seat changed hands
  is no longer rated (`GameRecord.HasChangedHands`).
- **A local suite that ends, and says how it goes**. *Stated*: the full local suite "has been running for over an
  hour... it never takes this long on github"; "tests should be deterministic"; "it sounds like you are relying too
  much on integration tests instead of unit tests". Found: the tools run through the test runner (every class whose
  name ends in `Run`) played whatever `artifacts/` asked, and the overnight run leaves its arena request there, so a
  plain suite played a 200-game arena, seven hours one night; and the output, piped through `grep` and `head`, showed
  nothing until the end. `scripts/wsl-test.sh` now leaves those tools out unless `--filter` names one, passes each
  line on as it comes, and has every module write a TRX report timing each test. The bots' tests no longer depend on
  the clock: `Deadline.Limit` is set to a day before any bot is made (`Untimed`), so each search ends by its budget
  alone and decides alike on any machine. The tests that needed a finished game read the six kept in
  `RecordedGames.jsonl` rather than have Argus play whole games; the game-end test starts near the end, from a
  scenario. Sage's endgame, played to the end (about four minutes), is a class of its own, so it runs beside the
  other strategic positions rather than after them. Measured: BotRunner.Test, 127 tests, 7 minutes alone, where a
  plain run had gone on for hours.

## Asked 2026-12-18

- **Starting points below the cheapest piece** (report a5338989). *Stated*: "The recommended starting points should
  be something less than the least expensive piece and we should still get the prefered distribution for any
  non-family bot at the recommended points to spend"; a budget of 211 on the large board had 70 recommended. The
  default became one less than the cheapest piece on offer; but the Xiangqi Elephant costs 1, so that was 0, and
  measured, a purist then traded its cheap pieces away (Shogi on large: Lance 0.02 an army, Silver General never).
  Superseded the same day, before it shipped, by the next item; rulesets with no quick armies keep one less than
  the cheapest piece.
- **Budgets for purists, one of each, diverse or powerful** (edition 25). *Stated*: dear pieces "about 5% of all
  pieces used"; every family bot but Othello's "should be able to start with at least one of each of their pieces,
  except the leaders, in the large game", on smaller boards have any of them, and always a heavy if it has one;
  "Checkers and Tafl both only have two pieces to work with"; cheap pieces at least 10% of pieces; "Every piece
  should appear at least one percent of all times a piece of its class is selected", mixed armies only; "Never
  upgrade away the last piece of a kind", except "for games configured for more powerful pieces instead of more
  diverse armies"; the setup choice "sold as a choice between more powerful pieces or more diverse armies, not more
  starting points"; the budget recommended for any board the larger of a mixed army's and the purists' least
  reasonable army; mixed armies keeping "the gap between the two prices" as score, the default most "a compatible
  value (perhaps with a little margin for error)". Measured first (`artifacts/measure/`): a mixed army's dear pieces
  4.5%, 4.4% and 3.6% at the recommended 105, 118 and 176, and 24%, 14% and 4.2% at a tenth more, so no flat
  extra; a Western army never dealt a Queen below a 40-square kingdom; 26 pieces under 1% of all pieces, most of them
  leaders. *Stated*, on a first cut that priced only each family's own class shares: "A minimum of one of each
  piece, yes... but it should still have at least 80% of its kingdom full"; that made Tafl's King and Swedes set the
  large board's budget at 270, and Tafl was set aside: "It should probably be set aside"; Fairy's, at 148 small and
  154 medium, too: "it isn't a singular traditional game with a fixed army and some of the piece costs skew high.
  As long as the army is diverse and all the pieces show up at least 1% of the time, it is enough". Done:
  `QuickArmy.PuristBudget` (129 small, 137 medium, 211 large, all Western's), `Pinned`, the kinds kept in
  `Upgraded`, the 1% floor in `Weighted`, `StartingPointsOf` (the gap and a tenth: 27, 21, 39),
  `IRulesApplying.RecommendedStartingPoints` and `StrongerReserve` (-1, recorded in the deal), the lobby's "Armies
  dealt for: More diverse armies / More powerful pieces".
- **A family's heavies all alike** (report 3b02ce43, edition 25). *Stated*: "Why ... does Philidor have nothing but
  pawns, rooks, knights, and a king? Where ... are the bishops and queens?" The dealer drew each class's core pieces
  four times in five, and the Rook is the Western heavies' only core piece. An army of one family's pieces now draws
  each class's pieces evenly, each the less likely the more of it the army holds; a game dealt before replays as it
  was.
- **Shogi's own Rook and Bishop** (report 2e56492e, edition 28). *Stated*: "Why does Musashi have non-shogi
  piece?"; "There are bishops and a rook which are not mercenaries"; "all shogi pieces should be mercenaries but the
  ones we have should not be mercenaries"; with "suitable promotions from Bishop (Shogi) to Dragon Horse and from Rook
  (Shogi) to Dragon King"; of the King: "it needs its own since it needs to start as a mercenary". The Western King,
  Rook and Bishop had counted as Shogi's since 2026-11-20, so Musashi was dealt them. Now King (Shogi), Rook (Shogi)
  and Bishop (Shogi) are Shogi's own, mercenaries, the Rook and Bishop promoting in the far three ranks; the Western
  ones are no longer Shogi's. And a mercenary costs less than a loyal piece (the user: "Why would someone ever choose
  the mercenary which is not guaranteed loyalty then?"): a twentieth of its price off, at least 1 (a tenth was "a bit
  too cheap"); and a mercenary moving as a loyal piece costs at least 1 less than it (Rook (Shogi) 13, Bishop (Shogi)
  11). A game dealt before
  replays as it was.
- **When the Shogi Rook and Bishop promote** (open question Q1, edition 29). Their promotion had been given, unasked,
  the far three ranks of the other Shogi pieces, half of the small board. *Stated*: "(b) an enemy kingdom, as the
  Makruk Pawn"; a move that starts in the zone and leaves it may promote, "(b) as Shogi" ("no piece ever looses the
  option to promote once it gets it"); the Dragon King a leader, intended ("consistent with Lance which is a cheap
  mercenary which can quickly become a new leader"). Then, open question Q2, as Shogi's rule loses the option once
  the leaving move is past: a promotion never lost, "I'm okay with that, as long as we are consistent". Done for every
  piece with a promotion of its own: one that has stood where it may promote keeps it for good, from the move that
  took it there or away on. A game dealt before replays as it was.

## Asked 2026-12-17

- **The Evangelist's kin in the workbook.** Rows 50 to 53 of `docs/Other Potential Pieces.xlsx`: the Missionary
  (76), Abbot (74, its one colour −1 with the −4 for never taking), Apostle (78) and Prophet (89), as
  [pieces.md](grand/pieces.md#the-evangelists-kin) prices them.

- **Every history in one answer.** `GET api/history` replayed every finished game and sent them all at once; with
  365 kept it answered an empty body (2026-12-17). It now pages them, as `api/games?over=true` does (`page`,
  `pageSize`, 20 a page unless asked, 100 at most), each game of the page replayed alone, one its rules no longer
  replay left out (*Proposed*). `fetch-histories.py` fetches each history alone; `dice-check.py` reads the pages.

## Asked 2026-12-16

- **Points left over: stronger or diverse armies** (issue 675). An army dealt at random no longer has to spend all its
  budget on upgrades and lifts. The creator chooses: start as score (diverse, the default), buy stronger pieces, at
  random alike, at random per army, or a surprise among the four. A diverse army fills its kingdom with pieces, then
  buys lifts, and only then keeps up to its most starting points rather than upgrade (the user, 2026-12-17). The
  default most is a fifth of the recommended budget (small 21, medium 23, large 35) plus all that the budget asked
  is above it (*Proposed*), so a raised budget keeps the core near 80% and leaves the excess as score. A most set
  more than a quarter off is warned of in amber, beside it and on its tab, but still playable. The server's dice
  decide the random ones, and the deal records each seat's reserve, so the game replays as it was dealt. See the
  [roadmap](grand/roadmap.md).
- **The classes' shares are minimums** (edition 23, the user 2026-12-17). Beyond the 80% aim, an army fills its
  kingdom with any class, those furthest short of their share first, till it is full or nothing fits; before, 13–28%
  of mixed armies kept a square free with the points for a piece. Upgrades no longer take any class below the least
  the army was dealt (before, only the infantry was held; at twice the budget a large army could be left one
  artillery piece of two).
- **Quick armies dealt by issue 668's rules** (edition 22). The aim is 80% of the kingdom. An army has a leader per 20
  squares, half infantry, and the rest even among heavy, cavalry and artillery. Within a class, core pieces come
  about 80% of the time, cheap ones 15% and dear ones 5%, and a piece already held is less likely again. Pieces are
  upgraded only once the kingdom is full, and only with what the lifts cannot take. The budget pays for the aim at
  core prices, with no tenth on top: small 105, medium 118, large 176. Measured over 2,000 mixed armies per size:
  core 78–80%, dear 4–5%, cheap 16–17%, infantry 50–53%, kingdoms 87–96% full. Under edition 21 the Minister and the
  Berolina Pawn had each been nearly a fifth of all pieces, and the Rook and the Swede next to none. Purists are in
  the [roadmap](grand/roadmap.md). Issues #657 and #658 had been fixed already (editions 19 and 21).
- **Bug reports reached GitHub 9 to 16 hours late** (issue 669). GitHub ran the hourly schedule only that often. The
  sync now runs every 10 minutes, after every push to main and after every server deploy, one at a time.
- **The leaderboard forgot "Confirmed only", and its key gave amber two meanings** (report 2b4ade3b, issue 667). The
  box is now remembered with the other choices, and amber has a single entry; on everyone's board with the box off,
  that entry explains both what a server bot's amber means and what an outside bot's does.
- **A Chancellor seemed not to move with the Heavy die left** (report faf04db0, issue 666). Replayed (game 5b7ede7e,
  action 564): the player's piece had just reached a promotion square, so the game was waiting on that promotion
  first. The only choices were to promote it to a Gold General or to put it off ("Promote later"); once it was put
  off, the Chancellor moved with the 4. Nothing said that no other piece could be picked up meanwhile. The offer now
  says so: "Promote it or put it off before moving another piece: your dice left wait for you."

## Asked 2026-12-12

- **A move sent again, its answer lost, was refused** (the user: on the cheap host, a move often seems not to
  respond, then "That move is not allowed now"; bots may retry likewise, and "shouldn't be punished... as long as it is
  a duplicate of a legitimate move they were allowed to make and they aren't going completely insane with retries").
  A move not allowed now that is exactly the last action the seat took, sent by whoever holds the seat, is now
  refused as already taken (`409`, "already did that"), and no one is struck (the user, later that day: such a retry
  "should be refused"; the concern is that it not count "as a strike against an external bot"; at first it was
  answered with the game as it stood). An outside bot may send one
  move again at most 5 times (`OutsideBotLobby.MostRetries`, *Proposed*); beyond, it is a move not allowed, as before.
  Left: a retry of a move that happens to be allowed again (a roll, say, once the turn has come round) is still
  taken again; only the version the client saw would tell them apart.
- **Which games an outside bot plays** (the user: "there isn't any way to tell the system which games a bot plays or
  does not play"). A bot says so each time it asks for invitations, `games=` in
  `GET api/players/me/invitations`: each a game's id, every size of it (`grand-legions`), or a ruleset's, that one
  alone (`grand-legions-small`); left out, every game, as before. It is invited to no other: named for another, the
  game is refused (`409`); **Any waiting** never picks it for one. `GET api/outside-bots` lists each bot's games, and
  the lobby offers a bot only for the games it plays, saying how many waiting play the game chosen; one picked before
  it said otherwise stays, warned ⚠ (*Proposed*: the bot, not its owner's profile, says it, as its program knows
  what it can play). The sample takes `--games`, and the scripts `ZATURNAVA_BOT_GAMES`.
- **Palamedes proposed ending a game its ally's Tafl army could still turn** (report fdd33720, game 001c0f4e,
  Grand Legions large: "Why did Palamedes give up so soon?"). Red, one of its two Kings taken, 13 points to 143
  after 25 actions, judged its team hopeless: a team has hope while a leader or heavy piece could come to take an
  enemy, but Ragnar's Tafl King and Swedes take by custody, flanking, and attack no cell as other pieces do, so
  they counted for nothing. The check now also counts a piece taken elsewhere than where the move goes, as the
  rules report for the board's hints (`EffectsAt`): custody, and a jump too. Pinned on the game itself
  (`ReportedBlundersTest`): Palamedes no longer proposes the end there.
- **Palamedes agreed to end a game its whole Checkers army trailed** (report f7c8f376, game 346a6d20, Grand Legions
  small: Yellow "agreed even though it still had most of its army intact"). A bot whose ally proposes the end takes
  its ally's word only if none of its pieces could take an enemy within ten moves. That test counted only a move
  landing on an enemy, so it missed a Checkers jump, which lands beyond the piece it takes, and every Checkers army
  looked unable to take anything. It now also counts any attack on an enemy from a cell the piece could reach, a jump
  included. Pinned on the game itself (`ReportedBlundersTest`): Palamedes refuses. The same report's other points
  were Morpheus's, the weakest bot, which plays at random 99 turns in 100: taking the Pawn rather than the
  Evangelist, and promoting into Black's Knight (one of 11 choices), were random. Its proposal followed the rule for
  a team with no hope left: Red's King was taken and its team trailed 68 to 122.
- **Purists were dealt lifts** (report 2629e224, game 45501237, Grand Legions large: "I thought we agreed that
  purist/family-bots wouldn't get lifts and that the points they couldn't use through pieces would remain part of
  their score. However, both Sun Tzu and Yi Sun-sin have many pieces with lifts"). It had been agreed, and was still
  in the backlog. Done from edition 21 (`Chaturaji2027Rules.PureEdition`): an army dealt a family's pieces only buys no
  lifts, and starts with what its pieces leave of its budget as score. Other armies buy lifts as before, and a game
  dealt before replays as it was. Pinned on the large board (`GrandLegionsRulesTest`, Sun Tzu's Xiangqi and Yi
  Sun-sin's Janggi). The silent tracking of how much purists keep is still in the backlog.
- **Philidor, the Western purist, was dealt Berolina Pawns and no Western Pawn** (report fe5753b8, game 4e8fdd7f,
  Grand Legions large). The catalogue counted the Berolina Pawn and the Courier as Western pieces, and the Manchu
  Chariot as Xiangqi's; the designer's core for every army has the Berolina Pawn as core infantry, the Western Pawn as
  an outlier, so a Western army's infantry was mostly Berolina Pawns. The user: "That is absolutely wrong. The only
  infantry a western purist should have is the Pawn (Western)"; purists "should only have pieces from the EXACT game
  which inspire them". From edition 19 the three are Fairy pieces, as the Chancellor, of Capablanca chess, is: never
  dealt a Western or Xiangqi purist, nor drafted by one; Oberon, the Fairy purist, may have them. The Berolina Pawn
  still promotes on the last rank. Games dealt before replay as they were.

## Asked 2026-12-11

- **The lobby's seat selects show the bots chosen after another size** (report edbfbe18: "I changed from small to
  medium and the specific bots selected for enemies changed"). The lobby kept each seat's bot, as its tests show, but
  the page could show another: a bot rated otherwise at the new size moves to its own option ("now medium"), so the
  option the browser had selected was taken away and another of the same value put in, and Blazor sets a select's
  value again only when it changes. Each seat's selects are now made anew whenever what they offer changes. Not seen
  in a browser here: tests read the value, not what the browser shows.
- **Red's Berolina Pawn took diagonally because its limit was bought off** (report 9a720a2d, game 1de1d625, Grand
  Legions small: "How ... did the Red Pawn (Berolina) move from b2 to a1? It captures straight, not diagonal!").
  Replayed: no rule broken. Red's army faces toward column a, so a1 is diagonally ahead of b2. Red had bought off that
  Pawn's limit (piece 22, "Blocked diagonally ahead") in the draft, and a Berolina Pawn so lifted "takes diagonally
  ahead too" (specification §7). The board marks it with a lift badge, and its card lists the limit as bought off.
- **A palace-line stepper steps into any cell on its line one step away** (report 0382dcf8, game 1ca048e4: "My Guard
  on a2 is supposed to be able to follow the diagonal lines but can't move into b1"). Black's throne was on c1; the
  line from a2 to it, a knight's move, crosses column b on the edge between b2 and b1. A step went only to the next
  cell along the line, so a2 reached b2 and never b1. The user, 2026-12-12: "If a square is on that line and one step
  away, the piece should be able to step into it". Now every cell on a line through the piece's cell, one step from
  it, is a step: from a2, b2 and b1. Tested on the reported game, and in the specification (§5).
- **Two hired Dragon Horses shown as one** (report ebc97b84, game 1ca048e4: "I hired two dragon horses but didn't
  place either on the board yet. I only see one waiting to be placed"). Neither was lost: the game held both. The page
  groups placings and escapes by their choice's words, which were the same for both; pieces of the same name now
  each get a numbered choice ("Place your hired Dragon Horse (1)", "(2)"), escapes too
  (`GameViewsTest.ViewOf_WhenTwoHiredPiecesOfAKindWaitToBePlaced_OffersEachAsAChoiceOfItsOwn`).

- **Green placed a hired General rather than take a free Chancellor** (report 6cca5192, game 31b0e042, Grand Legions
  large: "why ... did green escape a general instead of taking the ... rook I put where it could easily take it").
  Replayed: the user, on Yellow's throne, moved Yellow's Chancellor to k11 (130), beside Green's Courtier on j12 (141);
  Green, Oberon, placed the Gold General it had hired on l12 (143) instead, with every seed tried. The bots' appraisal
  counted a hired piece still to be placed as worth nothing, neither prisoner nor on the board, so placing it scored
  as winning a whole General. Hired pieces now count as their hirer's material
  (`ReportedBlundersTest.Oberon_WhenAnEnemyChancellorIsLeftBesideItsCourtier_TakesItRatherThanPlaceAHire`).
- **Green's Grasshopper did not take the Chancellor on b12** (report 66704319, game 31b0e042, Grand Legions large:
  "why didn't green's grasshopper take the chancellor at b12?"). Replayed: no rule broken. Green's Grasshopper stood
  on j4 (45), on the diagonal to Yellow's Chancellor on b12 (133), but the first piece on that line was Yellow's
  Berolina Pawn on c10 (111), so the Grasshopper could land only just past it, on b11 (122), empty; to land on b12 it
  needed its hurdle on b11. Green moved it to j9 (105) instead.
- **A hired mercenary escapes to where it was placed** (the user, 2026-12-11: a Dragon King hired from Yellow, taken,
  escaped to Yellow's throne, where it started, giving its hirer Yellow's army, "imbalanced and unintuitive"; "the
  square which they are first placed in when they hired should become their landing square when they escape"). The
  game keeps where each hired mercenary was placed (`GameState.Billets`); escaping or ransomed, it goes there, not to
  where it started (specification §6.5), in games dealt from edition 17 on; a game dealt before replays as it was
  played (the user, the same day: "maybe it was a mistake to stop tracking versions if you need them for bug
  investigations").
- **Blockades for every piece** (report ed816df3: "Blockades and blockade spaces are not showing for Chancellor -- I
  hoped you realized I was using elephant as an example -- that should work for all pieces!"). With hints on, a
  sliding piece picked up marks the first piece on each of its lines and the first square beyond it that it cannot
  reach: a Rook's lines, a Chancellor's, a Bishop's; leapers (a Knight) are blocked by nothing, and a Cannon's screen is
  what it needs, not a block. Undone the same day (reports 408dd4f0, 277951e4 and a0082894, game 1ca048e4: blockades
  "should just be for pieces which jump or maybe leap... it is noisy and does not make sense or add value to show that
  a piece such as the Amazon which slides has nowhere to slide to"; "doesn't even seem to be consistent - why isn't
  there a blocker indicating the yellow king tafl can't move to the right?"; the Cannon's sliding move still marked its
  screen, which "suggests I can't jump over the very pieces I need to jump!"; the user: "Your use of blockers for
  sliding is a disaster"). Blockades are shown again only for lame leaps, a piece standing in the leg of a Xiangqi or
  Janggi Horse's or Elephant's leap; never for a slide (`MoveGenerator.BlockadesFrom`).
- **Green circles on the pieces a piece guards** (the user's report of 2026-12-11: "Hints are not showing for
  chancellor correctly. I thought a10 was blocked because it did not have a green circle! Showing where a piece can
  move should not be dependent on safety being turned off by either player!"; and after: "it isn't clear when it can
  take back if I take a piece it is protecting"; "not just to show where they can move now, but where they can move
  period - so we know what they are (or may be) protecting"). A piece's green circles now take in every square it
  attacks, whatever stands there - its own team's pieces it guards, a Pawn's empty diagonals - as well as where it
  could move.

- **Hints for special powers** (the user, 2026-12-11: hints "about various special powers including (without
  limitation) flying general, face-off, castling, en passant, etc."). With hints on, a piece clicked on badges, in the
  corner of each square, its moves by a special power, each with its own picture and a tooltip saying what it does:
  castling ⇄ (and, fainter, the rook it moves), the flying general's capture ⚡, the pawn's two-cell first move ⇈,
  taking in passing ↯ (and, fainter, the piece it takes), and a face-off ⚔ on the enemy leader faced
  (`MoveEffects.Specials`, `SpecialMove`, `SpecialPower`; `PieceDto.Specials`). Tests: `CastlingTest`,
  `FlyingCaptureTest`, `FaceOffTest`, `StartRowMovesTest` (`EffectsAt_*`), `GameViewsTest.SpecialOf_*`,
  `TableTest.Click_WhenAPieceHasMovesBySpecialPowers_BadgesEachWithHints`.
- **Hints: own-team captures, captures from afar, conversions, and a tip** (the user, 2026-12-11). The green rings
  now show a move onto a piece of the player's own team where the rules allow it (while an enemy holds that piece's
  throne), as the safety switched off lets a player make it; before, the server left those out. A piece clicked on
  with hints on also marks, blinking faintly, the pieces its moves would take beyond where they land (held in custody,
  jumped, taken in passing) with handcuffs, and those they would convert with a dashed ring in its army's colour
  (`IRulesApplying.EffectsAt`, `PieceDto.Takes` and `Converts`; worked out only where a piece on the board jumps,
  holds in custody or converts). Hints stay off by default, the cards on; at a table, a tip under the cards switch,
  its arrow pointing up at it, says "Click here to turn on hints." with "Don't show this again", kept per game
  (Chaturaji 2027 and Grand Legions apart); it is placed against the switch itself, so wherever the bar puts the
  switch at any screen size, the arrow points to it. Tests: `ConversionTest.EffectsAt_*`, `TableTest`
  (`Click_WhenAPiecesMovesWouldTakeOrConvertFromAfar_MarksThoseWithHints`), `AppTest.HintsTip_*`.

## Asked 2026-12-10

- **Sitting on a throne does not guard it; leaders are no guards** (the user, 2026-12-11, of the throne-guard arena:
  "Leaders should not be guards -- or rather they should be guards of last resort"; "Guarding is a team effort, not
  the leader's effort!"; "sitting on a throne does not guard a throne! A piece can be captured on a throne. And if a
  leader is captured on a throne, the player who does the capture gets a bonus"). Every bot counted the danger to its
  own throne, and to its allies', only while the throne stood empty, so that its Raja going home and sitting there made
  the danger vanish (as Pythia with the guard did in report 02581a96). Now a throne held by the team counts as open to
  an enemy leader, the piece there lost with it (`Careful.IsOpenTo`); and `Careful.ThroneGuard` gives no credit to a
  leader attacking the approaching enemy leader or the throne, leaving a leader to guard only where the bot's search
  finds nothing better. Tests: `CarefulTest` (an ally's throne held by its Pawn still threatened; an ally's Raja beside
  the throne, or the bot's own on it, no guard).

- **Hints: where a piece can go, as well as where it cannot** (the user, 2026-12-10: "it is a little confusing to
  show where pieces are blocked and can't go, but not where they actually _can_ go"; green circles beside the red; "a
  mode I'm thinking of as 'training wheels'"; "a third toggle on the cards switch; if training wheels are on, cards will
  also be on"). The cards switch steps through Cards: off, Cards: on, Cards + hints (`CardMode`, kept as "hints"
  with the other settings). Only with hints on does a piece clicked on show on the board a green ring wherever it could
  go, were it its army's turn, the dice aside (`PieceDto.Reach`, from `IRulesApplying.MovesOf`: onto an empty cell or
  another team's piece, never its own team's), the red no-entry signs where a piece blocks it, and the barricades on
  the pieces in its way (#597). "Hints" for the name: short, and says what it gives; "Coach" or "Learner" would do
  as well, if the user prefers.

- **Report 970541ce** (game 01083099, Grand Legions medium, 2026-12-05: "Why ... did green just suicide his dragon
  horse!?!?!"). Replayed (2026-12-10): Green, Tactician, moved its Dragon Horse from 41 to 27, between Red's Rook on
  35 and the user's Minister on 11; the Rook took the Horse. Passing, Red's Rook takes the Minister with the last move
  of Red's turn, and the user takes the Rook back. Tactician's look ahead ended on that capture and judged it as it
  stood, two faults together: Red, with only a pass left, still counted about to strike (`Tactics` now judges a
  position past the steps its seats can only take, up to `MostForced`); and the user, to move next, counted as having
  moved already (`Careful.TurnsOf` put a seat of the bot's team last even when it was an ally about to play its own
  turn; now only the bot's own turn, had, goes last). With both, Tactician no longer plays 41 to 27; pinned
  (`ReportedBlundersTest.Tactician_WhenAnAllyWouldTakeTheRookThreateningIt_KeepsItsDragonHorseOutOfReach`).

- **Report c57fc533** (game 89859fd0, Chaturaji 2027, 2026-12-09: "green has control of two rooks! Why ... isn't
  he using either to kick yellow off my throne!"). Replayed (2026-12-10): with Yellow's Raja on the user's throne
  (3), the user's Elephant on 48 was Yellow's to command, not Green's; Green, Athena, had one Elephant, on 63, and
  dice of 5 and 4 that moved it once and a Pawn once, and no move of it reached 3. Athena moved it to 7, onto the
  back row, threatening the throne; Yellow's Raja left it the next turn. Not a blunder; no test pinned.

- **Report 4f1e4731** (game 42373bb6, Chaturaji 2027, 2026-12-08: "Why ... did Athena just remove the protection
  from my boat?"). Replayed (2026-12-10): Green, Athena, with 5 and 2, could only move her Pawn from 45 to 37,
  pass, or hand over. The Pawn on 45 guarded the user's Boat on 36 from Red's Horse; but passing left as much
  to Red, Green's Pawn on 38 among it (`Careful.Exposure` 4 each way). Athena, every seed, moves; a close call,
  not a clear blunder; no test pinned.

- **Report 6d3133cf** (game 6a109bb7, Chaturaji 2027, 2026-12-06; Green, Athena, the user's ally): "yellow just
  forked the rooks and green is stupid enough to move the pawn?!?! it should have moved the green rook". Replayed
  (2026-12-10): Yellow's Horse on 44 attacked Green's Elephant on 61 and the user's on 29; Green rolled 5 and 2,
  which moved neither Elephant, and nothing of Green's or the user's reached 44. Of the moves the dice allowed,
  Athena's Pawn from 38 to 30 left the least to be taken (`Careful.Exposure` 4; every other move, or passing, 5 or
  more). Not a blunder; no test pinned.

- **Reports 02581a96 and 3788f725** (game ffd8fbd2, Chaturaji 2027, 2026-12-06; Green, Pythia, the user's ally).
  Replayed (2026-12-10):
  - 02581a96: "she keeps moving my horse to where it is useless". Four times Green moved the user's Horse from 50,
    where it guarded Green's throne on 60, to 44. The first time, Red's Raja stood on 62, two steps from the throne:
    Pythia still moves the Horse; with the throne guard of #592 (`GuardsThrone`), she leaves it and brings her own
    Raja back instead. The last time, Red's Raja stood on 54, and the Horse on 44 attacked it: with the guard too,
    she moves it so, a defence as good. Pinned with the guard on
    (`ReportedBlundersTest.Pythia_GuardingHerThrone_...`); Pythia without it waits on the throne-guard arena.
  - 3788f725: Green moved the user's Elephant from 35, beside her Raja, to 32, where Red's Elephant took it with
    its two moves the next turn. Pythia now moves a Pawn instead; pinned
    (`ReportedBlundersTest.Pythia_WhenAnAllysElephantStandsGuardedByHerRaja_LeavesItThere`).

- **Report c38f8283** (game 6c8f9b37, Chaturaji 2027, 2026-12-06: "Why ... did green just move my rook into danger
  instead of doing something useful!?"). Replayed (2026-12-10): Green, Sage, rolled 5 and 3 and moved the user's
  Elephant from 12 to 15 (Sage still does, with two seeds of three). It was in no danger there: nothing of Yellow's
  reached 15 (Red had no pieces left), and the user took Yellow's Raja with it two turns later. What the move did
  cost was elsewhere: on 12 the Elephant guarded Green's own Pawn on 52, down the file, from Yellow's Pawn on 59
  (`Careful.Exposure` 3 against 1 for passing, all of it that Pawn). Sage judged that worth its plan; Yellow did not
  take. Not the blunder reported; no test pinned.

- **The board's barricades show what blocks, and where a piece cannot go** (the user, 2026-12-10: an Elephant that
  "can clearly jump" shown "surrounded by blockades"; "They should indicate which piece is blocking and where the
  elephant can't go. Maybe make them somehow different"). The barricades of 2026-12-09 marked every square a piece
  on would block a lame leap, occupied or not: twelve round a Janggi Elephant on an open board. *Done* (2026-12-10):
  once a piece is clicked on, a barricade sits in the corner of each piece standing in the way of one of its lame
  leaps, and a red no-entry sign on each square those leaps cannot reach for it (the first along each way); empty
  squares are no longer marked (`MoveGenerator.BlockadesFrom`, `IRulesApplying.BlockadesAt`, `PieceDto.Blockers`
  and `Blocked`).

- **Reports 8c6a7373 and 55d7f655** (game 6c8f9b37, Chaturaji 2027, 2026-12-06; Green, Sage, the user's ally):
  "Why ... didn't the green rook take the red horse before it could move?!?! Instead green did NOTHING", then "Sage
  is a useless arsehole!". Replayed (2026-12-10), Green never could:
  - Red's Horse reached cell 1, in the row of Green's Rook on 7, on Red's turn. Yellow, commanding it, moved it to
    16 before Green's next turn.
  - On that turn the Rook's moves ran along 15 to 63 and 6 to 1, none to 16. Green rolled 2 and 1, which moved
    nothing, and passed.
  - The next time, with 1 and 5, only Green's Raja and two Pawns could move; none of them reached the Horse, then
    on 9, which took the user's Raja on 19 and was retaken by the user's Elephant. Before rolling, nothing of
    Green's reached 9 either.

  Not a blunder of Sage's; no test pinned.

## Asked 2026-12-09

- **A huge custom game fails to start** (report d4421c07, the user, 2026-12-05: custom 26x26, kingdoms 20x4, budget
  99999, held to the most, 6240; Play waits long, then "TypeError: Failed to fetch"). Measured: no bot moves as a
  game is created (`MaximumBotSteps` is 0); the time was the deal, some 7 seconds for that board (one army, 1.2),
  and a game is dealt twice as it is created (once to keep what was dealt, once to start from it), more on the
  host's slower processor. Raising an army's pieces to spend its budget took over 3,600 steps, each rebuilding every
  rise as immutable lists, weighing each change on a copy of the army, and trying every swap of two pieces with
  every other (some 64 million). *Done* (2026-12-10): a loop over plain arrays, each class's pieces sorted out once,
  each change weighed from the army's class counts, and pairs found by their gains, sorted; the deal now takes 1.4
  seconds (all quick games' armies, of six seeds, 4.6 seconds from 15.8), and deals every army exactly as before
  (compared whole, and pinned in `QuickArmyTest`).
- **Choices when switching sizes** (report 0ca5f34e, the user, 2026-12-05: switching sizes back and forth, the bots
  sometimes change without warning; and a warning, once shown, sometimes stays after the value is fixed). Partly
  fixed before (a seat's bot kept across sizes, #531). *Done* (2026-12-10): a bot chosen for a seat that a size does
  not offer was cleared to "Any of them", unsaid, and not chosen again back at a size that does; now it is set aside,
  an amber ⚠ by the seat ("Oberon not here") and on the Seats tab, and chosen again where offered, until the player
  chooses that seat's strength or bot, or takes the seat. And a seat in error, no bot left at its strength, was asked
  again only when chosen itself: freeing a bot by choosing another seat's strength left the error showing, and the
  game unstartable; now every seat in error is asked again whenever a strength is chosen.
- **The arena crashed mid-game** (twice on 2026-12-05, again on 2026-12-10, each time with only "Sequence contains no
  matching element", from `SelfPlayCommand.Run`: Athena, Sage, the restless Sage and Tactician, then the restless Sage
  against Tactician, at medium; perhaps in live play too). Found by reading every `First` that could find nothing: a
  thinking bot (Sage, Tactician and those built on them) kept back the escape of an ally's piece freed for an enemy
  on its throne (`Playable.FreesForTheOccupier`), looking for the escaping piece among the prisoners only; a piece
  that fled the board, held by no one, escapes too, and so the bot failed to decide. *Done* (2026-12-10): it looks
  among the pieces that fled too; pinned in `PlayableTest`. And the arena keeps a failed game's whole fault, with the
  seed to play it again, in `artifacts/arena/failure.txt`. Not yet seen again: the arena of that night, played
  again, did not fail (its seeds are drawn at random).
- **Three hard bots at every size** (the user, 2026-12-04: "the correct solution is to fix the gap!"). Medium closed
  by the overnight run's ratings (#518: Sage, Tactician, Naresuan). *Done* (2026-12-10): large closed by ratings from
  that run's large tournament so far, not waiting for it to end (`rate-bots.py --from-pairs`): Yi Sun-sin 3116,
  Oberon 3023 and Sage hard there. Bots that had only lost so far, to the strong bots played first (Desdemona,
  Palamedes, Ragnar, Epimetheus, Narcissus), are not yet rated there. `GameApiTest` now asks for no gap at all.
- **Show which squares would block a piece's leap** (the user, 2026-12-09, after report 5502b44c: "some way to show
  on the board when a piece (such as an elephant, for example) is selected squares could/would be blocking squares
  when they are occupied... not too noisy or confusing"; a barricade suggested as the symbol; and: not only for a
  piece picked up to move, but for any piece clicked on, as its card is shown). *Done* (2026-12-09): once a piece is
  clicked on, whether or not it may move, until its card is put away or another is clicked, each square a piece on which would block one of its lame leaps (a Xiangqi Horse's, an
  Elephant's) shows a faint orange-and-white barricade, whether a piece stands there now or not, and only on the way
  to squares on the board (`MoveGenerator.BlockersFrom`, `IRulesApplying.BlockersAt`, `PieceDto.Blockers`); a piece
  whose leaps are freed by a lift shows none.
- **A mercenary promoted into a kind that is not one stays one** (the user, 2026-12-09: a Shogi Pawn promoted into a
  captured Queen is still a mercenary). Already so (`Mercenaries.Promoted`); now pinned by a test on Grand Legions'
  own pieces.
- **A captured Silver General cannot be hired** (report c3c17a8a, 2026-12-05; game 01083099, medium, action 439:
  the user took Red's Silver General, which should be a mercenary, but could not hire it). Replayed: that Silver
  General had started as a Noble, made one by Red's field promotion, and only a piece that *started* as a Shogi piece
  was counted a mercenary, narrowing the stated rule ("Every Shogi piece is a mercenary", specification §6.5).
  *Done* (2026-12-09): a piece of a mercenary kind is one, however it became that kind; one that started as one, or
  was promoted from one, still is; pinned in `MercenariesTest`.
- **The Elephant's block** (report 5502b44c, 2026-12-09; game 47f80efe, large, action 155: "Wasn't that elephant
  supposed to be blocked?"). Replayed: Red's Janggi Elephant leapt from (10, 0) to (8, 3), passing (10, 1) and
  (9, 2), both empty; the pieces about it, on (10, 2), (9, 1), (9, 0) and (8, 2), stood beside its way, not on it, so
  the move was legal. The card said only "unless a piece blocks the way". *Done* (2026-12-09): it now names the way: a
  lame leap goes first straight along the longer side as far as it is longer, then diagonally, blocked by a piece on
  any cell it passes ("the cell diagonally between", for the Xiangqi Elephant); pinned in `MovementTextTest`.
- **Outside bots' own identities and standings** (the user, 2026-12-09, high priority: an outside bot registered
  once, known by that identity, its results kept under it, apart on the leaderboard from people and our own bots, with
  a confirmed filter on by default; confirmed after at least 20 of its last 50 rated games against trusted players,
  *Stated*: "That seems reasonable to me; we can revisit it later if we find it being abused"). Then: "It must be
  possible for the same person to operate multiple bots in the same game concurrently without the server getting
  confused or locking up -- however, the game must not be a rated game if we can't be confident that players on
  opposite sides are not controlled by the same person/bot." *Done* (2026-12-09):
  - A signed-in player registers up to ten bots (`POST api/players/me/bots`, or **Your bots** in the profile), each
    by a name no one else goes by, with a `bot-` token shown once; asks another token, or forgets one, the same way.
    A seat claimed with it is the bot's, shown as `Deep (Ada's bot)`, and rated as the bot.
  - Trusted: the server's bots, and people playing themselves who have signed in at least four times (sign-ins are
    now counted; those signed in before count once). Each bot keeps which of its last 50 rated games were against
    trusted players alone.
  - A game is rated only if no one controls seats on opposite sides, counting an owner, their AIs and their bots as
    one; allies one person controls no longer stop it (*Proposed*, from the user's word "opposite sides").
  - One request at a time changes a game, in order (`GameGate`), so several bots of one person in one game never
    trip one another up; tested with two of one owner's bots claiming seats at once.
  - The leaderboard gives each standing's `owner` and `isConfirmed`, people placed first, outside bots after; the page
    offers **Outside bots** among the boards, marks them 🔌 with their owner's name, and shows only the confirmed
    unless **Confirmed only** is unticked.

## Asked 2026-12-05

- **An all-leader deal draws at once**. Report 95261b38 (the user, 2026-12-05; game c6350551, small, an insane
  budget, dealt): every piece dealt a leader, so the game is drawn ("an honourable peace") but only after Black's
  first move, which even captured a leader. Done (2026-12-09): the draw is declared before any roll or move, saying
  "only leaders are left" where a game has several kinds of leader. Left then: a helpful line offering the most budget
  a deal at this size can use without every piece a leader; the user (report aa6b2eb1, #548, 2026-12-06) wanted it in
  the lobby's budget advice, beside the most and the recommended, and above it, for dealt armies, a warning that the
  game will be drawn. *Stated* (2026-12-20): "between recommended budget and most allowed, there should be a value
  where not every piece will be a leader... though that might be less relevant now that the dealer shouldn't upgrade
  everything to the max". Measured 2026-12-20 (40 armies at each of 11 budgets from the recommended to the most
  allowed, on the small, medium, large and a 20 × 20 board, diverse and for stronger pieces): no army is all leaders
  at any budget up to the most allowed, which the game holds every budget to; at most a third of the small board's
  pieces, a quarter of the others'. Since `QuickArmy.BalancedEdition` (2026-12-12) an army keeps its infantry as its
  pieces rise across classes; every army dealt before it at the most allowed was all leaders. So no such line or
  warning is needed: `WeightedDealTest.Pick_AtTheMostBudgetAllowedForStrongerPieces_NeverDealsAnArmyOfLeadersAlone`
  pins it on the real catalogue.

- **Arena runs while idle** (the user, 2026-12-05: "This is why I wanted a script for training and running
  tournaments in the background which I could run while you are not doing anything"). Done (#638, #648, 2026-12-12):
  arenas queued in `artifacts/overnight/queue` are played by the overnight run before its next step, through
  `scripts/arena.py` rather than the test runner. Each is 400 games by default (the user, 2026-12-12: "at least the
  minimum (e.g. 400 not 80)"), paired on the same dice with the seats swapped. It can play on from recorded positions
  (`"starts"`, `"pieces"`; the user: "We need to test scenarios, not necessarily entire games"). Every game is kept
  as it ends, so a stopped arena resumes, and progress is reported every five minutes. The verdict is clear only when
  the 95% interval of the challenger's share excludes even.

## Asked 2026-12-04

- **One leaderboard, filtered; people rated at each size** (the user, 2026-12-04: "I can see the separate small,
  medium, and large ratings on bot profiles, but not human profiles and not on the everybody leaderboard. I don't
  think we need separate leaderboards for bots and people, just selectable filters on the everyone leaderboard ...
  When a filter is selected, redundant and irrelevant columns should be hidden"). *Done* (2026-12-04):
  - The server keeps each person's and bot's standing at each fixed size of a game of several, as well as at the
    game. A board its creator set counts for the game alone.
  - A migration clears the standings, and every finished game is counted again, in the order the games ended, so
    everyone's figures at each size come from their real games.
  - The leaderboard is one board, Everyone by default, with two filters: Who (Everyone, People, Bots) and Size (All
    sizes, or one), the size filter only for a game of several.
  - At all sizes, each size's Elo has a column, for people as for bots; at one size, its games alone, with no size
    columns. A person's experience, abandoned games and streaks show only when people alone are shown; a bot's
    results against people, only when bots alone are. The choices are remembered.
  - A person's profile lists their Elo, wins, losses and draws at each size.

- **Strengths at a custom size said to be guessed** (the user, 2026-12-04: a concise information text that bots are
  not rated at that size and the groupings are speculative, not an error or a warning, no mark on the tab). *Done*
  (2026-12-04): on a custom-size board the Seats tab says, muted under the seats, "No bot is rated at a custom size:
  hard, medium and easy are guessed from the nearest standard size."

- **No rating games at a custom size** (found 2026-12-04, in the live catalog: Random rated at Grand Legions' custom
  size). *Done* (2026-12-04): the server's rating job plays and rates bots only at the fixed sizes. A board its
  creator sets is rated as the fixed size nearest it, so games at the custom ruleset's default size rated nothing,
  and took games from the sizes that need them.

- **A chosen bot whose rating moved** (the user, 2026-12-04: Oberon chosen as hard, "but then later Oberon's rating
  drops so it is no longer hard ... the UI should show a warning about this inconsistency -- comparable to playing
  with a budget that is not recommended, including a visible indicator on the tab -- but the player should be allowed
  to submit and play with this"). *Done* (2026-12-04): a bot chosen for a seat stays chosen while it is offered at
  any strength. If that is no longer its seat's, it is listed as "Oberon (Elo 1150), now medium", an amber ⚠ "Now
  medium" stands beside it, and another on the Seats tab, and the game still starts with it. It had been dropped
  unsaid, its seat any bot of the strength.

- **Unconfirmed ratings on the leaderboard** (the user, 2026-12-04: "indicate in the leaderboard when a rating is
  speculative ... Maybe color code it and put a key somewhere ... if/as we are keeping different ratings for small,
  medium, and large games, the leaderboard needs to reflect this, as well as communicate whether or how custom board
  sizes effect ratings and also whether we have any board-size or game-agnostic ratings"). *Done* (2026-12-04):
  - **Each size apart:** the bots' board has a column for each size of a game of several, its bots' Elo there,
    from the same catalog the picker reads, so the two cannot disagree.
  - **Colour and key:** each bot's rating confirmed in green, unconfirmed in amber, unknown a muted "?", with a key
    under the board, on the bots' board and everyone's.
  - **Said:** a board of another size has its bots rated as at the size nearest it; the Rating is the mean across
    the sizes, the only rating across them; none spans games.

- **Unconfirmed ratings in the picker** (the user, 2026-12-04: "The picker shouldn't describe these as being
  "unrated" but perhaps as having unknown or unconfirmed ratings. And it should be optional whether they are included
  as medium (default), included according to speculative ratings, or not included at all"). *Done* (2026-12-04):
  - **Confirmed or not:** a rating shipped, from a long run of games, is confirmed; one the server fitted from the
    few games a bot has played since is unconfirmed, and each bot says where (`Unconfirmed`). Oberon and Naresuan are
    rated so at every Grand Legions size.
  - **The hard mark:** set by the strongest confirmed bot, so a bot lucky in a few games moves no other bot's grade.
  - **The choice:** "Unconfirmed bots" as medium (the default), by their rating, or left out, in quick games and set
    up seat by seat; remembered with the setup and for playing again.
  - **The wording:** "Oberon (Elo 2657, unconfirmed)"; "Metis (Elo unknown)", never "unrated". A strength's range is
    of its confirmed ratings alone.

- **Profiles and setups, as the user saw them** (the user, 2026-12-04: "I'm still just seeing very dense
  descriptions"; "Is it really a field or are you just using markup to make it look like one sometimes!?!";
  "Opening from the leaderboard or the seat in the game should be showing the same profiles"; "I always keep the bots
  set at hard and they change to medium without warning!"; the list of strengths "seems inverted"). *Done*
  (2026-12-04):
  - **Real fields:** every bot says how it plays as an ally and as an enemy in fields of its own (`AsAlly`,
    `AsEnemy`), sent by the server apart from its description. The profile had cut them out of the description by
    its wording, and showed the family bots and Fairy-Stockfish, worded otherwise, as one paragraph. A test on the
    real catalog fails if any bot lacks either field or still says so in its description.
  - **One profile:** a bot's profile is the same from the leaderboard and from a seat: its Elo and grade at each size
    of the game, in a table. From the leaderboard it had said "Not yet rated", and "this table".
  - **Strengths remembered by name:** each seat's strength is remembered as "Hard", not as its place in the list of
    strengths, which changes as bots are rated. A place past the end of the list had dropped the remembered seats
    unsaid, to medium.
  - **The list of strengths:** opened, the strengths to choose read as usual, and only "Hard: none left" in red.

- **No hope in a piece shut in** (the specification's F6: a side "reduced to slow-moving infantry ... Most cannot
  leave their palace" might reasonably throw in the towel; the user, 2026-11-28: "Pieces trapped in palaces or behind
  rivers aren't going to turn the game around"). *Done* (2026-12-04): a team's leader or heavy piece keeps its hope
  alive, and so stops a bot proposing or accepting the end of a game already decided, only if it could come to take
  an enemy piece within ten of its own moves. A Pawn near its promotion still counts as before.

- **Grades borne out by ratings; a strength that cannot be met is an error; unrated bots medium** (the user,
  2026-12-04: "It's not enough that a hard bot is built for hard, but also it must be tested as hard and rated as
  hard", the same for easy, and "Bots not 'built for' a particular grade can be any grade"; "If it must change, it is
  not a warning but an error ... A user must be able to distinguish something which must change from something for
  which we only suggest changes"; unrated bots "should be considered medium until we have enough data", with an option
  "Include unrated bots as medium", on by default, only where medium may be chosen). *Done* (2026-12-04):
  - **Grades by rating (`BotGrading`):** each bot rated at a game is offered there as its rating bears out, against
    two fixed marks, never another bot's grade. Easy is within 600 of Random (1000). Hard is within 200 of the
    strongest. Medium is the rest. A bot built hard or easy and rated otherwise is reported as a defect.
  - **Unrated bots:** there is no Unrated strength any more. A bot not rated at a game is medium there, unless
    "Include unrated bots as medium" is unticked. The box sits beside the quick games and on the Seats tab, and is
    remembered with the setup and for Play again.
  - **The error:** a seat whose strength has no bot left for it is set to no strength at all. It shows "Hard: none
    left" and a red ✖ at the seat and on the Seats tab, apart from the budget's amber ⚠, and Play is disabled until
    the player chooses that seat's strength. Nothing is chosen for them.
  - **The report counts what the lobby offers:** the bug report filed at start counts bots at their rated grades, and
    also names any bot built for a grade it is not rated at.
  - **The rating job:** it no longer pairs or rates bots at games they do not play. Musashi, who plays only Grand
    Legions, had been rated at Chaturaji 2027.
  - **The regression tests:** they check what the server's real catalog offers. The gaps still open (Grand Legions
    medium and large, one hard bot) are pinned as defects to fix, in the backlog.

- **A seat's strength never changed unsaid; too few bots reported** (the user, 2026-12-04: "The setup should not
  silently change 'hard' to 'medium' ... If it ever becomes necessary to change this, the User needs to be notified
  (similar to notifying that the budget is outside the recommendation). There should automatically be a bug report
  about missing bots if it ever happens that we have less than 3 hard bots, 3 medium bots, and/or 3 easy bots"; and:
  "we are having regressions, which means we are missing regression tests"). *Done* (2026-12-04):
  - **The notice:** a seat the lobby must play at another strength, as none of the strength asked for has a bot
    left for it, says so: ⚠ and the strength asked for, at the seat, with ⚠ on the Seats tab, until the player
    chooses its strength again.
  - **What keeps a seat's strength by name:** a setup remembered, another size of the game, and the armies chosen,
    each falling back to the nearest strength with a bot left for it, and saying so.
  - **The automatic report:** the server, as it starts, files a bug report from the lobby for every game with fewer
    than 3 bots of a grade, once for each such finding.
  - **The regression tests:** the server's own catalog offers every game at least 3 bots of each grade, and grades
    the hard bots as built.

- **Three hard bots asked for, Midas seated** (the user's report of 2026-12-04, e5e84868: "Why the fuck do I have
  Midas as an ally when I asked for a hard bot!?!?"; then "why can't I even create a game with 3 hard bots
  anymore"; and "labeling a bot medium should not have any implication on hard bots!!!!! ... medium bots should be by
  implication and not implying anything - EVER!"). *Found*: the lobby graded bots against those built for the middle,
  hard only if rated as high as every one of them. Metis, built on Sage but labelled medium, rated 2640 at Chaturaji
  2027, so Pythia, Athena and most hard bots counted as medium, and too few were left for three hard seats. A setup
  remembered that no longer fitted fell back to medium at every seat, without a word. *Done* (2026-12-04): each bot
  is offered at the grade it is built for, hard or easy, medium the rest, and no grade sets a bar for another. Metis
  is built hard. A setup remembered keeps each seat's strength while it has a bot left, else the nearest that has.

- **Training survives a broken build** (the user, 2026-12-04, after the night's training stopped on a build that
  failed, a restart I wrote while an edit was half made: "add better error handling to the script so it can handle
  failures and eventually restart if/as/when the solution is restored to a valid state"). *Done* (2026-12-04):
  `scripts/wsl-overnight.sh` no longer stops when the bot runner fails to build. It waits for anything under `src/`
  to change, or for `restart` in the control file, and builds again, as often as it takes. A cycle whose every step
  failed is played again once the code is mended and rebuilt, instead of being counted done.

- **Custody and conversion by any piece** (the user, 2026-12-04: custody and conversion are too hard to use "when
  they require the King Tafl, Swedes, and Evangelists to be the moving pieces"; and: if one "is already flanking a
  piece ... and any piece arrives at the opposite flank, the capture should be effectively the same as if the piece
  which was arriving ... was the piece that was standing"; "conversion takes priority over custody"). *Done*
  (2026-12-04): any piece of the team arriving on the far flank of a standing custodian takes the enemy between;
  any arriving to close a line on a standing Evangelist converts it, to the Evangelist's player; a piece both would
  take is converted. A piece moving in between two that already stand stays safe. The piece cards say so. Corrected
  the same day, on the user's word: a line closed on a standing Evangelist must end in the Evangelist's own
  player's piece, not an ally's; and a berserk custodian standing takes whatever is between it and any piece that
  arrives beyond, whoever's (a "dangerous trap for everyone"). A piece so taken is the custodian's player's: its
  points, its prisoner.

- **Dealing leaves too much unspent** (the user's report of 2026-12-04: a small game at a budget of 211 "left a
  shitload of points as starting scores. The dealing algorithm should use the entire fucking budget"; and the six
  rules for dealing the same day, in the [roadmap](grand/roadmap.md)). *Done* (2026-12-04). Measured over 20 deals,
  every seat, at the recommended budget, at the cap (the dearest piece's price for each kingdom square: 468 small,
  624 medium, 1,404 large, 936 the default custom board), at the quarters between, and at 211. Before: the small
  game at 211 kept dozens of points a seat, even after lifts, and every board at its cap kept most of its budget.
  After: no seat more than 10 at any of them, a few on average. Three causes. Rises stopped once no piece could rise within its
  class and group. The class minimums, which fill a small kingdom, kept any piece from changing class. And on the
  small and medium boards, the points freed by swapping pieces out of enemy kingdoms (an Amazon for a Queen) were
  never spent again. Now, above the recommended budget, rises to outliers as readily as to the core (the user: the
  split describes "the pieces which should predominate a game with a recommended budget"); past a few points (10),
  rises across the core and outliers at any budget; then the cheapest
  piece becomes a dearer one of another class, whichever leaves the army nearest its aimed composition, a new
  leader last; then two pieces swapped at once. Finishing a draft does the same, the hand-drafted pieces counted in
  the aim. One rule I had made up, one leader only, is gone (the user: "THERE IS NO FUCKING RULE THAT THERE IS ONLY
  ONE LEADER").

## Asked 2026-12-03

- **Small games** (the designer's conjectures: "On small games, we should never automatically deal pieces whose
  movement is overly restricted (e.g. can't leave palace, can't cross river)", and none that "can immediately jump
  into an enemy kingdom from their starting position (e.g. Giraffe)"). *Done* (2026-12-03), on the small and
  medium boards (kingdoms two ranks deep, Proposed): no piece with a palace or river restriction dealt or filled at
  random; a leaper that would land in an enemy kingdom on its first move placed where it cannot, swapped, or
  exchanged for one of its class that cannot, the points respent. Measured over 500 armies a board: none left
  where it reaches, every budget spent. Found on the way: upgrades climbed one heavy to the Chancellor (305
  Chancellors to 2 Rooks), now spread a step at a time through the classes. The third conjecture, bots thinking
  further ahead for their leaders and heavies, is in the backlog.

- **Core pieces dealt too often** (the designer, 2026-12-03, on 95% and above: "if core pieces are 95% and above,
  that's too much!!! ... should be around 80%... 85% is acceptible"; and, on 76% leaders and 78% cavalry: each
  class at 80%). *Done* (2026-12-03): upgrades rise within their group, core or outlier; the group is drawn before
  the piece, its cheapest taken when the slot's share fits none of it; the small board exchanges a core leaper for
  a core piece moved where it may stand. Measured over 2,000 armies a board: 79.1–81.9% core in every class, the
  small board's cavalry 81% once placed.

## Asked 2026-11-29

- **Dealing's spread measured** (P4, 2026-11-28; measured 2026-12-03: the dearest leader 13–14% on the medium and
  large boards, the heavies' and cavalry's outliers all but never). *Done* (2026-12-03), by the designer's answer
  of that day: each class's core pieces, named, dealt 80% of the time, the cheap and the dear its outliers; the
  budget and each class's share reckoned at the price that draw expects, 80% the core's average and 20% the
  outliers', and a tenth on top; what is left spent making a core piece dearer only for another core piece while
  one fits; a drafted army's picks kept, the rest balanced around them. Measured: 84–95% core on the three boards
  ([roadmap](grand/roadmap.md#stage-2--the-board-and-the-dice)).

- **Armies filled at random leaving points** (the user's report #435: "Why did filling in armies at random leave so
  many points on the table for most players!?!"; Black kept 44 of 136, Morpheus as Yellow 75). *Done* (2026-12-03):
  an army filled from nothing already spent all but 0–2 points since the prices of 2026-11-29; one filled from its
  throne, as every bot's draft is and a person's often, measured over 50 armies, kept 31 on average (its throne at
  the back) and 63 (at the front), a third of those with no leader and a square empty. Three causes, fixed: infantry
  took the free square furthest forward, a throne on the front rank too, so no leader could join; an army then
  wanting nothing of any class it could still be given stopped with squares free; and an army filled from its throne
  never spent what was left on dearer pieces, as one dealt does. Now none is left without a leader or a square, and
  the same 50 keep 0.1 points on average. Games already drafted keep their armies.
- **Promotion races, reworked** (the user: two steps away shares the threat with a lucky roll, "1 in 3?", four with
  a regency, "1 in 9?"; "the point value is its value as a target, not its value as a weapon"; and a regent may
  move a piece promoted where the team attacks away before the team can take it). *Done*: an enemy Pawn up to four
  steps from promoting counts, by its own moves, each nearer, onto empty cells but the last; as likely as its army's
  turns before the team's next (its own seat's and each commanding ally's) give it that many moves, each turn one,
  as likely as its dice, and a second, a third as likely; promoting where the team attacks, only as likely as a move
  more to get away. What it counts is the weapon: what the team would lose to the piece it becomes, more than to the
  Pawn there, and what the team could win there less, for the kind it may become that reaches farthest; *Proposed*,
  the attacks and defences it makes at once only.
- **Drafted armies kept** (the user, 2026-11-29: "I really don't see why changing prices should stop in progress
  games from playing"). *Done*: once a draft is over, a game's first action keeps its armies as drafted (pieces,
  thrones, palaces, lifts, what each kept), as a deal keeps what it dealt, and how many actions drafted them; the
  game replays from them, its picks not checked again against prices since changed. Games drafted before are kept
  once, as the server starts, while their picks still replay.
- **Consistent prices** (the designer, 2026-11-29). *Done*: palace pieces' reach counted inside their palace,
  without a flat −2 (the Guard 4, below the Minister's 5; the Generals 70 and 66; the Advisor 2); the Janggi
  Soldier's palace diagonals counted once, not three times (4); the Amazon without a bonus for no power (35).
  Budgets 122, 136, 214. [pieces.md](grand/pieces.md#consistent-prices).
- **The workbook's premiums in step** (2026-11-28). *Done*: `docs/Other Potential Pieces.xlsx` prices promotion as
  play has since 2026-11-28 (what the promoted piece does more, a leader's 60 aside, over `PremiumLength` 8, rounded,
  `MostPremium` 5 at most), and `Values/` with it, so the sheet's values are the prices again: no price changed.
  The Guard keeps its 6, no longer tied to the Minister (now 5). [pieces.md](grand/pieces.md#promotion-premium).
- **Promotion races, the team's own Pawns** (the user, 2026-11-28: take "the one blocking an ally's Pawn from
  promoting"). *Done*: what the team could gain promoting, counted as the enemy's threat is but from an enemy's
  seat, weighs among the team's chances; a Pawn whose way is blocked counts nothing, so taking the blocker pays.
- **Hiring to deny, by threat** (the user: "A Pawn(S) isn't really much of a threat, but a Dragon Horse is a big
  one"). *Done*: the mercenary hired is the one reaching the most squares on an open board, and only one reaching a
  King's 8 or more (*Proposed*).
- **Prices by board size** (asked whether reach should be counted over every square, the designer asked for
  numbers; shown them: "Let's simplify to the 8x8 price on every board. Making it more expensive either means the
  game gets slow, we need to increase the budget (which begs the question why we raised the price), or users need to
  do the work of raising the budget when they create the games"). *Done*: every board plays at the 8 × 8 price; the
  quick games' budgets, a formula over the prices, follow: small 117 → 123, medium 137, large 256 → 217
  ([pieces.md](grand/pieces.md#prices-for-each-game)). A game stored before replays at the new prices; one whose
  draft no longer fits them does not (Grand Legions is a preview; no edition kept).
- **A market in the draft** (prices rising with each bought, discounts): an idea, not wanted now
  ([backlog](backlog.md)).
- **Athena's view of the board** (the user doubts seeing pieces by class): Athena sees each piece by its exact kind
  already; attack vectors and squares' attackers and defenders are in the [backlog](backlog.md).

## Asked 2026-11-28

- **End proposals time out** (P15: for players who do not answer, the answer defaulting to keeping the game going).
  *Found done* (2026-12-03), since 2026-10-26: each player asked has the `end-answer` timer, 60 seconds on the
  server, and an answer not given in time is a refusal, so the game goes on ([rules.md](rules.md) §10). Tests:
  `Chaturaji2027RulesTest` (the timer and its default), `GameServiceTest` (a timed decision run out of time decided
  by its timer).
- **A lift kept on promotion** (P17: where it still means something for the new kind). *Found done* (2026-12-03),
  since 2026-11-26: a piece promoting keeps each lift bought for it that its new kind may also have lifted, the rest
  gone with what it was. Test: `OwnPromotionTest`.
- **Promotion races, first part** (the user: Green's Rook took a lone Horse rather than the enemy Pawn about to
  promote; and Green blocked a Pawn promoting onto a square the team attacked, rather than letting it promote and
  taking what it became). *Done*: Sage, and the bots that weigh a position as it does, count an enemy Pawn a step
  from promoting, whose army moves before the team's next, as a threat worth what it would gain promoting (the
  dearest it may become, less itself; as likely as its dice), so taking it pays; one that would promote onto a
  square the team attacks does not count, so blocking it gains nothing.

- **Hiring to deny** (the user: "If they captured a mercenary, even if they don't need it, if they are sufficently
  ahead on points, they might want to hire a mercenary even if they don't need it, just so it doesn't escape and
  return to services of their enemy", weighed against the margin and the tempo). *Done*: Sage, and the bots that
  play as it does, hire the dearest enemy mercenary they hold when the team's lead stays clear after paying (half
  as much again as the ruleset's clear lead) and no capture is to be had this turn; *Proposed*, the thresholds.

- **An escaped piece landed in an enemy's palace** (the user's bug report 6af1fead, game d52e11db: "How did Green's
  Amazon escape from me into the c5 square in my palace rather than its own kingdom?!"). Its own square, d6, held
  Green's own Janggi Guard, so it went to the free squares fewest king's steps away, wherever they were; c5 was one.
  *Done*: those squares are its own kingdom's; when it is full, those of no other army's kingdom or palace; only
  then any (rules.md §7), for a ransom too.
- **The Lance priced 34 on the small board** (the user). *Done*: promotion premiums of what the promoted piece
  does, over the board's length, 5 at most ([pieces.md](grand/pieces.md#promotion-premium)).
- **Athena did not surrender** (the user's bug report 48e2bdcf, game c36ebe90: "Athena is down 100 points and has
  no material other than two guards trapped the palace. Why doesn't she surrender?"). Replayed: she proposed the
  end on turn 51; Sage agreed, and Random, her ally, with nothing of its own left on the board, refused, as its
  temper wants more than twice the hope gone; her team then waits 12 turns to ask again. *Done*: a bot with nothing
  of its own on the board takes its ally's word for the end, whatever its temper. The position is a test. Then
  extended (the user: "nothing left with real mobility on the board. Pieces trapped in palaces or behind rivers
  aren't going to turn the game around"): nothing that could take an enemy piece within 10 of its own moves, by the
  moves the rules allow it.

- **Tactician played on instead of retiring for a draw** (the user's bug report 5d93ea0c, game 078a448e: the user's
  Black Raja retired on Yellow's throne with the scores level; Green, Tactician, its ally, left with its Raja alone,
  "should have retired the green raja so it would also be worth no points, still resulting in a tie. Instead, it
  continued to play until it lost"). Replayed: Green could have retired for the draw on six turns running. *Done*:
  a bot retires when retiring ends the game at once as a draw and the enemy has more pieces on the board
  (rules.md §10). The position is a test.
- **Bug reports could not be read back** (the user: "why would you create a report a bug button and then not be
  able to retrieve the reports?"). *Done*: `GET api/bug-reports/{id}`, and
  `py -3 scripts/fetch-histories.py --report ID` saves a report with its game, cut to when it was sent.
- **Don't take an enemy leader whose throne the team holds** (the user, of the same game: "I didn't want green to
  capture the yellow raja because I didn't want the yellow raja to potentially escape back to the throne"; "It was
  much better to keep it on the board as a weapon"). *Done*: a team leader on an enemy throne whose owner's leader is
  a prisoner counts as exposed, by that leader, the prisoner and the throne's army, as likely as the doubles over six
  rounds; an ally of the holder leaves that leader on the board. The position is a test.
- **Bots still too eager to end the game** (the user: "Red/yellow is only up 8 points and they don't have that much
  more material"). *Done*: each temper wants more of the clear lead, on points and on the board alike:

  | Temper | Bots | Clear lead wanted, before | Now | Chaturaji 2027 |
  |---|---|---|---|---|
  | Realist | Sage, Tactician | ¾ | 1¼ | 12.5 |
  | Even | every other bot | 1 | 1½ | 15 |
  | Dogged | Random | 2 | 3 | 30 |
- **Athena sees the board** (backlog §1, 2026-11-20, 2026-11-27). *Done*: the board-seeing network beat the shipped
  one 124 to 76 in 200 paired games, and shipped ([ai-assessment](bots/ai-assessment.md) §1.3).
- **Palamedes dealt a King and two Men of 288 points, and a score of 0** (the user). *Done*: every piece counts in
  its class's average, whatever it may promote into; every piece eligible but for its price or a bot's own way
  ("seldom is not never!"), no price cap; once the kingdom is full the dealer makes pieces dearer, then buys
  lifts; what is left starts the army's score, as a draft's does, and a kept deal keeps it.
- **The program's proposals reviewed** (the user: "Let me know if you made any other very questionable
  'proposals' which I should review"). Twenty that change play were listed; all *Stated* as they stand, with these
  words: dealing's outliers rare, under 10% or even 5%, the peak at 80% of the median "reasonable"; custody only by
  the custodian's own move, variants perhaps later; a fled Tafl King keeps the enemy from scoring its leader ("fear
  can be the better part of valour"); back-to-back swaps for any piece that may (Pawns, the Lance from the next
  square only, the Xiangqi Soldier); a piece brought back by escape or freed by the enemy lets a retired player
  rejoin; a promoted piece keeps a lift where it still means something; where a palace may move, pieces may be
  returned, the palace moved, and bought again; what taking several is worth is the program's call. What is left to
  build of them is in the backlog: dealing's spread measured, what taking several is worth, end proposals timing
  out, a lift kept on promotion, forcing a won game.

## Asked 2026-11-27

- **Argus and Sage give up too soon** (the user: Argus "proposes defeat within the first three moves -- while he
  still has his raja and rook"; Sage likewise, with the user's Rook left against none). A bot called its game
  hopeless when it trailed by more than the pieces it could reach in ten rounds were worth, its own pieces standing
  where they were; boxed in, that is next to nothing. *Done*: a bot proposes no defeat while its team keeps a hope
  as the user put it for the enemy (2026-11-26): a leader, a heavy piece, or a Pawn a step or two from its promotion.
- **Sage and Argus waste Rooks** (the user: Argus "like to throw my black rook at red horses where it is
  invariably taken"; Sage took a Horse two Pawns guarded with its Rook, and left a guarded Pawn to threaten a
  blocked one; "the bots do not adequately value position above points"). *Done*, as far as weighing goes
  ([ai-assessment](bots/ai-assessment.md)): a loss next weighs at least what it would cost; a retake counts only as
  likely as its dice; a second piece left to be taken counts for half besides the first. Both of the user's positions are replayed as tests. Seeing the position itself is the real
  AI bots' item (backlog §1).
- **Are the dice fair?** (the user, seeing Yellow's first roll move its Raja and Rook, and Red's two Boats). *Found
  fair*: each die is the server's shared random generator, 1 to 6 alike; only a development server's scenario fakes
  them. The faces are weighted by kind: the Rook has two faces of six, the Raja and Pawns two, so Raja and Rook come
  up together one roll in about four and a half; a double Boat one in thirty-six. Measured on the server's 130
  finished games (`scripts/dice-check.py`, 12,114 dice): every face within chance of a sixth (chi-square 9.24 on 5),
  the two dice independent (39.41 on 35), doubles 16.6%, and no two games opening on the same rolls.

## Asked 2026-11-26

- **A less neutral End Game** (the user): the button reads Declare Victory, Propose Draw or Concede Defeat, as the
  team stands on points; pale amber while the game is open, going towards bright green or red as the others are
  likely to agree, by points and material; flashing for a sure thing; and a player asked is asked "Accept Victory?",
  "Accept Draw?" or "Accept Defeat?". *Done* ([rules §10](rules.md)): how sure is the stronger side's points and
  pieces' worth over the weaker's, on a log scale, past doubt at ten times (*Proposed*); a sure thing, ten times the
  points and ten times the pieces' worth (*Proposed*).
- **Lifts on the piece cards** (the user): a toggle to draw how a piece moves with its lifts, on unless the player
  last turned it off. *Done*: "With lifts", above the drawing, for a piece with a lift.
- **A promoted piece keeps its lift, where it makes sense** (the user). *Done*: where the kind it becomes has a
  restriction of the same sort to buy off ([specification §6.2](grand/specification.md#62-points-scoring-and-spending)).
- **Athena's night learning stopped on the small Grand Legions board** (the user's overnight log: the BotRunner's
  `--learn` exited 2). The network of round 4 no longer fitted the position encoder, which sized a network by the
  kinds the first seed dealt, so that a rebuild after the catalogue changed what that seed deals made it unreadable;
  and a network so sized never saw the kinds other deals gave. *Done*: the encoder counts every kind the ruleset
  plays. The night's Grand Legions networks start again (Chaturaji 2027's, the one shipped, is unchanged).

- Stage 2: choosing a quick setup for one's own kingdom in a game set up by hand. *Found done* (2026-11-26), with
  the draft: a player drafting their own army may have the rest filled at any point; from an empty kingdom, that is
  the army a quick game would deal them ([roadmap](grand/roadmap.md)).
- **Boat triumph (§9)**: a nice-to-have; the condition is so unlikely that no one may miss it. *Done*
  ([rules §9](rules.md#9-boat-triumph)): a Boat moved to make one of every army's Boat on the four cells of a 2 x 2
  square takes the other team's Boats there. *Stated* (the user's answer the same day): it is the capturing Boats,
  the triumphing team's, that the triumphing player and their ally may both move, until each is captured; and the
  team scores three times what the captured Boats would score taken one by one, the triumphing player twice and
  their ally once. *Stated* (the user's next word, the same day): a Boat moved, escaping or promoted onto the square
  makes a triumph, one ransomed home does not; a freed Boat is no longer shared.

  | Boats taken (worth 2 each) | Triumphing player | Ally | Team |
  |---|---|---|---|
  | 2 | 8 | 4 | 12 |

- **The lobby, insanely slow** (the user): "A player shouldn't need to see the leaderboard to start a new game."
  *Done*: the lobby's panels load each on their own. *New game*, the games list and the leaderboard show as soon
  as the catalog arrives, without first waiting to learn who is signed in or for the games to be listed. Whether
  *New game* starts open follows the games listed last.

  "The loading the leaderboard should not need to replay games!" *Done*: a leaderboard reads only the ratings stored
  as each game ended, never a game. Ratings come only from finished games. The abandoned-games count shown beside
  them (games waiting a day for that player's move) is counted in the background every 10 minutes, from each game's
  saved summary, without replaying anything, and kept; a leaderboard shows it as last counted. Before the first
  count after the server starts, it shows "?" rather than a 0 it does not know. Before this, every uncached request
  replayed every idle game, about 2.7 s.

  The page itself, timed in the browser afterwards (2026-11-26, the itch page's frame):

  | Load | Framework | First API answer | *New game* shown |
  |---|---|---|---|
  | First (3 MB downloaded) | 0.2 s | 1.2 s (catalog, sign-in) | 1.8 s after the page |
  | Again | cached | 0.03 s | 0.5 s |

  The browser's own work is small; a slow first visit is the network's (a DNS lookup took 4 s that time).

- **A quick game's ally the other way about** ("On an easy game, my ally should be a strong bot; on a hard game, my
  ally might be a weak bot"): `GameStarter.QuickSeats` seats the enemies as hard as asked and each ally from the other
  end, never one bot twice while there are others.

  | Quick game | Enemies | Ally |
  |---|---|---|
  | Easy | The easiest | The strongest |
  | Medium | Any | Any |
  | Hard | The hardest | The weakest |

- **Bots proposing an end, each by its own temper, and not while the enemy has hope** (F6; the user's words: "a
  team still has hope while it has at least one raja or one rook between them or a pawn just a step or two from
  promotion"; "bots on the same team will wait when proposals made by their teammate have recently been rejected"):

  | Temper | Bots | Clear lead wanted | Hope counted at |
  |---|---|---|---|
  | Realist | Sage, Tactician | ¾ | 1.25 × its face |
  | Even | every other bot | 1 | 1.25 × its face |
  | Dogged | Random | 2 | 2 × its face |

  Whatever the lead, none proposes while the enemy team has a leader, a heavy piece (Chaturaji's Elephant, Grand
  Legions' heavies) or a Pawn within two steps of promotion; and a refusal makes the whole team wait 12 turns.
- **The small game's kingdoms 3 × 2** ("the GL small game with a 3x3 (9) kingdom likely gets more pieces than a
  medium game with 4x2 (8)"): it got as many, both aimed at eight. Now:

  | Game | Kingdom | Cells | Pieces aimed at |
  |---|---|---|---|
  | Small | 3 × 2 | 6 | 6, its minimums |
  | Medium | 4 × 2 | 8 | 8 |
  | Large | 6 × 3 | 18 | 16 |

  Changed in place: games already dealt keep their armies. The small kingdoms no longer touch (3 + 2 of the
  side's 6), and the Western Pawn there costs 11, not 12, having further to go.
- **The custom setup in tabs** ("too long to comfortably fit on the screen"): each group is a tab (Seats, Armies,
  Board, Pieces, Play, Players, as the game has them), one panel shown at a time, the Seats first; *Play* stays below
  them all.
- **Several leaders in one army** (the grand roadmap's Stage 3; the backlog's "check what the composition edition
  already does"): *Checked*, and found done. The composition edition deals a leader for every 20 pieces, and every
  rule that names "the Raja" asks of any leader:

  | Rule | Where | With several leaders |
  |---|---|---|
  | Command of an army, by its throne or a leaderless ally | `ThroneControl` | Any leader; tested with two |
  | A leader taken on its throne; entering a throne | `Chaturaji2027Rules` | Any leader |
  | The empire | `Chaturaji2027Rules.Empire` | On a team's last leader taken |
  | A leader ransomed | `Ransom.PointsOf` | Each leader, by its kind |
  | A team lost with no leader left | `GameEnd.LeadersLost` | Any leader on the board |
  | Scoring by piece value, the bonuses times 10 | `Scoring/grand-legions.json` | Until playtesting says otherwise (**Q14**) |

- **Start rows, the kingdom's height**: in Grand Legions, the Western Pawn's start rows default to the kingdom's
  depth at every size, unless the game's creator sets others.

- **The setup menu, organized**: *Custom* groups its options under headings, with a space and a rule between them:
  Seats, Armies, Board, Pieces, Play and Players. Under Pieces, the leaders' options are together (all gone, team
  lost; the face-off pause), and so are the infantry's (start rows; promotion at the right edge).

## Asked 2026-11-25

- **The face-off's pause** (*Stated* 2026-11-04, Grand Legions specification §6.4): a setting of the game may
  pause it when the chance first comes, so that the player has it explicitly before anything else happens.

  *Done* (2026-11-26): in *New game*, for a game whose pieces may call a leader face-off, **Face-off ⏸**: seconds,
  from 5 to 120 (*Proposed*), none by default. When a person's General first faces an enemy leader, the table
  shows ⏸ and the seconds left; meanwhile only that player may act, the face-off included, and no bot decides. The
  pause comes once for each chance, however long it then holds; a bot's General decides at once, as before.

- **Start rows as a setting** (*Stated*, Grand Legions specification §3): how many rows count as start rows (2)
  may be a setting of the game.

  *Done*: in *New game*, for a game whose armies have start rows (Grand Legions), **Start rows**, from 1 to 6
  (*Proposed*), the game's own 2 shown until another is typed, and remembered with the rest of the setup. A Western
  Pawn that starts within that many of its army's rows may make its two-square first move; *Play again* keeps the
  number.
- **A player's card, their other games** (*Stated* 2026-11-12): beyond their standing at the game, which it shows,
  their other games.

  *Done*: a player's profile, opened from their name, adds a table **At other games**: for each other game they
  stand at, its name, their Elo, experience, and games won, lost and drawn there, from that game's leaderboard;
  none, if they have played only this one.
- **One rating system for the whole lobby** (asked 2026-11-20, not urgent): the rating system chosen on the
  leaderboard should hold for the whole page, the New game dialog's bot strengths included.

  *Done*: choosing Elo, Glicko-2 or TrueSkill on the leaderboard relabels *New game*'s strengths and bots at once
  ("Hard bot (TrueSkill 16.8–19.9)"), and the choice is remembered for the next visit. The server sends each bot's
  TrueSkill at each ruleset, counted from its Elo as its leaderboard row is; its Glicko-2 is its Elo. As both come
  from its Elo, the strengths group the bots as before.
- **The lobby, faster** (asked 2026-11-25): show the layout at once, each panel (Games, Leaderboard) with its own
  spinner, and *New game* usable before the rest arrives; returning to the lobby should not wait on everything
  again; the ratings cached.

  *Done* (#348): the lobby lays itself out as soon as it knows the games and who is playing. The games list and
  each leaderboard show their own spinner until they come, and *New game* works meanwhile. Returning to the lobby
  shows what it showed last at once and then refreshes it. The server keeps each leaderboard for a minute, or
  until a game is rated, instead of working it out again for every request (*Proposed*).
- **Custom game options**, the first (asked 2026-11-25): a team with no leader left has lost.

  *Done*: **Leaders: All gone, team lost**, among the game's own options in *New game*, off unless ticked, kept
  with the game's first action and remembered for the next game. With it on, once only one team has a leader on
  the board, that team wins at once; if a capture leaves no team any, a draw. A leader off the board does not
  count, however it left, held prisoner or fled as the Tafl King may, until it escapes or comes back (*Stated*
  2026-11-25: "if it isn't on the board, it isn't on the board").
- **Custom game options**, the second (asked 2026-11-25): each player's idle time, set by whoever creates the game,
  the same for anonymous and signed-in players, after which the turn passes.

  *Done*: **Turn time ⏱** among the game's own options in *New game*, in seconds, from 10 to a day; empty, no
  limit, as before. Kept with the game's first action and remembered for the next game. A person (or an AI over
  the API) deciding without a rule's own timer has that long from their last decision, or their turn's start; the
  table counts it down, and once it is up the host passes for them, as when everyone stops waiting for a player
  away, and they have missed a turn. If everyone has already stopped waiting, whichever time is shorter passes the
  turn. The server's bots are never timed. A game no one has open passes the turn once someone opens it
  (*Proposed*).
- **Field promotion** (asked 2026-11-25, Grand Legions only): a piece that has stood on an enemy throne for 10
  turns may, if its player chooses, promote into a Silver General, and the player then also scores the bonus for a
  leader on an enemy throne.

  *Done*: as each army's turn ends, the game counts a turn more for each of its pieces, leaders apart, standing on
  the throne of a seat not its ally; a piece that leaves, or is taken, starts again from nothing. Once a piece has
  10, its player may promote it into a Silver General, free, and scores the throne-entry bonus, as a leader
  stepping onto that throne does. Only the army's own turns count, ten rounds (*Stated* 2026-11-25: "the piece
  needs to sit there for awhile to earn the promotion").

  *Widened 2026-12-03* (the user: holding a throne that long "is really an accomplishment considering how much the
  board can change", and a piece "might need to make a very long journey to get to the allied throne"): any throne
  counts, the army's own and an ally's as well as an enemy's. Promoting scores the bonus only on an enemy's throne,
  as a leader entering one does.
- **Naturalization** (asked 2026-12-03, Grand Legions only): "if a piece spends 20 uninterrupted rounds in an
  allied kingdom, it can 'petition for naturalization' and if both the player and the ally agree it becomes the
  ally's piece".

  *Done*: as each army's turn ends, the game counts a turn more for each of its pieces, leaders too, standing in
  an ally's kingdom; any other piece starts again from nothing, so a piece out and back on one roll keeps its count.
  Once a piece has 20, its player may petition on their turn ("Ask that your ... become Green's"); the play waits
  while the ally welcomes or refuses it, a minute on the clock, refusing if it runs out. A refused piece may ask
  again on a later turn. The bots answer and petition by the user's ideas (2026-12-03): grant if the bot is not the
  weaker player by points, or if the piece, the bot's, would attack an enemy where it stands, or would move on more
  turns (its owner commanding the bot's army too); petition by the inverse, but only when the ally leads outright.
- **Defection** (asked 2026-12-03, Grand Legions only): a piece long in an enemy's kingdom, capturing nothing, may
  defect to it; the enemy, not the piece's owner, decides, and turning it away starts its count again.

  *Done*: 20 rounds (*Stated* 2026-12-04: "keep it at 20 for now"), counted as naturalization's are, and
  reset by any capture. As its army's turn ends, the first piece due is offered; the play waits while the enemy takes
  it in or turns it away, a minute on the clock, turning it away if it runs out. The bots take a defector in unless
  it is a liability (*Proposed*): attacked where it stands by an enemy of theirs while it attacks none itself.

## Going public (playtest of 2026-11-04)

- **N33** The sign-in corner, top right, tidied (*Stated* 2026-11-11, near the top of the list): no more "Signed in
  as ... Profile, Sign out, Delete account" laid out in a row. It shows one of three things:
  - to a player not yet known, one clear call to say who they are, which leads either to an alias for the session
    or to signing in;
  - to a player playing anonymously, the alias taken for the session: always unique, never the same as another
    anonymous player's at the same time, nor as any username a signed-up player has chosen;
  - to a signed-in player, their username, with a down arrow beside it opening menus and dialogs to add identity
    providers, change what their profile shares, sign out, or delete their account.

  *Done*: the corner shows **Sign in, or choose a name**; a guest's alias, with "(guest)"; or the player's
  username with a ▾ opening **Profile and sign-in services**, **Sign out** and **Delete account**. The server
  holds each guest's alias for twelve hours from when the page last asked after it (*Stated* 2026-11-12),
  offering "Ada 2" when "Ada" is taken ([http-api.md](bots/http-api.md#a-guests-name-for-the-visit)). A guest
  claiming a seat sends their alias token too, and a guest's name that a player goes by, or another guest holds,
  is refused (*Proposed*): no guest can sit under another's alias or a player's username. A name no one holds is
  anyone's, so a program playing as a guest needs no alias (*Stated* 2026-11-12).
- *(Stated 2026-11-12)* A player's card: clicking a player's name shows what is useful to know of them, their Elo
  and experience among it. *Done* in part: the dialog a name opens, at the table or on the leaderboard, adds how
  they stand at the game, from its leaderboard: Elo, experience, and games won, lost and drawn there; or that they
  are not on it yet; and, since 2026-11-13, their three winning streaks there (of every game, of rated games, of
  games against people), each with the mean Elo it beat, a row each. More may follow (their other games).
- **N2** The database stays as it is through every change, by migrations; never wiped (*Stated*).
- **N3** A leaderboard, for players to compete for; with each player's Elo and their **experience**: each time
  a player is on the winning team, they gain their own points plus their team's (*Stated*), changed
  (*Stated 2026-11-12*, as a stronger ally gave more): their own points earned, and as much again times their
  share of their team's, so that carrying a weak ally gains more than being carried by a strong one; alone, it
  is twice their points, as before (`StandingService.ExperienceOf`; past games recounted by the migration
  `RecountExperience`). Each player's
  statistics also count the games they won, lost, drew and abandoned (*Stated*). *Done*: the **Leaderboard**,
  a panel of the lobby, lists, game by game (opening at the game last started), the signed-in players by Elo,
  with their experience, points and
  games won, lost, drawn and abandoned. A game is abandoned by a player while it is not over, has no guest at it
  (such games are purged instead), has been untouched for 24 hours, and waits for that player's own move; waiting
  for someone else's, it counts for no one, and once the player moves it counts no more (*Stated* 2026-11-06).
  Each finished game counts once, within a minute of ending (within seconds, since 2026-11-19), for every
  signed-in seat but one their own AI played; everyone starts at 1500, K is 32, and each team is rated as the mean
  of its seats (a bot's by its rating at the ruleset, a guest's 1500), its expected score the average against
  each other team (*Proposed*).
- The lobby's list of games:
  - **N20, N21** Filter by players or bots (wildcards allowed, any seat), several at once ("Bob and Joe, and a
    seat open"). *Done*: a Players box takes names separated by commas, "Bob, Jo*, open"; `*` for any letters,
    `open` for an open seat, `person` for anyone's, a bot by name or id, case not counting (*Proposed*).
  - **N20** Each game says when it was created, whether it has started, when its last move was made, and
    whether it waits for someone to take an open seat or for a player who went away to come back. *Done*: the
    lobby says when each game was created and last changed, whether it waits for players or has not started, and
    who at it is away ("Yellow away"), as the game was last saved (`awaySeats`); a game not saved since then shows
    no one away until its next move.
  - **N20** Abandoned games are purged: any game with a guest in it and no activity for 24 hours, and any game
    waiting for a signed-in player who has not signed in for 31 days. *Done*, for games not over only
    (*Proposed*: a finished game's history is public and rates its players). Waiting for a player means it is
    their seat to decide, and the game unchanged for 31 days too; a player not signed in since when they last
    did was kept is never counted gone (*Proposed*).
  - **N20** On signing in, a player is reminded of every game waiting for their move, oldest first, and
    encouraged to end those they no longer play and resume the oldest of the rest. *Done*: the lobby of a
    signed-in player opens with **Waiting for your move**, every game whose seat to decide they claimed (not
    one their AI plays), the one changed earliest first, each with a **Back to** button that resumes the seat
    held in this browser or else takes it back (`GET api/players/me/awaiting`). Signing in or out reloads the
    lobby.
  - **N20** A signed-in player may take back their own seat from any device, signed in as themselves
    (*Stated* 2026-11-06), so that the reminder can list every game waiting for them, wherever they claimed
    it. *Proposed*: the server hands that browser a new token for the seat, and the old one no longer works.
    *Done*: in the lobby, a game whose seat the player signed in claimed, and this browser does not hold, has a
    **Back to** button, which takes the seat back (`POST api/games/{id}/seats/{seat}/take-back`). A seat their
    AI plays stays the AI's (*Proposed*).
- **N24** Athena takes Pawns with its Raja and Rook (Elephant) when that only loses them: not a real sacrifice.
  *Done*: Athena now subtracts a twentieth of what an enemy could take next from its network's judgement
  (*Proposed* weight). Against Sage it went from about 63 Elo behind to about 17 behind.
- **N31** In a game all but won, Athena played as if at random: it passed over a sure taking for a roll, drifted
  pieces about, moved a guarded Elephant somewhere worse, and parked a Boat on an enemy throne, where only an allied
  Raja would do any good. Its network judged every move there all but alike, and its guess at the margin swung by
  six points between quiet moves. *Done* (*Proposed* weights): it no longer counts the network's margin for a game
  going on; Sage's appraisal, at a five-hundredth of a unit (`NetworkValuing.Steadiness`), settles what the network
  leaves even; and each of its team's pieces other than a Raja on an enemy throne costs it two of those units
  (`NetworkValuing.Blocking`): less than a Pawn taken, and far less than a piece kept from being taken, so that it
  still goes onto a throne to take or to escape (*Stated*: boats should attack an enemy, a Raja most of all, on a
  throne), but neither parks nor lingers there. Against Random, Argus and Sage it now rates about 47 Elo above Sage.
- **N32** The lobby lists the games waiting for a signed-in player's move, but not their other games in progress:
  a game waiting on someone else is found again only through the Players filter. A **Mine** list (*Stated*).
  *Done*: the lobby's **Show** offers a player signed in **Mine**: their games not over, at seats they claimed signed
  in, whoever's move it is (`GET api/games?player=`).
- AI clients (*Stated*): two complete sample clients that play on Zaturnava, one by **MCP** and one by **UTCP**.
  Both decide by the same shared project Athena uses, compile and run apart from Zaturnava, and document how a
  developer makes their own bot from them. MCP: *Done* as [McpSampleBot](../samples/McpSampleBot/README.md), for
  now with the HTTP sample's mechanical mind, until the engine and Athena's network are packages it can take
  (the backlog's developers' section). UTCP: *Done*: the server serves a [UTCP manual](bots/utcp.md) at `utcp`
  (the MCP tools, by the same names, each a call to its HTTP route), and
  [UtcpSampleBot](../samples/UtcpSampleBot/README.md) plays by it, with a small UTCP client of its own, as there is
  no C# one yet.
- Grand Legions (preview until these are done):
  - **N25** Letters as pieces, ambiguous ones, make it nearly unplayable: it needs its own pieces' symbols.
    *Done*, as asked: every piece has a symbol of its own, as chess's pieces have theirs (King, Queen, Rook,
    Bishop, Knight), and the elephants the elephant; like pieces have like symbols (Stated; see
    [spec §8](grand/specification.md#8-the-page)). A class's emblem with letters, as first done, was not
    playable alone; the class's emblem is now drawn small beneath the symbol, so that the class is told too, with
    every piece's own abbreviation beside it (Stated). The emblems are pictures, not a map's frames, which were too
    alike and abstract to tell apart (Stated 2026-11-06): a flag, crossed swords, a stirrup, a weight, a bomb; the
    Courtier a plumed cap (Proposed). Rivers wave, rather than run straight. Still to come (in the backlog): lifts
    as small badges above the symbol, one per kind of restriction, once a piece's lifted restrictions are kept in
    the game.
  - Each game's pieces priced on its own board, from its actual dimensions, not values set per size (*Stated*
    2026-11-06; [pieces](grand/pieces.md#prices-for-each-game)): on the small board the Giraffe cannot move
    from the centre, yet costs what it does on 8 × 8. *Done*: reach counted from the centre of the actual
    board, and the promotion premium over the actual distance, adjust the sheet's value.
- The piece cards (*Stated* 2026-11-06): a **Cards** setting at the table turns them off and on, remembered;
  and a card may be dragged by its title anywhere on the screen, where it opens from then on. *Done*. The lobby
  says, under Quick game and Custom, that Custom is how to play other people.

## Seeing what happens

- **25** In the lobby, say when each game started (who plays, how many moves and which seats are
  open are shown). *Done*: each game says when it was created and last changed ("created 3 h ago, last change
  5 min ago").
- **Scenario games on a development server** (asked 2026-11-19): an optional filter hiding them from **Waiting for
  your move** and the games list; and a way to be rid of them, a button deleting them all, or each deleted as the
  player leaves it. *Done*: where the server offers scenarios, the lobby offers **Hide games started from
  scenarios**, hiding them from both lists and remembered with the list's other filters, and **Delete every
  scenario game**, which lets go of them all at once (*Proposed*: the button, not deleting each as it is left,
  which would lose a game the player meant to come back to). A server offering no scenarios refuses the deletion
  as forbidden. Games are told apart by their first action, so no column was added to the database.

## Rules, as asked in play

- **Swap or capture** (asked 2026-11-19): with Safety off, a move onto an ally that could also swap with it asks
  "Swap or capture?" rather than assuming the swap. Needs the rules to offer capturing a swappable ally as an
  action of its own, beside the swap. *Done*: where a piece back to back with an ally's may also take it (while an
  enemy leader holds that ally's throne, and the piece takes straight ahead), the rules offer both, the capture a
  move that says so (`captures`, said only then, so every move recorded before means what it did). With Safety
  off, the page asks **Swap or capture?**, with the swap's own label (green) and **Capture it** (red, 2026-11-20:
  both had been dark buttons on a dark panel); with it on, the capture is
  kept back as any taking of the team's pieces is, and the swap is made at once.
- **Dice off** (asked 2026-11-19): a game's creator may turn the dice off, in Chaturaji 2027 or Grand Legions,
  making it a pure abstract strategy game. *Done*, as accepted: a lobby checkbox, **Play without dice**, shown for
  any ruleset that rolls dice (`HasDice`), remembered as last set, and kept by Play again. The setting is recorded
  in the game's first action (`dice-off`, on a deal, or on a `setup` action of its own for a game not dealt), so
  the game replays as played; a game from a scenario keeps the scenario's dice. The state says it
  (`AreDiceOff`), and the rules ask that one place: no roll-off (its opener opens, see below), no
  roll offered at a turn's start (while an enemy leader holds the seat's throne, a pass instead of the roll), so
  no doubles and no escapes; a game still drafting opens so once drafted. The games list marks such games **No
  dice**; the guide and the AI tools' description say what changes; bots need no telling, since they choose among
  the legal actions. Players and bots are rated apart, under the game's id plus `-without-dice`; a bot's Elo
  shown there is its rating at the game's sizes.
- **21, 22, 26** (rest) The idle-rounds safety net as a per-game setting. *Done* (2026-11-19): in a custom game,
  **All-pass rounds to end** (named **Idle rounds that end the game on points** until 2026-11-20, which was
  unclear; the whole told on hovering) takes any number of 1 or more, the server's own (3) shown until one
  is typed, remembered as last set and kept by Play again. It is recorded in the game's first action
  (`idle-rounds`, on a deal or a `setup` action), so the game replays as played, and the rules count to it in place
  of the server's own; a game from a scenario keeps the server's.
- **Dice off: who opens** (asked 2026-11-19): not always Black, which would favour a creator playing Black. *Done*:
  under **Play without dice**, **Who opens** offers *At random* (the default) or any seat by its colour, remembered
  as last set. The server draws a random opener when the game is made, by its own dice, and records the seat in the
  game's first action (`opener`), so the game replays as played; the rules open with it (`GameState.Opener`), a
  drafted game once its draft is done. Play again draws anew. *(Stated)* While an enemy leader holds a seat's throne,
  a game without dice passes instead of rolling: acceptable for now, to be playtested.
- **Bots' kinds on the leaderboard** (asked 2026-11-19). *Done*: the board of players and bots together marks 🧑 a
  person, 🤖 a bot; a bot playing by an AI, as its profile says (`UsesAi`, now on each bot's standing too), the same
  robot tinted teal (2026-11-20: a brain icon read as a blob, unlike the others); today Athena and Pythia. No key, in
  words or icons: each icon in the list names itself on hover.

## Look and feel

- **The leaderboard reshaped** (2026-11-20: the lobby jumped about at each choice; lopsided; columns far too wide).
  Games and leaderboard each hold half the lobby, locked. A board or rating chosen is shown from what the server
  already gave, nothing asked again, so nothing on the page moves. Board and Rating sit on one line; the first column
  is "Rating" whatever the system. Every number's heading reads upward, so each column is as wide as its figures; a
  streak's mean Elo beaten sits under its count. Only the table scrolls, if it must, never the panel's text.
- **Dice audited** (2026-11-20: "Sometimes it seems like the bots, especially Sage, get lucky rolls far too often").
  `scripts/dice-audit.py` tallies every face rolled in the finished games by who rolled it: over 129 games, Sage's
  2,949 faces were the most even of anyone's, its doubles below one in six. Bots never roll: the server rolls for
  every seat.
- **Games no one watches no longer wait on a server bot** (2026-11-20: "does it really make sense for the game to be
  waiting for a bot?"). A server job plays on any game whose next seat is one of the server's own bots and that has
  sat unchanged for 15 seconds, until a person (or an AI over the API) must decide. A game someone watches still
  moves at their table's pace, a step at a time.
- **Every game's board, kingdoms and budget listed** (2026-11-20: "the viewer still would not know what any of these
  values are"). The lobby's Board, Kingdom and Budget columns show whenever they are known, alike or not; the Size
  column whenever the game comes in more than one size.
- **The rating choice on every leaderboard board, and on bots' profiles** (2026-11-20). Bots carry Glicko-2 and
  TrueSkill ratings from their Elo, as people's games against them count them.
- **Elo, Glicko-2 and TrueSkill side by side** (2026-11-20: "Could we calculate ELO, TrueSkill, and Glicko-2
  values? Players could then toggle which to view"). *Done in part*: each person's three ratings are counted from
  the same games, every past game counted again by a migration; the People board's **Rating** choice shows one,
  remembered; a profile shows all three, each with how unsure it is. Glicko-2 rates a team game by each team's mean
  against the other's; TrueSkill as published, two sides of summed skills, shown as the mean less three deviations.
- **D2 Bots for the very first games** (2026-11-20). *Begun*: Morpheus, Phaethon and Tantalus, Random but for
  one turn in 50, 20 and 10 played as Midas; the overnight tournament and the server's job rate them.
- **D4 Strong bots by family** (2026-11-20). *Done in part*: eight bots, one per family (Philidor, Sun Tzu,
  Yi Sun-sin, Musashi, Naresuan, Palamedes, Ragnar, Oberon), play as Sage and draft their family's pieces while
  they can afford any; the server's rating job rates them as it does any new bot.
- **Grand Legions out of preview** (2026-11-20: "if/as/when there is nothing left but UI enhancements, bot
  enhancements, rating enhancements, and minor bug fixes ... we can take GL out of preview"). *Done*: every size
  is listed as any game is; what is left of it (the backlog's sections 3 to 5) adds to it rather than completes it.
- **Board, kingdoms and budget told** (2026-11-20). *Done*: the New game dialog shows a chosen size's board and
  kingdoms, width and height, as it does a board set by hand; the games list, where games differ in size, gives
  each its **Board** and **Kingdom** ("8x8") and its **Budget**, the points each army has to spend on its pieces.
- **Leaderboard: People, and no gaps** (2026-11-20: "the term "Players" is misleading because bots are players";
  "some of the columns seem insanely wide"). *Done*: the people's board is called **People** (its names column
  **Person**; everyone's **Person or bot**); the board's columns stand as close as their figures allow, and its
  panel is as wide as its board and no wider, up to half the lobby, the games taking the rest. Each board keeps
  its own columns: a bot has no experience or abandoned games, a person no games "against people" apart.
- The New game dialog's river choices sit in the armies' grid, each name beside its list.
- **Restriction or weakness** (asked 2026-11-19). *Done*: a piece's card lists its **Restrictions**, which the
  game's rules impose and a lift may remove (its palace, a river, a path that must be clear), apart from its
  **Weaknesses**, its own move's limits, which nothing lifts (one colour of square, one cell in nine)
  (`PieceGuide.Weaknesses`).
- **Rivers as chosen** (asked 2026-11-19). *Done*: in a custom Grand Legions game the creator chooses the rivers
  (none, ↕ or ↔ bisecting the board, or ✚ quartering it) and how they flow (through the kingdoms or around them),
  each left "At random" unless chosen. The rulesets say what of the terrain may be chosen
  (`IRulesApplying.TerrainAxes`), so the lobby draws one list per axis from that data; the choice is kept in the
  game's first action, so a game replays, and is played again, on the same rivers; and the lobby remembers it.
- **A turn that changes nothing is a pass** (2026-11-20: "It is effectively a pass and should be treated as a
  pass whenever a pass matters"). *Done*: the rules remember how each turn began (`GameState.TurnStart`); a turn
  ending with the board and the prisoners as it began counts toward the rounds of everyone passing, on from the
  passes before it, whatever dice it used. In place, for every game.
- **Shogi leaders are mercenaries too** (asked 2026-11-19). *Done*: every Shogi piece, the leaders an army starts
  with included (a Gold General, say), is a mercenary: it bears the gold coin, and whoever holds it prisoner may
  hire it. The rule changed in place, for every game.

- **A mercenary marked on the board** (asked 2026-11-20). *Done*: the rules say of each piece whether it is a
  mercenary (`IRulesApplying.IsMercenary`), by its kind or as what a mercenary was promoted into (a Shogi Pawn
  become a Western Rook); the page is told so of each piece (`PieceDto.IsMercenary`), draws a gold coin on its
  shoulder, and lists it on its card among its drawbacks.

- **Itch frame** (asked 2026-11-19): in itch.io's frame (about 1040 by 630), the New game dialog opened over
  everything, and the games and the leaderboard each got half of a width too small for either. *Done*: in any frame,
  New game starts closed until asked for (the player's own choice still rules after). The lobby is sized by the room
  it has, in a frame or on a device alike: under 1150 wide, the games and the leaderboard each take the whole
  width, the leaderboard below; under 720 high, New game floats from the top and takes all the height; under 640
  wide (a phone), panels fill the screen and each choice's name stands above its choices. The table already fits
  its window by its own widths.

- *(Stated 2026-11-12)* A piece card makes plain how each move is made. *Done*: a square the piece leaps to, over
  anything between (a Knight's move, say), has a hollow dot, a ring, and the key says so; any other dot farther
  off, it slides to, up to the first piece in the way; a step to the next square is neither. The Shogi Pawn
  takes the piece directly ahead, as it moves, as in Shogi: it is no longer said to be blocked straight ahead
  (the pieces spreadsheet too). The Dragon Horse (Shogi) is a Bishop that may also step one square
  orthogonally: never a Knight's leap, despite its name, as in Shogi.
- **3** A choice between classic chaturanga pieces and "modern" ones (the elephant is effectively
  a rook): the pieces show as traditional (Raja, Elephant, Horse as silhouettes) or chess (King, Rook, Knight),
  as the player chooses (below, after the second playtest).

## Rules

- Ransom (§8): bots that offer during their turn. Worth doing (*Stated 2026-11-07*): offered at the start or in
  the middle of a turn, a trade may bring back a piece of one's own to where it can take something at once, or
  send an enemy's home to where it can be taken at once; and a trade made before moving gives less away of how
  the player means to use what comes back. *Done*: Midas, Solomon, Argus, Sage and Tactician offer whenever the
  rules let them, the first trade that suits them, one a turn; each still weighs the trade by the position once
  it is done, not by the moves it opens this turn (*Proposed*).
- Bots should weigh where a ransomed piece lands, not only what it is worth: it may come back between
  a rook and the piece it guarded or attacked. *Done*: Argus weighs a trade by what an enemy could take once it
  is done, Sage and Athena by the whole position then, and every bot refuses one that pens a piece of its team
  in ([ai-assessment.md](bots/ai-assessment.md)).

## Players and identity

- **34** Games survive a server restart (storage that persists, and identities to go with it). *Done*: the
  live server keeps games and players in its database (N2).
- **35** Player statistics: games played and won, points scored... *Done* in part, with the leaderboard (N3):
  games won, lost, drawn and abandoned, and experience; and points scored, the player's own in every game they
  finished, won or not (*Proposed*), counted for games finished from 2026-11-07 on.
- Players' Elo ratings (*Stated 2026-11-01*). *Done*, with the leaderboard (N3), as N3 says, and as follows
  (*Stated 2026-11-07*): a game counts toward Elo only while its players stay the same: it may count at
  first, but stops counting the moment any seat changes hands, for any reason (a bot taking over from someone
  away, a person from a bot), since a seat's rating could otherwise be higher, lower or unknown at different
  times; and no seat a guest's (*Stated 2026-11-01*). Nor does a game count toward Elo in which one player has
  several seats, their own and their AIs' (a player against their own bots, or their bots against each other),
  however many: one side could play badly to raise the other. Such a game still counts in the rest of the
  player's standing: won, lost or drawn, experience and points (*Proposed*).
- A player may seat several AIs of their own in one game (*Stated 2026-11-07*), each saying which it is, so
  that a player's bots are told apart. *Done* (*Proposed*: how): an AI claiming a seat for a player keeps the
  nickname it gives, shown as "Sage (Ada's AI)"; without one, "Ada (AI)". Still for the user to try by hand: an
  outside bot playing by the API or MCP.
- Leaderboards for bots (*Stated 2026-11-07*): one of the bots alone, and ones showing how people fare against
  the bots. *Done* (*Proposed*: how): the leaderboard offers three boards. **Players** is as before. **Bots** lists
  the server's bots, by Elo (each bot's rating from games between the bots, the mean of its ratings at the game's
  sizes), each seat a bot played counting, with their record against people alone. **Everyone** *(Stated
  2026-11-11: not how people fare against bots, which the first try counted, but one board that does not care
  whether a row is a person or a bot)* lists players and bots together, by Elo, each marked 🧑 or 🤖. Counted
  from 2026-11-07, not for games before.
- The leaderboard a panel of the lobby, not a button in the bar (*Stated 2026-11-11*). *Done*: beside New game
  and Games.
- Every leaderboard sorts by any of its columns, its header clicked (Elo, experience, won, lost, drawn,
  abandoned), and shows ten at a time, paging for more (*Stated 2026-11-07*). *Done* (*Proposed*: how): a header
  clicked sorts most first, clicked again fewest first; the server sends up to 1000 of each board, and the page
  sorts and pages them itself (a larger population would want the server to page instead). Points are shown on
  every board (*Stated 2026-11-11*), explained under the board and in the column's header: the points each scored
  itself, in every game finished, won or lost.
- The names on the leaderboards open the player's, or the bot's, profile (*Stated 2026-11-07*). *Done*: as a
  name at a table does.
- A player's profile filled out (*Stated 2026-11-07*): a description of their own, and a choice of which of the
  services they sign in with others may see. *Done* (*Proposed*: how): the profile dialog has **About you**, up to
  500 characters, line breaks kept, and a tick beside each service the player signs in with, to show it; none is
  shown until ticked (`PUT api/players/me/profile`). A name at a table or on a leaderboard opens the description
  and the services shown.
- A player's username unique (*Stated 2026-11-07*): no player may take a name another has. The profile's field
  is called **Username**. *Done*: a rename to a name another player goes by, capitals or not, is refused (`409`)
  and the profile says why. A new player whose service's name is taken gets the first of "Ada 2", "Ada 3" and so
  on that is free (*Proposed*); names shared before this stay as they were (*Proposed*).
- A signed-in player setting up a game may bar guests from it (*Stated 2026-11-01*). *Done* (*Proposed*: how):
  a custom game set up signed in may be **Players signed in only**; its open seats then refuse a guest, and the
  lobby asks a guest to sign in to join it. Playing such a game again keeps it for players signed in only.
- A person may take a seat over from a bot, where the game allows it (*Stated 2026-11-01*, low priority).
  *Done* (*Proposed*: when): anyone watching a game not over, at which they hold no seat, has a **Take over**
  button on each bot's seat; the seat is theirs for the rest of the game
  (`POST api/games/{id}/seats/{seat}/take-over`). No player signed in may play two seats so; which seats a guest
  holds, only their browser knows, so it offers the button only to a guest watching. Whether a guest may is the
  game's own setting, as for its open seats (*Stated 2026-11-07*): a guest may, unless whoever set the game up
  chose players signed in only. Such a game no longer counts toward Elo.
- A custom game's board size chosen freely, within limits, rather than only small, medium or large
  (*Stated 2026-11-01*); likely to come with the game setup rework. One of the two most noticeable gaps in
  custom games (*Stated 2026-11-07*). *Done* (2026-11-12): Grand Legions offers a **custom** size, whose board
  (6 to 26 cells) and kingdoms (width and depth, at least 3 × 3, not overlapping) the creator sets, the
  kingdoms' size too (*Stated*). The size is kept in the game's first action and the rules are rebuilt for it on
  every replay, under the one ruleset id `grand-legions-custom`, so its games are listed and rated together. Each
  army's budget is 12 points a kingdom cell, and its minimum army grows with the kingdom (*Proposed*, see
  `QuickGame.CustomOf`). *Done* (2026-11-13): the board need not be square (*Stated*: "Boards don't need to be
  square!"), its width and height set apart, in a table with the kingdom's, the board and the kingdom its rows,
  the width and the height its columns (*Stated*). Each seat's army stands in its own corner, facing across the
  board or up it (`Pinwheel.At`); a game set before keeps its square board. A palace that may stand partly outside
  a kingdom too small for one stands only where it may for every seat (*Proposed*), and, from edition 14
  (2026-11-19), without any square another army's could stand on too, so that no two overlap and every army keeps
  one (*Stated*). Bots are rated as at the game's own size nearest in width and
  height together (*Proposed*).
- A custom game's pieces chosen by hand and placed into each kingdom, rather than only dealt (*Stated
  2026-11-07*): the other of the two most noticeable gaps. *Done* by the army draft, in turn or in secret, with
  thrones and palaces placed by each player ([roadmap](grand/roadmap.md), Stage 4); what is left of the draft is in
  the backlog.
- The page's preferences (theme, sound, pieces, the log's highlights) kept with the player's identity
  once there is one, not only in the browser. *Done*: a player signed in keeps the theme, sound, safety,
  pieces, piece cards, log, the talk's order and AI talk, previews and how the lobby sets games up with the
  server as they choose them (`PUT api/players/me/preferences`), and every browser they sign in on takes them
  up; seats held, a game's own setup and where the piece card was dragged stay with the browser (*Proposed*).

## Bots

- **No pass with extra steps** (noticed 2026-11-20: a bot's Rook c2 to d2 and back, taking nothing). *Done*: every
  bot, the server's and self-play's alike, is offered every legal action but one that would put the board and the
  prisoners back as they were when its turn began, unless nothing else is left; so it passes, or does something.
- *(Stated 2026-10-26)* A bot that learns from past games and analyzes the current one.
- *(Stated 2026-10-29)* Players can play against an AI, and the claim must mean something: a bot that
  has learned the game, measured against the hand-tuned ones, not a language model picking among
  moves it does not understand. The scores and how a game ended (agreement, one team left, a team
  giving up...) matter to what it learns, not only who won.
- *(Stated 2026-10-29)* Pythia (Sage asking a free AI service which of its three best moves to make)
  was removed: it added lag and spent quota without a reason to think it played better. It is kept
  in the repository's history, at the tag `archive/pythia`. The name now belongs to a different bot (2026-11-12,
  *Proposed*): Monte Carlo tree search judged by Athena's network, with no AI service
  ([assessment](bots/ai-assessment.md#progress-2026-11-12)).
- *(Stated 2026-11-12)* **Weak bots, for beginners.** The bots have grown strong enough that an "easy game" is no
  longer easy: Random is the only one left that is truly weak. A few more weak bots, somewhere between 800 and 1200
  Elo, would let a beginner enjoy a game, not just lose it. Their details are mine to choose. *Proposed*:
  - a bot that takes whatever it can, the most valuable first, and else moves at random;
  - one that plays one of its top few moves at random, by Sage's or Athena's judgement, with how often it errs
    as its strength;
  - one that looks no further than its own move, missing what the enemy can take back.

  Each is rated by the bot-rating job like the rest, so the picker can show which are within reach.

  *Done* in part (2026-11-12): **Echo** and **Icarus**, which play as Midas one decision in four and one in two,
  and as Random the rest. The server's rating job rates them; if they land too near Random or Midas, their shares
  are what to change. The rest is the backlog's D2.
- In order (*Stated 2026-10-29*, the user agreeing to the plan):
  1. **Recorded games**: every game kept with its seats (which bot, or a person), its actions, the
     scores and how it ended, downloadable as data; self-play writing the same records.
     - Done: a game's history (`GET api/games/{id}/history`, the MCP tool `game_history`) and every
       finished game's (`GET api/history`), in the shape the BotRunner now writes self-play games in;
       each outcome names its kind of ending as a code (`agreement`, `one-team-left`...).
     - Games are kept only as long as the server's storage keeps them: in memory unless it is given a
       database ([local-development.md](contribute/local-development.md#running-the-game)).
  2. **Sage** (under way): it looks ahead through the dice (expectimax), scoring positions by
     weighted features, the weights tuned by BotRunner self-play.
     - Done: looking through the rest of its own turn, the dice averaged, and weighing points,
       pieces, leaders, prisoners, thrones, and what each side could take next. With its starting
       weights it beat Argus 75-22-3 in 100 self-play games (seats swapped halfway). Its weights are
       tuned by self-play (BotRunner `--train`) and kept as data for each ruleset: two rounds took
       score down to 0.7, material up to 1.3, prisoners down to 0.35 and exposure up to 1.3, and Sage
       so tuned beat Sage as it was 124-84 in 208 games.
     - Done: mobility (how many more cells its team attacks than its enemies do), and the ruleset's
       own measures (`IPositionMeasuring`); for Chaturaji 2027, how far its Pawns have come. Two more
       rounds of tuning (60 games a side for each nudge) kept material up to 1.69, mobility at 0.3 and
       chances up to 0.39; the Pawns' progress won no weight.
     - Next (in the backlog): command and empires (thrones and leaders weigh them only in part), and the
       enemy's reply. The Chaturaji 2027 features serve the grand game too (grand/specification.md §6.1).
     - Done *(Stated 2026-11-05; the split Proposed)*: every weight but exposure and chances is told
       apart by side: the bot's own seat's, its ally's and its enemies'. A single number in the
       weights' JSON still weighs all three alike, so weights tuned before keep playing as they did;
       tuning nudges each side on its own.
     - *(Stated 2026-11-05)* Pieces decomposed: a piece's worth comes from its reach, its
       restrictions, how fast it moves, whether it can go back, and how near it is to promoting. Those
       parts, measured where the piece stands (little reach at the edge, a Pawn a step from promoting),
       may say more than the piece's fixed worth. *(Proposed)*: count them as measures of their own.
       Done *(Proposed: each measure)*: beside the Pawns' progress, Chaturaji 2027 and the grand game now
       measure how near each army's Pawns are to promoting (one over the rows each has still to go), its
       pieces' reach where they stand (their moves, all told), and how many of those moves go back. They
       start at no weight, for tuning to find theirs; Athena's network, trained before them, plays on
       seeing only the measures it knew.
     - *(Stated 2026-11-05)* Safety and shared command: the safety of every side's leaders, not only
       the bot's own; the safety of thrones, as losing a throne loses command of an army; and command
       shared through thrones and regency, so that moves can be coordinated and one piece may move on
       more turns of a round than its own army's (taking, then getting away before the counterattack).
       Done *(Proposed: each measure)*: Chaturaji 2027 and the grand game measure, for each seat, how
       many of its leaders an enemy could take next (`leaders-attacked`); how many of the thrones it
       commands by are in danger (`thrones-in-danger`: its own, should an enemy leader be able to step
       onto it or take its leader there, and each other throne its leader sits on, should an enemy be
       able to take that leader); and how many pieces of other armies it commands on its own turns
       (`commanded`). As every measure is, each is weighed apart for the bot's own seat, its allies and
       its enemies, starting at no weight for tuning to find.
     - *(Stated 2026-11-06)* Along the same line: giving up the leader, so that an ally commands the
       army; and passing up a ransom or an escape that would bring the leader home, so that the ally
       keeps command of it. Probably worth more than handing a turn over, unless the ally is the
       stronger player (higher Elo). *(Proposed)*: learned rather than written in. Sage already weighs a
       ransom and an escape by the whole position once it is done, so `commanded`, weighed for the
       ally, counts what bringing a leader home takes from the ally; tuning finds how much. Giving the
       leader up on purpose needs Sage to look past the enemy's taking it, which it does not yet do; the
       ally's rating is for the bot to weigh as trusting the ally says. Midas, Solomon and Argus
       weigh a ransom by worth alone, and keep doing so.
     - *(Stated 2026-11-06)* Pieces in an enemy's kingdom, and above all on its throne, stand where
       escaping prisoners land (rules §7), so entering and sitting there is a risk. Done *(Proposed)*:
       a fourth measure, `under-escapes`, what a seat's pieces are worth that stand on the starting
       square of an enemy's piece now held prisoner, by anyone; weighed apart by side, starting at no
       weight. Only prisoners held now count; a square some later prisoner might land on does not.
  3. **A learned bot**, the AI to play against: a small neural network, trained by self-play and on
     recorded games, judging positions inside Sage's look-ahead through the dice. Free, offline, no
     keys.
     - *(Proposed)* First as TD-Gammon learned backgammon: the network trained by temporal
       differences from self-play. As KataGo does for Go, it predicts more than the winner: each
       team's final score, and how the game will end, so that agreeing to end becomes a move it can
       judge by how agreed games turned out. AlphaZero's additions (a network suggesting moves, and
       a tree search guided by it) only if that stops improving; different bots trained different
       ways if both prove worth playing.
     - *(Proposed)* Mostly self-play at first, as AlphaZero learned; people's games mixed in as they
       accumulate, as AlphaGo began, since only they show how people agree to end a game.
     - Measured before it is offered: against Sage in BotRunner self-play, seats swapped halfway.
     - Done, *(Proposed: the name, and each choice below)*: **Athena**, Sage's look-ahead through the
       dice with each position judged by a network: one hidden layer of 32 units, and direct weights
       from each input, predicting who will win and by how much. It agrees to end a game when ending
       it now is worth as much as playing on, as the network judges playing on. BotRunner `--learn`
       trains it on game histories: every position replayed, seen from every seat, taught how the game
       went for that seat's team (the final result, not yet temporal differences). It learned from
       2,000 games: 1,600 of Sage against itself, and against Argus and Midas; and 400 of Athena's own
       against Sage, so that it saw what its mistakes led to. Against Sage it won 41, lost 58 and drew
       1 of 100 games, then 46 to 54 in the ratings' 100: nearly as strong, not stronger. Rated 2626,
       beside Sage's 2689.
     - Athena's play showed that a bot passing could offer a ransom the rules refuse (a prisoner that
       may not go home yet, or a gift to a retired ally), which stopped the game; now no bot does.
     - Learned on the way: a network weighing each square, from so few games, judged moves by chance
       and lost all 100 to Sage, so the board is given summed up, each army's pieces of each kind
       counted, and how far they have come, beside Sage's own counts. Learning only from the positions
       a turn begins with failed too, as Athena judges the positions in the middle of its turn.
     - Under way *(the plan agreed 2026-10-30)*: the network starts out judging as Sage does (its
       direct weights Sage's own), so that it learns only corrections to Sage; it learns by temporal
       differences (λ 0.8); and it learns in rounds, each playing 400 more games against Sage, seats
       swapped halfway, to learn from in the next (`scripts/athena-rounds.py`; since 2026-11-19,
       `scripts/wsl-overnight.sh` to leave it learning unattended). It is called stronger than Sage only at
       55% or more of 400 games.
  4. **Bring your own AI** (*Stated 2026-10-29*): players connecting their own AI, to play and to
     train it: through MCP (already possible, `Zaturnava.Mcp`) and the HTTP API; recorded games to
     download; and a self-play kit (BotRunner, with a bot of one's own). Documented for developers,
     and reachable from the game itself.
     - Done: [docs/bots/](bots/README.md), for developers: MCP, the HTTP API, game histories, and
       self-play, the BotRunner seating bots from an assembly of one's own (`--bot-assembly`, also
       taken by `rate-bots.py`). "How to play" links to it, on GitHub ("The bots" did too, until it was removed,
       2026-11-18).
     - Done: [a sample bot over the HTTP API](../samples/HttpApiSampleBot/README.md), standing alone, mechanical,
       playing the live server through the HTTP API, with notes on putting an AI in it.
     - Done: [a sample bot over MCP](../samples/McpSampleBot/README.md), its twin: the same loop and
       mind, through the server's MCP tools, by the protocol's C# SDK.
     - Done: [a UTCP manual](bots/utcp.md) at `utcp`, and [a sample bot over UTCP](../samples/UtcpSampleBot/README.md)
       playing by it.
- *(Stated 2026-10-29)* Once the game is online, free AI bots are offered for players to play
  against, subject to whatever policies their hosts require.
- **A bot using Claude**: shelved (*Stated 2026-11-01*). No one will pay for its tokens: not the owner, and
  players are unlikely to give their own key. Without a trained instance to call, it would be an expensive, slow
  random player. The plumbing for a bot paid for each use (`BotProfile.IsPaid`) stays, unused. An AI of a
  player's own joins instead: in a custom game, a seat may be left for "Your own AI", which takes it by MCP or
  the HTTP API with an AI token, and the table shows the game's id while seats are open.
- *(Stated 2026-11-12)* Bots budget their drafted armies badly: on a large board they averaged about 8 pieces a
  kingdom. A few strong pieces can be a fair plan, and some bots may lean that way, but not every bot every time.
  *(Proposed)*: each bot drafts by a plan of its own (many cheap pieces, a few dear ones, a balance across the
  classes), rather than all following the random fill. Ideally *(Stated 2026-11-12)*, in an open draft, the
  stronger bots look at what the others are drafting, and choose and place their pieces in answer.
  *(Stated 2026-11-12)* Given a large budget, bots bought cheap pieces rather than use it. *Done (Proposed)*:
  a bot still follows the random fill, but on any square but its throne it may buy a stronger piece there,
  one it can pay for while keeping enough for the rest of that army. *(Stated 2026-11-12)*: price is not
  strength (a Shogi Pawn is dear for the leader it may become), and bots all buying alike leaves little variety.
  So strength is the piece's reach, the squares its card shows it moving to or capturing on, and the bot draws
  at random among the pieces it can pay for within 75% of the strongest's reach (`FillingArmies`). Each bot's
  own plan is the backlog's E4.
- *(Stated 2026-11-12)* Rate the bots not yet rated, in the background, without a command anyone has to
  approve: every bot, over a good mix of rulesets, for as long as it runs, each result saved as it comes, so
  that whatever was gathered counts however and whenever the run stops. *(Proposed)*: a job the server runs
  itself, when its settings turn it on, playing the bots against each other and keeping each game's ratings as
  it ends, rather than `scripts/wsl-rate.sh`. *Done*: see [the rating job](bots/self-play.md#the-servers-rating-job).
- *(Stated 2026-11-12)* Midas, at Green, blundered a piece: Black's Rook attacked a Pawn with Red's Raja
  behind it, so only a double Rook roll could take both, and Green moved a Horse between them, shielding
  Red's Raja but leaving the Horse where that Raja could take it for nothing, without making any threat of
  its own. Greed does not explain the move. *Found*: Midas, as written, takes the action that scores most at
  once and, when none scores, moves at random, never looking past its own action; the block was chance, not
  a choice. *Stated 2026-11-13* (was OQ11): Midas stays as careless as it is; a less careless Midas, one that
  when nothing scores prefers a move leaving none of its own pieces newly open to capture, might be an
  additional bot. Not a priority. *Done* (2026-11-13): **Croesus**, Midas but for that; "newly open" *(Proposed)*
  is the team no more exposed, as Argus weighs the worst an enemy could do in reply, than before the move. The
  server's rating job rates it.
- *(Stated 2026-11-12)* The leaderboard shows each player's winning streak, the games won since they last lost,
  three ways: over every game, over the games that count toward Elo only, and over the games against people
  only; each with the mean Elo of the opponents beaten in it. *Done*: the players' board has **Streak**,
  **Rated streak** and **People streak** columns, each with "vs" and the mean Elo of the opposing teams beaten.
  *(Proposed)*: a draw neither adds to a streak nor ends it; against people means every seat not on the
  player's team was played by a person, signed in or a guest; merged players keep the longer of each streak.
  Every standing was counted again from the games themselves, so the streaks start from the whole history.

## Talking

- **27, 28** Chat, to everyone or to chosen players (a teammate). *Done*: beside the log, the table's talk has
  a **Table** tab, said to everyone at the table, and, for a player, a **Team** tab, said to their team alone;
  what AIs say can be hidden.

## Done, as the backlog listed it

- **N26** Checked: at every size of Grand Legions, small included, each leader starts on its own throne (in the
  small game, where the kingdoms touch, that is the board's corner); a test now keeps it so.
- **N27, N28** The choice of chaturaji or chess pieces is offered only at a table whose pieces it changes (a Raja,
  Elephant or Horse in play): not in the lobby, nor at Grand Legions, whose pieces, Elephants among them, are
  always shown by their own names, never "translated" as Rooks.
- **N23** A bot's name at the table opens a profile of the bot, as a person's does: what it does, whether it asks
  an AI (and costs tokens each use), and its rating at the game.
- **N12** Escaping names each prisoner once ("Escape Black's Boat, held by Yellow"). Choosing it marks the
  squares it may go to (a ring where it would take a piece), and a click on one frees it there; clicking
  anything else leaves it a prisoner.
- **N4, N5** Games not ready for the public (Grand Legions now) are *preview* games: named so ("Grand Legions
  (preview)"), and neither offered nor listed in the lobby unless the player ticks "Show preview games", which the
  browser remembers. A game says so itself, in its rules: no feature flags.
- **N22** A profile no longer has a free-form links field: the profile shows the player's name, and the column is
  dropped from the database by a migration.
- **N13–N18** The lobby's New game panel: Quick game or Custom above the game; every choice's dropdown in one
  column; Play at the bottom right; each game set up as the player last started it, and the game last started
  chosen; a game played at several sizes set up at its middle one (*Proposed*: Grand Legions, medium).
- **N19** The lobby's bar stays at the foot of the window.
- **N1** The bar tells which build the page is ("Build 1a2b3c4", its commit), so an old copy shows itself.
- **N10** The log tells an escape as "Black's Horse escaped from Red, to b1.", or "Green helped Black's Horse
  escape from Red, to b1." when an ally's doubles freed it.
- **N9** A player who passes on all their turns is still offered ransoms; accepting one rejoins the game
  (rules.md §10).
- The theme button shows the theme in use ("Theme: dark"), as the other settings buttons show theirs.
- A retired player's ally, while it has a Raja, commands any piece the retired player gets back (a Pawn
  promoted into it); the retired player may rejoin to play it, and only retired Rajas end the game
  (rules.md §10).
- **N6** Once a team's only pieces left are retired Rajas, the game ends: a draw if that team has as many
  points as the other or more, else the other team wins (rules.md §10).
- **N7, N11** A seat with no pieces on the board still takes its turns while any of its pieces is held
  prisoner, or it holds prisoners: it may roll to let a piece escape, and offer ransoms (rules.md §10).
- When the enemy on a player's throne passes on the move it makes for them, the player may still make it
  (rules.md §6.3): a rule the engine had lost.
- Accepting a ransom scores a point for each prisoner it sends home (rules.md §8).
- A player left with only their Raja may retire from the game at the start of their turn; their turns are
  skipped from then on, and taking their Raja scores no one (rules.md §10).
- A "How to play" guide opens from the settings bar, in the lobby or at the table: the aim, the pieces,
  turns and dice, points, thrones and command, prisoners and how the game ends.
- "The bots" opened beside it (removed 2026-11-18: a bot's name opens its profile): each bot, easiest first, with
  its Elo rating at the ruleset, from games between every pair of them (`scripts/rate-bots.py`, Random at 1000).
  The lobby's quick game is easy (the three easiest bots), medium (any three) or hard (the three hardest).
- A development server offers scenarios, games set up part-way, to start from (`scenarios/`).
- **7** Not a rules bug: only the first turn of the game uses one die. It looked that way because
  no one's roll was shown (5).
- **24** A game of bots now plays on: the table asks the server for one bot decision at a time
  (`advance`), at `Table:BotPaceSeconds`, and the server no longer plays bots inside a request
  (`Games:MaximumBotSteps` is 0).
- **23** The page remembers your seat for each game in the browser, and the lobby offers "Back to
  seat N".
- **9, 11** Pieces that can move have a ring, the picked-up piece a stronger one, and the cells it
  can reach a dot (a ring where it would capture); the last move is shaded.
- **5, 8** The table keeps a log of everyone's rolls, moves and captures, and each die says which
  piece it allows.
- **14** Bots move one after another at a readable pace, with sounds that can be turned off.
- **4, 16, 17** On your turn a panel says "Your move", with the dice and large Roll and Pass
  buttons.
- **18** The thrones are marked in their army's colour.
- **25** (partly) The lobby shows who plays each game, how many moves it has had, and its open
  seats.
- **1** A dark theme by default, and a light one.
- **2** (partly) Pieces are drawn as chess glyphs: raja ♚, elephant ♜, horse ♞, boat ♝, pawn ♟.
- **31, 32, 33** The board starts from your own corner and turns 90° either way, and back.

Second playtest (2026-10-25):

- **30** Every seat rolls off for who goes first, ties rolling again, and the winner plays that
  die as the opening move; the log shows each roll.
- A move made without rolling says so in the log ("..., without rolling"), so it is clear why no
  roll is shown; every move names its cells ("from b5 to c5"), and the board names every cell.
- **19** (partly) A Raja on another seat's throne lets its seat move that army too, as does an
  ally with no Raja left (rules §6.1); an enemy Raja on a seat's throne forces it to roll, and
  then moves for it (§6.3).
- Throne bonuses: +1 for a Raja entering an enemy's throne, +2 more for taking a Raja on its own
  throne.
- **21, 22, 26** (partly) The game ends when only one team has pieces (that team wins), when only
  Rajas are left (a draw), or when no one has moved for three rounds (points decide); a
  seat with no pieces is skipped.
- **15** Each seat shows the prisoners it holds.
- **2** (more) The boat is a drawn sailing boat, not a bishop.
- The page and server start together from Visual Studio's **Play** launch profile, and the README
  says how to play.

After the second playtest (2026-10-25):

- A commanded enemy army may take any piece (rules §6.4), by default; taking a piece of one's own
  team scores nothing.
- Promotion (§8): a Pawn on the far edge may become any captured piece, which its original owner
  then commands; at once (the page opens its choices) or later (the page rings the Pawn, and picking
  it up opens them). An enemy promotes only with a die that moves a Pawn.
- Dice no piece can use are told as lost, in the log and on the page, before the turn passes.
- Bots: Midas promotes into its team's best piece and trades prisoners at a profit; Solomon, a new
  bot, gives allies' prisoners back and trades evenly. No offer may be made twice in a turn.
- The lobby gives each bot one seat at most, and starts a quick game at a random seat with the bots
  shuffled.
- The pieces show as traditional (Raja, Elephant, Horse as silhouettes) or chess (King, Rook,
  Knight), as the player chooses.
- A page whose request fails keeps looking, rather than stopping.
- **15** Ransom (§8): on their turn, and in a timed window once it is over, a player may offer
  prisoners back, for prisoners in return or as a gift; the receiver accepts or declines against
  the clock (bots answer at once).

Toward the grand game's [Stage 0](grand/roadmap.md#stage-0--finish-what-the-grand-game-inherits):

- Argus, a new bot, looks at the reply before it moves: it weighs each action by what it gains, less
  the worst an enemy could do in return (take a piece left unguarded, win an exchange, or step a
  leader onto its empty throne). It trades prisoners as Solomon does. In 40 games of self-play, a
  team of two Arguses beat a team of two Midases 38 times.

After playing against Argus (2026-10-25):

- A commanded enemy army may no longer take its commander's own team's pieces, by default (rules
  §6.4): a player took their own Pawn so, and could never ransom it back from themselves.
- The log says when a capture was made with another army's piece, and who holds the prisoner:
  "Yellow took Black's Elephant, with Red's Elephant, and holds it prisoner (+4)."
- Bots mind the table when they trade with an enemy: they never give a leader back, and make no trade
  that leaves their team weaker against that enemy's, counting what each has on the board. So an
  even trade suits only the team that is behind, and nothing given back revives a team that has
  nothing left.
- Ransom (§8): when a piece going home has several free squares as near its own, its owner chooses
  among them, marked on the board (a Pawn need no longer land in the Boat's corner).
- Once a game is over, the table offers to play it again (the same seats, played the same way, the
  player at the same seat) or a quick game.
- A promotion's choices list the player's own pieces first, then their allies', then the rest, each
  group the most valuable first.
- Escape on doubles (rules §7): a prisoner of the kind the doubles show, of an army the player
  commands, goes home instead of the double move, taking an enemy that stands there.
- The empire bonus (rules §5): taking the last enemy Raja scores each player of that team who
  commands an ally +1, and the captor +2 more, or +4 if the Raja was on its own throne.
- **19** (rest) Voluntary regency (rules §6.2): a seat whose ally's Raja holds its throne, or that
  has no Raja, may let that ally take over the rest of its turn, with its own army only.
- **20, 21, 22, 26** (more) Ending the game by agreement (rules §10): a red End game button, apart
  from the turn's other buttons, proposes it, waiting for the others or passing on all one's turns
  meanwhile. Each other player is asked in turn, against the clock, no answer counting as no; if all
  agree, points decide, and if one refuses, the game goes on where it was. A player who gave up their
  turns may rejoin the game with a green Rejoin game button, which takes the End game button's place.
- A fanfare when an enemy Raja is taken, and a lament when one of the player's own team's is. The log's
  highlights tell when a player gains or loses control of another's army, complete (playing that army's
  turn as regent) or partial (moving it on their own turns, because their Raja holds its throne, or an ally
  has no Raja), and when a team's empire begins or ends.
- When a player leaves a game unattended, the other players may vote, after two minutes, to stop waiting
  for them, and their turn passes; three such turns in a row and they have given up their turns. The
  absent player is told at once, with a flashing Rejoin game button that gives them their two minutes
  back.
- A die that nothing can use is greyed out, until a move frees a piece it lets move. The log keeps
  every highlight for as long as the game lasts, not only those among the latest 40 events; showing
  everything, it says where older events were let go.
- Passing no longer opens a window to offer ransoms, which the player could have offered before passing;
  the window is left for a turn that ended on its own. Bots offer as they pass, instead.
- Argus no longer counts a lone piece on its throne as keeping an enemy Raja off it.
- Sounds tell a Raja back on the board (hopeful or ominous) and command or an empire begun or ended (good
  or bad for the player's team) apart from a Raja taken; when both happen, one plays after the other.
- A bot paid for each use (tokens) is seated only when chosen in the lobby: never by default nor in a
  quick game. The lobby says it costs tokens, and playing again with it is a red button that says so.
- Two allied Pawns back to back may swap places, as a Pawn's move (rules.md §3); the board marks the
  swap with a dashed ring, and the log tells it.

## Histories moved out of the backlog (2026-11-27)

When the backlog was cut down to what is left to do (the user, 2026-11-27: "very hard to see what is left to do
verse what is done or 'partially' done"), each item's history moved here, word for word; what is left of each is
in the [backlog](backlog.md).

- **D2** At least three non-random bots below 1200 Elo, a real progression of difficulty; Icarus sits only a few
  points below Midas. Keep every past measurement. *Begun* (2026-11-19): Narcissus and Epimetheus judge each move
  as Sage does, looking no further than the move, and play any of their better half or best third at random.
  Still to do: once the bot-rating job has rated them, check they fall below 1200 and between Random and Midas,
  and adjust their shares if not. The overnight tournament rates them, with Icarus and Echo, since 2026-11-20:
  each beats Random nearly every game, so all rate far above 1200 (Random being 1000). So three more (2026-11-20),
  kept apart from those whose games are kept: Morpheus, Phaethon and Tantalus play at random but for one turn in
  50, 20 and 10, when they play as Midas. Rated live (2026-11-25): Morpheus 1379, Phaethon 1582, Tantalus 1582,
  Echo 1432, Icarus 1556 - out of order, as each was rated only against the shipped bots, and one that beats Random
  and loses to Midas fits any rating between. So the new bots now play each other too, and are rated together, the
  shipped ratings held. Re-rated live (2026-11-26): Morpheus 1696, Phaethon and Tantalus 1700, Echo 1740, still
  near Midas (1727). The bots were not at fault, but the fit: it added a draw between every pair played, and
  with two games a pair, a bot that lost every game to the 20 strong bots had half a win against each. Measured
  locally, 60 games a pair, Random held at 1000: Morpheus 1083, Phaethon 1192, Tantalus 1311, Echo 1574 - a
  real progression, two below 1200. Now one draw is added for each new bot, against a bot at 1000. And three
  are wanted below 1200, so that a game may be all easy bots (the user, 2026-11-26): the three play as Midas one
  turn in 100, 50 and 25, measured locally (120 games a pair) at 1046, 1074 and 1142, and shipped so at
  Chaturaji 2027 (the user, 2026-11-26: local and live bots play alike, so more local games rate them better):
  their ratings depend on Random's games, held at 1000, as they lose every game to Midas. Their old games are
  cleared by a migration, for the bot-rating job to rate them again at Grand Legions' sizes. Echo and Icarus,
  who sometimes beat Midas, measured locally with the shipped ratings held (`rate-bots.py --hold-shipped`,
  fitted as the server's job fits, 60 games a pair against the weak bots, Midas and Solomon): 1436 and 1553,
  shipped so. Grand Legions' sizes likewise, 30 games a pair (2026-11-26), shipped:

  | Size | Morpheus | Phaethon | Tantalus | Echo | Icarus |
  |---|---|---|---|---|---|
  | Small | 1023 | 1041 | 1106 | 1349 | 1568 |
  | Medium | 1047 | 1069 | 1126 | 1398 | 1561 |
  | Large | 1066 | 1146 | 1263 | 1408 | 1579 |

  At the large size, measured again with 120 games a pair: held around Midas and Solomon, Morpheus came out
  at 950, below Random, though it beats Random 70 to 50; for Random, too, loses all 120 to each of them, so
  their shipped ratings there (1757, 1770) look low, and holding them drags the weak bots down. So the
  faint three are fitted from their games with each other and Random alone (`--free`), and Echo and Icarus,
  who win some games against Midas and Solomon, held around them. Midas and Solomon measured again at the
  large size (2026-11-26, 120 games a pair, around Random, Tantalus, Echo, Icarus and Argus held): 1960 and
  2034, against 1757 and 1770 shipped; not shipped, as the large board's games fit no one Elo scale: Echo
  beats Tantalus (1263) 118 to 2, so stands far above it, yet loses to Midas 119 to 1, which at 1960 would put
  it near 1130. Between unequal bots the big board's games are near certain, and a logistic scale stretched
  to fit them can't fit them all. *(Proposed)*: rate by the games nearest in strength (each bot's ratings
  fitted from its pairs that both sides sometimes win), so that near-certain pairs only bound the order. The small
  and medium sizes measured likewise, with 120 games a pair, and shipped (2026-11-26).
  *(Proposed, 2026-11-26, from the user's question whether rating bots apart from people skews them)*: a bot's
  rating comes from its games against bots alone, while a person's game against a bot moves only the person's.
  Counting people's games against a bot toward the bot's rating too would rate it by how it plays people, and
  keep the two scales one.
- **M1–M5** Offline tournaments and training. *Begun* (2026-11-19): `scripts/wsl-overnight.sh` trains Athena and
  rates every bot, cycle after cycle, until stopped, each round kept as it ends
  ([local-development](contribute/local-development.md#smart-app-control-windows)). A tournament stopped
  mid-way goes on from the pairings it had finished (M2, 2026-11-20: `--continue`). The results into the
  repository, and through it the live site's ratings (M4, 2026-11-26): `rate-bots.py --hold-shipped --ship` fits
  the bots measured around those shipped, as the server does, merges them into the shipped ratings, and keeps each
  measurement, its pairs' results with it, in `docs/bots/rating-history.jsonl`, beside every one before it (M5;
  [local-development](contribute/local-development.md#smart-app-control-windows)). The overnight cycle ships so
  with `--ship` (2026-11-26). Still to do: every bot rated at every ruleset.
- **Custom game options** (asked 2026-11-25), none on by default: a player whose leaders are all gone is out; a
  team with no leader left has lost; each player's idle time, set by whoever creates the game, the same for
  anonymous and signed-in players, after which the turn passes. *Begun*: a team with no leader left has lost,
  and each player's idle time ([done](#asked-2026-11-25)). Still to do: the player out, which waits while the
  designer thinks how it can work consistently (*Stated* 2026-11-25). Settled so far: its pieces stay on the
  board, an ally with leaders commanding them as now. Still open: whether its pieces held prisoner may escape back
  onto the board, and whether a leader of its brought back, by ransom or escape, brings the player back in.
- **Janggi Soldier's card** (2026-11-25): the palace's diagonals were not shown as moves or captures. The server's
  diagram has them (cells 48 and 50 from 39), and the card draws every cell the diagram lists as a move or capture
  (`MoveDiagramView.ClassOf`, 2026-11-26), so the card should show them. Not seen live: none of the 20 newest live
  games holds the Soldier (2026-11-26). To check in the next game dealt one.
- **Sage finishes what it starts** (2026-11-20: "she could just directly move her rook behind my pawn and remove it
  but instead she is dilly-dallying"). With one Elephant move, Sage moved c2 to b2 rather than to d2, behind Black's
  last Pawn, ready to take it: its search counts points over too short a horizon, and a Pawn's 1 point two turns off
  weighs no more than a shuffle. Weigh a capture made ready (a piece lined up on an enemy, unanswered), and an army
  beaten down to its last pieces, so that Sage presses home; game 3b5d749e, turn 22, is the case to test against.
  *A cause found* (2026-11-20): Sage's threats term (`Appraisal.Threats`) judges whether a threatened piece can flee
  by the cells it *attacks*, not those it may *move* to: a Pawn, attacking diagonally but moving straight on, is
  counted as escaping when it has nowhere safe to go, and the threat on it weighs only a quarter of its worth. The
  fix wants the enemies' moves, not just their attacks, which the rules offer only for the seat to move
  (`IRulesApplying.LegalActions`). *That cause fixed* (2026-11-20): the rules give any seat's moves
  (`IRulesApplying.MovesOf`), and Sage judges a threatened piece's escape by them. Still to do: see, over the
  overnight ratings, whether Sage now presses home; weigh a capture made ready and an army beaten down, if not.
- **F2, F3, F4** Promotion chosen badly: into a Raja of another army rather than the Rook that wins, losing
  control of an ally's pieces. Bots should weigh the promoted piece's owner, mobility and effect on coordination,
  head for the throne that matters, see an enemy's chance to seize control, use Rooks, push Pawns, and turn a
  winning position into a win. *Begun* (2026-11-26, [plan](bots/strategy-plan.md), step 2): Sage promotes with its
  eyes open to safety and turn order, and into the Rook that wins rather than an ally's Raja; the choice on command
  alone is still to come.
- **X4** Ransoms offered or accepted when hopeless or harmful: prolonging a decided game, bringing back a piece
  that is at once taken or in the way, offering what no one sensible would accept. *Checked* (2026-11-26): Argus
  declines a piece sent home where it would be taken at once (`ArgusBotTest`), and Sage weighs the position a
  trade leaves, its exposure included; no bot sends a piece home that it would pen in (`Trading.Traps`); a team
  ahead gives no leader nor heavy piece back. Midas and Solomon weigh worth and fairness alone, as their characters
  are. Still to do: a decided game prolonged by trades, if one is seen.
- **F6** Resigning a hopeless endgame: a strategic judgement, not a points comparison, each bot by its own
  threshold. *Begun* (2026-11-26): each bot's own threshold (`Temper`; [plan](bots/strategy-plan.md), step 6). Still
  to do: the strategic judgement, beyond points and hope.
- **Ratings by three systems** (2026-11-20, [design](ratings-design.md)). *Begun*: every person's Glicko-2 and
  TrueSkill are counted beside their Elo, from every game kept (a migration has them all counted again); the
  People board shows whichever the viewer picks, remembered; a profile shows all three. Since: the choice on every
  board, bots given the other systems' ratings from their Elo, and on their profiles. Still to do: the design's
  extensions (more chance for dice and for armies dealt different, a dice offset per player, deviations growing
  with time away); and the comparison of how well each predicts. The rating system chosen on the leaderboard now
  holds for the New game dialog too, its strengths and bots labelled by it ([done](#asked-2026-11-25)). Still to
  do: grouping the strengths by that system's ratings, once a bot's Glicko-2 and TrueSkill are counted from games
  of their own; now both come from its Elo, and so order the bots alike.
- **D4** Strong Grand Legions bots by family. *Begun* (2026-11-20): Philidor (Western), Sun Tzu (Xiangqi),
  Yi Sun-sin (Janggi), Musashi (Shogi), Naresuan (Makruk), Palamedes (Checkers), Ragnar (Tafl), Oberon (Fairy) and
  Desdemona (Othello, all Evangelists) play as Sage, their armies, dealt or drafted, of their game's pieces only,
  those it plays under other names counting as its own (Makruk's Ruea, the Rook); none of a class their game lacks.
  Never offered, nor seated at random, where armies are alike or set by a scenario. *(Stated 2026-11-20)* Checkers'
  and Othello's armies stay few and dear at an even budget (3 and 4 pieces): they suit games of much larger
  budgets, where they can lose many pieces while waiting to take several or turn many; nothing else is fair until
  games with uneven budgets are offered or those pieces' prices are weighed again. *(Stated 2026-11-20)* The one
  piece their games had that the catalogue lacked, Shogi's Knight, is in it
  ([pieces](grand/pieces.md#the-shogi-knight)).
- *(Stated 2026-11-12)* Fairy-Stockfish as a bot. *Begun*: it plays
  ([self-play](bots/self-play.md#fairy-stockfish-as-a-bot)); its rating is still to come. In the BotRunner only,
  in an adapter project of its own so its GPL-3 licence stays with it.
- **3** Variant pieces: two Chinese-chess-like elephants, one confined by two rivers dividing the board in four,
  a dearer one that may cross them; the boat to be replaced. *Found covered* (2026-11-26): the confined one is the
  Xiangqi Elephant (worth 1), which may not cross a river, and a game with both rivers divides the board in four;
  Grand Legions has no Boat. The dearer one is the same Elephant with its river bought off (its lift of 3, priced in
  the [catalogue](grand/pieces.md)), bought in the draft since 2026-11-26; the Alfil (worth 2) leaps freely now.
