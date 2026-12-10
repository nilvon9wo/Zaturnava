using Net.NowhereAtAll.Zaturnava.Application.Bots;
using Net.NowhereAtAll.Zaturnava.Application.Players;

namespace Net.NowhereAtAll.Zaturnava.Server.Composition;

/// <summary>
/// Counts the games over in their players' standings (<see cref="StandingService.RateFinished"/>), looking every
/// <see cref="StandingSweeper.Interval"/> while the server runs: one look at a time, the next timed from the end of
/// the last, so that no game is counted twice; and, every <see cref="AbandonedEvery"/>, the games abandoned
/// (<see cref="StandingService.CountAbandoned"/>), kept for the leaderboards; and, first and whenever games are
/// counted, which bots' play has drifted from their ratings (<see cref="StandingService.Drifted"/>), so unconfirmed.
/// </summary>
internal sealed class StandingSweeper : IHostedService, IDisposable
{
    /// <summary>
    /// How often the games abandoned are counted again, in the background (Proposed, at the user's discretion of
    /// 2026-11-26): a game counts as abandoned only after a day, so ten minutes late is nothing, and no leaderboard
    /// asked for waits on the count. The first count comes with the first look after the server starts.
    /// </summary>
    public static readonly TimeSpan AbandonedEvery = TimeSpan.FromMinutes(10);

    private readonly IServiceScopeFactory _scopes;
    private readonly Interval _interval;
    private readonly Timer _timer;

    // whether the bots whose play has drifted from their ratings have been looked for since the server started
    private bool _isDriftKnown;

    public StandingSweeper(IServiceScopeFactory scopes, Interval interval)
    {
        this._scopes = scopes;
        this._interval = interval;
        this._timer = new Timer(this.Tick);
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = this._timer.Change(this._interval.Every, Timeout.InfiniteTimeSpan);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _ = this._timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        return Task.CompletedTask;
    }

    public void Dispose() => this._timer.Dispose();

    private void Tick(object? state) => _ = this.Sweep();

    private async Task Sweep()
    {
        try
        {
            using IServiceScope scope = this._scopes.CreateScope();
            StandingService standings = scope.ServiceProvider.GetRequiredService<StandingService>();
            StandingCache cache = scope.ServiceProvider.GetRequiredService<StandingCache>();
            int rated = await standings.RateFinished(CancellationToken.None);
            if (rated > 0 || !this._isDriftKnown)
            {
                scope.ServiceProvider.GetRequiredService<BotCatalog>()
                    .Drifted(await standings.Drifted(CancellationToken.None));
                this._isDriftKnown = true;
            }

            if (cache.AbandonedCountedAt is not { } counted
                || scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow() - counted >= AbandonedEvery)
            {
                cache.KeepAbandoned(await standings.CountAbandoned(CancellationToken.None));
            }

            if (rated > 0)
            {
                cache.Forget();
            }
        }
        finally
        {
            _ = this._timer.Change(this._interval.Every, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>
    /// How often games over are looked for: often enough that a player back in the lobby finds their game counted (the
    /// user's report of 2026-11-19: a minute's wait left every leaderboard saying no one had finished a game).
    /// </summary>
    public sealed record Interval(TimeSpan Every)
    {
        public static readonly TimeSpan Default = TimeSpan.FromSeconds(5);
    }
}
