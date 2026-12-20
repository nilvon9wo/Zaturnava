namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// What a ruleset whose board its creator sizes (<see cref="RulesetDto.SizableBoard"/>) recommends at one size
/// (<see cref="GameRoutes.BoardBudget"/>), worked out as the game is dealt there, so that a page shows what the game
/// will use: <see cref="DraftBudget"/>, <see cref="DraftBudgetLimit"/> and <see cref="RecommendedStartingPoints"/>,
/// as <see cref="RulesetDto"/> gives them at its own size.
/// </summary>
public sealed record BoardBudgetDto
{
    /// <summary>What each army has to spend at this size, unless the game's creator sets another.</summary>
    public int? DraftBudget { get; init; }

    /// <summary>The most each army may have to spend at this size, whatever its creator sets.</summary>
    public int? DraftBudgetLimit { get; init; }

    /// <summary>The most starting points recommended for an army dealt for diversity at this size.</summary>
    public int? RecommendedStartingPoints { get; init; }
}
