using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Application.Running;

/// <summary>
/// A bot given <paramref name="limit"/> for each decision (the user, 2026-12-29: a bot limit "enforced for both
/// internal and external bots, both mechanical and AI"): told so as it decides (<see cref="DecisionTime"/>), so that
/// its searches stop in time; and, should it still not answer in time, asked to stop, and a pass played for it, if it
/// may pass, else the first action it may take. It thinks only in its turn on the host (<see cref="GameGate.Think"/>),
/// its time counted from then.
/// </summary>
public sealed class TimeBound([Required] IDeciding bot, TimeSpan limit, [Required] GameGate gate) : IDeciding
{
    private readonly IDeciding _bot = bot;
    private readonly TimeSpan _limit = limit;
    private readonly GameGate _gate = gate;

    /// <summary>
    /// The longest a bot past its time keeps its turn on the host while its search stops: a minute, the longest any
    /// bot is given to think (2026-12-30), so that a search that never stops cannot keep every other bot waiting.
    /// </summary>
    internal static readonly TimeSpan MostHeld = TimeSpan.FromMinutes(1);

    public async Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken)
    {
        IDisposable turn = await this._gate.Think();
        CancellationTokenSource timed = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken stopping = timed.Token;
        Task<GameAction> deciding = this.Within(() => this._bot.Decide(request, stopping));
        using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task late = Task.Delay(this._limit, waiting.Token);
        if (await Task.WhenAny(deciding, late) == deciding)
        {
            await waiting.CancelAsync();
            timed.Dispose();
            turn.Dispose();
            return await deciding;
        }

        await timed.CancelAsync();
        HoldUntilStopped(deciding, turn, timed);
        cancellationToken.ThrowIfCancellationRequested();
        return request.LegalActions.FirstOrDefault(action => action is PassAction) ?? request.LegalActions[0];
    }

    /// <summary>
    /// The bot's turn on the host (<paramref name="turn"/>) kept until its search, past its time and asked to stop, has
    /// stopped, or for <see cref="MostHeld"/> at most: else the next bot began beside a search that heeds no request to
    /// stop, and on a busy host several thought at once (the load test, 2026-12-31: three cores at a time, one bot at a
    /// time).
    /// </summary>
    private static void HoldUntilStopped(Task<GameAction> deciding, IDisposable turn, CancellationTokenSource timed) =>
        _ = Task.WhenAny(deciding, Task.Delay(MostHeld)).ContinueWith(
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
