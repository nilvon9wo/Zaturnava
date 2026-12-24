using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Conversion, as in Othello (Stated, 2026-11-19, the designer's sheet, the Evangelist): a line of one enemy's pieces,
/// unbroken, in any of the eight directions, running from next to a converter (an <i>Othello piece</i>, one of
/// <paramref name="converters"/>) to its far cap, becomes the converter's player's, each piece where it stands. The far
/// cap is another piece of the converter's player's, or the board's edge, where the cell beyond the line is off the
/// board. A converter of <paramref name="reaches"/> converts only a line no longer than its reach there (the Witness,
/// the user's issue #740: "Only one opposing piece can be converted per direction").
/// <para>
/// What else it takes (the user, 2026-12-24, #759, docs/grand/pieces.md, "Converting by the edge, converting leaders,
/// and converting without moving"), counting the <i>support</i>: Othello pieces of the converter's player on the
/// cells around the line, but for the line's own cells and its two caps. A line of no leader closed by a piece needs
/// nothing more; closed by the edge, one piece needs nothing more, a longer line an Othello leader as its converter and
/// one piece of support. A line holding a leader needs an Othello leader as its converter: closed by an Othello piece,
/// nothing more; closed by any other piece or the edge, one Othello piece of support, and one more for each leader with
/// none of them beside it, but one fewer for an Othello leader among them, never under one. A Witness, no leader,
/// converts a leader with an Othello leader opposite it; with any other Othello piece opposite, and one more beside the
/// leader; or with any other piece of its player's opposite, the edge standing for one, and two more beside it, each
/// other edge at the leader standing for one of these. And a line closed by the edge, any of whose pieces stands in its
/// own player's kingdom (<paramref name="isAtHome"/>), needs one more piece of support.
/// </para>
/// </summary>
internal sealed class Conversion(
    SquareGridTopology grid,
    ImmutableHashSet<PieceKindId> converters,
    ImmutableHashSet<PieceKindId> leaders,
    ImmutableDictionary<PieceKindId, int> reaches,
    Func<Piece, CellId, bool> isAtHome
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

    private static readonly ImmutableList<Direction> Sides = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private readonly SquareGridTopology _grid = grid;
    private readonly ImmutableHashSet<PieceKindId> _converters = converters;
    private readonly ImmutableHashSet<PieceKindId> _leaders = leaders;
    private readonly ImmutableDictionary<PieceKindId, int> _reaches = reaches;
    private readonly Func<Piece, CellId, bool> _isAtHome = isAtHome;

    /// <summary>
    /// The cells of the pieces converted as <paramref name="mover"/> arrives on <paramref name="cell"/> of
    /// <paramref name="position"/>, and the seat each becomes: each line <paramref name="isEnemy"/> allows that a
    /// converter of the mover's player converts there, the move bringing the last piece it needs into place, as the
    /// converter, as the far cap, or as an Othello piece of the support it would not be converted without (the user,
    /// 2026-12-24: "an enemy that steps between Othello pieces is not converted for stepping there").
    /// </summary>
    public ImmutableList<(CellId Cell, SeatId To)> ConvertedBy(
        Position position,
        CellId cell,
        Piece mover,
        Func<SeatId, bool> isEnemy
    )
    {
        if (this._converters.IsEmpty)
        {
            return [];
        }

        Position without = new(position.Occupants.Remove(cell));
        bool IsBroughtIn(Line line) =>
            line.From == cell || line.Cap == cell || !this.IsConverted(without, line);
        return
        [
            .. position.Occupants
                .Where(occupant => occupant.Value.Owner == mover.Owner && this.IsConverter(occupant.Value))
                .SelectMany(converter => Ways.Select(way =>
                    this.LineOf(position, converter.Key, way, (seat, _) => isEnemy(seat))
                ))
                .OfType<Line>()
                .Where(line => this.IsConverted(position, line) && IsBroughtIn(line))
                .SelectMany(line => line.Cells.Select(each => (each, mover.Owner)))
                .Distinct(),
        ];
    }

    /// <summary>Whether the piece converts: an Othello piece.</summary>
    private bool IsConverter(Piece piece) => this._converters.Contains(piece.Kind);

    /// <summary>
    /// The conversions without a move that <paramref name="mayAct"/> allows a converter: of a single enemy piece,
    /// standing between it and an Othello piece of its player's or the edge, as a line closed so is converted, but a
    /// leader with one more Othello piece beside it (the user, 2026-12-24: "a moveless conversion for a piece
    /// sufficently surrounded by Othello pieces ... only for single piece conversions, not line conversions").
    /// </summary>
    public IEnumerable<(CellId Converter, CellId Target)> StandingOf(
        Position position,
        Func<Piece, bool> mayAct,
        Func<SeatId, SeatId, bool> isEnemyOf
    ) =>
        position.Occupants
            .Where(occupant => this.IsConverter(occupant.Value) && mayAct(occupant.Value))
            .SelectMany(converter => Ways.Select(way => this.LineOf(position, converter.Key, way, isEnemyOf)))
            .OfType<Line>()
            .Where(line => line.Cells.Count == 1 && this.IsClosedByOthello(position, line))
            .Where(line => this.IsConvertedStanding(position, line))
            .Select(line => (line.From, line.Cells[0]));

    /// <summary>Whether the edge closes the line, or an Othello piece does.</summary>
    private bool IsClosedByOthello(Position position, Line line) =>
        line.Cap is not { } cap || this.IsConverter(position.PieceAt(cap)!);

    /// <summary>
    /// Whether the line stands converted without a move: as <see cref="IsConverted"/>, but a leader with one more
    /// Othello piece beside it, so as converted were any one of those beside it gone.
    /// </summary>
    private bool IsConvertedStanding(Position position, Line line) =>
        !this._leaders.Contains(position.PieceAt(line.Cells[0])!.Kind)
            ? this.IsConverted(position, line)
            : this.Support(position, line, [line.Cells[0]])
                .Any(beside => this.IsConverted(new Position(position.Occupants.Remove(beside)), line));

    /// <summary>
    /// The line of enemy pieces going <paramref name="way"/> from the converter on <paramref name="from"/>, all one
    /// seat's, and its far cap, a piece of the converter's player's or the edge; none, if an empty cell, another
    /// seat's piece or nothing ends it, or it is longer than the converter reaches.
    /// </summary>
    private Line? LineOf(Position position, CellId from, Direction way, Func<SeatId, SeatId, bool> isEnemyOf)
    {
        Piece converter = position.PieceAt(from)!;
        int reach = this._reaches.GetValueOrDefault(converter.Kind, int.MaxValue);
        ImmutableList<CellId> cells = [];
        CellId at = from;
        while (this._grid.Step(at, way) is { } next && position.PieceAt(next) is { } piece)
        {
            if (piece.Owner == converter.Owner)
            {
                return cells.IsEmpty || cells.Count > reach ? null : new Line(from, cells, next);
            }

            bool isAnotherSeats = !cells.IsEmpty && position.PieceAt(cells[0])!.Owner != piece.Owner;
            if (!isEnemyOf(piece.Owner, converter.Owner) || isAnotherSeats)
            {
                return null;
            }

            cells = cells.Add(next);
            at = next;
        }

        return this._grid.Step(at, way) is null && !cells.IsEmpty && cells.Count <= reach
            ? new Line(from, cells, null)
            : null;
    }

    /// <summary>Whether the line is converted, its converter, cap and support as they stand.</summary>
    private bool IsConverted(Position position, Line line)
    {
        Piece? cap = line.Cap is { } capCell ? position.PieceAt(capCell) : null;
        bool IsLeaderOn(CellId cell) => this._leaders.Contains(position.PieceAt(cell)!.Kind);
        bool isLeading = IsLeaderOn(line.From);
        ImmutableList<CellId> leaders = [.. line.Cells.Where(IsLeaderOn)];
        int home = line.Cap is null && line.Cells.Any(each => this._isAtHome(position.PieceAt(each)!, each)) ? 1 : 0;
        ImmutableList<CellId> support = this.Support(position, line, line.Cells);
        // one more Othello piece for each leader with none beside it, but one fewer for an Othello leader beside the
        // line (the user, 2026-12-24: "increase the number of othello pieces by one for each leader who doesn't have
        // an Othello piece immediately next to him")
        int unsupported = leaders.Count(leader => this.Support(position, line, [leader]).IsEmpty);
        int needed = Math.Max(1, 1 + unsupported - (support.Any(IsLeaderOn) ? 1 : 0));
        return (leaders.IsEmpty, isLeading) switch
        {
            (true, _) when cap is not null => true,
            (true, _) when line.Cells.Count == 1 => support.Count >= home,
            (true, var isLeader) => isLeader && support.Count >= 1 + home,
            (false, true) when cap is not null && this.IsConverter(cap) => true,
            (false, true) => support.Count >= needed + home,
            (false, false) => line.Cells.Count == 1
                && support.Count >= Math.Max(0, this.WitnessNeeds(cap) - this.EdgesAt(line)) + home,
        };
    }

    /// <summary>
    /// What a converter that is no leader needs beside the leader it would convert, but for the edges: none, an Othello
    /// leader opposite; one, another Othello piece; two, any other piece of its player's, or the edge.
    /// </summary>
    private int WitnessNeeds(Piece? cap) =>
        cap is null || !this.IsConverter(cap) ? 2
        : this._leaders.Contains(cap.Kind) ? 0
        : 1;

    /// <summary>
    /// The edges at the line's one piece that stand for a piece beside it: each side of it off the board, but for the
    /// edge closing the line.
    /// </summary>
    private int EdgesAt(Line line) =>
        Sides.Count(side => this._grid.Step(line.Cells[0], side) is null) - (line.Cap is null ? 1 : 0);

    /// <summary>
    /// The Othello pieces of the converter's player around <paramref name="cells"/>, any of the eight cells about each,
    /// but the line's own cells and its two caps.
    /// </summary>
    private ImmutableList<CellId> Support(Position position, Line line, IEnumerable<CellId> cells)
    {
        SeatId player = position.PieceAt(line.From)!.Owner;
        bool IsOff(CellId cell) => cell == line.From || cell == line.Cap || line.Cells.Contains(cell);
        bool IsOthelloOfPlayer(CellId cell) =>
            position.PieceAt(cell) is { } piece && piece.Owner == player && this.IsConverter(piece);
        return
        [
            .. cells.SelectMany(each => Ways.Select(way => this._grid.Step(each, way)))
                .OfType<CellId>()
                .Distinct()
                .Where(each => !IsOff(each) && IsOthelloOfPlayer(each)),
        ];
    }

    /// <summary>
    /// A line of enemy pieces, <see cref="Cells"/>, running from the converter on <see cref="From"/> to its far cap, a
    /// piece on <see cref="Cap"/>, or the edge where none.
    /// </summary>
    private sealed record Line(CellId From, ImmutableList<CellId> Cells, CellId? Cap);
}
