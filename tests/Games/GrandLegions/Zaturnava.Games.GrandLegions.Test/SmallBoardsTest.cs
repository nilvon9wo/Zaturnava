using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.GrandLegionsPieces;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

public sealed class SmallBoardsTest
{
    public static TheoryData<string> SmallGames => ["grand-legions-small", "grand-legions-medium"];

    [Theory]
    [MemberData(nameof(SmallGames))]
    public void Dealt_OnASmallBoard_HasNoPieceAPalaceOrARiverHemsNorAnyThatCanLeapIntoAnEnemyKingdomFromWhereItStarts(
        string id
    )
    {
        // Arrange - the designer's conjectures of 2026-12-03, on why small games play out otherwise
        QuickGame game = GameOf(id);

        // Act
        ImmutableList<ArmyPiece> laid = Laid(game);

        // Assert - the leader, on its throne, aside
        Assert.Equal(
            (0, 0),
            (
                laid.Count(piece => SmallBoards.IsHemmed(ById[piece.Kind])),
                laid.Count(piece => ById[piece.Kind].Class != PieceClass.Leader && SmallBoards.ReachesFrom(game, piece))
            )
        );
    }

    [Fact]
    public void Layout_OnTheSmallBoard_KeepsItsCavalryCoreAsOftenAsItWasDrawn()
    {
        // Arrange - most core cavalry would leap into an enemy kingdom from some squares; exchanged, they stay core,
        // moved where they may stand (the designer, 2026-12-03: 80% core in each class)
        QuickGame game = GameOf("grand-legions-small");

        // Act - the core cavalry as drawn, and as laid out
        (int Drawn, int Laid) counts = Enumerable.Range(0, 1000)
            .Select(seed =>
            {
                Random random = new((seed * 104_729) + 12_345);
                ImmutableList<GrandPiece> drawn = QuickArmy.Pick(game, random);
                ImmutableList<ArmyPiece> laid = QuickArmy.Layout(game, drawn, random);
                return (
                    Drawn: drawn.Count(IsCoreCavalry),
                    Laid: laid.Select(piece => ById[piece.Kind]).Count(IsCoreCavalry)
                );
            })
            .Aggregate((Drawn: 0, Laid: 0), (sum, each) => (sum.Drawn + each.Drawn, sum.Laid + each.Laid));

        // Assert
        Assert.InRange((double)counts.Laid / counts.Drawn, 0.95, 1.05);

        static bool IsCoreCavalry(GrandPiece piece) =>
            piece.Class == PieceClass.Cavalry && QuickArmy.Core.Contains(piece.Id);
    }

    [Fact]
    public void Dealable_OnASmallBoard_LeavesOutTheGiraffeAndThePiecesAPalaceOrARiverHems()
    {
        // Arrange - the designer's example: the Giraffe; the Xiangqi Soldier, which the river holds back
        QuickGame game = GameOf("grand-legions-small");

        // Act
        ImmutableList<PieceKindId> dealable = [.. QuickArmy.Dealable(game).Select(piece => piece.Id)];

        // Assert
        Assert.Equal(
            (false, false, true),
            (dealable.Contains(Giraffe), dealable.Contains(XiangqiSoldier), dealable.Contains(Knight))
        );
    }

    [Fact]
    public void Dealable_OnALargeBoard_IsEveryEligiblePiece()
    {
        // Arrange - kingdoms three ranks deep
        QuickGame game = GameOf("grand-legions-large");

        // Act
        ImmutableList<GrandPiece> dealable = QuickArmy.Dealable(game);

        // Assert
        Assert.Equal(QuickArmy.Eligible(game), dealable);
    }

    [Fact]
    public void Dealable_WhenAClassWouldHaveNoneLeft_KeepsItsOwn()
    {
        // Arrange - a class of nothing but the Giraffe
        QuickGame game = GameOf("grand-legions-small");
        ImmutableList<GrandPiece> only = [ById[Giraffe]];

        // Act
        ImmutableList<GrandPiece> dealable = SmallBoards.Dealable(game, only);

        // Assert
        Assert.Equal(only, dealable);
    }

    [Fact]
    public void Filled_OnASmallBoard_PutsNoAddedPieceWhereItCanLeapIntoAnEnemyKingdom()
    {
        // Arrange - a throne on the back rank, nothing drafted
        QuickGame game = GameOf("grand-legions-small");
        ArmySquare throne = new(1, 0);

        // Act
        ImmutableList<ArmyPiece> added =
        [
            .. Enumerable.Range(0, 100).SelectMany(seed => QuickDraft.Filled(
                game,
                new ArmyFill(0, game.Budget, [], throne, new(seed)) { HasPalacePieces = true }
            ).Added),
        ];

        // Assert
        Assert.DoesNotContain(
            added,
            piece => ById[piece.Kind].Class != PieceClass.Leader && SmallBoards.ReachesFrom(game, piece)
        );
    }

    private static QuickGame GameOf(string id)
    {
        QuickGame played = QuickGame.All.Single(quick => quick.Id == id) with { HasPalacePieces = true };
        return played with { Budget = QuickArmy.BudgetOf(played) };
    }

    private static ImmutableList<ArmyPiece> Laid(QuickGame game) =>
    [
        .. Enumerable.Range(0, 300).SelectMany(seed =>
        {
            Random random = new(seed);
            return QuickArmy.Layout(game, QuickArmy.Pick(game, random), random);
        }),
    ];
}
