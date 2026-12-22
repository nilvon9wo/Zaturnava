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

    /// <summary>
    /// The edition from which a custodian that moves takes a piece against the board's edge, or against an empty
    /// corner cell, as against a piece beyond it (the user's issue #741, 2026-12-22: "An enemy piece can be captured
    /// when it is trapped between a moving friendly Tafl piece and ... The board boundary on the opposite side";
    /// "Corners can also serve as hostile supporting positions"; "The board boundary substitutes for a supporting
    /// piece; it does not become an independently hostile square"). Before it, only a piece held.
    /// </summary>
    public const int EdgeEdition = 36;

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
        Func<Piece, Piece, bool> isHolding,
        bool isEdgeHolding = false
    ) =>
    [
        .. Orthogonal
            .Select(way =>
                this._grid.Step(cell, way) is { } next
                && position.PieceAt(next) is { } taken
                && this.HolderOf(position, next, way, mover, isHolding, isEdgeHolding) is { } custodian
                && isTaken(custodian, taken)
                    ? (next, custodian)
                    : ((CellId, Piece)?)null
            )
            .OfType<(CellId, Piece)>(),
    ];

    /// <summary>
    /// The custodian that takes the piece on <paramref name="taken"/>, held from beyond it along
    /// <paramref name="way"/>: by a piece there, as <paramref name="isHolding"/> allows; or, where
    /// <paramref name="isEdgeHolding"/>, by the board's edge, or an empty corner cell, if the mover is a custodian
    /// (<see cref="EdgeEdition"/>); none, if it is not held.
    /// </summary>
    private Piece? HolderOf(
        Position position,
        CellId taken,
        Direction way,
        Piece mover,
        Func<Piece, Piece, bool> isHolding,
        bool isEdgeHolding
    )
    {
        CellId? beyond = this._grid.Step(taken, way);
        Piece? holder = beyond is { } cell ? position.PieceAt(cell) : null;
        bool isEdge = isEdgeHolding
            && this._custodians.Contains(mover.Kind)
            && (beyond is not { } edge || this.IsCorner(edge));
        return holder is not null
            ? this.CustodianOf(mover, holder) is { } custodian && isHolding(custodian, holder) ? custodian : null
            : isEdge
                ? mover
                : null;
    }

    /// <summary>Whether the cell is a corner of the board: off it on two sides.</summary>
    private bool IsCorner(CellId cell) => Orthogonal.Count(way => this._grid.Step(cell, way) is null) == 2;

    /// <summary>The custodian of the two, the mover first; none, if neither is one.</summary>
    private Piece? CustodianOf(Piece mover, Piece holder) =>
        this._custodians.Contains(mover.Kind) ? mover
        : this._custodians.Contains(holder.Kind) ? holder
        : null;
}
