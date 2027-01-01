using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Rules;

/// <summary>
/// A ruleset - one variant of the game - as a pure reducer: <c>(state, action) -> (state, events)</c>,
/// with no I/O and no clock. Board, pieces, seats, teams and every rule are the ruleset's to choose;
/// nothing outside it knows which it chose. A ruleset never rolls dice: it asks for them
/// (<see cref="GameState.AwaitedDice"/>), and whoever hosts the game rolls them and applies how they
/// came up as a <see cref="DiceAction"/>, so that a replay or a test supplies the rolls that happened.
/// </summary>
public interface IRulesApplying
{
    string Id { get; }

    string Name { get; }

    /// <summary>
    /// The game the ruleset plays, by id: one game may be played at several sizes, each its own ruleset. A ruleset
    /// that is the only one of its game is its own.
    /// </summary>
    string GameId => this.Id;

    /// <summary>What the game is called, whatever its size.</summary>
    string GameName => this.Name;

    /// <summary>The size the game is played at ("small"); none, for a game played at one size only.</summary>
    string? Size => null;

    /// <summary>
    /// Whether the game is a preview: playable, but not yet ready for the public, so a lobby hides it unless asked.
    /// </summary>
    bool IsPreview => false;

    ICellNavigating Topology { get; }

    /// <summary>
    /// The board the ruleset is played on, if a game's creator may set it to another size (<see cref="Sized"/>); none,
    /// if they may not.
    /// </summary>
    BoardSize? SizableBoard => null;

    /// <summary>
    /// The board's size, for a game played at several (each size its own ruleset, or set by a game's creator), so
    /// that a board of one may be likened to another's; none, if it is not told.
    /// </summary>
    BoardSize? Board => null;

    /// <summary>
    /// The ruleset played on a board of <paramref name="board"/>'s size, of the same id, so that its games are listed
    /// and rated together; none, if it may not be set to that size, or to any (<see cref="SizableBoard"/>).
    /// </summary>
    IRulesApplying? Sized([Required] BoardSize board) => null;

    /// <summary>Each seat's throne, if the ruleset has thrones; empty if it has none.</summary>
    ImmutableDictionary<SeatId, CellId> Thrones { get; }

    /// <summary>
    /// Each seat's throne in the game as it stands: the game's own, if it was dealt; else the ruleset's.
    /// </summary>
    ImmutableDictionary<SeatId, CellId> ThronesOf([Required] GameState state) => state.Thrones ?? this.Thrones;

    GameState CreateInitialState();

    /// <summary>
    /// Whether each game is dealt anew as it begins (<see cref="Deal"/>): its armies picked and placed at random,
    /// say, so that no two games begin alike. A ruleset that is not begins every game as
    /// <see cref="CreateInitialState"/> does.
    /// </summary>
    bool IsDealt => false;

    /// <summary>
    /// The new game <paramref name="initial"/>, dealt by <paramref name="seed"/>: the same seed always deals the same
    /// game, so that a game replays from the seed it began with; every army alike, laid out alike, if
    /// <paramref name="areAlike"/>; its terrain too (<see cref="GameState.Terrain"/>: its rivers, say), if
    /// <paramref name="dealsTerrain"/>, which a game dealt before terrain was never does; and its palaces
    /// (<see cref="GameState.Palaces"/>), if <paramref name="dealsPalaces"/>, which one dealt before palaces were never
    /// does; with the pieces a palace holds in its armies (<see cref="GameState.HasPalacePieces"/>), if
    /// <paramref name="dealsPalacePieces"/> too, which one dealt before they could be never does; and, where a kingdom
    /// is too small for a palace, one standing partly outside it (<see cref="GameState.HasEdgePalaces"/>), if
    /// <paramref name="dealsEdgePalaces"/> too, which one dealt before they could never does; its armies drawn from
    /// the ruleset's pieces as they are now; each army spending <paramref name="budget"/>, if its creator set one,
    /// else what the ruleset gives; its terrain, if dealt, set as <paramref name="terrain"/> chose, if its creator
    /// chose any of it (<see cref="TerrainAxes"/>); each seat's army of the family of pieces
    /// <paramref name="families"/> names for it, by seat, if any (<see cref="PieceGuide.Origin"/>: a bot's own); each
    /// keeping back what <paramref name="reserves"/> says of what its pieces leave, by seat, to start as its score
    /// before dearer pieces or lifts take any, if set. As it is, for a ruleset that is not dealt.
    /// </summary>
    GameState Deal(
        [Required] GameState initial,
        int seed,
        bool areAlike = false,
        bool dealsTerrain = false,
        bool dealsPalaces = false,
        bool dealsPalacePieces = false,
        bool dealsEdgePalaces = false,
        int? budget = null,
        TerrainChoice? terrain = null,
        ImmutableList<string?>? families = null,
        ImmutableList<int>? reserves = null
    ) =>
        initial;

    /// <summary>
    /// What of a dealt game's terrain its creator may choose (<see cref="TerrainChoice"/>), the rest left to chance;
    /// nothing, unless the ruleset says.
    /// </summary>
    ImmutableList<TerrainAxis> TerrainAxes => [];

    /// <summary>
    /// Whether a game's creator may have its pieces promoted at the far edge promoted at the edge to their right too
    /// (<see cref="GameState.PromotesAtSide"/>). None may, unless the ruleset says so.
    /// </summary>
    bool MayPromoteAtSide => false;

    /// <summary>
    /// Whether the ruleset rolls dice, so that a game's creator may turn them off (<see cref="WithoutDice"/>). None
    /// does, unless the ruleset says so.
    /// </summary>
    bool HasDice => false;

    /// <summary>
    /// How many idle rounds end a game unless its creator sets another number (<see cref="GameState.IdleRounds"/>), for
    /// a ruleset that lets them; none, for one that does not, as none does unless it says so.
    /// </summary>
    int? IdleRounds => null;

    /// <summary>
    /// How many rounds may pass with no piece taken before the game ends on points
    /// (<see cref="GameState.TurnsSinceCapture"/>), for a ruleset that ends games so; none, for one that does not.
    /// </summary>
    int? QuietRounds => null;

    /// <summary>
    /// How many of an army's rows, from its back rank, are its start rows unless a game's creator sets another number
    /// (<see cref="GameState.StartRows"/>), for a ruleset whose pieces have start-row powers (a Western Pawn's two-cell
    /// first move); none, for one whose pieces have none, as none has unless it says so.
    /// </summary>
    int? StartRows => null;

    /// <summary>
    /// The game <paramref name="state"/> begins, played without dice (<see cref="GameState.AreDiceOff"/>): begun, if
    /// it waited on dice to see who goes first, by the first seat.
    /// </summary>
    GameState WithoutDice([Required] GameState state) => state with { AreDiceOff = true };

    /// <summary>
    /// Whether a game's players may draft their own armies (<see cref="Drafted"/>), rather than have them dealt. None
    /// may, unless the ruleset says so.
    /// </summary>
    bool IsDraftable => false;

    /// <summary>
    /// What each seat has to spend on its army, if its players draft it, unless the game's creator sets another
    /// (<see cref="DraftSettings.Budget"/>); none, for a ruleset whose players may not draft.
    /// </summary>
    int? DraftBudget => null;

    /// <summary>
    /// The most each seat may have to spend on its army, if its players draft it, whatever the game's creator sets:
    /// a budget above it is held to it; none, for a ruleset whose players may not draft.
    /// </summary>
    int? DraftBudgetLimit => null;

    /// <summary>
    /// The most starting points recommended for an army dealt for diversity, not for stronger pieces: what it keeps as
    /// score of what its pieces leave, at the budget recommended (<see cref="DraftBudget"/>); none, for a ruleset whose
    /// players may not draft.
    /// </summary>
    int? RecommendedStartingPoints => null;

    /// <summary>
    /// What an army keeps back of what its pieces leave, told the dealer (as <c>reserves</c>), when it is dealt for
    /// stronger pieces: nothing, and its pieces may all be raised to dearer ones (the user, 2026-12-18).
    /// </summary>
    const int StrongerReserve = -1;

    /// <summary>
    /// The game <paramref name="dealt"/> (its terrain, say), but with its armies to be drafted by its players before
    /// play begins (<see cref="GameState.Draft"/>), as <paramref name="settings"/> set
    /// (<see cref="DraftSettings.Default"/>, if none), any army filled at random drafted by <paramref name="seed"/>. As
    /// it is, for a ruleset whose players may not.
    /// </summary>
    GameState Drafted([Required] GameState dealt, int seed, DraftSettings? settings = null) => dealt;

    /// <summary>
    /// The game <paramref name="drafting"/>, its armies as they were drafted already (where its pieces, thrones,
    /// palaces and lifts stand), its draft finished as a draft finishes, each seat having kept what
    /// <paramref name="left"/> says: so that a game replays from the armies its players drafted, not from their
    /// picks, which a change to the prices might no longer allow. As it is, for a ruleset whose players may not draft.
    /// </summary>
    GameState DraftKept([Required] GameState drafting, [Required] ImmutableDictionary<SeatId, int> left) => drafting;

    /// <summary>
    /// Every kind a player may draft, while the armies are drafted, whether or not they can pay for it yet: the
    /// catalogue they choose from. None, at any other time, or for a ruleset whose players may not draft.
    /// </summary>
    ImmutableList<PieceKindId> DraftOffered([Required] GameState state) => [];

    /// <summary>
    /// The lines drawn on the board in the game as it stands, such as its rivers; none, unless the ruleset says
    /// otherwise.
    /// </summary>
    ImmutableList<BoardLine> LinesOf([Required] GameState state) => [];

    /// <summary>
    /// What a player should know of the board in the game as it stands beyond its cells and lines: "A river runs
    /// north to south, around the kingdoms"; null, if nothing.
    /// </summary>
    string? TerrainOf([Required] GameState state) => null;

    /// <summary>
    /// How many of its own army's turns in a row a piece may end in one enemy's kingdom, taking nothing, before it may
    /// defect to that enemy (<see cref="GameState.EnemyKingdomStay"/>); null, unless the ruleset lets pieces defect.
    /// </summary>
    int? DefectionTurns => null;

    /// <summary>
    /// The enemy in whose kingdom <paramref name="piece"/> would stand on <paramref name="cell"/>, its stay there
    /// counting toward defecting (<see cref="DefectionTurns"/>); null, if none's, or unless the ruleset lets pieces
    /// defect.
    /// </summary>
    SeatId? DefectionHostOf([Required] GameState state, CellId cell, [Required] Piece piece) => null;

    /// <summary>What the deciding seat may do; empty once the game is over, and while it waits on dice.</summary>
    ImmutableList<GameAction> LegalActions([Required] GameState state);

    /// <exception cref="IllegalActionException">The action is not among the legal actions.</exception>
    Transition Apply([Required] GameState state, [Required] GameAction action);

    /// <summary>
    /// As <see cref="Apply"/>, for an action known to be among <see cref="LegalActions"/> of the same state, or
    /// one the deciding seat's dice: the ruleset may skip working out the legal actions again to check it, as one
    /// searching ahead, who has just asked for them, needs it not to (playtest 2026-11-15, D3). An action that is not
    /// legal leads anywhere.
    /// </summary>
    Transition ApplyLegal([Required] GameState state, [Required] GameAction action) => this.Apply(state, action);

    /// <summary>
    /// Whether the deciding seat may offer a ransom now. Offers are not among the legal actions:
    /// there are too many; <see cref="Apply"/> refuses one that may not be made.
    /// </summary>
    bool MayOffer([Required] GameState state);

    /// <summary>Whether the prisoner may be given back now, in a ransom or released.</summary>
    bool MayGoBack([Required] GameState state, [Required] Prisoner prisoner);

    /// <summary>
    /// Whether <paramref name="seat"/> may propose ending the game now. A proposal may come from any seat,
    /// whoever decides: <see cref="Apply"/> takes one from a seat this allows.
    /// </summary>
    bool MayProposeEnd([Required] GameState state, SeatId seat);

    /// <summary>
    /// Whether <paramref name="seat"/>, having given up its turns, may take them back now. Like a proposal,
    /// it may, whoever decides: <see cref="Apply"/> takes a rejoining from a seat this allows.
    /// </summary>
    bool MayRejoin([Required] GameState state, SeatId seat);

    /// <summary>
    /// Whether <paramref name="voter"/> may vote whether to stop waiting for <paramref name="absent"/>, both
    /// still playing. Like a proposal, a vote is cast whoever decides; <see cref="Apply"/> takes one this
    /// allows. When to ask for votes, and whose, is the host's to say: it knows who is a person.
    /// </summary>
    bool MayVoteAway([Required] GameState state, SeatId voter, SeatId absent);

    /// <summary>
    /// What <paramref name="seat"/> may do now whoever decides, for as long as the chance holds, as a leader face-off:
    /// none, unless the ruleset has such chances. <see cref="Apply"/> takes one this offers, from any seat.
    /// </summary>
    ImmutableList<GameAction> ChancesOf([Required] GameState state, SeatId seat) => [];

    /// <summary>
    /// Whether a piece of the ruleset may call a leader face-off (<see cref="FaceOffAction"/>) among its chances, so
    /// that a game's creator may have it pause when a person first may; not, unless the ruleset says so.
    /// </summary>
    bool HasFaceOff => false;

    /// <summary>How the deciding seat's decision is timed; null if it may take as long as it likes.</summary>
    DecisionTimer? TimerOf([Required] GameState state);

    /// <exception cref="MalformedActionException">The descriptor describes no action of this ruleset.</exception>
    GameAction Parse([Required] ActionDescriptor descriptor);

    /// <summary>What a piece of <paramref name="kind"/> is worth, to one weighing a trade of prisoners.</summary>
    int WorthOf(PieceKindId kind);

    /// <summary>
    /// What a piece of <paramref name="kind"/> is worth keeping on the board, to one weighing an exchange: what it
    /// could become, and where it can go, as well as what taking it scores (a Pawn that may yet be promoted, say,
    /// beside a Boat that reaches few cells); what it is worth (<see cref="WorthOf"/>), unless the ruleset says
    /// otherwise.
    /// </summary>
    int KeepingWorthOf(PieceKindId kind) => this.WorthOf(kind);

    /// <summary>
    /// The points <paramref name="offer"/>'s receiver would score for accepting it, to one weighing the trade:
    /// worth and points alike count toward winning.
    /// </summary>
    int RansomPointsOf([Required] GameState state, [Required] RansomOffer offer);

    /// <summary>
    /// The cells the pieces of <paramref name="seat"/>'s own army could capture on, whatever stands on
    /// them, the dice and whose turn it is aside: for one weighing what a move leaves open.
    /// </summary>
    ImmutableList<Attack> AttacksOf([Required] GameState state, SeatId seat);

    /// <summary>
    /// Those of <see cref="AttacksOf"/> made from <paramref name="cell"/>: what the piece of <paramref name="seat"/>'s
    /// army standing there attacks, for one weighing what a single move makes; a ruleset may count them without
    /// counting the whole army's (2026-12-30: on a large board, the bots' judging of a position spent most of its 50
    /// milliseconds counting every army's attacks to keep those of one piece).
    /// </summary>
    ImmutableList<Attack> AttacksFrom([Required] GameState state, SeatId seat, CellId cell) =>
        [.. this.AttacksOf(state, seat).Where(attack => attack.From == cell)];

    /// <summary>
    /// The conversions the pieces of <paramref name="army"/> could make as the board stands, the dice and whose turn
    /// it is aside, each with the enemy pieces it would convert: for one weighing what a move leaves open to
    /// conversion, which costs more than a capture (the user, 2026-12-24: "they should fear this more than capture
    /// because converts can't escape"). None, unless the ruleset converts.
    /// </summary>
    ImmutableList<Converting> ConvertingOf([Required] GameState state, SeatId army) => [];

    /// <summary>
    /// Whether <paramref name="kind"/> converts the enemies it holds rather than taking them, as the Evangelist and the
    /// Witness do: not, unless the ruleset converts.
    /// </summary>
    bool IsConverter(PieceKindId kind) => false;

    /// <summary>
    /// The cells the pieces of <paramref name="seat"/>'s own army could move to, as it stands, the dice and whose turn
    /// it is aside: for one weighing where a threatened piece may flee (a Pawn moves straight on, though it attacks
    /// diagonally). Where it attacks, unless the ruleset says otherwise.
    /// </summary>
    ImmutableList<Attack> MovesOf([Required] GameState state, SeatId seat) => this.AttacksOf(state, seat);

    /// <summary>
    /// <see cref="MovesOf"/> from <paramref name="cell"/> alone: where the piece of <paramref name="seat"/>'s army
    /// there could move to. A ruleset may work out that piece's alone, rather than the whole army's, as a bot weighing
    /// where one piece may flee needs it to (2026-12-31: a third of the time to judge a large board's position).
    /// </summary>
    ImmutableList<Attack> MovesAt([Required] GameState state, SeatId seat, CellId cell) =>
        [.. this.MovesOf(state, seat).Where(move => move.From == cell)];

    /// <summary>
    /// The cells whose pieces could come to attack <paramref name="cell"/> once the piece on
    /// <paramref name="blocker"/> is taken off the board: for a bot weighing which pieces, moved away, would unmask a
    /// line to its leader. Null, for any piece at all, unless the ruleset knows its pieces reach only along lines
    /// (2026-12-31: Pythia spent half her time taking every enemy piece off the board in turn, counting every army's
    /// attacks each time).
    /// </summary>
    ImmutableList<CellId>? OpenedBy([Required] GameState state, CellId blocker, CellId cell) => null;

    /// <summary>
    /// Where <paramref name="piece"/> started, and so lands should it escape, taking any enemy piece there (rules.md
    /// §7): for one weighing what stands where a prisoner may escape to. None, unless the ruleset has escapes.
    /// </summary>
    CellId? HomeOf([Required] GameState state, PieceId piece) => null;

    /// <summary>
    /// The seats on whose own turns the pieces of <paramref name="army"/> may move, as the game stands, a turn handed
    /// to a regent aside: for one weighing whose move comes first (a Raja on an ally's throne moves that ally's army on
    /// its own turns, say). The army's own seat alone, unless the ruleset says otherwise.
    /// </summary>
    ImmutableHashSet<SeatId> MoversOf([Required] GameState state, SeatId army) => [army];

    /// <summary>
    /// How far ahead a team is clearly ahead, on points and on what its pieces on the board are worth, as
    /// <see cref="WorthOf"/> counts them: Chaturaji 2027's 10, unless the ruleset says otherwise. For one weighing
    /// whether a game is won or lost.
    /// </summary>
    int ClearLead => 10;

    /// <summary>
    /// How many moves a piece of <paramref name="kind"/> may expect to be let make in one of its seat's turns, as
    /// the dice fall: one, unless the ruleset says otherwise. For one weighing how soon a piece may get somewhere.
    /// </summary>
    double MovesPerTurn(PieceKindId kind) => 1;

    /// <summary>
    /// How likely a piece of <paramref name="kind"/> is to be let move twice in one of its seat's turns, as the dice
    /// fall: never, unless the ruleset says otherwise. For one weighing what a piece could reach and take in one turn.
    /// </summary>
    double TwiceChance(PieceKindId kind) => 0;

    /// <summary>
    /// How likely a seat's turn is to roll the doubles that let a prisoner of <paramref name="kind"/> escape: both dice
    /// showing one same value, one naming the kind (Chaturaji 2027 rules.md §7), not merely two values both naming it,
    /// which <see cref="TwiceChance"/> counts. Never, unless the ruleset says otherwise.
    /// </summary>
    double DoublesChance(PieceKindId kind) => 0;

    /// <summary>
    /// The dice a seat's turn may roll: for each face, equally likely, the kinds of piece it lets move, each die one
    /// move; and how many dice are rolled. None, unless the ruleset says otherwise. For one weighing what a turn rolled
    /// could save, or take: two threatened pieces, say, a die each.
    /// </summary>
    TurnRoll TurnRoll => TurnRoll.None;

    /// <summary>Whether a piece of <paramref name="kind"/> leads its army, as a Chaturaji 2027 Raja does.</summary>
    bool IsLeader(PieceKindId kind);

    /// <summary>
    /// How many steps forward the piece on <paramref name="cell"/> has still to go before it is promoted at the far
    /// edge, as a Pawn is: for one judging whether a team still has hope. None, for a piece not so promoted, or for
    /// none at all, unless the ruleset says otherwise.
    /// </summary>
    int? StepsToPromotion([Required] GameState state, CellId cell) => null;

    /// <summary>
    /// The kinds the piece on <paramref name="cell"/> may become by promotion there, now: none, if it may not be
    /// promoted there, or for none at all, unless the ruleset says otherwise. For one weighing whether to let an enemy
    /// piece reach where it promotes.
    /// </summary>
    ImmutableList<PieceKindId> PromotionsOf([Required] GameState state, CellId cell) => [];

    /// <summary>
    /// Whether a piece of <paramref name="kind"/>, not leading, is among the most dangerous to let loose, as a
    /// Rook is: for one weighing whether to send it home.
    /// </summary>
    bool IsHeavy(PieceKindId kind);

    /// <summary>
    /// Whether a piece of <paramref name="kind"/> is artillery, as a Cannon is: one of the pieces most worth sharing
    /// with an ally, with the heavies. None, unless the ruleset says otherwise.
    /// </summary>
    bool IsArtillery(PieceKindId kind) => false;

    /// <summary>
    /// Every kind of piece the ruleset plays, whether or not a new game holds it: for a scenario to set up. None,
    /// unless the ruleset says.
    /// </summary>
    ImmutableList<PieceKindId> Kinds => [];

    string NameOf(PieceKindId kind);

    /// <summary>
    /// How a piece of <paramref name="kind"/> is marked, if by a class's emblem and letters; none, for a kind
    /// drawn as itself (a Raja, a Pawn).
    /// </summary>
    PieceMark? MarkOf(PieceKindId kind) => null;

    /// <summary>
    /// What a player looking at a piece of <paramref name="kind"/> may want to know: how it moves, its powers and
    /// what holds it back; nothing but the kind, with no moves, where the ruleset says nothing of its kinds.
    /// </summary>
    PieceGuide GuideOf(PieceKindId kind) => new(new PieceKind(kind, []));

    /// <summary>
    /// The games its pieces come from, each piece's own (<see cref="PieceGuide.Origin"/>) and the others playing it
    /// too (<see cref="PieceGuide.AlsoIn"/>), and the families they belong to beyond (<see cref="PieceGuide.Themes"/>),
    /// as its guides tell them: a ruleset whose guides are drawn may tell them without drawing, as listing the bots
    /// asked this of every ruleset each server holds, and drawing every piece took a test server seconds.
    /// </summary>
    ImmutableHashSet<string> Families =>
    [
        .. this.Kinds.Select(this.GuideOf)
            .SelectMany(guide => guide.AlsoIn.Concat(guide.Themes).Prepend(guide.Origin))
            .OfType<string>(),
    ];

    /// <summary>
    /// How the piece on <paramref name="cell"/> moves, drawn where it stands, if where it stands changes that, as a
    /// palace it stands in does a Guard's (the user's report of 2026-11-15, B6); none, else, or where the ruleset says
    /// nothing of it: its kind's drawing (<see cref="GuideOf"/>) tells all.
    /// </summary>
    MoveDiagram? DiagramAt([Required] GameState state, CellId cell) => null;

    /// <summary>
    /// How the piece on <paramref name="cell"/> moves with the restrictions bought off for it, drawn, for its card to
    /// show beside how its kind moves; none, for a piece with none, or where the ruleset draws nothing.
    /// </summary>
    MoveDiagram? LiftedDiagramAt([Required] GameState state, CellId cell) => null;

    /// <summary>
    /// What blocks the leaps of the piece on <paramref name="cell"/> now, as the Xiangqi Horse's and the Elephants'
    /// may be: the pieces in their way, and where they cannot go for them, for the board to mark while it is picked
    /// up (the user, 2026-12-09 and 2026-12-10); nothing, for a piece no other blocks so, or where the ruleset does
    /// not say.
    /// </summary>
    Blockades BlockadesAt([Required] GameState state, CellId cell) => Blockades.None;

    /// <summary>
    /// Which way the piece on <paramref name="cell"/> faces, if its moves depend on it, as a Pawn's or a Lance's do:
    /// its army's forward, for the board to draw (the user, 2026-12-11: "a thin faint arrow showing which way it
    /// can/will go"); none, for a piece that moves alike whichever way its army faces, or where the ruleset does not
    /// say.
    /// </summary>
    Direction? FacingAt([Required] GameState state, CellId cell) => null;

    /// <summary>
    /// What the moves of the piece on <paramref name="cell"/> to <paramref name="targets"/> would take or convert
    /// beyond the squares they go to, were it its army's turn, the dice aside, for the board to hint at while it is
    /// picked up (the user, 2026-12-11): nothing, where no move does, or the ruleset does not say.
    /// </summary>
    MoveEffects EffectsAt([Required] GameState state, CellId cell, [Required] IEnumerable<CellId> targets) =>
        MoveEffects.None;

    /// <summary>
    /// What the move of the piece on <paramref name="cell"/> to <paramref name="target"/> would take beyond the square
    /// it goes to: <see cref="EffectsAt"/>'s pieces taken, for one weighing many moves, which a ruleset may count
    /// without the rest (2026-12-30: the bots' weighing of custody spent most of its time on moves by special powers
    /// it never looked at).
    /// </summary>
    ImmutableList<CellId> TakenAt([Required] GameState state, CellId cell, CellId target) =>
        this.EffectsAt(state, cell, [target]).Taken;

    /// <summary>
    /// Whether a piece on the board could take beyond where it moves (in custody, by jumping), so that
    /// <see cref="EffectsAt"/> could find a piece taken: for one weighing what threatens a piece, cheaply, before
    /// asking it. Never, where the ruleset does not say.
    /// </summary>
    bool TakesFromAfar([Required] GameState state) => false;

    /// <summary>
    /// Whether <paramref name="piece"/> is a mercenary, which whoever holds it prisoner may hire: by its kind, or as
    /// what a mercenary was promoted into, whatever its kind now (the user's report of 2026-11-20); never, where the
    /// ruleset has none.
    /// </summary>
    bool IsMercenary([Required] GameState state, [Required] Piece piece) => false;

    /// <summary>
    /// What hiring <paramref name="piece"/> would cost now, were it held prisoner: 110% of what it cost last, as the
    /// ruleset prices a hire; none if it is no mercenary (<see cref="IsMercenary"/>), as where the ruleset has none.
    /// </summary>
    int? HireCostOf([Required] GameState state, [Required] Piece piece) => null;

    string NameOf(SeatId seat);

    /// <summary>What a die showing <paramref name="value"/> lets its roller do, for people: "Horse".</summary>
    string NameOfDie(int value);

    /// <summary>
    /// Whether the deciding seat could use a die rolled showing <paramref name="value"/> now: false if
    /// nothing it may move or promote is let by it. What a roll as a whole allows (bringing a captured
    /// piece back on doubles) is not this die's to tell.
    /// </summary>
    bool MayUseDie([Required] GameState state, int value);
}
