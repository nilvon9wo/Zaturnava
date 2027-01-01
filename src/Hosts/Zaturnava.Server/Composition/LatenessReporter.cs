using Net.NowhereAtAll.Zaturnava.Application.Reports;
using Net.NowhereAtAll.Zaturnava.Application.Running;

namespace Net.NowhereAtAll.Zaturnava.Server.Composition;

/// <summary>
/// Reports the games whose bots were late to move (<see cref="BugReportService.ReportLateness"/>), looking every
/// <see cref="Interval"/> while the server runs, one look at a time, the next timed from the end of the last (the user,
/// 2027-01-01: "create a high priority bug report at the end of the game").
/// </summary>
internal sealed class LatenessReporter : IHostedService, IDisposable
{
    private readonly IServiceScopeFactory _scopes;
    private readonly GameGate _gate;
    private readonly Interval _interval;
    private readonly Timer _timer;

    public LatenessReporter(IServiceScopeFactory scopes, GameGate gate, Interval interval)
    {
        this._scopes = scopes;
        this._gate = gate;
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

    private void Tick(object? state) => _ = this.Look();

    private async Task Look()
    {
        // a game gone is let go (BugReportService.ReportLateness); the store down, looked at again next time
        try
        {
            using IServiceScope scope = this._scopes.CreateScope();
            _ = await scope.ServiceProvider.GetRequiredService<BugReportService>()
                .ReportLateness(this._gate.Lateness, CancellationToken.None);
        }
        finally
        {
            _ = this._timer.Change(this._interval.Every, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>How often the games with late bots are looked at.</summary>
    public sealed record Interval(TimeSpan Every)
    {
        /// <summary>A minute, as a game's end is no hurry.</summary>
        public static readonly TimeSpan Default = TimeSpan.FromMinutes(1);
    }
}
