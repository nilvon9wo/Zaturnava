using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;

namespace Net.NowhereAtAll.Zaturnava.Engine.Moves;

/// <summary>
/// What blocks a piece's lame leaps now (the user, 2026-12-10: "indicate which piece is blocking and where the
/// elephant can't go"; 2026-12-11, for leaps alone, never slides): the cells of the pieces standing in their legs
/// (<paramref name="Blockers"/>), and the cells they would reach but for them (<paramref name="Blocked"/>).
/// </summary>
public sealed record Blockades(ImmutableList<CellId> Blockers, ImmutableList<CellId> Blocked)
{
    /// <summary>Nothing blocked: a piece with no lame leap, or none of whose legs anything stands in.</summary>
    public static Blockades None { get; } = new([], []);
}
