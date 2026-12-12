using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Server.Composition;

namespace Net.NowhereAtAll.Zaturnava.Server.Test;

/// <summary>
/// How strictly outside bots are held to good conduct, from the server's configuration (the user, 2026-12-12: so that
/// it may be changed through environment settings, without changing the code): as proposed at the usual server, as
/// configured at <see cref="StrictConductServer"/>.
/// </summary>
public sealed class BotConductSettingsTest(ZaturnavaServer server, StrictConductServer strict)
    : IClassFixture<ZaturnavaServer>, IClassFixture<StrictConductServer>
{
    [Fact]
    public void Conduct_WhenNotConfigured_IsAsProposed()
    {
        // Arrange
        IServiceProvider services = server.Services;

        // Act
        BotConductSettings conduct = services.GetRequiredService<BotConductSettings>();

        // Assert
        Assert.Equal(
            (BotConductSettings.Default, BotConductSettings.Default),
            (conduct, services.GetRequiredService<GameServiceSettings>().Conduct)
        );
    }

    [Fact]
    public void Conduct_WhenConfigured_TakesEachNumberGiven()
    {
        // Arrange
        IServiceProvider services = strict.Services;

        // Act
        BotConductSettings conduct = services.GetRequiredService<BotConductSettings>();

        // Assert
        Assert.Equal(
            new BotConductSettings
            {
                StrikesToBench = 1,
                ReliableToReturn = 5,
                BenchingsToBar = 4,
                BenchingsToBarAtRandom = 1,
                MostKept = 7,
                RefusalsPerStrike = 2,
            },
            conduct
        );
    }
}

/// <summary>The server, holding outside bots to good conduct more strictly than proposed.</summary>
public sealed class StrictConductServer : ZaturnavaServer
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        _ = builder
            .UseSetting($"{ZaturnavaServices.ConductKey}:StrikesToBench", "1")
            .UseSetting($"{ZaturnavaServices.ConductKey}:ReliableToReturn", "5")
            .UseSetting($"{ZaturnavaServices.ConductKey}:BenchingsToBar", "4")
            .UseSetting($"{ZaturnavaServices.ConductKey}:BenchingsToBarAtRandom", "1")
            .UseSetting($"{ZaturnavaServices.ConductKey}:MostKept", "7")
            .UseSetting($"{ZaturnavaServices.ConductKey}:RefusalsPerStrike", "2");
    }
}
