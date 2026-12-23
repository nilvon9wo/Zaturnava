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

    /// <summary>
    /// The edition from which a custodian that moves takes a shieldwall: two enemy pieces or more in a row along an
    /// edge, bracketed at both ends by friendly pieces, or by one and the corner, each with a friendly piece just
    /// inward of it (the user's issue #741, 2026-12-22, inspired by Hnefatafl's shieldwall). None before.
    /// </summary>
    public const int ShieldwallEdition = 37;

    /// <summary>
    /// The edition from which a move takes a group of enemy pieces it completely encircles, as Copenhagen Hnefatafl
    /// (the user's issue #741, §4, and open question Q6, answered 2026-12-23). None before.
    /// </summary>
    public const int EnclosureEdition = 43;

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

    /// <summary>
    /// The cells of the pieces a custodian <paramref name="mover"/>, just moved to <paramref name="cell"/>, takes by a
    /// shieldwall (<see cref="ShieldwallEdition"/>): two or more pieces <paramref name="isTaken"/> allows, in a row
    /// along an edge of the board, bracketed at both ends by pieces <paramref name="isFriend"/> allows, or by one such
    /// piece and the board's corner (<see cref="IsCornerAnchor"/>); each with such a piece just inward of it; the mover
    /// one of the brackets, or of the pieces inward.
    /// </summary>
    public ImmutableList<CellId> ShieldwallTakenBy(
        Position position,
        CellId cell,
        Piece mover,
        Func<Piece, bool> isTaken,
        Func<Piece, bool> isFriend
    ) =>
        this._custodians.Contains(mover.Kind)
            ?
            [
                .. Orthogonal
                    .SelectMany(inward => this.WallStartsAbout(cell, inward)
                        .SelectMany(start => this.WallFrom(position, start, inward, isTaken, isFriend))
                    )
                    .Distinct(),
            ]
            : [];

    /// <summary>
    /// The cells of the pieces a move to <paramref name="cell"/> takes by complete encirclement
    /// (<see cref="EnclosureEdition"/>), as Copenhagen Hnefatafl's: each region next to it, of empty cells and pieces
    /// <paramref name="isEnemy"/> allows, from which no orthogonal route through such cells reaches a cell on the
    /// board's edge (so the edge is never part of the wall), walled by the other pieces, friends, at least half of them
    /// custodians; every piece in it <paramref name="isTaken"/> allows. A piece <paramref name="isBerserk"/> allows
    /// counts both ways (the user, 2026-12-23: "berserkers counting for both"): it walls in any enemy, and is taken
    /// itself, enclosed in its own region.
    /// </summary>
    public ImmutableList<CellId> EnclosedBy(
        Position position,
        CellId cell,
        Func<Piece, bool> isEnemy,
        Func<Piece, bool> isBerserk,
        Func<Piece, bool> isTaken
    )
    {
        bool IsOpen(CellId at) =>
            position.PieceAt(at) is not { } piece || (isEnemy(piece) && !isBerserk(piece));
        HashSet<CellId> seen = [cell];
        List<CellId> taken = [];
        foreach (CellId start in this.NeighboursOf(cell))
        {
            Piece? first = position.PieceAt(start);
            bool isSeed = first is null ? IsOpen(start) : isEnemy(first) || isBerserk(first);
            if (seen.Contains(start) || !isSeed)
            {
                continue;
            }

            ImmutableList<CellId> region = this.RegionFrom(start, IsOpen);
            seen.UnionWith(region);
            if (region.Any(this.IsOnEdge) || !this.IsWalled(position, region))
            {
                continue;
            }

            taken.AddRange(region.Where(each => position.PieceAt(each) is { } piece && isTaken(piece)));
        }

        return [.. taken.Distinct()];
    }

    /// <summary>
    /// The cells reached from <paramref name="start"/> orthogonally through those <paramref name="isOpen"/> allows,
    /// <paramref name="start"/> among them whatever it holds.
    /// </summary>
    private ImmutableList<CellId> RegionFrom(CellId start, Func<CellId, bool> isOpen)
    {
        HashSet<CellId> reached = [start];
        Queue<CellId> next = new([start]);
        while (next.TryDequeue(out CellId at))
        {
            foreach (CellId step in this.NeighboursOf(at))
            {
                if (isOpen(step) && reached.Add(step))
                {
                    next.Enqueue(step);
                }
            }
        }

        return [.. reached];
    }

    /// <summary>
    /// Whether the pieces about <paramref name="region"/>, each a friend or berserk as it does not let the region
    /// through, wall it in: at least half of them custodians (the user, 2026-12-23: "Maybe 50%?").
    /// </summary>
    private bool IsWalled(Position position, ImmutableList<CellId> region)
    {
        ImmutableHashSet<CellId> inside = [.. region];
        ImmutableList<Piece> wall =
        [
            .. region
                .SelectMany(this.NeighboursOf)
                .Where(each => !inside.Contains(each))
                .Distinct()
                .Select(position.PieceAt)
                .OfType<Piece>(),
        ];
        return 2 * wall.Count(piece => this._custodians.Contains(piece.Kind)) >= wall.Count;
    }

    /// <summary>The cell's orthogonal neighbours on the board.</summary>
    private ImmutableList<CellId> NeighboursOf(CellId cell) =>
        [.. Orthogonal.Select(way => this._grid.Step(cell, way)).OfType<CellId>()];

    /// <summary>Whether the cell is on the board's edge: off it on one side at least.</summary>
    private bool IsOnEdge(CellId cell) => Orthogonal.Any(way => this._grid.Step(cell, way) is null);

    /// <summary>
    /// The cells on the edge facing <paramref name="inward"/> from which a wall the piece on <paramref name="cell"/>
    /// closes may run: its two neighbours along the edge, if it stands on it; the cell beyond it on the edge, if it
    /// stands just inward of it.
    /// </summary>
    private IEnumerable<CellId> WallStartsAbout(CellId cell, Direction inward)
    {
        Direction outward = new(-inward.First, -inward.Second);
        return this._grid.Step(cell, outward) switch
        {
            null => AlongEdge(inward).Select(way => this._grid.Step(cell, way)).OfType<CellId>(),
            { } edge when this._grid.Step(edge, outward) is null => [edge],
            _ => [],
        };
    }

    /// <summary>
    /// The pieces of the wall along the edge facing <paramref name="inward"/> through <paramref name="start"/>, if it
    /// is one, all taken; none, if it is not.
    /// </summary>
    private ImmutableList<CellId> WallFrom(
        Position position,
        CellId start,
        Direction inward,
        Func<Piece, bool> isTaken,
        Func<Piece, bool> isFriend
    )
    {
        bool IsTaken(CellId at) => position.PieceAt(at) is { } piece && isTaken(piece);
        bool IsFriend(CellId? at) => at is { } friend && position.PieceAt(friend) is { } piece && isFriend(piece);
        ImmutableList<Direction> ways = AlongEdge(inward);
        ImmutableList<CellId> before = this.RunFrom(start, ways[1], IsTaken);
        ImmutableList<CellId> run = before.Reverse().Add(start).AddRange(this.RunFrom(start, ways[0], IsTaken));
        // each end's anchor: 2, a friend; 1, the corner; 0, neither; a friend at one end at least
        int Anchor(CellId? end) => IsFriend(end) ? 2 : this.IsCornerAnchor(end) ? 1 : 0;
        bool isWall = IsTaken(start)
            && run.Count >= 2
            && Anchor(this._grid.Step(run[0], ways[1])) * Anchor(this._grid.Step(run[^1], ways[0])) >= 2
            && run.All(each => IsFriend(this._grid.Step(each, inward)));
        return isWall ? run : [];
    }

    /// <summary>The cells after <paramref name="from"/> along <paramref name="way"/>, while each is taken.</summary>
    private ImmutableList<CellId> RunFrom(CellId from, Direction way, Func<CellId, bool> isTaken) =>
        this._grid.Step(from, way) is { } next && isTaken(next)
            ? this.RunFrom(next, way, isTaken).Insert(0, next)
            : [];

    /// <summary>
    /// Whether a wall's end beyond its row is the board's corner: off the board, the row reaching the corner, or a
    /// corner cell, hostile whatever stands there, as Hnefatafl's corners are.
    /// </summary>
    private bool IsCornerAnchor(CellId? end) => end is not { } cell || this.IsCorner(cell);

    /// <summary>The two ways along the edge facing <paramref name="inward"/>.</summary>
    private static ImmutableList<Direction> AlongEdge(Direction inward) =>
        [new(inward.Second, inward.First), new(-inward.Second, -inward.First)];

    /// <summary>Whether the cell is a corner of the board: off it on two sides.</summary>
    private bool IsCorner(CellId cell) => Orthogonal.Count(way => this._grid.Step(cell, way) is null) == 2;

    /// <summary>The custodian of the two, the mover first; none, if neither is one.</summary>
    private Piece? CustodianOf(Piece mover, Piece holder) =>
        this._custodians.Contains(mover.Kind) ? mover
        : this._custodians.Contains(holder.Kind) ? holder
        : null;
}
