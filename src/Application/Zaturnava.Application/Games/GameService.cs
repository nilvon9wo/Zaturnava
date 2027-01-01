using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Net.NowhereAtAll.Zaturnava.Application.Bots;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Ports;
using Net.NowhereAtAll.Zaturnava.Application.Rulesets;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// The use cases every host and client goes through. Each request replays the game from its stored
/// actions, applies what was asked, lets any bot seats that are next play (up to
/// <see cref="GameServiceSettings.MaximumBotSteps"/>), then stores the result. Bots left to play
/// take their turns one <see cref="Advance"/> at a time, as do decisions whose time has run out.
/// </summary>
public sealed class GameService(
    IRulesetLocating rulesets,
    IBotLocating bots,
    IScenarioLocating scenarios,
    IGamePersisting store,
    IGameNotifying notifier,
    IDiceRolling dice,
    DecisionClock clock,
    GameServiceSettings settings,
    IPlayerPersisting players,
    GameGate gate,
    OutsideBotLobby lobby
)
{
    private readonly IRulesetLocating _rulesets = rulesets;
    private readonly IBotLocating _bots = bots;
    private readonly IScenarioLocating _scenarios = scenarios;
    private readonly IGamePersisting _store = store;
    private readonly IGameNotifying _notifier = notifier;
    private readonly IDiceRolling _dice = dice;
    private readonly DecisionClock _clock = clock;
    private readonly GameServiceSettings _settings = settings;
    private readonly IPlayerPersisting _players = players;
    private readonly GameGate _gate = gate;
    private readonly OutsideBotLobby _lobby = lobby;

    public ImmutableList<IRulesApplying> Rulesets => this._rulesets.All;

    /// <summary>
    /// The ruleset <paramref name="rulesetId"/> names, as played on a board of <paramref name="board"/>'s size, as a
    /// game there is dealt: what it recommends there, so that a page shows what the game will use.
    /// </summary>
    /// <exception cref="UnknownRulesetException">There is no such ruleset.</exception>
    /// <exception cref="InvalidGameSetupException">It is not played on a board of that size.</exception>
    public IRulesApplying SizedRuleset([Required] string rulesetId, [Required] BoardSize board)
    {
        IRulesApplying offered = this._rulesets.Find(rulesetId);
        return offered.Sized(Sizable(offered, board))!;
    }

    /// <summary>Every bot, each with the rulesets it knows how to play, and so is offered for (D1).</summary>
    public ImmutableList<BotProfile> Bots =>
    [
        .. this._bots.Bots.Select(bot => bot with
        {
            Rulesets = [.. this.Rulesets.Where(rules => this._bots.Knows(bot.Id, rules)).Select(rules => rules.Id)],
        }),
    ];

    public ImmutableList<Scenario> Scenarios => this._scenarios.All;

    /// <exception cref="UnknownRulesetException">There is no such ruleset.</exception>
    /// <exception cref="InvalidGameSetupException">The plan does not give every seat exactly one plan.</exception>
    /// <exception cref="UnknownBotException">A plan names no known bot.</exception>
    public Task<GameId> Create(
        [Required] string rulesetId,
        [Required] ImmutableList<SeatPlan> seats,
        CancellationToken cancellationToken
    ) =>
        this.Create(rulesetId, seats, null, cancellationToken);

    /// <summary>A new game: from the scenario <paramref name="scenarioId"/> names, if any.</summary>
    /// <exception cref="UnknownRulesetException">There is no such ruleset.</exception>
    /// <exception cref="UnknownScenarioException">There is no such scenario.</exception>
    /// <exception cref="InvalidScenarioException">
    /// The scenario is for another ruleset, or names what the ruleset lacks.
    /// </exception>
    /// <exception cref="InvalidGameSetupException">The plan does not give every seat exactly one plan.</exception>
    /// <exception cref="UnknownBotException">A plan names no known bot.</exception>
    public Task<GameId> Create(
        [Required] string rulesetId,
        [Required] ImmutableList<SeatPlan> seats,
        string? scenarioId,
        CancellationToken cancellationToken
    ) =>
        this.Create(rulesetId, seats, scenarioId, Dealing.Anew, cancellationToken);

    /// <summary>
    /// A new game: from the scenario <paramref name="scenarioId"/> names, if any; else, if its ruleset deals its
    /// armies, dealt as <paramref name="dealing"/> asks.
    /// </summary>
    /// <exception cref="UnknownRulesetException">There is no such ruleset.</exception>
    /// <exception cref="UnknownScenarioException">There is no such scenario.</exception>
    /// <exception cref="InvalidScenarioException">
    /// The scenario is for another ruleset, or names what the ruleset lacks.
    /// </exception>
    /// <exception cref="InvalidGameSetupException">The plan does not give every seat exactly one plan.</exception>
    /// <exception cref="UnknownBotException">A plan names no known bot.</exception>
    public async Task<GameId> Create(
        [Required] string rulesetId,
        [Required] ImmutableList<SeatPlan> seats,
        string? scenarioId,
        [Required] Dealing dealing,
        CancellationToken cancellationToken
    )
    {
        IRulesApplying offered = this._rulesets.Find(rulesetId);
        bool areDiceOff = dealing.AreDiceOff && offered.HasDice;
        GameChoices choices = new(
            areDiceOff,
            offered.IdleRounds is null ? null : IdleRoundsOf(dealing),
            areDiceOff ? this.OpenerOf(dealing, seats.Count) : null,
            dealing.IsLostWithoutLeaders,
            IdleSecondsOf(dealing),
            offered.StartRows is null ? null : StartRowsOf(dealing),
            offered.HasFaceOff ? FaceOffPauseOf(dealing) : null,
            BotSecondsOf(dealing)
        );
        ImmutableList<ActionDescriptor> start = (scenarioId, offered.IsDealt) switch
        {
            ({ } scenario, _) => [ScenarioStart.Describe(this.ScenarioFor(offered, scenario))],
            (null, true) => await this.DealFor(
                offered,
                dealing with
                {
                    Drafting = offered.IsDraftable ? Checked(dealing.Drafting, seats.Count) : null,
                    Board = dealing.Board is { } board ? Sizable(offered, board) : null,
                    PromotesAtSide = dealing.PromotesAtSide && offered.MayPromoteAtSide,
                    Budget = dealing.Budget is < 1
                        ? throw new InvalidGameSetupException("An army's budget is at least 1.")
                        : HeldToLimit(dealing.Budget, dealing.Board is { } sized ? offered.Sized(sized)! : offered),
                    Terrain = dealing.Terrain is { } terrain
                        ? terrain with { Mask = terrain.Mask & ChoosableOf(offered) }
                        : null,
                },
                choices,
                dealing.AreAlike ? [] : this.FamiliesOf(seats),
                cancellationToken
            ),
            _ => ScenarioStart.SetUp(choices) is { } setUp ? [setUp] : [],
        };
        IRulesApplying rules = ScenarioStart.RulesOf(start, offered);
        GameState initial = start
            .Where((_, index) => ScenarioStart.IsReplayed(start, index))
            .Aggregate(
                ScenarioStart.StateOf(start, rules),
                (state, action) => rules.Apply(state, rules.Parse(action)).State
            );
        ImmutableList<SeatController> controllers = await this.ControllersFor(initial, rules, seats, cancellationToken);
        GameRecord created = new(GameId.New(), rules.Id, Held(controllers, initial), start, 0);
        Played played = await this.PlayBots(rules, created, new Played(initial, start), cancellationToken);
        DateTimeOffset now = this._clock.Now;
        GameRecord record = Summarized(
            created with { Actions = played.Actions, Created = now, LastChanged = now },
            played.State
        );
        // saved with the game as it stands, told from its start: a game just made has only its deal and the bots'
        // first moves to tell
        await this._store.Add(WithSaved(GameSnapshot.Of(record, offered)), cancellationToken);
        this.Invite(record);
        return record.Id;
    }

    /// <summary>
    /// How a game begins dealt: as the game <see cref="Dealing.ArmiesOf"/> names began, if it was dealt, so that it is
    /// dealt by the same seed, the same armies again (played again, of the same ruleset), its draft too, if its armies
    /// were drafted, so that they stand as they were drafted; else anew, its armies alike or drafted as asked. Dealt in
    /// its turn on the host, as a bot thinks (<see cref="GameGate.Think"/>): dealing a large board's armies takes
    /// seconds of a processor.
    /// </summary>
    private async Task<ImmutableList<ActionDescriptor>> DealFor(
        IRulesApplying offered,
        Dealing dealing,
        GameChoices choices,
        ImmutableList<string?> families,
        CancellationToken cancellationToken
    )
    {
        using IDisposable turn = await this._gate.Think();
        GameRecord? previous = dealing.ArmiesOf is { } id ? await this._store.Find(id, cancellationToken) : null;
        return previous is { Actions: [{ Kind: ScenarioStart.DealKind } first, ..] }
            ?
            [
                Kept(ScenarioStart.Chosen(first, choices), offered),
                .. DraftOf(previous.Actions, ScenarioStart.RulesOf(previous.Actions, offered)),
            ]
            :
            [
                Kept(
                    ScenarioStart.Dealt(
                        this._dice,
                        dealing.AreAlike,
                        dealing.Drafting,
                        dealing.Board,
                        dealing.PromotesAtSide,
                        dealing.Budget,
                        choices,
                        dealing.Terrain,
                        families,
                        this.ReservesFor(offered, dealing)
                    ),
                    offered
                ),
            ];
    }

    /// <summary>
    /// What each seat's army keeps back of what its pieces leave, as <see cref="Dealing.Surplus"/> says, the starting
    /// points recommended the ruleset's at its size (<see cref="IRulesApplying.RecommendedStartingPoints"/>); every
    /// seat the first's, if the armies are alike; none, if the ruleset has no budget.
    /// </summary>
    private ImmutableList<int>? ReservesFor(IRulesApplying offered, Dealing dealing)
    {
        IRulesApplying sized = dealing.Board is { } board ? offered.Sized(board)! : offered; // a board refused before
        if (sized.DraftBudget is null)
        {
            return null;
        }

        int seats = sized.CreateInitialState().Seats.Count;
        ImmutableList<int> reserves = ScenarioStart.ReservesOf(
            this._dice,
            dealing.Surplus,
            sized.RecommendedStartingPoints.GetValueOrDefault(),
            seats
        );
        return dealing.AreAlike ? [.. reserves.Select(_ => reserves[0])] : reserves;
    }

    /// <summary>
    /// Each seat's family of pieces, by seat: its bot's, if one is seated that plays one family's pieces
    /// (<see cref="BotProfile.Family"/>), its army dealt of them; else none. None at all where the armies are alike
    /// (the caller's to see), which no bot's family overrides (the user's word of 2026-11-20).
    /// </summary>
    private ImmutableList<string?> FamiliesOf(ImmutableList<SeatPlan> seats) =>
    [
        .. seats.Select(plan => plan.BotId is { } bot
            ? this._bots.Bots.FirstOrDefault(profile => profile.Id == bot)?.Family
            : null
        ),
    ];

    /// <summary>The deal, keeping what it dealt, by <paramref name="offered"/> at the size it sets.</summary>
    private static ActionDescriptor Kept(ActionDescriptor deal, IRulesApplying offered) =>
        ScenarioStart.Kept(deal, ScenarioStart.RulesOf([deal], offered));

    /// <summary>
    /// Keeps, once, in every game dealt before games kept their deals, what its seed deals it now, so that it replays
    /// so however dealing changes after (the user's word of 2026-11-20); a game of a ruleset no longer offered, or one
    /// its rules no longer replay, is left as it is. How many it kept.
    /// </summary>
    public async Task<int> KeepDeals(CancellationToken cancellationToken)
    {
        ImmutableDictionary<string, IRulesApplying> offered = this.Rulesets.ToImmutableDictionary(rules => rules.Id);
        int kept = 0;
        foreach (GameRecord record in await this._store.UnkeptDeals(cancellationToken))
        {
            if (offered.TryGetValue(record.RulesetId, out IRulesApplying? rules)
                && Replayable(record, rules) is not null)
            {
                await this._store.KeepDeal(record.Id, Kept(record.Actions[0], rules), cancellationToken);
                kept++;
            }
        }

        return kept;
    }

    /// <summary>
    /// The seat that opens a game without dice: the one its creator chose, if any; else one drawn at random, so that
    /// the first seat has no advantage of its own (the user's request of 2026-11-19).
    /// </summary>
    /// <exception cref="InvalidGameSetupException">The creator chose no seat of the game.</exception>
    private int OpenerOf(Dealing dealing, int seats) =>
        dealing.Opener switch
        {
            { } seat when seat < 0 || seat >= seats =>
                throw new InvalidGameSetupException($"The game has no seat {seat} to open it."),
            { } seat => seat,
            null => (this._dice.Roll(new DiceRequest(1, seats))[0] - 1) % seats,
        };

    /// <summary>The bits of a game's terrain its creator may choose in <paramref name="rules"/>.</summary>
    private static int ChoosableOf(IRulesApplying rules) =>
        rules.TerrainAxes.Aggregate(0, (all, axis) => all | axis.Mask);

    /// <summary>The idle rounds the creator set, if any: at least 1.</summary>
    /// <exception cref="InvalidGameSetupException">They are fewer.</exception>
    private static int? IdleRoundsOf(Dealing dealing) =>
        dealing.IdleRounds is < 1
            ? throw new InvalidGameSetupException("A game ends after at least 1 idle round.")
            : dealing.IdleRounds;

    /// <summary>The fewest seconds a game's creator may let a player be idle before their turn passes.</summary>
    public const int LeastIdleSeconds = 10;

    /// <summary>The most seconds a game's creator may let a player be idle before their turn passes: a day.</summary>
    public const int MostIdleSeconds = 24 * 60 * 60;

    /// <summary>
    /// The seconds the creator let each player be idle before their turn passes, if any: from
    /// <see cref="LeastIdleSeconds"/> to <see cref="MostIdleSeconds"/>.
    /// </summary>
    /// <exception cref="InvalidGameSetupException">They are fewer or more.</exception>
    private static int? IdleSecondsOf(Dealing dealing) =>
        dealing.IdleSeconds is < LeastIdleSeconds or > MostIdleSeconds
            ? throw new InvalidGameSetupException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A player may be idle from {LeastIdleSeconds} to {MostIdleSeconds} seconds."
                )
            )
            : dealing.IdleSeconds;

    /// <summary>The fewest seconds a game's creator may give a bot for each decision (Proposed).</summary>
    public const int LeastBotSeconds = 1;

    /// <summary>
    /// The most seconds a game's creator may give a bot for each decision: a minute (the user, 2026-12-30: "some
    /// reasonable maximum, maybe 1 minutes, so nobody sets that to something crazy like 3 days").
    /// </summary>
    public const int MostBotSeconds = 60;

    /// <summary>
    /// The seconds the creator gave each bot for a decision, if any: from <see cref="LeastBotSeconds"/> to
    /// <see cref="MostBotSeconds"/>.
    /// </summary>
    /// <exception cref="InvalidGameSetupException">They are fewer or more.</exception>
    private static int? BotSecondsOf(Dealing dealing) =>
        dealing.BotSeconds is < LeastBotSeconds or > MostBotSeconds
            ? throw new InvalidGameSetupException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A bot may be given from {LeastBotSeconds} to {MostBotSeconds} seconds a decision."
                )
            )
            : dealing.BotSeconds;

    /// <summary>The fewest of an army's rows a game's creator may make its start rows.</summary>
    public const int LeastStartRows = 1;

    /// <summary>The most of an army's rows a game's creator may make its start rows (Proposed).</summary>
    public const int MostStartRows = 6;

    /// <summary>
    /// How many of each army's rows the creator made its start rows, if they did: from <see cref="LeastStartRows"/> to
    /// <see cref="MostStartRows"/>.
    /// </summary>
    /// <exception cref="InvalidGameSetupException">They are fewer or more.</exception>
    private static int? StartRowsOf(Dealing dealing) =>
        dealing.StartRows is < LeastStartRows or > MostStartRows
            ? throw new InvalidGameSetupException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"An army's start rows are from {LeastStartRows} to {MostStartRows} of its rows."
                )
            )
            : dealing.StartRows;

    /// <summary>The fewest seconds a game may pause for a face-off (Proposed).</summary>
    public const int LeastFaceOffPause = 5;

    /// <summary>The most seconds a game may pause for a face-off (Proposed): two minutes.</summary>
    public const int MostFaceOffPause = 120;

    /// <summary>
    /// How many seconds the creator made the game pause for a face-off, if they did: from
    /// <see cref="LeastFaceOffPause"/> to <see cref="MostFaceOffPause"/>.
    /// </summary>
    /// <exception cref="InvalidGameSetupException">They are fewer or more.</exception>
    private static int? FaceOffPauseOf(Dealing dealing) =>
        dealing.FaceOffPause is < LeastFaceOffPause or > MostFaceOffPause
            ? throw new InvalidGameSetupException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A face-off pause is from {LeastFaceOffPause} to {MostFaceOffPause} seconds."
                )
            )
            : dealing.FaceOffPause;

    /// <summary>The board's size, if the ruleset may be played on it.</summary>
    /// <exception cref="InvalidGameSetupException">It may not.</exception>
    private static BoardSize Sizable(IRulesApplying rules, BoardSize board) =>
        rules.Sized(board) is not null
            ? board
            : throw new InvalidGameSetupException(
                $"{rules.Name} is not played on a board of {board.Width} × {board.Height} with kingdoms of "
                    + $"{board.KingdomWidth} × {board.KingdomDepth}."
            );

    /// <summary>
    /// The budget set for the armies dealt, held to the most a drafted army may have (<see
    /// cref="IRulesApplying.DraftBudgetLimit"/>), so that no game gives away points it cannot spend (the user's report
    /// of 2026-11-30: a budget of 99999 was taken); as set, if <paramref name="rules"/> set no limit.
    /// </summary>
    private static int? HeldToLimit(int? budget, IRulesApplying rules) =>
        budget is { } set && rules.DraftBudgetLimit is { } limit ? Math.Min(set, limit) : budget;

    /// <summary>The draft as set, if its budget is something to spend and its drafter, if any, a seat.</summary>
    /// <exception cref="InvalidGameSetupException">It is not.</exception>
    private static DraftSettings? Checked(DraftSettings? drafting, int seats) =>
        drafting switch
        {
            { Budget: < 1 } => throw new InvalidGameSetupException("A draft's budget is at least 1."),
            { Drafter: { } drafter } when drafter.Value < 0 || drafter.Value >= seats =>
                throw new InvalidGameSetupException($"The game has no seat {drafter.Value} to draft."),
            _ => drafting,
        };

    /// <summary>
    /// The actions that drafted the armies of a game that began with <paramref name="actions"/>, as many as it took
    /// before play began (as many as it keeps, if it keeps its armies as drafted); none, if they were not drafted.
    /// </summary>
    private static ImmutableList<ActionDescriptor> DraftOf(
        ImmutableList<ActionDescriptor> actions,
        IRulesApplying rules
    )
    {
        if (ScenarioStart.KeptDraftActionsOf(actions) is > 0 and var kept)
        {
            return actions.GetRange(1, kept);
        }

        GameState state = ScenarioStart.StateOf(actions, rules);
        int drafted = 1;
        while (drafted < actions.Count && state.Draft is not null)
        {
            state = rules.Apply(state, rules.Parse(actions[drafted])).State;
            drafted++;
        }

        return actions.GetRange(1, drafted - 1);
    }

    /// <summary>
    /// The page of games <paramref name="query"/> asks for, of the rulesets still offered (of its game and ruleset, if
    /// it names them; previews or not, if it asks), as stored: none is replayed, however many there are.
    /// </summary>
    public Task<GamePage> Page([Required] GameQuery query, CancellationToken cancellationToken) =>
        this._store.Page(query.Bounded(), this.RulesetsAsked(query), cancellationToken);

    /// <summary>
    /// Every game <paramref name="query"/> asks for, as <see cref="Page"/> lists them but on no page: for filtering
    /// further, by what the store does not know.
    /// </summary>
    public async Task<ImmutableList<GameListing>> All([Required] GameQuery query, CancellationToken cancellationToken)
    {
        GameQuery unpaged = query with { Page = 1, PageSize = int.MaxValue };
        GamePage page = await this._store.Page(unpaged, this.RulesetsAsked(query), cancellationToken);
        return page.Games;
    }

    /// <summary>The rulesets still offered that <paramref name="query"/> asks for.</summary>
    private ImmutableHashSet<string> RulesetsAsked(GameQuery query) =>
    [
        .. this.Rulesets
            .Where(rules => query.GameId is null || rules.GameId == query.GameId)
            .Where(rules => query.RulesetId is null || rules.Id == query.RulesetId)
            .Where(rules => query.IsPreview is not { } preview || rules.IsPreview == preview)
            .Select(rules => rules.Id),
    ];

    /// <summary>
    /// Works out, once, whether each game saved before that was kept is over, and who decides next, by replaying it; a
    /// game of a ruleset no longer offered, or one its rules no longer replay, can no longer be played, so counts as
    /// over.
    /// </summary>
    public async Task Summarize(CancellationToken cancellationToken)
    {
        ImmutableDictionary<string, IRulesApplying> offered = this.Rulesets.ToImmutableDictionary(rules => rules.Id);
        foreach (GameRecord record in await this._store.Unsummarized(cancellationToken))
        {
            GameSnapshot? snapshot = offered.TryGetValue(record.RulesetId, out IRulesApplying? rules)
                ? Replayable(record, rules)
                : null;
            bool isOver = snapshot is null || snapshot.State.Outcome is not null;
            SeatId? deciding = isOver ? null : snapshot!.State.DecidingSeat;
            await this._store.MarkSummarized(record.Id, isOver, deciding, cancellationToken);
        }
    }

    /// <summary>
    /// Lets go of every game started from a scenario, on a server offering scenarios (a development server), so that
    /// trying them out leaves nothing behind (the user's request of 2026-11-19); how many there were.
    /// </summary>
    /// <exception cref="ScenariosNotOfferedException">The server offers no scenarios.</exception>
    public async Task<int> RemoveScenarioGames(CancellationToken cancellationToken)
    {
        ImmutableList<GameId> games = this._scenarios.All.IsEmpty
            ? throw new ScenariosNotOfferedException()
            : [.. (await this.All(new GameQuery(IsScenario: true), cancellationToken)).Select(game => game.Id)];
        await this._store.Remove(games, cancellationToken);
        return games.Count;
    }

    /// <summary>
    /// Lets go of the games abandoned, not over and with nothing done: with a person at a seat who never signed in, or
    /// of bots alone (<see cref="IsBotsAlone"/>), for <see cref="GameServiceSettings.GuestGamesKept"/>; or waiting for
    /// a signed-in player to decide, for <see cref="GameServiceSettings.AwaitedGamesKept"/>, who has not signed in for
    /// as long. How many there were.
    /// </summary>
    public async Task<int> PurgeAbandoned(CancellationToken cancellationToken)
    {
        DateTimeOffset awaitedSince = this._clock.Now - this._settings.AwaitedGamesKept;
        ImmutableList<GameRecord> guests =
            await this._store.Idle(this._clock.Now - this._settings.GuestGamesKept, cancellationToken);
        ImmutableDictionary<string, IRulesApplying> offered = this.Rulesets.ToImmutableDictionary(rules => rules.Id);
        ImmutableDictionary<GameId, PlayerId> awaited = (await this._store.Idle(awaitedSince, cancellationToken))
            .Select(game => (game.Id, Player: AwaitedPlayer(game, offered.GetValueOrDefault(game.RulesetId))))
            .Where(entry => entry.Player is not null)
            .ToImmutableDictionary(entry => entry.Id, entry => entry.Player!.Value);
        ImmutableDictionary<PlayerId, DateTimeOffset> signedIn =
            await this._players.LastSignedIn([.. awaited.Values.Distinct()], cancellationToken);
        ImmutableList<GameId> abandoned =
        [
            .. guests.Where(game => game.Controllers.Any(controller => controller.IsGuest) || IsBotsAlone(game))
                .Select(game => game.Id)
                .Concat(
                    awaited
                        .Where(entry =>
                            signedIn.TryGetValue(entry.Value, out DateTimeOffset last) && last < awaitedSince
                        )
                        .Select(entry => entry.Key)
                )
                .Distinct(),
        ];
        await this._store.Remove(abandoned, cancellationToken);
        return abandoned.Count;
    }

    /// <summary>
    /// The games waiting for <paramref name="player"/> to decide, at a seat they play themselves, not by an AI, the one
    /// that changed earliest first, so that they may be reminded of them (Stated): each as last saved, of a ruleset
    /// still offered.
    /// </summary>
    public async Task<ImmutableList<AwaitedGame>> Awaiting(PlayerId player, CancellationToken cancellationToken)
    {
        ImmutableList<GameRecord> claimed = await this._store.ClaimedBy(player, cancellationToken);
        ImmutableDictionary<string, IRulesApplying> offered = this.Rulesets.ToImmutableDictionary(rules => rules.Id);
        return
        [
            .. claimed
                .OrderBy(record => record.LastChanged)
                .ThenBy(record => record.Id.Value, StringComparer.Ordinal)
                .Select(record => AwaitedBy(record, offered.GetValueOrDefault(record.RulesetId), player))
                .OfType<AwaitedGame>(),
        ];
    }

    /// <summary>The game, if it waits for <paramref name="player"/> to decide, as last saved.</summary>
    private static AwaitedGame? AwaitedBy(GameRecord record, IRulesApplying? rules, PlayerId player) =>
        Awaited(record, rules) is { } awaited && !awaited.Human.IsAi && player.Equals(awaited.Human.Claimant)
            ? new AwaitedGame(record, awaited.Seat)
            : null;

    /// <summary>The signed-in player the game waits for to decide, as last saved, if still offered.</summary>
    private static PlayerId? AwaitedPlayer(GameRecord record, IRulesApplying? rules) =>
        Awaited(record, rules)?.Human.Claimant;

    /// <summary>
    /// The person's seat the game waits for to decide, if its ruleset is still offered: as last saved, never replayed
    /// (the user, 2026-12-23: "The server should not have to play/replay games just to list them"; report 989d89de,
    /// the lobby frozen replaying a dozen games at each look); replayed only for a game saved before who decides was
    /// kept and not yet summarized (<see cref="Summarize"/>).
    /// </summary>
    private static (SeatId Seat, HumanSeat Human)? Awaited(GameRecord record, IRulesApplying? rules) =>
        rules is not null
        && (record.IsOver is null ? Replayable(record, rules)?.State.DecidingSeat : record.Deciding) is { } seat
        && record.Controllers[seat.Value] is HumanSeat human
            ? (seat, human)
            : null;

    /// <summary>
    /// The games over on the page of them <paramref name="query"/> asks for, as <see cref="Page"/> lists them, each
    /// read as saved (<see cref="ReadOf"/>): one its rules no longer replay is left out, so a page may hold fewer than
    /// its size. Only a page: every finished game read at once was more than one answer could carry (2026-12-17, 365
    /// games).
    /// </summary>
    public async Task<ImmutableList<GameSnapshot>> Finished(
        [Required] GameQuery query,
        CancellationToken cancellationToken
    )
    {
        GamePage page = await this.Page(query with { IsOver = true }, cancellationToken);
        ImmutableList<GameSnapshot> finished = [];
        foreach (GameListing listing in page.Games)
        {
            finished = await this._store.Find(listing.Id, cancellationToken) is { } record
                && await this.ReadOf(record, cancellationToken) is { State.Outcome: not null } over
                    ? finished.Add(over)
                    : finished;
        }

        return finished;
    }

    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="GameUnreplayableException">Its rules no longer replay it.</exception>
    public async Task<GameSnapshot> Get(GameId id, CancellationToken cancellationToken)
    {
        GameRecord record = await this.Load(id, cancellationToken);
        GameSnapshot snapshot = await this.ReadOf(record, cancellationToken) ?? throw new GameUnreplayableException(id);
        return this.Timed(snapshot);
    }

    /// <summary>
    /// Decides for the deciding seat what its timer decides once its time has run out; otherwise lets
    /// the bot whose turn it is make one decision (rolling the dice it asks for). Either only if the
    /// game is still at <paramref name="version"/>; otherwise, or when neither is due, leaves it as it
    /// is. Clients call it to let bots play at a pace people can follow, and once a timer they show
    /// has run out; the version keeps two watchers from moving one bot twice. Nothing, while the game is paused for a
    /// face-off (<see cref="GameSnapshot.Pause"/>).
    /// </summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    public async Task<GameSnapshot> Advance(GameId id, int version, CancellationToken cancellationToken)
    {
        using IDisposable entered = await this._gate.Enter(id);
        GameSnapshot snapshot = await this.Get(id, cancellationToken);
        return snapshot.Record.Version == version && snapshot.Pause is null
            ? await this.Advanced(snapshot, cancellationToken)
            : snapshot;
    }

    /// <summary>
    /// Plays on every game left waiting for one of the server's own bots, unchanged for <paramref name="idle"/>: its
    /// bots decide until a person (or an AI over the API) must, or the game is over, at most
    /// <see cref="IdleBotSteps"/> decisions a game. A game watched advances at its watchers' pace, a step at a time
    /// (<see cref="Advance"/>); one no one watches no longer waits on a bot the server plays (the user's report of
    /// 2026-11-20: games days old waiting for Random, Athena and Tactician). How many games were played on.
    /// </summary>
    public async Task<int> PlayIdleBots(TimeSpan idle, CancellationToken cancellationToken)
    {
        ImmutableHashSet<string> offered = [.. this.Rulesets.Select(rules => rules.Id)];
        int moved = 0;
        foreach (DueGame due in (await this._store.BotsDue(this._clock.Now - idle, cancellationToken))
            .Where(game => offered.Contains(game.RulesetId)))
        {
            using IDisposable entered = await this._gate.Enter(due.Id);
            // read again, under the gate: a person who has moved since leaves the bots nothing to decide; a game its
            // rules no longer replay is left, so that it never keeps the rest waiting
            GameRecord record = await this.Load(due.Id, cancellationToken);
            if (IsBotsAlone(record)
                || await this.ReadOf(record, cancellationToken) is not { } snapshot
                || this.PauseOf(snapshot) is not null)
            {
                continue;
            }

            Played played = await DecisionLoop.PlayWhile(
                snapshot.Rules,
                new Played(snapshot.State, snapshot.Record.Actions),
                this.DecidersOf(snapshot.Record),
                this._dice,
                IdleBotSteps,
                cancellationToken,
                PausesAt(snapshot.Record, snapshot.Rules)
            );
            if (played.Actions.Count > snapshot.Record.Actions.Count)
            {
                _ = await this.Saved(
                    snapshot.Record.Next() with { Actions = played.Actions },
                    snapshot,
                    cancellationToken
                );
                moved++;
            }
        }

        return moved;
    }

    /// <summary>
    /// Whether the server's own bots hold every seat of <paramref name="game"/>, as "Just watch" seats them: no one
    /// waits on them, so they play only at a watcher's pace (<see cref="Advance"/>), never on their own, and the game,
    /// left alone, is let go (<see cref="PurgeAbandoned"/>). The user, 2026-12-20: a 26 x 26 game of bots alone, played
    /// on unwatched up to <see cref="IdleBotSteps"/> decisions of up to 30 seconds each, kept the server from answering
    /// anything else ("since then it is impossible even to view the lobby").
    /// </summary>
    private static bool IsBotsAlone(GameRecord game) => game.Controllers.All(controller => controller is BotSeat);

    /// <summary>The most decisions <see cref="PlayIdleBots"/> makes in one game at a time (Proposed).</summary>
    public const int IdleBotSteps = 1000;

    /// <summary>Claims an open seat for whoever holds the returned token.</summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="SeatUnavailableException">The seat does not exist, or is not open.</exception>
    public Task<string> Claim(GameId id, SeatId seat, CancellationToken cancellationToken) =>
        this.Claim(id, seat, null, null, cancellationToken);

    /// <summary>Claims an open seat, for a person, as the other overload does.</summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="SeatUnavailableException">The seat does not exist, or is not open.</exception>
    public Task<string> Claim(
        GameId id,
        SeatId seat,
        PlayerId? claimant,
        string? nickname,
        CancellationToken cancellationToken
    ) =>
        this.Claim(id, seat, claimant, nickname, false, cancellationToken);

    /// <summary>
    /// Claims an open seat for whoever holds the returned token: <paramref name="claimant"/>, if a player signed in
    /// claims it; else a guest, by <paramref name="nickname"/>, if they give one (<see cref="Nicknames.Of"/>);
    /// played by an AI, if <paramref name="isAi"/>, by the <paramref name="nickname"/> it gives itself even for a
    /// player, so that one player's AIs may be told apart. A seat kept for an outside bot invited to it, only that bot
    /// claims (<see cref="InvitedSeat"/>). The last seat awaited taken, the game begins, and the bots due to play first
    /// play.
    /// </summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="SeatUnavailableException">
    /// The seat does not exist, or is neither open nor kept for the claimant.
    /// </exception>
    /// <exception cref="SeatForPlayersException">A guest claims a seat left only for players signed in.</exception>
    /// <exception cref="GameUnreplayableException">Its rules no longer replay it.</exception>
    public async Task<string> Claim(
        GameId id,
        SeatId seat,
        PlayerId? claimant,
        string? nickname,
        bool isAi,
        CancellationToken cancellationToken
    )
    {
        using IDisposable entered = await this._gate.Enter(id);
        GameRecord record = await this.Load(id, cancellationToken);
        string token = (record.Controllers.ElementAtOrDefault(seat.Value), claimant) switch
        {
            (OpenSeat { IsForPlayers: true }, null) => throw new SeatForPlayersException(id, seat),
            (OpenSeat, _) => SeatTokens.Issue(),
            (InvitedSeat invited, { } bot) when invited.Bot == bot => SeatTokens.Issue(),
            _ => throw new SeatUnavailableException(id, seat),
        };
        GameRecord next = record.Next();
        string? named = claimant is null || isAi ? Nicknames.Of(nickname) : null;
        HumanSeat claimed =
            new(SeatTokens.Hash(token), claimant, named, isAi, next.Version)
            {
                IsForPlayers = record.Controllers[seat.Value].IsForPlayers,
            };
        GameRecord seated = next with { Controllers = record.Controllers.SetItem(seat.Value, claimed) };
        GameSnapshot snapshot = GameSnapshot.Continued(
            await this.ReadOf(record, cancellationToken) ?? throw new GameUnreplayableException(id),
            seated
        );
        Played played = await this.PlayBots(
            snapshot.Rules,
            seated,
            new Played(snapshot.State, seated.Actions),
            cancellationToken
        );
        GameRecord claimedRecord = Summarized(seated with { Actions = played.Actions }, played.State);
        await this.Save(WithSaved(GameSnapshot.Continued(snapshot, claimedRecord)), cancellationToken);
        this._lobby.Withdraw(id, seat);
        return token;
    }

    /// <summary>
    /// Says anew who holds the seat <paramref name="token"/> holds: <paramref name="claimant"/>, if a player signed in
    /// since taking it, else a guest by <paramref name="nickname"/>, as a claim does (an AI by its nickname either
    /// way); whether an AI plays it stays as claimed. So a player who signs in, or chooses a nickname, after taking a
    /// seat is known by it there too.
    /// </summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="NotYourSeatException">The token does not hold the seat.</exception>
    public async Task Identify(
        GameId id,
        SeatId seat,
        [Required] string token,
        PlayerId? claimant,
        string? nickname,
        CancellationToken cancellationToken
    )
    {
        using IDisposable entered = await this._gate.Enter(id);
        GameRecord record = await this.Load(id, cancellationToken);
        HumanSeat held = record.Controllers.ElementAtOrDefault(seat.Value) is HumanSeat person && person.IsHeldBy(token)
            ? person
            : throw new NotYourSeatException(id, seat);
        HumanSeat identified = held with
        {
            Claimant = claimant,
            Nickname = claimant is null || held.IsAi ? Nicknames.Of(nickname) : null,
        };
        GameRecord next = Carried(
            record.Next() with { Controllers = record.Controllers.SetItem(seat.Value, identified) },
            record
        );
        await this.Save(
            identified.Claimant != held.Claimant && ChangesHands(record) ? next with { HasChangedHands = true } : next,
            cancellationToken
        );
    }

    /// <summary>
    /// Hands <paramref name="player"/> a new token for the seat they claimed signed in, wherever they claimed it from
    /// (Stated): the token the seat was held by holds it no more (Proposed). A seat their AI plays is the AI's, and
    /// stays so (Proposed).
    /// </summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="NotYourSeatException">The player did not claim the seat, or their AI plays it.</exception>
    public async Task<string> TakeBack(GameId id, SeatId seat, PlayerId player, CancellationToken cancellationToken)
    {
        using IDisposable entered = await this._gate.Enter(id);
        GameRecord record = await this.Load(id, cancellationToken);
        HumanSeat held = record.Controllers.ElementAtOrDefault(seat.Value) is HumanSeat { IsAi: false } person
            && person.Claimant == player
                ? person
                : throw new NotYourSeatException(id, seat);
        string token = SeatTokens.Issue();
        await this.Save(
            Carried(
                record.Next() with
                {
                    Controllers = record.Controllers.SetItem(
                        seat.Value,
                        held with { TokenHash = SeatTokens.Hash(token) }
                    ),
                },
                record
            ),
            cancellationToken
        );
        return token;
    }

    /// <summary>
    /// Hands the seat a bot plays, for the rest of the game, and a token to hold it by, to <paramref name="claimant"/>,
    /// if a player signed in takes it over; else to a guest, by <paramref name="nickname"/>, if they give one, as a
    /// claim does (Stated: a person may take a seat over from a bot; a guest may, unless the game is for players
    /// signed in only). Only in a game not over, and only to a player holding no seat at it already, so that no one
    /// plays two seats by it (Proposed); which seats a guest holds, only their browser knows. Should the game wait
    /// for that seat to decide, whoever took it over now decides for it.
    /// </summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="GameUnreplayableException">Its rules no longer replay it.</exception>
    /// <exception cref="SeatNotTakenOverException">
    /// No bot plays the seat, the game is over, or the player holds a seat at it.
    /// </exception>
    /// <exception cref="SeatForPlayersException">A guest asks for a seat only for players signed in.</exception>
    public async Task<string> TakeOver(
        GameId id,
        SeatId seat,
        PlayerId? claimant,
        string? nickname,
        CancellationToken cancellationToken
    )
    {
        using IDisposable entered = await this._gate.Enter(id);
        GameSnapshot snapshot = await this.Get(id, cancellationToken);
        GameRecord record = snapshot.Record;
        BotSeat bot = record.Controllers.ElementAtOrDefault(seat.Value) is BotSeat seated
            && snapshot.State.Outcome is null
            && !(claimant is { } player && record.IsClaimedBy(player))
                ? seated
                : throw new SeatNotTakenOverException(id, seat);
        if (bot.IsForPlayers && claimant is null)
        {
            throw new SeatForPlayersException(id, seat);
        }

        string token = SeatTokens.Issue();
        GameRecord next = record.Next();
        string? guest = claimant is null ? Nicknames.Of(nickname) : null;
        HumanSeat taken =
            new(SeatTokens.Hash(token), claimant, guest, Arrival: next.Version)
            {
                IsForPlayers = bot.IsForPlayers,
            };
        GameRecord reseated = next with
        {
            Controllers = record.Controllers.SetItem(seat.Value, taken),
            HasChangedHands = ChangesHands(record),
        };
        await this.Save(WithSaved(snapshot with { Record = Summarized(reseated, snapshot.State) }), cancellationToken);
        return token;
    }

    /// <summary>
    /// Fills the open seats of a game waiting for people with bots, for the person whose seat <paramref name="token"/>
    /// holds, if they may now (<see cref="Vacancy"/>): each with a bot not already seated, at random, never one paid
    /// for each use; a seat no bot is left for stays open. The game begins, if no seat is left open, and the bots due
    /// to play first play. A game no longer waiting is left as it is.
    /// </summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="NotAPlayerException">The token holds no seat at the game.</exception>
    /// <exception cref="TooSoonToFillException">The seat holder may not fill the open seats yet.</exception>
    public async Task<GameSnapshot> FillOpenSeats(
        GameId id,
        [Required] string token,
        CancellationToken cancellationToken
    )
    {
        using IDisposable entered = await this._gate.Enter(id);
        GameSnapshot snapshot = await this.Get(id, cancellationToken);
        GameRecord record = snapshot.Record;
        int held = record.Controllers.FindIndex(controller => controller.IsHeldBy(token));
        return (held, snapshot.Vacancy) switch
        {
            (-1, _) => throw new NotAPlayerException(id),
            (_, null) => snapshot,
            (_, { } vacancy) when !vacancy.MayFill(new SeatId(held)) => throw new TooSoonToFillException(id),
            _ => await this.Filled(snapshot, cancellationToken),
        };
    }

    /// <summary>
    /// The seats the outside bot <paramref name="bot"/> is invited to take, waiting up to <paramref name="wait"/> for
    /// one (<see cref="OutsideBotLobby.Wait"/>, the user's spec of 2026-12-09, point 3; long polls, 2026-12-12); none
    /// at all, if the request is refused, as too eager. Asking, the bot says it waits for invitations. The first to
    /// ask, after this host starts, reads back the invitations standing in the games, once.
    /// </summary>
    public Task<ImmutableList<Invitation>?> Invitations(
        PlayerId bot,
        TimeSpan wait,
        CancellationToken cancellationToken
    ) =>
        this.Invitations(bot, wait, [], cancellationToken);

    /// <summary>
    /// The seats <paramref name="bot"/> is invited to take, as for every game, the bot saying which
    /// <paramref name="games"/> it plays: each a game's id or a ruleset's; none, every game
    /// (<see cref="OutsideBotLobby.GamesOf"/>). It is invited to no other.
    /// </summary>
    public async Task<ImmutableList<Invitation>?> Invitations(
        PlayerId bot,
        TimeSpan wait,
        ImmutableHashSet<string> games,
        CancellationToken cancellationToken
    )
    {
        this._lobby.Declare(bot, games);
        if (!this._lobby.IsPrimed)
        {
            this._lobby.Prime(
                (await this._store.Invited(null, null, cancellationToken)).SelectMany(game => game.Controllers
                    .Select((controller, seat) => (controller, seat))
                    .Where(held => held.controller is InvitedSeat)
                    .Select(held => (
                        ((InvitedSeat)held.controller).Bot,
                        new Invitation(game.Id, new SeatId(held.seat), game.RulesetId)
                    ))
                )
            );
        }

        ImmutableList<Invitation>? invitations = await this._lobby.Wait(bot, wait, cancellationToken);
        if (invitations is null && this._lobby.IsStruckForRefusals(bot, this._settings.Conduct.RefusalsPerStrike))
        {
            await this.Strike(bot, Misconduct.TooEager, null, null, cancellationToken);
        }

        return invitations;
    }

    /// <summary>
    /// Strikes the outside bot <paramref name="bot"/> for <paramref name="misconduct"/>, in <paramref name="game"/> if
    /// it came of one, invited to it at random (<paramref name="isByChance"/> true), by name (false), or either (null);
    /// a player not an outside bot, or no longer known, is left as it is (<see cref="BotConduct.Struck"/>).
    /// </summary>
    private async Task Strike(
        PlayerId bot,
        Misconduct misconduct,
        bool? isByChance,
        GameId? game,
        CancellationToken cancellationToken
    )
    {
        if (await this._players.ById(bot, cancellationToken) is { IsBot: true } known)
        {
            await this._players.KeepConduct(
                bot,
                known.Conduct.Struck(this._settings.Conduct, misconduct, isByChance, this._clock.Now, game?.Value),
                cancellationToken
            );
        }
    }

    /// <summary>
    /// The outside bots waiting for invitations now (<see cref="OutsideBotLobby.Available"/>), still known, by name,
    /// each with its owner's name (<see cref="PlayerService.Deleted"/>, if they are no longer known), and the games it
    /// plays (<see cref="OutsideBotLobby.GamesOf"/>).
    /// </summary>
    public async Task<ImmutableList<(Player Bot, string Owner, ImmutableHashSet<string> Games)>> WaitingBots(
        CancellationToken cancellationToken
    )
    {
        ImmutableDictionary<PlayerId, Player> bots =
            await this._players.ByIds(this._lobby.Available, cancellationToken);
        ImmutableDictionary<PlayerId, string> owners = await this._players.Names(
            [.. bots.Values.Select(bot => bot.Owner).OfType<PlayerId>()],
            cancellationToken
        );
        return
        [
            .. bots.Values
                .Where(bot => bot.Owner is not null)
                .OrderBy(bot => bot.Name, StringComparer.OrdinalIgnoreCase)
                .Select(bot => (
                    bot,
                    owners.GetValueOrDefault(bot.Owner!.Value, PlayerService.Deleted),
                    this._lobby.GamesOf(bot.Id)
                )),
        ];
    }

    /// <summary>Invites the outside bot of each seat kept for one in <paramref name="record"/>.</summary>
    private void Invite(GameRecord record)
    {
        for (int seat = 0; seat < record.Controllers.Count; seat++)
        {
            if (record.Controllers[seat] is InvitedSeat invited)
            {
                this._lobby.Invite(invited.Bot, new Invitation(record.Id, new SeatId(seat), record.RulesetId));
            }
        }
    }

    /// <summary>
    /// Gives each seat kept for an outside bot picked at random that has not taken it within <paramref name="wait"/> to
    /// one of the server's bots not already seated, at random, never one paid for each use; else opens it to people
    /// (the user's spec of 2026-12-09, point 6; 2026-12-12: "get and keep things moving", never another outside bot).
    /// A bot the creator named is left for the creator to choose what to do (<see cref="InvitedSeat.IsNamed"/>). The
    /// game begins, if no seat is left awaited, and the bots due to play first play. How many games were changed.
    /// </summary>
    public async Task<int> ReplaceUnanswered(TimeSpan wait, CancellationToken cancellationToken)
    {
        ImmutableHashSet<string> offered = [.. this.Rulesets.Select(rules => rules.Id)];
        int changed = 0;
        foreach (GameRecord due in (await this._store.Invited(null, this._clock.Now - wait, cancellationToken))
            .Where(game => offered.Contains(game.RulesetId)))
        {
            if (await this.ReplaceUnanswered(due.Id, cancellationToken))
            {
                changed++;
            }
        }

        return changed;
    }

    /// <summary>
    /// How long an outside bot has to take the seat it is invited to (Proposed): it asks every few seconds.
    /// </summary>
    public static readonly TimeSpan InvitationWait = TimeSpan.FromSeconds(60);

    /// <summary>The game's seats left unanswered, replaced; whether there were any.</summary>
    private async Task<bool> ReplaceUnanswered(GameId id, CancellationToken cancellationToken)
    {
        using IDisposable entered = await this._gate.Enter(id);
        // read again, under the gate: a bot that has claimed its seat since keeps it
        GameRecord record = await this.Load(id, cancellationToken);
        if (!record.Controllers.Any(controller => controller is InvitedSeat { IsNamed: false })
            || await this.ReadOf(record, cancellationToken) is not { } snapshot)
        {
            return false;
        }

        Queue<string> free = this.FreeBots(record);
        _ = await this.Reseated(
            snapshot,
            [
                .. record.Controllers.Select(SeatController (controller) => controller switch
                {
                    InvitedSeat { IsNamed: false } invited when free.TryDequeue(out string? bot) =>
                        new BotSeat(bot) { IsForPlayers = invited.IsForPlayers },
                    InvitedSeat { IsNamed: false } invited => new OpenSeat { IsForPlayers = invited.IsForPlayers },
                    _ => controller,
                }),
            ],
            cancellationToken
        );
        foreach (int seat in Enumerable.Range(0, record.Controllers.Count)
            .Where(seat => record.Controllers[seat] is InvitedSeat { IsNamed: false }))
        {
            this._lobby.Withdraw(id, new SeatId(seat));
            await this.Strike(
                ((InvitedSeat)record.Controllers[seat]).Bot,
                Misconduct.Unanswered,
                true,
                id,
                cancellationToken
            );
        }

        return true;
    }

    /// <summary>
    /// Has a bot take the seat of the person the game waits for, away, for the rest of the game, for the person whose
    /// seat <paramref name="token"/> holds, if they may now (<see cref="AwayVoting.MayReplace"/>): a bot not already
    /// seated, at random, never one paid for each use. The bot then plays at once. With no bot left to seat, the game
    /// is left as it is.
    /// </summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="NotAPlayerException">The token holds no seat at the game.</exception>
    /// <exception cref="TooSoonToReplaceException">The seat holder may not replace anyone now.</exception>
    public async Task<GameSnapshot> ReplaceAway(
        GameId id,
        [Required] string token,
        CancellationToken cancellationToken
    )
    {
        using IDisposable entered = await this._gate.Enter(id);
        GameSnapshot snapshot = await this.Get(id, cancellationToken);
        GameRecord record = snapshot.Record;
        int held = record.Controllers.FindIndex(controller => controller.IsHeldBy(token));
        Queue<string> free = this.FreeBots(record);
        return (held, snapshot.Away) switch
        {
            (-1, _) => throw new NotAPlayerException(id),
            (_, { } away) when away.MayReplace(new SeatId(held)) && free.TryDequeue(out string? bot) =>
                await this.Replaced(snapshot, away.Absent, bot, cancellationToken),
            (_, { } away) when away.MayReplace(new SeatId(held)) => snapshot,
            _ => throw new TooSoonToReplaceException(id),
        };
    }

    /// <summary>
    /// The game with <paramref name="bot"/>, of the server's, in the seat <paramref name="absent"/>; whoever held it,
    /// if an outside bot, struck for going silent (<see cref="Misconduct.Silent"/>).
    /// </summary>
    private async Task<GameSnapshot> Replaced(
        GameSnapshot snapshot,
        SeatId absent,
        string bot,
        CancellationToken cancellationToken
    )
    {
        SeatController held = snapshot.Record.Controllers[absent.Value];
        GameSnapshot replaced = await this.Reseated(
            snapshot,
            snapshot.Record.Controllers.SetItem(absent.Value, new BotSeat(bot) { IsForPlayers = held.IsForPlayers }),
            cancellationToken
        );
        if (held is HumanSeat { Claimant: { } claimant })
        {
            await this.Strike(claimant, Misconduct.Silent, null, snapshot.Record.Id, cancellationToken);
        }

        return replaced;
    }

    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="MalformedActionException">The descriptor describes no action.</exception>
    /// <exception cref="NotYourTurnException">The token does not hold the seat that must decide.</exception>
    /// <exception cref="IllegalActionException">
    /// The rules do not allow the action now, or it is how dice came up, which only chance decides.
    /// </exception>
    public Task<GameSnapshot> Submit(
        GameId id,
        [Required] string token,
        [Required] ActionDescriptor descriptor,
        CancellationToken cancellationToken
    ) =>
        this.Submit(id, token, descriptor, null, cancellationToken);

    /// <summary>
    /// The action, a roll coming up as <paramref name="faked"/> says, if given: each face given, the rest rolled (the
    /// user's request of 2026-11-19, to test scenarios).
    /// </summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="MalformedActionException">The descriptor describes no action.</exception>
    /// <exception cref="NotYourTurnException">The token does not hold the seat that must decide.</exception>
    /// <exception cref="IllegalActionException">
    /// The rules do not allow the action now, or it is how dice came up, which only chance decides.
    /// </exception>
    /// <exception cref="FakedDiceRefusedException">
    /// Dice were faked other than on a server offering scenarios, in a game started from one, for a roll, each a face
    /// the die has.
    /// </exception>
    public async Task<GameSnapshot> Submit(
        GameId id,
        [Required] string token,
        [Required] ActionDescriptor descriptor,
        ImmutableList<int?>? faked,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await this.Submitted(id, token, descriptor, faked, cancellationToken);
        }
        catch (Exception exception) when (exception is IllegalActionException or MalformedActionException)
        {
            await this.StrikeIllegal(id, token, cancellationToken);
            throw;
        }
    }

    /// <summary>
    /// Strikes the outside bot whose seat <paramref name="token"/> holds for a move not allowed, once a game
    /// (<see cref="OutsideBotLobby.IsFirstIllegal"/>); anyone else is left as they are.
    /// </summary>
    private async Task StrikeIllegal(GameId id, string token, CancellationToken cancellationToken)
    {
        GameRecord record = await this.Load(id, cancellationToken);
        HumanSeat? held = record.Controllers.OfType<HumanSeat>().FirstOrDefault(seat => seat.IsHeldBy(token));
        if (held is { Claimant: { } claimant }
            && await this._players.ById(claimant, cancellationToken) is { IsBot: true }
            && this._lobby.IsFirstIllegal(claimant, id))
        {
            await this.Strike(claimant, Misconduct.Illegal, null, id, cancellationToken);
        }
    }

    /// <summary>
    /// Whether <paramref name="descriptor"/>, not allowed now, is the last action the seat <paramref name="token"/>
    /// holds took, sent again: its answer lost on a slow host, the player or bot tried again. It is refused as
    /// already taken (<see cref="ActionAlreadyTakenException"/>), which is no strike (the user, 2026-12-12: retries of
    /// a move they were allowed to make "shouldn't be punished... as long as... they aren't going completely insane
    /// with retries"; a retry should be refused, but not counted as a strike). An outside bot may send one move again
    /// at most <see cref="OutsideBotLobby.MostRetries"/> times; beyond, it is a move not allowed, as any other.
    /// </summary>
    private async Task<bool> IsRetry(
        GameRecord record,
        ActionDescriptor descriptor,
        string token,
        CancellationToken cancellationToken
    )
    {
        SeatId actor = descriptor.Actor();
        int last = record.Actions.FindLastIndex(taken =>
            taken.Arguments.GetValueOrDefault(ActionDescriptor.ActorArgument)
            == descriptor.Arguments[ActionDescriptor.ActorArgument]
        );
        return last >= 0
            && TextOf(record.Actions[last]) == TextOf(descriptor)
            && record.Controllers.ElementAtOrDefault(actor.Value) is HumanSeat held
            && held.IsHeldBy(token)
            && (held.Claimant is not { } claimant
                || await this._players.ById(claimant, cancellationToken) is not { IsBot: true }
                || this._lobby.IsRetryTolerated(claimant, record.Id, last));
    }

    /// <summary>An action's kind and arguments, in order, as one text: alike for the same action sent twice.</summary>
    private static string TextOf(ActionDescriptor action) =>
        string.Join('|', [action.Kind, .. action.Arguments.Select(argument => $"{argument.Key}={argument.Value}")]);

    private async Task<GameSnapshot> Submitted(
        GameId id,
        string token,
        ActionDescriptor descriptor,
        ImmutableList<int?>? faked,
        CancellationToken cancellationToken
    )
    {
        using IDisposable entered = await this._gate.Enter(id);
        GameSnapshot snapshot = await this.Get(id, cancellationToken);
        GameAction action = Chosen(snapshot.Rules.Parse(descriptor));
        Transition transition;
        try
        {
            transition = (snapshot.MayAct(action, token), snapshot.Pause) switch
            {
                (false, _) => throw new NotYourTurnException(id, action.Actor),
                (_, { } pause) when pause.Seat != action.Actor => throw new PausedForFaceOffException(id, pause),
                _ => snapshot.Rules.Apply(snapshot.State, action),
            };
        }
        catch (Exception refused) when (refused is NotYourTurnException or IllegalActionException)
        {
            if (await this.IsRetry(snapshot.Record, descriptor, token, cancellationToken))
            {
                throw new ActionAlreadyTakenException(id, action.Actor);
            }

            throw;
        }

        IDiceRolling dice = faked is null ? this._dice : this.Faked(snapshot, action, transition.State, faked);
        Played acted = new(transition.State, snapshot.Record.Actions.Add(action.Describe()));
        bool isPausing = PausesAt(snapshot.Record, snapshot.Rules)?.Invoke(snapshot.State, transition.State) is true;
        Played played = await this.PlayBots(
            snapshot.Rules,
            snapshot.Record,
            acted,
            cancellationToken,
            dice,
            isPausing ? 0 : this._settings.MaximumBotSteps
        );
        GameRecord updated = snapshot.Record.Next() with { Actions = played.Actions };
        return await this.Saved(updated, snapshot, cancellationToken);
    }

    /// <summary>
    /// The dice <paramref name="faked"/>, for the roll <paramref name="action"/> asks for, only on a server offering
    /// scenarios, in a game started from one, each face one the die has; refused otherwise, so that no other game can
    /// ever be played with dice of the player's choosing.
    /// </summary>
    /// <exception cref="FakedDiceRefusedException">They may not be faked so.</exception>
    private FakedDice Faked(GameSnapshot snapshot, GameAction action, GameState rolling, ImmutableList<int?> faked) =>
        (
            this._scenarios.All.IsEmpty,
            ScenarioStart.ScenarioIdOf(snapshot.Record.Actions) is null,
            action is RollAction ? rolling.AwaitedDice : null
        ) switch
        {
            (true, _, _) => throw new FakedDiceRefusedException("Dice may be faked only on a development server."),
            (_, true, _) => throw new FakedDiceRefusedException("Dice may be faked only in a scenario."),
            (_, _, null) => throw new FakedDiceRefusedException("Only a roll's dice may be faked."),
            (_, _, { } awaited) when faked.Count > awaited.Count
                || faked.Any(face => face is < 1 || face > awaited.Sides) =>
                throw new FakedDiceRefusedException(
                    $"At most {awaited.Count} dice may be faked, each from 1 to {awaited.Sides}."
                ),
            _ => new FakedDice(this._dice, faked),
        };

    /// <summary>
    /// The game replayed; none, if its rules have changed since so that its actions no longer replay, so that one such
    /// game does not keep every other from being listed.
    /// </summary>
    private static GameSnapshot? Replayable(GameRecord record, IRulesApplying rules) =>
        GameSnapshot.TryOf(record, rules);

    /// <summary>
    /// The game, by the rules it is offered by, read as saved at its version (<see cref="GameRecord.Saved"/>), never
    /// replayed; a game saved before games were saved so is replayed, once, and saved so at once, at its version, so
    /// that it is read from then on. None, if its rules no longer replay it.
    /// </summary>
    private async Task<GameSnapshot?> ReadOf(GameRecord record, CancellationToken cancellationToken)
    {
        GameSnapshot? snapshot = GameSnapshot.TryOf(record, this._rulesets.Find(record.RulesetId));
        if (snapshot is not null && record.Saved?.Version != record.Version)
        {
            SavedGame saved = SavedGame.Of(snapshot);
            await this._store.KeepSaved(record.Id, saved, cancellationToken);
            return snapshot with { Record = record with { Saved = saved } };
        }

        return snapshot;
    }

    /// <exception cref="IllegalActionException">
    /// The action is how dice came up, or passing for a seat away, which only the host decides.
    /// </exception>
    private static GameAction Chosen(GameAction action) =>
        action is DiceAction or PassAwayAction
            ? throw new IllegalActionException(action)
            : action;

    private async Task<GameSnapshot> Advanced(GameSnapshot snapshot, CancellationToken cancellationToken)
    {
        Played start = new(snapshot.State, snapshot.Record.Actions);
        Played played = snapshot.TimeLeft == TimeSpan.Zero
            ? TimedOut(snapshot, start)
            : await DecisionLoop.PlayWhile(
                snapshot.Rules,
                start,
                this.DecidersOf(snapshot.Record),
                this._dice,
                1,
                cancellationToken,
                PausesAt(snapshot.Record, snapshot.Rules)
            );
        GameRecord updated = snapshot.Record.Next() with { Actions = played.Actions };
        return played.Actions.Count == snapshot.Record.Actions.Count
            ? snapshot
            : await this.Saved(updated, snapshot, cancellationToken);
    }

    /// <summary>
    /// The deciding seat's time is up: its timer decides for it; or, if no timer does, it was away, and the
    /// others have stopped waiting, so it passes.
    /// </summary>
    private static Played TimedOut(GameSnapshot snapshot, Played played)
    {
        GameAction action = snapshot.Rules.TimerOf(played.State)?.Default
            ?? new PassAwayAction(played.State.DecidingSeat.GetValueOrDefault()); // only a seat deciding times out
        Transition transition = snapshot.Rules.Apply(played.State, action);
        return new Played(transition.State, played.Actions.Add(action.Describe()));
    }

    /// <summary>
    /// The game saved as <paramref name="record"/>, carried on from <paramref name="before"/>, as it stood before, not
    /// replayed from its start (<see cref="GameSnapshot.Continued"/>), and kept as this host's last replay of it.
    /// </summary>
    private async Task<GameSnapshot> Saved(GameRecord record, GameSnapshot before, CancellationToken cancellationToken)
    {
        GameSnapshot snapshot = GameSnapshot.Continued(before, record);
        GameRecord stored = WithSaved(snapshot with { Record = Summarized(record, snapshot.State) });
        await this.Save(stored, cancellationToken);
        return this.Timed(snapshot with { Record = stored });
    }

    /// <summary>
    /// The snapshot's record, with the game as it stands saved beside it (<see cref="GameRecord.Saved"/>), so that it
    /// is read, never replayed, next time.
    /// </summary>
    private static GameRecord WithSaved(GameSnapshot snapshot) =>
        snapshot.Record with { Saved = SavedGame.Of(snapshot) };

    /// <summary>
    /// <paramref name="next"/>, a later version of <paramref name="record"/> that changes nothing in play (who holds a
    /// seat, say), with its saved game carried on, if it had one at its own version.
    /// </summary>
    private static GameRecord Carried(GameRecord next, GameRecord record) =>
        next with
        {
            Saved = record.Saved is { } saved && saved.Version == record.Version
                ? saved with { Version = next.Version }
                : null,
        };

    /// <summary>
    /// The record with what a lobby lists it by, kept so that it need not replay it: whether the game is over, which
    /// seat decides next, and which seats a person (or no one yet) plays are away.
    /// </summary>
    private static GameRecord Summarized(GameRecord record, GameState state) =>
        record with
        {
            IsOver = state.Outcome is not null,
            Deciding = state.Outcome is null ? state.DecidingSeat : null,
            Away = [.. state.Absence.Away.Where(seat => record.Controllers[seat.Value] is not BotSeat)],
            Controllers = state.Draft is null ? [.. record.Controllers.Select(Opened)] : record.Controllers,
        };

    /// <summary>The seat, opened to people if it was held back while one seat drafted for all.</summary>
    private static SeatController Opened(SeatController controller) =>
        controller is HeldSeat held ? held.Opened() : controller;

    /// <summary>
    /// The seats, those left open held back (<see cref="HeldSeat"/>) while one seat drafts for all, as
    /// <paramref name="initial"/> has it, so that the game waits for no one, nor is listed as waiting, till it is done.
    /// </summary>
    private static ImmutableList<SeatController> Held(ImmutableList<SeatController> controllers, GameState initial) =>
        initial.Draft?.Drafter is { } drafter
            ? [
                .. controllers.Select((controller, seat) =>
                    controller is OpenSeat open && seat != drafter.Value
                        ? new HeldSeat { IsForPlayers = open.IsForPlayers }
                        : controller
                ),
            ]
            : controllers;

    /// <summary>
    /// The snapshot with the time its deciding seat has left, if its decision is timed; else, with who may
    /// vote to stop waiting for it, and the time it has left before it passes: once they all would, or once it has
    /// been idle as long as the game's creator let a player be (<see cref="Dealing.IdleSeconds"/>), whichever is
    /// sooner.
    /// </summary>
    private GameSnapshot Timed(GameSnapshot snapshot)
    {
        if (snapshot.Record.IsWaiting)
        {
            return snapshot with { Vacancy = this.VacancyOf(snapshot.Record) };
        }

        DecisionTimer? timer = snapshot.Rules.TimerOf(snapshot.State);
        AwayVoting? away = this.AwayVotingOf(snapshot, timer is null);
        ImmutableList<TimeSpan> due =
        [
            .. new[] { away is { IsPassing: true } ? away.GraceLeft : null, this.IdleLeft(snapshot) }
                .OfType<TimeSpan>(),
        ];
        return (timer, due) switch
        {
            ({ }, _) => snapshot with { Away = away, TimeLeft = this.TimeLeft(snapshot.Record, timer) },
            (_, { IsEmpty: false }) => snapshot with { Away = away, TimeLeft = due.Min() },
            _ => snapshot with { Away = away },
        } with
        {
            Pause = this.PauseOf(snapshot),
        };
    }

    /// <summary>
    /// The pause for a face-off a person may call, if the game's creator set one and it has time left: it runs from
    /// when this host first saw the face-off open, however the game is played meanwhile, so that it pauses once for
    /// each chance (Grand Legions specification §6.4, Stated: "when the chance first comes").
    /// </summary>
    private FaceOffPause? PauseOf(GameSnapshot snapshot) =>
        (ScenarioStart.FaceOffPauseOf(snapshot.Record.Actions), snapshot.FaceOffOpening) is ({ } pause, { } opening)
        && this.Left(this._clock.PausedSince(snapshot.Record.Id, $"{opening.Seat.Value}/{opening.Index}") + pause) is
        { Ticks: > 0 } left
            ? new FaceOffPause(opening.Seat, left)
            : null;

    /// <summary>
    /// Whether the bots are to stop after a step taking the game from one state to the next, in a game that pauses
    /// for a face-off: once it opens one a person may call. Never, in any other game.
    /// </summary>
    private static Func<GameState, GameState, bool>? PausesAt(GameRecord record, IRulesApplying rules) =>
        ScenarioStart.FaceOffPauseOf(record.Actions) is null
            ? null
            : (before, after) => FaceOffOpening.Opened(rules, record.Controllers, before, after) is not null;

    /// <summary>
    /// How long the deciding seat, played by a person (or an AI over the API), not one of the server's bots, has left
    /// before its turn passes, if the game's creator set how long a player may be idle; it runs from when this host
    /// first saw the game as it is, so from the seat's last decision, or from its turn's start. None, if not set, or
    /// if no one is deciding (as no one is in a game over). Dice asked for are rolled at once, so never awaited here.
    /// An AI over the API has a bot's time (<see cref="ScenarioStart.BotTimeOf"/>), always limited, as the server's
    /// own bots are (the user, 2026-12-29: "enforced for both internal and external bots").
    /// </summary>
    private TimeSpan? IdleLeft(GameSnapshot snapshot) =>
        snapshot.State.DecidingSeat is { } seat
        && snapshot.Record.Controllers[seat.Value] switch
        {
            BotSeat => null,
            HumanSeat { IsAi: true } => ScenarioStart.BotTimeOf(snapshot.Record.Actions),
            _ => ScenarioStart.IdleTimeOf(snapshot.Record.Actions),
        } is { } idle
            ? this.Left(this._clock.Since(snapshot.Record.Id, snapshot.Record.Version) + idle)
            : null;

    /// <summary>
    /// The vote on waiting for a seat a person (or no one yet) plays, while other people still play: one whose turns
    /// have passed while it was away, until it says it is back, the deciding seat first, whoever decides and however
    /// (Proposed), so that the others may have a bot play for it on their own turns too; else the deciding seat, if no
    /// timer limits its decision.
    /// </summary>
    private AwayVoting? AwayVotingOf(GameSnapshot snapshot, bool isUntimed)
    {
        GameState state = snapshot.State;
        Absence absence = state.Absence;
        IEnumerable<SeatId> away = absence.Away.OrderBy(seat => seat != state.DecidingSeat);
        IEnumerable<SeatId> deciding = (isUntimed, state.DecidingSeat) is (true, { } decider) ? [decider] : [];
        return away
            .Concat(deciding)
            .Where(seat => snapshot.Record.Controllers[seat.Value] is not BotSeat)
            .Select(seat => this.VotingOn(snapshot, seat))
            .FirstOrDefault(voting => !voting.Voters.IsEmpty);
    }

    /// <summary>
    /// The vote on waiting for <paramref name="absent"/>; its grace runs from when this host first saw it so waited
    /// for.
    /// </summary>
    private AwayVoting VotingOn(GameSnapshot snapshot, SeatId absent)
    {
        GameState state = snapshot.State;
        GameRecord record = snapshot.Record;
        ImmutableList<SeatId> voters =
        [
            .. state.Seats
                .Select(seat => seat.Id)
                .Where(seat => record.Controllers[seat.Value] is HumanSeat)
                .Where(seat => snapshot.Rules.MayVoteAway(state, seat, absent)),
        ];
        Absence absence = state.Absence;
        bool isReturning = absence.Returning.Contains(absent);
        bool hasGrace = absence.MissedBy(absent) == 0 || isReturning;
        // whom the game waits on, for whom, on which turn, and how far it has waited on them already
        string wait = string.Create(
            CultureInfo.InvariantCulture,
            $"{state.TurnNumber}/{absent.Value}/{state.ActingFor.GetValueOrDefault(absent).Value}/"
                + $"{absence.MissedBy(absent)}/{isReturning}"
        );
        TimeSpan grace = hasGrace ? this._settings.AwayGrace : TimeSpan.Zero;
        DateTimeOffset end = this._clock.WaitingSince(record.Id, wait) + grace;
        TimeSpan left = TimeSpan.FromTicks(Math.Max(0, (end - this._clock.Now).Ticks));
        return new AwayVoting(absent, voters, absence.StoppingFor(absent), left)
        {
            FirstArrival = FirstArrivalOf(record),
            IsDeciding = state.DecidingSeat.Equals(absent),
            UntilAnyoneReplaces = this.Left(
                this._clock.AbsentSince(record.Id, AbsenceOf(record, absent))
                    + this._settings.AwayGrace
                    + this._settings.ReplaceWait
            ),
        };
    }

    /// <summary>
    /// The seat away, and the last of the game's actions it took itself (not the host passing for it): the same until
    /// it acts again, however many turns pass meanwhile.
    /// </summary>
    private static string AbsenceOf(GameRecord record, SeatId absent)
    {
        string actor = absent.Value.ToString(CultureInfo.InvariantCulture);
        int last = record.Actions.FindLastIndex(action =>
            action.Kind != PassAwayAction.Kind
            && action.Arguments.GetValueOrDefault(ActionDescriptor.ActorArgument) == actor
        );
        return string.Create(CultureInfo.InvariantCulture, $"{absent.Value}/{last}");
    }

    /// <summary>
    /// The first of the people seated to arrive (the lowest seat, of those arrived together); none, if no one is.
    /// </summary>
    private static SeatId? FirstArrivalOf(GameRecord record) =>
        record.Controllers
            .Select((controller, seat) => (controller, seat))
            .Where(held => held.controller is HumanSeat)
            .OrderBy(held => ((HumanSeat)held.controller).Arrival)
            .Select(held => (SeatId?)new SeatId(held.seat))
            .FirstOrDefault();

    /// <summary>
    /// Who may fill the open seats of a game waiting for them, and when: the first of the people seated to
    /// arrive (the lowest seat, of those arrived together), once the game has waited
    /// <see cref="GameServiceSettings.FillWait"/> since it last changed, as this host has seen; anyone seated,
    /// after twice as long.
    /// </summary>
    private Vacancy VacancyOf(GameRecord record)
    {
        DateTimeOffset firstMay = this._clock.Since(record.Id, record.Version) + this._settings.FillWait;
        return new Vacancy(FirstArrivalOf(record), this.Left(firstMay), this.Left(firstMay + this._settings.FillWait));
    }

    /// <summary>
    /// The game with the seats it waits for filled with bots not yet seated, at random, never one paid for each use:
    /// its open seats, and those of outside bots invited that have not taken them, named by the creator too (the
    /// user's spec of 2026-12-09, point 5: a named bot that does not accept, the creator may choose other bots). Each
    /// outside bot so replaced has its invitation withdrawn, and takes a strike for leaving it unanswered.
    /// </summary>
    private async Task<GameSnapshot> Filled(GameSnapshot snapshot, CancellationToken cancellationToken)
    {
        Queue<string> free = this.FreeBots(snapshot.Record);
        ImmutableList<SeatController> controllers =
        [
            .. snapshot.Record.Controllers.Select(controller =>
                controller.IsAwaited && free.TryDequeue(out string? bot)
                    ? new BotSeat(bot) { IsForPlayers = controller.IsForPlayers }
                    : controller
            ),
        ];
        GameSnapshot filled = await this.Reseated(snapshot, controllers, cancellationToken);
        for (int seat = 0; seat < controllers.Count; seat++)
        {
            if (snapshot.Record.Controllers[seat] is InvitedSeat invited && controllers[seat] is BotSeat)
            {
                this._lobby.Withdraw(snapshot.Record.Id, new SeatId(seat));
                await this.Strike(
                    invited.Bot,
                    Misconduct.Unanswered,
                    !invited.IsNamed,
                    filled.Record.Id,
                    cancellationToken
                );
            }
        }

        return filled;
    }

    /// <summary>
    /// The bots not yet seated at the game, at random, never one paid for each use, nor one that does not know the
    /// game (D1).
    /// </summary>
    private Queue<string> FreeBots(GameRecord record) =>
        this.FreeBots(
            this._rulesets.Find(record.RulesetId),
            [.. record.Controllers.OfType<BotSeat>().Select(seated => seated.BotId)]
        );

    /// <summary>
    /// The bots but <paramref name="seated"/>, at random, never one paid for each use, nor one that does not know
    /// <paramref name="rules"/> (D1).
    /// </summary>
    private Queue<string> FreeBots(IRulesApplying rules, ImmutableList<string> seated) =>
        new(
            this._bots.Bots
                .Where(bot => !bot.IsPaid && this._bots.Knows(bot.Id, rules))
                .Select(bot => bot.Id)
                .Except(seated)
                .OrderBy(_ => Random.Shared.Next())
        );

    /// <summary>
    /// Whether a seat handed to someone else now changes hands, as <see cref="GameRecord.HasChangedHands"/> says: once
    /// the game has begun, not while it waits for its open seats. A game begun never waits again, as no seat reopens.
    /// </summary>
    private static bool ChangesHands(GameRecord record) => !record.IsWaiting;

    /// <summary>
    /// The game with its seats played by <paramref name="controllers"/>, and the bots due played; as changed hands, if
    /// it has begun (<see cref="ChangesHands"/>).
    /// </summary>
    private async Task<GameSnapshot> Reseated(
        GameSnapshot snapshot,
        ImmutableList<SeatController> controllers,
        CancellationToken cancellationToken
    )
    {
        GameRecord reseated = snapshot.Record.Next() with
        {
            Controllers = controllers,
            HasChangedHands = ChangesHands(snapshot.Record),
        };
        Played played = await this.PlayBots(
            snapshot.Rules,
            reseated,
            new Played(snapshot.State, reseated.Actions),
            cancellationToken
        );
        return await this.Saved(reseated with { Actions = played.Actions }, snapshot, cancellationToken);
    }

    /// <summary>How long from now until <paramref name="end"/>; none, once it has come.</summary>
    private TimeSpan Left(DateTimeOffset end) => TimeSpan.FromTicks(Math.Max(0, (end - this._clock.Now).Ticks));

    private TimeSpan TimeLeft(GameRecord record, DecisionTimer timer)
    {
        DateTimeOffset deadline = this._clock.Since(record.Id, record.Version) + this._settings.LengthOf(timer.Name);
        return TimeSpan.FromTicks(Math.Max(0, (deadline - this._clock.Now).Ticks));
    }

    private Scenario ScenarioFor(IRulesApplying rules, string scenarioId)
    {
        Scenario scenario = this._scenarios.Find(scenarioId);
        return scenario.RulesetId == rules.Id
            ? scenario
            : throw new InvalidScenarioException(
                $"The '{scenarioId}' scenario is for the '{scenario.RulesetId}' ruleset, not '{rules.Id}'."
            );
    }

    /// <summary>
    /// Each seat's controller, as planned: an outside bot named, invited, if it waits for invitations now and plays the
    /// game; any outside bot, one waiting now and playing it, at random, else one of the server's bots not otherwise
    /// seated, at random (the user's spec of 2026-12-09, points 5 and 6).
    /// </summary>
    /// <exception cref="InvalidGameSetupException">
    /// The plan has too few seats, or too many, or names one bot twice.
    /// </exception>
    /// <exception cref="UnknownBotException">A plan names no known bot.</exception>
    /// <exception cref="OutsideBotUnavailableException">An outside bot named is not waiting now.</exception>
    private async Task<ImmutableList<SeatController>> ControllersFor(
        GameState initial,
        IRulesApplying rules,
        ImmutableList<SeatPlan> seats,
        CancellationToken cancellationToken
    )
    {
        if (seats.Count != initial.Seats.Count)
        {
            throw new InvalidGameSetupException($"The game has {initial.Seats.Count} seats, not {seats.Count}.");
        }

        ImmutableList<string> named = [.. seats.Select(seat => seat.NamedOutsideBot).OfType<string>()];
        if (named.Distinct().Count() != named.Count)
        {
            throw new InvalidGameSetupException("An outside bot is named for two seats.");
        }

        // a bot benched or barred for misbehaving is never invited at random, still by name (BotConduct)
        ImmutableDictionary<PlayerId, Player> waiting =
            await this._players.ByIds(this._lobby.Available, cancellationToken);
        Queue<PlayerId> outside = new(
            waiting.Values
                .Where(bot =>
                    bot.Conduct.IsPickedAtRandom
                    && !named.Contains(bot.Id.Value)
                    && this._lobby.Plays(bot.Id, rules.Id, rules.GameId)
                )
                .Select(bot => bot.Id)
                .OrderBy(_ => Random.Shared.Next())
        );
        Queue<string> free = this.FreeBots(rules, [.. seats.Select(seat => seat.BotId).OfType<string>()]);
        List<SeatController> controllers = [];
        foreach (SeatPlan seat in seats)
        {
            controllers.Add(
                seat switch
                {
                    { NamedOutsideBot: { } bot } => new InvitedSeat(await this.Waiting(bot, rules, cancellationToken))
                    {
                        IsForPlayers = seat.IsForPlayers,
                        IsNamed = true,
                    },
                    { IsOutside: true } when outside.TryDequeue(out PlayerId bot) =>
                        new InvitedSeat(bot) { IsForPlayers = seat.IsForPlayers },
                    { IsOutside: true } when free.TryDequeue(out string? bot) =>
                        new BotSeat(bot) { IsForPlayers = seat.IsForPlayers },
                    { IsOutside: true } => new OpenSeat { IsForPlayers = seat.IsForPlayers },
                    _ => seat.ToController(this._bots),
                }
            );
        }

        return [.. controllers];
    }

    /// <summary>
    /// The outside bot of the id, if it is one, waiting for invitations now, and playing the game of
    /// <paramref name="rules"/> (<see cref="OutsideBotLobby.Plays"/>).
    /// </summary>
    /// <exception cref="OutsideBotUnavailableException">It is not.</exception>
    private async Task<PlayerId> Waiting(string bot, IRulesApplying rules, CancellationToken cancellationToken)
    {
        PlayerId id = new(bot);
        return this._lobby.IsAvailable(id)
            && this._lobby.Plays(id, rules.Id, rules.GameId)
            && await this._players.ById(id, cancellationToken) is { Owner: not null }
            ? id
            : throw new OutsideBotUnavailableException(bot);
    }

    private Task<Played> PlayBots(
        IRulesApplying rules,
        GameRecord record,
        Played played,
        CancellationToken cancellationToken,
        IDiceRolling? dice = null,
        int? steps = null
    ) =>
        DecisionLoop.PlayWhile(
            rules,
            played,
            this.DecidersOf(record),
            dice ?? this._dice,
            steps ?? this._settings.MaximumBotSteps,
            cancellationToken,
            PausesAt(record, rules)
        );

    /// <summary>
    /// Each seat's bot, told which seats people hold; null for a seat that is open or held by a person, and for
    /// every seat while the game waits for its seats to be taken.
    /// </summary>
    private Func<SeatId, IDeciding?> DecidersOf(GameRecord record)
    {
        if (record.IsWaiting)
        {
            return _ => null;
        }

        ImmutableHashSet<SeatId> people =
        [
            .. record.Controllers
                .Select((controller, seat) => (controller, seat))
                .Where(held => held.controller is HumanSeat)
                .Select(held => new SeatId(held.seat)),
        ];
        TimeSpan limit = ScenarioStart.BotTimeOf(record.Actions);
        return seat => record.Controllers[seat.Value].DeciderFrom(this._bots) is { } bot
            ? new TimeBound(
                new AmongPeople(new FillingArmies(bot), people),
                limit,
                this._gate,
                record.Id,
                record.Controllers[seat.Value] is BotSeat named ? named.BotId : $"seat {seat.Value}"
            )
            : null;
    }

    private async Task<GameRecord> Load(GameId id, CancellationToken cancellationToken) =>
        await this._store.Find(id, cancellationToken) ?? throw new GameNotFoundException(id);

    private async Task Save(GameRecord record, CancellationToken cancellationToken)
    {
        await this._store.Replace(record with { LastChanged = this._clock.Now }, cancellationToken);
        _ = await this.KeepDraft(record, cancellationToken);
        await this._notifier.GameChanged(record.Id, record.Version, cancellationToken);
    }

    /// <summary>
    /// Keeps in a drafted game's first action its armies as drafted, once its draft is over
    /// (<see cref="ScenarioStart.DraftKept"/>), so that it replays from them whatever the prices are after; whether it
    /// kept them now.
    /// </summary>
    private async Task<bool> KeepDraft(GameRecord record, CancellationToken cancellationToken)
    {
        if (this.Rulesets.FirstOrDefault(rules => rules.Id == record.RulesetId) is not { } offered)
        {
            return false;
        }

        ImmutableList<ActionDescriptor> kept = ScenarioStart.DraftKept(record.Actions, offered);
        if (kept == record.Actions)
        {
            return false;
        }

        await this._store.KeepDeal(record.Id, kept[0], cancellationToken);
        return true;
    }

    /// <summary>
    /// Keeps, once, in every drafted game whose draft is over, its armies as drafted, while the prices still let its
    /// picks replay; a game its rules no longer replay is left as it is. How many it kept.
    /// </summary>
    public async Task<int> KeepDrafts(CancellationToken cancellationToken)
    {
        int kept = 0;
        foreach (GameRecord record in await this._store.UnkeptDrafts(cancellationToken))
        {
            try
            {
                kept += await this.KeepDraft(record, cancellationToken) ? 1 : 0;
            }
            catch (Exception unreplayable) when (unreplayable is IllegalActionException
                or MalformedActionException
                or KeyNotFoundException
                or ArgumentException
                or InvalidOperationException)
            {
                // a pick the prices, or a piece the rules, no longer allow: nothing to keep it from
            }
        }

        return kept;
    }
}
