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
    /// The most starting points recommended for a diverse army, where the cheapest piece on offer costs
    /// <paramref name="cheapest"/>: one less, none below nothing (Stated, report a5338989, 2026-12-18: "The recommended
    /// starting points should be something less than the least expensive piece and we should still get the prefered
    /// distribution for any non-family bot at the recommended points to spend"; a fifth of the recommended budget,
    /// and all the budget asked was above it, had left 70 points of a 211-point army to start as score).
    /// </summary>
    public static int RecommendedStartingPoints(int cheapest) => Math.Max(0, cheapest - 1);
}
