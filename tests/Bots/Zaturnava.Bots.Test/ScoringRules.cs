using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Rules in which each action scores whatever <paramref name="points"/> says for it (nothing, if it
/// says nothing), for its actor; all a bot can learn from them is what each action is worth, what each
/// kind of piece is worth (<see cref="Worth"/>), and that the Raja leads. Any seat may offer once its
/// turn is over.
/// </summary>
internal sealed class ScoringRules(ImmutableDictionary<GameAction, int> points) : IRulesApplying
{
    public static readonly SeatId Seat = new(0);

    public static readonly ImmutableDictionary<PieceKindId, int> Worth =
        ImmutableDictionary<PieceKindId, int>.Empty
            .Add(new PieceKindId("pawn"), 1)
            .Add(new PieceKindId("minister"), 2)
            .Add(new PieceKindId("horse"), 3)
            .Add(new PieceKindId("boat"), 4)
            .Add(new PieceKindId("elephant"), 4)
            .Add(new PieceKindId("raja"), 5)
            .Add(new PieceKindId("chancellor"), 10)
            .Add(new PieceKindId("general"), 11);

    private readonly ImmutableDictionary<GameAction, int> _points = points;

    public string Id => "scoring";

    public string Name => "Scoring";

    public ICellNavigating Topology { get; } = new LineTopology();

    /// <summary>How each kind moves along the line; not at all, unless set.</summary>
    public ImmutableDictionary<PieceKindId, ImmutableList<MovementRule>> Moves { get; init; } = [];

    /// <summary>
    /// How many squares each kind reaches on an open board, as its drawing shows: the Raja 8, stepping each way; the
    /// Elephant, a Rook, 16; the Horse 8; the Boat 4; the Pawn 1.
    /// </summary>
    public static readonly ImmutableDictionary<PieceKindId, int> Reach =
        ImmutableDictionary<PieceKindId, int>.Empty
            .Add(new PieceKindId("pawn"), 1)
            .Add(new PieceKindId("horse"), 8)
            .Add(new PieceKindId("boat"), 4)
            .Add(new PieceKindId("elephant"), 16)
            .Add(new PieceKindId("raja"), 8);

    public PieceGuide GuideOf(PieceKindId kind) =>
        new(new PieceKind(kind, this.Moves.GetValueOrDefault(kind, [])))
        {
            Diagram = new MoveDiagram(9, [.. Enumerable.Range(0, Reach.GetValueOrDefault(kind))], [], []),
        };

    /// <summary>How many moves a piece may expect each turn: one, unless set.</summary>
    public double Pace { get; init; } = 1;

    public double MovesPerTurn(PieceKindId kind) => this.Pace;

    public ImmutableDictionary<SeatId, CellId> Thrones => [];

    public static GameState State() => new(Position.Empty, [], TeamGraph.FromTeams([]), Seat, 1, [], []);

    public GameState CreateInitialState() => State();

    public ImmutableList<GameAction> LegalActions([Required] GameState state) =>
        this.LegalIn?.Invoke(state) ?? [.. this._points.Keys];

    /// <summary>The legal actions in each state, in place of the actions scored; those, unless set.</summary>
    public Func<GameState, ImmutableList<GameAction>?>? LegalIn { get; init; }

    /// <summary>The state each action named leads to, its points added; any other leaves it as it was.</summary>
    public ImmutableDictionary<GameAction, GameState> Results { get; init; } = [];

    /// <summary>The actions the rules refuse, as not allowed now; none, unless set.</summary>
    public ImmutableHashSet<GameAction> Refused { get; init; } = [];

    public Transition Apply([Required] GameState state, [Required] GameAction action)
    {
        GameState result = this.Refused.Contains(action)
            ? throw new IllegalActionException(action)
            : this.Results.GetValueOrDefault(action, state);
        return new(
            result with
            {
                Scores = result.Scores.SetItem(
                    action.Actor,
                    result.Scores.GetValueOrDefault(action.Actor) + this._points.GetValueOrDefault(action)
                ),
            },
            []
        );
    }

    public bool MayOffer([Required] GameState state) => true;

    /// <summary>The prisoners that may not go home yet; every other may.</summary>
    public ImmutableHashSet<PieceId> Waiting { get; init; } = [];

    public bool MayGoBack([Required] GameState state, [Required] Prisoner prisoner) =>
        !this.Waiting.Contains(prisoner.Piece.Id);

    /// <summary>Whether a seat may propose ending the game; no one may, unless set.</summary>
    public bool MayPropose { get; init; }

    public bool MayProposeEnd([Required] GameState state, SeatId seat) => this.MayPropose;

    /// <summary>How far ahead a lead is clear: Chaturaji 2027's 10, unless set.</summary>
    public int ClearLead { get; init; } = 10;

    public bool MayRejoin([Required] GameState state, SeatId seat) => false;

    public bool MayVoteAway([Required] GameState state, SeatId voter, SeatId absent) => false;

    public DecisionTimer TimerOf([Required] GameState state) => throw new NotSupportedException();

    public GameAction Parse([Required] ActionDescriptor descriptor) => throw new NotSupportedException();

    public int WorthOf(PieceKindId kind) => Worth[kind];

    /// <summary>What accepting a ransom scores its receiver, for each prisoner asked for; none, unless set.</summary>
    public int RansomPoints { get; init; }

    public int RansomPointsOf([Required] GameState state, [Required] RansomOffer offer) =>
        this.RansomPoints * offer.Asked.Count;

    /// <summary>Seat 1's attacks, whatever the state; none, unless set. No other seat attacks.</summary>
    public ImmutableList<Attack> Attacks { get; init; } = [];

    /// <summary>Each seat's attacks in each state, in place of <see cref="Attacks"/>; none, unless set.</summary>
    public Func<GameState, SeatId, ImmutableList<Attack>>? AttacksIn { get; init; }

    public ImmutableList<Attack> AttacksOf([Required] GameState state, SeatId seat) =>
        this.AttacksIn?.Invoke(state, seat)
        ?? (seat == new SeatId(1)
            ? this.Attacks
            : []);

    public bool IsLeader(PieceKindId kind) => kind == new PieceKindId("raja");

    public bool IsHeavy(PieceKindId kind) => kind == new PieceKindId("elephant");

    /// <summary>How many steps the piece on each cell has to its promotion; none promotes, unless set.</summary>
    public ImmutableDictionary<CellId, int> PromotionSteps { get; init; } = [];

    public int? StepsToPromotion([Required] GameState state, CellId cell) =>
        this.PromotionSteps.TryGetValue(cell, out int steps) ? steps : null;

    public string NameOf(PieceKindId kind) => throw new NotSupportedException();

    public string NameOf(SeatId seat) => throw new NotSupportedException();

    public string NameOfDie(int value) => throw new NotSupportedException();

    public bool MayUseDie([Required] GameState state, int value) => true;
}
