using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Reports;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Client;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Server.Composition;

namespace Net.NowhereAtAll.Zaturnava.Server.Test;

/// <summary>
/// Bots late to move reported by the server itself (the user, 2027-01-01: "create a high priority bug report"), at a
/// server that looks for them every few hundredths of a second (<see cref="QuickLatenessServer"/>).
/// </summary>
public sealed class LatenessReportTest(QuickLatenessServer server) : IClassFixture<QuickLatenessServer>
{
    private readonly HttpGameClient _client = server.GameClient();
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Look_WhenABotWasLateInAGameGoingOnAnHour_ReportsItThoughAnotherGameIsGone()
    {
        // Arrange - a game going on, a bot in it late two hours ago; and a game no longer kept, late too, whose report
        // fails, the look going on regardless
        GameCreatedDto created = await this._client.Create(
            new CreateGameRequest(ZaturnavaServer.Chaturaji2027, [null, null, null, null]),
            this._cancellation
        );
        GameId id = new(created.GameId);
        Lateness lateness = server.Services.GetRequiredService<GameGate>().Lateness;
        DateTimeOffset at = DateTimeOffset.UtcNow.AddHours(-2);
        Decided late = new(
            new GameId("gone"),
            "slow",
            TimeSpan.FromSeconds(41),
            TimeSpan.FromSeconds(30),
            true,
            TimeSpan.Zero,
            0,
            at
        );

        // Act
        lateness.Record(late);
        lateness.Record(late with { Game = id });

        // Assert
        Assert.True(await this.Eventually(async () => (await this.Reports()).Any(report => report.Game == id)));
    }

    private async Task<IReadOnlyList<BugReport>> Reports()
    {
        using IServiceScope scope = server.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<BugReportService>().All(this._cancellation);
    }

    /// <summary>Whether the condition comes true within half a minute: as soon as it does, if it does.</summary>
    private async Task<bool> Eventually(Func<Task<bool>> condition)
    {
        DateTimeOffset until = DateTimeOffset.UtcNow.AddSeconds(30);
        bool isTrue = await condition();
        while (!isTrue && DateTimeOffset.UtcNow < until)
        {
            await Task.Delay(50, this._cancellation);
            isTrue = await condition();
        }

        return isTrue;
    }
}

/// <summary>The server, looking often for games with bots late to move.</summary>
public sealed class QuickLatenessServer : ZaturnavaServer
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        _ = builder.UseSetting(ZaturnavaServices.LatenessKey, "0.05");
    }
}
