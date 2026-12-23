using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

/// <summary>
/// Dealing keeps an army's balance before it spends its budget, on the user's game 534bf3c7 (2026-12-12): Yi Sun-sin,
/// a Janggi purist, had been dealt eight Cannons, five Guards and no Soldier, Elephant or Horse; Sun Tzu eight Horses
/// and three Soldiers.
/// </summary>
public sealed class BalancedDealTest
{
    private const int Seed = 63127522;

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Deal_TheUsersGame_GivesEachPuristSoldiersAndCavalry(int seat)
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

        // Assert - Soldiers, three at least, a Horse and an Elephant
        string[] kinds =
        [
            .. dealt.Position.Occupants.Values.Where(piece => piece.Owner.Value == seat)
                .Select(piece => piece.Kind.Value),
        ];
        bool isBalanced = kinds.Count(kind => kind.EndsWith("-soldier", StringComparison.Ordinal)) >= 3
            && kinds.Any(kind => kind.EndsWith("-horse", StringComparison.Ordinal))
            && kinds.Any(kind => kind.EndsWith("-elephant", StringComparison.Ordinal));
        Assert.Equal(
            "balanced",
            isBalanced
                ? "balanced"
                : string.Join(
                    ',',
                    kinds.GroupBy(kind => kind[(kind.IndexOf('-', StringComparison.Ordinal) + 1)..])
                        .Select(each => $"{each.Key[..3]}{each.Count()}")
                )
        );
    }
}
