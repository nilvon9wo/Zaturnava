using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Mcp.Test;

/// <summary>
/// A game server behind the tools: it answers every request with a fixed reply, remembers the last
/// request that carried data, and fails the next request with <see cref="Failure"/>.
/// </summary>
internal sealed class StubGameServer : IGameServing
{
    public const string GameId = "g1";
    public const string Token = "secret";
    private const int GameHistoryFormat = 1;

    public static readonly GameViewDto View =
        new(
            GameId,
            "chaturaji-2027",
            "Chaturaji 2027",
            3,
            2,
            0,
            null,
            [],
            [],
            [],
            [],
            [],
            [],
            null,
            false,
            null,
            null,
            null,
            false
        );

    public static readonly ChatMessageDto Said =
        new(1, 0, ChatChannels.Team, "Hold the left.", DateTimeOffset.UnixEpoch);

    public Exception? Failure { get; set; }

    public object? Received { get; private set; }

    public Task<CatalogDto> Catalog(CancellationToken cancellationToken) =>
        this.Answer(
            new CatalogDto(
                [new RulesetDto("chaturaji-2027", "Chaturaji 2027", 4)],
                [new BotDto("random", "Random", "Any move.", UsesAi: false)]
            )
        );

    public Task<BoardBudgetDto> BoardBudget(
        [Required] string rulesetId,
        [Required] BoardSizeDto board,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools create games at the budgets they are told.");

    public Task<ImmutableList<StandingDto>> Leaderboard([Required] string game, CancellationToken cancellationToken) =>
        this.Answer(ImmutableList<StandingDto>.Empty, game);

    public Task<ImmutableList<BotStandingDto>> BotLeaderboard(
        [Required] string game,
        CancellationToken cancellationToken
    ) =>
        this.Answer(ImmutableList<BotStandingDto>.Empty, game);

    public Task<GamePageDto> List(GameListQuery? query, CancellationToken cancellationToken) =>
        this.Answer(
            new GamePageDto(
                [new GameSummaryDto(GameId, "chaturaji-2027", 1, [0], [GameSummaryDto.Open, "random"], 0)],
                1,
                1,
                20
            ),
            query
        );

    public Task<ScenarioGamesRemovedDto> RemoveScenarioGames(CancellationToken cancellationToken) =>
        throw new NotSupportedException("No tool removes scenario games.");

    public Task<GameCreatedDto> Create([Required] CreateGameRequest request, CancellationToken cancellationToken) =>
        this.Answer(new GameCreatedDto(GameId), request);

    public Task<GameViewDto> Get([Required] string gameId, string? token, CancellationToken cancellationToken) =>
        this.Answer(View, token is null ? gameId : (gameId, token));

    public Task<GameHistoryDto> History([Required] string gameId, CancellationToken cancellationToken) =>
        this.Answer(
            new GameHistoryDto(
                GameHistoryFormat,
                GameId,
                "chaturaji-2027",
                [new HistorySeatDto(0, "Black", 0, "random", 3)],
                [],
                new HistoryOutcomeDto([0], "agreement", "every player agreed to end it, so points decide")
            ),
            gameId
        );

    public Task<ImmutableList<GameHistoryDto>> Histories(int page, int pageSize, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools offer no histories in bulk.");

    public Task<GameViewDto> Advance(
        [Required] string gameId,
        int version,
        string? token,
        CancellationToken cancellationToken
    ) =>
        this.Answer(View, token is null ? (gameId, version) : (gameId, version, token));

    public Task<SeatClaimedDto> Claim(
        [Required] string gameId,
        int seat,
        string? playerToken,
        ClaimSeatRequest? claim,
        CancellationToken cancellationToken
    ) =>
        this.Answer(new SeatClaimedDto(Token), (gameId, seat, playerToken, claim));

    public Task<GameViewDto> FillOpenSeats(
        [Required] string gameId,
        [Required] string token,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools leave open seats to people, or to whoever created the game.");

    public Task<GameViewDto> ReplaceAway(
        [Required] string gameId,
        [Required] string token,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools leave replacing a player to the people at the table.");

    public Task<ImmutableList<AwaitedGameDto>?> Awaiting(
        [Required] string token,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools play the games they are given.");

    public Task<SeatClaimedDto> TakeBack(
        [Required] string gameId,
        int seat,
        [Required] string playerToken,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools play the seats they claim, and take none back.");

    public Task<SeatClaimedDto> TakeOver(
        [Required] string gameId,
        int seat,
        string? playerToken,
        ClaimSeatRequest? claim,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools play the seats they claim, and take none over.");

    public Task Identify(
        [Required] string gameId,
        int seat,
        string? playerToken,
        [Required] IdentifySeatRequest request,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools say who holds a seat only as they claim it.");

    public Task<GameViewDto> Submit(
        [Required] string gameId,
        [Required] string token,
        [Required] ActionDto action,
        CancellationToken cancellationToken
    ) =>
        this.Answer(View, (gameId, token, action));

    public Task<ImmutableList<ChatMessageDto>> Chat(
        [Required] string gameId,
        string? token,
        int after,
        CancellationToken cancellationToken
    ) =>
        this.Answer(ImmutableList.Create(Said), (gameId, token, after));

    public Task<ImmutableList<string>> SignInProviders(CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<PlayerDto?> Me([Required] string token, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<PlayerDto?> Rename(
        [Required] string token,
        [Required] string name,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<PlayerDto?> Prefer(
        [Required] string token,
        [Required] PreferRequest request,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<PlayerDto?> Describe(
        [Required] string token,
        [Required] DescribeRequest request,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<string?> LinkCode([Required] string token, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<PlayerDto?> Unlink(
        [Required] string token,
        [Required] string provider,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<string?> AiToken([Required] string token, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<ImmutableList<OutsideBotDto>?> MyBots([Required] string token, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools register no bots.");

    public Task<OutsideBotDto?> RegisterBot(
        [Required] string token,
        [Required] string name,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools register no bots.");

    public Task<string?> BotToken(
        [Required] string token,
        [Required] string botId,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools register no bots.");

    public Task<bool> RemoveBot(
        [Required] string token,
        [Required] string botId,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools register no bots.");

    public Task<ImmutableList<WaitingBotDto>> WaitingBots(CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools list no outside bots.");

    public Task<ProfileDto?> Profile([Required] string playerId, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools show no profiles.");

    public Task SignOut([Required] string token, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<bool> DeleteMe([Required] string token, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools sign no one in.");

    public Task<BugReportedDto?> ReportBug(
        [Required] string gameId,
        [Required] string token,
        [Required] ReportBugRequest request,
        CancellationToken cancellationToken
    ) =>
        throw new NotSupportedException("The tools report no bugs.");

    public Task<GuestAliasDto> TakeAlias(string? alias, string? token, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools take no aliases.");

    public Task<GuestAliasDto?> MyAlias([Required] string token, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The tools take no aliases.");

    public Task<ChatMessageDto> Say(
        [Required] string gameId,
        [Required] string token,
        [Required] SayRequest request,
        CancellationToken cancellationToken
    ) =>
        this.Answer(Said, (gameId, token, request));

    private Task<T> Answer<T>(T answer, object? received = null)
    {
        this.Received = received ?? this.Received;
        Exception? failure = this.Failure;
        this.Failure = null;
        return failure is null ? Task.FromResult(answer) : Task.FromException<T>(failure);
    }
}
