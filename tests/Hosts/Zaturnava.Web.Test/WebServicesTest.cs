using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Net.NowhereAtAll.Zaturnava.Client;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

public sealed class WebServicesTest
{
    private const string Page = "https://games.example/zaturnava/";

    [Fact]
    public void AddZaturnavaWeb_WhenAServerIsConfigured_CallsIt()
    {
        // Arrange
        IConfiguration configuration = Configuration(
            (WebServices.ServerUrlKey, "https://zaturnava.example/"),
            (WebServices.PollSecondsKey, "5"),
            (WebServices.BotPaceSecondsKey, "1.5"),
            (WebServices.LobbyRefreshSecondsKey, "60")
        );

        // Act
        using ServiceProvider services =
            new ServiceCollection().AddZaturnavaWeb(configuration, Page).BuildServiceProvider();

        // Assert
        Assert.Equal(
            (
                "https://zaturnava.example/",
                new TableSettings(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(1)),
                new LobbySettings(TimeSpan.FromSeconds(60)),
                typeof(HttpGameClient)
            ),
            (
                services.GetRequiredService<HttpClient>().BaseAddress?.ToString(),
                services.GetRequiredService<TableSettings>(),
                services.GetRequiredService<LobbySettings>(),
                services.GetRequiredService<IGameServing>().GetType()
            )
        );
    }

    [Fact]
    public void AddZaturnavaWeb_WhenNothingIsConfigured_CallsThePagesOwnSiteEveryTwoSecondsAndPacesBotsGently()
    {
        // Arrange
        IConfiguration configuration = Configuration();

        // Act
        using ServiceProvider services =
            new ServiceCollection().AddZaturnavaWeb(configuration, Page).BuildServiceProvider();

        // Assert - the lobby's list, every 30 seconds
        Assert.Equal(
            (
                Page,
                new TableSettings(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(0.9), TimeSpan.FromSeconds(1)),
                new LobbySettings(TimeSpan.FromSeconds(30))
            ),
            (
                services.GetRequiredService<HttpClient>().BaseAddress?.ToString(),
                services.GetRequiredService<TableSettings>(),
                services.GetRequiredService<LobbySettings>()
            )
        );
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(setting => KeyValuePair.Create(setting.Key, (string?)setting.Value)))
            .Build();
}
