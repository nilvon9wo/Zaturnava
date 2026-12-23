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
    /// The mercenaries moving as a loyal piece does, each with that piece: from <see cref="MercenariesDiscounted"/>
    /// on, each costs at least 1 less than its loyal twin, whatever its own promotion adds (Proposed, as the user
    /// asked, 2026-12-19: "Even though there is some extra possibility to promote the shogi rook and bishop to
    /// general, it still doesn't make great sense that these pieces should have identical prices to their western
    /// loyal counterparts. Perhaps their pieces should each drop by 1?").
    /// </summary>
    private static readonly ImmutableDictionary<PieceKindId, PieceKindId> LoyalTwins =
        ImmutableDictionary<PieceKindId, PieceKindId>.Empty
            .Add(GrandLegionsPieces.ShogiKing, GrandLegionsPieces.WesternKing)
            .Add(GrandLegionsPieces.ShogiRook, GrandLegionsPieces.Rook)
            .Add(GrandLegionsPieces.ShogiBishop, GrandLegionsPieces.Bishop);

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
                    Tier = QuickArmy.TierAt(edition, piece.Id),
                }
            ),
        ];
    }

    private static ImmutableDictionary<PieceKindId, int> PricesIn(int edition)
    {
        ImmutableDictionary<PieceKindId, int> hired = GrandLegionsPieces.Catalogue.ToImmutableDictionary(
            piece => piece.Id,
            piece => Hired(
                piece,
                edition,
                Math.Max(
                    MinimumPrice,
                    piece.ValueAt(edition) + PremiumOf(piece, edition) - Premiums.GetValueOrDefault(piece.Id)
                )
            )
        );
        return edition < MercenariesDiscounted
            ? hired
            : hired.SetItems(
                LoyalTwins.Select(twins => KeyValuePair.Create(
                    twins.Key,
                    Math.Max(MinimumPrice, Math.Min(hired[twins.Key], hired[twins.Value] - 1))
                ))
            );
    }

    /// <summary>
    /// The edition from which a mercenary costs less than a loyal piece (<see cref="MercenaryShare"/>), as Shogi gained
    /// its own King, Rook and Bishop (<see cref="GrandLegionsPieces.ShogiSliders"/>).
    /// </summary>
    public const int MercenariesDiscounted = GrandLegionsPieces.ShogiSliders;

    /// <summary>
    /// How much of its price a mercenary is let off, as whoever takes it may hire it to fight for them (Proposed; the
    /// user, 2026-12-19: "I don't think it makes sense for there to be no change in cost between a piece which starts
    /// as a mercenary and a piece that does not. Why would someone ever choose the mercenary which is not guaranteed
    /// loyalty then?"): a twentieth, to the nearest point, and at least 1 (a tenth, first, was "a bit too cheap ...
    /// especially if you consider how it makes several leaders drop below 60 and Dragon King goes down to 70").
    /// </summary>
    public const double MercenaryShare = 0.05;

    /// <summary>
    /// The price of a mercenary, from <see cref="MercenariesDiscounted"/> on, less its share
    /// (<see cref="MercenaryShare"/>), never below <see cref="MinimumPrice"/>; of any other piece, as it is.
    /// </summary>
    private static int Hired(GrandPiece piece, int edition, int price) =>
        piece.IsMercenary && edition >= MercenariesDiscounted
            ? Math.Max(
                MinimumPrice,
                price - Math.Max(1, (int)Math.Round(price * MercenaryShare, MidpointRounding.AwayFromZero))
            )
            : price;

    /// <summary>
    /// The premium: the higher of its own promotion's and, for Infantry not confined to a palace, the far edge's, a
    /// promotion into a stand-in, the Rook (pieces.md, Promotion premium). Each is the gain, what the promoted piece
    /// does more (a leader's worth as a target aside: <see cref="LeaderWorth"/>), over the 8 × 8 board's length; and
    /// never above <see cref="MostPremium"/> (the user, 2026-11-28: "promotion seems relatively rare so I don't think
    /// it should weigh much into the price ... I don't think promotion potential should ever cost more than 5 points
    /// ... probably 1 or 2 points is much more balanced and reasonable"). Only the pieces the game's edition has count,
    /// so that the Draughts King, come with <see cref="GrandLegionsPieces.DraughtsAdded"/>, reprices no earlier Man.
    /// </summary>
    private static int PremiumOf(GrandPiece piece, int edition)
    {
        int DoesOf(PieceKindId kind) =>
            GrandLegionsPieces.ById[kind].ValueAt(edition)
            - (GrandLegionsPieces.ById[kind].Class == PieceClass.Leader ? LeaderWorth : 0);
        int unpromoted = piece.ValueAt(edition) - Premiums.GetValueOrDefault(piece.Id);
        ImmutableList<PieceKindId> into =
            [.. piece.PromotesTo.Where(kind => GrandLegionsPieces.ById[kind].Edition <= edition)];
        int own = into.IsEmpty ? 0 : Scaled(into.Max(DoesOf) - unpromoted);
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
