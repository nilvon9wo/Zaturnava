using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

/// <summary>
/// Dealing by weight (<see cref="QuickArmy.WeightedEdition"/>), on the user's issue 668 (2026-12-16): the dealer raised
/// pieces to their class's dearest, the cheap ones all but gone, armies alike.
/// </summary>
public sealed class WeightedDealTest
{
    private const int Edition = QuickArmy.WeightedEdition;

    private static readonly PieceClass[] Order =
        [PieceClass.Leader, PieceClass.Heavy, PieceClass.Artillery, PieceClass.Cavalry, PieceClass.Infantry];

    [Theory]
    [InlineData("grand-legions-small", 105)]
    [InlineData("grand-legions-medium", 118)]
    [InlineData("grand-legions-large", 176)]
    public void BudgetOf_FromTheWeightedEdition_PaysForTheAimAtCorePricesAndNoMore(string id, int budget)
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(each => each.Id == id) with { Edition = Edition };

        // Act
        int recommended = QuickArmy.BudgetOf(game);

        // Assert
        Assert.Equal(budget, recommended);
    }

    [Fact]
    public void TargetOf_FromTheWeightedEdition_FollowsTheUsersFormulaWithoutTheOldMinimums()
    {
        // Arrange
        QuickGame large = QuickGame.Large with { Edition = Edition };
        ImmutableHashSet<PieceClass> noArtillery =
            [PieceClass.Leader, PieceClass.Heavy, PieceClass.Cavalry, PieceClass.Infantry];

        // Act
        (int, int, string, string, string, string) found = (
            QuickArmy.AimOf(large),
            QuickArmy.AimOf(large with { Edition = Edition - 1 }),
            Of(QuickArmy.TargetOf(large, 15)),
            Of(QuickArmy.TargetOf(large, 5)),
            Of(QuickArmy.TargetOf(large, 30)),
            Of(QuickArmy.TargetOf(large, 15, noArtillery))
        );

        // Assert - leaders a twentieth, at least one; infantry half; a third heavies, a third cavalry, the rest
        // artillery; a class the army's game lacks shared among the others
        Assert.Equal((15, 16, "1 2 2 2 8", "1 0 1 0 3", "2 4 5 4 15", "1 3 0 3 8"), found);
    }

    [Theory]
    [InlineData("grand-legions-medium")]
    [InlineData("grand-legions-large")]
    public void Pick_ManyArmies_DealsTheCore80PercentTheDearest5AndEachCorePieceAlike(string id)
    {
        // Arrange
        QuickGame sized = QuickGame.All.Single(each => each.Id == id) with { Edition = Edition };
        QuickGame game = sized with { Budget = QuickArmy.BudgetOf(sized) };
        ImmutableList<GrandPiece> dealable = QuickArmy.Dealable(game);
        Random random = new(668);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
            [.. Enumerable.Range(0, 1000).Select(_ => QuickArmy.Pick(game, random))];

        // Assert
        GrandPiece[] pieces = [.. armies.SelectMany(army => army)];
        double core = Share(pieces, piece => QuickArmy.Core.Contains(piece.Id));
        double dear = Share(pieces, piece => !QuickArmy.Core.Contains(piece.Id) && IsDear(dealable, piece));
        double cheap = 1 - core - dear;
        double infantry = Share(pieces, piece => piece.Class == PieceClass.Infantry);
        ImmutableList<int> coreCounts =
        [
            .. dealable
                .Where(piece => QuickArmy.Core.Contains(piece.Id))
                .GroupBy(piece => piece.Class)
                .Select(ofClass => (
                    Least: ofClass.Min(piece => pieces.Count(dealt => dealt.Id == piece.Id)),
                    Most: ofClass.Max(piece => pieces.Count(dealt => dealt.Id == piece.Id))
                ))
                .Select(range => range.Most - (3 * range.Least)),
        ];
        Assert.Equal(
            (true, true, true, true, true, true),
            (
                core is > 0.74 and < 0.86,
                dear is > 0.02 and < 0.08,
                cheap is > 0.08 and < 0.24,
                infantry is > 0.45 and < 0.6,
                armies.All(army =>
                    army.Count >= QuickArmy.AimOf(game) && army.Sum(piece => piece.Value) <= game.Budget
                ),
                coreCounts.All(gap => gap <= 0) // no core piece dealt three times as often as another of its class
            )
        );
    }

    [Fact]
    public void Deal_PuristsFromTheWeightedEdition_GetOnlyTheirGamesPiecesAndNoLifts()
    {
        // Arrange - a budget above the recommended, so that the kingdom fills and lifts are bought
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == "grand-legions-large");
        ImmutableList<string?> families = [null, "Shogi", "Western", "Checkers"];

        // Act
        ImmutableList<GameState> dealt =
        [
            .. Enumerable.Range(1, 12).Select(seed => rules.Deal(
                rules.CreateInitialState(),
                seed,
                false,
                true,
                true,
                true,
                true,
                Edition,
                400,
                null,
                families
            )),
        ];

        // Assert
        bool isPure = dealt.All(state => state.Position.Occupants.Values
            .Where(piece => piece.Owner.Value > 0)
            .All(piece => GrandLegionsPieces.ById[piece.Kind].IsOf(families[piece.Owner.Value]!, Edition))
        );
        bool isUnlifted = dealt.All(state => state.Lifts.All(lift => state.Position.Occupants.Values
            .Single(piece => piece.Id == lift.Piece)
            .Owner.Value == 0
        ));
        bool isFilled = dealt.All(state =>
            state.Position.Occupants.Values.Count(piece => piece.Owner.Value == 0) == QuickGame.Large.Cells
        );
        Assert.Equal(
            (true, true, true, true),
            (isPure, isUnlifted, isFilled, dealt.Any(state => !state.Lifts.IsEmpty))
        );
    }

    [Fact]
    public void Deal_WithReserves_KeepsEachFromDearerPiecesAsScore()
    {
        // Arrange - the user's issue 675: a diverse army keeps up to its most starting points as score, rather than
        // turn its pieces dearer; a stronger one spends all; a budget far above the recommended, so that each kingdom
        // fills and has much left once its lifts are bought
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == "grand-legions-large");
        ImmutableList<int> reserves = [0, 60, 0, 60];

        // Act
        ImmutableList<(GameState Stronger, GameState Diverse)> dealt =
        [
            .. Enumerable.Range(1, 12).Select(seed => (
                Deal(rules, seed, null),
                Deal(rules, seed, reserves)
            )),
        ];

        // Assert - a diverse seat keeps about its reserve, now and then a point or so less where its lifts cost more
        // than its dealer reckoned, as they come first; a stronger one as before; the diverse armies worth less
        ImmutableList<int> diverse =
        [
            .. dealt.SelectMany(each =>
                new[] { each.Diverse.Unspent[new SeatId(1)], each.Diverse.Unspent[new SeatId(3)] }
            ),
        ];
        bool isFirstAsBefore =
            dealt.All(each => each.Diverse.Unspent[new SeatId(0)] == each.Stronger.Unspent[new SeatId(0)]);
        Assert.Equal(
            (true, true, true, true),
            (
                diverse.All(kept => kept >= 50),
                diverse.Average() >= 60,
                isFirstAsBefore,
                dealt.Sum(each => WorthOf(each.Diverse, 1)) < dealt.Sum(each => WorthOf(each.Stronger, 1))
            )
        );

        static GameState Deal(Chaturaji2027Rules rules, int seed, ImmutableList<int>? reserves) =>
            rules.Deal(
                rules.CreateInitialState(),
                seed,
                false,
                true,
                true,
                true,
                true,
                Edition,
                400,
                null,
                null,
                reserves
            );

        static int WorthOf(GameState state, int seat) =>
            state.Position.Occupants.Values
                .Where(piece => piece.Owner.Value == seat)
                .Sum(piece => GrandLegionsPieces.ById[piece.Kind].Value);
    }

    [Fact]
    public void Deal_WithAReserveForAPurist_KeepsItFromDearerPiecesAndBuysNoLifts()
    {
        // Arrange - the user, 2026-12-17: "the reserve should be held back from lifts for the purists who don't get
        // lifts"; Xiangqi's pieces for the second seat, which keeps 60 back, on a budget far above the recommended
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == "grand-legions-large");

        // Act
        ImmutableList<GameState> dealt =
        [
            .. Enumerable.Range(1, 8).Select(seed =>
                rules.Deal(
                    rules.CreateInitialState(),
                    seed,
                    false,
                    true,
                    true,
                    true,
                    true,
                    Edition,
                    400,
                    null,
                    [null, "Xiangqi", null, null],
                    [0, 60, 0, 0]
                )
            ),
        ];

        // Assert - no lift on the purist's pieces, and at least its reserve kept as score
        Assert.Equal(
            (false, true),
            (
                dealt.Any(state => state.Lifts.Any(lift => state.Position.Occupants.Values
                    .Single(piece => piece.Id == lift.Piece)
                    .Owner.Value == 1
                )),
                dealt.All(state => state.Unspent[new SeatId(1)] >= 60)
            )
        );
    }

    [Theory]
    [InlineData("grand-legions-small")]
    [InlineData("grand-legions-medium")]
    public void Layout_OnASmallBoardFromTheWeightedEdition_StartsNoPieceALeapFromAnEnemyKingdomNorSpendsWhatIsFreed(
        string id
    )
    {
        // Arrange
        QuickGame sized = QuickGame.All.Single(each => each.Id == id) with { Edition = Edition };
        QuickGame game = sized with { Budget = QuickArmy.BudgetOf(sized) };

        // Act
        ImmutableList<(ImmutableList<GrandPiece> Picked, ImmutableList<ArmyPiece> Laid)> armies =
        [
            .. Enumerable.Range(1, 200).Select(seed =>
            {
                Random random = new(seed);
                ImmutableList<GrandPiece> picked = QuickArmy.Pick(game, random);
                return (picked, QuickArmy.Layout(game, picked, random));
            }),
        ];

        // Assert - an exchanged piece costs no more than the one it replaced, and nothing freed is spent on another
        Assert.Equal(
            (true, true),
            (
                armies.All(army => army.Laid.All(piece =>
                    GrandLegionsPieces.ById[piece.Kind].Class == PieceClass.Leader
                    || !SmallBoards.ReachesFrom(game, piece)
                )),
                armies.All(army =>
                    army.Laid.Sum(piece => GrandLegionsPieces.ById[piece.Kind].Value)
                    <= army.Picked.Sum(piece => piece.Value)
                )
            )
        );
    }

    [Fact]
    public void Pick_ABudgetTooSmallForAnyLeader_IsLedByTheCheapestAloneAndNoOtherPiece()
    {
        // Arrange - a kingdom of 40, which aims at two leaders
        QuickGame game =
            QuickGame.CustomOf(new BoardSize(26, 26, 10, 4))! with { Edition = Edition, Budget = 10 };
        int cheapest =
            QuickArmy.Dealable(game).Where(piece => piece.Class == PieceClass.Leader).Min(piece => piece.Value);

        // Act
        ImmutableList<GrandPiece> army = QuickArmy.Pick(game, new Random(1));

        // Assert
        Assert.Equal(
            (2, 1, cheapest),
            (QuickArmy.TargetOf(game, QuickArmy.AimOf(game))[PieceClass.Leader], army.Count, army[0].Value)
        );
    }

    private static string Of(ImmutableDictionary<PieceClass, int> target) =>
        string.Join(' ', Order.Select(pieceClass => target[pieceClass]));

    private static double Share(GrandPiece[] pieces, Func<GrandPiece, bool> isOf) =>
        pieces.Count(isOf) / (double)pieces.Length;

    /// <summary>Whether the outlier costs more than its class's core pieces do on average.</summary>
    private static bool IsDear(ImmutableList<GrandPiece> dealable, GrandPiece piece) =>
        piece.Value > dealable
            .Where(each => each.Class == piece.Class && QuickArmy.Core.Contains(each.Id))
            .Average(each => each.Value);
}
