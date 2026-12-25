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
        if (family is not null && QuickArmy.PuristCost(game, family) > game.Budget)
        {
            // a family whose army the budget need not pay for (Othello's, the user, 2026-12-25: "I don't think Othello
            // should be driving prices"), balanced only as far as its dear pieces fit: its heavies, the Preacher
            // at 26 and the Friar at 21
            return;
        }

        // Act - the pieces the aim deals, its 80%, in the order dealt; past it, the rest of the kingdom goes to the
        // trio class it has fewest of, then infantry, and only then, if nothing else fits, to another of the trio
        // (the user, 2026-12-17 and 2026-12-23, #781): a Fairy army with 2 points left buys a 2-point Threeleaper
        ImmutableList<string> unbalanced =
        [
            .. Enumerable.Range(0, 60)
                .Select(seed => Unbalanced(
                    [.. QuickArmy.Pick(game, new Random((seed * 104_729) + 12_345), family, kept)
                        .Take(QuickArmy.AimOf(game))],
                    trio,
                    hasInfantry
                ))
                .Where(each => each.Length > 0)
                .Distinct(),
        ];

        // Assert
        Assert.Equal("", string.Join("; ", unbalanced.Take(5)));
    }

    [Theory]
    [InlineData("grand-legions-small")]
    [InlineData("grand-legions-medium")]
    [InlineData("grand-legions-large")]
    public void Pick_ManyMixedArmiesAtTheBudgetRecommended_DealsHeaviesAsOftenAsEitherOtherAndRarelyFewer(string id)
    {
        // Arrange - the user's issue 781 (2026-12-23): Black's mixed army had fewer heavies than artillery; "Dividing
        // evenly between heavies, cavalry, and artillary should mean that heavies come up as often as cavalry or
        // artillary. Okay if _sometimes_ there is more artillary, but that should only happen 33% of the time. To the
        // extent they aren't actually equal, err on the side of heavy being the most common of the 3"
        QuickGame sized = QuickGame.All.Single(each => each.Id == id);
        QuickGame game = sized with { Budget = QuickArmy.BudgetOf(sized) };
        int kept = QuickArmy.StartingPointsOf(game);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
        [
            .. Enumerable.Range(0, 300).Select(seed => QuickArmy.Pick(game, new Random(seed + 781), null, kept)),
        ];

        // Assert - on average, heavies as many as cavalry and as artillery, a twentieth of a piece aside, for the few
        // armies whose budget left no heavy that fits; artillery over heavies, or cavalry over heavies, in at most a
        // third of the armies (before: 2.5 heavies to 3 artillery on the large board)
        double heavies = armies.Average(army => CountOf(army, PieceClass.Heavy)) + 0.05;
        (bool, bool, bool, bool) found = (
            heavies >= armies.Average(army => CountOf(army, PieceClass.Cavalry)),
            heavies >= armies.Average(army => CountOf(army, PieceClass.Artillery)),
            ShareOver(armies, PieceClass.Artillery) <= 1 / 3.0,
            ShareOver(armies, PieceClass.Cavalry) <= 1 / 3.0
        );
        Assert.Equal((true, true, true, true), found);

        static int CountOf(ImmutableList<GrandPiece> army, PieceClass pieceClass) =>
            army.Count(piece => piece.Class == pieceClass);

        static double ShareOver(ImmutableList<ImmutableList<GrandPiece>> armies, PieceClass pieceClass) =>
            armies.Count(army => CountOf(army, pieceClass) > CountOf(army, PieceClass.Heavy)) / (double)armies.Count;
    }

    /// <summary>
    /// Empty if <paramref name="army"/> is balanced: its <paramref name="trio"/> classes within one of each other, and,
    /// if its game <paramref name="hasInfantry"/>, its infantry at least the half of the large board's aim, its 80%
    /// (the user, 2026-12-23, #781: the other 20% filled "with heavies, cavalry, and artillary and then only more
    /// infantry if those can't be afforded"); else its counts.
    /// </summary>
    private static string Unbalanced(ImmutableList<GrandPiece> army, PieceClass[] trio, bool hasInfantry = true)
    {
        int[] counts = [.. trio.Select(each => army.Count(piece => piece.Class == each))];
        int infantry = army.Count(piece => piece.Class == PieceClass.Infantry);
        int aimed = QuickArmy.TargetOf(QuickArmy.AimOf(QuickGame.Large))[PieceClass.Infantry];
        bool isBalanced = (counts.Length == 0 || counts.Max() - counts.Min() <= 1)
            && (!hasInfantry || infantry >= Math.Min(aimed, army.Count / 2));
        return isBalanced
            ? ""
            : string.Join(
                ',',
                army.GroupBy(piece => piece.Class).OrderBy(each => each.Key).Select(each => $"{each.Key}{each.Count()}")
            );
    }
}
