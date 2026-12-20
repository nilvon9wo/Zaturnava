using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

/// <summary>
/// A game server the pages can call: it answers with <see cref="View"/> (a two-by-two board, seat 0
/// to move), remembers what it was asked, and fails the next request with <see cref="Failure"/>.
/// </summary>
internal sealed class FakeGameServer : IGameServing
{
    public const string GameId = "game-0001";
    public const string Token = "secret";

    public static readonly ActionDto Pass = Action("pass");
    public static readonly ActionDto Forward = Action("move", (ActionArguments.From, 0), (ActionArguments.To, 1));
    public static readonly ActionDto Leap = Action("move", (ActionArguments.From, 0), (ActionArguments.To, 3));

    public static readonly GameViewDto SeatZeroToMove = new(
        GameId,
        "chaturaji-2027",
        "Chaturaji 2027",
        1,
        1,
        0,
        null,
        [.. Enumerable.Range(0, 4).Select(Cell)],
        [new PieceDto(0, "raja", "Raja", 0, 0)],
        [
            new SeatDto(0, "Black", 0, 0, "human", null, []),
            new SeatDto(1, "Yellow", 1, 5, "bot", "Random", [new PrisonerDto(7, "boat", "Boat", 0)]),
        ],
        [Pass, Forward, Leap],
        [],
        [],
        null,
        false,
        null,
        null,
        null,
        false
    );

    public GameViewDto View { get; set; } = SeatZeroToMove;

    private static readonly ImmutableList<string> SeatNames = ["Black", "Yellow", "Green", "Red"];

    public ImmutableList<GameSummaryDto> Games { get; set; } =
    [
        new(
            GameId,
            "chaturaji-2027",
            1,
            [1, 3],
            ["Ada", GameSummaryDto.Open, "random", GameSummaryDto.Open],
            12
        )
        {
            SeatNames = SeatNames,
        },
    ];

    /// <summary>How many games match in all, whatever the page; as many as <see cref="Games"/>, if unset.</summary>
    public int? Total { get; set; }

    /// <summary>What the games were last listed by; null, if by nothing.</summary>
    public GameListQuery? Listed { get; private set; }

    public Exception? Failure { get; set; }

    public ConcurrentQueue<string> Calls { get; } = new();

    public CreateGameRequest? Created { get; private set; }

    /// <summary>The rulesets the catalog offers after Chaturaji 2027: none, unless a test sets some.</summary>
    public ImmutableList<RulesetDto> MoreRulesets { get; set; } = [];

    /// <summary>Bots offered besides the five every catalog has: none, unless a test sets some.</summary>
    public ImmutableList<BotDto> MoreBots { get; set; } = [];

    /// <summary>Whether Chaturaji 2027 is a preview too, so that every game the catalog offers is one.</summary>
    public bool ArePreviewsOnly { get; set; }

    /// <summary>Whether Chaturaji 2027 is dealt, as if its armies were picked at random.</summary>
    public bool IsDealt { get; set; }

    /// <summary>
    /// Whether Chaturaji 2027's players may draft their armies, as if its armies were drafted, with 75 points each.
    /// </summary>
    public bool IsDraftable { get; set; }

    /// <summary>The most a drafted army may spend, if drafted: 600, unless set; none, a game with no limit.</summary>
    public int? DraftBudgetLimit { get; set; } = 600;

    /// <summary>The most starting points recommended, if drafted: 4, unless set; none, if unknown.</summary>
    public int? RecommendedStartingPoints { get; set; } = 4;

    /// <summary>The board Chaturaji 2027's creator may set to another size, as if they might; none, if unset.</summary>
    public BoardSizeDto? SizableBoard { get; set; }

    /// <summary>Whether Chaturaji 2027's creator may have pieces promote at the right-hand edge too.</summary>
    public bool MayPromoteAtSide { get; set; }

    /// <summary>Whether Chaturaji 2027's games roll dice, so that its creator may turn them off.</summary>
    public bool HasDice { get; set; }

    /// <summary>How many idle rounds end Chaturaji 2027's games unless set; null, if its creator may not.</summary>
    public int? IdleRounds { get; set; }

    /// <summary>How many of each army's rows are start rows in Chaturaji 2027's games; null, if none.</summary>
    public int? StartRows { get; set; }

    /// <summary>Whether Chaturaji 2027's pieces may call a leader face-off; not, unless set.</summary>
    public bool HasFaceOff { get; set; }

    /// <summary>What of Chaturaji 2027's terrain its creator may choose: nothing, unless a test sets some.</summary>
    public ImmutableList<TerrainAxisDto> TerrainAxes { get; set; } = [];

    /// <summary>The scenarios the catalog offers: none, unless a test sets some.</summary>
    public ImmutableList<ScenarioDto> Scenarios { get; set; } = [];

    public (string GameId, string Token, ActionDto Action)? Submitted { get; private set; }

    /// <summary>The player token the last seat was claimed with; null, if a guest's.</summary>
    public string? ClaimedAs { get; private set; }

    /// <summary>The nickname the last seat was claimed by; null, if none was given.</summary>
    public string? ClaimedBy { get; private set; }

    /// <summary>The alias token the last seat was claimed with; null, if none was given.</summary>
    public string? ClaimedWith { get; private set; }

    /// <summary>While set, the catalog is answered only once this is: a server slow to wake.</summary>
    public TaskCompletionSource<CatalogDto>? HeldCatalog { get; set; }

    public Task<CatalogDto> Catalog(CancellationToken cancellationToken) =>
        this.HeldCatalog?.Task ?? this.Answer(
            "catalog",
            new CatalogDto(
                [
                    new RulesetDto("chaturaji-2027", "Chaturaji 2027", 4)
                    {
                        Game = "chaturaji-2027",
                        GameName = "Chaturaji 2027",
                        SeatNames = SeatNames,
                        SeatTeams = [0, 1, 0, 1],
                        IsPreview = this.ArePreviewsOnly,
                        IsDealt = this.IsDealt,
                        IsDraftable = this.IsDraftable,
                        DraftBudget = this.IsDraftable ? 75 : null,
                        DraftBudgetLimit = this.IsDraftable ? this.DraftBudgetLimit : null,
                        RecommendedStartingPoints = this.IsDraftable ? this.RecommendedStartingPoints : null,
                        SizableBoard = this.SizableBoard,
                        MayPromoteAtSide = this.MayPromoteAtSide,
                        HasDice = this.HasDice,
                        IdleRounds = this.IdleRounds,
                        StartRows = this.StartRows,
                        HasFaceOff = this.HasFaceOff,
                        TerrainAxes = this.TerrainAxes,
                    },
                    .. this.MoreRulesets,
                ],
                [
                    new BotDto("random", "Random", "Any move.", UsesAi: false)
                    {
                        Ratings = Rated(1000),
                        TrueSkills = Skilled(11.6),
                        Grade = BotGrades.Easy,
                        Grades = Graded(BotGrades.Easy),
                    },
                    new BotDto("claude", "Claude", "Asks Claude.", UsesAi: true, IsPaid: true),
                    new BotDto("oracle", "Oracle", "Asks a model.", UsesAi: true)
                    {
                        Ratings = Rated(1400),
                        TrueSkills = Skilled(19.9),
                        Grade = BotGrades.Hard,
                        Grades = Graded(BotGrades.Hard),
                    },
                    new BotDto("midas", "Midas", "Greedy.", UsesAi: false)
                    {
                        Ratings = Rated(1100),
                        TrueSkills = Skilled(13.7),
                    },
                    new BotDto("solomon", "Solomon", "Fair.", UsesAi: false)
                    {
                        Ratings = Rated(1250),
                        TrueSkills = Skilled(16.8),
                        Grade = BotGrades.Hard,
                        Grades = Graded(BotGrades.Hard),
                    },
                    .. this.MoreBots,
                ]
            )
            {
                Scenarios = this.Scenarios,
            }
        );

    /// <summary>Each size the budgets were asked of, in order: "{ruleset} {width}x{height} {kingdom w}x{d}".</summary>
    public ConcurrentQueue<string> Budgeted { get; } = new();

    /// <summary>Fails the next request for a board's budgets, apart from <see cref="Failure"/>.</summary>
    public Exception? BudgetFailure { get; set; }

    /// <summary>While set, a board's budgets are answered only once this is: a server slow to work them out.</summary>
    public TaskCompletionSource<BoardBudgetDto>? HeldBudget { get; set; }

    /// <summary>
    /// What Chaturaji 2027 recommends on a board of the size asked, if sizable: unlike any simple scaling of its own,
    /// so that a page estimating them shows: the budget 100 more than the kingdom's cells, the most 50 times them, the
    /// starting points as many as its width.
    /// </summary>
    public Task<BoardBudgetDto> BoardBudget(
        [Required] string rulesetId,
        [Required] BoardSizeDto board,
        CancellationToken cancellationToken
    )
    {
        this.Budgeted.Enqueue(
            $"{rulesetId} {board.Width}x{board.Height} {board.KingdomWidth}x{board.KingdomDepth}"
        );
        if (this.HeldBudget is { } held)
        {
            return held.Task;
        }

        Exception? failure = this.BudgetFailure;
        this.BudgetFailure = null;
        int cells = board.KingdomWidth * board.KingdomDepth;
        return failure is null
            ? Task.FromResult(
                new BoardBudgetDto
                {
                    DraftBudget = 100 + cells,
                    DraftBudgetLimit = 50 * cells,
                    RecommendedStartingPoints = board.KingdomWidth,
                }
            )
            : Task.FromException<BoardBudgetDto>(failure);
    }

    /// <summary>A rating at Chaturaji 2027, the only ruleset this server offers.</summary>
    private static ImmutableDictionary<string, int> Rated(int rating) =>
        ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027", rating);

    /// <summary>The grade offered at Chaturaji 2027, as the server grades it from the ratings there.</summary>
    private static ImmutableDictionary<string, string> Graded(string grade) =>
        ImmutableDictionary<string, string>.Empty.Add("chaturaji-2027", grade);

    /// <summary>A TrueSkill rating at Chaturaji 2027, as the server counts it from the Elo there.</summary>
    private static ImmutableDictionary<string, double> Skilled(double skill) =>
        ImmutableDictionary<string, double>.Empty.Add("chaturaji-2027", skill);

    /// <summary>Each game's leaderboard, by the game's id: none, unless a test sets one.</summary>
    public ImmutableDictionary<string, ImmutableList<StandingDto>> Leaderboards { get; set; } = [];

    public Task<ImmutableList<StandingDto>> Leaderboard([Required] string game, CancellationToken cancellationToken) =>
        this.HeldLeaderboard?.Task ?? this.Answer($"leaderboard {game}", this.Leaderboards.GetValueOrDefault(game, []));

    /// <summary>While set, people's leaderboard is answered only once this is: standings slow to count.</summary>
    public TaskCompletionSource<ImmutableList<StandingDto>>? HeldLeaderboard { get; set; }

    /// <summary>While set, the games are listed only once this is: a list slow to come.</summary>
    public TaskCompletionSource<GamePageDto>? HeldList { get; set; }

    public ImmutableDictionary<string, ImmutableList<BotStandingDto>> BotLeaderboards { get; set; } = [];

    public Task<ImmutableList<BotStandingDto>> BotLeaderboard(
        [Required] string game,
        CancellationToken cancellationToken
    ) =>
        this.Answer($"bots {game}", this.BotLeaderboards.GetValueOrDefault(game, []));

    public Task<GamePageDto> List(GameListQuery? query, CancellationToken cancellationToken)
    {
        if (query?.Scenario == true)
        {
            // how many games started from scenarios there are, as the lobby asks before listing; never the failure
            // set for the listing after
            ImmutableList<GameSummaryDto> started = [.. this.Games.Where(game => game.IsScenario)];
            this.Calls.Enqueue("count-scenario-games");
            return Task.FromResult(new GamePageDto(started, started.Count, 1, 20));
        }

        this.Listed = query;
        return this.HeldList?.Task ?? this.Answer(
            "list",
            new GamePageDto(this.Games, this.Total ?? this.Games.Count, query?.Page ?? 1, query?.PageSize ?? 20)
        );
    }

    /// <summary>How many times every scenario game was asked to be let go of.</summary>
    public int ScenarioGamesRemoved { get; private set; }

    public Task<ScenarioGamesRemovedDto> RemoveScenarioGames(CancellationToken cancellationToken)
    {
        this.ScenarioGamesRemoved++;
        return this.Answer("remove scenario games", new ScenarioGamesRemovedDto(2));
    }

    public Task<GameCreatedDto> Create([Required] CreateGameRequest request, CancellationToken cancellationToken)
    {
        this.Created = request;
        return this.Answer("create", new GameCreatedDto(GameId));
    }

    public Task<GameViewDto> Get([Required] string gameId, string? token, CancellationToken cancellationToken) =>
        this.Answer("get " + gameId + (token is null ? string.Empty : " as " + token), this.View);

    public Task<GameHistoryDto> History([Required] string gameId, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The page asks for no history.");

    public Task<ImmutableList<GameHistoryDto>> Histories(int page, int pageSize, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The page asks for no histories.");

    public Task<GameViewDto> Advance(
        [Required] string gameId,
        int version,
        string? token,
        CancellationToken cancellationToken
    ) =>
        this.Answer(
            $"advance {gameId} {version.ToString(CultureInfo.InvariantCulture)}"
                + (token is null ? string.Empty : " as " + token),
            this.View
        );

    public Task<SeatClaimedDto> Claim(
        [Required] string gameId,
        int seat,
        string? playerToken,
        ClaimSeatRequest? claim,
        CancellationToken cancellationToken
    )
    {
        this.ClaimedAs = playerToken;
        this.ClaimedBy = claim?.Nickname;
        this.ClaimedWith = claim?.AliasToken;
        return this.Answer($"claim {gameId} {seat.ToString(CultureInfo.InvariantCulture)}", new SeatClaimedDto(Token));
    }

    public Task<GameViewDto> FillOpenSeats(
        [Required] string gameId,
        [Required] string token,
        CancellationToken cancellationToken
    ) =>
        this.Answer($"fill {gameId} {token}", this.View);

    public Task<GameViewDto> ReplaceAway(
        [Required] string gameId,
        [Required] string token,
        CancellationToken cancellationToken
    ) =>
        this.Answer($"replace {gameId} {token}", this.View);

    /// <summary>
    /// Each seat said anew to be held, in order: "{game} {seat} {token} {player token} {nickname} {alias token}".
    /// </summary>
    public ConcurrentQueue<string> Identified { get; } = new();

    public Task<SeatClaimedDto> TakeBack(
        [Required] string gameId,
        int seat,
        [Required] string playerToken,
        CancellationToken cancellationToken
    ) =>
        this.Answer(
            $"take back {gameId} {seat.ToString(CultureInfo.InvariantCulture)} {playerToken}",
            new SeatClaimedDto(Token)
        );

    public Task<SeatClaimedDto> TakeOver(
        [Required] string gameId,
        int seat,
        string? playerToken,
        ClaimSeatRequest? claim,
        CancellationToken cancellationToken
    ) =>
        this.Answer(
            $"take over {gameId} {seat.ToString(CultureInfo.InvariantCulture)} {playerToken} {claim?.Nickname}"
                + (claim?.AliasToken is { } alias ? " " + alias : string.Empty),
            new SeatClaimedDto(Token)
        );

    public Task Identify(
        [Required] string gameId,
        int seat,
        string? playerToken,
        [Required] IdentifySeatRequest request,
        CancellationToken cancellationToken
    )
    {
        string held = $"{gameId} {seat.ToString(CultureInfo.InvariantCulture)} {request.Token}";
        string alias = request.AliasToken is null ? string.Empty : " " + request.AliasToken;
        this.Identified.Enqueue($"{held} {playerToken} {request.Nickname}{alias}");
        return this.Answer("identify", true);
    }

    public Task<GameViewDto> Submit(
        [Required] string gameId,
        [Required] string token,
        [Required] ActionDto action,
        CancellationToken cancellationToken
    )
    {
        this.Submitted = (gameId, token, action);
        return this.Answer("submit", this.View);
    }

    /// <summary>What was said at the table: what a test sets, and what the page says, as seat 0.</summary>
    public ImmutableList<ChatMessageDto> Said { get; set; } = [];

    /// <summary>
    /// The talk's requests, apart from <see cref="Calls"/>, as a table makes them besides its game's; each
    /// "chat {after}" (with " watching" for no token) or "say {channel} {text}".
    /// </summary>
    public ConcurrentQueue<string> Talk { get; } = new();

    /// <summary>Fails the talk's next request, apart from <see cref="Failure"/>.</summary>
    public Exception? TalkFailure { get; set; }

    public Task<ImmutableList<ChatMessageDto>> Chat(
        [Required] string gameId,
        string? token,
        int after,
        CancellationToken cancellationToken
    ) =>
        this.Talked<ImmutableList<ChatMessageDto>>(
            $"chat {after.ToString(CultureInfo.InvariantCulture)}{(token is null ? " watching" : string.Empty)}",
            () => [.. this.Said.Where(message => message.Number > after)]
        );

    public Task<ChatMessageDto> Say(
        [Required] string gameId,
        [Required] string token,
        [Required] SayRequest request,
        CancellationToken cancellationToken
    ) =>
        this.Talked(
            $"say {request.Channel} {request.Text}",
            () =>
            {
                ChatMessageDto said =
                    new(this.Said.Count + 1, 0, request.Channel, request.Text, DateTimeOffset.UnixEpoch);
                this.Said = this.Said.Add(said);
                return said;
            }
        );

    /// <summary>The bug reports sent, each with its game and token, the earliest first.</summary>
    public ImmutableList<(string GameId, string Token, ReportBugRequest Request)> Reported { get; private set; } = [];

    /// <summary>
    /// Keeps the bug report, numbered, for a token standing for a player; none, for one standing for no one.
    /// </summary>
    public async Task<BugReportedDto?> ReportBug(
        [Required] string gameId,
        [Required] string token,
        [Required] ReportBugRequest request,
        CancellationToken cancellationToken
    )
    {
        if (this.ReportArriving is { } arriving)
        {
            await arriving;
        }

        return await this.Kept(gameId, token, request);
    }

    /// <summary>What a bug report waits for before it is kept: none, unless a test holds it on its way.</summary>
    public Task? ReportArriving { get; set; }

    private Task<BugReportedDto?> Kept(string gameId, string token, ReportBugRequest request) =>
        this.SignedIn<BugReportedDto?>(() =>
        {
            if (!this.Players.ContainsKey(token))
            {
                return null;
            }

            this.Reported = this.Reported.Add((gameId, token, request));
            return new BugReportedDto($"report-{this.Reported.Count.ToString(CultureInfo.InvariantCulture)}");
        });

    /// <summary>The services offered to sign in with: none, unless a test sets some.</summary>
    public ImmutableList<string> Providers { get; set; } = [];

    /// <summary>Who each player token stands for: no one, unless a test says.</summary>
    public ImmutableDictionary<string, PlayerDto> Players { get; set; } = [];

    /// <summary>Fails signing in's next request, apart from <see cref="Failure"/>.</summary>
    public Exception? SignInFailure { get; set; }

    public Task<ImmutableList<string>> SignInProviders(CancellationToken cancellationToken) =>
        this.SignedIn(() => this.Providers);

    public Task<PlayerDto?> Me([Required] string token, CancellationToken cancellationToken) =>
        this.SignedIn(() => this.Players.GetValueOrDefault(token));

    /// <summary>
    /// The games waiting for each player token's player to decide: none, unless a test says; null, for a token a test
    /// says stands for no one by now.
    /// </summary>
    public ImmutableDictionary<string, ImmutableList<AwaitedGameDto>?> Awaited { get; set; } = [];

    public Task<ImmutableList<AwaitedGameDto>?> Awaiting(
        [Required] string token,
        CancellationToken cancellationToken
    ) =>
        this.SignedIn(() => this.Awaited.TryGetValue(token, out ImmutableList<AwaitedGameDto>? games) ? games : []);

    public Task<PlayerDto?> Rename(
        [Required] string token,
        [Required] string name,
        CancellationToken cancellationToken
    ) =>
        this.SignedIn(() => this.Changed(token, player => player with { Name = name }));

    public Task<PlayerDto?> Prefer(
        [Required] string token,
        [Required] PreferRequest request,
        CancellationToken cancellationToken
    ) =>
        this.SignedIn(() =>
            this.Changed(
                token,
                player => player with { Preferences = player.Preferences.SetItem(request.Name, request.Value) }
            )
        );

    public Task<PlayerDto?> Describe(
        [Required] string token,
        [Required] DescribeRequest request,
        CancellationToken cancellationToken
    ) =>
        this.SignedIn(() =>
            this.Changed(
                token,
                player => player with
                {
                    Description = request.Description ?? string.Empty,
                    Shown = request.Shown ?? [],
                }
            )
        );

    public Task<string?> LinkCode([Required] string token, CancellationToken cancellationToken) =>
        this.SignedIn(() => this.Players.ContainsKey(token) ? "code-" + token : null);

    public Task<PlayerDto?> Unlink(
        [Required] string token,
        [Required] string provider,
        CancellationToken cancellationToken
    ) =>
        this.SignedIn(() =>
            this.Changed(token, player => player with { Services = player.Services?.Remove(provider) })
        );

    public Task<string?> AiToken([Required] string token, CancellationToken cancellationToken) =>
        this.SignedIn(() => this.Players.ContainsKey(token) ? "ai-" + token : null);

    /// <summary>The outside bots of every player signed in: none, unless a test sets or registers some.</summary>
    public ImmutableList<OutsideBotDto> OutsideBots { get; set; } = [];

    public Task<ImmutableList<OutsideBotDto>?> MyBots([Required] string token, CancellationToken cancellationToken) =>
        this.SignedIn(() => this.Players.ContainsKey(token) ? this.OutsideBots : null);

    public Task<OutsideBotDto?> RegisterBot(
        [Required] string token,
        [Required] string name,
        CancellationToken cancellationToken
    ) =>
        this.SignedIn(() =>
        {
            if (!this.Players.ContainsKey(token))
            {
                return null;
            }

            OutsideBotDto bot = new($"bot{this.OutsideBots.Count}", name);
            this.OutsideBots = this.OutsideBots.Add(bot);
            return bot with { Token = $"bot-{name}" };
        });

    public Task<string?> BotToken(
        [Required] string token,
        [Required] string botId,
        CancellationToken cancellationToken
    ) =>
        this.SignedIn(() =>
            this.Players.ContainsKey(token) && this.OutsideBots.Any(bot => bot.Id == botId)
                ? $"bot-again-{botId}"
                : null
        );

    public Task<bool> RemoveBot(
        [Required] string token,
        [Required] string botId,
        CancellationToken cancellationToken
    ) =>
        this.SignedIn(() =>
        {
            int before = this.OutsideBots.Count;
            this.OutsideBots = this.Players.ContainsKey(token)
                ? this.OutsideBots.RemoveAll(bot => bot.Id == botId)
                : this.OutsideBots;
            return this.OutsideBots.Count < before;
        });

    /// <summary>The outside bots waiting for invitations: none, unless a test sets some.</summary>
    public ImmutableList<WaitingBotDto> Waiting { get; set; } = [];

    public Task<ImmutableList<WaitingBotDto>> WaitingBots(CancellationToken cancellationToken) =>
        Task.FromResult(this.Waiting);

    /// <summary>The profiles anyone may see, by player id: none, unless a test sets some.</summary>
    public ImmutableDictionary<string, ProfileDto> Profiles { get; set; } = [];

    public Task<ProfileDto?> Profile([Required] string playerId, CancellationToken cancellationToken) =>
        this.SignedIn(() => this.Profiles.GetValueOrDefault(playerId));

    /// <summary>Each player token signed out or deleted, in order: "out {token}", "delete {token}".</summary>
    public ConcurrentQueue<string> LetGo { get; } = new();

    public Task SignOut([Required] string token, CancellationToken cancellationToken) =>
        this.SignedIn(() =>
        {
            this.LetGo.Enqueue("out " + token);
            this.Players = this.Players.Remove(token);
            return true;
        });

    public Task<bool> DeleteMe([Required] string token, CancellationToken cancellationToken) =>
        this.SignedIn(() =>
        {
            this.LetGo.Enqueue("delete " + token);
            bool isKnown = this.Players.ContainsKey(token);
            this.Players = this.Players.Remove(token);
            return isKnown;
        });

    /// <summary>The aliases guests hold, by the token they hold each by: none, unless taken.</summary>
    public ImmutableDictionary<string, string> Aliases { get; set; } = [];

    /// <summary>The names someone else goes by: taking one gives it as "name 2".</summary>
    public ImmutableHashSet<string> TakenNames { get; set; } = [];

    public Task<GuestAliasDto> TakeAlias(string? alias, string? token, CancellationToken cancellationToken) =>
        this.SignedIn(() =>
        {
            string holder = token ?? $"alias-{(this.Aliases.Count + 1).ToString(CultureInfo.InvariantCulture)}";
            string wanted = string.IsNullOrWhiteSpace(alias) ? "Guest" : alias.Trim();
            string free = this.TakenNames.Contains(wanted) ? $"{wanted} 2" : wanted;
            this.Aliases = this.Aliases.SetItem(holder, free);
            return new GuestAliasDto(free, holder);
        });

    public Task<GuestAliasDto?> MyAlias([Required] string token, CancellationToken cancellationToken) =>
        this.SignedIn(() =>
            this.Aliases.TryGetValue(token, out string? alias) ? new GuestAliasDto(alias, token) : null
        );

    /// <summary>The player the token stands for, changed, and kept so; none, if it stands for no one.</summary>
    private PlayerDto? Changed(string token, Func<PlayerDto, PlayerDto> change)
    {
        if (this.Players.GetValueOrDefault(token) is not { } player)
        {
            return null;
        }

        PlayerDto changed = change(player);
        this.Players = this.Players.SetItem(token, changed);
        return changed;
    }

    private Task<T> SignedIn<T>(Func<T> answer)
    {
        Exception? failure = this.SignInFailure;
        this.SignInFailure = null;
        return failure is null ? Task.FromResult(answer()) : Task.FromException<T>(failure);
    }

    private Task<T> Talked<T>(string call, Func<T> answer)
    {
        this.Talk.Enqueue(call);
        Exception? failure = this.TalkFailure;
        this.TalkFailure = null;
        return failure is null ? Task.FromResult(answer()) : Task.FromException<T>(failure);
    }

    /// <summary>Black's Boat, held by Yellow, escaping to <paramref name="home"/>.</summary>
    public static ActionDto Escape(int home) =>
        Action("escape", (ActionArguments.Home, home), ("piece", 7)) with
        {
            Label = $"Escape Black's Boat, held by Yellow, to {home}",
            Choice = "Escape Black's Boat, held by Yellow",
            Coming = new PrisonerDto(7, "boat", "Boat", 0),
        };

    private static ActionDto Action(string kind, params (string Name, int Cell)[] cells) =>
        new(
            kind,
            cells.Select(cell => (cell.Name, Value: cell.Cell.ToString(CultureInfo.InvariantCulture)))
                .Append((Name: ActionArguments.Actor, Value: "0"))
                .ToImmutableSortedDictionary(argument => argument.Name, argument => argument.Value)
        );

    private Task<T> Answer<T>(string call, T answer)
    {
        this.Calls.Enqueue(call);
        Exception? failure = this.Failure;
        this.Failure = null;
        return failure is null ? Task.FromResult(answer) : Task.FromException<T>(failure);
    }

    /// <summary>Cell <paramref name="id"/> of a two-by-two board; cell 1 is seat 1's throne.</summary>
    private static CellDto Cell(int id) =>
        new(id, id % 2, Math.DivRem(id, 2).Quotient, "square", id == 1 ? 1 : null, $"c{id}");
}
