using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;

namespace Net.NowhereAtAll.Zaturnava.Engine.Moves;

/// <summary>
/// What a piece's moves would do beyond the square each goes to (the user, 2026-12-11: hints of the pieces "which could
/// be captured by vikings and checkers ... or converted"): the cells of the pieces they would take elsewhere, jumped
/// over, held in custody or taken in passing (<paramref name="Taken"/>), and of those they would turn to another army
/// (<paramref name="Converted"/>).
/// </summary>
public sealed record MoveEffects(ImmutableList<CellId> Taken, ImmutableList<CellId> Converted)
{
    /// <summary>Nothing beyond the squares moved to: no piece taken elsewhere, none converted.</summary>
    public static MoveEffects None { get; } = new([], []);

    /// <summary>
    /// The piece's moves that use a special power, each as what it is (the user, 2026-12-11: hints "about various
    /// special powers including (without limitation) flying general, face-off, castling, en passant, etc.").
    /// </summary>
    public ImmutableList<SpecialMove> Specials { get; init; } = [];
}
