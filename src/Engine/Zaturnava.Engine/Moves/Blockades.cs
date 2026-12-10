using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;

namespace Net.NowhereAtAll.Zaturnava.Engine.Moves;

/// <summary>
/// What blocks a piece's lame leaps now (the user, 2026-12-10: "indicate which piece is blocking and where the
/// elephant can't go"): the cells of the pieces standing in their way (<paramref name="Blockers"/>), and the cells
/// those leaps would reach but for them (<paramref name="Blocked"/>).
/// </summary>
public sealed record Blockades(ImmutableList<CellId> Blockers, ImmutableList<CellId> Blocked)
{
    /// <summary>Nothing blocked: a piece with no lame leap, or none of whose leaps is in anything's way.</summary>
    public static Blockades None { get; } = new([], []);
}
