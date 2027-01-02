using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Weighs a position as Sage does (<see cref="Appraisal"/>), but looks further ahead (<see cref="Tactics"/>): past
/// its own turn, through its enemies' and allies', each playing as it would - its enemies against it, its allies
/// for themselves - and the dice, however they fall. So it sees what an enemy would do in reply, where Sage only
/// counts what an enemy could take next. It looks as far as <paramref name="budget"/> lets it, following the
/// <paramref name="width"/> most promising actions at each decision. Ends games and deals in prisoners as Sage does.
/// It weighs a position as Sage has learned to for the ruleset, if it has; else as <paramref name="fallback"/> says.
/// It thinks no longer than <see cref="Limit"/> over a decision.
/// </summary>
public sealed class TacticianBot(
    Random random,
    int budget,
    int width,
    SageWeights fallback,
    ImmutableDictionary<string, SageWeights> learned
) : IBotPlaying
{
    public const string BotId = "tactician";

    /// <summary>How many positions it may reach or judge for each decision (Proposed).</summary>
    public const int Budget = 4000;

    /// <summary>How many actions it follows further at each decision past its first (Proposed).</summary>
    public const int Width = 6;

    /// <summary>
    /// The longest it thinks over one decision, whatever is left of its budget: the bots' common
    /// <see cref="Deadline.Limit"/>, checked before each position it looks at (the user, 2026-12-02: "30 seconds
    /// seems reasonable - if it is enforced properly"); positions it judged before, in a decision or a turn gone as
    /// it expected, it judges at once (<see cref="Judgements"/>; the user's report of 2026-11-30, #444: "Tactician is
    /// often very slow").
    /// </summary>
    public static TimeSpan Limit => Deadline.Limit;

    private readonly Random _random = random;
    private readonly int _budget = budget;
    private readonly int _width = width;
    private readonly SageWeights _fallback = fallback;
    private readonly ImmutableDictionary<string, SageWeights> _learned = learned;

    /// <summary>What it has judged positions worth, kept from decision to decision and turn to turn.</summary>
    private readonly Judgements _remembered = new();

    /// <summary>Tactician weighing positions as Sage has learned to, as far as it looks by default.</summary>
    public TacticianBot(Random random)
        : this(
            random,
            Budget,
            Width,
            Searched(SageWeights.Default),
            SageWeights.Learned.ToImmutableDictionary(learned => learned.Key, learned => Searched(learned.Value))
        )
    {
    }

    /// <summary>
    /// Sage's weights, without foreseeing a regent's second move (<see cref="Hunting.Regents"/>): Tactician's search
    /// plays the regent's moves out itself, so counting them in its appraisal too counted them twice, and it stepped
    /// its Raja to guard a Pawn rather than take an enemy Raja safely, the regency taking it would hand the Raja's ally
    /// counted against it (2027-01-02).
    /// </summary>
    private static SageWeights Searched(SageWeights weights) =>
        weights with { Hunting = weights.Hunting with { Regents = false } };

    /// <summary>Tactician weighing every ruleset as <paramref name="weights"/> says.</summary>
    public TacticianBot(Random random, int budget, int width, SageWeights weights)
        : this(random, budget, width, weights, [])
    {
    }

    /// <summary>
    /// How many times over what a roll may leave it short of its best sure move counts against the roll
    /// (<see cref="Foresight.DefaultHand"/>, unless set, as a challenger may).
    /// </summary>
    public double Hand { get; init; } = Foresight.DefaultHand;

    public BotProfile Profile { get; } = new(
        BotId,
        "Tactician",
        "Calculating. Weighs the whole board (points, pieces, leaders, prisoners, thrones) and thinks past its "
            + "own turn, through everyone else's and every way the dice could fall, expecting its enemies to play "
            + "their best against it; rarely random. With few pieces left, it looks further still and hunts the "
            + "enemy's last pieces. Trades prisoners when the board would be better for it; calls a game won a "
            + "little early, but does not give up a close one.",
        UsesAi: false
    )
    {
        AsAlly = "Sees the reply coming and steers clear of traps.",
        AsEnemy = "Hard to bait, and plans captures beyond its own turn.",
        Grade = BotGrade.Hard,
    };

    /// <summary>A chance that gains its team points (<see cref="Chances"/>).</summary>
    public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        Chances.Gainful(request, cancellationToken);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<GameAction>(cancellationToken)
            : Task.FromResult(this.Chosen(request, cancellationToken));

    private GameAction Chosen(DecisionRequest request, CancellationToken stopping)
    {
        Appraiser valuing = new(this._learned.GetValueOrDefault(request.Rules.Id, this._fallback));
        Deadline whole = Deadline.ForDecision(stopping);
        // in an endgame, as far again as few pieces let it look (Endgame)
        Tactics tactics = new(
            valuing,
            Endgame.IsEndgame(request.Rules, request.State) ? Math.Max(this._budget, Endgame.Budget) : this._budget,
            this._width,
            Limit
        )
        {
            Remembered = this._remembered,
            Hand = this.Hand,
            Plans = this._plans,
            Within = whole,
        };
        return SageBot.Play(
            request,
            Ending.AnswerTo(request, Temper.Realist),
            valuing,
            deciding => this._plans.PlannedFor(deciding) ?? tactics.Choose(deciding, this._random),
            whole
        );
    }

    /// <summary>What it planned for its own later decisions (<see cref="TurnPlans"/>).</summary>
    private readonly TurnPlans _plans = new();
}
