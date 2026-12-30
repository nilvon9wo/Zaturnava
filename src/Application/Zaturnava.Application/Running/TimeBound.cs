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

    public async Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken)
    {
        using IDisposable turn = await this._gate.Think();
        using CancellationTokenSource timed = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken stopping = timed.Token;
        Task<GameAction> deciding = this.Within(() => this._bot.Decide(request, stopping));
        using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task late = Task.Delay(this._limit, waiting.Token);
        if (await Task.WhenAny(deciding, late) == deciding)
        {
            await waiting.CancelAsync();
            return await deciding;
        }

        cancellationToken.ThrowIfCancellationRequested();
        await timed.CancelAsync();
        return request.LegalActions.FirstOrDefault(action => action is PassAction) ?? request.LegalActions[0];
    }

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
