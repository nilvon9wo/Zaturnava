using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

public sealed class BoardPricesTest
{
    [Fact]
    public void On_WhenAsked_PricesPromotionAtFivePointsAtMost()
    {
        // Arrange - the user, 2026-11-28: "I don't think promotion potential should ever cost more than 5 points ...
        // probably 1 or 2 points is much more balanced and reasonable"; a promotion into a leader gains what the
        // leader does, not its worth as a target (the Lance was 20 on 8 × 8, 34 on 6 × 6)

        // Act
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On();

        // Assert - the pieces promoting into a leader cheap (the Man 4, its 3 with the far edge's premium of 1 since it
        // is infantry, 2026-12-18; the Draughts Man, jumping backward too, 5, from edition 39; the Turkish Man, three
        // ways and either colour, 8 with its King 82, as dear as the Western Pawn; the Lance and the Shogi Knight,
        // mercenaries, a point less since edition 28); none dearer than the sheet has it by more than 5
        Assert.Equal(
            (3, 2, 4, 5, 8, 8, string.Empty),
            (
                prices[GrandLegionsPieces.Lance],
                prices[GrandLegionsPieces.ShogiKnight],
                prices[GrandLegionsPieces.Man],
                prices[GrandLegionsPieces.DraughtsMan],
                prices[GrandLegionsPieces.TurkishMan],
                prices[GrandLegionsPieces.WesternPawn],
                string.Join(
                    ",",
                    GrandLegionsPieces.Catalogue
                        .Where(piece => prices[piece.Id] > piece.Value + 5)
                        .Select(piece => $"{piece.Id.Value} {prices[piece.Id]}")
                )
            )
        );
    }

    [Fact]
    public void On_WhenAsked_IsTheEightByEightPriceForEveryBoard()
    {
        // Arrange - the user, 2026-11-29: "Let's simplify to the 8x8 price on every board"; till then a Rook was 10 on
        // 6 × 6 and 22 on 12 × 12, a Giraffe 1 and 8

        // Act
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On();

        // Assert
        Assert.Equal(
            (14, 70, 4),
            (
                prices[GrandLegionsPieces.Rook],
                prices[GrandLegionsPieces.WesternKing],
                prices[GrandLegionsPieces.Giraffe]
            )
        );
    }

    [Theory]
    [InlineData(BoardPrices.MercenariesDiscounted - 1, "66,78,3,70,14")]
    [InlineData(BoardPrices.MercenariesDiscounted, "63,74,2,70,14")]
    public void On_WhenAPieceIsAMercenary_PricesItATwentiethLessSinceMercenariesWereDiscounted(
        int edition,
        string expected
    )
    {
        // Arrange - the user, 2026-12-19: "Why would someone ever choose the mercenary which is not guaranteed loyalty
        // then?", and of a tenth: "a bit too cheap"; the Gold General, the Dragon King, the Shogi Pawn (a twentieth of
        // 3 rounds to none, but at least 1), and the Western King and Rook, loyal, as they were

        // Act
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On(edition);

        // Assert
        Assert.Equal(
            expected,
            string.Join(
                ',',
                new[]
                {
                    GrandLegionsPieces.GoldGeneral, GrandLegionsPieces.DragonKing, GrandLegionsPieces.ShogiPawn,
                    GrandLegionsPieces.WesternKing, GrandLegionsPieces.Rook,
                }.Select(kind => prices[kind])
            )
        );
    }

    [Fact]
    public void On_WhenAMercenaryMovesAsALoyalPiece_PricesItBelowThatPiece()
    {
        // Arrange - the user, 2026-12-19: "it still doesn't make great sense that these pieces should have identical
        // prices to their western loyal counterparts. Perhaps their pieces should each drop by 1?"

        // Act
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On();

        // Assert - the Shogi Rook and Bishop a point below the Rook and Bishop; the Shogi King below already
        Assert.Equal(
            "13<14,11<12,65<70",
            string.Join(
                ',',
                new[]
                {
                    (GrandLegionsPieces.ShogiRook, GrandLegionsPieces.Rook),
                    (GrandLegionsPieces.ShogiBishop, GrandLegionsPieces.Bishop),
                    (GrandLegionsPieces.ShogiKing, GrandLegionsPieces.WesternKing),
                }.Select(twins => $"{prices[twins.Item1]}<{prices[twins.Item2]}")
            )
        );
    }

    [Fact]
    public void Catalogue_WhenAsked_PricesEachPiece()
    {
        // Act
        ImmutableList<GrandPiece> catalogue = BoardPrices.Catalogue();

        // Assert
        Assert.Equal(BoardPrices.On(), catalogue.ToImmutableDictionary(piece => piece.Id, piece => piece.Value));
    }
}
