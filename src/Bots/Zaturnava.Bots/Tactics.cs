using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Tactician's search (Proposed): a look ahead past the end of the bot's own turn, through every seat's, each
/// mind playing as it would. The bot plays for the best it can make of a position; an enemy, for the worst it
/// can leave the bot (alpha-beta, so that a line already shown worse than another is followed no further); an
/// ally, as it would choose for itself, looking one step ahead, as a mind of its own and not the bot's to
/// command. Where the game waits on the dice, a position is worth the average of every way they could fall,
/// each as likely as it is. It looks one decision further at a time, the best actions first, for as long as
/// <paramref name="budget"/> lasts - each position reached or judged spending one - and plays as the last look
/// it finished says. Past the first step, only the <paramref name="width"/> most promising actions at each
/// decision are followed. A position at the end of the look, or one in which the game is over, is worth what
/// <paramref name="valuing"/> says (Sage's <see cref="Appraisal"/>, say). Among actions worth the same, it
/// would rather do something than pass, and picks at random. Time counts as the budget does: once
/// <paramref name="limit"/> has passed, the budget is spent.
/// </summary>
internal sealed class Tactics(IPositionValuing valuing, int budget, int width, TimeSpan limit)
{
    private const double Tolerance = 1e-9;

    /// <summary>
    /// What share of the best a move's searched worth may fall short of it and still count as coming to the same,
    /// the move that gains sooner then chosen (<see cref="Sooner"/>): so that a sliver of development, deep in the
    /// search, does not outweigh taking a Rook now (report aff40b96: the side ahead should simplify the board rather
    /// than leave an enemy Rook loose, the user, 2026-12-28). Proposed.
    /// </summary>
    private const double Even = 1e-2;

    /// <summary>
    /// How many decisions with only one thing to do a line may pass through without the look growing any shorter;
    /// past that, each counts as any other does, so that a line of nothing but passing ends.
    /// </summary>
    private const int MostForced = 32;

    private readonly IPositionValuing _valuing = valuing;
    private readonly int _budget = budget;
    private readonly int _width = width;
    private readonly TimeSpan _limit = limit;

    /// <summary>
    /// What positions were judged worth before, to judge each met again at once (<see cref="Judgements"/>); none,
    /// unless given. Each still spends as much of the budget, so that it looks as far as it would without them, only
    /// sooner.
    /// </summary>
    public Judgements? Remembered { get; init; }

    /// <summary>
    /// How many times over what its roll may leave the bot short of its surest play counts against it
    /// (<see cref="Foresight.DefaultHand"/>, unless set).
    /// </summary>
    public double Hand { get; init; } = Foresight.DefaultHand;

    /// <summary>Whether it moves rather than pass on any tie (<see cref="Careful.StandingIfAsGood"/>).</summary>
    public bool IsRestless { get; init; }

    /// <summary>Where it keeps what it plans for its own later decisions (<see cref="TurnPlans"/>).</summary>
    public TurnPlans Plans { get; init; } = new();

    /// <summary>The whole decision this search is part of, whose time it keeps within too, if given.</summary>
    public Deadline? Within { get; init; }

    public GameAction Choose(DecisionRequest request, Random random)
    {
        // searched with the roll its rules leave the bot, chosen from those its own decision allows: the roll judged
        // beside them keeps the search's look where it was, for with it gone Tactician looked a ply deeper and left a
        // safe take of an enemy Raja to guard a Pawn (report 346ccd70's rule, StrategicPositionsTest)
        // and every action allowed is searched too, though the search's own list left it out (the background run's
        // arena, 2026-12-29, grand-legions-medium: "Sequence contains no elements", once its deeper look was mended)
        ImmutableList<GameAction> allowed = Playable.Of(request, isOwn: true);
        return allowed.Count == 1
            ? allowed[0]
            : this.Searched(request, Searchable(Playable.Of(request), allowed), allowed, random);
    }

    private GameAction Searched(
        DecisionRequest request,
        ImmutableList<GameAction> playable,
        ImmutableList<GameAction> allowed,
        Random random
    )
    {
        (ImmutableList<(GameAction Action, GameState After, double Worth)> worths,
            ImmutableList<(GameAction Action, GameState After, double Worth)> now) =
            this.Worths(request, playable, allowed);
        double best = worths.Max(worth => worth.Worth);
        double even = Math.Max(Tolerance, Math.Abs(best) * Even);
        ImmutableList<GameAction> top =
            [.. worths.Where(worth => worth.Worth >= best - even).Select(worth => worth.Action)];
        return Careful.StandingIfAsGood(request, Sooner(top, now), random, this.IsRestless);
    }

    /// <summary>
    /// What the search finds each action the bot may take worth, as it would choose between them: for one asking why
    /// it chose as it did (report a7681ef2, 2026-12-09: Green attacked the Tafl King defended, not the King defending
    /// it).
    /// </summary>
    internal ImmutableList<(GameAction Action, double Worth)> Scores(DecisionRequest request)
    {
        ImmutableList<GameAction> allowed = Playable.Of(request, isOwn: true);
        return
        [
            .. this.Worths(request, Searchable(Playable.Of(request), allowed), allowed).Worths
                .Select(worth => (worth.Action, worth.Worth)),
        ];
    }

    /// <summary>
    /// The actions allowed, each with the state it leads to and what the search, as deep as its budget and time let
    /// it, finds it worth; and the same as judged at once, before looking deeper.
    /// </summary>
    private (
        ImmutableList<(GameAction Action, GameState After, double Worth)> Worths,
        ImmutableList<(GameAction Action, GameState After, double Worth)> Now
        ) Worths(DecisionRequest request, ImmutableList<GameAction> playable, ImmutableList<GameAction> allowed)
    {
        // a deadline is a deadline: the looking ahead ends a share early, the moves not reached then glanced at until
        // the time is up, the allowed takes first, the first always (the live game e5a85184, 2027-01-01: Tactician
        // glanced at each of 134 actions, half a second apiece, for a minute past its time)
        Deadline whole = new(this._limit, this.Within);
        Search search = new(request, this._valuing, this._budget, this._width, whole.Sooner(Foresight.Glance))
        {
            Remembered = this.Remembered,
            Hand = this.Hand,
            Plans = this.Plans,
        };
        ImmutableList<(GameAction Action, GameState After, double Worth)> now =
        [
            .. Foresight.ByTakingFirst(request, playable)
                .OrderByDescending(allowed.Contains)
                .Where((_, index) => index == 0 || !whole.IsPast)
                .Select(action =>
                {
                    GameState after = search.Apply(request.State, action);
                    return (action, after, search.Judge(after));
                }),
        ];
        ImmutableList<(GameAction Action, GameState After, double Worth)> worths = this.Planned(search, now);
        bool isCut = now.Any(child => child.After.Outcome is null);
        for (int depth = 2; isCut && !search.IsSpent; depth++)
        {
            ImmutableList<(GameAction Action, GameState After, double Worth)> deeper =
                search.Root([.. worths.OrderByDescending(worth => worth.Worth)], depth);
            worths = deeper.IsEmpty
                ? worths
                : deeper;
            isCut = search.IsCut;
        }

        return (Allowed(worths, now, allowed), now);
    }

    /// <summary>
    /// The actions to search: <paramref name="playable"/>, and after them any of <paramref name="allowed"/> it lacks,
    /// as the bot's own decision may keep what a search foreseeing others' leaves out (Playable.Of).
    /// </summary>
    internal static ImmutableList<GameAction> Searchable(
        ImmutableList<GameAction> playable,
        ImmutableList<GameAction> allowed
    ) =>
        [.. playable, .. allowed.Where(action => !playable.Contains(action))];

    /// <summary>
    /// Of the moves the search judged (<paramref name="deep"/>), those the bot's own decision allows; if none of them
    /// is, those allowed by their first look (<paramref name="now"/>): a deeper look spent its budget on the best few
    /// before reaching them, as a heavy to rescue (Playable.Rescuing) may leave only moves judged worse at first (the
    /// background run's arena, 2026-12-29, grand-legions-medium: "Sequence contains no elements").
    /// </summary>
    internal static ImmutableList<(GameAction Action, GameState After, double Worth)> Allowed(
        ImmutableList<(GameAction Action, GameState After, double Worth)> deep,
        ImmutableList<(GameAction Action, GameState After, double Worth)> now,
        ImmutableList<GameAction> allowed
    )
    {
        ImmutableList<(GameAction Action, GameState After, double Worth)> deepest =
            [.. deep.Where(worth => allowed.Contains(worth.Action))];
        return deepest.IsEmpty
            ? [.. now.Where(worth => allowed.Contains(worth.Action))]
            : deepest;
    }

    /// <summary>
    /// Each move worth the best the rest of the bot's turn could make of it, every way of going on looked at, none cut
    /// for looking poor alone, and each step planned for its own later decisions (<see cref="TurnPlans"/>), so that it
    /// thinks once before its turn, not again before each move (the user, 2026-12-18: "When it rolls the dice, both
    /// movements should be decided concurrently before moving the first piece"; 2026-12-30: "THERE IS NO USE CASE FOR
    /// OFF"): the moves
    /// worth most alone planned first, so that should the time run out, those left are the least promising, each worth
    /// what it is alone. Worth most alone are the moves that take, or save, or guard what is dear, as the bot's
    /// judgement counts every piece's safety, its own and the enemy's. A roll is worth what each way the dice could
    /// fall makes of the turn, planned to its end as well, weighed against the best sure move as a gamble
    /// (<see cref="Foresight.Weighed"/>): judged as it stood, before the moves the dice give, it counted none of them,
    /// and the bot almost never rolled (2026-12-19: at 61 positions of the fetched games, Tactician rolled at 26, this
    /// look at 4; its arena against Tactician, 83, won 18 of 200).
    /// </summary>
    private ImmutableList<(GameAction Action, GameState After, double Worth)> Planned(
        Search search,
        ImmutableList<(GameAction Action, GameState After, double Worth)> alone
    )
    {
        // the sure moves planned first, the bird in hand, so that a budget spent leaves the dice's falls judged as they
        // stand, never the moves to be had for certain (2026-12-30: the falls planned first, Tactician rolled rather
        // than take its Man to the back row)
        ImmutableList<(GameAction Action, GameState After, double Worth)> sure =
        [
            .. alone
                .Where(each => !search.IsRoll(each.After))
                .OrderByDescending(each => each.Worth)
                // once the time is up, worth what it is alone, not judged again (the live game e5a85184)
                .Select(each => (each.Action, each.After, search.IsSpent ? each.Worth : search.TurnEnd(each.After))),
        ];
        ImmutableList<(GameAction Action, GameState After, double Worth)> rolled =
            [.. alone.Where(each => search.IsRoll(each.After))];
        ImmutableList<ImmutableList<(double Chance, double Worth)>> outcomes =
            [.. rolled.Select(each => search.IsSpent ? [(1d, each.Worth)] : search.RolledTurnEnds(each.After))];
        double surest = sure.Select(each => each.Worth).DefaultIfEmpty(double.NegativeInfinity).Max();
        return
        [
            .. sure,
            .. rolled.Select((each, at) => (
                each.Action,
                each.After,
                Foresight.Weighed(outcomes[at], surest, this.Hand)
            )),
        ];
    }

    /// <summary>
    /// Of the actions worth the same looking ahead, those worth the most as they stand (<paramref name="now"/>): a
    /// gain taken now rather than put off, as a later one may never come (Proposed; strategy plan, step 5: Sage
    /// swapped no Pawns back to back while it could as well swap them a turn later, and so shuffled its Raja).
    /// </summary>
    private static ImmutableList<GameAction> Sooner(
        ImmutableList<GameAction> top,
        ImmutableList<(GameAction Action, GameState After, double Worth)> now
    )
    {
        ImmutableList<(GameAction Action, double Worth)> tied =
            [.. top.Select(action => (action, now.First(worth => worth.Action.Equals(action)).Worth))];
        double soonest = tied.Max(action => action.Worth);
        return [.. tied.Where(action => action.Worth >= soonest - Tolerance).Select(action => action.Action)];
    }

    /// <summary>One decision's search: what it has spent, and whether its last look stopped short anywhere.</summary>
    private sealed class Search(
        DecisionRequest request,
        IPositionValuing valuing,
        int budget,
        int width,
        Deadline deadline
    )
    {
        /// <summary>The actions not looked into: offers, proposals and votes, playing nothing on the board.</summary>
        private static readonly ImmutableHashSet<Type> NotPlay =
        [
            typeof(OfferAction), typeof(ProposeEndAction), typeof(VoteAwayAction), typeof(PassAwayAction),
            typeof(RejoinAction),
        ];

        private readonly DecisionRequest _request = request;
        private readonly IPositionValuing _valuing = valuing;
        private readonly int _budget = budget;
        private readonly int _width = width;
        private readonly Deadline _deadline = deadline;
        private int _spent;
        private int _planned;
        private int _forced;

        public Judgements? Remembered { get; init; }

        /// <summary>How many times over what its roll may leave the bot short of its surest play counts.</summary>
        public double Hand { get; init; }

        /// <summary>Where the bot's plans for its own later decisions in the turn are kept.</summary>
        public required TurnPlans Plans { get; init; }

        public bool IsSpent => this._spent >= this._budget || this._deadline.IsPast;

        /// <summary>Whether the last look stopped anywhere the game was not over.</summary>
        public bool IsCut { get; private set; }

        /// <summary>
        /// Each action worth what it leads to, looking <paramref name="depth"/> decisions ahead in all: exactly,
        /// if it is worth as much as the best before it; else no more than it is worth. Should the budget run out,
        /// only the actions looked at in full before it did, in order: the best of the last look first, so that
        /// any found better than it is better at the greater depth.
        /// </summary>
        public ImmutableList<(GameAction Action, GameState After, double Worth)> Root(
            ImmutableList<(GameAction Action, GameState After, double Worth)> ordered,
            int depth
        )
        {
            this.IsCut = false;
            double best = double.NegativeInfinity;
            ImmutableList<Looked>.Builder worths = ImmutableList.CreateBuilder<Looked>();
            foreach ((GameAction action, GameState after, _) in ordered)
            {
                int further = depth - 1;
                ImmutableList<(double Chance, double Worth)> outcomes = this.IsRoll(after)
                    ? this.Rolled(after, further)
                    : [(1d, this.Value(after, further, best - (2 * Tolerance), double.PositiveInfinity))];
                if (this.IsSpent)
                {
                    break;
                }

                best = outcomes.Count == 1
                    ? Math.Max(best, outcomes[0].Worth)
                    : best;
                worths.Add(new Looked(action, after, outcomes));
            }

            return
            [
                .. worths.Select(each => (
                    each.Action,
                    each.After,
                    each.Outcomes.Count == 1
                        ? each.Outcomes[0].Worth
                        : Foresight.Weighed(each.Outcomes, best, this.Hand)
                )),
            ];
        }

        /// <summary>An action at the root, where it leads, and what that may come to, each with its chance.</summary>
        private readonly record struct Looked(
            GameAction Action,
            GameState After,
            ImmutableList<(double Chance, double Worth)> Outcomes
        );

        /// <summary>
        /// Whether the turn is still the bot's to plan: its own move, the game going on (none waits on a game over),
        /// no dice awaited, and both time and a budget of its own left, as many positions as the search's (2026-12-30:
        /// "cap BOTH the budget of positions AND the time"; counted against the search's own, it planned too little to
        /// see a Man promote).
        /// </summary>
        private bool IsPlanning(GameState state) =>
            state.AwaitedDice is null
            && state.DecidingSeat.Equals(this._request.Seat)
            && this._planned++ < this._budget
            && !this._deadline.IsPast;

        /// <summary>
        /// Whether the action that led to the state was the bot's roll: a gamble, weighed against the best it could
        /// do for certain (<see cref="Foresight.Weighed"/>).
        /// </summary>
        public bool IsRoll(GameState state) =>
            state.AwaitedDice is not null && state.DecidingSeat.Equals(this._request.Seat);

        /// <summary>What each way the bot's dice could fall is worth, looking <paramref name="depth"/> ahead.</summary>
        private ImmutableList<(double Chance, double Worth)> Rolled(GameState state, int depth) =>
        [
            .. Foresight.Outcomes(state.AwaitedDice!).Select(outcome => (
                outcome.Chance,
                this.Value(
                    this.Apply(state, new DiceAction(this._request.Seat, outcome.Values)),
                    depth,
                    double.NegativeInfinity,
                    double.PositiveInfinity
                )
            )),
        ];

        /// <summary>
        /// What each way the bot's dice could fall makes of its turn, planned to its end (<see cref="TurnEnd"/>, which
        /// plans no further once the time is up), with how likely it is.
        /// </summary>
        public ImmutableList<(double Chance, double Worth)> RolledTurnEnds(GameState state) =>
        [
            .. Foresight.Outcomes(state.AwaitedDice!).Select(outcome => (
                outcome.Chance,
                this.TurnEnd(this.Apply(state, new DiceAction(this._request.Seat, outcome.Values)))
            )),
        ];

        public GameState Apply(GameState state, GameAction action)
        {
            this._spent++;
            return this._request.Rules.ApplyLegal(state, action).State;
        }

        /// <summary>What the state is worth to the bot, as it stands.</summary>
        public double Judge(GameState state) => this.JudgeFor(this._request, state);

        /// <summary>
        /// What the state is worth to the bot where its turn ends, played as well as it can be (<see
        /// cref="Tactics.Planned"/>): the best of every way it could go on, or of the state as it stands, as
        /// Sage's look counts it (<see cref="Foresight"/>), while it decides; past that, or once
        /// the time is up, or where it waits on dice, as it stands (<see cref="Leaf"/>).
        /// </summary>
        public double TurnEnd(GameState state) => this.TurnEnd(state, MostForced);

        /// <summary>
        /// As <see cref="TurnEnd(GameState)"/>, planning at most <paramref name="stepsLeft"/> more of the bot's own
        /// decisions: a turn whose seat may decide again and again (a chain of captures, say) is judged as it stands
        /// past that, never followed until the stack overflows, which no catch survives (2026-12-30: with every turn
        /// planned, the bots' tests overflowed the stack).
        /// </summary>
        private double TurnEnd(GameState state, int stepsLeft)
        {
            if (stepsLeft == 0 || !this.IsPlanning(state))
            {
                return this.Leaf(state);
            }

            DecisionRequest deciding = this._request with
            {
                State = state,
                LegalActions = this._request.Rules.LegalActions(state),
            };
            ImmutableList<(GameAction Action, double Worth)> next =
            [
                .. Playable.Of(deciding)
                    .Where(IsPlay)
                    .TakeWhile(_ => !this._deadline.IsPast) // each judged, at the least: none once the time is up
                    .Select(action => (action, this.TurnEnd(this.Apply(state, action), stepsLeft - 1))),
            ];
            double standing = this.Judge(state);
            // the best, should it beat standing as it is; else none planned, and decided afresh once there
            GameAction? planned = next
                .Where(step => step.Worth >= standing)
                .OrderByDescending(step => step.Worth)
                .Select(step => step.Action)
                .FirstOrDefault();
            this.Plans.Plan(state, planned, 1);

            return next.Select(step => step.Worth).Append(standing).Max();
        }

        /// <summary>What the state is worth to the seat deciding <paramref name="deciding"/>, as it stands.</summary>
        private double JudgeFor(DecisionRequest deciding, GameState state)
        {
            this._spent++;
            return this.Remembered is { } remembered
                ? remembered.Of(deciding, state, () => this._valuing.ValueOf(deciding, state))
                : this._valuing.ValueOf(deciding, state);
        }

        /// <summary>
        /// What the state is worth to the bot, looking <paramref name="depth"/> decisions ahead: its value, once
        /// the game is over, or the look ends, or the budget is spent; the average over the dice, if it waits on
        /// them; else what the seat deciding would make of it.
        /// </summary>
        private double Value(GameState state, int depth, double alpha, double beta)
        {
            if (state.Outcome is not null || this.IsSpent)
            {
                return this.Judge(state);
            }

            if (depth == 0)
            {
                this.IsCut = true;
                return this.Leaf(state);
            }

            SeatId seat = state.DecidingSeat.GetValueOrDefault(); // a game not over waits on someone
            return state.AwaitedDice is { } dice
                ? Foresight.Outcomes(dice).Sum(outcome =>
                    outcome.Chance * this.Value(
                        this.Apply(state, new DiceAction(seat, outcome.Values)),
                        depth,
                        double.NegativeInfinity,
                        double.PositiveInfinity
                    )
                )
                : this.Decided(state, seat, depth, alpha, beta);
        }

        /// <summary>
        /// What the state is worth to the bot where the look ends: judged past any steps its seats can only take
        /// (passing at the end of a turn, say), up to <see cref="MostForced"/> in all, so that a piece moved with
        /// nothing left to move it again is not counted about to strike (the user's report 970541ce, 2026-12-05:
        /// Tactician, Green, looked ahead to Red's Rook taking the user's Minister with the last move of Red's turn,
        /// and counted it free to take again, though the user moved next; so it gave its Dragon Horse away to block the
        /// Rook, which the user would have taken back).
        /// </summary>
        private double Leaf(GameState state)
        {
            GameState at = state;
            for (int steps = this._forced; steps < MostForced && at.Outcome is null && at.AwaitedDice is null; steps++)
            {
                ImmutableList<GameAction> legal = this._request.Rules.LegalActions(at);
                if (legal.Count != 1)
                {
                    break;
                }

                at = this.Apply(at, legal[0]);
            }

            return this.Judge(at);
        }

        /// <summary>
        /// What <paramref name="seat"/> would make of the state: the best for the bot, if the bot's own; the
        /// worst, if an enemy's; and as an ally would choose for itself, one step ahead, if an ally's. Where it
        /// can do nothing, the state's value; where it can do only one thing, what that leads to, the look none the
        /// shorter for it (passing at the end of a turn, say), up to <see cref="MostForced"/> such in a line.
        /// </summary>
        private double Decided(GameState state, SeatId seat, int depth, double alpha, double beta)
        {
            DecisionRequest deciding = this._request with
            {
                State = state,
                Seat = seat,
                LegalActions = this._request.Rules.LegalActions(state),
            };
            ImmutableList<GameState> next =
                [.. Playable.Of(deciding).Where(IsPlay).Select(action => this.Apply(state, action))];
            if (next.IsEmpty)
            {
                return this.Judge(state);
            }

            if (next.Count == 1 && this._forced < MostForced)
            {
                this._forced++;
                double forced = this.Value(next[0], depth, alpha, beta);
                this._forced--;
                return forced;
            }

            if (seat != this._request.Seat && state.Teams.AreAllied(seat, this._request.Seat))
            {
                GameState chosen = next.MaxBy(after => this.JudgeFor(deciding, after))!;
                return this.Value(chosen, depth - 1, alpha, beta);
            }

            bool isBots = seat == this._request.Seat;
            ImmutableList<(GameState After, double Worth)> judged =
            [
                .. next
                    .Select(after => (After: after, Worth: this.Leaf(after)))
                    .OrderBy(step => isBots ? -step.Worth : step.Worth),
            ];
            return depth == 1
                ? this.Cut(judged)
                : this.Extreme(judged, depth, alpha, beta, isBots);
        }

        /// <summary>The first of the steps, the most extreme; the look stopping short there, if play goes on.</summary>
        private double Cut(ImmutableList<(GameState After, double Worth)> judged)
        {
            this.IsCut |= judged.Any(step => step.After.Outcome is null);
            return judged[0].Worth;
        }

        /// <summary>
        /// The best of the most promising steps for the bot (<paramref name="isBots"/>), or the worst for an enemy,
        /// each looked at further, but no further once one shows the line worse than one the bot has already.
        /// </summary>
        private double Extreme(
            ImmutableList<(GameState After, double Worth)> judged,
            int depth,
            double alpha,
            double beta,
            bool isBots
        )
        {
            double extreme = isBots
                ? double.NegativeInfinity
                : double.PositiveInfinity;
            foreach ((GameState after, _) in judged.Take(this._width))
            {
                double worth = this.Value(after, depth - 1, alpha, beta);
                extreme = isBots
                    ? Math.Max(extreme, worth)
                    : Math.Min(extreme, worth);
                alpha = isBots
                    ? Math.Max(alpha, worth)
                    : alpha;
                beta = isBots
                    ? beta
                    : Math.Min(beta, worth);
                if (alpha >= beta)
                {
                    break;
                }
            }

            return extreme;
        }

        /// <summary>Whether an action is play on the board, not an offer, a proposal or a vote.</summary>
        private static bool IsPlay(GameAction action) => !NotPlay.Contains(action.GetType());
    }
}
