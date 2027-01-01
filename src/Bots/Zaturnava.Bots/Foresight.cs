using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Play that looks ahead through the rest of the bot's own turn, as far as <paramref name="depth"/> of its
/// decisions: each action is worth the best the bot could make of where it leads, and where it waits on the
/// dice, the average of every way they could fall, each as likely as it is. So a roll is worth what the bot
/// would expect to make of it, against what a deliberate move makes for certain, though what it risks of that counts
/// more than what it may gain (<see cref="Worths"/>). Where the turn passes, or
/// the look ahead ends, the position is worth what <paramref name="valuing"/> says (Sage's
/// <see cref="Appraisal"/>, say), the enemy's reply weighed only as that counts it. To keep it quick, only
/// the <paramref name="beam"/> most promising actions at each step are followed further. Among actions
/// worth the same, it would rather do something than pass, and picks at random. Once <paramref name="limit"/>
/// (<see cref="Deadline.Limit"/>, if none) has passed, it looks no further: each position not yet looked into is
/// worth what <paramref name="valuing"/> says of it as it stands.
/// </summary>
internal sealed class Foresight(IPositionValuing valuing, int depth, int beam, TimeSpan? limit = null)
{
    private const double Tolerance = 1e-9;

    /// <summary>
    /// How many times over what a roll may leave the bot short of its surest play counts against it, unless a bot
    /// says otherwise (<see cref="Hand"/>): so a roll must promise more than that many times what it risks. Proposed:
    /// people weigh losses about 2.25 times as heavily as gains, as Kahneman and Tversky measured, and the user would
    /// rather not roll with a good move to hand, as at #434, where Sage's roll promised about 2.5 times what it risked
    /// of a sure capture. But that is the user's own bias, they say (2026-12-03), not right for every bot alike: so
    /// each may weigh it its own way. A gamble with nothing to lose by it is worth all it promises.
    /// </summary>
    public const double DefaultHand = 3;

    private readonly IPositionValuing _valuing = valuing;
    private readonly int _depth = depth;
    private readonly int _beam = beam;
    private readonly TimeSpan _limit = limit ?? Deadline.Limit;

    /// <summary>
    /// How many times over what a roll may leave the bot short of its surest play counts against it:
    /// <see cref="DefaultHand"/>, unless set; 1, a roll weighed at its average.
    /// </summary>
    public double Hand { get; init; } = DefaultHand;

    /// <summary>Whether it moves rather than pass on any tie (<see cref="Careful.StandingIfAsGood"/>).</summary>
    public bool IsRestless { get; init; }

    /// <summary>Where it keeps what it plans for its own later decisions (<see cref="TurnPlans"/>).</summary>
    public TurnPlans Plans { get; init; } = new();

    /// <summary>The whole decision this look ahead is part of, whose time it keeps within too, if given.</summary>
    public Deadline? Within { get; init; }

    public GameAction Choose(DecisionRequest request, Random random)
    {
        ImmutableList<(GameAction Action, double Worth)> worths = this.Worths(request);
        double best = worths.Max(worth => worth.Worth);
        ImmutableList<GameAction> top =
            [.. worths.Where(worth => worth.Worth >= best - Tolerance).Select(worth => worth.Action)];
        return Careful.StandingIfAsGood(request, top, random, this.IsRestless);
    }

    /// <summary>
    /// Each action the bot may play, with what it is worth, as this looks ahead; a roll, a bird in the bush, against
    /// the best it could do for certain, the bird in the hand (the user, 2026-12-03, on #434: "When you have at least
    /// one good move, rolling is probably not the best idea"): whatever each fall of the dice would leave it short of
    /// that counts <see cref="Hand"/> times over. Its looking ahead ends a share of its time early
    /// (<see cref="Glance"/>), what is left then weighed at a glance until its time is up, the obvious first
    /// (<see cref="ByTakingFirst"/>), the first action always (the live
    /// game e5a85184, 2027-01-01: Tactician, past its time, glanced at each of 134 actions, half a second apiece, for a
    /// minute more).
    /// </summary>
    internal ImmutableList<(GameAction Action, double Worth)> Worths(DecisionRequest request)
    {
        Deadline whole = new(this._limit, this.Within);
        Deadline deadline = whole.Sooner(Glance);
        bool MayWeigh(int index) => index == 0 || !whole.IsPast;

        ImmutableList<(GameAction Action, ImmutableList<(double Chance, double Worth)> Outcomes)> played =
        [
            .. ByTakingFirst(request, Playable.Of(request, isOwn: true))
                .Where((_, index) => MayWeigh(index))
                .Select(action => (
                    action,
                    this.OutcomesOf(request, Apply(request, request.State, action), this._depth - 1, deadline)
                )),
        ];
        double surest = played
            .Where(each => each.Outcomes.Count == 1)
            .Select(each => each.Outcomes[0].Worth)
            .DefaultIfEmpty(double.NegativeInfinity)
            .Max();
        return
        [
            .. played.Select(each => (
                each.Action,
                each.Outcomes.Count == 1
                    ? each.Outcomes[0].Worth
                    : Weighed(each.Outcomes, surest, this.Hand)
            )),
        ];
    }

    /// <summary>
    /// The share of its time kept back from looking ahead, for glancing at the actions it did not reach, within its
    /// time, not past it.
    /// </summary>
    internal const double Glance = 0.1;

    /// <summary>
    /// The actions, the obvious first, so that none is missed for want of time (the user, 2027-01-01: "bots should
    /// first look for 'obvious' moves and then think deeper about them as time allows"): the takes, the dearest taken
    /// first; then the moves that promote; then those of a piece the enemy attacks; then the rest, each in the order
    /// given.
    /// </summary>
    internal static IEnumerable<GameAction> ByTakingFirst(DecisionRequest request, ImmutableList<GameAction> actions)
    {
        GameState state = request.State;
        ILookup<CellId, Attack> theirs = Careful.AttacksBy(request, state, isAllied: false);
        return actions
            .Select(action => (
                Action: action,
                Taken: action is MoveAction move
                    && state.Position.PieceAt(move.To) is { } taken
                    && !state.Teams.AreAllied(taken.Owner, request.Seat)
                        ? request.Rules.KeepingWorthOf(taken.Kind)
                        : -1d,
                Promotes: action is MoveAction promoting
                    && request.Rules.StepsToPromotion(state, promoting.From) == 1,
                Attacked: action is MoveAction fleeing && theirs[fleeing.From].Any()
            ))
            .OrderByDescending(each => each.Taken)
            .ThenByDescending(each => each.Promotes)
            .ThenByDescending(each => each.Attacked)
            .Select(each => each.Action);
    }

    /// <summary>
    /// What a roll is worth, of what it may come to, against the <paramref name="surest"/> the bot could do for
    /// certain: the average, less <paramref name="hand"/> - 1 times what each outcome falls short of that, as likely
    /// as it is; so a roll that risks nothing is worth its average.
    /// </summary>
    internal static double Weighed(
        IReadOnlyList<(double Chance, double Worth)> outcomes,
        double surest,
        double hand
    ) =>
        outcomes.Sum(outcome => outcome.Chance * outcome.Worth) - Risked(outcomes, surest, hand);

    /// <summary>
    /// What a roll risks, beyond what its average counts: <paramref name="hand"/> - 1 times what each way the dice
    /// could fall would leave the bot short of the <paramref name="surest"/> it could do for certain, as likely as it
    /// is.
    /// </summary>
    internal static double Risked(IReadOnlyList<(double Chance, double Worth)> outcomes, double surest, double hand) =>
        (hand - 1) * outcomes.Sum(outcome => outcome.Chance * Math.Max(0, surest - outcome.Worth));

    /// <summary>Each way the dice could fall, its values in order, with how likely it is.</summary>
    internal static ImmutableList<(ImmutableList<int> Values, double Chance)> Outcomes(DiceRequest dice)
    {
        IEnumerable<ImmutableList<int>> rolls = Enumerable
            .Range(0, dice.Count)
            .Aggregate(
                (IEnumerable<ImmutableList<int>>)[[]],
                (partial, _) => partial.SelectMany(values => Enumerable.Range(1, dice.Sides).Select(values.Add))
            );
        double each = 1 / Math.Pow(dice.Sides, dice.Count);
        return
        [
            .. rolls
                .Select(values => values.Sort())
                .GroupBy(values => string.Join(',', values))
                .Select(same => (same.First(), same.Count() * each)),
        ];
    }

    /// <summary>What the state is worth to the bot: the average of what it may come to.</summary>
    private double WorthOf(DecisionRequest request, GameState state, int stepsLeft, Deadline deadline) =>
        this.OutcomesOf(request, state, stepsLeft, deadline).Sum(outcome => outcome.Chance * outcome.Worth);

    /// <summary>
    /// What the state may come to for the bot, each with how likely it is: if it waits on the bot's dice, what each
    /// way they could fall is worth; else one, for certain: while an enemy holding its throne moves its army for it,
    /// the worst that enemy could do with it; once its turn has passed (or the game is over), or the time is up, its
    /// value; else the best the bot could make of it.
    /// </summary>
    private ImmutableList<(double Chance, double Worth)> OutcomesOf(
        DecisionRequest request,
        GameState state,
        int stepsLeft,
        Deadline deadline
    ) =>
        (state.DecidingSeat == request.Seat && !deadline.IsPast, state.AwaitedDice) switch
        {
            (false, _) when state.ActingFor == request.Seat && !deadline.IsPast =>
                [(1d, this.WorstReplyOf(request, state))],
            (false, _) => [(1d, this._valuing.ValueOf(request, state))],
            (_, { } dice) =>
            [
                .. Outcomes(dice).Select(outcome => (
                    outcome.Chance,
                    this.WorthOf(
                        request,
                        Apply(request, state, new DiceAction(request.Seat, outcome.Values)),
                        stepsLeft,
                        deadline
                    )
                )),
            ],
            _ => [(1d, this.BestOf(request, state, stepsLeft, deadline))],
        };

    /// <summary>
    /// The best the bot could make of the state, stopping there or taking any of its next actions, each
    /// worth its value - but the most promising followed further, while steps are left; no more of them weighed once
    /// the time is up, standing as it is still counted (report 86c113e6: each search under way weighed all of its
    /// moves, 35 ms apiece, seconds past its time).
    /// </summary>
    private double BestOf(DecisionRequest request, GameState state, int stepsLeft, Deadline deadline)
    {
        DecisionRequest now = request with { State = state, LegalActions = request.Rules.LegalActions(state) };
        ImmutableList<(GameAction Action, GameState After, double Worth)> next =
        [
            .. Playable.Of(now)
                .TakeWhile(_ => !deadline.IsPast)
                .Select(action => (action, After: Apply(request, state, action)))
                .Select(step => (step.action, step.After, this._valuing.ValueOf(request, step.After)))
                .OrderByDescending(step => step.Item3),
        ];
        ImmutableList<(GameAction Action, double Worth)> weighed =
        [
            .. next.Select(step => (step.Action, step.Worth)),
            .. stepsLeft > 1
                ? next.Take(this._beam)
                    .Select(step => (step.Action, this.WorthOf(request, step.After, stepsLeft - 1, deadline)))
                : [],
        ];
        double standing = this._valuing.ValueOf(request, state);
        // the best, should it beat standing as it is; else none planned, and decided afresh once there
        GameAction? planned = weighed
            .Where(step => step.Worth >= standing)
            .OrderByDescending(step => step.Worth)
            .Select(step => step.Action)
            .FirstOrDefault();
        this.Plans.Plan(state, planned, stepsLeft);

        return weighed.Select(step => step.Worth).Append(standing).Max();
    }

    /// <summary>
    /// What the enemy on the bot's throne would likely leave the bot, moving the bot's army with the dice the bot
    /// left it (rules.md §6.3): a bot never hands its turn to an ally, so only an enemy ever moves for it. Passing
    /// so leaves that enemy both dice; moving first, one. The worst it could do, as likely as
    /// <see cref="OccupierMalice"/> says; else the army left as it stands: what the enemy might do is not certain, as
    /// what the bot does itself is (the user's report of 2026-12-04: Yi Sun-sin moved its Elephant into Green's reach,
    /// its only move, rather than pass and leave the user, on its throne, to do it, or not: "I could have used my turn
    /// to do something else and left the elephant to live another turn. Intelligent bots should not suicide their
    /// pieces when they can't think of anything better to do!!!!").
    /// </summary>
    private double WorstReplyOf(DecisionRequest request, GameState state)
    {
        double standing = this._valuing.ValueOf(request, state);
        double worst = request.Rules.LegalActions(state)
            .Select(action => this._valuing.ValueOf(request, Apply(request, state, action)))
            .Append(standing)
            .Min();
        return (OccupierMalice * worst) + ((1 - OccupierMalice) * standing);
    }

    /// <summary>
    /// How likely the enemy on the bot's throne is to do the worst it could with the bot's army (Proposed): likely,
    /// but not certain, so that a loss it might inflict weighs less than the same loss the bot would make itself.
    /// </summary>
    internal const double OccupierMalice = 0.75;

    private static GameState Apply(DecisionRequest request, GameState state, GameAction action) =>
        request.Rules.ApplyLegal(state, action).State;
}
