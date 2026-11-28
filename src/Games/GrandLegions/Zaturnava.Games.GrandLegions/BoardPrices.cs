using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// What each piece costs, and scores when taken, on a game's own board (pieces.md, Prices for each game): the
/// sheet's value, counted on 8 × 8, adjusted from the board's actual dimensions, never from values set for each size
/// (Stated 2026-11-06). Its reach is counted again from the board's centre, and its promotion premium again over the
/// board's length, 5 at most; the value moves by what each gains or loses (Proposed).
/// </summary>
public static class BoardPrices
{
    private const int ReferenceSide = 8;

    /// <summary>
    /// The edition (<see cref="Engine.Rules.GameState.Edition"/>) from which a premium is counted both ways on a board
    /// not square (<see cref="PremiumAcross"/>), boards having been allowed so the same day (2026-11-13).
    /// </summary>
    public const int BothWaysEdition = GrandLegionsPieces.GuardRepriced;

    /// <summary>
    /// The least a piece costs (Proposed): one that reaches nothing from the centre of a small board, as the Giraffe
    /// on 6 × 6, is still never free, which would let an army fill its kingdom with it.
    /// </summary>
    private const int MinimumPrice = 1;

    private static readonly Seat Upward = new(new SeatId(0), new Direction(0, 1));
    private static readonly SeatId Enemy = new(1);

    /// <summary>
    /// What the chance of promoting adds to each piece's value, as the sheet's promotion premium has it
    /// (<c>Values/grand-legions-premiums.json</c>); none, for a piece not named.
    /// </summary>
    private static readonly ImmutableDictionary<PieceKindId, int> Premiums =
        PieceValues.Of(typeof(BoardPrices).Assembly, QuickGame.GameId + "-premiums");

    private static readonly ImmutableDictionary<PieceKindId, int> ReferenceReaches =
        ReachesOn(ReferenceSide, ReferenceSide);

    private static readonly ConcurrentDictionary<(GrandBoard Board, int Edition), ImmutableDictionary<PieceKindId, int>>
        Priced = new();

    /// <summary>
    /// Each piece's price on <paramref name="board"/>, as it is valued in a game of <paramref name="edition"/>
    /// (<see cref="GrandPiece.ValueAt"/>; as it is now, if none is given); its rivers change none.
    /// </summary>
    public static ImmutableDictionary<PieceKindId, int> On([Required] GrandBoard board, int edition = int.MaxValue) =>
        Priced.GetOrAdd(
            (board with { Rivers = Rivers.None, Course = RiverCourse.ThroughKingdoms }, edition),
            priced => PricesOn(priced.Board, priced.Edition)
        );

    /// <summary>
    /// The catalogue, each piece at its price on <paramref name="board"/>, in a game of <paramref name="edition"/>.
    /// </summary>
    public static ImmutableList<GrandPiece> Catalogue([Required] GrandBoard board, int edition = int.MaxValue)
    {
        ImmutableDictionary<PieceKindId, int> prices = On(board, edition);
        return [.. GrandLegionsPieces.Catalogue.Select(piece => piece with { Value = prices[piece.Id] })];
    }

    private static ImmutableDictionary<PieceKindId, int> PricesOn(GrandBoard board, int edition)
    {
        ImmutableDictionary<PieceKindId, int> reaches = ReachesOn(board.Width, board.Length);
        return GrandLegionsPieces.Catalogue.ToImmutableDictionary(
            piece => piece.Id,
            piece => Math.Max(
                MinimumPrice,
                piece.ValueAt(edition)
                    + reaches[piece.Id]
                    - ReferenceReaches[piece.Id]
                    + PremiumAcross(piece, board, edition)
                    - Premiums.GetValueOrDefault(piece.Id)
            )
        );
    }

    /// <summary>
    /// The premium on <paramref name="board"/> as every seat has it: on a board not square, from
    /// <see cref="BothWaysEdition"/> on, the mean, to the nearest point, of what it is up the board, as seats 0 and 2
    /// face, and across it, as seats 1 and 3 do (Proposed), so that one price is fair to every army; before it, up the
    /// board alone.
    /// </summary>
    private static int PremiumAcross(GrandPiece piece, GrandBoard board, int edition) =>
        edition >= BothWaysEdition
            ? (int)Math.Round(
                (PremiumOn(piece, board, edition)
                    + PremiumOn(piece, board with { Width = board.Length, Length = board.Width }, edition)) / 2.0,
                MidpointRounding.AwayFromZero
            )
            : PremiumOn(piece, board, edition);

    /// <summary>
    /// Each piece's reach from the centre of an empty board (from d4, on 8 × 8), its own player facing up the board:
    /// the cells it could move or capture on, a jump capturing on the cell it jumps; for a hopper, which needs a piece
    /// to hop, with a piece on every cell next to it, if that reaches more.
    /// </summary>
    private static ImmutableDictionary<PieceKindId, int> ReachesOn(int width, int length)
    {
        SquareGridTopology topology = new(width, length);
        MoveGenerator generator = new(topology, GrandLegionsPieces.Kinds);
        CellId centre = topology.CellAt((width - 1) / 2, (length - 1) / 2);
        Position Alone(PieceKindId kind) => Position.Empty.Place(centre, new Piece(new PieceId(0), kind, Upward.Id));
        Position Surrounded(PieceKindId kind) =>
            topology.Resolve(DirectionSets.Any, Upward.Forward)
                .Select((direction, index) => (Cell: topology.Step(centre, direction)!.Value, Id: index + 1))
                .Aggregate(
                    Alone(kind),
                    (around, next) => around.Place(
                        next.Cell,
                        new Piece(new PieceId(next.Id), GrandLegionsPieces.Rook, Enemy)
                    )
                );
        int Reach(Position position) =>
            generator.MovesFrom(position, centre, Upward, _ => true)
                .Select(move => move.Jumped.IsEmpty ? move.To : move.Jumped[0])
                .Concat(generator.AttacksFrom(position, centre, Upward).Select(attack => attack.Target))
                .Distinct()
                .Count();
        return GrandLegionsPieces.Catalogue.ToImmutableDictionary(
            piece => piece.Id,
            piece => Math.Max(Reach(Alone(piece.Id)), Reach(Surrounded(piece.Id)))
        );
    }

    /// <summary>
    /// The premium on <paramref name="board"/>: the higher of its own promotion's and, for Infantry not confined to
    /// a palace, the far edge's, a promotion into a stand-in, the Rook (pieces.md, Promotion premium). Each is the
    /// gain, what the promoted piece does more (a leader's worth as a target aside: <see cref="LeaderWorth"/>), over
    /// the board's length, so that it scales with the board, never growing without end as the zone comes near; and
    /// never above <see cref="MostPremium"/> (the user, 2026-11-28: "promotion seems relatively rare so I don't think
    /// it should weigh much into the price ... I don't think promotion potential should ever cost more than 5 points
    /// ... probably 1 or 2 points is much more balanced and reasonable"; "scaling instead of dividing also sounds
    /// reasonable"; till then it was the gain, a leader's worth too, over the rows to the zone, which made the Lance
    /// 34 on the small board).
    /// </summary>
    private static int PremiumOn(GrandPiece piece, GrandBoard board, int edition)
    {
        int DoesOf(PieceKindId kind) =>
            GrandLegionsPieces.ById[kind].ValueAt(edition)
            - (GrandLegionsPieces.ById[kind].Class == PieceClass.Leader ? LeaderWorth : 0);
        int unpromoted = piece.ValueAt(edition) - Premiums.GetValueOrDefault(piece.Id);
        int own = piece.PromotesTo.Count == 0 ? 0 : Scaled(piece.PromotesTo.Max(DoesOf) - unpromoted, board);
        int farEdge = piece.Class == PieceClass.Infantry && !piece.Restrictions.Any(limit => limit.IsConfining)
            ? Scaled(DoesOf(GrandLegionsPieces.Rook) - unpromoted, board)
            : 0;
        return Math.Min(MostPremium, Math.Max(own, farEdge));
    }

    /// <summary>
    /// What a leader is worth as a target, beyond what it does (pieces.md, the leader bonus of 60): left out of a
    /// promotion's gain, as a leader promotion bonus is (Stated 2026-11-25: none).
    /// </summary>
    private const int LeaderWorth = 60;

    /// <summary>The most a promotion's chance ever adds to a piece's price (the user, 2026-11-28: 5).</summary>
    private const int MostPremium = 5;

    /// <summary>A gain spread over the board's length, to the nearest point; none, for none.</summary>
    private static int Scaled(int gain, GrandBoard board) =>
        (int)Math.Round(Math.Max(0, gain) / (double)board.Length, MidpointRounding.AwayFromZero);
}
