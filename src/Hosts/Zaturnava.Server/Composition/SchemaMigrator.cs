using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Reports;
using Net.NowhereAtAll.Zaturnava.Persistence.EfCore;

namespace Net.NowhereAtAll.Zaturnava.Server.Composition;

/// <summary>
/// Brings the games' schema up to date when the server starts (<see cref="GameSchema"/>): a free database is
/// handed over empty, and nobody runs migrations by hand on it. Then works out, once, what a lobby lists each game
/// saved before that was kept by (<see cref="GameService.Summarize"/>), and keeps in each game dealt before games
/// kept their deals what it was dealt (<see cref="GameService.KeepDeals"/>), and in each drafted game whose draft is
/// over its armies as drafted (<see cref="GameService.KeepDrafts"/>). Then reports, if there are, the games with too
/// few bots of a grade (<see cref="BugReportService.ReportShortages"/>): each of a board of its own size, as a game
/// whose creator sets the size is offered bots as rated at the nearest of those.
/// </summary>
internal sealed class SchemaMigrator(IServiceScopeFactory scopes) : IHostedService
{
    private readonly IServiceScopeFactory _scopes = scopes;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = this._scopes.CreateScope();
        GameDbContext context = scope.ServiceProvider.GetRequiredService<GameDbContext>();
        await context.Database.MigrateGamesAsync(cancellationToken);
        GameService games = scope.ServiceProvider.GetRequiredService<GameService>();
        await games.Summarize(cancellationToken);
        _ = await games.KeepDeals(cancellationToken);
        _ = await games.KeepDrafts(cancellationToken);
        _ = await scope.ServiceProvider.GetRequiredService<BugReportService>()
            .ReportShortages(
                games.Rulesets.Where(rules => rules.SizableBoard is null).Select(rules => rules.Id),
                games.Bots,
                cancellationToken
            );
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
