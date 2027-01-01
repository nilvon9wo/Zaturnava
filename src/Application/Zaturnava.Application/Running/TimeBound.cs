using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Application.Running;

/// <summary>
/// A bot given <paramref name="limit"/> for each decision (the user, 2026-12-29: a bot limit "enforced for both
/// internal and external bots, both mechanical and AI"): told so as it decides (<see cref="DecisionTime"/>), so that
/// its searches stop in time; should it not be done near the end of it, asked to stop and play the best it has found so
/// far (<see cref="Grace"/>). Its own move is played, however late, never a pass in its place (the user, 2027-01-01:
/// "Only a pass should be a pass. Making the server pass if a bot is late is hiding problems"); each decision's time
/// kept in <see cref="GameGate.Lateness"/> under <paramref name="game"/>, as <paramref name="name"/>, for a report of
/// those late. Only a bot that does not answer at all within <see cref="MostHeld"/>, broken, has a pass played for it,
/// if it may pass, else the first action it may take. It thinks only in its turn on the host
/// (<see cref="GameGate.Think"/>), its time counted from then.
/// </summary>
public sealed class TimeBound(
    [Required] IDeciding bot,
    TimeSpan limit,
    [Required] GameGate gate,
    GameId? game = null,
    string name = "",
    TimeSpan? held = null
) : IDeciding
{
    private readonly IDeciding _bot = bot;
    private readonly TimeSpan _limit = limit;
    private readonly GameGate _gate = gate;
    private readonly TimeSpan _held = held ?? MostHeld;

    /// <summary>
    /// The longest a bot past its time keeps its turn on the host, its answer awaited: a minute, the longest any bot
    /// is given to think (2026-12-30), so that a search that never stops cannot keep every other bot waiting.
    /// </summary>
    internal static readonly TimeSpan MostHeld = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The share of its time, at its end, that a bot not yet done is given, asked to stop, to play the best it has
    /// found so far: within its time, not after it (the user, 2027-01-01: "a deadline should be a deadline").
    /// </summary>
    internal const double Grace = 0.1;

    public async Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken)
    {
        IDisposable turn = await this._gate.Think();
        long began = Stopwatch.GetTimestamp();
        CancellationTokenSource timed = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken stopping = timed.Token;
        Task<GameAction> deciding = this.Within(() => this._bot.Decide(request, stopping));
        using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bool isStopped = await Task.WhenAny(deciding, Task.Delay(this._limit * (1 - Grace), waiting.Token)) != deciding;
        if (isStopped)
        {
            await timed.CancelAsync();
            _ = await Task.WhenAny(deciding, Task.Delay(this._held, waiting.Token));
        }

        await waiting.CancelAsync();
        bool isAnswered = deciding.IsCompletedSuccessfully;
        this.Record(began, isAnswered, isStopped);
        if (isAnswered)
        {
            timed.Dispose();
            turn.Dispose();
            return deciding.Result;
        }

        if (!deciding.IsCompleted)
        {
            this.HoldUntilStopped(deciding, turn, timed);
        }
        else
        {
            _ = deciding.Exception; // a search asked to stop may end by throwing; that is not a failure
            timed.Dispose();
            turn.Dispose();
        }

        cancellationToken.ThrowIfCancellationRequested();
        return request.LegalActions.FirstOrDefault(action => action is PassAction) ?? request.LegalActions[0];
    }

    /// <summary>The decision's time kept, with the host's processor time and memory, if it is of a game.</summary>
    private void Record(long began, bool isAnswered, bool isStopped)
    {
        if (game is not { } id)
        {
            return;
        }

        using Process host = Process.GetCurrentProcess();
        this._gate.Lateness.Record(new Decided(
            id,
            name,
            Stopwatch.GetElapsedTime(began),
            this._limit,
            isAnswered,
            host.TotalProcessorTime,
            host.WorkingSet64,
            DateTimeOffset.UtcNow
        )
        { IsStopped = isStopped });
    }

    /// <summary>
    /// The bot's turn on the host (<paramref name="turn"/>) kept until its search, past its time and asked to stop, has
    /// stopped, or for <see cref="MostHeld"/> at most: else the next bot began beside a search that heeds no request to
    /// stop, and on a busy host several thought at once (the load test, 2026-12-31: three cores at a time, one bot at a
    /// time).
    /// </summary>
    private void HoldUntilStopped(Task<GameAction> deciding, IDisposable turn, CancellationTokenSource timed) =>
        _ = Task.WhenAny(deciding, Task.Delay(this._held)).ContinueWith(
            ended =>
            {
                _ = deciding.Exception; // a search asked to stop may end by throwing; that is not a failure
                timed.Dispose();
                turn.Dispose();
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );

    public async Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken)
    {
        using IDisposable turn = await this._gate.Think();
        return await this.Within(() => this._bot.Seize(request, cancellationToken));
    }

    /// <summary>The bot's answer, asked on its own thread with the time it is given.</summary>
    private Task<T> Within<T>(Func<Task<T>> asking)
    {
        using IDisposable scope = DecisionTime.Within(this._limit);
        return Task.Run(asking);
    }
}
