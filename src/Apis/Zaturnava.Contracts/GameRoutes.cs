using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// Where each request goes, relative to the server's base address, and how a seat's token is sent:
/// as <c>Authorization: Bearer {token}</c>.
/// </summary>
public static class GameRoutes
{
    public const string Catalog = "api/catalog";
    public const string Games = "api/games";

    /// <summary>The rulesets by id (<see cref="RulesetDto.Id"/>).</summary>
    public const string Rulesets = "api/rulesets";

    /// <summary>The last segment of <see cref="BoardBudget"/>.</summary>
    public const string BudgetSegment = "budget";

    /// <summary>
    /// What the ruleset recommends on a board of <paramref name="board"/>'s size (<see cref="BoardBudgetDto"/>); a
    /// ruleset not played at that size, or at any but its own, refuses.
    /// </summary>
    public static string BoardBudget([Required] string rulesetId, [Required] BoardSizeDto board) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{Rulesets}/{Uri.EscapeDataString(rulesetId)}/{BudgetSegment}?width={board.Width}"
                + $"&height={board.Height}&kingdomWidth={board.KingdomWidth}&kingdomDepth={board.KingdomDepth}"
        );

    /// <summary>
    /// The games started from scenarios, on a development server; deleted, all are let go of
    /// (<see cref="ScenarioGamesRemovedDto"/>). A server offering no scenarios refuses.
    /// </summary>
    public const string ScenarioGames = "api/scenario-games";

    /// <summary>
    /// The histories of a page of the finished games, as <c>api/games?over=true</c> pages them
    /// (<see cref="HistoryPage"/>): the first 20, if no page is asked for.
    /// </summary>
    public const string Histories = "api/history";

    /// <summary>
    /// The histories of page <paramref name="page"/> (from 1) of the finished games, <paramref name="pageSize"/> to a
    /// page (at most 100), the newest change first.
    /// </summary>
    public static string HistoryPage(int page, int pageSize) =>
        $"{Histories}?page={page.ToString(CultureInfo.InvariantCulture)}"
        + $"&pageSize={pageSize.ToString(CultureInfo.InvariantCulture)}";
    public const string TokenScheme = "Bearer";

    /// <summary>The names of the services a person may sign in with here; none, if none is set up.</summary>
    public const string SignInProviders = "api/signin";

    /// <summary>
    /// Who the bearer of a player's token (<see cref="SignedInDto"/>) is; deleted, their account is forgotten.
    /// </summary>
    public const string Me = "api/players/me";

    /// <summary>The session a player's token is; deleted, the player is signed out, and the token is no more.</summary>
    public const string Session = Me + "/session";

    /// <summary>Where a player asks for a code to link another service with (<see cref="LinkCodeDto"/>).</summary>
    public const string LinkCode = Me + "/link-code";

    /// <summary>The services a player may sign in with (<see cref="Login"/>).</summary>
    public const string Logins = Me + "/logins";

    /// <summary>Where a player asks for a token an AI may play for them with (<see cref="AiTokenDto"/>).</summary>
    public const string AiToken = Me + "/ai-token";

    /// <summary>
    /// The outside bots a player registered (<see cref="OutsideBotDto"/>); posted to
    /// (<see cref="RegisterBotRequest"/>), one more.
    /// </summary>
    public const string MyBots = Me + "/bots";

    /// <summary>A player's outside bot; deleted, it is forgotten, its standings with it.</summary>
    public static string MyBot([Required] string botId) => $"{MyBots}/{Uri.EscapeDataString(botId)}";

    /// <summary>Where a player asks for another token for their outside bot (<see cref="OutsideBotDto"/>).</summary>
    public static string MyBotToken([Required] string botId) => $"{MyBot(botId)}/token";

    /// <summary>
    /// The seats the bearer of an outside bot's token is invited to take (<see cref="InvitationDto"/>): asking, the bot
    /// says it is waiting for invitations. With <c>?wait=</c> seconds, up to 50, the request is held open until an
    /// invitation comes; a bot waiting asks again as each is answered. Asked too eagerly, <c>429</c>.
    /// </summary>
    public const string Invitations = Me + "/invitations";

    /// <summary>
    /// The header with which the answer to <see cref="Invitations"/> tells a bot penalized for misbehaving so:
    /// <c>benched</c>, left out of random selection until it finishes enough games reliably; <c>barred</c>, for good
    /// (<see cref="ConductDto"/>). Absent, for a bot in good standing.
    /// </summary>
    public const string ConductHeader = "Zaturnava-Conduct";

    /// <summary>
    /// The outside bots waiting for invitations now, by name (<see cref="WaitingBotDto"/>), for a new game to name.
    /// </summary>
    public const string WaitingBots = "api/outside-bots";

    /// <summary>
    /// <see cref="Invitations"/>, the request held open up to <paramref name="wait"/> seconds; to the
    /// <paramref name="games"/> the bot plays, each a game's id or a ruleset's (every game, if none).
    /// </summary>
    public static string InvitationsWaiting(int wait, IEnumerable<string>? games = null) =>
        $"{Invitations}?wait={wait.ToString(CultureInfo.InvariantCulture)}"
        + (games?.ToList() is { Count: > 0 } played
            ? $"&games={Uri.EscapeDataString(string.Join(',', played))}"
            : string.Empty);

    /// <summary>
    /// The games waiting for the bearer of a player's token to decide, at a seat they play themselves, the one that
    /// changed earliest first (<see cref="AwaitedGameDto"/>).
    /// </summary>
    public const string Awaiting = Me + "/awaiting";

    /// <summary>Where a player keeps one of the page's settings (<see cref="PreferRequest"/>).</summary>
    public const string Preferences = Me + "/preferences";

    /// <summary>Where a player says what their profile shows anyone (<see cref="DescribeRequest"/>).</summary>
    public const string MyProfile = Me + "/profile";

    /// <summary>The players by id: each one's profile, as anyone may see it.</summary>
    public const string Players = "api/players";

    /// <summary>
    /// Where a guest takes an alias for their visit (<see cref="TakeAliasRequest"/>, <see cref="GuestAliasDto"/>), no
    /// one else's, sending the token of the one they hold, if any.
    /// </summary>
    public const string Aliases = "api/aliases";

    /// <summary>The alias the bearer of an alias's token holds, renewed by asking; none, if it has lapsed.</summary>
    public const string MyAlias = Aliases + "/mine";

    /// <summary>The players standing highest at each game (<see cref="StandingDto"/>).</summary>
    public const string Leaderboards = "api/leaderboards";

    /// <summary>The players standing highest at a game, any size, by its id (<see cref="RulesetDto.Game"/>).</summary>
    public static string Leaderboard([Required] string game) => $"{Leaderboards}/{Uri.EscapeDataString(game)}";

    /// <summary>The server's bots standing highest at a game, any size (<see cref="BotStandingDto"/>).</summary>
    public static string BotLeaderboard([Required] string game) => $"{Leaderboard(game)}/{BotsSegment}";

    /// <summary>The last segment of <see cref="BotLeaderboard"/>.</summary>
    public const string BotsSegment = "bots";

    /// <summary>A player's profile, as anyone may see it (<see cref="ProfileDto"/>).</summary>
    public static string Profile([Required] string playerId) => $"{Players}/{Uri.EscapeDataString(playerId)}";

    /// <summary>A player's login with a service; deleted, they may no longer sign in with it.</summary>
    public static string Login([Required] string provider) => $"{Logins}/{Uri.EscapeDataString(provider)}";

    /// <summary>
    /// Where a page sends a person, in a window of its own, to sign in with a service; once they have, that
    /// window posts a <see cref="SignedInDto"/> to the page, if its origin is one the server serves, and closes.
    /// With a <paramref name="link"/> code (<see cref="LinkCodeDto"/>), the service is linked to the player who asked
    /// for the code, who is signed in.
    /// </summary>
    public static string SignIn([Required] string provider, [Required] string origin, string? link = null) =>
        $"signin/{Uri.EscapeDataString(provider)}?origin={Uri.EscapeDataString(origin)}"
            + (link is null ? string.Empty : $"&link={Uri.EscapeDataString(link)}");

    public static string Game([Required] string gameId) => $"{Games}/{Uri.EscapeDataString(gameId)}";

    public static string Seat([Required] string gameId, int seat) =>
        $"{Game(gameId)}/seats/{seat.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Where a signed-in player takes back the seat they claimed, from any device, for a new token.</summary>
    public static string TakeBack([Required] string gameId, int seat) => $"{Seat(gameId, seat)}/take-back";

    /// <summary>Where a signed-in player takes over the seat a bot plays, for a token of their own.</summary>
    public static string TakeOver([Required] string gameId, int seat) => $"{Seat(gameId, seat)}/take-over";

    public static string Actions([Required] string gameId) => $"{Game(gameId)}/actions";

    public static string Advance([Required] string gameId) => $"{Game(gameId)}/advance";

    /// <summary>Where a player waiting for others to take a game's open seats has bots take them instead.</summary>
    public static string Fill([Required] string gameId) => $"{Game(gameId)}/fill";

    /// <summary>Where a player has a bot take the seat of one away, for the rest of the game.</summary>
    public static string Replace([Required] string gameId) => $"{Game(gameId)}/replace";

    public static string History([Required] string gameId) => $"{Game(gameId)}/history";

    /// <summary>Where to say something at a game's table.</summary>
    public static string Chat([Required] string gameId) => $"{Game(gameId)}/chat";

    /// <summary>
    /// Where a signed-in player reports that something at a game may be going wrong (<see cref="ReportBugRequest"/>,
    /// <see cref="BugReportedDto"/>).
    /// </summary>
    public static string BugReports([Required] string gameId) => $"{Game(gameId)}/bug-reports";

    /// <summary>
    /// Every bug report kept (<see cref="BugReportDto"/>), the earliest first, as they are posted as issues on the
    /// project's public GitHub (the user's request of 2026-12-02); who sent each is not told.
    /// </summary>
    public const string AllBugReports = "api/bug-reports";

    /// <summary>A bug report kept, read back by its id (<see cref="BugReportDto"/>).</summary>
    public static string BugReport([Required] string id) => $"{AllBugReports}/{id}";

    /// <summary>What was said at a game's table after message number <paramref name="after"/>.</summary>
    public static string Chat([Required] string gameId, int after) =>
        $"{Chat(gameId)}?after={after.ToString(CultureInfo.InvariantCulture)}";
}
