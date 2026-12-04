using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Conversion, as in Othello (Stated, 2026-11-19, the designer's sheet, the Evangelist): a piece that has just moved
/// converts every unbroken line of enemy pieces, in any of the eight directions from where it stands, that runs from
/// next to it up to another piece of its own player's, if either of the two is one of <paramref name="converters"/>:
/// each of the line's pieces becomes that player's, where it stands. The pieces of a line must all be one enemy's, and
/// none of them a leader (<paramref name="leaders"/>). Any piece of the converter's own player may close the line on a
/// converter standing (the user, 2026-12-04: the same "as if the piece which was arriving ... was the piece that was
/// standing"; "There only needs to be one of any of those pieces"); an ally's may not, which would be "inconsistent
/// with how the Evangelist worked when it moved before and also be ambiguous towards the resulting conversion".
/// </summary>
internal sealed class Conversion(
    SquareGridTopology grid,
    ImmutableHashSet<PieceKindId> converters,
    ImmutableHashSet<PieceKindId> leaders
)
{
    private static readonly ImmutableList<Direction> Ways =
    [
        new(1, 0),
        new(-1, 0),
        new(0, 1),
        new(0, -1),
        new(1, 1),
        new(1, -1),
        new(-1, 1),
        new(-1, -1),
    ];

    private readonly SquareGridTopology _grid = grid;
    private readonly ImmutableHashSet<PieceKindId> _converters = converters;
    private readonly ImmutableHashSet<PieceKindId> _leaders = leaders;

    /// <summary>
    /// The cells of the pieces <paramref name="mover"/>, just moved to <paramref name="cell"/> of
    /// <paramref name="position"/>, converts, and the seat each becomes: each of a line of one seat's pieces that
    /// <paramref name="isEnemy"/> allows, none a leader, bracketed between it and another piece of its own player's,
    /// one of the two a converter, whose player they become.
    /// </summary>
    public ImmutableList<(CellId Cell, SeatId To)> ConvertedBy(
        Position position,
        CellId cell,
        Piece mover,
        Func<SeatId, bool> isEnemy
    ) =>
    [
        .. Ways.SelectMany(way => this.Bracketed(position, cell, way, isEnemy, []) is (
                    { IsEmpty: false } line,
                    { } end
                )
            && end.Owner == mover.Owner
            && this.ConverterOf(mover, end) is { } converter
                ? line.Select(each => (each, converter.Owner))
                : []
        ),
    ];

    /// <summary>The converter of the two, the mover first; none, if neither is one.</summary>
    private Piece? ConverterOf(Piece mover, Piece end) =>
        this._converters.Contains(mover.Kind) ? mover
        : this._converters.Contains(end.Kind) ? end
        : null;

    /// <summary>
    /// <paramref name="line"/>, the enemy pieces met so far going <paramref name="way"/> from <paramref name="at"/>,
    /// all one seat's, none a leader, and those beyond; and the piece that ends it, if one does: none, if an empty cell
    /// or the board's edge does.
    /// </summary>
    private (ImmutableList<CellId> Line, Piece? End) Bracketed(
        Position position,
        CellId at,
        Direction way,
        Func<SeatId, bool> isEnemy,
        ImmutableList<CellId> line
    ) =>
        this._grid.Step(at, way) is { } next && position.PieceAt(next) is { } piece
            ? isEnemy(piece.Owner)
                && !this._leaders.Contains(piece.Kind)
                && (line.IsEmpty || position.PieceAt(line[0])!.Owner == piece.Owner)
                    ? this.Bracketed(position, next, way, isEnemy, line.Add(next))
                    : (line, piece)
            : (line, null);
}
