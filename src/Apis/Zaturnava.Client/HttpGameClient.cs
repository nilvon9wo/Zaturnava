using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Client;

/// <summary>
/// A game server reached over HTTP. <paramref name="http"/> carries the server's base address, so
/// which server (on this machine, at any host) is the caller's configuration, never this class's.
/// </summary>
/// <remarks>
/// A refusal the contracts know (<see cref="RefusalStatus"/>) becomes a
/// <see cref="GameRequestRefusedException"/> with the server's explanation; any other failure, an
/// <see cref="HttpRequestException"/>.
/// </remarks>
public sealed class HttpGameClient(HttpClient http) : IGameServing
{
    private static readonly JsonSerializerOptions Wire = JsonSerializerOptions.Web;

    private readonly HttpClient _http = http;

    public Task<CatalogDto> Catalog(CancellationToken cancellationToken) =>
        this.Send<CatalogDto>(HttpMethod.Get, GameRoutes.Catalog, null, null, cancellationToken);

    public Task<BoardBudgetDto> BoardBudget(
        [Required] string rulesetId,
        [Required] BoardSizeDto board,
        CancellationToken cancellationToken
    ) =>
        this.Send<BoardBudgetDto>(
            HttpMethod.Get,
            GameRoutes.BoardBudget(rulesetId, board),
            null,
            null,
            cancellationToken
        );

    public Task<ImmutableList<StandingDto>> Leaderboard([Required] string game, CancellationToken cancellationToken) =>
        this.Send<ImmutableList<StandingDto>>(
            HttpMethod.Get,
            GameRoutes.Leaderboard(game),
            null,
            null,
            cancellationToken
        );

    public Task<ImmutableList<BotStandingDto>> BotLeaderboard(
        [Required] string game,
        CancellationToken cancellationToken
    ) =>
        this.Send<ImmutableList<BotStandingDto>>(
            HttpMethod.Get,
            GameRoutes.BotLeaderboard(game),
            null,
            null,
            cancellationToken
        );

    public Task<GamePageDto> List(GameListQuery? query, CancellationToken cancellationToken) =>
        this.Send<GamePageDto>(
            HttpMethod.Get,
            GameRoutes.Games + (query?.QueryString() ?? string.Empty),
            null,
            null,
            cancellationToken
        );

    public Task<ImmutableList<WaitingBotDto>> WaitingBots(CancellationToken cancellationToken) =>
        this.Send<ImmutableList<WaitingBotDto>>(HttpMethod.Get, GameRoutes.WaitingBots, null, null, cancellationToken);

    public Task<ScenarioGamesRemovedDto> RemoveScenarioGames(CancellationToken cancellationToken) =>
        this.Send<ScenarioGamesRemovedDto>(HttpMethod.Delete, GameRoutes.ScenarioGames, null, null, cancellationToken);

    public Task<GameCreatedDto> Create([Required] CreateGameRequest request, CancellationToken cancellationToken) =>
        this.Send<GameCreatedDto>(HttpMethod.Post, GameRoutes.Games, request, null, cancellationToken);

    public Task<GameViewDto> Get([Required] string gameId, CancellationToken cancellationToken) =>
        this.Get(gameId, null, cancellationToken);

    public Task<GameViewDto> Get([Required] string gameId, string? token, CancellationToken cancellationToken) =>
        this.Send<GameViewDto>(HttpMethod.Get, GameRoutes.Game(gameId), null, token, cancellationToken);

    public Task<GameHistoryDto> History([Required] string gameId, CancellationToken cancellationToken) =>
        this.Send<GameHistoryDto>(HttpMethod.Get, GameRoutes.History(gameId), null, null, cancellationToken);

    public Task<ImmutableList<GameHistoryDto>> Histories(int page, int pageSize, CancellationToken cancellationToken) =>
        this.Send<ImmutableList<GameHistoryDto>>(
            HttpMethod.Get,
            GameRoutes.HistoryPage(page, pageSize),
            null,
            null,
            cancellationToken
        );

    public Task<GameViewDto> Advance([Required] string gameId, int version, CancellationToken cancellationToken) =>
        this.Advance(gameId, version, null, cancellationToken);

    public Task<GameViewDto> Advance(
        [Required] string gameId,
        int version,
        string? token,
        CancellationToken cancellationToken
    ) =>
        this.Send<GameViewDto>(
            HttpMethod.Post,
            GameRoutes.Advance(gameId),
            new AdvanceRequest(version),
            token,
            cancellationToken
        );

    public Task<SeatClaimedDto> Claim(
        [Required] string gameId,
        int seat,
        string? playerToken,
        ClaimSeatRequest? claim,
        CancellationToken cancellationToken
    ) =>
        this.Send<SeatClaimedDto>(
            HttpMethod.Post,
            GameRoutes.Seat(gameId, seat),
            claim,
            playerToken,
            cancellationToken
        );

    public async Task Identify(
        [Required] string gameId,
        int seat,
        string? playerToken,
        [Required] IdentifySeatRequest request,
        CancellationToken cancellationToken
    )
    {
        using HttpResponseMessage response =
            await this.Exchange(HttpMethod.Put, GameRoutes.Seat(gameId, seat), request, playerToken, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await Refused(response, cancellationToken);
        }
    }

    public Task<SeatClaimedDto> TakeBack(
        [Required] string gameId,
        int seat,
        [Required] string playerToken,
        CancellationToken cancellationToken
    ) =>
        this.Send<SeatClaimedDto>(
            HttpMethod.Post,
            GameRoutes.TakeBack(gameId, seat),
            null,
            playerToken,
            cancellationToken
        );

    public Task<SeatClaimedDto> TakeOver(
        [Required] string gameId,
        int seat,
        string? playerToken,
        ClaimSeatRequest? claim,
        CancellationToken cancellationToken
    ) =>
        this.Send<SeatClaimedDto>(
            HttpMethod.Post,
            GameRoutes.TakeOver(gameId, seat),
            claim,
            playerToken,
            cancellationToken
        );

    public Task<GameViewDto> FillOpenSeats(
        [Required] string gameId,
        [Required] string token,
        CancellationToken cancellationToken
    ) =>
        this.Send<GameViewDto>(HttpMethod.Post, GameRoutes.Fill(gameId), null, token, cancellationToken);

    public Task<GameViewDto> ReplaceAway(
        [Required] string gameId,
        [Required] string token,
        CancellationToken cancellationToken
    ) =>
        this.Send<GameViewDto>(HttpMethod.Post, GameRoutes.Replace(gameId), null, token, cancellationToken);

    public Task<GameViewDto> Submit(
        [Required] string gameId,
        [Required] string token,
        [Required] ActionDto action,
        CancellationToken cancellationToken
    ) =>
        this.Send<GameViewDto>(HttpMethod.Post, GameRoutes.Actions(gameId), action, token, cancellationToken);

    public Task<ImmutableList<ChatMessageDto>> Chat(
        [Required] string gameId,
        string? token,
        int after,
        CancellationToken cancellationToken
    ) =>
        this.Send<ImmutableList<ChatMessageDto>>(
            HttpMethod.Get,
            GameRoutes.Chat(gameId, after),
            null,
            token,
            cancellationToken
        );

    public Task<ChatMessageDto> Say(
        [Required] string gameId,
        [Required] string token,
        [Required] SayRequest request,
        CancellationToken cancellationToken
    ) =>
        this.Send<ChatMessageDto>(HttpMethod.Post, GameRoutes.Chat(gameId), request, token, cancellationToken);

    public Task<BugReportedDto?> ReportBug(
        [Required] string gameId,
        [Required] string token,
        [Required] ReportBugRequest request,
        CancellationToken cancellationToken
    ) =>
        this.IfSomeone<BugReportedDto>(
            HttpMethod.Post,
            GameRoutes.BugReports(gameId),
            request,
            token,
            cancellationToken
        );

    public Task<ImmutableList<string>> SignInProviders(CancellationToken cancellationToken) =>
        this.Send<ImmutableList<string>>(HttpMethod.Get, GameRoutes.SignInProviders, null, null, cancellationToken);

    public Task<PlayerDto?> Me([Required] string token, CancellationToken cancellationToken) =>
        this.IfSomeone<PlayerDto>(HttpMethod.Get, GameRoutes.Me, null, token, cancellationToken);

    public Task<ImmutableList<AwaitedGameDto>?> Awaiting(
        [Required] string token,
        CancellationToken cancellationToken
    ) =>
        this.IfSomeone<ImmutableList<AwaitedGameDto>>(
            HttpMethod.Get,
            GameRoutes.Awaiting,
            null,
            token,
            cancellationToken
        );

    public Task<PlayerDto?> Rename(
        [Required] string token,
        [Required] string name,
        CancellationToken cancellationToken
    ) =>
        this.IfSomeone<PlayerDto>(HttpMethod.Put, GameRoutes.Me, new RenameRequest(name), token, cancellationToken);

    public Task<PlayerDto?> Prefer(
        [Required] string token,
        [Required] PreferRequest request,
        CancellationToken cancellationToken
    ) =>
        this.IfSomeone<PlayerDto>(HttpMethod.Put, GameRoutes.Preferences, request, token, cancellationToken);

    public Task<PlayerDto?> Describe(
        [Required] string token,
        [Required] DescribeRequest request,
        CancellationToken cancellationToken
    ) =>
        this.IfSomeone<PlayerDto>(HttpMethod.Put, GameRoutes.MyProfile, request, token, cancellationToken);

    public async Task<string?> LinkCode([Required] string token, CancellationToken cancellationToken) =>
        (await this.IfSomeone<LinkCodeDto>(HttpMethod.Post, GameRoutes.LinkCode, null, token, cancellationToken))
            ?.Code;

    public Task<PlayerDto?> Unlink(
        [Required] string token,
        [Required] string provider,
        CancellationToken cancellationToken
    ) =>
        this.IfSomeone<PlayerDto>(HttpMethod.Delete, GameRoutes.Login(provider), null, token, cancellationToken);

    public async Task<string?> AiToken([Required] string token, CancellationToken cancellationToken) =>
        (await this.IfSomeone<AiTokenDto>(HttpMethod.Post, GameRoutes.AiToken, null, token, cancellationToken))
            ?.Token;

    public Task<ImmutableList<OutsideBotDto>?> MyBots([Required] string token, CancellationToken cancellationToken) =>
        this.IfSomeone<ImmutableList<OutsideBotDto>>(HttpMethod.Get, GameRoutes.MyBots, null, token, cancellationToken);

    public Task<OutsideBotDto?> RegisterBot(
        [Required] string token,
        [Required] string name,
        CancellationToken cancellationToken
    ) =>
        this.IfSomeone<OutsideBotDto>(
            HttpMethod.Post,
            GameRoutes.MyBots,
            new RegisterBotRequest(name),
            token,
            cancellationToken
        );

    public async Task<string?> BotToken(
        [Required] string token,
        [Required] string botId,
        CancellationToken cancellationToken
    ) =>
        (await this.IfSomeone<OutsideBotDto>(
            HttpMethod.Post,
            GameRoutes.MyBotToken(botId),
            null,
            token,
            cancellationToken
        ))?.Token;

    public async Task<bool> RemoveBot(
        [Required] string token,
        [Required] string botId,
        CancellationToken cancellationToken
    )
    {
        using HttpResponseMessage response =
            await this.Exchange(HttpMethod.Delete, GameRoutes.MyBot(botId), null, token, cancellationToken);
        return await StoodForSomeone(response, cancellationToken);
    }

    /// <summary>
    /// The seats the outside bot whose token <paramref name="token"/> is, is invited to take, waiting up to
    /// <paramref name="wait"/> seconds for one; none, if the token is not an outside bot's. Asking, the bot says it
    /// waits for invitations.
    /// </summary>
    public Task<ImmutableList<InvitationDto>?> Invitations(
        [Required] string token,
        int wait,
        CancellationToken cancellationToken
    ) =>
        this.Invitations(token, wait, [], cancellationToken);

    /// <summary>
    /// The seats the outside bot is invited to (<see cref="Invitations(string, int, CancellationToken)"/>), to the
    /// <paramref name="games"/> it plays alone, each a game's id or a ruleset's (every game, if none).
    /// </summary>
    public Task<ImmutableList<InvitationDto>?> Invitations(
        [Required] string token,
        int wait,
        ImmutableList<string> games,
        CancellationToken cancellationToken
    ) =>
        this.IfSomeone<ImmutableList<InvitationDto>>(
            HttpMethod.Get,
            GameRoutes.InvitationsWaiting(wait, games),
            null,
            token,
            cancellationToken
        );

    public async Task<ProfileDto?> Profile([Required] string playerId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await this.Exchange(HttpMethod.Get, GameRoutes.Profile(playerId), null, null, cancellationToken);
        return response.StatusCode == HttpStatusCode.NotFound
            ? null
            : await Outcome<ProfileDto>(response, cancellationToken);
    }

    public async Task SignOut([Required] string token, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await this.Exchange(HttpMethod.Delete, GameRoutes.Session, null, token, cancellationToken);
        _ = await StoodForSomeone(response, cancellationToken);
    }

    public Task<GuestAliasDto> TakeAlias(string? alias, string? token, CancellationToken cancellationToken) =>
        this.Send<GuestAliasDto>(
            HttpMethod.Post,
            GameRoutes.Aliases,
            new TakeAliasRequest(alias),
            token,
            cancellationToken
        );

    public Task<GuestAliasDto?> MyAlias([Required] string token, CancellationToken cancellationToken) =>
        this.IfSomeone<GuestAliasDto>(HttpMethod.Get, GameRoutes.MyAlias, null, token, cancellationToken);

    public async Task<bool> DeleteMe([Required] string token, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response =
            await this.Exchange(HttpMethod.Delete, GameRoutes.Me, null, token, cancellationToken);
        return await StoodForSomeone(response, cancellationToken);
    }

    /// <summary>For a request sent with a player's token: true on success, false if it stood for no one.</summary>
    private static async Task<bool> StoodForSomeone(
        HttpResponseMessage response,
        CancellationToken cancellationToken
    ) =>
        response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => false,
            _ when response.IsSuccessStatusCode => true,
            _ => throw await Refused(response, cancellationToken),
        };

    /// <summary>For a request sent with a player's token: its answer; none, if the token stood for no one.</summary>
    private async Task<T?> IfSomeone<T>(
        HttpMethod method,
        string route,
        object? body,
        string token,
        CancellationToken cancellationToken
    )
        where T : class
    {
        using HttpResponseMessage response = await this.Exchange(method, route, body, token, cancellationToken);
        return response.StatusCode == HttpStatusCode.Unauthorized
            ? null
            : await Outcome<T>(response, cancellationToken);
    }

    private async Task<T> Send<T>(
        HttpMethod method,
        string route,
        object? body,
        string? token,
        CancellationToken cancellationToken
    )
    {
        using HttpResponseMessage response = await this.Exchange(method, route, body, token, cancellationToken);
        return await Outcome<T>(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> Exchange(
        HttpMethod method,
        string route,
        object? body,
        string? token,
        CancellationToken cancellationToken
    )
    {
        using HttpRequestMessage request = new(method, route);
        request.Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: Wire);
        request.Headers.Authorization = token is null
            ? null
            : new AuthenticationHeaderValue(GameRoutes.TokenScheme, token);
        return await this._http.SendAsync(request, cancellationToken);
    }

    private static async Task<T> Outcome<T>(HttpResponseMessage response, CancellationToken cancellationToken) =>
        response.IsSuccessStatusCode
            ? await Read<T>(response, cancellationToken)
            : throw await Refused(response, cancellationToken);

    private static async Task<T> Read<T>(HttpResponseMessage response, CancellationToken cancellationToken) =>
        await response.Content.ReadFromJsonAsync<T>(Wire, cancellationToken)
        ?? throw new HttpRequestException($"The game server sent no {typeof(T).Name}.");

    private static async Task<Exception> Refused(HttpResponseMessage response, CancellationToken cancellationToken) =>
        RefusalStatus.RefusalOf((int)response.StatusCode) is { } refusal
            ? await Explained(refusal, response, cancellationToken)
            : new HttpRequestException(
                $"The game server answered {(int)response.StatusCode} ({response.ReasonPhrase}).",
                null,
                response.StatusCode
            );

    /// <summary>
    /// The refusal, with what its problem says: why, for a person; and, for an action refused, why for a client, the
    /// game's version now and the actions the seat may take now (issue 769).
    /// </summary>
    private static async Task<GameRequestRefusedException> Explained(
        Refusal refusal,
        HttpResponseMessage response,
        CancellationToken cancellationToken
    )
    {
        Problem? problem = await response.Content.ReadFromJsonAsync<Problem>(Wire, cancellationToken);
        return new GameRequestRefusedException(
            refusal,
            problem?.Detail ?? $"The game server refused the request ({(int)response.StatusCode})."
        )
        {
            Reason = problem?.Reason,
            Version = problem?.Version,
            LegalActions = problem?.LegalActions ?? [],
        };
    }
}

/// <summary>
/// The part of an RFC 9457 problem the client reads: what went wrong, for a person; and, for an action refused, why,
/// the game's version now and the actions the seat may take now.
/// </summary>
file sealed record Problem(string? Detail, string? Reason, int? Version, ImmutableList<ActionDto>? LegalActions);
