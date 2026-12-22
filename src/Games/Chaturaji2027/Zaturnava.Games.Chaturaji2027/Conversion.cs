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
/// with how the Evangelist worked when it moved before and also be ambiguous towards the resulting conversion". A
/// converter of <paramref name="reaches"/> converts only a line no longer than its reach there (the Witness, the user's
/// issue #740: "If an opposing piece is directly between the Witness and a friendly piece, it converts that opposing
/// piece. Only one opposing piece can be converted per direction").
/// </summary>
internal sealed class Conversion(
    SquareGridTopology grid,
    ImmutableHashSet<PieceKindId> converters,
    ImmutableHashSet<PieceKindId> leaders,
    ImmutableDictionary<PieceKindId, int> reaches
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
    private readonly ImmutableDictionary<PieceKindId, int> _reaches = reaches;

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
            && this.ConverterOf(mover, end, line.Count) is { } converter
                ? line.Select(each => (each, converter.Owner))
                : []
        ),
    ];

    /// <summary>
    /// The converter of the two that reaches a line of <paramref name="length"/>, the mover first; none, if neither.
    /// </summary>
    private Piece? ConverterOf(Piece mover, Piece end, int length) =>
        this.Reaches(mover, length) ? mover
        : this.Reaches(end, length) ? end
        : null;

    /// <summary>Whether the piece converts, and a line of <paramref name="length"/> pieces is in its reach.</summary>
    private bool Reaches(Piece piece, int length) =>
        this._converters.Contains(piece.Kind) && length <= this._reaches.GetValueOrDefault(piece.Kind, int.MaxValue);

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
