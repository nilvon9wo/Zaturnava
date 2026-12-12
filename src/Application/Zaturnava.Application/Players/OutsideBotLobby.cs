using System.Collections.Concurrent;
using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>
/// Which outside bots are waiting for invitations now (the user's spec of 2026-12-09, point 3: never assumed
/// available or willing): each says so whenever it asks for its invitations, and stays available for
/// <see cref="AvailableFor"/> after. Kept by this host only, in memory: after a restart, a bot is available again once
/// it next asks.
/// </summary>
public sealed class OutsideBotLobby(TimeProvider clock)
{
    /// <summary>How long a bot stays available after it last asked for its invitations (Proposed).</summary>
    public static readonly TimeSpan AvailableFor = TimeSpan.FromSeconds(60);

    private readonly TimeProvider _clock = clock;
    private readonly ConcurrentDictionary<PlayerId, DateTimeOffset> _seen = new();

    /// <summary>Keeps that <paramref name="bot"/> waits for invitations now.</summary>
    public void Arrive(PlayerId bot) => this._seen[bot] = this._clock.GetUtcNow();

    /// <summary>Whether <paramref name="bot"/> asked for its invitations within <see cref="AvailableFor"/>.</summary>
    public bool IsAvailable(PlayerId bot) =>
        this._seen.TryGetValue(bot, out DateTimeOffset seen) && this._clock.GetUtcNow() - seen <= AvailableFor;

    /// <summary>Every bot available now (<see cref="IsAvailable"/>), in no order.</summary>
    public ImmutableList<PlayerId> Available => [.. this._seen.Keys.Where(this.IsAvailable)];
}
