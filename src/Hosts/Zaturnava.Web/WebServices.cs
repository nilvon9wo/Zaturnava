using Net.NowhereAtAll.Zaturnava.Client;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web;

/// <summary>
/// What the page is wired to: which game server (wwwroot/appsettings*.json, so the server can move
/// without rebuilding the page), how often a table looks for other players' moves, how fast bots
/// play, and how often the lobby lists the games again.
/// </summary>
internal static class WebServices
{
    public const string ServerUrlKey = "Server:Url";
    public const string PollSecondsKey = "Table:PollSeconds";
    public const string BotPaceSecondsKey = "Table:BotPaceSeconds";
    public const double DefaultPollSeconds = 2;
    public const double DefaultBotPaceSeconds = 0.9;
    public const string LobbyRefreshSecondsKey = "Lobby:RefreshSeconds";
    public const double DefaultLobbyRefreshSeconds = 30;

    private static readonly TimeSpan CountdownStep = TimeSpan.FromSeconds(1);

    public static IServiceCollection AddZaturnavaWeb(
        this IServiceCollection services,
        IConfiguration configuration,
        string pageAddress
    ) =>
        services.AddZaturnavaWeb(configuration, new Uri(configuration[ServerUrlKey] ?? pageAddress));

    private static IServiceCollection AddZaturnavaWeb(
        this IServiceCollection services,
        IConfiguration configuration,
        Uri server
    ) =>
        services
            .AddSingleton(new ServerAddress(server))
            .AddSingleton(new HttpClient { BaseAddress = server })
            .AddSingleton<IGameServing, HttpGameClient>()
            .AddSingleton<Browser>()
            .AddSingleton<LobbyMemory>()
            .AddSingleton(TimeProvider.System)
            .AddSingleton(
                new TableSettings(
                    TimeSpan.FromSeconds(configuration.GetValue(PollSecondsKey, DefaultPollSeconds)),
                    TimeSpan.FromSeconds(configuration.GetValue(BotPaceSecondsKey, DefaultBotPaceSeconds)),
                    CountdownStep
                )
            )
            .AddSingleton(
                new LobbySettings(
                    TimeSpan.FromSeconds(configuration.GetValue(LobbyRefreshSecondsKey, DefaultLobbyRefreshSeconds))
                )
            );
}
