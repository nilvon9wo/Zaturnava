using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// How a game's players may draft their own armies before play (specification §3; Proposed: in turn, in view of each
/// other, a palace first where the kingdom has room for one): each with <paramref name="Budget"/> to spend, at each
/// kind's worth, on the kinds <paramref name="Offered"/> on the game's terrain, placed on the squares of its
/// <paramref name="Kingdom"/> (as seat 0's, from the bottom-left corner); and how the rest of an army is drafted at
/// random (<paramref name="Fill"/>).
/// </summary>
public sealed record Drafting(
    int Budget,
    ImmutableList<ArmySquare> Kingdom,
    Func<int, ImmutableHashSet<PieceKindId>> Offered,
    Func<ArmyFill, ArmyFilled> Fill
)
{
    /// <summary>Every terrain a game may be dealt, as the ruleset numbers them: its own (0) alone, if unset.</summary>
    public ImmutableList<int> Terrains { get; init; } = [0];

    /// <summary>
    /// The kinds a palace holds (specification §5): offered too, but only in a game with palaces, and placed only in
    /// the drafting seat's own palace. None, if unset.
    /// </summary>
    public ImmutableHashSet<PieceKindId> PalaceBound { get; init; } = [];

    /// <summary>What each army may spend, as recommended; <see cref="Budget"/>, if unset.</summary>
    public Func<int>? RecommendedBudget { get; init; }

    /// <summary>
    /// What buying off a kind's restriction costs while drafting (specification §7); null where it has none to buy, or
    /// none offered yet. None, if unset.
    /// </summary>
    public Func<PieceKindId, LiftKind, int?> LiftPrice { get; init; } = (_, _) => null;

    /// <summary>What each army may spend (<see cref="RecommendedBudget"/>).</summary>
    public int BudgetToSpend => this.RecommendedBudget?.Invoke() ?? this.Budget;

    /// <summary>
    /// The most starting points recommended for an army dealt for diversity, at the budget recommended
    /// (<see cref="RecommendedBudget"/>); none, if unset, the ruleset's own rule then applying.
    /// </summary>
    public Func<int>? StartingPoints { get; init; }
}
