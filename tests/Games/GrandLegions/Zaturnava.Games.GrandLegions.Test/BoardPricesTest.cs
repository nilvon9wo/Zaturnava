using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

public sealed class BoardPricesTest
{
    [Fact]
    public void On_WhenTheBoardIsEightByEight_PricesPromotionAtFivePointsAtMost()
    {
        // Arrange - the medium game's board, 8 × 8; the user, 2026-11-28: "I don't think promotion potential should
        // ever cost more than 5 points ... probably 1 or 2 points is much more balanced and reasonable"; a promotion
        // into a leader gains what the leader does, not its worth as a target (the Lance was 20 here, 34 on 6 × 6)
        GrandBoard board = QuickTerrain.BoardOf(QuickGame.Medium, 0);

        // Act
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On(board);

        // Assert - the pieces promoting into a leader cheap; none dearer than the sheet has it by more than 5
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

    [Theory]
    [InlineData("grand-legions-small", 3)]
    [InlineData("grand-legions-large", 2)]
    public void On_WhenTheBoardIsLargerOrSmaller_PricesTheShogiKnightsPromotionByTheBoardsLength(
        string game,
        int expected
    )
    {
        // Arrange - its reach, 2, the same on any board; what the Gold General does more, over the board's length,
        // scaled rather than divided by the rows to the zone, which made it 34 on the small board (2026-11-28)
        GrandBoard board = QuickTerrain.BoardOf(QuickGame.All.Single(quick => quick.Id == game), 0);

        // Act
        int price = BoardPrices.On(board)[GrandLegionsPieces.ShogiKnight];

        // Assert
        Assert.Equal(expected, price);
    }

    [Theory]
    [InlineData("grand-legions-small", 10, 70, 9, 1)]
    [InlineData("grand-legions-medium", 14, 70, 8, 4)]
    [InlineData("grand-legions-large", 22, 70, 7, 8)]
    public void On_WhenTheBoardIsLargerOrSmaller_PricesReachAndPromotionByItsDimensions(
        string game,
        int rook,
        int king,
        int pawn,
        int giraffe
    )
    {
        // Arrange - a Rook reaches further on a larger board; a King no further; a Pawn has further to promote
        GrandBoard board = QuickTerrain.BoardOf(QuickGame.All.Single(quick => quick.Id == game), 0);

        // Act
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On(board);

        // Assert
        Assert.Equal(
            (rook, king, pawn, giraffe),
            (
                prices[GrandLegionsPieces.Rook],
                prices[GrandLegionsPieces.WesternKing],
                prices[GrandLegionsPieces.WesternPawn],
                prices[GrandLegionsPieces.Giraffe]
            )
        );
    }

    [Fact]
    public void On_WhenAPieceReachesNothingFromTheCentre_StillCostsAPoint()
    {
        // Arrange - the Giraffe, 4 on 8 × 8, leaps 4 + 1: from the centre of 6 × 6, off the board every way
        GrandBoard board = QuickTerrain.BoardOf(QuickGame.Small, 0);

        // Act
        int price = BoardPrices.On(board)[GrandLegionsPieces.Giraffe];

        // Assert
        Assert.Equal(1, price);
    }

    [Fact]
    public void On_WhenTheBoardIsNotSquare_PricesPromotionAsEverySeatFaces()
    {
        // Arrange - the Western Pawn's Queen up a board 9 high, but across it, 12 wide, for the other two seats
        GrandBoard wide = new(12, 9, 4, 3);
        GrandBoard tall = new(9, 12, 4, 3);
        PieceKindId pawn = GrandLegionsPieces.WesternPawn;

        // Act
        bool isSame = BoardPrices.On(wide)[pawn] == BoardPrices.On(tall)[pawn];

        // Assert
        Assert.True(isSame);
    }

    [Fact]
    public void On_WhenTheBoardHasRivers_PricesAsWithout()
    {
        // Arrange
        GrandBoard board = QuickTerrain.BoardOf(QuickGame.Large, 0);

        // Act
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On(board with { Rivers = Rivers.Both });

        // Assert
        Assert.Equal(BoardPrices.On(board), prices);
    }

    [Fact]
    public void Catalogue_WhenGivenABoard_PricesEachPieceOnIt()
    {
        // Arrange
        GrandBoard board = QuickTerrain.BoardOf(QuickGame.Large, 0);

        // Act
        ImmutableList<GrandPiece> catalogue = BoardPrices.Catalogue(board);

        // Assert
        Assert.Equal(
            BoardPrices.On(board),
            catalogue.ToImmutableDictionary(piece => piece.Id, piece => piece.Value)
        );
    }
}
