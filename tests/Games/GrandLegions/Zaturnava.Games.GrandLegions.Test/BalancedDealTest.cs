using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

/// <summary>
/// Dealing keeps an army's balance before it spends its budget (<see cref="QuickArmy.BalancedEdition"/>), replayed on
/// the user's game 534bf3c7 (2026-12-12): Yi Sun-sin, a Janggi purist, dealt eight Cannons, five Guards and no
/// Soldier, Elephant or Horse; Sun Tzu eight Horses and three Soldiers.
/// </summary>
public sealed class BalancedDealTest
{
    private const int Seed = 63127522;

    [Theory]
    [InlineData(QuickArmy.BalancedEdition - 1, 1, 3, 8)]
    [InlineData(QuickArmy.BalancedEdition - 1, 3, 0, 0)]
    [InlineData(QuickArmy.BalancedEdition, 1, 8, 3)]
    [InlineData(QuickArmy.BalancedEdition, 3, 6, 3)]
    public void Deal_TheUsersGame_KeepsSoldiersAndCavalryFromTheBalancedEdition(
        int edition,
        int seat,
        int soldiers,
        int cavalry
    )
    {
        // Arrange - the game as it was created: large, its own budget, palaces, palace pieces, edge palaces, terrain
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == "grand-legions-large");

        // Act
        GameState dealt = rules.Deal(
            rules.CreateInitialState(),
            Seed,
            false,
            true,
            true,
            true,
            true,
            edition,
            211,
            null,
            [null, "Xiangqi", "Fairy", "Janggi"]
        );

        // Assert - a game dealt before replays as it was
        string[] kinds =
        [
            .. dealt.Position.Occupants.Values.Where(piece => piece.Owner.Value == seat)
                .Select(piece => piece.Kind.Value),
        ];
        Assert.Equal(
            (soldiers, cavalry),
            (
                kinds.Count(kind => kind.EndsWith("-soldier", StringComparison.Ordinal)),
                kinds.Count(kind =>
                    kind.EndsWith("-horse", StringComparison.Ordinal)
                    || kind.EndsWith("-elephant", StringComparison.Ordinal)
                )
            )
        );
    }
}
