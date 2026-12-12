using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Hosting;
using Net.NowhereAtAll.Zaturnava.Server.Composition;

namespace Net.NowhereAtAll.Zaturnava.Server.Endpoints;

/// <summary>
/// Signing in, in a window the page opens (<see cref="GameRoutes.SignIn"/>): the person is sent to the service,
/// comes back here, and is signed in as a player; the window then posts the player's token to the page, only if
/// the page's origin is one the server serves (<see cref="IPageHosting"/>), and closes.
/// </summary>
internal static class SignInEndpoints
{
    /// <summary>Where the window comes back to once the service has vouched for the person.</summary>
    public const string Done = "signin/done";

    /// <summary>What the sign-in carries through the service: the code to link it with, if it was given one.</summary>
    public const string LinkItem = "link";

    public static IEndpointRouteBuilder MapSignIn(this IEndpointRouteBuilder routes)
    {
        _ = routes.MapGet(GameRoutes.SignInProviders, (SignInProviders providers) => providers.Names);
        _ = routes.MapGet("signin/{provider}", Challenge);
        _ = routes.MapGet(Done, Finish);
        _ = routes.MapGet(GameRoutes.Me, Me);
        _ = routes.MapGet(GameRoutes.Awaiting, Awaiting);
        _ = routes.MapPut(GameRoutes.Me, Rename);
        _ = routes.MapPut(GameRoutes.Preferences, Prefer);
        _ = routes.MapPut(GameRoutes.MyProfile, Describe);
        _ = routes.MapDelete(GameRoutes.Me, Delete);
        _ = routes.MapDelete(GameRoutes.Session, SignOut);
        _ = routes.MapPost(GameRoutes.LinkCode, LinkCode);
        _ = routes.MapDelete(GameRoutes.Logins + "/{provider}", Unlink);
        _ = routes.MapPost(GameRoutes.AiToken, AiToken);
        _ = routes.MapGet(GameRoutes.MyBots, MyBots);
        _ = routes.MapPost(GameRoutes.MyBots, RegisterBot);
        _ = routes.MapPost(GameRoutes.MyBots + "/{botId}/token", BotToken);
        _ = routes.MapDelete(GameRoutes.MyBots + "/{botId}", RemoveBot);
        _ = routes.MapGet(GameRoutes.Invitations, Invitations);
        _ = routes.MapGet(GameRoutes.WaitingBots, WaitingBots);
        _ = routes.MapGet(GameRoutes.Players + "/{playerId}", Profile);
        _ = routes.MapPost(GameRoutes.Aliases, TakeAlias);
        _ = routes.MapGet(GameRoutes.MyAlias, MyAlias);
        return routes;
    }

    /// <summary>A guest's alias for their visit, held by the token sent, if one is, else by a new one.</summary>
    private static async Task<Ok<GuestAliasDto>> TakeAlias(
        TakeAliasRequest taking,
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        GuestAlias taken = await players.TakeAlias(taking.Alias, SeatToken.OrNull(request), cancellationToken);
        return TypedResults.Ok(new GuestAliasDto(taken.Alias, taken.Token));
    }

    /// <summary>The alias the token holds, renewed; unauthorized, if it holds none now.</summary>
    private static Results<Ok<GuestAliasDto>, UnauthorizedHttpResult> MyAlias(
        HttpRequest request,
        PlayerService players
    ) =>
        SeatToken.OrNull(request) is { } token && players.RenewAlias(token) is { } held
            ? TypedResults.Ok(new GuestAliasDto(held.Alias, held.Token))
            : TypedResults.Unauthorized();

    /// <summary>The player as the API shows them: the services they may sign in with in the order linked.</summary>
    public static PlayerDto ToDto(Player player) =>
        new(player.Id.Value, player.Name, [.. player.Logins.Select(login => login.Provider).Distinct()])
        {
            Preferences = player.Preferences,
            Description = player.Description,
            Shown = player.ShownServices,
        };

    /// <summary>
    /// The player whose login it is signed in; or, with a <paramref name="link"/> code, the login linked to the
    /// player the code was issued to, who is signed in. A sign-in carried through a service's cookie brings back an
    /// empty code, not none, if it was given none.
    /// </summary>
    public static Task<SignedIn> SignInOrLink(
        PlayerService players,
        Login login,
        string? name,
        string? link,
        CancellationToken cancellationToken
    ) =>
        string.IsNullOrEmpty(link)
            ? players.SignIn(login, name, cancellationToken)
            : players.Link(link, login, cancellationToken);

    private static Results<ChallengeHttpResult, NotFound, BadRequest> Challenge(
        string provider,
        string origin,
        string? link,
        HttpRequest request,
        SignInProviders providers,
        IPageHosting page
    ) =>
        (providers.Names.Contains(provider), page.Origins.Contains(origin)) switch
        {
            (false, _) => TypedResults.NotFound(),
            (_, false) => TypedResults.BadRequest(),
            _ => TypedResults.Challenge(
                new AuthenticationProperties(new Dictionary<string, string?> { [LinkItem] = link })
                {
                    RedirectUri = $"{request.PathBase}/{Done}?origin={Uri.EscapeDataString(origin)}",
                },
                [provider]
            ),
        };

    private static async Task<Results<ContentHttpResult, BadRequest, UnauthorizedHttpResult>> Finish(
        string origin,
        HttpContext context,
        IPageHosting page,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        if (!page.Origins.Contains(origin))
        {
            return TypedResults.BadRequest();
        }

        AuthenticateResult external = await context.AuthenticateAsync(SignInServices.ExternalScheme);
        if (external.Ticket is not { } ticket
            || ticket.Principal.FindFirst(ClaimTypes.NameIdentifier) is not { } identifier)
        {
            return TypedResults.Unauthorized();
        }

        await context.SignOutAsync(SignInServices.ExternalScheme);
        try
        {
            SignedIn signedIn = await SignInOrLink(
                players,
                new Login(identifier.Issuer, identifier.Value),
                ticket.Principal.FindFirst(ClaimTypes.Name)?.Value,
                ticket.Properties.GetString(LinkItem),
                cancellationToken
            );
            SignedInDto posted = new(signedIn.Token, signedIn.Player.Name);
            return TypedResults.Content(Posting(posted, origin), "text/html");
        }
        catch (GameRequestException refused)
        {
            return TypedResults.Content(Refused(refused.Message), "text/html");
        }
    }

    private static async Task<Results<Ok<PlayerDto>, UnauthorizedHttpResult>> Me(
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token && await players.Find(token, cancellationToken) is { } player
            ? TypedResults.Ok(ToDto(player))
            : TypedResults.Unauthorized();

    /// <summary>The games waiting for the player the token stands for to decide, each as a lobby lists it.</summary>
    private static async Task<Results<Ok<ImmutableList<AwaitedGameDto>>, UnauthorizedHttpResult>> Awaiting(
        HttpRequest request,
        PlayerService players,
        GameService games,
        CancellationToken cancellationToken
    )
    {
        if (
            SeatToken.OrNull(request) is not { } token
            || await players.Find(token, cancellationToken) is not { } player
        )
        {
            return TypedResults.Unauthorized();
        }

        ImmutableList<AwaitedGame> awaited = await games.Awaiting(player.Id, cancellationToken);
        ImmutableDictionary<HumanSeat, string> names =
            await players.NamesOf(awaited.SelectMany(game => game.Record.Controllers), cancellationToken);
        ImmutableDictionary<string, IRulesApplying> rulesets = games.Rulesets.ToImmutableDictionary(rules => rules.Id);
        return TypedResults.Ok<ImmutableList<AwaitedGameDto>>(
            [
                .. awaited.Select(game => new AwaitedGameDto(
                    GameViews.SummaryOf(GameListing.Of(game.Record), rulesets[game.Record.RulesetId], names),
                    game.Seat.Value
                )),
            ]
        );
    }

    private static async Task<Results<Ok<PlayerDto>, UnauthorizedHttpResult>> Rename(
        RenameRequest renaming,
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token
        && await players.Rename(token, renaming.Name, cancellationToken) is { } player
            ? TypedResults.Ok(ToDto(player))
            : TypedResults.Unauthorized();

    /// <summary>Keeps one of the page's settings for the player the token stands for.</summary>
    private static async Task<Results<Ok<PlayerDto>, UnauthorizedHttpResult>> Prefer(
        PreferRequest preferring,
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token
        && await players.Prefer(token, preferring.Name, preferring.Value, cancellationToken) is { } player
            ? TypedResults.Ok(ToDto(player))
            : TypedResults.Unauthorized();

    /// <summary>Says what the profile of the player the token stands for shows anyone.</summary>
    private static async Task<Results<Ok<PlayerDto>, UnauthorizedHttpResult>> Describe(
        DescribeRequest describing,
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token
        && await players.Describe(token, describing.Description, describing.Shown, cancellationToken) is { } player
            ? TypedResults.Ok(ToDto(player))
            : TypedResults.Unauthorized();

    private static async Task<Results<Ok<LinkCodeDto>, UnauthorizedHttpResult>> LinkCode(
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token && await players.LinkCode(token, cancellationToken) is { } code
            ? TypedResults.Ok(new LinkCodeDto(code))
            : TypedResults.Unauthorized();

    private static async Task<Results<Ok<PlayerDto>, UnauthorizedHttpResult>> Unlink(
        string provider,
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token
        && await players.Unlink(token, provider, cancellationToken) is { } player
            ? TypedResults.Ok(ToDto(player))
            : TypedResults.Unauthorized();

    private static async Task<Results<Ok<AiTokenDto>, UnauthorizedHttpResult>> AiToken(
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token && await players.AiToken(token, cancellationToken) is { } issued
            ? TypedResults.Ok(new AiTokenDto(issued))
            : TypedResults.Unauthorized();

    /// <summary>The outside bots the player the token stands for has registered, by name.</summary>
    private static async Task<Results<Ok<ImmutableList<OutsideBotDto>>, UnauthorizedHttpResult>> MyBots(
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token && await players.Find(token, cancellationToken) is not null
            ? TypedResults.Ok<ImmutableList<OutsideBotDto>>(
                [
                    .. (await players.Bots(token, cancellationToken)).Select(bot =>
                        new OutsideBotDto(bot.Id.Value, bot.Name) { Conduct = ConductOf(bot.Conduct) }
                    ),
                ]
            )
            : TypedResults.Unauthorized();

    /// <summary>Registers an outside bot for the player the token stands for, and gives its token.</summary>
    private static async Task<Results<Ok<OutsideBotDto>, UnauthorizedHttpResult>> RegisterBot(
        RegisterBotRequest registering,
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token
        && await players.RegisterBot(token, registering.Name, cancellationToken) is { } bot
            ? TypedResults.Ok(new OutsideBotDto(bot.Player.Id.Value, bot.Player.Name) { Token = bot.Token })
            : TypedResults.Unauthorized();

    /// <summary>Another token for the player's outside bot; refused, if it is not theirs.</summary>
    private static async Task<Results<Ok<OutsideBotDto>, UnauthorizedHttpResult>> BotToken(
        string botId,
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token
        && await players.BotToken(token, new PlayerId(botId), cancellationToken) is { } issued
            ? TypedResults.Ok(new OutsideBotDto(botId, string.Empty) { Token = issued })
            : TypedResults.Unauthorized();

    /// <summary>
    /// The seats the outside bot the token stands for is invited to take, the request held open up to
    /// <paramref name="wait"/> seconds for one (at most <see cref="OutsideBotLobby.LongestWait"/>); asking, it says
    /// it waits for invitations, to the <paramref name="games"/> it plays, comma-separated, each a game's id or a
    /// ruleset's (every game, if none). Refused, for any other token; too many requests, if the bot asks too eagerly,
    /// or too many wait already, so that it tries again later (<see cref="OutsideBotLobby"/>).
    /// </summary>
    private static async Task<Results<Ok<ImmutableList<InvitationDto>>, UnauthorizedHttpResult, StatusCodeHttpResult>>
        Invitations(
            int? wait,
            string? games,
            HttpRequest request,
            PlayerService players,
            GameService service,
            CancellationToken cancellationToken
        )
    {
        if (SeatToken.OrNull(request) is not { } token
            || !PlayerService.IsBotToken(token)
            || await players.Find(token, cancellationToken) is not { Owner: not null } bot)
        {
            return TypedResults.Unauthorized();
        }

        ImmutableHashSet<string> played =
        [
            .. (games ?? string.Empty).Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            ),
        ];
        // a bot that hangs up while waiting cancels the wait: the host takes that for the client gone
        ImmutableList<Invitation>? invitations =
            await service.Invitations(bot.Id, TimeSpan.FromSeconds(wait ?? 0), played, cancellationToken);
        // a bot penalized for misbehaving is told so each time it asks (the user's spec of 2026-12-10, point 9)
        if (!bot.Conduct.IsPickedAtRandom)
        {
            request.HttpContext.Response.Headers[GameRoutes.ConductHeader] =
                bot.Conduct.IsBarred ? "barred" : "benched";
        }

        if (invitations is null)
        {
            request.HttpContext.Response.Headers.RetryAfter =
                ((int)OutsideBotLobby.ShortestGap.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            return TypedResults.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        return TypedResults.Ok<ImmutableList<InvitationDto>>(
            [
                .. invitations.Select(invitation =>
                    new InvitationDto(invitation.Game.Value, invitation.Seat.Value, invitation.RulesetId)
                ),
            ]
        );
    }

    /// <summary>How an outside bot has behaved, as its owner is shown it.</summary>
    private static ConductDto ConductOf(BotConduct conduct) =>
        new(
            conduct.Strikes,
            conduct.Benchings,
            conduct.IsBenched,
            conduct.Reliable,
            conduct.IsBarred,
            [.. conduct.Events.Select(happened => new ConductEventDto(happened.At, happened.Kind, happened.Game))]
        );

    /// <summary>
    /// The outside bots waiting for invitations now, by name, each with its owner's name and the games it plays.
    /// </summary>
    private static async Task<Ok<ImmutableList<WaitingBotDto>>> WaitingBots(
        GameService games,
        CancellationToken cancellationToken
    ) =>
        TypedResults.Ok<ImmutableList<WaitingBotDto>>(
            [
                .. (await games.WaitingBots(cancellationToken)).Select(waiting =>
                    new WaitingBotDto(waiting.Bot.Id.Value, waiting.Bot.Name, waiting.Owner)
                    {
                        Games = [.. waiting.Games.Order(StringComparer.Ordinal)],
                    }
                ),
            ]
        );

    /// <summary>Forgets the player's outside bot; refused, if it is not theirs.</summary>
    private static async Task<Results<NoContent, UnauthorizedHttpResult>> RemoveBot(
        string botId,
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token && await players.RemoveBot(token, new PlayerId(botId), cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.Unauthorized();

    /// <summary>The player as anyone may see them: their name, description and the services they show.</summary>
    private static async Task<Results<Ok<ProfileDto>, NotFound>> Profile(
        string playerId,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        await players.Profile(new PlayerId(playerId), cancellationToken) is { } player
            ? TypedResults.Ok(
                new ProfileDto(player.Id.Value, player.Name)
                {
                    Description = player.Description,
                    Services = player.ShownServices,
                }
            )
            : TypedResults.NotFound();

    /// <summary>Forgets the player the token stands for, and everything that says who they were.</summary>
    private static async Task<Results<NoContent, UnauthorizedHttpResult>> Delete(
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } token && await players.Delete(token, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.Unauthorized();

    /// <summary>Lets the token's session go, whether or not it still stood for anyone.</summary>
    private static async Task<Results<NoContent, UnauthorizedHttpResult>> SignOut(
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        if (SeatToken.OrNull(request) is not { } token)
        {
            return TypedResults.Unauthorized();
        }

        await players.SignOut(token, cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// A page that posts <paramref name="signedIn"/> to the window that opened it, if that window's page is at
    /// <paramref name="origin"/>, and closes. Both are written as JSON, which escapes anything that could end the
    /// script.
    /// </summary>
    private static string Posting(SignedInDto signedIn, string origin)
    {
        string name = WebUtility.HtmlEncode(signedIn.Name);
        string message = JsonSerializer.Serialize(signedIn, JsonSerializerOptions.Web);
        string target = JsonSerializer.Serialize(origin);
        return $$"""
            <!doctype html>
            <html lang="en">
            <meta charset="utf-8">
            <title>Signed in</title>
            <p>Signed in as {{name}}. This window should close by itself.</p>
            <script>
            window.opener?.postMessage({{message}}, {{target}});
            window.close();
            </script>
            </html>
            """;
    }

    /// <summary>A page that says why signing in was refused, and leaves the window open to be read.</summary>
    private static string Refused(string why) =>
        $$"""
            <!doctype html>
            <html lang="en">
            <meta charset="utf-8">
            <title>Not signed in</title>
            <p>{{WebUtility.HtmlEncode(why)}} Close this window to go back.</p>
            </html>
            """;
}
