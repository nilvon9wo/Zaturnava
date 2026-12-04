using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Capture by custody, as in Tafl (Proposed, 2026-11-13, from the designer's sheet): a piece that moves next to a
/// piece it may take, along an orthogonal line, with a piece its mover's side holds just beyond that one, takes it,
/// if either of the two is one of <paramref name="custodians"/> (the Tafl King, the Swede); every such piece about it
/// at once. Any piece of the team may close the trap on a custodian standing (the user, 2026-12-04: "If there is a
/// King Tafl, Swede, or Evangelist already flanking a piece ... and any piece arrives at the opposite flank, the
/// capture should be effectively the same as if the piece which was arriving ... was the piece that was standing";
/// "There only needs to be one of any of those pieces"). A piece that moves between two others is not taken.
/// </summary>
internal sealed class Custody(SquareGridTopology grid, ImmutableHashSet<PieceKindId> custodians)
{
    /// <summary>
    /// The edition from which an ally's piece holds for the custodian as well as any its mover commands, and a
    /// custodian whose throne an enemy holds is berserk, taking any piece, friend or foe, held between it and any other
    /// (Stated, playtest 2026-11-15, B7). Before it, only pieces the mover commanded held, and none was berserk.
    /// </summary>
    public const int AlliedAndBerserkEdition = 8;

    private static readonly ImmutableList<Direction> Orthogonal = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private readonly SquareGridTopology _grid = grid;
    private readonly ImmutableHashSet<PieceKindId> _custodians = custodians;

    /// <summary>
    /// The cells of the pieces <paramref name="mover"/>, just moved to <paramref name="cell"/> of
    /// <paramref name="position"/>, takes by custody: each next to it, with a piece just beyond, one of the two (the
    /// mover first) a custodian; the piece taken as <paramref name="isTaken"/> allows, and the one beyond as
    /// <paramref name="isHolding"/> allows, each given the custodian; with the custodian that takes it (the user,
    /// 2026-12-04: "the sandwiched pieces are captured by the King Tafl or the Swede, not the piece which just moved").
    /// </summary>
    public ImmutableList<(CellId Cell, Piece Custodian)> TakenBy(
        Position position,
        CellId cell,
        Piece mover,
        Func<Piece, Piece, bool> isTaken,
        Func<Piece, Piece, bool> isHolding
    ) =>
    [
        .. Orthogonal
            .Select(way =>
                this._grid.Step(cell, way) is { } next
                && position.PieceAt(next) is { } taken
                && this._grid.Step(next, way) is { } beyond
                && position.PieceAt(beyond) is { } holder
                && this.CustodianOf(mover, holder) is { } custodian
                && isTaken(custodian, taken)
                && isHolding(custodian, holder)
                    ? (next, custodian)
                    : ((CellId, Piece)?)null
            )
            .OfType<(CellId, Piece)>(),
    ];

    /// <summary>The custodian of the two, the mover first; none, if neither is one.</summary>
    private Piece? CustodianOf(Piece mover, Piece holder) =>
        this._custodians.Contains(mover.Kind) ? mover
        : this._custodians.Contains(holder.Kind) ? holder
        : null;
}
