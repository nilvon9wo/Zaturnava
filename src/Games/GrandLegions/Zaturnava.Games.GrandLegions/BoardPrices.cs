using System.Collections.Concurrent;
using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// What each piece costs, and scores when taken, in a game (pieces.md, Prices for each game): its 8 × 8 price, on
/// every board (the user, 2026-11-29: "Let's simplify to the 8x8 price on every board. Making it more expensive either
/// means the game gets slow, we need to increase the budget (which begs the question why we raised the price), or
/// users need to do the work of raising the budget when they create the games"; till then the price moved with the
/// board's reach and length). That is the sheet's value, its promotion premium counted again, 5 at most (Proposed).
/// </summary>
public static class BoardPrices
{
    /// <summary>The side of the board every price is counted on: 8 × 8.</summary>
    private const int ReferenceSide = 8;

    /// <summary>
    /// The least a piece costs (Proposed): never free, which would let an army fill its kingdom with it.
    /// </summary>
    private const int MinimumPrice = 1;

    /// <summary>
    /// What the chance of promoting adds to each piece's value, as the sheet's promotion premium has it
    /// (<c>Values/grand-legions-premiums.json</c>); none, for a piece not named.
    /// </summary>
    private static readonly ImmutableDictionary<PieceKindId, int> Premiums =
        PieceValues.Of(typeof(BoardPrices).Assembly, QuickGame.GameId + "-premiums");

    private static readonly ConcurrentDictionary<int, ImmutableDictionary<PieceKindId, int>> Priced = new();

    /// <summary>
    /// Each piece's price, on every board, as it is valued in a game of <paramref name="edition"/>
    /// (<see cref="GrandPiece.ValueAt"/>; as it is now, if none is given).
    /// </summary>
    public static ImmutableDictionary<PieceKindId, int> On(int edition = int.MaxValue) =>
        Priced.GetOrAdd(edition, PricesIn);

    /// <summary>
    /// The catalogue, each piece at its price and of its class, in a game of <paramref name="edition"/>.
    /// </summary>
    public static ImmutableList<GrandPiece> Catalogue(int edition = int.MaxValue)
    {
        ImmutableDictionary<PieceKindId, int> prices = On(edition);
        return
        [
            .. GrandLegionsPieces.Catalogue.Select(piece =>
                piece with
                {
                    Value = prices[piece.Id],
                    Class = piece.ClassAt(edition),
                    IsCore = QuickArmy.CoreAt(edition).Contains(piece.Id),
                }
            ),
        ];
    }

    private static ImmutableDictionary<PieceKindId, int> PricesIn(int edition) =>
        GrandLegionsPieces.Catalogue.ToImmutableDictionary(
            piece => piece.Id,
            piece => Math.Max(
                MinimumPrice,
                piece.ValueAt(edition) + PremiumOf(piece, edition) - Premiums.GetValueOrDefault(piece.Id)
            )
        );

    /// <summary>
    /// The premium: the higher of its own promotion's and, for Infantry not confined to a palace, the far edge's, a
    /// promotion into a stand-in, the Rook (pieces.md, Promotion premium). Each is the gain, what the promoted piece
    /// does more (a leader's worth as a target aside: <see cref="LeaderWorth"/>), over the 8 × 8 board's length; and
    /// never above <see cref="MostPremium"/> (the user, 2026-11-28: "promotion seems relatively rare so I don't think
    /// it should weigh much into the price ... I don't think promotion potential should ever cost more than 5 points
    /// ... probably 1 or 2 points is much more balanced and reasonable").
    /// </summary>
    private static int PremiumOf(GrandPiece piece, int edition)
    {
        int DoesOf(PieceKindId kind) =>
            GrandLegionsPieces.ById[kind].ValueAt(edition)
            - (GrandLegionsPieces.ById[kind].Class == PieceClass.Leader ? LeaderWorth : 0);
        int unpromoted = piece.ValueAt(edition) - Premiums.GetValueOrDefault(piece.Id);
        int own = piece.PromotesTo.Count == 0 ? 0 : Scaled(piece.PromotesTo.Max(DoesOf) - unpromoted);
        int farEdge = piece.ClassAt(edition) == PieceClass.Infantry
                      && !piece.Restrictions.Any(limit => limit.IsConfining)
            ? Scaled(DoesOf(GrandLegionsPieces.Rook) - unpromoted)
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

    /// <summary>A gain spread over the 8 × 8 board's length, to the nearest point; none, for none.</summary>
    private static int Scaled(int gain) =>
        (int)Math.Round(Math.Max(0, gain) / (double)ReferenceSide, MidpointRounding.AwayFromZero);
}
