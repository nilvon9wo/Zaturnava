using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.GrandLegionsPieces;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

/// <summary>
/// Dealing by weight, on the user's issue 668 (2026-12-16): the dealer had raised pieces to their class's dearest, the
/// cheap ones all but gone, armies alike.
/// </summary>
public sealed class WeightedDealTest
{
    private static readonly PieceClass[] Order =
        [PieceClass.Leader, PieceClass.Heavy, PieceClass.Artillery, PieceClass.Cavalry, PieceClass.Infantry];

    [Theory]
    [InlineData("grand-legions-small")]
    [InlineData("grand-legions-medium")]
    [InlineData("grand-legions-large")]
    public void Pick_AtTheMostBudgetAllowedForStrongerPieces_NeverDealsAnArmyOfLeadersAlone(string id)
    {
        // Arrange - report 95261b38 (2026-12-05): an insane budget dealt every piece a leader, the game drawn at once
        // ("only leaders are left"); an army keeps its infantry as its pieces rise across classes, so even the most
        // allowed (every square of the kingdom at the dearest piece's price) is safe; measured 2026-12-20, the most
        // leaders an army is dealt, a third of the small board's, a quarter of the medium's
        QuickGame plain = QuickGame.All.Single(each => each.Id == id);
        QuickGame game = plain with { HasPalacePieces = true };
        game = game with { Budget = game.Cells * QuickArmy.Eligible(game).Max(piece => piece.Value) };

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
        [
            .. Enumerable.Range(0, 3).Select(seed => QuickArmy.Pick(game, new Random(seed), null, QuickArmy.Stronger)),
        ];

        // Assert - each with a piece of another class
        Assert.All(armies, army => Assert.Contains(army, piece => piece.Class != PieceClass.Leader));
    }

    [Fact]
    public void TargetOf_TheLargeGame_FollowsTheUsersFormulaWithoutTheOldMinimums()
    {
        // Arrange
        QuickGame large = QuickGame.Large;
        ImmutableHashSet<PieceClass> noArtillery =
            [PieceClass.Leader, PieceClass.Heavy, PieceClass.Cavalry, PieceClass.Infantry];

        // Act
        (int, string, string, string, string) found = (
            QuickArmy.AimOf(large),
            Of(QuickArmy.TargetOf(15)),
            Of(QuickArmy.TargetOf(5)),
            Of(QuickArmy.TargetOf(30)),
            Of(QuickArmy.TargetOf(15, noArtillery))
        );

        // Assert - leaders a twentieth, at least one; infantry half; the rest a third each to heavies, artillery and
        // cavalry, what does not divide to the heavies first, then the cavalry (the user, 2026-12-23, #781); a class
        // the army's game lacks shared among the others
        Assert.Equal((15, "1 2 2 2 8", "1 1 0 0 3", "2 5 4 4 15", "1 3 0 3 8"), found);
    }

    [Fact]
    public void Catalogue_ForEachPiece_SetsItInTheTierTheUserNamed()
    {
        // Arrange - the user, 2026-12-20, class by class
        ImmutableDictionary<PieceKindId, GrandPiece> tiered =
            BoardPrices.Catalogue().ToImmutableDictionary(piece => piece.Id);

        // Act
        string tiers = string.Join(
            ' ',
            from id in (PieceKindId[])
            [
                Prophet, Abbot, WesternKing, CheckersKing, Amazon, Queen, Chancellor, DragonBishop, Rook, JanggiChariot,
                Knightrider, Zebra, Knight, Horse, Courier, WesternPawn, Noble, Minister, BerolinaPawn, Man,
                ShogiPawn, XiangqiAdvisor, XiangqiElephant, Lance, SilverGeneral,
            ]
            select $"{tiered[id].Tier}"
        );

        // Assert
        Assert.Equal(
            "Rare Strong Core Cheap Rare Strong Strong Strong Core Core "
                + "Rare Strong Strong Core Rare Strong Strong Strong Strong Core "
                + "Weak Weak Weak Weak Weak",
            tiers
        );
    }

    [Theory]
    [InlineData(4, 1, true)]
    [InlineData(3, 3, false)]
    public void TierWeights_WhenAStrongPieceWouldBeDealtMoreThanACorePiece_CapsItAtTheCores(
        int core,
        int strong,
        bool isCapped
    )
    {
        // Arrange - a class of so many core and strong pieces: one strong piece among four core, its tier's share
        // more than each core piece's; or three of each, as the cavalry since the Pilgrim was made strong (the user,
        // 2026-12-26), which no cap touches; any pieces will do
        ImmutableList<GrandPiece> pieces = [.. BoardPrices.Catalogue().Take(core + strong)];
        ImmutableList<IGrouping<QuickArmy.Group, GrandPiece>> groups =
        [
            .. pieces
                .Select((piece, index) => (
                    Piece: piece,
                    Group: index < core ? QuickArmy.Group.Core : QuickArmy.Group.Strong
                ))
                .GroupBy(each => each.Group, each => each.Piece),
        ];

        // Act
        ImmutableDictionary<QuickArmy.Group, double> weights = QuickArmy.TierWeights(groups, hasFloor: false);

        // Assert - capped, each strong piece dealt as often as each core piece; otherwise less often
        double eachCore = weights[QuickArmy.Group.Core] / core;
        double eachStrong = weights[QuickArmy.Group.Strong] / strong;
        Assert.Equal((isCapped, true), (Math.Abs(eachCore - eachStrong) < 1e-9, eachStrong <= eachCore + 1e-9));
    }

    [Theory]
    [InlineData("grand-legions-medium")]
    [InlineData("grand-legions-large")]
    public void Pick_ManyArmies_DealsEachTierItsShareNoOutlierAboveTheCore(string id)
    {
        // Arrange - the user, 2026-12-20: "let's make that 45 / 25 / 25 / 5", core, strong, cheap and rare; no outlier
        // dealt more often than a core piece of its class (Proposed, agreed)
        QuickGame sized = QuickGame.All.Single(each => each.Id == id) with
        {
            HasPalacePieces = true, // as every game is dealt now
        };
        QuickGame game = sized with { Budget = QuickArmy.BudgetOf(sized) };
        ImmutableList<GrandPiece> dealable = QuickArmy.Dealable(game);
        Random random = new(668);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
            [.. Enumerable.Range(0, 1000).Select(_ => QuickArmy.Pick(game, random))];

        // Assert
        GrandPiece[] pieces = [.. armies.SelectMany(army => army)];
        // the leaders, heavies and cavalry, whose tiers no cap shifts (the infantry's few cheap pieces are capped,
        // the artillery all core); each tier near its share
        ImmutableList<string> offShare =
        [
            .. from pieceClass in (PieceClass[])[PieceClass.Leader, PieceClass.Heavy, PieceClass.Cavalry]
            let ofClass = pieces.Where(piece => piece.Class == pieceClass).ToArray()
            from tier in (ImmutableList<(DealingTier Tier, double Low, double High)>)
            [
                (DealingTier.Core, 0.39, 0.54),
                (DealingTier.Strong, 0.19, 0.32),
                (DealingTier.Cheap, 0.14, 0.27),
                (DealingTier.Rare, 0.03, 0.09),
                // up to a tenth: an army dealt the dearest leader, the King (Turkish) at 90, pays for it with cheaper
                // pieces besides (2027-01-02, the large board's cavalry)
                (DealingTier.Weak, 0.02, 0.10),
            ]
            // a tier the class may be dealt here (the Xiangqi Elephant, its cavalry's weak, only with rivers)
            where dealable.Any(piece => piece.Class == pieceClass && piece.Tier == tier.Tier)
            let share = Share(ofClass, piece => piece.Tier == tier.Tier)
            where share < tier.Low || share > tier.High
            select $"{pieceClass} {tier.Tier} {share:F2}",
        ];
        ImmutableList<string> above =
        [
            .. from ofClass in dealable.GroupBy(piece => piece.Class)
            let least = ofClass.Where(piece => piece.Tier == DealingTier.Core)
                .Select(piece => pieces.Count(dealt => dealt.Id == piece.Id))
                .DefaultIfEmpty(int.MaxValue)
                .Min()
            from piece in ofClass
            where piece.Tier != DealingTier.Core && pieces.Count(dealt => dealt.Id == piece.Id) > least * 1.25
            select piece.Name,
        ];
        // the infantry's weak, the Shogi Pawn and the Xiangqi Advisor, about 5% of its draws between them, its cheap
        // tier left empty (the user, 2026-12-20: "should only be about 5%")
        GrandPiece[] infantry = [.. pieces.Where(piece => piece.Class == PieceClass.Infantry)];
        Assert.Equal(
            (string.Empty, string.Empty, true, true),
            (
                string.Join(", ", offShare),
                string.Join(", ", above),
                Share(pieces, piece => piece.Tier == DealingTier.Rare) is > 0.03 and < 0.07,
                Share(infantry, piece => piece.Tier == DealingTier.Weak) is > 0.03 and < 0.09
            )
        );
    }

    [Theory]
    [InlineData("xiangqi-cannon", DealingTier.Strong)]
    [InlineData("janggi-chariot", DealingTier.Core)]
    [InlineData("checkers-king", DealingTier.Cheap)]
    [InlineData("draughts-king", DealingTier.Strong)]
    [InlineData("man", DealingTier.Core)]
    [InlineData("draughts-man", DealingTier.Strong)]
    [InlineData("turkish-man", DealingTier.Strong)]
    [InlineData("turkish-king", DealingTier.Rare)]
    [InlineData("western-pawn", DealingTier.Strong)]
    public void TierOf_TheXiangqiCannonJanggiChariotAndCheckersPieces_IsTheTierTheUserNamed(
        string piece,
        DealingTier expected
    )
    {
        // Arrange - the user, 2026-12-20: "let's go ahead and make Cannon (X) strong instead of 'core'"; "Why is
        // Chariot (Janggi) showing up as cheap when it costs more and is more capable of Rook (Western)?"; the
        // Checkers and Draughts pieces each tiered by its price, the Draughts King 72 and Man 5 strong, the
        // Man (Checkers) 4 core, the Checkers King 63 cheap (the user, 2026-12-23: "to keep pricing and tiers
        // consistent")
        // Act
        DealingTier? tier = QuickArmy.TierOf(new PieceKindId(piece));

        // Assert
        Assert.Equal(expected, tier);
    }

    [Theory]
    [InlineData("grand-legions-small")]
    [InlineData("grand-legions-large")]
    public void Pick_ManyDiverseArmiesAtTheBudgetRecommended_DealsEachPieceOfATierAlike(string id)
    {
        // Arrange - the user, 2026-12-20: "if a tier has 5 members, each should show up 20% of the time"; measured
        // that day over 10,000 armies a board, each piece within about a point of its share of its class; 8,000 armies
        // here, as 2,000 left the dear Fairy General at 72% of its tier's mean by chance (2026-12-25)
        QuickGame sized = QuickGame.All.Single(each => each.Id == id) with { HasPalacePieces = true };
        QuickGame game = sized with { Budget = QuickArmy.BudgetOf(sized) };
        int kept = QuickArmy.StartingPointsOf(game);
        Random random = new(20);

        // Act
        GrandPiece[] pieces =
            [.. Enumerable.Range(0, 8000).SelectMany(_ => QuickArmy.Pick(game, random, null, kept))];

        // Assert - each piece of a tier of several dealt within a quarter of its tier's mean
        ImmutableList<string> uneven =
        [
            .. from tier in QuickArmy.Dealable(game).GroupBy(piece => (piece.Class, piece.Tier))
            where tier.Count() > 1
            let counts = tier.Select(piece => (piece.Name, Count: pieces.Count(dealt => dealt.Id == piece.Id)))
                .ToArray()
            let mean = counts.Average(each => each.Count)
            from each in counts
            where each.Count < mean * 0.75 || each.Count > mean * 1.25
            select $"{each.Name} {each.Count} of {mean:F0}",
        ];
        Assert.Equal("", string.Join("; ", uneven));
    }

    [Fact]
    public void Deal_Purists_GetOnlyTheirGamesPiecesAndNoLifts()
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
                400,
                null,
                families
            )),
        ];

        // Assert
        bool isPure = dealt.All(state => state.Position.Occupants.Values
            .Where(piece => piece.Owner.Value > 0)
            .All(piece => GrandLegionsPieces.ById[piece.Kind].IsOf(families[piece.Owner.Value]!))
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
        // than its dealer reckoned, as they come first; a stronger one as before; the diverse armies' pieces worth no
        // more (a reserve may come from lifts not bought rather than dearer pieces)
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
                dealt.Sum(each => WorthOf(each.Diverse, 1)) <= dealt.Sum(each => WorthOf(each.Stronger, 1))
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

    [Theory]
    [InlineData("grand-legions-small", 1)]
    [InlineData("grand-legions-medium", 1)]
    [InlineData("grand-legions-large", 1)]
    [InlineData("grand-legions-small", 2)]
    [InlineData("grand-legions-large", 2)]
    public void Pick_AtABudget_FillsTheKingdomWhileAnyPieceFitsAndKeepsEachClassAtItsLeast(string id, int times)
    {
        // Arrange - the user, 2026-12-17: the classes' shares are "for the minimum numbers of pieces of each class
        // filling the 80%. For the other 20%, armies can have more of any class to fill the excess space and spend
        // down the budget"; before, an army was left squares free with the points for its cheapest piece; on a budget
        // the recommended, or some times that ("The main thing to be sure of with high budgets is that the army fills
        // the minimimum amount of space and has the suggested minimum number of pieces for each class")
        QuickGame sized = QuickGame.All.Single(each => each.Id == id);
        QuickGame game = sized with { Budget = QuickArmy.BudgetOf(sized) * times };
        int cheapest = QuickArmy.Dealable(game).Min(piece => piece.Value);
        ImmutableDictionary<PieceClass, int> least = QuickArmy.TargetOf(QuickArmy.AimOf(game));
        Random random = new(675);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
            [.. Enumerable.Range(0, 300).Select(_ => QuickArmy.Pick(game, random))];

        // Assert - no army with a square free and the points for a piece; every class at least its share of the aim
        int unfilled = armies.Count(army =>
            army.Count < game.Cells && game.Budget - army.Sum(piece => piece.Value) >= cheapest
        );
        Assert.Equal((0, true), (unfilled, armies.All(army => HasItsLeast(army, least))));

        // the leaders and infantry at least their shares; heavies, cavalry and artillery at least their shares
        // together, each at least a third of them, what does not divide by three falling to any (issue 668)
        static bool HasItsLeast(ImmutableList<GrandPiece> army, ImmutableDictionary<PieceClass, int> least)
        {
            PieceClass[] trio = [PieceClass.Heavy, PieceClass.Cavalry, PieceClass.Artillery];
            int trioLeast = trio.Sum(each => least[each]);
            return army.Count(piece => piece.Class == PieceClass.Leader) >= least[PieceClass.Leader]
                && army.Count(piece => piece.Class == PieceClass.Infantry) >= least[PieceClass.Infantry]
                && army.Count(piece => trio.Contains(piece.Class)) >= trioLeast
                && trio.All(each => army.Count(piece => piece.Class == each) >= trioLeast / 3);
        }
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
    public void Layout_OnASmallBoard_StartsNoPieceALeapFromAnEnemyKingdomAndKeepsWithinTheBudget(string id)
    {
        // Arrange
        QuickGame sized = QuickGame.All.Single(each => each.Id == id);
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

        // Assert - an exchanged piece costs no more than the one it replaced and what the budget still leaves
        // (SmallBoards.Placed), so the army stays within its budget; each priced as the game prices it
        ImmutableDictionary<PieceKindId, int> prices =
            QuickArmy.Dealable(game).ToImmutableDictionary(piece => piece.Id, piece => piece.Value);
        Assert.Equal(
            (true, true),
            (
                armies.All(army => army.Laid.All(piece =>
                    GrandLegionsPieces.ById[piece.Kind].Class == PieceClass.Leader
                    || !SmallBoards.ReachesFrom(game, piece)
                )),
                armies.All(army =>
                    army.Laid.Sum(piece =>
                        prices.GetValueOrDefault(piece.Kind, GrandLegionsPieces.ById[piece.Kind].Value)
                    )
                    <= game.Budget
                )
            )
        );
    }

    [Fact]
    public void Pick_ABudgetTooSmallForAnyLeader_IsLedByTheCheapestAloneAndNoOtherPiece()
    {
        // Arrange - a kingdom of 40, which aims at two leaders
        QuickGame game =
            QuickGame.CustomOf(new BoardSize(26, 26, 10, 4))! with { Budget = 10 };
        int cheapest =
            QuickArmy.Dealable(game).Where(piece => piece.Class == PieceClass.Leader).Min(piece => piece.Value);

        // Act
        ImmutableList<GrandPiece> army = QuickArmy.Pick(game, new Random(1));

        // Assert
        Assert.Equal(
            (2, 1, cheapest),
            (QuickArmy.TargetOf(QuickArmy.AimOf(game))[PieceClass.Leader], army.Count, army[0].Value)
        );
    }

    [Fact]
    public void Pick_WesternArmiesOnTheLargeBoard_DealsEachHeavyAlike()
    {
        // Arrange - report 3b02ce43, 2026-12-18: Philidor, a Western purist, dealt Rooks for all three heavies ("Where
        // the fuck are the bishops and queens?"); the large board at the report's budget, 211 (at the recommended 176,
        // the King's 70 and the Pawns leave too little for a Queen of 27)
        QuickGame game = QuickGame.Large with { Budget = 211 };
        Random random = new(3);

        // Act
        GrandPiece[] heavies =
        [
            .. Enumerable.Range(0, 300)
                .SelectMany(_ => QuickArmy.Pick(game, random, "Western"))
                .Where(piece => piece.Class == PieceClass.Heavy),
        ];

        // Assert - Queen, Rook and Bishop each a fifth of the heavies or more, not the Rook four in five
        Assert.True(
            new[] { GrandLegionsPieces.Queen, GrandLegionsPieces.Rook, GrandLegionsPieces.Bishop }
                .All(kind => Share(heavies, piece => piece.Id == kind) >= 0.2)
        );
    }

    [Theory]
    [InlineData("Western")]
    [InlineData("Xiangqi")]
    [InlineData("Janggi")]
    [InlineData("Shogi")]
    [InlineData("Makruk")]
    [InlineData("Checkers")]
    [InlineData("Tafl")]
    public void Pick_AFamilysArmyOnTheLargeBoard_HasOneOfEachOfItsPiecesButItsLeaders(string family)
    {
        // Arrange - the user, 2026-12-18: "For all family-bots, they should be able to start with at least one of each
        // of their pieces, except the leaders, in the large game"; at the budget recommended, as the server deals by
        // default, keeping its starting points recommended; palace pieces too
        QuickGame sized = QuickGame.Large with { HasPalacePieces = true };
        QuickGame game = sized with { Budget = QuickArmy.BudgetOf(sized) };
        ImmutableList<PieceKindId> kinds =
            [.. QuickArmy.DealableOf(game, family).Where(piece => piece.Class != PieceClass.Leader).Select(p => p.Id)];
        Random random = new(11);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
        [
            .. Enumerable.Range(0, 100)
                .Select(_ => QuickArmy.Pick(game, random, family, QuickArmy.StartingPointsOf(game))),
        ];

        // Assert
        Assert.All(armies, army => Assert.All(kinds, kind => Assert.Contains(army, piece => piece.Id == kind)));
    }

    [Fact]
    public void Pick_AWesternArmyOnTheSmallBoard_HasAHeavyEveryTimeAndAnyOfItsHeavies()
    {
        // Arrange - the user, 2026-12-18: "It always need to have at least one heavy and all of these should be
        // possible!"; a Western army on the small board had a Knight, never a Queen, Rook or Bishop
        QuickGame sized = QuickGame.Small;
        QuickGame game = sized with { Budget = QuickArmy.BudgetOf(sized) };
        Random random = new(13);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
        [
            .. Enumerable.Range(0, 300)
                .Select(_ => QuickArmy.Pick(game, random, "Western", QuickArmy.StartingPointsOf(game))),
        ];

        // Assert - each heavy in a fifth of the armies or more
        Assert.Equal(
            (true, true),
            (
                armies.All(army => army.Any(piece => piece.Class == PieceClass.Heavy)),
                new[] { GrandLegionsPieces.Queen, GrandLegionsPieces.Rook, GrandLegionsPieces.Bishop }.All(kind =>
                    armies.Count(army => army.Any(piece => piece.Id == kind)) >= armies.Count / 5
                )
            )
        );
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(QuickArmy.Stronger, false)]
    public void Pick_AtTwiceTheBudget_TradesUpTheLastOfAKindOnlyForStrongerPieces(int reserve, bool keepsKinds)
    {
        // Arrange - the user, 2026-12-18: "Never upgrade away the last piece of a kind", "except for games configured
        // for more powerful pieces instead of more diverse armies"; Western armies on the large board at twice the
        // budget, keeping nothing back
        QuickGame sized = QuickGame.Large;
        QuickGame game = sized with { Budget = QuickArmy.BudgetOf(sized) * 2 };
        ImmutableList<PieceKindId> kinds =
        [
            .. QuickArmy.DealableOf(game, "Western").Where(piece => piece.Class != PieceClass.Leader).Select(p => p.Id),
        ];
        Random random = new(17);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
            [.. Enumerable.Range(0, 100).Select(_ => QuickArmy.Pick(game, random, "Western", reserve))];

        // Assert
        Assert.Equal(
            keepsKinds,
            armies.All(army => kinds.All(kind => army.Any(piece => piece.Id == kind)))
        );
    }

    [Fact]
    public void Pick_MixedArmiesOnEveryQuickBoard_DealEveryPieceAHundredthOfItsClassOrMore()
    {
        // Arrange - the user, 2026-12-18: "Every piece should appear at least one percent of all times a piece of its
        // class is selected", across many games, "not necessarily counting piece selection for family-bots"
        ImmutableList<QuickGame> games =
        [
            .. QuickGame.All
                .Select(quick => quick with { HasPalacePieces = true })
                .Select(sized => sized with { Budget = QuickArmy.BudgetOf(sized) }),
        ];
        Random random = new(19);

        // Act
        ImmutableList<(ImmutableList<GrandPiece> Dealable, GrandPiece[] Dealt)> boards =
        [
            .. games.Select(game => (
                QuickArmy.Dealable(game),
                (GrandPiece[])[
                    .. Enumerable.Range(0, 700)
                        .SelectMany(_ => QuickArmy.Pick(game, random, null, QuickArmy.StartingPointsOf(game))),
                ]
            )),
        ];

        // Assert - each piece counted on the boards that may deal it (the small board sets some apart)
        Assert.All(
            boards.SelectMany(board => board.Dealable).DistinctBy(piece => piece.Id),
            piece =>
            {
                GrandPiece[] dealt =
                [
                    .. boards.Where(board => board.Dealable.Any(each => each.Id == piece.Id))
                        .SelectMany(board => board.Dealt),
                ];
                Assert.True(
                    dealt.Count(each => each.Id == piece.Id) >= 0.01 * dealt.Count(each => each.Class == piece.Class),
                    piece.Name
                );
            }
        );
    }

    [Fact]
    public void BudgetOf_TheQuickBoards_PaysForWhatAClassDrawsOnAverageOrThePuristsArmiesIfMore()
    {
        // Arrange - a class's piece priced at what one drawn of it costs on average, each tier at its share; the user,
        // 2026-12-18: the budget for any board the larger of the mixed army's and "the cheapest reasonable army of the
        // dearest-needing purist", filling 80% of its kingdom; Western's, its Queen, Rook and Bishop; Tafl's set aside
        // ("It should probably be set aside"), and Fairy's ("As long as the army is diverse ... it is enough")
        ImmutableList<QuickGame> games = QuickGame.All;

        // Act
        string budgets =
            string.Join(' ', games.Select(game => $"{QuickArmy.TargetBudget(game)}/{QuickArmy.BudgetOf(game)}"));

        // Assert
        // (the custom board's purists, their aim's odd trio piece a heavy since #781, need less than before; a class
        // draws a little dearer on average since the Witness's kin, the purists' still Western's)
        // (the Herald, artillery at 16 since 2026-12-27, a class's average a point dearer on the medium and large)
        // (the King (Turkish) at 90, not 82, 2027-01-02: the custom board's leaders a point dearer on average)
        Assert.Equal("102/129 117/137 176/211 145/171", budgets);
    }

    private static string Of(ImmutableDictionary<PieceClass, int> target) =>
        string.Join(' ', Order.Select(pieceClass => target[pieceClass]));

    private static double Share(GrandPiece[] pieces, Func<GrandPiece, bool> isOf) =>
        pieces.Count(isOf) / (double)pieces.Length;
}
