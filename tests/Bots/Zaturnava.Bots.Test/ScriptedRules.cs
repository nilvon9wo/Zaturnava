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
/// Rules in which each action the test names leads straight to the state it says, the turn passed to the
/// enemy - or to no one, once the game is over. Seats 0 and 2 are allied against 1 and 3, each with its
/// throne on the cell of its own number; a piece is worth what <see cref="ScoringRules.Worth"/> says, and
/// the Raja leads. Where a scripted state has the enemy moving for seat 0 (holding its throne), the enemy may
/// take any of <paramref name="replies"/>, each leading straight to the state it says. A kind comes from the game
/// <paramref name="origins"/> says, if any, those kinds its kinds; its armies are drafted if
/// <paramref name="isDraftable"/>.
/// </summary>
internal sealed class ScriptedRules(
    ImmutableDictionary<GameAction, GameState> results,
    ImmutableDictionary<GameAction, GameState>? replies = null,
    ImmutableDictionary<PieceKindId, string>? origins = null,
    bool isDraftable = false
) : IRulesApplying
{
    private readonly ImmutableDictionary<PieceKindId, string> _origins = origins ?? [];

    public bool IsDraftable { get; } = isDraftable;

    public ImmutableList<PieceKindId> Kinds => [.. this._origins.Keys];

    public static readonly SeatId Seat = new(0);
    public static readonly SeatId Enemy = new(1);
    public static readonly SeatId Ally = new(2);

    private readonly ImmutableDictionary<GameAction, GameState> _results = results;
    private readonly ImmutableDictionary<GameAction, GameState> _replies = replies ?? [];

    public string Id => "scripted";

    public string Name => "Scripted";

    /// <summary>A line counted as no cells: a script has no board to speak of, and so no endgame.</summary>
    public ICellNavigating Topology { get; } = new LineTopology(0);

    public ImmutableDictionary<SeatId, CellId> Thrones =>
        Enumerable.Range(0, 4).ToImmutableDictionary(seat => new SeatId(seat), seat => new CellId(seat));

    /// <summary>Seat 0 deciding, each piece on its cell.</summary>
    public static GameState State(params (int Cell, PieceKindId Kind, SeatId Owner)[] pieces) =>
        new(
            pieces
                .Select((piece, index) => (piece, index))
                .Aggregate(
                    Position.Empty,
                    (placed, next) => placed.Place(
                        new CellId(next.piece.Cell),
                        new Piece(new PieceId(next.index), next.piece.Kind, next.piece.Owner)
                    )
                ),
            [],
            TeamGraph.FromTeams([[Seat, Ally], [Enemy, new SeatId(3)]]),
            Seat,
            1,
            [],
            []
        );

    /// <summary>Seat 0 deciding which of the scripted actions to take.</summary>
    public DecisionRequest Request()
    {
        GameState state = State();
        return new DecisionRequest(this, state, Seat, this.LegalActions(state));
    }

    /// <summary>A Raja for seat 0 at one end of a line, and one for seat 1 at the other.</summary>
    public GameState CreateInitialState() =>
        State((0, LineRules.Raja, Seat), (7, LineRules.Raja, Enemy)) with
        {
            Seats = [.. Enumerable.Range(0, 4).Select(seat => new Seat(new SeatId(seat), new Direction(1, 0)))],
        };

    public ImmutableList<GameAction> LegalActions([Required] GameState state) =>
        (state.DecidingSeat == Seat, state.ActingFor == Seat) switch
        {
            (true, _) => [.. this._results.Keys],
            (_, true) => [.. this._replies.Keys],
            _ => [],
        };

    public Transition Apply([Required] GameState state, [Required] GameAction action)
    {
        GameState result = this._results.TryGetValue(action, out GameState? scripted)
            ? scripted
            : this._replies[action];
        return new Transition(result with { DecidingSeat = result.Outcome is null ? Enemy : null }, []);
    }

    public bool MayOffer([Required] GameState state) => false;

    public bool MayGoBack([Required] GameState state, [Required] Prisoner prisoner) => true;

    public bool MayProposeEnd([Required] GameState state, SeatId seat) => false;

    public bool MayRejoin([Required] GameState state, SeatId seat) => false;

    public bool MayVoteAway([Required] GameState state, SeatId voter, SeatId absent) => false;

    public DecisionTimer TimerOf([Required] GameState state) => throw new NotSupportedException();

    public GameAction Parse([Required] ActionDescriptor descriptor) => throw new NotSupportedException();

    public int WorthOf(PieceKindId kind) => ScoringRules.Worth[kind];

    public int RansomPointsOf([Required] GameState state, [Required] RansomOffer offer) => 0;

    public ImmutableList<Attack> AttacksOf([Required] GameState state, SeatId seat) => [];

    public bool IsLeader(PieceKindId kind) => kind == LineRules.Raja;

    public bool IsHeavy(PieceKindId kind) => false;

    public string NameOf(PieceKindId kind) => throw new NotSupportedException();

    public string NameOf(SeatId seat) => throw new NotSupportedException();

    public string NameOfDie(int value) => throw new NotSupportedException();

    public bool MayUseDie([Required] GameState state, int value) => true;

    /// <summary>
    /// The kind's guide: its game the first the origins name for it, any others ("Western+Makruk") games that play it
    /// too, and any after a slash ("Western/Equus") the families it belongs to beyond its games.
    /// </summary>
    public PieceGuide GuideOf(PieceKindId kind)
    {
        string[] told = this._origins.GetValueOrDefault(kind)?.Split('/') ?? [];
        string[] games = told.FirstOrDefault()?.Split('+') ?? [];
        return new(new PieceKind(kind, []))
        {
            Origin = games.FirstOrDefault(),
            AlsoIn = [.. games.Skip(1)],
            Themes = [.. told.Skip(1)],
        };
    }
}
