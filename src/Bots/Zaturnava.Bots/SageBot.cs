using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Weighs a position as a whole (<see cref="Appraisal"/>), and looks ahead through the rest of its own turn,
/// the dice included (<see cref="Foresight"/>): so it rolls when what it expects of the dice beats the best
/// move it could make without them. Deals in prisoners by the same measure. It weighs a position as it has
/// learned to for the ruleset, by playing itself, if it has; else as <paramref name="fallback"/> says.
/// </summary>
public sealed class SageBot(
    Random random,
    SageWeights fallback,
    ImmutableDictionary<string, SageWeights> learned
) : IBotPlaying
{
    public const string BotId = "sage";

    private const int Depth = 3;
    private const int Beam = 3;

    private readonly Random _random = random;
    private readonly SageWeights _fallback = fallback;
    private readonly ImmutableDictionary<string, SageWeights> _learned = learned;

    /// <summary>Sage as it has learned to play each ruleset.</summary>
    public SageBot(Random random)
        : this(random, SageWeights.Default, SageWeights.Learned)
    {
    }

    /// <summary>Sage weighing every ruleset as <paramref name="weights"/> says, as one trying them out.</summary>
    public SageBot(Random random, SageWeights weights)
        : this(random, weights, [])
    {
    }

    /// <summary>
    /// How many times over what a roll may leave it short of its best sure move counts against the roll
    /// (<see cref="Foresight.DefaultHand"/>, unless set, as a challenger may; 1 weighs a roll at its average).
    /// </summary>
    public double Hand { get; init; } = Foresight.DefaultHand;

    /// <summary>
    /// Whether it moves rather than pass on any tie (<see cref="Careful.StandingIfAsGood"/>), as a challenger may.
    /// </summary>
    public bool IsRestless { get; init; }

    /// <summary>
    /// How many positions its endgame search may judge each decision (<see cref="Endgame.Budget"/>, unless set, as a
    /// test may: 2026-12-30, the endgame played to its end took ten minutes and more at the full budget; "Fix them!").
    /// </summary>
    internal int EndgameBudget { get; init; } = Endgame.Budget;

    public BotProfile Profile { get; } = new(
        BotId,
        "Sage",
        "Thoughtful. Weighs the whole board (points, pieces, leaders, prisoners, thrones, and what each side "
            + "could take next) and plans the rest of its turn, dice included, choosing the best it finds; rarely "
            + "random. With few pieces left, it thinks several turns ahead and hunts the enemy's last pieces. Trades "
            + "prisoners when the trade leaves the board better for it. Calls a game won a little early, but does "
            + "not give up a close one.",
        UsesAi: false
    )
    {
        AsAlly = "Steady, seldom leaves a piece to be taken.",
        AsEnemy = "Punishes loose pieces, but sees only what could be taken next, not the reply after that.",
        Grade = BotGrade.Hard,
    };

    /// <summary>A chance that gains its team points (<see cref="Chances"/>).</summary>
    public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        Chances.Gainful(request, cancellationToken);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<GameAction>(cancellationToken)
            : Task.FromResult(
                Play(
                    request,
                    Ending.AnswerTo(request, Temper.Realist),
                    new Appraiser(this._learned.GetValueOrDefault(request.Rules.Id, this._fallback)),
                    this._random,
                    Endgame.SageLimit,
                    this.Hand,
                    this._plans,
                    this.IsRestless,
                    this.EndgameBudget,
                    cancellationToken
                )
            );

    /// <summary>What it planned for its own later decisions (<see cref="TurnPlans"/>).</summary>
    private readonly TurnPlans _plans = new();

    /// <summary>
    /// Sage's play, with positions judged by <paramref name="valuing"/>: <paramref name="ending"/>, if it has
    /// answered a proposal to end the game; else its answer to an offer, or an offer of its own, if it would
    /// make one, during its turn or once it is over; else what it would most expect of the rest of its turn, as
    /// <see cref="Foresight"/> sees it; in an endgame (<see cref="Endgame"/>), past its own turn, as Tactician looks,
    /// as few pieces let it. It weighs a ransom by the whole position once it is done
    /// (<see cref="ByPosition"/>), the points accepting scores left out, and only if its team can afford it
    /// (<see cref="Trading"/>): it accepts an offer that leaves it no worse off, and offers its allies' pieces
    /// back, then the trade that would leave it best off, if any leaves it better. Clearly ahead, it hires an enemy
    /// mercenary it holds, so that it cannot escape to fight again (<see cref="Denial"/>); weighing hires
    /// (<see cref="IPositionValuing.WeighsHires"/>), whenever the hire gains and it is not clearly behind.
    /// </summary>
    internal static GameAction Play(
        DecisionRequest request,
        GameAction? ending,
        IPositionValuing valuing,
        Random random,
        TimeSpan endgameLimit,
        double hand,
        TurnPlans plans,
        bool isRestless = false,
        int endgameBudget = Endgame.Budget,
        CancellationToken stopping = default
    )
    {
        Deadline whole = Deadline.ForDecision(stopping);
        return Play(
            request,
            ending,
            valuing,
            deciding => OnBoard(deciding, valuing, random, endgameLimit, hand, plans, isRestless, endgameBudget, whole),
            whole
        );
    }

    /// <summary>
    /// Sage's play on the board: in an endgame, Tactician's search, as long as <paramref name="endgameLimit"/> allows;
    /// else Sage's look ahead (<see cref="Foresight"/>); either weighing a roll against its best sure move as
    /// <paramref name="hand"/> says, and moving rather than pass on any tie if <paramref name="isRestless"/>; neither
    /// past the time of the <paramref name="whole"/> decision, if given.
    /// </summary>
    internal static GameAction OnBoard(
        DecisionRequest deciding,
        IPositionValuing valuing,
        Random random,
        TimeSpan endgameLimit,
        double hand,
        TurnPlans plans,
        bool isRestless = false,
        int endgameBudget = Endgame.Budget,
        Deadline? whole = null
    ) =>
        plans.PlannedFor(deciding)
        ?? (Endgame.IsEndgame(deciding.Rules, deciding.State)
            ? new Tactics(valuing, endgameBudget, Endgame.Width, endgameLimit)
            {
                Hand = hand,
                IsRestless = isRestless,
                Plans = plans,
                Within = whole,
            }.Choose(deciding, random)
            : new Foresight(valuing, Depth, Beam)
            {
                Hand = hand,
                IsRestless = isRestless,
                Plans = plans,
                Within = whole,
            }.Choose(deciding, random));

    /// <summary>
    /// Sage's play, but for the board, where it plays as <paramref name="choose"/> does (Tactician's search, say).
    /// Trades come last (the user, 2027-01-01: "the absolute lowest priority -- if there is time left after they've
    /// considered everything else"): with its moves still to play, it weighs them only once it has chosen on the
    /// board, in what is left of the <paramref name="whole"/> decision's time, if any, and offers the best instead,
    /// should one gain; accepted, it decides afresh on the position it leaves, with a whole decision's time again.
    /// Once its moves are done, it weighs them for <see cref="TradingLimit"/> at most.
    /// </summary>
    internal static GameAction Play(
        DecisionRequest request,
        GameAction? ending,
        IPositionValuing valuing,
        Func<DecisionRequest, GameAction> choose,
        Deadline? whole = null
    )
    {
        ByPosition judge = new(valuing);
        bool isMoving = request.LegalActions.Any(action => action is MoveAction or RollAction);
        return ending
            ?? Trading.AnswerTo(request, 0, judge)
            ?? (isMoving ? null : BestTrade(request, judge, new Deadline(TradingLimit, whole)))
            ?? Denial.HireOf(request, Temper.Even, valuing.WeighsHires)
            ?? Chosen(request, judge, choose, isMoving ? whole : null);
    }

    /// <summary>
    /// What <paramref name="choose"/> plays; but the best trade instead, should one gain, weighed in what is left of
    /// <paramref name="whole"/>, if any is.
    /// </summary>
    private static GameAction Chosen(
        DecisionRequest request,
        ByPosition judge,
        Func<DecisionRequest, GameAction> choose,
        Deadline? whole
    )
    {
        GameAction chosen = choose(request);
        return (whole is { IsPast: false } ? BestTrade(request, judge, whole) : null) ?? chosen;
    }

    /// <summary>
    /// How long Sage may weigh the trades it could offer once its moves are done: a thirtieth of a decision's time, a
    /// second of the usual 30 (the user, 2027-01-01: "After a bot is moved, it can separately think about trading
    /// before yielding its turn (after any captures), but it shouldn't spend much time on this"; report 86c113e6:
    /// 8 seconds of trades, then a whole search).
    /// </summary>
    internal static TimeSpan TradingLimit => Trading.Limit;

    /// <summary>
    /// A gift to an ally, if one may be made; else, of the trades that gain anything, the most even, then the one
    /// that gains the most; of those weighed before <paramref name="deadline"/>.
    /// </summary>
    private static OfferAction? BestTrade(DecisionRequest request, ByPosition judge, Deadline deadline) =>
        Trading.TradesOf(request, judge, deadline)
            .Where(trade => trade.IsGift || trade.Gain > 0)
            .OrderByDescending(trade => trade.IsGift)
            .ThenBy(trade => trade.Imbalance)
            .ThenByDescending(trade => trade.Gain)
            .FirstOrDefault()?.Offer;
}
