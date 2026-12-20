using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>
/// Finished games of Chaturaji 2027, each as one line of JSON, as the bots played them and the server keeps them: read
/// from the histories Chaturaji 2027's tests replay (RecordedGames.jsonl), rather than played again by each test that
/// needs one, which took whole games of Argus, slow and never quite the same.
/// </summary>
internal static class FinishedGames
{
    /// <summary>Every game kept, each finished.</summary>
    public static ImmutableList<string> All { get; } =
    [
        .. File.ReadLines(Path.Combine(AppContext.BaseDirectory, "RecordedGames.jsonl"))
            .Where(line => line.Length > 0),
    ];

    /// <summary>The first game kept.</summary>
    public static string First => All[0];
}
