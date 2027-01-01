using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Rules on a line of cells, in which every piece attacks the cells either side of it - but a Boat
/// attacks along the line either way, up to the first piece in its way - and the legal actions are
/// whichever the test says, but for moves from a cell left empty. A move goes where it says, and scores
/// its actor what it takes (<see cref="ScoringRules.Worth"/>); passing does nothing. Seats 0 and 2 are
/// allied against 1 and 3, the even seats facing up the line and the odd ones down it; seat 0's throne is cell
/// 0, and the Raja leads. Its one measure of its own is how many Pawns an army has. A game starts with seat
/// 0's Raja and Pawn at one end, and seat 1's at the other.
/// </summary>
internal sealed class LineRules(ImmutableList<GameAction> legalActions) : IRulesApplying, IPositionMeasuring
{
    public static readonly SeatId Seat = new(0);
    public static readonly SeatId Enemy = new(1);
    public static readonly CellId Throne = new(0);
    public static readonly PieceKindId Pawn = new("pawn");
    public static readonly PieceKindId Horse = new("horse");
    public static readonly PieceKindId Boat = new("boat");
    public static readonly PieceKindId Elephant = new("elephant");
    public static readonly PieceKindId Raja = new("raja");

    private const int Length = 8;

    private readonly ImmutableList<GameAction> _legalActions = legalActions;

    public string Id => "line";

    public string Name => "Line";

    /// <summary>The line; or, if set, another way about it (as large a board around it, say).</summary>
    public ICellNavigating Topology { get; init; } = new LineTopology();

    /// <summary>Seat 0's throne, at the line's start; or, if set, others besides.</summary>
    public ImmutableDictionary<SeatId, CellId> Thrones { get; init; } =
        ImmutableDictionary<SeatId, CellId>.Empty.Add(Seat, Throne);

    /// <summary>The kinds counted heavy: none, unless set.</summary>
    public ImmutableHashSet<PieceKindId> Heavies { get; init; } = [];

    /// <summary>Seat 0 deciding, among <paramref name="legalActions"/>, with each piece on its cell.</summary>
    public static DecisionRequest Request(
        ImmutableList<GameAction> legalActions,
        params (int Cell, PieceKindId Kind, SeatId Owner)[] pieces
    )
    {
        LineRules rules = new(legalActions);
        ImmutableList<Seat> seats =
        [
            .. Enumerable.Range(0, 4)
                .Select(index => new Seat(new SeatId(index), new Direction(1 - (index % 2 * 2), 0))),
        ];
        Position position = pieces
            .Select((piece, index) => (piece, index))
            .Aggregate(
                Position.Empty,
                (placed, next) => placed.Place(
                    new CellId(next.piece.Cell),
                    new Piece(new PieceId(next.index), next.piece.Kind, next.piece.Owner)
                )
            );
        TeamGraph teams = TeamGraph.FromTeams([[Seat, new SeatId(2)], [Enemy, new SeatId(3)]]);
        GameState state = new(position, seats, teams, Seat, 1, [], []);
        return new DecisionRequest(rules, state, Seat, rules.LegalActions(state));
    }

    public static MoveAction Move(int from, int to) => new(Seat, new CellId(from), new CellId(to));

    public GameState CreateInitialState() =>
        Request(
            this._legalActions,
            (0, Raja, Seat),
            (1, Pawn, Seat),
            (Length - 2, Pawn, Enemy),
            (Length - 1, Raja, Enemy)
        ).State;

    public ImmutableList<GameAction> LegalActions([Required] GameState state) =>
        [
            .. this._legalActions.Where(action =>
                action is not MoveAction move || state.Position.PieceAt(move.From) is not null
            ),
        ];

    public Transition Apply([Required] GameState state, [Required] GameAction action) =>
        action switch
        {
            MoveAction move => new Transition(Moved(state, move), []),
            PetitionAction petition when this.Host is { } host => new Transition(
                state with { Petition = new Petition(state.Position.PieceAt(petition.Cell)!, petition.Cell, host) },
                []
            ),
            _ => new Transition(state, []),
        };

    /// <summary>The ally a petition asks to take its piece: none, so petitioning does nothing, unless set.</summary>
    public SeatId? Host { get; init; }

    /// <summary>How long a piece may stand in an enemy's kingdom before defecting: none defects, unless set.</summary>
    public int? DefectionTurns { get; init; }

    /// <summary>How many rounds may pass with no piece taken before points end the game: none, unless set.</summary>
    public int? QuietRounds { get; init; }

    /// <summary>The first cell of seat 1's kingdom, which runs from it to the line's end: cell 4, unless set.</summary>
    public int EnemyKingdomFrom { get; init; } = 4;

    public SeatId? DefectionHostOf([Required] GameState state, CellId cell, [Required] Piece piece) =>
        this.DefectionTurns is not null && piece.Owner.Value % 2 == 0 && cell.Value >= this.EnemyKingdomFrom
            ? Enemy
            : null;

    public bool MayOffer([Required] GameState state) => false;

    public bool MayGoBack([Required] GameState state, [Required] Prisoner prisoner) => true;

    public bool MayProposeEnd([Required] GameState state, SeatId seat) => false;

    public bool MayRejoin([Required] GameState state, SeatId seat) => false;

    public bool MayVoteAway([Required] GameState state, SeatId voter, SeatId absent) => false;

    public DecisionTimer TimerOf([Required] GameState state) => throw new NotSupportedException();

    public GameAction Parse([Required] ActionDescriptor descriptor) => throw new NotSupportedException();

    public int WorthOf(PieceKindId kind) => ScoringRules.Worth[kind];

    /// <summary>What each kind is worth keeping on the board: what it is worth, unless set.</summary>
    public ImmutableDictionary<PieceKindId, int> Keeping { get; init; } = ScoringRules.Worth;

    public int KeepingWorthOf(PieceKindId kind) => this.Keeping[kind];

    /// <summary>How many moves any piece may expect in a turn: one, unless set.</summary>
    public double Pace { get; init; } = 1;

    public double MovesPerTurn(PieceKindId kind) => this.Pace;

    /// <summary>
    /// Two dice, each letting any piece move as often as <see cref="Pace"/> has it: both, the same piece twice.
    /// </summary>
    public double TwiceChance(PieceKindId kind) => this.Pace / 2 * (this.Pace / 2);

    public int RansomPointsOf([Required] GameState state, [Required] RansomOffer offer) => 0;

    /// <summary>The kinds that attack as any piece does, but may move nowhere: none, unless set.</summary>
    public ImmutableHashSet<PieceKindId> Rooted { get; init; } = [];

    /// <summary>Where each piece attacks, but none of the <see cref="Rooted"/>.</summary>
    public ImmutableList<Attack> MovesOf([Required] GameState state, SeatId seat) =>
        [.. this.AttacksOf(state, seat).Where(attack => !this.Rooted.Contains(attack.Attacker.Kind))];

    public ImmutableList<Attack> AttacksOf([Required] GameState state, SeatId seat) =>
    [
        .. state.Position.Occupants
            .Where(occupant => occupant.Value.Owner == seat)
            .SelectMany(occupant => new[] { -1, 1 }
                .SelectMany(step => this.Reach(state, occupant.Value, occupant.Key.Value, step))
                .Select(cell => new Attack(occupant.Value, occupant.Key, new CellId(cell)))
            ),
    ];

    /// <summary>The seats on whose turns each army moves: its own alone, unless set.</summary>
    public ImmutableDictionary<SeatId, ImmutableHashSet<SeatId>> Movers { get; init; } = [];

    public ImmutableHashSet<SeatId> MoversOf([Required] GameState state, SeatId army) =>
        this.Movers.GetValueOrDefault(army) ?? [army];

    /// <summary>How many cells each way each kind attacks, leaping any between: one, unless set.</summary>
    public ImmutableDictionary<PieceKindId, int> Reaches { get; init; } = [];

    /// <summary>
    /// The cells a piece attacks one way: the next, or as many as its kind reaches; or, for a Boat, every one up to a
    /// piece.
    /// </summary>
    private IEnumerable<int> Reach(GameState state, Piece piece, int from, int step)
    {
        int cell = from + step;
        int reach = this.Reaches.GetValueOrDefault(piece.Kind, 1);
        while (cell is >= 0 and < Length)
        {
            yield return cell;
            reach--;
            bool isStopped = piece.Kind == Boat ? state.Position.PieceAt(new CellId(cell)) is not null : reach == 0;
            if (isStopped)
            {
                yield break;
            }

            cell += step;
        }
    }

    /// <summary>
    /// What a Pawn may become at the end of the line it faces (cell 7 for the even seats, 0 for the odd): none
    /// promotes, unless set.
    /// </summary>
    public PieceKindId? PromotesTo { get; init; }

    public int? StepsToPromotion([Required] GameState state, CellId cell) =>
        this.PromotesTo is not null && state.Position.PieceAt(cell) is { } piece && piece.Kind == Pawn
            ? piece.Owner.Value % 2 == 0 ? Length - 1 - cell.Value : cell.Value
            : null;

    public ImmutableList<PieceKindId> PromotionsOf([Required] GameState state, CellId cell) =>
        this.StepsToPromotion(state, cell) == 0 && this.PromotesTo is { } kind ? [kind] : [];

    public bool IsLeader(PieceKindId kind) => kind == Raja;

    public bool IsHeavy(PieceKindId kind) => this.Heavies.Contains(kind);

    public ImmutableList<string> Measures => ["pawns"];

    public ImmutableList<double> MeasuresOf([Required] GameState state, SeatId seat) =>
        [state.Position.Occupants.Values.Count(piece => piece.Owner == seat && piece.Kind == Pawn)];

    public string NameOf(PieceKindId kind) => throw new NotSupportedException();

    public string NameOf(SeatId seat) => throw new NotSupportedException();

    public string NameOfDie(int value) => throw new NotSupportedException();

    public bool MayUseDie([Required] GameState state, int value) => true;

    private static GameState Moved(GameState state, MoveAction move)
    {
        Piece? taken = state.Position.PieceAt(move.To);
        int gain = taken is null
            ? 0
            : ScoringRules.Worth[taken.Kind];
        return state with
        {
            Position = state.Position.Relocate(move.From, move.To),
            Scores = state.Scores.SetItem(move.Actor, state.Scores.GetValueOrDefault(move.Actor) + gain),
        };
    }
}

/// <summary>
/// The cells of a line, 0 up to 7: a step goes along it, and one any other way goes off it; every set of directions
/// is the line, both ways. Its cells may be counted as more or fewer than they are (<paramref name="counted"/>): a
/// board of that size, as far as a bot asks its size.
/// </summary>
internal sealed class LineTopology(int counted = 8) : ICellNavigating
{
    private const int Length = 8;

    public ImmutableList<CellId> Cells { get; } = [.. Enumerable.Range(0, counted).Select(cell => new CellId(cell))];

    public CellId? Step(CellId from, Direction direction) =>
        (direction.Second, from.Value + direction.First) switch
        {
            (0, >= 0 and < Length) => new CellId(from.Value + direction.First),
            _ => null,
        };

    public ImmutableList<Direction> Resolve([Required] DirectionSet set, Direction forward) =>
        [new(1, 0), new(-1, 0)];

    public ImmutableList<Direction> WaypointsOf(Direction leap) => [];

    /// <summary>Each cell a square, its number across, on the one row.</summary>
    public CellLayout LayoutOf(CellId cell) => new(cell.Value, 0, "square");

    public string NameOf(CellId cell) => throw new NotSupportedException();
}
