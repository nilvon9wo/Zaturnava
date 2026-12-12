namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>
/// How strictly outside bots are held to good conduct (<see cref="BotConduct"/>), from the server's configuration, so
/// that it may be changed without changing the code (the user, 2026-12-12); each as proposed, unless configured.
/// </summary>
public sealed record BotConductSettings
{
    /// <summary>As proposed, 2026-12-12.</summary>
    public static readonly BotConductSettings Default = new();

    /// <summary>The strikes that bench a bot.</summary>
    public int StrikesToBench { get; init; } = 3;

    /// <summary>The games a benched bot must finish reliably to be let back into random selection.</summary>
    public int ReliableToReturn { get; init; } = 3;

    /// <summary>The benchings that bar a bot from random selection for good.</summary>
    public int BenchingsToBar { get; init; } = 3;

    /// <summary>The benchings that bar a bot whose every strike came in games it was invited to at random.</summary>
    public int BenchingsToBarAtRandom { get; init; } = 2;

    /// <summary>How many of a bot's latest strikes and penalties are kept, for its owner to see.</summary>
    public int MostKept { get; init; } = 20;

    /// <summary>How many of a bot's requests for invitations refused as too eager make a strike.</summary>
    public int RefusalsPerStrike { get; init; } = 10;
}
