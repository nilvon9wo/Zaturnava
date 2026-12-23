using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// What a game played by these rules is played with (Proposed): its board, <paramref name="Width"/> cells across and
/// <see cref="Height"/> up, with four seats in a pinwheel; its pieces, how they move, what taking each scores, and
/// their names; which kinds lead an army - a leader is what Chaturaji 2027 calls a Raja, and its start is its seat's
/// throne - and which are Pawns, promoted at the far edge, swapping back to back; and where every piece starts.
/// <see cref="Standard"/> is Chaturaji 2027's own; Grand Legions plays others.
/// </summary>
public sealed record Chaturaji2027Variant(
    string Id,
    string Name,
    int Width,
    ImmutableDictionary<PieceKindId, PieceKind> Kinds,
    ImmutableDictionary<PieceKindId, int> Points,
    ImmutableDictionary<PieceKindId, string> Names,
    ImmutableHashSet<PieceKindId> Leaders,
    ImmutableHashSet<PieceKindId> Pawns,
    ImmutableList<Placement> Start
)
{
    public static Chaturaji2027Variant Standard { get; } = new(
        Chaturaji2027Rules.RulesetId,
        "Chaturaji 2027",
        Chaturaji2027Setup.Side,
        Chaturaji2027Pieces.Kinds,
        Chaturaji2027Pieces.Points,
        Chaturaji2027Pieces.ChaturajiNames,
        [Chaturaji2027Pieces.Raja],
        [Chaturaji2027Pieces.Pawn],
        Chaturaji2027Setup.Start
    )
    {
        Heavies = [Chaturaji2027Pieces.Elephant],
        Keeping = Chaturaji2027Pieces.Keeping,
        Triumphant = [Chaturaji2027Pieces.Boat],
    };

    /// <summary>
    /// The kinds whose pieces, one of every army on the four cells of one 2 x 2 square, all of one kind, make a
    /// triumph (rules.md §9): none, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> Triumphant { get; init; } = [];

    /// <summary>
    /// How each kind moves once its movement restriction is bought off (specification §7), in place of its own
    /// movement: none, unless set.
    /// </summary>
    public ImmutableDictionary<PieceKindId, ImmutableList<MovementRule>> MovementLifted { get; init; } = [];

    /// <summary>
    /// How a kind moves in a game of an edition, where its moves changed since, in place of its own (the Checkers
    /// pieces till 35, the user's issue #742); none, if it moves as its kind does now, as every kind does unless set.
    /// </summary>
    public Func<PieceKindId, int, ImmutableList<MovementRule>?> EarlierMovementOf { get; init; } = (_, _) => null;

    /// <summary>
    /// The moves a kind gains once its area restriction is bought off, where the board's rules alone do not give them
    /// (the Janggi Soldier's forward diagonals, off its palace lines): none, unless set.
    /// </summary>
    public ImmutableDictionary<PieceKindId, ImmutableList<MovementRule>> AreaLiftAdds { get; init; } = [];

    /// <summary>How many cells up the board is: as many as across, a square, unless set.</summary>
    public int Height
    {
        get => field > 0 ? field : this.Width;
        init;
    }

    /// <summary>
    /// What each kind is worth keeping on the board, to one weighing an exchange
    /// (<see cref="IRulesApplying.KeepingWorthOf"/>): its <see cref="Points"/>, unless set.
    /// </summary>
    public ImmutableDictionary<PieceKindId, int> Keeping
    {
        get => field ?? this.Points;
        init;
    }

    /// <summary>
    /// What each kind is worth in a game of an edition (<see cref="GameState.Edition"/>), where a kind was repriced
    /// since, so that a game stored before scores, buys and hires as it did; its <see cref="Points"/>, if unset.
    /// </summary>
    public Func<int, ImmutableDictionary<PieceKindId, int>>? PointsAt { get; init; }

    /// <summary>What each kind is worth in a game of <paramref name="edition"/> (<see cref="PointsAt"/>).</summary>
    public ImmutableDictionary<PieceKindId, int> PointsIn(int edition) => this.PointsAt?.Invoke(edition) ?? this.Points;

    /// <summary>
    /// The edition (<see cref="GameState.Edition"/>) from which a chain of jumps is played jump by jump, each picked
    /// apart, the piece going on with no die or stopping, so that its player picks which pieces it takes where two
    /// ways end on one cell (Stated 2026-11-13); before it, a chain is one move, ending wherever it may stop. Never,
    /// if unset.
    /// </summary>
    public int JumpByJumpEdition { get; init; } = int.MaxValue;

    /// <summary>
    /// The game this is one size of, if it is played at several; none, for a game of one size, which is its own.
    /// </summary>
    public GameSize? Game { get; init; }

    /// <summary>
    /// The kinds promoted, at the far edge, into a captured piece (rules.md §8): the <see cref="Pawns"/>, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> Promotables
    {
        get => field ?? this.Pawns;
        init;
    }

    /// <summary>
    /// The edition from which a kind of the <see cref="Promotables"/> is one, for a kind that became one later (the
    /// Man, Grand Legions' infantry from 26), so that a game stored before promotes as it did; every other, always.
    /// </summary>
    public ImmutableDictionary<PieceKindId, int> PromotableSince { get; init; } = [];

    /// <summary>
    /// Whether <paramref name="kind"/> is one of the <see cref="Promotables"/> in a game of <paramref name="edition"/>.
    /// </summary>
    public bool IsPromotable(PieceKindId kind, int edition) =>
        this.Promotables.Contains(kind) && edition >= this.PromotableSince.GetValueOrDefault(kind);

    /// <summary>
    /// The dice as they were in a game of an edition before each key, where a kind moved on other faces then (the Man,
    /// on Grand Legions' artillery face till 26): so that a game stored before replays as it was played. The earliest
    /// key above a game's edition rules it; the rules' own dice, past every key. None, for most.
    /// </summary>
    public ImmutableSortedDictionary<int, DiceProfile> DiceBefore { get; init; } =
        ImmutableSortedDictionary<int, DiceProfile>.Empty;

    /// <summary>
    /// The kinds that swap back to back with an ally's piece of these kinds directly ahead, facing them (rules.md §3):
    /// the <see cref="Pawns"/>, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> Swappers
    {
        get => field ?? this.Pawns;
        init;
    }

    /// <summary>
    /// Whether a game's creator may have the <see cref="Promotables"/> promoted at the edge to their right too, as at
    /// the far edge (<see cref="GameState.PromotesAtSide"/>): not, unless set.
    /// </summary>
    public bool MayPromoteAtSide { get; init; }

    /// <summary>Each kind's own promotion, as a Western Pawn's into a Queen: none, unless set.</summary>
    public ImmutableDictionary<PieceKindId, OwnPromotion> OwnPromotions { get; init; } = [];

    /// <summary>
    /// A piece, not a leader, that has stood on a throne long enough may become a leader there: none, unless set.
    /// </summary>
    public FieldPromotion? FieldPromotion { get; init; }

    /// <summary>
    /// A piece, a leader as any other, long enough in an ally's kingdom may ask to become that ally's: none, unless
    /// set; and only where the game has kingdoms (<see cref="Drafting"/>).
    /// </summary>
    public Naturalization? Naturalization { get; init; }

    /// <summary>
    /// A piece, a leader as any other, long enough in an enemy's kingdom, taking nothing, may defect to that enemy:
    /// none, unless set; and only where the game has kingdoms (<see cref="Drafting"/>).
    /// </summary>
    public Defecting? Defecting { get; init; }

    /// <summary>The kinds, leaders apart, most dangerous to let loose, as a Rook is: none, unless set.</summary>
    public ImmutableHashSet<PieceKindId> Heavies { get; init; } = [];

    /// <summary>How each kind is marked on its piece, where it is not drawn as itself: none, unless set.</summary>
    public ImmutableDictionary<PieceKindId, PieceMark> Marks { get; init; } = [];

    /// <summary>
    /// What a player may want told of each kind beyond its moves, as its class and what holds it back: none, unless
    /// set. The rules add the powers they give it.
    /// </summary>
    public ImmutableDictionary<PieceKindId, PieceGuide> Guides { get; init; } = [];

    /// <summary>What the bonuses score: Chaturaji 2027's own, unless set.</summary>
    public Scoring Scoring { get; init; } = Scoring.Standard;

    /// <summary>What a die showing each value is called, where not by the kinds it lets move: none.</summary>
    public ImmutableDictionary<int, string> DieNames { get; init; } = [];

    /// <summary>
    /// Whether a piece may make a move its kind allows, as the board has it (a river, say); null, if every
    /// such move may be made.
    /// </summary>
    public MoveAllowing? MayMove { get; init; }

    /// <summary>
    /// Whether a seat's army is in Desperation now, as the game's pieces have it (<see cref="GameState.Desperate"/>,
    /// which keeps it for good as each turn ends); null, if no army ever is.
    /// </summary>
    public Func<GameState, SeatId, bool>? IsDesperate { get; init; }

    /// <summary>
    /// The kinds a river holds back (<see cref="MayMove"/> says how), drawn with a river just ahead of them that
    /// they may not cross: none, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> RiverBound { get; init; } = [];

    /// <summary>
    /// The kinds that step sideways only once across a river from their kingdom (<see cref="MayMove"/> says how), as
    /// a Xiangqi Soldier does: drawn on their own side, forward only, and across, sideways too: none, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> SidewaysAcrossRiver { get; init; } = [];

    /// <summary>
    /// The kinds with start-row powers, the two-cell first move and <i>en passant</i>, if they start within their
    /// army's <see cref="StartRows"/>: none, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> StartRowPowers { get; init; } = [];

    /// <summary>How many of an army's rows, from its back rank, are its start rows: 2, unless set.</summary>
    public int StartRows { get; init; } = 2;

    /// <summary>The kinds that may castle (a Western King): none, unless set.</summary>
    public ImmutableHashSet<PieceKindId> Castlers { get; init; } = [];

    /// <summary>The kinds a castler may castle with (a Western Rook): none, unless set.</summary>
    public ImmutableHashSet<PieceKindId> CastlingRooks { get; init; } = [];

    /// <summary>The kinds with the flying-general capture (a Xiangqi General): none, unless set.</summary>
    public ImmutableHashSet<PieceKindId> FlyingCapturers { get; init; } = [];

    /// <summary>The kinds that take by custody (the Tafl King, the Swede): none, unless set.</summary>
    public ImmutableHashSet<PieceKindId> Custodians { get; init; } = [];

    /// <summary>The kinds that convert the enemy lines they bracket (the Evangelist): none, unless set.</summary>
    public ImmutableHashSet<PieceKindId> Converters { get; init; } = [];

    /// <summary>
    /// Of <see cref="Converters"/>, those that convert lines no longer than so many pieces: the Witness, one (the
    /// user's issue #740: "only able to convert one piece at a time"); any other, a line of any length.
    /// </summary>
    public ImmutableDictionary<PieceKindId, int> ConverterReaches { get; init; } = [];

    /// <summary>
    /// The kinds that may flee the board from their own army's far corner (the Tafl King): none, unless set
    /// (<see cref="Flight"/>).
    /// </summary>
    public ImmutableHashSet<PieceKindId> Fleers { get; init; } = [];

    /// <summary>
    /// How the families of pieces that hem an enemy in, and take it where it stands, do so (the Tafl and Checkers
    /// pieces): none, unless set (<see cref="Execution"/>).
    /// </summary>
    public ImmutableList<Encirclement> Encirclements { get; init; } = [];

    /// <summary>
    /// The kinds whose pieces, leaders too, start as mercenaries (the Shogi pieces): none, unless set
    /// (<see cref="Mercenaries"/>).
    /// </summary>
    public ImmutableHashSet<PieceKindId> Mercenaries { get; init; } = [];

    /// <summary>The kinds that may call a leader face-off (a Janggi General): none, unless set.</summary>
    public ImmutableHashSet<PieceKindId> FaceOffCallers { get; init; } = [];

    /// <summary>
    /// The kinds that may step along a palace's lines (the Janggi General, Guard and Soldier): none, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> PalaceSteppers { get; init; } = [];

    /// <summary>
    /// Those of <see cref="PalaceSteppers"/> that step along them only toward their army's front (the Janggi Soldier):
    /// none, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> ForwardPalaceSteppers { get; init; } = [];

    /// <summary>
    /// The kinds that may slide along a palace's lines (the Janggi Chariot; <see cref="PalaceSlides"/>): none, unless
    /// set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> PalaceSliders { get; init; } = [];

    /// <summary>
    /// The kinds that may hop along a palace's lines (the Janggi Cannon; <see cref="PalaceSlides"/>): none, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> PalaceHoppers { get; init; } = [];

    /// <summary>
    /// The kinds a hop along a palace's lines may neither hop nor take, unless the hopper's movement restriction is
    /// lifted (the Cannons): none, unless set.
    /// </summary>
    public ImmutableHashSet<PieceKindId> PalaceUnhoppable { get; init; } = [];

    /// <summary>
    /// The edition from which <see cref="PalaceSliders"/> and <see cref="PalaceHoppers"/> follow the palace's lines:
    /// games dealt before it replay as they were played (none, unless set).
    /// </summary>
    public int PalaceSlidesSince { get; init; }

    /// <summary>
    /// Where every piece of a game dealt by a seed starts, each game its own armies, as <see cref="ArmyDealing"/>
    /// asks; null, if every game starts as <see cref="Start"/> has it.
    /// </summary>
    public Func<ArmyDealing, ImmutableList<Placement>>? Dealer { get; init; }

    /// <summary>
    /// Where <see cref="Dealer"/> placed each seat's palace, as the same dealing deals it: the centre of each, in seat
    /// order, as seat 0 sees its kingdom; none, where the palaces stand about the thrones dealt
    /// (<see cref="ArmyDrafting.PalacesAround"/>), as they always did before. None, unless set.
    /// </summary>
    public Func<ArmyDealing, ImmutableList<ArmySquare>>? PalaceDealer { get; init; }

    /// <summary>
    /// What each army <see cref="Dealer"/> deals may spend, as the same dealing sets it: what an army leaves of it
    /// starts its score, as a drafted army's does (the user, 2026-11-28: "Dealing is just a convenience ... it is the
    /// same game! Points should not magically disappear"). None, unless set: nothing kept.
    /// </summary>
    public Func<ArmyDealing, int>? BudgetDealer { get; init; }

    /// <summary>
    /// The terrain a game dealt by a seed is dealt (<see cref="GameState.Terrain"/>), as the variant numbers its
    /// terrains; null, if every game is played on the board as it is.
    /// </summary>
    public Func<int, int>? TerrainDealer { get; init; }

    /// <summary>
    /// What of the terrain <see cref="TerrainDealer"/> deals a game's creator may choose instead; nothing, unless set.
    /// </summary>
    public ImmutableList<TerrainAxis> TerrainAxes { get; init; } = [];

    /// <summary>How a game's players may draft their own armies, not dealt them; null, if they may not.</summary>
    public Drafting? Drafting { get; init; }

    /// <summary>The board's size as a game's creator may set it, if they may (<see cref="Resized"/>).</summary>
    public BoardSize? Board { get; init; }

    /// <summary>
    /// The variant on a board of another size, as a game's creator may set it; none, for a size it may not be played
    /// at. Null, if every game is played at the variant's own size.
    /// </summary>
    public Func<BoardSize, Chaturaji2027Variant?>? Resized { get; init; }

    /// <summary>The lines drawn on the board, as its rivers, in the game as it stands; none, if null.</summary>
    public Func<GameState, SquareGridTopology, ImmutableList<BoardLine>>? Lines { get; init; }

    /// <summary>What a player should be told of the terrain in the game as it stands; nothing, if null.</summary>
    public Func<GameState, string?>? Terrain { get; init; }

    /// <summary>Each seat's throne: the square its first leader starts on.</summary>
    public ImmutableDictionary<SeatId, CellId> Thrones([Required] SquareGridTopology grid) =>
        this.Start
            .Where(placed => this.Leaders.Contains(placed.Kind))
            .GroupBy(placed => placed.Owner)
            .ToImmutableDictionary(army => army.Key, army => grid.CellAt(army.First().Column, army.First().Row));

    public Position InitialPosition([Required] SquareGridTopology grid) => Pinwheel.PositionOf(grid, this.Start);
}
