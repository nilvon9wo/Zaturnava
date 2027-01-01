using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Pythia's search (Proposed): Monte Carlo tree search, open loop. Each of <paramref name="iterations"/> passes
/// starts at the decision to make and follows the actions most worth trying, as UCT reckons them, down the tree,
/// rolling the dice afresh wherever the game waits on them, so that the tree is of actions alone and every way the
/// dice may fall is sampled as often as it is likely. Where the pass first reaches an action not tried yet, it
/// tries it, and the position it leads to, once any decisions with one thing to do that follow are made (the user's
/// report of 2026-11-29, #430: a move made without rolling was judged with the turn not yet passed, as if its
/// Elephant, beside an enemy Raja, would take it before the Raja could take the Elephant), is judged by
/// <paramref name="valuing"/> (Sage's learned
/// <see cref="Appraisal"/>, say), as AlphaZero judges by its network rather than playing on at random; a pass also
/// stops, and judges, once the game is over or <paramref name="horizon"/> decisions deep. The bot and its allies
/// play for the most its team can make of a position, its enemies for the least; untried actions are tried in a
/// random order, so that a pass costs one judgement. Values are scaled to those seen so far, so that UCT's
/// <paramref name="exploration"/> means the same whatever the game's scale. It plays the action it tried most,
/// rather than pass, and at random among equals. Should <paramref name="limit"/> (<see cref="Deadline.Limit"/>, if
/// none) pass first, it stops passing and plays as the passes so far say.
/// </summary>
internal sealed class MonteCarlo(
    IPositionValuing valuing,
    int iterations,
    int horizon,
    double exploration,
    TimeSpan? limit = null
)
{
    /// <summary>The actions not tried: offers, proposals and votes, playing nothing on the board.</summary>
    private static readonly ImmutableHashSet<Type> NotPlay =
    [
        typeof(OfferAction), typeof(ProposeEndAction), typeof(VoteAwayAction), typeof(PassAwayAction),
        typeof(RejoinAction),
    ];

    /// <summary>How many decisions with one thing to do a pass may go through free, before they count.</summary>
    private const int MostForced = 32;

    private readonly IPositionValuing _valuing = valuing;
    private readonly int _iterations = iterations;
    private readonly int _horizon = horizon;
    private readonly double _exploration = exploration;
    private readonly TimeSpan _limit = limit ?? Deadline.Limit;

    /// <summary>
    /// How many times over what its roll may leave the bot short of its surest play counts against it
    /// (<see cref="Foresight.DefaultHand"/>, unless set).
    /// </summary>
    public double Hand { get; init; } = Foresight.DefaultHand;

    /// <summary>The whole decision this search is part of, whose time it keeps within too, if given.</summary>
    public Deadline? Within { get; init; }

    public GameAction Choose(DecisionRequest request, Random random)
    {
        // its passes play each capture's exchange out, so it judges trading down itself
        ImmutableList<GameAction> playable = Playable.Of(request, isOwn: true, isSearched: true);
        return playable.Count == 1
            ? playable[0]
            : this.Searched(request, playable, random);
    }

    private GameAction Searched(DecisionRequest request, ImmutableList<GameAction> playable, Random random)
    {
        Tree tree = new(request, this._valuing, random, this._exploration);
        Node root = Tree.Root(playable);
        Deadline deadline = new(this._limit, this.Within);
        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        for (int pass = 0; pass < this._iterations && (pass == 0 || !deadline.IsPast); pass++)
        {
            tree.Pass(root, this._horizon);
            if (IsSettled(root, this.PassesLeft(pass + 1, clock.Elapsed, deadline.Left)))
            {
                break;
            }
        }

        int most = root.Children.Max(child => child.Visits);
        ImmutableList<GameAction> top =
            [.. root.Children.Where(child => child.Visits == most).Select(child => child.Action!)];
        GameAction chosen = Careful.StandingIfAsGood(request, top, random);
        return Surer(root, chosen, this.Hand) ?? chosen;
    }

    /// <summary>
    /// If the chosen action is the bot's roll, the sure action worth the most, if the roll, weighed against it as
    /// <see cref="Foresight.Weighed"/> weighs one by how its dice fell, is worth less (the user, 2026-12-03, on #434:
    /// "A bird in the hand is usually better than a bird in the bush"); else none.
    /// </summary>
    private static GameAction? Surer(Node root, GameAction chosen, double hand)
    {
        if (chosen is not RollAction)
        {
            return null;
        }

        ImmutableList<Node> sure = [.. root.Children.Where(child => child.Action is not RollAction)];
        Node surest = sure.MaxBy(child => child.Mean)!; // with two or more choices, there is some sure one
        Node roll = root.Children.First(child => child.Action == chosen);
        int rolled = roll.Falls.Values.Sum(fall => fall.Visits);
        ImmutableList<(double Chance, double Worth)> falls =
            [.. roll.Falls.Values.Select(fall => ((double)fall.Visits / rolled, fall.Total / fall.Visits))];
        return roll.Mean - Foresight.Risked(falls, surest.Mean, hand) < surest.Mean
            ? surest.Action
            : null;
    }

    /// <summary>
    /// How many passes could still be made: the budget's rest, or, if fewer, as many as the time left allows at the
    /// pace of those made so far.
    /// </summary>
    private int PassesLeft(int made, TimeSpan spent, TimeSpan left) =>
        (int)Math.Min(this._iterations - made, made * (left.Ticks / (double)Math.Max(1, spent.Ticks)));

    /// <summary>
    /// Whether the action tried most is so far ahead that the passes left could not bring another level with it, so
    /// that more passes could not change what is played: an easy move needs no more of them (the user, 2027-01-02:
    /// "speed up Pythia's easy moves"; she took her whole 24 seconds over nearly every move). Not if it is the bot's
    /// roll, as a roll is then weighed against the surest move by their values (<see cref="Surer"/>), which more passes
    /// may change.
    /// </summary>
    private static bool IsSettled(Node root, int left)
    {
        // a search has two or more actions to choose among (Choose)
        Node first = root.Children.MaxBy(child => child.Visits)!;
        int second = root.Children.Where(child => child != first).Max(child => child.Visits);
        return first.Action is not RollAction && first.Visits - second > left;
    }

    /// <summary>Whether an action is play on the board, not an offer, a proposal or a vote.</summary>
    private static bool IsPlay(GameAction action) => !NotPlay.Contains(action.GetType());

    /// <summary>
    /// A decision in the tree, reached by <see cref="Action"/>: how often passes have gone through it, the value
    /// they found, to the bot's team, and the actions tried from it. Which may be tried is known only once a pass
    /// stands at it, as they may differ with the dice.
    /// </summary>
    private sealed class Node(GameAction? action)
    {
        public GameAction? Action { get; } = action;

        public int Visits { get; set; }

        public double Total { get; set; }

        public List<Node> Children { get; } = [];

        /// <summary>
        /// For the bot's roll at the root, each way its dice fell, with how often passes went through it and the value
        /// they found; for any other node, none.
        /// </summary>
        public Dictionary<string, (int Visits, double Total)> Falls { get; } = new(StringComparer.Ordinal);

        public double Mean => this.Total / this.Visits;
    }

    /// <summary>One decision's search: its passes share the tree, the dice and the range of values seen.</summary>
    private sealed class Tree(DecisionRequest request, IPositionValuing valuing, Random random, double exploration)
    {
        private readonly DecisionRequest _request = request;
        private readonly IPositionValuing _valuing = valuing;
        private readonly Random _random = random;
        private readonly double _exploration = exploration;
        private double _lowest = double.PositiveInfinity;
        private double _highest = double.NegativeInfinity;

        /// <summary>The root, each of <paramref name="playable"/> a child, none tried yet.</summary>
        public static Node Root(ImmutableList<GameAction> playable)
        {
            Node root = new(null);
            root.Children.AddRange(playable.Select(action => new Node(action)));
            return root;
        }

        /// <summary>A pass down the tree from <paramref name="root"/>, and its value back up the way it came.</summary>
        public void Pass(Node root, int horizon)
        {
            List<Node> path = [root];
            GameState state = this._request.State;
            Node node = root;
            int depth = 0;
            int forced = 0;
            bool isNew = false;
            string? fall = null;
            bool isRolling = false;
            while (state.Outcome is null && depth < horizon)
            {
                SeatId seat = state.DecidingSeat.GetValueOrDefault(); // a game not over waits on someone
                if (state.AwaitedDice is { } dice)
                {
                    if (isNew)
                    {
                        break;
                    }

                    ImmutableList<int> rolled = this.Roll(dice);
                    if (isRolling)
                    {
                        fall = string.Join(',', rolled);
                        isRolling = false;
                    }

                    state = this.Apply(state, new DiceAction(seat, rolled));
                    continue;
                }

                DecisionRequest deciding = this.Deciding(state, seat);
                ImmutableList<GameAction> legal = node == root
                    ? [.. root.Children.Select(child => child.Action!)]
                    : [.. Playable.Of(deciding).Where(IsPlay)];
                if (legal.IsEmpty)
                {
                    break;
                }

                if (legal.Count == 1 && forced < MostForced)
                {
                    forced++;
                    state = this.Apply(state, legal[0]);
                    continue;
                }

                if (isNew)
                {
                    break;
                }

                (node, isNew) = this.Step(node, legal, deciding, state);
                isRolling = node.Action is RollAction && path.Count == 1;
                state = this.Apply(state, node.Action!);
                path.Add(node);
                depth++;
            }

            double value = this._valuing.ValueOf(this._request, state);
            this._lowest = Math.Min(this._lowest, value);
            this._highest = Math.Max(this._highest, value);
            foreach (Node passed in path)
            {
                passed.Visits++;
                passed.Total += value;
            }

            if (fall is not null)
            {
                (int visits, double total) = path[1].Falls.GetValueOrDefault(fall);
                path[1].Falls[fall] = (visits + 1, total + value);
            }
        }

        /// <summary>
        /// The child to go on to: an action untried here, at random, if any is legal now; else the tried one UCT
        /// rates best for the seat deciding. Whether it is new.
        /// </summary>
        private (Node Next, bool IsNew) Step(
            Node node,
            ImmutableList<GameAction> legal,
            DecisionRequest deciding,
            GameState state
        )
        {
            ImmutableHashSet<GameAction> allowed = [.. legal];
            ImmutableHashSet<GameAction> tried =
            [
                .. node.Children.Where(child => child.Visits > 0).Select(child => child.Action!),
            ];
            ImmutableList<GameAction> untried = [.. legal.Where(action => !tried.Contains(action))];
            if (untried.IsEmpty)
            {
                bool isTeams = state.Teams.AreAllied(deciding.Seat, this._request.Seat);
                Node best = node.Children
                    .Where(child => allowed.Contains(child.Action!))
                    .MaxBy(child => this.Rating(child, node.Visits, isTeams))!;
                return (best, false);
            }

            GameAction first = untried[this._random.Next(untried.Count)];
            Node? known = node.Children.Find(child => child.Action == first);
            if (known is not null)
            {
                return (known, true);
            }

            Node next = new(first);
            node.Children.Add(next);
            return (next, true);
        }

        /// <summary>
        /// UCT's rating of a child, for its parent's seat: its mean value scaled to those seen so far, from the
        /// bot's team's side if the seat is on it, else from the other side; and a bonus for having been tried
        /// seldom.
        /// </summary>
        private double Rating(Node child, int parentVisits, bool isTeams)
        {
            double range = this._highest - this._lowest;
            double scaled = range > 0
                ? (child.Mean - this._lowest) / range
                : 0.5;
            double exploit = isTeams
                ? scaled
                : 1 - scaled;
            return exploit + (this._exploration * Math.Sqrt(Math.Log(parentVisits) / child.Visits));
        }

        /// <summary>How the dice fall this time: each at random, ordered as <see cref="Foresight"/> has them.</summary>
        private ImmutableList<int> Roll(DiceRequest dice) =>
            [.. Enumerable.Range(0, dice.Count).Select(_ => this._random.Next(1, dice.Sides + 1)).Order()];

        private DecisionRequest Deciding(GameState state, SeatId seat) =>
            this._request with { State = state, Seat = seat, LegalActions = this._request.Rules.LegalActions(state) };

        private GameState Apply(GameState state, GameAction action) =>
            this._request.Rules.ApplyLegal(state, action).State;
    }
}
