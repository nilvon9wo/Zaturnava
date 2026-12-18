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
        // is infantry, 2026-12-18); none dearer than the sheet has it by more than 5
        Assert.Equal(
            (4, 3, 4, 8, string.Empty),
            (
                prices[GrandLegionsPieces.Lance],
                prices[GrandLegionsPieces.ShogiKnight],
                prices[GrandLegionsPieces.Man],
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

    [Fact]
    public void Catalogue_WhenAsked_PricesEachPiece()
    {
        // Act
        ImmutableList<GrandPiece> catalogue = BoardPrices.Catalogue();

        // Assert
        Assert.Equal(BoardPrices.On(), catalogue.ToImmutableDictionary(piece => piece.Id, piece => piece.Value));
    }
}
