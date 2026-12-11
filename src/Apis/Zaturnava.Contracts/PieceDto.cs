using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>A piece on the board: its kind's id and display name, its owner's seat, and its cell.</summary>
public sealed record PieceDto(int Id, string Kind, string Name, int Owner, int Cell)
{
    /// <summary>How it is marked, if by an emblem and letters; none, for a kind drawn as itself.</summary>
    public PieceMarkDto? Mark { get; init; }

    /// <summary>
    /// How it moves drawn where it stands, if where it stands changes that, as a palace it stands in does a Guard's;
    /// else none, its kind's drawing telling all.
    /// </summary>
    public MoveDiagramDto? Diagram { get; init; }

    /// <summary>
    /// Whether it is a mercenary, which whoever takes it may hire: by its kind, or as what a mercenary was promoted
    /// into, whatever its kind now.
    /// </summary>
    public bool IsMercenary { get; init; }

    /// <summary>
    /// The restrictions bought off for it (specification §7), each "movement" or "area"; none, if none was.
    /// </summary>
    public ImmutableList<string> Lifted { get; init; } = [];

    /// <summary>
    /// How it moves with those restrictions bought off, drawn, for its card to show if the player likes; none, for a
    /// piece with none, or a server that draws nothing.
    /// </summary>
    public MoveDiagramDto? LiftedDiagram { get; init; }

    /// <summary>
    /// The cells of the pieces that block its lame leaps (a Xiangqi Horse's, an Elephant's) or its slides (a Rook's)
    /// now, for the board to mark while it is picked up; none, for a piece nothing blocks so.
    /// </summary>
    // ReSharper disable once CollectionNeverUpdated.Global - set whole by the server's view, as every list here is
    public ImmutableList<int> Blockers { get; init; } = [];

    /// <summary>The cells its leaps or slides would reach but for those pieces, the first along each way.</summary>
    // ReSharper disable once CollectionNeverUpdated.Global - set whole by the server's view, as every list here is
    public ImmutableList<int> Blocked { get; init; } = [];

    /// <summary>
    /// The cells it could move to as the board stands, were it its army's turn, the dice aside, as the rules let it:
    /// empty, or held by a piece it would take, an enemy's, or its own team's where the rules allow that; and every
    /// cell it attacks, whatever stands there, so what it guards: one of its own team's pieces, a Pawn's empty
    /// diagonal; none, for a piece that cannot move, or a server that says nothing.
    /// </summary>
    // ReSharper disable once CollectionNeverUpdated.Global - set whole by the server's view, as every list here is
    public ImmutableList<int> Reach { get; init; } = [];

    /// <summary>
    /// The cells of the pieces its moves would take beyond where they go: jumped over, held in custody, taken in
    /// passing; none, for a piece whose moves take only what they land on.
    /// </summary>
    // ReSharper disable once CollectionNeverUpdated.Global - set whole by the server's view, as every list here is
    public ImmutableList<int> Takes { get; init; } = [];

    /// <summary>The cells of the pieces its moves would convert to another army, as an Othello piece does.</summary>
    // ReSharper disable once CollectionNeverUpdated.Global - set whole by the server's view, as every list here is
    public ImmutableList<int> Converts { get; init; } = [];

    /// <summary>
    /// Which way it faces, if its moves depend on it, as a Pawn's or a Lance's do; none, for a piece that moves alike
    /// whichever way its army faces, or a server that says nothing.
    /// </summary>
    public FacingDto? Facing { get; init; }

    /// <summary>The moves it could make by special powers as the board stands: castling, a face-off...</summary>
    // ReSharper disable once CollectionNeverUpdated.Global - set whole by the server's view, as every list here is
    public ImmutableList<SpecialMoveDto> Specials { get; init; } = [];
}
