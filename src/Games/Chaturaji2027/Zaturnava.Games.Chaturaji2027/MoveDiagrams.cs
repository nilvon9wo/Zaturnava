using System.Collections.Concurrent;
using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Each kind's <see cref="MoveDiagram"/> (Proposed), found by the same move generator a game's moves are: the piece
/// alone on an empty board <see cref="Side"/> cells square, on its centre, facing up; where it may move, there; and
/// where it may capture, an enemy put on each cell in turn. A kind that hops is drawn with a piece of its own two
/// cells out along each line it hops on, to hop over; one a river holds back (<paramref name="riverBound"/>), with a
/// river just ahead of it, and nothing across it (the user's report of 2026-11-12: "Pictures speak 1000 words!").
/// One that steps along a palace's lines (<paramref name="palaceSteppers"/>) stands on the throne of a palace about it,
/// stepping along each line to a cell one step away, as <see cref="PalaceSteps"/> lets it, those of
/// <paramref name="forwardPalaceSteppers"/> only forward; either is drawn on an open board too, for the player to
/// switch to. One that slides along them (<paramref name="palaceSliders"/>) is drawn so too, sliding as
/// <see cref="PalaceSlides"/> lets it; one that hops along them (<paramref name="palaceHoppers"/>), with a piece of its
/// own on the palace's middle cell to hop over, its hops along the palace's lines and its own drawn alike. Pieces put
/// in its way, where they stop it most, and, for a kind of <paramref name="custodians"/>, a
/// capture by custody, are drawn for the player to ask for. What else the board or the game's rules add (the two-cell
/// first move) is not drawn: the kind's powers and restrictions tell of it.
/// </summary>
internal sealed class MoveDiagrams(
    ImmutableDictionary<PieceKindId, PieceKind> kinds,
    ImmutableHashSet<PieceKindId> riverBound,
    ImmutableHashSet<PieceKindId> palaceSteppers,
    ImmutableHashSet<PieceKindId> forwardPalaceSteppers,
    ImmutableHashSet<PieceKindId> custodians,
    ImmutableHashSet<PieceKindId> sidewaysAcrossRiver,
    ImmutableHashSet<PieceKindId> palaceBound,
    ImmutableHashSet<PieceKindId> palaceSliders,
    ImmutableHashSet<PieceKindId> palaceHoppers
)
{
    /// <summary>As wide as the farthest leap of the catalogue, four cells, either side of the centre.</summary>
    public const int Side = 9;

    private const int Middle = Side / 2;

    private static readonly SquareGridTopology Grid = new(Side, Side);
    private static readonly CellId Centre = Grid.CellAt(Middle, Middle);
    private static readonly Seat Facing = new(new SeatId(0), new Direction(0, 1));
    private static readonly SeatId Enemy = new(1);
    private static readonly PieceKindId Stand = new("diagram-stand");

    /// <summary>A palace's lines on the diagram's board, whoever steps along them.</summary>
    private static readonly PalaceSteps Lines = new(Grid, [], []);

    /// <summary>The 3 × 3 palace about the centre, its throne, row by row from the bottom.</summary>
    private static readonly ImmutableList<CellId> Palace =
    [
        .. Enumerable.Range(Middle - 1, 3)
            .SelectMany(row => Enumerable.Range(Middle - 1, 3).Select(column => Grid.CellAt(column, row))),
    ];

    private readonly ImmutableDictionary<PieceKindId, PieceKind> _kinds = kinds;
    private readonly MoveGenerator _moves = new(Grid, kinds);
    private readonly ConcurrentDictionary<PieceKindId, MoveDiagram> _drawn = new();
    private readonly ConcurrentDictionary<PieceKindId, MoveDiagram> _open = new();
    private readonly PalaceSlides _slides = new(Grid, palaceSliders, palaceHoppers, [], 0);

    public MoveDiagram Of(PieceKindId kind) => this._drawn.GetOrAdd(kind, this.DrawWithTerrain);

    /// <summary>Whether a piece of <paramref name="kind"/> steps, slides or hops along a palace's lines.</summary>
    public bool IsLined(PieceKindId kind) => palaceSteppers.Contains(kind) || this._slides.IsLined(kind);

    /// <summary>
    /// A kind that steps, slides or hops along a palace's lines drawn in a palace of <paramref name="palace"/>'s cells,
    /// its throne on <paramref name="throne"/>, each as far to the piece's right and ahead of it as the piece sees it;
    /// stepping along each line through its cell, as <see cref="PalaceSteps"/> lets it, or sliding or hopping along
    /// them, as <see cref="PalaceSlides"/> does, and moving otherwise as on an open board, which it is drawn on too
    /// (the user's report of 2026-11-15, B6). A hopper is drawn with a piece of its own on the palace's middle cell, to
    /// hop over, there and along its own lines alike.
    /// </summary>
    public MoveDiagram InPalace(
        PieceKindId kind,
        ImmutableList<(int Right, int Ahead)> palace,
        (int Right, int Ahead) throne
    )
    {
        ImmutableList<CellId> cells = [.. palace.Select(At)];
        // a hopper: a piece of its own to hop on the palace's middle, and those it is drawn with on an open board, so
        // that what it does in the palace is drawn beside what it does anywhere
        // - but none on a line the palace's own lies on, which would stand behind it, blocking the hop
        ImmutableList<CellId> middle = palaceHoppers.Contains(kind) ? MiddleOf(cells) : [];
        ImmutableList<CellId> screens =
        [
            .. middle.Concat(
                palaceHoppers.Contains(kind)
                    ? ScreensFor(this._kinds[kind]).Where(open => !middle.Any(own => IsOnLineWith(open, own)))
                    : []
            ),
        ];
        Position stood = WithStands(Alone(kind), screens);
        ImmutableList<int> steps =
        [
            .. (palaceSteppers.Contains(kind) ? Lines.NeighboursOn(cells, At(throne), Centre) : [])
                .Where(cell => !forwardPalaceSteppers.Contains(kind) || Grid.RowOf(cell) > Middle)
                .Concat(this._slides.ReachOn(stood, cells, At(throne), Centre, kind, isFree: false))
                .Where(cell => stood.PieceAt(cell) is null)
                .Select(cell => cell.Value),
        ];
        MoveDiagram open = screens.IsEmpty ? this.Open(kind) : this.Hopping(stood, screens);
        ImmutableHashSet<int> inside = [.. cells.Select(cell => cell.Value)];
        ImmutableList<int> Held(IEnumerable<int> reached) =>
        [
            .. reached
                .Concat(steps)
                .Distinct()
                .Where(cell => !palaceBound.Contains(kind) || inside.Contains(cell))
                .Order(),
        ];
        return open with
        {
            Moves = Held(open.Moves),
            Captures = Held(open.Captures),
            Palace = [.. cells.Select(cell => cell.Value)],
            Throne = At(throne).Value,
            Elsewhere = this.OpenUnlessHeld(kind),
        };
    }

    /// <summary>Whether <paramref name="cell"/> and <paramref name="other"/> lie one way from the centre.</summary>
    private static bool IsOnLineWith(CellId cell, CellId other)
    {
        (int across, int up) = (Grid.ColumnOf(cell) - Middle, Grid.RowOf(cell) - Middle);
        (int otherAcross, int otherUp) = (Grid.ColumnOf(other) - Middle, Grid.RowOf(other) - Middle);
        return across * otherUp == up * otherAcross && (across * otherAcross) + (up * otherUp) > 0;
    }

    /// <summary>A piece of <paramref name="kind"/> alone on the diagram's board, on its centre.</summary>
    private static Position Alone(PieceKindId kind) =>
        Position.Empty.Place(Centre, new Piece(new PieceId(0), kind, Facing.Id));

    /// <summary>
    /// The cell of <paramref name="cells"/> nearest their middle, but the centre, where the piece stands, the lowest
    /// first of any as near.
    /// </summary>
    private static ImmutableList<CellId> MiddleOf(ImmutableList<CellId> cells)
    {
        double column = cells.Average(Grid.ColumnOf);
        double row = cells.Average(Grid.RowOf);
        return
        [
            .. cells
                .Where(cell => cell != Centre)
                .OrderBy(cell => Math.Pow(Grid.ColumnOf(cell) - column, 2) + Math.Pow(Grid.RowOf(cell) - row, 2))
                .ThenBy(cell => cell.Value)
                .Take(1),
        ];
    }

    /// <summary>
    /// A hopper's own moves, with pieces of its own on <paramref name="screens"/> in <paramref name="stood"/> to hop
    /// over: where it lands, and so where it may capture.
    /// </summary>
    private MoveDiagram Hopping(Position stood, ImmutableList<CellId> screens)
    {
        ImmutableList<int> reached =
        [
            .. this.MovesOn(stood)
                .Where(move => move.Captured is null)
                .Select(move => move.To.Value)
                .Distinct()
                .Order(),
        ];
        return new MoveDiagram(Side, reached, reached, [.. screens.Select(cell => cell.Value)]);
    }

    /// <summary>
    /// <paramref name="kind"/> on an open board, to draw beside it by its river or in its palace; none, for a kind its
    /// palace holds, as the Xiangqi General: out of it only by a power, drawn as that power (the user's report of
    /// 2026-11-19: outside the palace is the exception, not a toggle).
    /// </summary>
    private MoveDiagram? OpenUnlessHeld(PieceKindId kind) => palaceBound.Contains(kind) ? null : this.Open(kind);

    /// <summary>
    /// A palace about a piece on its back left corner: each cell as far to the piece's right and ahead as the piece
    /// sees it.
    /// </summary>
    private static readonly ImmutableList<(int Right, int Ahead)> Cornered =
    [
        .. Enumerable.Range(0, 3).SelectMany(ahead => Enumerable.Range(0, 3).Select(right => (right, ahead))),
    ];

    /// <summary>
    /// A palace about a piece in the middle of its back side: each cell as far to the piece's right and ahead as the
    /// piece sees it.
    /// </summary>
    private static readonly ImmutableList<(int Right, int Ahead)> Sided =
    [
        .. Enumerable.Range(0, 3).SelectMany(ahead => Enumerable.Range(-1, 3).Select(right => (right, ahead))),
    ];

    /// <summary>The cell as far to the right of the centre and ahead of it as <paramref name="seen"/> says.</summary>
    private static CellId At((int Right, int Ahead) seen) => Grid.CellAt(Middle + seen.Right, Middle + seen.Ahead);

    /// <summary>
    /// The kind drawn by its river or in its palace, if either holds it or it steps along a palace's lines, with the
    /// kind drawn on an open board beside; one stepping along a palace's lines, on its throne in its palace's corner
    /// too, every line running to that corner (the user's reports of 2026-11-19 and 2026-11-20, of the Janggi
    /// Soldier's card), and on its throne in the middle of its palace's side (the user, 2026-12-02); one
    /// stepping sideways only across a river (sidewaysAcrossRiver), on its own side, without its sideways steps, with
    /// the kind across the river beside (the user's report of 2026-11-19, of a Xiangqi Soldier's card always stepping
    /// sideways); else on an open board alone.
    /// </summary>
    private MoveDiagram DrawWithTerrain(PieceKindId kind) =>
        (
            riverBound.Contains(kind) || this.IsLined(kind) || palaceBound.Contains(kind),
            sidewaysAcrossRiver.Contains(kind)
        ) switch
        {
            // a hopper on the throne in its palace's centre could never hop along the palace's lines, as nothing lies
            // beyond the corners: drawn in a corner instead, to hop the throne (the user's report of 2026-12-20,
            // 294d109a: the Janggi Cannon's palace looked no different from an open board)
            (true, _) => (palaceHoppers.Contains(kind)
                ? this.InPalace(kind, Cornered, (1, 1))
                : this.Draw(kind, isOnTerrain: true)) with
            {
                Elsewhere = this.OpenUnlessHeld(kind),
                Alternates = this.IsLined(kind)
                    ?
                    [
                        // the throne in its palace's corner, the piece on it, its lines all running to that corner,
                        // not the centre (the user's word of 2026-11-20: "Off the throne" did not show anything useful)
                        new NamedDiagram(
                            "Throne in a corner",
                            this.InPalace(kind, Cornered, (0, 0)) with { Elsewhere = null }
                        ),
                        // the throne at the middle of its palace's back side, the piece on it, its lines fanning out
                        // ahead (the user, 2026-12-02: the lines differ with the throne in the centre, corner or sides)
                        new NamedDiagram(
                            "Throne on a side",
                            this.InPalace(kind, Sided, (0, 0)) with { Elsewhere = null }
                        ),
                    ]
                    : [],
            },
            (_, true) => OnOwnSide(this.Open(kind)) with
            {
                Alternates = [new NamedDiagram("Across a river", this.Open(kind))],
            },
            _ => this.Open(kind),
        };

    /// <summary><paramref name="across"/>, without the cells across the centre's row: forward and back only.</summary>
    private static MoveDiagram OnOwnSide(MoveDiagram across)
    {
        static ImmutableList<int> Kept(ImmutableList<int> cells) =>
            [.. cells.Where(cell => cell == Centre.Value || cell / Side != Middle)];
        return across with
        {
            Moves = Kept(across.Moves),
            Captures = Kept(across.Captures),
            Leaps = Kept(across.Leaps),
            Obstacles = Kept(across.Obstacles),
            Obstructed = Kept(across.Obstructed),
            CaptureObstacles = Kept(across.CaptureObstacles),
            CaptureObstructed = Kept(across.CaptureObstructed),
        };
    }

    /// <summary>The kind drawn on an open board, no river nor palace about it.</summary>
    public MoveDiagram Open(PieceKindId kind) =>
        this._open.GetOrAdd(kind, open => this.Draw(open, isOnTerrain: false));

    private MoveDiagram Draw(PieceKindId kind, bool isOnTerrain)
    {
        ImmutableList<CellId> screens = ScreensFor(this._kinds[kind]);
        Position alone = screens.Aggregate(
            Alone(kind),
            (position, screen) => position.Place(screen, new Piece(new PieceId(1), Stand, Facing.Id))
        );
        int? riverRow = isOnTerrain && riverBound.Contains(kind) ? Middle + 1 : null;
        ImmutableHashSet<CellId> reached = this.ReachedOn(alone, riverRow);
        ImmutableList<Move> jumps = this.JumpsOn(alone, this._kinds[kind]);
        ImmutableList<CellId> palace =
            isOnTerrain && (this.IsLined(kind) || palaceBound.Contains(kind)) ? Palace : [];
        bool isHeld = isOnTerrain && palaceBound.Contains(kind);
        ImmutableList<CellId> obstacles = ObstaclesOn(alone, riverRow, position => this.ReachedOn(position, riverRow));
        ImmutableHashSet<CellId> unobstructed = this.ReachedOn(WithStands(alone, obstacles), riverRow);
        ImmutableHashSet<CellId> captures =
        [
            .. Grid.Cells.Where(cell =>
                alone.PieceAt(cell) is null && IsOnNearBank(cell, riverRow) && this.MayCapture(alone, cell)
            ),
        ];
        ImmutableList<CellId> captureObstacles = ObstaclesOn(alone, riverRow, CapturesOn);
        ImmutableHashSet<CellId> captureObstructed =
            captures.Except(captureObstacles).Except(CapturesOn(WithStands(alone, captureObstacles)));
        ImmutableList<CellId> palaceSteps = palaceSteppers.Contains(kind)
            ?
            [
                .. palace
                    .Where(cell => cell != Centre)
                    .Where(cell => !forwardPalaceSteppers.Contains(kind) || Grid.RowOf(cell) > Middle),
            ]
            : [.. this._slides.ReachOn(alone, palace, Centre, Centre, kind, isFree: false).Where(IsEmpty)];
        bool IsKept(CellId cell) => !isHeld || palace.Contains(cell);
        bool IsEmpty(CellId cell) => alone.PieceAt(cell) is null;
        return new MoveDiagram(
            Side,
            [.. reached.Concat(palaceSteps).Where(IsKept).Select(cell => cell.Value).Distinct().Order()],
            [
                .. Grid.Cells
                    .Where(cell => alone.PieceAt(cell) is null)
                    .Where(cell => IsOnNearBank(cell, riverRow))
                    .Where(cell => this.MayCapture(alone, cell))
                    .Concat(jumps.SelectMany(jump => jump.Jumped))
                    .Concat(palaceSteps)
                    .Where(IsKept)
                    .Select(cell => cell.Value)
                    .Distinct()
                    .Order(),
            ],
            [.. screens.Select(screen => screen.Value)]
        )
        {
            Jumps = [.. jumps.Select(jump => jump.To.Value).Distinct().Order()],
            Palace = [.. palace.Select(cell => cell.Value)],
            IsPalaceLined = this.IsLined(kind),
            RiverRow = riverRow,
            Obstacles = [.. obstacles.Select(cell => cell.Value).Order()],
            Obstructed =
            [
                .. reached.Except(obstacles).Except(unobstructed).Select(cell => cell.Value).Order(),
            ],
            Custody = custodians.Contains(kind) ? CustodyOn(reached) : null,
            Leaps =
            [
                .. reached.Where(cell => IsFar(cell) && this.IsLeapt(alone, cell)).Select(cell => cell.Value).Order(),
            ],
            CaptureObstacles = [.. captureObstacles.Select(cell => cell.Value).Order()],
            CaptureObstructed = [.. captureObstructed.Select(cell => cell.Value).Order()],
        };

        // The cells of its captures it may still capture on, with the pieces of position in its way.
        ImmutableHashSet<CellId> CapturesOn(Position position) =>
            [.. captures.Where(cell => position.PieceAt(cell) is null && this.MayCapture(position, cell))];
    }

    /// <summary>Whether <paramref name="cell"/> is farther from the centre than the cells around it.</summary>
    private static bool IsFar(CellId cell) =>
        Math.Max(Math.Abs(Grid.ColumnOf(cell) - Middle), Math.Abs(Grid.RowOf(cell) - Middle)) > 1;

    /// <summary>
    /// Whether the piece reaches <paramref name="target"/> by leaping: still, with every other cell filled, so that
    /// nothing it could slide through is left empty.
    /// </summary>
    private bool IsLeapt(Position alone, CellId target)
    {
        Position crowded = Grid.Cells
            .Where(cell => cell != target && alone.PieceAt(cell) is null)
            .Aggregate(alone, (position, cell) => position.Place(cell, new Piece(new PieceId(4), Stand, Facing.Id)));
        return this.MovesOn(crowded).Any(move => move.To == target);
    }

    /// <summary>The empty cells the piece may move to, short of the river, if any.</summary>
    private ImmutableHashSet<CellId> ReachedOn(Position position, int? riverRow) =>
    [
        .. this.MovesOn(position)
            .Where(move => move.Captured is null)
            .Select(move => move.To)
            .Where(cell => IsOnNearBank(cell, riverRow)),
    ];

    /// <summary>
    /// For a kind pieces in its way stop, as a Rook's slide or a Xiangqi Horse's leg is (the user's report of
    /// 2026-11-15, C2: pieces in the way, not red crosses): the cell a piece on which would stop it reaching the most
    /// other cells (<paramref name="reachedOn"/>: where it moves, or where it captures), the foremost of those, then
    /// the nearest the middle column, then the leftmost; and a second such cell, chosen the same way, if a piece there
    /// would stop it reaching yet more. None, for a kind nothing stops.
    /// </summary>
    private static ImmutableList<CellId> ObstaclesOn(
        Position alone,
        int? riverRow,
        Func<Position, ImmutableHashSet<CellId>> reachedOn
    ) =>
        Enumerable.Range(0, 2).Aggregate(
            ImmutableList<CellId>.Empty,
            (chosen, _) =>
            {
                Position stood = WithStands(alone, chosen);
                ImmutableHashSet<CellId> before = reachedOn(stood);
                (CellId Cell, int Stopped)? best = Grid.Cells
                    .Where(cell => stood.PieceAt(cell) is null && IsOnNearBank(cell, riverRow))
                    .Select(cell => (
                        Cell: cell,
                        Stopped: before.Remove(cell).Except(reachedOn(WithStands(stood, [cell]))).Count
                    ))
                    .Where(candidate => candidate.Stopped > 0)
                    .OrderByDescending(candidate => candidate.Stopped)
                    .ThenByDescending(candidate => Grid.RowOf(candidate.Cell))
                    .ThenBy(candidate => Math.Abs(Grid.ColumnOf(candidate.Cell) - Middle))
                    .ThenBy(candidate => Grid.ColumnOf(candidate.Cell))
                    .Select(candidate => ((CellId, int)?)candidate)
                    .FirstOrDefault();
                return best is { } found ? chosen.Add(found.Cell) : chosen;
            }
        );

    /// <summary><paramref name="position"/>, with a piece of the piece's own side on each of
    /// <paramref name="cells"/>.</summary>
    private static Position WithStands(Position position, IEnumerable<CellId> cells) =>
        cells.Aggregate(position, (stood, cell) => stood.Place(cell, new Piece(new PieceId(3), Stand, Facing.Id)));

    /// <summary>
    /// For a kind that takes by custody: it moves two cells forward, if it may, else one, next to an enemy just
    /// beyond, which a piece of its own side beyond that holds with it; none, if it may move forward neither.
    /// </summary>
    private static CustodyExample? CustodyOn(ImmutableHashSet<CellId> reached) =>
        ((int[])[2, 1])
            .Where(distance => reached.Contains(Grid.CellAt(Middle, Middle + distance)))
            .Select(distance => new CustodyExample(
                Grid.CellAt(Middle, Middle + distance).Value,
                Grid.CellAt(Middle, Middle + distance + 1).Value,
                Grid.CellAt(Middle, Middle + distance + 2).Value
            ))
            .FirstOrDefault();

    /// <summary>Whether <paramref name="cell"/> is short of the river at <paramref name="riverRow"/>, if any.</summary>
    private static bool IsOnNearBank(CellId cell, int? riverRow) => Grid.RowOf(cell) < (riverRow ?? Side);

    /// <summary>
    /// A piece to hop over two cells out along each direction the kind hops (the user's report of 2026-11-12, of a
    /// Cannon's card showing it hop forward only); none, for a kind that never hops.
    /// </summary>
    private static ImmutableList<CellId> ScreensFor(PieceKind kind) =>
    [
        .. kind.Movement
            .Where(rule => rule.IsHopping)
            .SelectMany(rule => Grid.Resolve(rule.Directions, Facing.Forward))
            .Distinct()
            .Select(direction => Grid.CellAt(Middle + (2 * direction.First), Middle + (2 * direction.Second)))
            .OrderBy(cell => cell.Value),
    ];

    /// <summary>
    /// For a kind that jumps: its jumps with an enemy one and three cells out along each line it jumps on, so that it
    /// is drawn landing beyond the first, and then, jumping again, beyond the second; none, for any other kind.
    /// </summary>
    private ImmutableList<Move> JumpsOn(Position alone, PieceKind kind)
    {
        ImmutableList<Direction> lines =
        [
            .. kind.Movement
                .Where(rule => rule.IsJumping)
                .SelectMany(rule => Grid.Resolve(rule.Directions, Facing.Forward))
                .Distinct(),
        ];
        Position victims = lines
            .SelectMany(line => ((int[])[1, 3]).Select(distance => Grid.CellAt(
                Middle + (distance * line.First),
                Middle + (distance * line.Second)
            )))
            .Aggregate(alone, (position, cell) => position.Place(cell, new Piece(new PieceId(5), Stand, Enemy)));
        return lines.IsEmpty ? [] : [.. this.MovesOn(victims).Where(move => !move.Jumped.IsEmpty)];
    }

    /// <summary>Whether the piece may capture on <paramref name="cell"/>, the only enemy put there.</summary>
    private bool MayCapture(Position alone, CellId cell) =>
        this.MovesOn(alone.Place(cell, new Piece(new PieceId(2), Stand, Enemy)))
            .Any(move => move.Captured is not null);

    private ImmutableList<Move> MovesOn(Position position) =>
        this._moves.MovesFrom(position, Centre, Facing, piece => piece.Owner == Enemy);
}
