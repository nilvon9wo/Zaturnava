namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>
/// A player on a leaderboard: their name, where they stand, and how many of its games they have abandoned, if counted
/// yet; or an outside bot, with its <see cref="Owner"/>'s name.
/// </summary>
public sealed record Leader(string Name, Standing Standing)
{
    public int? Abandoned { get; init; }

    /// <summary>For an outside bot, the name of the player who registered it; null for a person.</summary>
    public string? Owner { get; init; }
}
