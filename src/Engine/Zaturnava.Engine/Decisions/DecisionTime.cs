namespace Net.NowhereAtAll.Zaturnava.Engine.Decisions;

/// <summary>
/// How long the bot deciding now may think, if whoever asked it set a limit (<see cref="Within"/>): a game's creator
/// gives the server's bots so long a decision (the user, 2026-12-29: separate time limits for people and bots, 30
/// seconds by default for bots), and a bot searching stops in time to answer. Carried with the decision's own flow of
/// work, so that games decided at once on one server each keep their own.
/// </summary>
public static class DecisionTime
{
    private static readonly AsyncLocal<TimeSpan?> Set = new();

    /// <summary>The limit on the decision under way, if one was set.</summary>
    public static TimeSpan? Limit => Set.Value;

    /// <summary>Each decision begun until the scope returned is disposed given <paramref name="limit"/>.</summary>
    public static IDisposable Within(TimeSpan limit)
    {
        TimeSpan? before = Set.Value;
        Set.Value = limit;
        return new Scope(before);
    }

    private sealed class Scope(TimeSpan? before) : IDisposable
    {
        public void Dispose() => Set.Value = before;
    }
}
