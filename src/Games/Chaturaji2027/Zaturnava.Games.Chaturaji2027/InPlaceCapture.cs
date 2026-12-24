using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Capture in place, of an enemy hemmed in (the user's issues #741, Tafl: "Tafl pieces can execute an enemy piece that
/// has become completely surrounded", and #742, Checkers: "Checker pieces gain an active ability to execute an enemy
/// piece that has become trapped within their formation"; called a capture since 2026-12-24, the user: "we are taking
/// captives, not killing them"): an enemy whose every neighbour, as one of <paramref name="encirclements"/> counts
/// them, is off the board or holds a friendly piece of its family, enough of them, may be taken where it stands by one
/// of those next to it, of an army the seat commands, as a move of that piece; nothing moves. Each piece captures so
/// once a turn at most. An enemy that could move to an empty cell next to it is not hemmed in, though its ring be
/// closed (the user's report 6387f69a, 2026-12-25: a Rook on the edge, its two diagonals inside the board held, "was
/// not hemmed in"; and, of every moveless take, "we need comparable rules for Tafl and Othello pieces"); the rules say
/// which could, as they know its moves.
/// </summary>
internal sealed class InPlaceCapture(SquareGridTopology grid, ImmutableList<Encirclement> encirclements)
{
    private static readonly ImmutableList<Direction> Diagonal = [new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)];
    private static readonly ImmutableList<Direction> Orthogonal = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private readonly SquareGridTopology _grid = grid;
    private readonly ImmutableList<Encirclement> _encirclements = encirclements;

    /// <summary>
    /// The captures in place <paramref name="seat"/> may choose in <paramref name="position"/>: of each piece
    /// <paramref name="isTarget"/> allows, hemmed in by pieces <paramref name="isFriend"/> allows, by each of those
    /// that <paramref name="mayAct"/> allows; only of a piece on a cell <paramref name="isTrapped"/> says has no way
    /// out.
    /// </summary>
    public IEnumerable<CaptureAction> CapturesOf(
        Position position,
        SeatId seat,
        Func<Piece, bool> isTarget,
        Func<Piece, bool> isFriend,
        Func<Piece, bool> mayAct,
        Func<CellId, bool> isTrapped
    ) =>
        position.Occupants
            .Where(occupant => isTarget(occupant.Value))
            .SelectMany(occupant => this._encirclements
                .SelectMany(encirclement => this.HemmersOf(position, occupant.Key, encirclement, isFriend))
                .Where(hemmer => mayAct(position.PieceAt(hemmer)!))
                .ToImmutableList() is { IsEmpty: false } hemmers && isTrapped(occupant.Key)
                    ? hemmers.Select(hemmer => new CaptureAction(seat, hemmer, occupant.Key))
                    : []
            );

    /// <summary>
    /// The cells of the friendly pieces of <paramref name="encirclement"/>'s family about <paramref name="target"/>, on
    /// each of its rings that hems it in: every neighbour of the ring off the board or holding one (or any friendly
    /// piece, if <see cref="Encirclement.IsClosedByAnyFriend"/>), enough of the family.
    /// </summary>
    private IEnumerable<CellId> HemmersOf(
        Position position,
        CellId target,
        Encirclement encirclement,
        Func<Piece, bool> isFriend
    )
    {
        bool IsHemmer(CellId cell) =>
            position.PieceAt(cell) is { } piece && encirclement.Kinds.Contains(piece.Kind) && isFriend(piece);
        bool IsClosed(CellId cell) =>
            encirclement.IsClosedByAnyFriend ? position.PieceAt(cell) is { } piece && isFriend(piece) : IsHemmer(cell);
        return RingsOf(encirclement.Ring)
            .Select(ring => ring.Select(way => this._grid.Step(target, way)).OfType<CellId>().ToImmutableList())
            .Where(around => around.All(IsClosed))
            .Select(around => around.Where(IsHemmer).ToImmutableList())
            .Where(hemmers => hemmers.Count >= encirclement.Fewest)
            .SelectMany(hemmers => hemmers);
    }

    /// <summary>The cells next to <paramref name="cell"/>, all eight, but those off the board.</summary>
    public ImmutableHashSet<CellId> NeighboursOf(CellId cell) =>
        [.. Diagonal.Concat(Orthogonal).Select(way => this._grid.Step(cell, way)).OfType<CellId>()];

    /// <summary>The neighbours, ring by ring, that <paramref name="ring"/> counts.</summary>
    private static ImmutableList<ImmutableList<Direction>> RingsOf(EncirclementRing ring) =>
        ring switch
        {
            EncirclementRing.Diagonal => [Diagonal],
            EncirclementRing.Orthogonal => [Orthogonal],
            _ => [Diagonal, Orthogonal],
        };
}
