using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

/// <summary>
/// Dealing keeps an army's classes balanced (the user, 2026-12-04: half infantry, the rest even among heavies, cavalry
/// and artillery, "the surplus is divided the same way"; 2026-12-23: "The dealing needs to be balanced in terms of
/// class pieces, tiers, and individual pieces"), first on the user's game 534bf3c7 (2026-12-12): Yi Sun-sin, a Janggi
/// purist, had been dealt eight Cannons, five Guards and no Soldier, Elephant or Horse; Sun Tzu eight Horses and three
/// Soldiers; dealt again 2026-12-23, Yi Sun-sin five Chariots, two Cannons, a Horse and an Elephant.
/// </summary>
public sealed class BalancedDealTest
{
    private const int Seed = 63127522;

    private static readonly PieceClass[] Trio = [PieceClass.Heavy, PieceClass.Cavalry, PieceClass.Artillery];

    /// <summary>Each family, and "Mixed" for an army of any game's pieces.</summary>
    public static TheoryData<string> Families => ["Mixed", .. Enum.GetNames<Tradition>()];

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Deal_TheUsersGame_GivesEachPuristABalancedArmy(int seat)
    {
        // Arrange - the game as it was created: large, its own budget, palaces, palace pieces, edge palaces, terrain
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == "grand-legions-large");

        // Act
        GameState dealt = rules.Deal(
            rules.CreateInitialState(),
            Seed,
            dealsTerrain: true,
            dealsPalaces: true,
            dealsPalacePieces: true,
            dealsEdgePalaces: true,
            budget: 211,
            families: [null, "Xiangqi", "Fairy", "Janggi"]
        );

        // Assert
        ImmutableList<GrandPiece> army =
        [
            .. dealt.Position.Occupants.Values.Where(piece => piece.Owner.Value == seat)
                .Select(piece => GrandLegionsPieces.ById[piece.Kind]),
        ];
        Assert.Equal("", Unbalanced(army, Trio));
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void Pick_ManyArmiesOnTheLargeBoardAtTheBudgetRecommended_KeepsEveryArmysClassesBalanced(string named)
    {
        // Arrange - the trio classes the army's pieces have
        string? family = named == "Mixed" ? null : named;
        QuickGame game = QuickGame.Large with { HasPalacePieces = true };
        game = game with { Budget = QuickArmy.BudgetOf(game) };
        ImmutableList<GrandPiece> dealable = QuickArmy.DealableOf(game, family);
        PieceClass[] trio = [.. Trio.Where(each => dealable.Any(piece => piece.Class == each))];
        bool hasInfantry = dealable.Any(piece => piece.Class == PieceClass.Infantry); // Tafl has none
        int kept = QuickArmy.StartingPointsOf(game);

        // Act
        ImmutableList<string> unbalanced =
        [
            .. Enumerable.Range(0, 60)
                .Select(seed => Unbalanced(
                    QuickArmy.Pick(game, new Random((seed * 104_729) + 12_345), family, kept),
                    trio,
                    hasInfantry
                ))
                .Where(each => each.Length > 0)
                .Distinct(),
        ];

        // Assert
        Assert.Equal("", string.Join("; ", unbalanced.Take(5)));
    }

    /// <summary>
    /// Empty if <paramref name="army"/> is balanced: its <paramref name="trio"/> classes within one of each other, and,
    /// if its game <paramref name="hasInfantry"/>, its infantry half or more, rounded down; else its counts.
    /// </summary>
    private static string Unbalanced(ImmutableList<GrandPiece> army, PieceClass[] trio, bool hasInfantry = true)
    {
        int[] counts = [.. trio.Select(each => army.Count(piece => piece.Class == each))];
        int infantry = army.Count(piece => piece.Class == PieceClass.Infantry);
        bool isBalanced = (counts.Length == 0 || counts.Max() - counts.Min() <= 1)
            && (!hasInfantry || infantry >= army.Count / 2);
        return isBalanced
            ? ""
            : string.Join(
                ',',
                army.GroupBy(piece => piece.Class).OrderBy(each => each.Key).Select(each => $"{each.Key}{each.Count()}")
            );
    }
}
