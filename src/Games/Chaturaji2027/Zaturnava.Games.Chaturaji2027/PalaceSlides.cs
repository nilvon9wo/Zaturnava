using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Slides and hops along a palace's lines (Grand Legions specification §5; the user, 2026-12-20: the Janggi Chariot and
/// Cannon "can correctly follow the lines -- regardless of where the throne is in the palace"). Each line, from a cell
/// of the palace to its throne, is a path, going on past the throne only onto a line that runs straight on, so that a
/// centre throne makes Janggi's X; its cells come in stages, one after another along it, two side by side where the
/// line passes between them. A piece of <paramref name="sliders"/> in a palace slides along any path through its cell,
/// either way: onto any empty cell of each stage it reaches, past a stage only if all of it is empty, and taking what
/// it may on the first stage that is not ("if there is anyone on the line or a square the line goes through, that
/// should be blocking further movements"). A piece of <paramref name="hoppers"/> hops along a path over the first stage
/// that is not empty, which must hold exactly one piece, and that not of <paramref name="unhoppable"/> unless its
/// movement restriction is lifted; onto any empty cell of each stage beyond, past one only if all of it is empty, and
/// taking what it may, but not such a piece, on the first that is not.
/// </summary>
internal sealed class PalaceSlides(
    SquareGridTopology grid,
    ImmutableHashSet<PieceKindId> sliders,
    ImmutableHashSet<PieceKindId> hoppers,
    ImmutableHashSet<PieceKindId> unhoppable,
    int since
)
{
    private readonly SquareGridTopology _grid = grid;
    private readonly ImmutableHashSet<PieceKindId> _sliders = sliders;
    private readonly ImmutableHashSet<PieceKindId> _hoppers = hoppers;
    private readonly ImmutableHashSet<PieceKindId> _unhoppable = unhoppable;
    private readonly int _since = since;
    private readonly PalaceSteps _lines = new(grid, [], []);

    /// <summary>Whether a piece of <paramref name="kind"/> slides or hops along palace lines.</summary>
    public bool IsLined(PieceKindId kind) => this._sliders.Contains(kind) || this._hoppers.Contains(kind);

    /// <summary>Each slide or hop the piece on <paramref name="cell"/> may make along palace lines, as its move.</summary>
    public IEnumerable<Move> MovesFrom(GameState state, CellId cell, Piece piece, Func<Piece, bool> isCapturable) =>
        this.ReachFrom(state, cell, piece)
            .Select(target => new Move(piece, cell, target, state.Position.PieceAt(target)))
            .Where(move => move.Captured is null || isCapturable(move.Captured));

    /// <summary>The cells the piece on <paramref name="cell"/> could take on, sliding or hopping on palace lines.</summary>
    public IEnumerable<Attack> AttacksFrom(GameState state, CellId cell, Piece piece) =>
        this.ReachFrom(state, cell, piece).Select(target => new Attack(piece, cell, target));

    private IEnumerable<CellId> ReachFrom(GameState state, CellId cell, Piece piece) =>
        this.IsLined(piece.Kind) && state.Edition >= this._since
            ? (state.Palaces ?? [])
                .Where(palace => palace.Value.Contains(cell))
                .SelectMany(palace => (state.Thrones ?? []).TryGetValue(palace.Key, out CellId throne)
                    ? this.ReachOn(
                        state.Position,
                        palace.Value,
                        throne,
                        cell,
                        piece.Kind,
                        state.IsLifted(piece, LiftKind.Movement)
                    )
                    : []
                )
                .Distinct()
            : [];

    /// <summary>
    /// Each cell a piece of <paramref name="kind"/> on <paramref name="cell"/> of <paramref name="palace"/>, its throne
    /// on <paramref name="throne"/>, could slide or hop to along the palace's lines, as <paramref name="position"/>
    /// stands, whatever is on it; a hopper hopping any piece, if <paramref name="isFree"/>. None, for a kind that does
    /// neither.
    /// </summary>
    public IEnumerable<CellId> ReachOn(
        Position position,
        ImmutableList<CellId> palace,
        CellId throne,
        CellId cell,
        PieceKindId kind,
        bool isFree
    ) =>
        this.IsLined(kind)
            ? this.PathsThrough(palace, throne, cell)
                .SelectMany(stages => this._hoppers.Contains(kind)
                    ? this.HopsAlong(position, stages, isFree)
                    : SlidesAlong(position, stages)
                )
                .Distinct()
            : [];

    private static IEnumerable<CellId> SlidesAlong(Position position, ImmutableList<ImmutableList<CellId>> stages)
    {
        foreach (ImmutableList<CellId> stage in stages)
        {
            foreach (CellId cell in stage)
            {
                yield return cell;
            }

            if (stage.Any(cell => position.PieceAt(cell) is not null))
            {
                yield break;
            }
        }
    }

    private IEnumerable<CellId> HopsAlong(Position position, ImmutableList<ImmutableList<CellId>> stages, bool isFree)
    {
        bool IsHoppable(Piece piece) => isFree || !this._unhoppable.Contains(piece.Kind);
        int screen = stages.FindIndex(stage => stage.Any(cell => position.PieceAt(cell) is not null));
        ImmutableList<Piece> screened = screen < 0
            ? []
            : [.. stages[screen].Select(position.PieceAt).OfType<Piece>()];
        return screened.Count == 1 && IsHoppable(screened[0])
            ? SlidesAlong(position, [.. stages.Skip(screen + 1)])
                .Where(cell => position.PieceAt(cell) is not { } piece || IsHoppable(piece))
            : [];
    }

    /// <summary>
    /// Each path along the palace's lines through <paramref name="cell"/>, as its stages, from the one after
    /// <paramref name="cell"/>'s on, each way along it.
    /// </summary>
    private IEnumerable<ImmutableList<ImmutableList<CellId>>> PathsThrough(
        ImmutableList<CellId> palace,
        CellId throne,
        CellId cell
    ) =>
        palace
            .Where(start => start != throne)
            .Select(start => this.StagesOf(this.PathOf(palace, throne, start), start, throne))
            .Select(stages => (Stages: stages, At: stages.FindIndex(stage => stage.Contains(cell))))
            .Where(path => path.At >= 0)
            .SelectMany(path => new ImmutableList<ImmutableList<CellId>>[]
            {
                [.. path.Stages.Skip(path.At + 1)],
                [.. path.Stages.Take(path.At).Reverse()],
            })
            .Where(stages => !stages.IsEmpty);

    /// <summary>
    /// The cells of the line from <paramref name="start"/> to <paramref name="throne"/>, and on along a line of the
    /// palace that runs straight on beyond it, if there is one.
    /// </summary>
    private ImmutableList<CellId> PathOf(ImmutableList<CellId> palace, CellId throne, CellId start)
    {
        (int across, int along) = this.OffsetOf(throne, start);
        CellId? beyond = palace
            .Where(end => end != throne)
            .Select(end => (End: end, Offset: this.OffsetOf(throne, end)))
            .Where(end => (end.Offset.Across * along) - (end.Offset.Along * across) == 0
                && (end.Offset.Across * across) + (end.Offset.Along * along) < 0
            )
            .Select(end => (CellId?)end.End)
            .FirstOrDefault();
        ImmutableList<CellId> toThrone = this.LineOf(start, throne);
        return beyond is { } end ? toThrone.AddRange(this.LineOf(throne, end).Skip(1)) : toThrone;
    }

    /// <summary>
    /// <paramref name="path"/>'s cells in stages: those at the same step along the line's longer way across the board
    /// together, so that two cells side by side, which the line passes between, are one stage.
    /// </summary>
    private ImmutableList<ImmutableList<CellId>> StagesOf(ImmutableList<CellId> path, CellId start, CellId throne)
    {
        (int across, int along) = this.OffsetOf(throne, start);
        bool isByColumn = Math.Abs(across) >= Math.Abs(along);
        return
        [
            .. path
                .GroupBy(cell => isByColumn ? this._grid.ColumnOf(cell) : this._grid.RowOf(cell))
                .Select(stage => stage.ToImmutableList()),
        ];
    }

    private (int Across, int Along) OffsetOf(CellId from, CellId to) =>
        (this._grid.ColumnOf(to) - this._grid.ColumnOf(from), this._grid.RowOf(to) - this._grid.RowOf(from));

    /// <summary>
    /// The cells a line from the centre of <paramref name="from"/> to that of <paramref name="to"/> passes through, in
    /// order, as <see cref="PalaceSteps"/> finds them.
    /// </summary>
    private ImmutableList<CellId> LineOf(CellId from, CellId to) => this._lines.PathOf(from, to);
}
