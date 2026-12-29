using System.Diagnostics;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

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

    /// <summary>The time a bot is given for a decision unless its game says otherwise.</summary>
    private static readonly TimeSpan Usual = TimeSpan.FromSeconds(30);

    /// <summary>The share of a decision's time its searches may take; the rest is for a bot's other work.</summary>
    private const double Searching = 0.8;

    private readonly long _end = Stopwatch.GetTimestamp() + (long)(Given(limit).TotalSeconds * Stopwatch.Frequency);

    /// <summary>Whether the time is up.</summary>
    public bool IsPast => Stopwatch.GetTimestamp() >= this._end;

    /// <summary>
    /// The <paramref name="limit"/> of a search, as the time given the decision under way scales it, if its game gave
    /// one (<see cref="DecisionTime"/>): a search allowed a sixth of the usual 30 seconds has a sixth of the searching
    /// share of what its game gives (the user, 2026-12-29: "Game creators can give bots more or less time").
    /// </summary>
    internal static TimeSpan Given(TimeSpan limit) =>
        DecisionTime.Limit is { } given ? limit * (given * Searching / Usual) : limit;
}
