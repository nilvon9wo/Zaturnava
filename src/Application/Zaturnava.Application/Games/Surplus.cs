namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// How each army dealt uses what its pieces leave of its budget once its kingdom is full (the user's issue 675, and
/// part 5 of issue 668): <see cref="Diverse"/> unless its creator says otherwise (Stated: "#2 should be the default").
/// </summary>
public enum SurplusUse
{
    /// <summary>All of it on dearer pieces and lifts.</summary>
    Stronger,

    /// <summary>
    /// Up to the most starting points as score, so that the cheaper pieces stay in the army; only the rest on dearer
    /// pieces and lifts.
    /// </summary>
    Diverse,

    /// <summary>Stronger or diverse at random, the same for every army.</summary>
    Random,

    /// <summary>Stronger or diverse at random, for each army apart.</summary>
    RandomEach,

    /// <summary>Any of the others at random.</summary>
    Surprise,
}

/// <summary>
/// How the armies dealt use what their pieces leave (<see cref="Use"/>), and, for a diverse army, the most it starts
/// with as score (<see cref="MostStartingPoints"/>; none, for <see cref="Surplus.RecommendedStartingPoints"/>).
/// </summary>
public sealed record Surplus(SurplusUse Use = SurplusUse.Diverse, int? MostStartingPoints = null)
{
    /// <summary>The default: diverse, with the starting points recommended.</summary>
    public static Surplus Default { get; } = new();

    /// <summary>
    /// The most starting points recommended for a diverse army on <paramref name="budget"/>, the one recommended for
    /// the board: a fifth of it (Proposed; the user, issue 675: a default "which should result in 20% of pieces being
    /// less expensive", and a recommended budget pays for the kingdom's aim at core prices, so a fifth more before any
    /// cheaper piece is raised).
    /// </summary>
    public static int RecommendedStartingPoints(int budget) => budget / 5;
}
