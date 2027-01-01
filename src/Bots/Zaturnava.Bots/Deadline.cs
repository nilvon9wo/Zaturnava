using System.Diagnostics;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// When a bot thinking about one decision must stop and play the best it has found so far (playtest 2026-11-15, D3:
/// "a timeout mechanism of approximately 30 seconds"): <see cref="Limit"/> after it began, unless it is given another.
/// </summary>
internal sealed class Deadline(TimeSpan limit, Deadline? within = null, CancellationToken stopping = default)
{
    /// <summary>
    /// How long a bot may think about one decision: 30 seconds. The bots' tests set it to <see cref="Ceiling"/> before
    /// any bot is made, and make it <see cref="IsStrict"/>, so that their searches end by their budgets alone and
    /// decide alike on any machine, however busy (the user, 2026-12-20: "tests should be deterministic"), yet none
    /// runs on unbounded (2026-12-30: "cap BOTH the budget of positions AND the time. NOTHING should be indeterminate
    /// or able to run forever").
    /// </summary>
    public static TimeSpan Limit { get; internal set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The tests' limit, which no search within its budget should reach, on however slow a machine: ten minutes a
    /// decision, 100 seconds for Sage's endgame search, a sixth of it (2026-12-30: at three minutes, CI's slower
    /// runners reached the endgame's half a minute).
    /// </summary>
    public static readonly TimeSpan Ceiling = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Whether a search that reaches a limit of a second or more fails, rather than plays what it found so far: so the
    /// tests make it, as such a search would decide by the clock, unlike on another machine (a test of the clock gives
    /// a limit of less, and its search stops as a bot's does).
    /// </summary>
    public static bool IsStrict { get; internal set; }

    /// <summary>The least limit a strict search fails at, rather than stops.</summary>
    private static readonly TimeSpan Strictest = TimeSpan.FromSeconds(1);

    /// <summary>The time a bot is given for a decision unless its game says otherwise.</summary>
    private static readonly TimeSpan Usual = TimeSpan.FromSeconds(30);

    /// <summary>The share of a decision's time its searches may take; the rest is for a bot's other work.</summary>
    private const double Searching = 0.8;

    /// <summary>
    /// A whole decision's time, its searches and the trades it weighs all within it: the searching share of the
    /// limit, the rest left for judging what was found once it is up (report 86c113e6: 32 seconds, of 30).
    /// </summary>
    internal static Deadline ForDecision(CancellationToken stopping = default) =>
        new(Limit * Searching, null, stopping);

    private long _end = Stopwatch.GetTimestamp() + (long)(Given(limit).TotalSeconds * Stopwatch.Frequency);

    /// <summary>When it ends: its own time, or that of the whole decision it is part of, if sooner.</summary>
    private long End => within is null ? this._end : Math.Min(this._end, within.End);

    /// <summary>
    /// A deadline a share of the time left sooner, for work within this one that must leave time for more: a
    /// deadline is a deadline, what is needed after it taken out of it (the user, 2027-01-01: "If sometime is needed
    /// after the current deadline, the deadline needs to be adjusted to less to makeup for it").
    /// </summary>
    internal Deadline Sooner(double share)
    {
        long now = Stopwatch.GetTimestamp();
        return new Deadline(TimeSpan.Zero, this, stopping)
        {
            _end = now + (long)(Math.Max(0, this.End - now) * (1 - share)),
        };
    }

    /// <summary>How long is left before it ends, or none, if it has.</summary>
    internal TimeSpan Left =>
        TimeSpan.FromSeconds(Math.Max(0, this.End - Stopwatch.GetTimestamp()) / (double)Stopwatch.Frequency);

    /// <summary>Whether it fails once past (<see cref="IsStrict"/>).</summary>
    private bool Fails { get; } = IsStrict & (limit >= Strictest);

    /// <summary>
    /// Whether the time is up, or that of the whole decision it is part of (<c>within</c>), so that one decision's
    /// searches together keep within its limit (report 86c113e6: Oberon weighed its trades, then looked ahead as long
    /// again, 39 seconds in all); or whether the bot was asked to stop, as the host asks one past its time, which else
    /// thought on beside the next (<c>stopping</c>); for a strict search, a failure (<see cref="IsStrict"/>).
    /// </summary>
    public bool IsPast => stopping.IsCancellationRequested || within is { IsPast: true } || this.IsOwnPast;

    private bool IsOwnPast =>
        Stopwatch.GetTimestamp() >= this._end && this.Fails
            ? throw new TimeoutException(
                "A search reached its time limit before its budget: it would decide by the clock. Give it less to do."
            )
            : Stopwatch.GetTimestamp() >= this._end;

    /// <summary>
    /// The <paramref name="limit"/> of a search, as the time given the decision under way scales it, if its game gave
    /// one (<see cref="DecisionTime"/>): a search allowed a sixth of the usual 30 seconds has a sixth of the searching
    /// share of what its game gives (the user, 2026-12-29: "Game creators can give bots more or less time").
    /// </summary>
    internal static TimeSpan Given(TimeSpan limit) =>
        DecisionTime.Limit is { } given ? limit * (given * Searching / Usual) : limit;
}
