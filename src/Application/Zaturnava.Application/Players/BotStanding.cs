namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>
/// Where one of the server's bots stands at one game, whatever its size (<see cref="Game"/>, as a ruleset's game id),
/// counting each seat it played (Proposed): the points it scored, and how many games it won, lost and drew, all told
/// and of those against people alone (<see cref="WonAgainstPeople"/>).
/// </summary>
public sealed record BotStanding(string BotId, string Game)
{
    public int Points { get; init; }

    public int Won { get; init; }

    public int Lost { get; init; }

    public int Drawn { get; init; }

    /// <summary>
    /// How many of the games it won were against people alone: every seat not on its team played by a person, signed
    /// in or a guest, not their AI.
    /// </summary>
    public int WonAgainstPeople { get; init; }

    public int LostAgainstPeople { get; init; }

    public int DrawnAgainstPeople { get; init; }

    /// <summary>
    /// How far, in Elo, its play in the games here that tell (<see cref="StandingService"/>) has drifted from its
    /// rating at this size, <see cref="DriftFrom"/>: a running Elo, begun at that rating, moved by each such game as a
    /// player's is, less the rating; nothing, until such a game, or once its rating changes.
    /// </summary>
    public double Drift { get; init; }

    /// <summary>How many games have moved <see cref="Drift"/> since its rating was last <see cref="DriftFrom"/>.</summary>
    public int DriftGames { get; init; }

    /// <summary>The rating <see cref="Drift"/> drifts from: its rating at this size as those games were played.</summary>
    public int DriftFrom { get; init; }

    /// <summary>
    /// How far its play has drifted from <paramref name="rating"/>, its rating now, and in how many games: nothing, in
    /// none, if its rating has changed since (a new rating begins anew).
    /// </summary>
    public (double Drift, int Games) DriftedFrom(int rating) =>
        this.DriftFrom == rating && this.DriftGames > 0 ? (this.Drift, this.DriftGames) : (0, 0);
}
