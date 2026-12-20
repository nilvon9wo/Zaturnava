using System.Diagnostics;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// When a bot thinking about one decision must stop and play the best it has found so far (playtest 2026-11-15, D3:
/// "a timeout mechanism of approximately 30 seconds"): <see cref="Limit"/> after it began, unless it is given another.
/// </summary>
internal sealed class Deadline(TimeSpan limit)
{
    /// <summary>
    /// How long a bot may think about one decision: 30 seconds. The bots' tests set it to <see cref="Never"/> before
    /// any bot is made, so that their searches end by their budgets alone, never by the clock, and decide alike on any
    /// machine, however busy (the user, 2026-12-20: "tests should be deterministic").
    /// </summary>
    public static TimeSpan Limit { get; internal set; } = TimeSpan.FromSeconds(30);

    /// <summary>A limit no search reaches: a day.</summary>
    public static readonly TimeSpan Never = TimeSpan.FromDays(1);

    private readonly long _end = Stopwatch.GetTimestamp() + (long)(limit.TotalSeconds * Stopwatch.Frequency);

    /// <summary>Whether the time is up.</summary>
    public bool IsPast => Stopwatch.GetTimestamp() >= this._end;
}
