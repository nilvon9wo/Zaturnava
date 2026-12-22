using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.GrandLegionsPieces;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.PieceClass;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

public sealed class QuickArmyTest
{
    private static readonly ImmutableList<int> Seeds = [.. Enumerable.Range(0, 40)];

    public static TheoryData<string> Games => [.. QuickGame.All.Select(game => game.Id)];

    /// <summary>The quick games whose kingdoms have room for a palace: all but the medium, 4 × 2.</summary>
    public static TheoryData<string> PalacedGames =>
        [.. QuickGame.All.Where(game => !PalaceSquares.Centres(game.Kingdom).IsEmpty).Select(game => game.Id)];

    /// <summary>
    /// Budgets from the recommended one to the cap (every square of the kingdom at the dearest piece's price), in
    /// quarters of the way between, and the 211 the user set on the small board (their report of 2026-12-04). The cap
    /// is the one of the edition dealt from, whose dearest piece is the Dragon King, not the Prophet that came later.
    /// </summary>
    public static TheoryData<string, int> GamesAndBudgets
    {
        get
        {
            TheoryData<string, int> data = [];
            foreach (QuickGame quick in QuickGame.All)
            {
                int recommended = QuickArmy.BudgetOf(quick with { Edition = QuickArmy.PalacesAnywhereEdition });
                int cap = CapAt(quick, Chaturaji2027Rules.FreeFlightEdition);
                IEnumerable<int> budgets = Enumerable.Range(0, 5)
                    .Select(step => recommended + ((cap - recommended) * step / 4))
                    .Append(211)
                    .Distinct();
                foreach (int budget in budgets)
                {
                    data.Add(quick.Id, budget);
                }
            }

            return data;
        }
    }

    /// <summary>
    /// The game's cap (every square of its kingdom at the dearest piece's price) as it was in a game of
    /// <paramref name="edition"/>: its dearest piece then, the Dragon King, before the Prophet came (edition 24).
    /// </summary>
    private static int CapAt(QuickGame quick, int edition) =>
        GrandLegionsRules.RulesOf(quick).DraftBudgetLimit!.Value
        / GrandLegionsPieces.Catalogue.Max(piece => piece.Value)
        * GrandLegionsPieces.Catalogue
            .Where(piece => piece.Edition <= edition)
            .Max(piece => piece.ValueAt(edition));

    [Theory]
    [MemberData(nameof(GamesAndBudgets))]
    public void Deal_AtAnyBudgetUpToTheCap_LeavesNoMoreThanAFewPointsToStartWith(string id, int budget)
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.All.Single(quick => quick.Id == id));

        // Act
        ImmutableList<int> left =
        [
            .. Enumerable.Range(0, 20).SelectMany(seed =>
                rules.Deal(
                    rules.CreateInitialState(),
                    (seed * 104_729) + 12_345,
                    edition: Chaturaji2027Rules.FreeFlightEdition,
                    budget: budget
                ).Unspent.Values
            ),
        ];

        // Assert - the user, 2026-12-04: "There should never be more than a few points to start with"
        Assert.All(left, each => Assert.InRange(each, 0, QuickArmy.FewLeft));
    }

    [Fact]
    public void RecommendedStartingPoints_OnEveryQuickGame_IsTheGapToThePuristBudgetAndATenthMore()
    {
        // Arrange - the user, 2026-12-18: a mixed army keeps as score "up to the gap between the two prices", the
        // purists' budget and its own, by default, "with a little margin for error"
        ImmutableList<QuickGame> games = [.. QuickGame.All.Select(quick => quick with { Edition = int.MaxValue })];

        // Act
        ImmutableList<int?> told =
            [.. QuickGame.All.Select(quick => GrandLegionsRules.RulesOf(quick).RecommendedStartingPoints)];

        // Assert
        Assert.Equal(
            [.. games.Select(game => (int?)Gapped(QuickArmy.BudgetOf(game) - QuickArmy.TargetBudget(game)))],
            told
        );

        static int Gapped(int gap) => gap + (int)Math.Ceiling(gap / 10.0);
    }

    [Fact]
    public void Pick_WhenTheBudgetIsTheCap_SpendsItAllKeepingALeader()
    {
        // Arrange - the small board at the cap, every square at the dearest leader's price
        QuickGame played = QuickGame.Small with { Edition = QuickArmy.PalacesAnywhereEdition };
        int cap = CapAt(QuickGame.Small, played.Edition);
        QuickGame game = played with { Budget = cap };

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
            [.. Enumerable.Range(0, 10).Select(seed => QuickArmy.Pick(game, new Random(seed)))];

        // Assert - more than one leader where the budget pays for it (the user, 2026-12-04: no rule of only one)
        Assert.All(armies, army =>
        {
            Assert.Equal(cap, army.Sum(piece => piece.Value));
            Assert.Contains(army, piece => piece.Class == Leader);
        });
    }

    [Theory]
    [InlineData("grand-legions-small")]
    [InlineData("grand-legions-medium")]
    [InlineData("grand-legions-large")]
    public void Pick_ForEachClass_DealsMostlyItsCorePiecesAndItsOutliersSeldomButSometimes(string id)
    {
        // Arrange - at the budget dealing gives (Dealt)
        QuickGame played = QuickGame.All.Single(quick => quick.Id == id) with
        {
            Edition = QuickArmy.PalacesAnywhereEdition,
            HasPalacePieces = true,
        };
        QuickGame game = played with { Budget = QuickArmy.BudgetOf(played) };

        // Act - 2,000 armies, one leader each, by seeds spread apart (seeds in a row draw alike at first)
        ImmutableList<GrandPiece> dealt =
        [
            .. Enumerable.Range(0, 2000)
                .SelectMany(seed => QuickArmy.Pick(game, new Random((seed * 104_729) + 12_345))),
        ];

        // Assert: the designer's 80% in each class (2026-12-03: "around 80%... 90% is already showing red flags"),
        // within what 2,000 leaders may stray
        Assert.All(
            dealt.GroupBy(piece => piece.Class),
            ofClass =>
            {
                double core = (double)ofClass.Count(piece => piece.IsCore == true) / ofClass.Count();
                Assert.InRange(core, 0.77, 0.83);
            }
        );
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void Pick_ForEachQuickGame_MeetsTheMinimumsWithinTheBudgetAndTheKingdom(string id)
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies = [.. Seeds.Select(seed => QuickArmy.Pick(game, new(seed)))];

        // Assert
        Assert.All(armies, army =>
        {
            Assert.All(
                game.Minimums,
                minimum => Assert.True(army.Count(piece => piece.Class == minimum.Key) >= minimum.Value)
            );
            Assert.True(army.Sum(piece => piece.Value) <= game.Budget);
            Assert.True(army.Count <= game.Cells);
            _ = Assert.Single(army, piece => piece.Class == Leader);
            Assert.All(army, piece => Assert.Contains(piece, QuickArmy.Eligible(game)));
        });
    }

    [Fact]
    public void Pick_WhenTheSpareBudgetIsSpreadEvenlyOrNot_DealsDearerPiecesOnlyWhenNot()
    {
        // Arrange - the large game, whose first slots could once spend what the last needed: each army's dearest piece
        // but its leader, all told
        int DearestDealt(int edition) =>
            Enumerable.Range(0, 200)
                .Sum(seed => QuickArmy.Pick(QuickGame.Large with { Edition = edition }, new(seed))
                    .Where(piece => piece.Class != Leader)
                    .Select(piece => piece.Value)
                    .Max()
                );

        // Act
        (int Before, int Since) dearest = (
            DearestDealt(QuickArmy.EvenSpreadEdition - 1),
            DearestDealt(QuickArmy.EvenSpreadEdition)
        );

        // Assert
        Assert.True(dearest.Before > dearest.Since, $"{dearest}");
    }

    [Theory]
    [InlineData("grand-legions-small", 110, 121)]
    [InlineData("grand-legions-medium", 125, 134)]
    [InlineData("grand-legions-large", 200, 211)]
    public void BudgetOf_BeforeTheFormulaEditionOrFromIt_IsTheGamesOwnOrTheFormulas(string id, int before, int since)
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id);

        // Act
        (int Before, int Since, int Formula) budgets = (
            QuickArmy.BudgetOf(game with { Edition = QuickArmy.FormulaEdition - 1 }),
            QuickArmy.BudgetOf(game with { Edition = QuickArmy.FormulaEdition }),
            QuickArmy.FormulaBudget(game with { Edition = QuickArmy.FormulaEdition })
        );

        // Assert
        Assert.Equal((before, since, since), budgets);
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void Pick_FromTheFormulaEdition_MeetsTheMinimumsWithinTheFormulasBudget(string id)
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id) with { Edition = QuickArmy.FormulaEdition };
        int budget = QuickArmy.BudgetOf(game);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies =
            [.. Seeds.Select(seed => QuickArmy.Pick(game with { Budget = budget }, new(seed)))];

        // Assert
        Assert.All(armies, army =>
        {
            Assert.All(
                game.Minimums,
                minimum => Assert.True(army.Count(piece => piece.Class == minimum.Key) >= minimum.Value)
            );
            Assert.True(army.Sum(piece => piece.Value) <= budget);
            _ = Assert.Single(army, piece => piece.Class == Leader);
        });
    }

    [Theory]
    [InlineData("grand-legions-small", 6)]
    [InlineData("grand-legions-medium", 8)]
    [InlineData("grand-legions-large", 16)]
    [InlineData("grand-legions-custom", 10)]
    public void AimOf_ForEachQuickGame_IsFourFifthsOfItsKingdomRoundedUpOrItsMinimumsIfMore(string id, int expected)
    {
        // Arrange - kingdoms of 6, 8, 18 and 12 squares, with 6, 8, 16 and 9 pieces at least (playtest 2026-11-15, E2;
        // the small game's kingdoms 3 × 2 since 2026-11-26, fewer than the medium's)
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id);

        // Act
        int aim = QuickArmy.AimOf(game);

        // Assert
        Assert.Equal(expected, aim);
    }

    [Theory]
    [InlineData(8, "1,1,1,1,4")]
    [InlineData(21, "2,3,3,2,11")]
    [InlineData(30, "2,5,4,4,15")]
    public void TargetOf_ACount_IsALeaderPerTwentyHalfInfantryAndTheRestEvenlyButNeverBelowTheMinimums(
        int count,
        string expected
    )
    {
        // Arrange - the small game, at least a leader, a heavy, a cavalry and three infantry (E1)
        QuickGame game = QuickGame.Small;

        // Act
        ImmutableDictionary<PieceClass, int> target = QuickArmy.TargetOf(game, count);

        // Assert - leaders, heavies, cavalry, artillery, infantry
        Assert.Equal(
            expected,
            string.Join(",", new[] { Leader, Heavy, Cavalry, Artillery, Infantry }.Select(each => target[each]))
        );
    }

    [Fact]
    public void TargetOf_WhenTheMinimumsAskForMore_KeepsTheMinimums()
    {
        // Arrange - the large game, at least 3 heavies, 2 cavalry, 2 artillery and 8 infantry
        QuickGame game = QuickGame.Large;

        // Act
        ImmutableDictionary<PieceClass, int> target = QuickArmy.TargetOf(game, 4);

        // Assert
        Assert.Equal(
            "1,3,2,2,8",
            string.Join(",", new[] { Leader, Heavy, Cavalry, Artillery, Infantry }.Select(each => target[each]))
        );
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void BudgetOf_FromTheCompositionEdition_IsWhatItsCompositionCostsAtAveragePrices(string id)
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id) with { Edition = QuickArmy.CompositionEdition };

        // Act
        int budget = QuickArmy.BudgetOf(game);

        // Assert - at least the formula's, as the composition has at least the minimums
        Assert.Equal(QuickArmy.CompositionBudget(game), budget);
        Assert.True(budget >= QuickArmy.FormulaBudget(game));
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void Pick_FromTheCompositionEdition_FillsFourFifthsOfTheKingdomInTheCompositionAimedAtWithinTheBudget(
        string id
    )
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id) with { Edition = QuickArmy.CompositionEdition };
        game = game with { Budget = QuickArmy.BudgetOf(game) };
        ImmutableDictionary<PieceClass, int> target = QuickArmy.TargetOf(game, QuickArmy.AimOf(game));

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies = [.. Seeds.Select(seed => QuickArmy.Pick(game, new(seed)))];

        // Assert
        Assert.All(armies, army =>
        {
            Assert.InRange(army.Count, QuickArmy.AimOf(game), game.Cells);
            Assert.All(target, aim => Assert.True(army.Count(piece => piece.Class == aim.Key) >= aim.Value));
            Assert.True(army.Sum(piece => piece.Value) <= game.Budget);
            Assert.All(army, piece => Assert.Contains(piece, QuickArmy.Eligible(game)));
        });
    }

    [Theory]
    [InlineData(Infantry)]
    [InlineData(Heavy)]
    [InlineData(Cavalry)]
    public void Pick_FromTheCompositionEdition_DrawsTheDearestAndTheCheapestOfAClassSeldom(PieceClass pieceClass)
    {
        // Arrange - the large game: its class's pieces, by price (E3)
        QuickGame game = QuickGame.Large with { Edition = QuickArmy.CompositionEdition };
        game = game with { Budget = QuickArmy.BudgetOf(game) };
        ImmutableList<int> prices =
        [
            .. QuickArmy.Eligible(game)
                .Where(piece => piece.Class == pieceClass)
                .Select(piece => piece.Value)
                .Order(),
        ];

        // Act
        ImmutableDictionary<int, int> counts = Enumerable.Range(0, 300)
            .SelectMany(seed => QuickArmy.Pick(game, new(seed)))
            .Where(piece => piece.Class == pieceClass)
            .GroupBy(piece => piece.Value)
            .ToImmutableDictionary(price => price.Key, price => price.Count());

        // Assert - the price drawn most often lies strictly between the cheapest and the dearest
        int commonest = counts.MaxBy(price => price.Value).Key;
        Assert.InRange(commonest, prices[0] + 1, prices[^1] - 1);
        Assert.True(counts.GetValueOrDefault(prices[^1]) < counts[commonest] / 4);
    }

    [Fact]
    public void Pick_FromTheCompositionEditionForAKingdomOfMoreThanTwentyPieces_GivesALeaderForEachTwenty()
    {
        // Arrange - a custom game of kingdoms 8 × 4: 26 pieces aimed at, so 2 leaders
        QuickGame game = QuickGame.CustomOf(new BoardSize(20, 20, 8, 4))! with
        {
            Edition = QuickArmy.CompositionEdition,
        };
        game = game with { Budget = QuickArmy.BudgetOf(game) };
        ImmutableList<GrandPiece> army = QuickArmy.Pick(game, new(4));

        // Act
        ImmutableList<ArmyPiece> laid = QuickArmy.Layout(game, army, new(4));

        // Assert - the throne the first leader's square, in the back rank
        Assert.True(army.Count(piece => piece.Class == Leader) >= 2);
        Assert.Equal(Leader, GrandLegionsPieces.ById[laid[0].Kind].Class);
        Assert.Equal(0, laid[0].Row);
    }

    [Fact]
    public void Pick_FromTheCompositionEditionWhenTheBudgetIsTight_KeepsTheMinimumsCheapestAndStops()
    {
        // Arrange - the cheapest leader and heavy cost 65 and 4 (the Lance), and only 10 to spend
        QuickGame game = Tight(10) with { Edition = QuickArmy.CompositionEdition };

        // Act
        ImmutableList<GrandPiece> army = QuickArmy.Pick(game, new(3));

        // Assert
        Assert.Equal([Lance, SilverGeneral], army.Select(piece => piece.Id).OrderBy(Name));
    }

    [Fact]
    public void Pick_FromTheCompositionEditionWhenTheBudgetIsLarge_FillsTheKingdomPastTheAim()
    {
        // Arrange - the small game, ten times its budget
        QuickGame game = QuickGame.Small with { Edition = QuickArmy.CompositionEdition };
        game = game with { Budget = QuickArmy.BudgetOf(game) * 10 };

        // Act
        ImmutableList<GrandPiece> army = QuickArmy.Pick(game, new(2));

        // Assert
        Assert.Equal(game.Cells, army.Count);
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void Pick_ForEachQuickGame_PicksArmiesThatDiffer(string id)
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id);

        // Act
        ImmutableHashSet<string> armies =
        [
            .. Seeds.Select(seed => string.Join(",", QuickArmy.Pick(game, new(seed)).Select(piece => piece.Id.Value))),
        ];

        // Assert
        Assert.True(armies.Count > 1);
    }

    [Fact]
    public void Eligible_WithoutRivers_LeavesOutWhatAPalaceConfinesButNotWhatARiverOnlyHindersNorPalaceLinesEmpower()
    {
        // Arrange - no palaces nor rivers; the user, 2026-11-28: "Every piece should be elligible"
        QuickGame game = QuickGame.Medium;

        // Act
        ImmutableList<PieceKindId> eligible = [.. QuickArmy.Eligible(game).Select(piece => piece.Id)];

        // Assert
        Assert.DoesNotContain(XiangqiGeneral, eligible);
        Assert.DoesNotContain(JanggiGuard, eligible);
        Assert.Contains(JanggiSoldier, eligible);
        Assert.Contains(XiangqiSoldier, eligible);
        Assert.Contains(XiangqiElephant, eligible);
        Assert.Contains(Lance, eligible);
    }

    [Fact]
    public void Eligible_WithRivers_LetsInWhatARiverHoldsButNotWhatAPalaceDoes()
    {
        // Arrange
        QuickGame game = QuickGame.Medium with { Rivers = Rivers.NorthSouth };

        // Act
        ImmutableList<PieceKindId> eligible = [.. QuickArmy.Eligible(game).Select(piece => piece.Id)];

        // Assert
        Assert.Contains(XiangqiSoldier, eligible);
        Assert.Contains(XiangqiElephant, eligible);
        Assert.DoesNotContain(XiangqiAdvisor, eligible);
    }

    [Fact]
    public void Eligible_WithPalacePieces_LetsInWhatAPalaceHoldsWhereTheKingdomHasRoomForAPalace()
    {
        // Arrange - the large game's kingdoms have room for a palace; one 3 wide and 1 deep has none
        QuickGame game = QuickGame.Large with { HasPalacePieces = true };
        QuickGame shallow = Roomy with { HasPalacePieces = true };

        // Act
        ImmutableList<PieceKindId> eligible = [.. QuickArmy.Eligible(game).Select(piece => piece.Id)];
        ImmutableList<PieceKindId> cramped = [.. QuickArmy.Eligible(shallow).Select(piece => piece.Id)];

        // Assert
        Assert.Equal(
            (true, true, true, false),
            (
                eligible.Contains(XiangqiGeneral),
                eligible.Contains(JanggiGuard),
                eligible.Contains(XiangqiAdvisor),
                cramped.Contains(JanggiGuard)
            )
        );
    }

    [Fact]
    public void Layout_WhereverItsPalaceStands_NeverPutsTheThroneOnTheKingdomsFrontRankOrInnerSide()
    {
        // Arrange - a palace about every square of the kingdom, its front corner too, and an army dealt no palace
        // (the user's word of 2026-11-20: "Putting the king on the front ranks is ridiculous")
        QuickGame game = QuickGame.Large with { HasPalacePieces = true, HasEdgePalaces = true };

        // Act
        ImmutableList<ArmyPiece> thrones =
        [
            .. game.Kingdom.SelectMany(centre => Seeds.Select(seed => QuickArmy.Layout(
                    game,
                    QuickArmy.Pick(game, new(seed)),
                    new(seed),
                    PalaceSquares.Window(centre)
                )[0]
            )),
            .. Seeds.Select(seed => QuickArmy.Layout(game, QuickArmy.Pick(game, new(seed)), new(seed))[0]),
        ];

        // Assert
        Assert.All(
            thrones,
            throne => Assert.True(throne.Row < game.KingdomDepth - 1 && throne.Column < game.KingdomWidth - 1)
        );
    }

    [Theory]
    [MemberData(nameof(PalacedGames))]
    public void Layout_WithPalacePieces_PutsThoseButTheLeaderInThePalaceAboutTheThrone(string id)
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id) with { HasPalacePieces = true };

        // Act
        ImmutableList<ImmutableList<ArmyPiece>> armies =
            [.. Seeds.Select(seed => QuickArmy.Layout(game, QuickArmy.Pick(game, new(seed)), new(seed)))];

        // Assert - some army holds such a piece; each stands in its palace, and no two share a square
        Assert.Contains(armies, army => army.Any(IsHeld));
        Assert.All(armies, army =>
        {
            ArmyPiece leader = army.Single(piece => GrandLegionsRules.Leaders.Contains(piece.Kind));
            ImmutableList<ArmySquare> palace = PalaceSquares.Window(
                PalaceSquares.CentreAbout(PalaceSquares.Centres(game.Kingdom), new ArmySquare(leader.Column, 0))
            );
            Assert.Equal(0, leader.Row);
            Assert.All(army.Where(IsHeld), held => Assert.Contains(new ArmySquare(held.Column, held.Row), palace));
            Assert.Equal(army.Count, army.Select(piece => (piece.Column, piece.Row)).Distinct().Count());
        });
    }

    [Fact]
    public void Layout_WithPalacePiecesWhenTheLeaderIsKeptToOneColour_LeavesItOnTheThroneTheirPalaceIsAbout()
    {
        // Arrange - the large game, as dealt now (the user's report of 2026-11-19, of a Guard on d2 outside the
        // palace a1:c3: the Checkers King, spread over both colours, left the palace's pieces outside the palace that
        // the game placed about its new square)
        QuickGame game = QuickGame.Large with { HasPalacePieces = true, Edition = QuickArmy.ThroneKeptEdition };

        // Act
        ImmutableList<ImmutableList<ArmyPiece>> armies =
        [
            .. Enumerable.Range(0, 300).Select(seed =>
                QuickArmy.Layout(game, QuickArmy.Pick(game, new(seed)), new(seed))
            ),
        ];

        // Assert - among them, armies led by a leader kept to one colour, with pieces a palace holds; each such
        // piece in the palace about its leader's square
        Assert.Contains(armies, army => army.Any(IsHeld) && army.Any(IsColourBoundLeader));
        Assert.All(armies, army =>
        {
            ArmyPiece leader = army.Single(piece => GrandLegionsRules.Leaders.Contains(piece.Kind));
            ImmutableList<ArmySquare> palace = PalaceSquares.Window(
                PalaceSquares.CentreAbout(
                    PalaceSquares.Centres(game.Kingdom),
                    new ArmySquare(leader.Column, leader.Row)
                )
            );
            Assert.All(army.Where(IsHeld), held => Assert.Contains(new ArmySquare(held.Column, held.Row), palace));
        });
    }

    [Fact]
    public void Layout_WithSeveralLeaders_PutsOnlyThoseAPalaceHoldsInThePalaceAndDispersesTheRest()
    {
        // Arrange - a game of large kingdoms, as dealt now, with several leaders each (the user's report of 2026-11-19,
        // of flying generals starting outside the palace)
        QuickGame game = QuickGame.CustomOf(new BoardSize(20, 20, 8, 4))! with
        {
            HasPalacePieces = true,
            Edition = QuickArmy.HeldLeadersEdition,
        };

        // Act
        ImmutableList<ImmutableList<ArmyPiece>> armies =
        [
            .. Enumerable.Range(0, 300).Select(seed =>
                QuickArmy.Layout(game, QuickArmy.Pick(game, new(seed)), new(seed))
            ),
        ];

        // Assert - among them, armies with a leader a palace holds beside the one on the throne, each such leader in
        // the palace about the throne; and armies with other leaders beside the throne's, some of them outside it
        // (the user's word of 2026-11-19: most leaders start anywhere; only those restricted to the palace may not)
        static bool IsConfined(ArmyPiece piece) => PalaceConfinement.Confined.Contains(piece.Kind);
        ImmutableList<ArmySquare> PalaceOf(ImmutableList<ArmyPiece> army) =>
            PalaceSquares.Window(
                PalaceSquares.CentreAbout(
                    PalaceSquares.Centres(game.Kingdom),
                    new ArmySquare(army[0].Column, army[0].Row)
                )
            );
        bool IsInPalace(ArmyPiece piece, ImmutableList<ArmyPiece> army) =>
            PalaceOf(army).Contains(new ArmySquare(piece.Column, piece.Row));
        Assert.Contains(armies, army => army.Skip(1).Any(piece => IsConfined(piece) && IsLeader(piece)));
        Assert.Contains(
            armies,
            army => army.Skip(1).Any(piece => IsLeader(piece) && !IsConfined(piece) && !IsInPalace(piece, army))
        );
        Assert.All(
            armies,
            army => Assert.All(army.Skip(1).Where(IsConfined), held => Assert.True(IsInPalace(held, army)))
        );
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 4)]
    [InlineData(true, true, 1)]
    public void PalacesDealt_FromItsEdition_PlacesEachSeatsAtRandomOrNoneWithoutPalaces(
        bool hasPalaces,
        bool areAlike,
        int distinct
    )
    {
        // Arrange - kingdoms 18 x 6, with room for a palace about 64 squares
        QuickGame game = QuickGame.CustomOf(new BoardSize(26, 26, 18, 6))! with
        {
            HasPalaces = hasPalaces,
            Edition = QuickArmy.PalacesAnywhereEdition,
        };

        // Act
        ImmutableList<ArmySquare> dealt = QuickArmy.PalacesDealt(game, 5, areAlike);

        // Assert
        Assert.Equal(
            (hasPalaces ? 4 : 0, distinct, true),
            (dealt.Count, dealt.Distinct().Count(), dealt.All(PalaceSquares.Centres(game.Kingdom).Contains))
        );
    }

    [Fact]
    public void Pick_WhenAHugeArmyIsDealtUpToTheMostItsBoardAllows_DealsAsItDidBeforeDealingWasMadeQuick()
    {
        // Arrange - the user's report d4421c07 (2026-12-05): a custom game of 26 x 26, kingdoms 20 x 4, its budget
        // held to the most (6240), failed to start, its deal taking so long ("TypeError: Failed to fetch"); dealing
        // was made some five times quicker, and must deal every army as it did before, so that each seed's game is
        // the same; the armies of such a game, at that budget and less, of any family and of the Shogi pieces only
        QuickGame huge = QuickGame.CustomOf(new BoardSize(26, 26, 20, 4))! with
        {
            Edition = QuickArmy.PalacesAnywhereEdition,
        };
        int most = CapAt(huge, huge.Edition);

        // Act
        string dealt = string.Join(
            ';',
            new[] { most, 2000, 900 }.SelectMany(budget => Enumerable.Range(0, 2).SelectMany(seed =>
                new[] { null, "Shogi" }.Select(family =>
                    string.Join(
                        ',',
                        QuickArmy.Pick(huge with { Budget = budget }, new Random(seed), family)
                            .Select(piece => piece.Id.Value)
                    )
                )
            ))
        );

        // Assert - as the code before dealt them, fingerprinted (the same as it dealt every quick game's armies too, of
        // seeds 0 to 5, and those of budgets 6240, 2000 and 900 above, compared whole when it was made quick)
        Assert.Equal(
            (6240, "FDD039C066A67F0C"),
            (most, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dealt)))[..16])
        );
    }

    private static bool IsLeader(ArmyPiece piece) => GrandLegionsRules.Leaders.Contains(piece.Kind);

    [Fact]
    public void Dealt_WhenItsCreatorSetsABudget_SpendsItNotTheFormulas()
    {
        // Arrange - the small board with kingdoms of 9 squares, more than the least of each class fill, 4 seats
        QuickGame game = QuickGame.Small with { KingdomDepth = 3, Edition = QuickArmy.ThroneKeptEdition };

        // Act - a budget no army can spend before its kingdom is full, and one too small for more than the least
        ImmutableList<Placement> rich = QuickArmy.Dealt(game, 3, budget: 100_000);
        ImmutableList<Placement> poor = QuickArmy.Dealt(game, 3, budget: 1);

        // Assert - every square of every kingdom filled; the least of each class, and no more
        Assert.Equal((36, 24), (rich.Count, poor.Count));
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void Dealt_WhenEverySeatIsNamedAFamily_DealsEachArmyALeader(string id)
    {
        // Arrange - the user's report of 2026-12-03: training crashed dealing the medium game, an army with no leader
        // (a family whose leaders the board deals none of: Xiangqi's palace-bound Generals, with no palace pieces);
        // and palaces asked for where no kingdom has room for one; every way a game is dealt by composition
        QuickGame quick = QuickGame.All.Single(each => each.Id == id);
        ImmutableList<string?> families = [null, .. Enum.GetNames<Tradition>()];
        ImmutableList<QuickGame> games =
        [
            .. Enumerable.Range(0, 8).SelectMany(flags => Enum.GetValues<Rivers>().SelectMany(rivers =>
                Enumerable.Range(QuickArmy.CompositionEdition, 4).Select(edition => quick with
                {
                    Rivers = rivers,
                    HasPalaces = (flags & 1) != 0,
                    HasPalacePieces = (flags & 2) != 0,
                    HasEdgePalaces = (flags & 4) != 0,
                    Edition = edition,
                })
            )),
        ];

        // Act
        ImmutableList<string> leaderless =
        [
            .. games.SelectMany(game => families
                .Where(family => IsLeaderless(game, 0, family))
                .Select(family => $"{game.Edition} {game.Rivers} {game.HasPalaces} {game.HasPalacePieces} {family}")
            ),
        ];

        // Assert
        Assert.Empty(leaderless);
    }

    /// <summary>Whether, as <paramref name="seed"/> deals, a seat has no leader, or dealing fails.</summary>
    private static bool IsLeaderless(QuickGame game, int seed, string? family)
    {
        try
        {
            ImmutableList<Placement> dealt = QuickArmy.Dealt(game, seed, families: [family, family, family, family]);
            return Enumerable.Range(0, 4).Any(seat => !dealt.Any(placed =>
                placed.Owner == new SeatId(seat) && ById[placed.Kind].Class == Leader
            ));
        }
        catch (ArgumentOutOfRangeException)
        {
            return true;
        }
    }

    [Fact]
    public void Dealt_WhenASmallBoardHasPalacePieces_DealsEachFamilyOnlyItsOwnGamesPiecesLeaderIncluded()
    {
        // Arrange - the user's report of 2026-12-04: the small game, palaces and palace pieces, edge palaces, 121 to
        // spend; Yi Sun-sin, "a Janggi purist", dealt an Evangelist as its leader, the small board having set aside
        // Janggi's General, its only leader, as palace-bound ("The dealer should never give the bots dedicated to
        // particular games pieces from other games"); every family, at every seat, over many deals
        QuickGame game = QuickGame.Small with
        {
            HasPalaces = true,
            HasPalacePieces = true,
            HasEdgePalaces = true,
            Edition = 16,
        };
        string[] families = ["Western", "Xiangqi", "Janggi", "Shogi", "Makruk", "Checkers", "Tafl", "Fairy", "Othello"];
        int[] seeds = [1765609209, .. Enumerable.Range(0, 12)];

        // Act
        ImmutableList<string> foreign =
        [
            .. families.SelectMany(family => seeds.SelectMany(seed =>
                QuickArmy.Dealt(game, seed, budget: 121, families: [family, family, family, family])
                    .Where(placed => !ById[placed.Kind].IsOf(family, game.Edition))
                    .Select(placed => $"{family} {seed}: {placed.Kind.Value}")
            )),
        ];

        // Assert
        Assert.Equal("", string.Join(", ", foreign.Distinct().Take(12)));
    }

    [Fact]
    public void Dealt_WhenASmallBoardDealsJanggi_LeadsItsArmyByItsGeneralThoughPalaceBound()
    {
        // Arrange - the user, 2026-12-04: "An exception should be made for the family-bots. Also, this general can
        // (theoretically) still use its special power to attack leaders in other palaces"
        QuickGame game = QuickGame.Small with
        {
            HasPalaces = true,
            HasPalacePieces = true,
            HasEdgePalaces = true,
            Edition = 16,
        };
        int[] seeds = [1765609209, .. Enumerable.Range(0, 12)];

        // Act
        ImmutableList<string> leaders =
        [
            .. seeds.SelectMany(seed => QuickArmy.Dealt(game, seed, budget: 121, families: [null, "Janggi", null, null])
                .Where(placed => placed.Owner == new SeatId(1) && ById[placed.Kind].Class == Leader)
                .Select(placed => placed.Kind.Value)
            ).Distinct(),
        ];

        // Assert
        Assert.Equal(["janggi-general"], leaders);
    }

    [Theory]
    [InlineData(GrandLegionsPieces.EvangelistOthellos, "Fairy", false)]
    [InlineData(GrandLegionsPieces.EvangelistOthellos - 1, "Fairy", true)]
    [InlineData(GrandLegionsPieces.EvangelistOthellos, "Othello", true)]
    [InlineData(GrandLegionsPieces.EvangelistOthellos - 1, "Othello", true)]
    public void OfFamily_ForTheEvangelist_IsOthellosAloneFromItsEditionAFairyPieceTooBefore(
        int edition,
        string family,
        bool isDealt
    )
    {
        // Arrange - the user, 2026-12-11: "I don't think the fairy bot 'purist' Oberon should include the Evangelist
        // as its leader", "inspired by Othello, not other Fairy Chess games"; a game dealt before still deals as then
        QuickGame game = QuickGame.Large with { Edition = edition };

        // Act
        ImmutableList<GrandPiece> pieces = QuickArmy.OfFamily(QuickArmy.Eligible(game), family, game.Edition);

        // Assert
        Assert.Equal(isDealt, pieces.Any(piece => piece.Id == GrandLegionsPieces.Evangelist));
    }

    [Theory]
    [InlineData(GrandLegionsPieces.WitnessAdded, "abbot|apostle|evangelist|missionary|prophet|witness")]
    [InlineData(GrandLegionsPieces.WitnessAdded - 1, "abbot|apostle|evangelist|missionary|prophet")]
    [InlineData(GrandLegionsPieces.ConvertersAdded, "abbot|apostle|evangelist|missionary|prophet")]
    [InlineData(GrandLegionsPieces.ConvertersAdded - 1, "evangelist")]
    public void OfFamily_ForOthello_IsTheEvangelistAndItsKinFromTheirEdition(int edition, string expected)
    {
        // Arrange - the user, 2026-12-17: the Evangelist's kin "will all be available to Desdemona for drafting"; a
        // game dealt before still deals as then
        QuickGame game = QuickGame.Large with { Edition = edition };

        // Act
        ImmutableList<GrandPiece> pieces = QuickArmy.OfFamily(QuickArmy.Eligible(game), "Othello", game.Edition);

        // Assert
        Assert.Equal(
            expected,
            string.Join('|', pieces.Select(piece => piece.Id.Value).Order(StringComparer.Ordinal))
        );
    }

    [Theory]
    [InlineData(GrandLegionsPieces.VariantsFairy, "Western", "western-pawn")]
    [InlineData(GrandLegionsPieces.VariantsFairy - 1, "Western", "berolina-pawn|courier|western-pawn")]
    [InlineData(GrandLegionsPieces.VariantsFairy, "Fairy", "berolina-pawn|courier|minister|courtier")]
    [InlineData(GrandLegionsPieces.VariantsFairy - 1, "Fairy", "minister|courtier")]
    public void Pick_ForAPurist_DealsInfantryOnlyOfItsOwnGameTheVariantsFairyFromTheirEdition(
        int edition,
        string family,
        string expected
    )
    {
        // Arrange - the user's report fe5753b8, 2026-12-12: Philidor, "the Western purist", dealt Berolina Pawns and
        // no Western Pawn at all: "The only infantry a western purist should have is the Pawn (Western)"; the large
        // game, at the budget dealing gives it; a game dealt before replays as then
        QuickGame played = QuickGame.Large with { Edition = edition };
        QuickGame game = played with { Budget = QuickArmy.BudgetOf(played) };

        // Act - 100 armies of the family, by seeds spread apart
        ImmutableHashSet<string> infantry =
        [
            .. Enumerable.Range(0, 100)
                .SelectMany(seed => QuickArmy.Pick(game, new Random((seed * 104_729) + 12_345), family))
                .Where(piece => piece.Class == PieceClass.Infantry)
                .Select(piece => piece.Id.Value),
        ];

        // Assert
        Assert.Equal([.. expected.Split('|')], infantry);
    }

    [Theory]
    [InlineData(GrandLegionsPieces.VariantsFairy, "Xiangqi", false)]
    [InlineData(GrandLegionsPieces.VariantsFairy - 1, "Xiangqi", true)]
    [InlineData(GrandLegionsPieces.VariantsFairy, "Fairy", true)]
    [InlineData(GrandLegionsPieces.VariantsFairy - 1, "Fairy", false)]
    public void OfFamily_ForTheManchuChariot_IsFairyFromItsEditionXiangqisBefore(
        int edition,
        string family,
        bool isDealt
    )
    {
        // Arrange - Manchu chess is a variant of Xiangqi, not Xiangqi (the user, 2026-12-12: purists "should only
        // have pieces from the EXACT game which inspire them")
        QuickGame game = QuickGame.Large with { Edition = edition };

        // Act
        ImmutableList<GrandPiece> pieces = QuickArmy.OfFamily(QuickArmy.Eligible(game), family, game.Edition);

        // Assert
        Assert.Equal(isDealt, pieces.Any(piece => piece.Id == GrandLegionsPieces.ManchuChariot));
    }

    [Theory]
    [InlineData("Makruk", "King (Western)|Noble (Makruk)|Courtier|Pawn (Makruk)|Rook (Western)|Knight (Western)", 18)]
    // a host of Men, not the two the minimum asks (the user's report of 2026-11-28: Palamedes dealt a King and two Men)
    [InlineData("Checkers", "King (Checkers)|Man (Checkers)", 18)]
    [InlineData("Othello", "Evangelist", 3)]
    public void Dealt_WhenASeatIsNamedAFamily_DealsItOnlyThatGamesPiecesButNotWhereArmiesAreAlike(
        string family,
        string expected,
        int count
    )
    {
        // Arrange - the large game; Black dealt the family's game's pieces only, those it plays under other names
        // too, none of a class it has none of (the user's word of 2026-11-20: "Western Chess doesn't have
        // artilary"); the others any; of the newest edition, as a game created now is
        QuickGame game = QuickGame.Large with { Edition = QuickArmy.PalacesAnywhereEdition };
        ImmutableList<string?> families = [family, null, null, null];

        // Act
        ImmutableList<Placement> dealt = QuickArmy.Dealt(game, 3, families: families);
        ImmutableList<Placement> alike = QuickArmy.Dealt(game, 3, areAlike: true, families: families);

        // Assert - Black's of the family only, of every kind it may have, as many as its budget buys; the others' of
        // other games too; armies alike as if no family were named
        ImmutableList<string> kinds =
            [.. QuickArmy.OfFamily(QuickArmy.Eligible(game), family, game.Edition).Select(piece => piece.Name)];
        ImmutableList<GrandPiece> black =
            [.. dealt.Where(placed => placed.Owner == new SeatId(0)).Select(placed => ById[placed.Kind])];
        Assert.Equal(
            (expected, true, count, true, true),
            (
                string.Join('|', kinds),
                black.All(piece => piece.IsOf(family)),
                black.Count,
                dealt.Where(placed => placed.Owner != new SeatId(0)).Any(placed => !ById[placed.Kind].IsOf(family)),
                alike.SequenceEqual(QuickArmy.Dealt(game, 3, areAlike: true))
            )
        );
    }

    [Theory]
    [InlineData(GrandLegionsPieces.DraughtsAdded - 1, "checkers-king,man")]
    [InlineData(GrandLegionsPieces.DraughtsAdded, "checkers-king,draughts-king,draughts-man,man")]
    public void OfFamily_WhenCheckers_HasEveryCheckersPieceOfTheEdition(int edition, string expected)
    {
        // Arrange - the user, 2026-12-23: "Palamedes, the checkers purist, can use any checker piece"
        QuickGame game = QuickGame.Large with { Edition = edition };

        // Act
        ImmutableList<GrandPiece> pieces = QuickArmy.OfFamily(QuickArmy.Eligible(game), "Checkers", edition);

        // Assert
        Assert.Equal(
            expected,
            string.Join(',', pieces.Select(piece => piece.Id.Value).Order(StringComparer.Ordinal))
        );
    }

    [Theory]
    [InlineData("Leader", "Leader:20")]
    [InlineData("Leader,Artillery", "Leader:1|Artillery:19")]
    [InlineData("Leader,Infantry,Cavalry", "Leader:1|Infantry:13|Cavalry:6")]
    public void TargetOf_WhenAnArmyHasPiecesOfSomeClassesOnly_SharesTheOthersAmongThemButTheLeaders(
        string present,
        string expected
    )
    {
        // Arrange - an army of 20 pieces: a leader, 10 infantry, 3 each of the rest
        ImmutableHashSet<PieceClass> classes = [.. present.Split(',').Select(Enum.Parse<PieceClass>)];

        // Act
        ImmutableDictionary<PieceClass, int> target = QuickArmy.TargetOf(QuickGame.Large, 20, classes);

        // Assert - leaders taking the rest only where there is nothing else
        Assert.Equal(
            expected,
            string.Join(
                '|',
                target.Where(each => each.Value > 0)
                    .OrderBy(each => each.Key)
                    .Select(each => $"{each.Key}:{each.Value}")
            )
        );
    }

    private static bool IsColourBoundLeader(ArmyPiece piece) =>
        GrandLegionsRules.Leaders.Contains(piece.Kind)
        && GrandLegionsPieces.ById[piece.Kind].Restrictions.Any(restriction => restriction.IsColourBinding);

    [Fact]
    public void Pick_WithPalacePiecesAndRoomForMany_GivesNoMoreThanThePalaceHasRoomFor()
    {
        // Arrange - a kingdom of a hundred squares, sixty of them infantry, the budget no bound
        QuickGame game = new(
            "crowded",
            "Crowded",
            26,
            10,
            10,
            1_000_000,
            ImmutableDictionary<PieceClass, int>.Empty.Add(Leader, 1).Add(Infantry, 60)
        )
        {
            HasPalacePieces = true,
        };

        // Act
        ImmutableList<int> held =
            [.. Seeds.Select(seed => QuickArmy.Pick(game, new(seed)).Count(piece => IsHeld(piece.Id)))];

        // Assert - a palace's nine squares, but its throne
        Assert.Equal(8, held.Max());
    }

    [Fact]
    public void Layout_WithPalacePiecesAndAPalacePartlyOutside_PutsThemInItsSquaresInTheKingdom()
    {
        // Arrange - the medium game's 4 × 2 kingdom, its palace about b2 or c2, its front row outside
        QuickGame game = QuickGame.Medium with { HasPalacePieces = true, HasEdgePalaces = true };
        QuickGame unpalaced = QuickGame.Medium with { HasPalacePieces = true };

        // Act
        ImmutableList<ImmutableList<ArmyPiece>> armies =
            [.. Seeds.Select(seed => QuickArmy.Layout(game, QuickArmy.Pick(game, new(seed)), new(seed)))];
        bool isEligibleWithout = QuickArmy.Eligible(unpalaced).Any(piece => piece.Id == JanggiGuard);

        // Assert - some army holds such a piece; each stands in its palace, in the kingdom
        Assert.False(isEligibleWithout);
        Assert.Contains(armies, army => army.Any(IsHeld));
        Assert.All(armies, army =>
        {
            ArmyPiece leader = army.Single(piece => GrandLegionsRules.Leaders.Contains(piece.Kind));
            ImmutableList<ArmySquare> centres = PalaceSquares.EdgeCentres(game.Kingdom, game.Width, game.Height);
            ImmutableList<ArmySquare> palace =
                PalaceSquares.Window(PalaceSquares.CentreAbout(centres, new ArmySquare(leader.Column, 0)));
            Assert.All(
                army.Where(IsHeld),
                held => Assert.True(palace.Contains(new ArmySquare(held.Column, held.Row)) && held.Row < 2)
            );
            Assert.Equal(army.Count, army.Select(piece => (piece.Column, piece.Row)).Distinct().Count());
        });
    }

    [Fact]
    public void Pick_WithPalacePiecesAndAPalacePartlyOutside_GivesNoMoreThanItsSquaresInTheKingdomHaveRoomFor()
    {
        // Arrange - a 4 × 2 kingdom, all infantry but the leader, the budget no bound
        QuickGame game = new(
            "edge",
            "Edge",
            8,
            4,
            2,
            1_000_000,
            ImmutableDictionary<PieceClass, int>.Empty.Add(Leader, 1).Add(Infantry, 7)
        )
        {
            HasPalacePieces = true,
            HasEdgePalaces = true,
        };

        // Act
        ImmutableList<int> held =
            [.. Seeds.Select(seed => QuickArmy.Pick(game, new(seed)).Count(piece => IsHeld(piece.Id)))];

        // Assert - six of the palace's squares in the kingdom, but its throne
        Assert.InRange(held.Max(), 1, 5);
    }

    [Fact]
    public void Pick_WhenTheBudgetIsTight_DrawsOnlyWhatLeavesEnoughForTheRestOfTheMinimum()
    {
        // Arrange - the cheapest leader and heavy cost 65 and 4 (the Lance): the budget allows nothing dearer
        QuickGame game = Tight(69);

        // Act
        ImmutableList<ImmutableList<GrandPiece>> armies = [.. Seeds.Select(seed => QuickArmy.Pick(game, new(seed)))];

        // Assert
        Assert.All(armies, army => Assert.Equal([Lance, SilverGeneral], army.Select(piece => piece.Id).OrderBy(Name)));
    }

    [Fact]
    public void Pick_ForAQuickGame_NeverDrawsAnInfantryPieceMoreOftenThanACheaperOne()
    {
        // Arrange - the infantry every medium army can afford, dearest first (8, 6, 5), down to the spread's peak:
        // none favoured for being next cheaper; below it, the cheapest of the class (4), dealt rarer by design
        ImmutableList<PieceKindId> cheap = [WesternPawn, Noble, Minister];

        // Act
        ImmutableDictionary<PieceKindId, int> counts = Enumerable.Range(0, 400)
            .SelectMany(seed => QuickArmy.Pick(QuickGame.Medium, new(seed)))
            .Select(piece => piece.Id)
            .Where(cheap.Contains)
            .GroupBy(kind => kind)
            .ToImmutableDictionary(kind => kind.Key, kind => kind.Count());

        // Assert - drawn by chance, so a few draws either way are noise: favoured means a twentieth more
        ImmutableList<int> ordered = [.. cheap.Select(kind => counts.GetValueOrDefault(kind))];
        Assert.True(ordered.Min() > 0);
        Assert.All(ordered.Zip(ordered.Skip(1)), pair => Assert.True(pair.First <= pair.Second * 1.05));
    }

    [Fact]
    public void Pick_WhenEvenTheCheapestPiecesCostMoreThanTheBudget_KeepsTheCheapest()
    {
        // Arrange
        QuickGame game = Tight(10);

        // Act
        ImmutableList<GrandPiece> army = QuickArmy.Pick(game, new(3));

        // Assert
        Assert.Equal([Lance, SilverGeneral], army.Select(piece => piece.Id).OrderBy(Name));
    }

    [Fact]
    public void Pick_WhenTheKingdomHasRoomAndBudgetIsLeft_AddsPiecesUntilItIsFullButNoLeader()
    {
        // Arrange - a leader and one infantry required, 400 to spend, room for three
        QuickGame game = Roomy;

        // Act
        ImmutableList<GrandPiece> army = QuickArmy.Pick(game, new(5));

        // Assert
        Assert.Equal(3, army.Count);
        _ = Assert.Single(army, piece => piece.Class == Leader);
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void Layout_ForEachQuickGame_PutsInfantryInFrontOfTheRestAndTheLeaderInTheBackRank(string id)
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id);
        ImmutableList<GrandPiece> army = QuickArmy.Pick(game, new(11));

        // Act
        ImmutableList<ArmyPiece> laid = QuickArmy.Layout(game, army, new(11));

        // Assert
        Assert.Equal(army.Count, laid.Select(piece => (piece.Column, piece.Row)).Distinct().Count());
        Assert.All(laid, piece => Assert.InRange(piece.Column, 0, game.KingdomWidth - 1));
        Assert.All(laid, piece => Assert.InRange(piece.Row, 0, game.KingdomDepth - 1));
        Assert.True(
            laid.Where(piece => ById[piece.Kind].Class == Infantry).Min(piece => piece.Row)
                >= laid.Where(piece => ById[piece.Kind].Class != Infantry).Max(piece => piece.Row)
        );
        Assert.Equal(0, laid.Single(piece => GrandLegionsRules.Leaders.Contains(piece.Kind)).Row);
    }

    [Fact]
    public void Layout_WhenManyPiecesAreKeptToOneColour_SpreadsThemOverBothColoursEvenly()
    {
        // Arrange - eight pieces kept to one colour of square, five behind and three among the infantry
        QuickGame game = QuickGame.Large;
        ImmutableList<GrandPiece> army =
        [
            .. new[]
            {
                GrandLegionsPieces.WesternKing, GrandLegionsPieces.Bishop, GrandLegionsPieces.Bishop,
                GrandLegionsPieces.Camel, GrandLegionsPieces.Alfil, GrandLegionsPieces.WarEngine,
                GrandLegionsPieces.Rook, GrandLegionsPieces.Knight, GrandLegionsPieces.Queen,
                GrandLegionsPieces.Zebra, GrandLegionsPieces.Giraffe, GrandLegionsPieces.Chancellor,
                GrandLegionsPieces.Courtier, GrandLegionsPieces.Courtier, GrandLegionsPieces.Courtier,
                GrandLegionsPieces.WesternPawn, GrandLegionsPieces.WesternPawn, GrandLegionsPieces.Minister,
            }.Select(kind => ById[kind]),
        ];

        // Act
        ImmutableList<int> darkLessLight =
        [
            .. Seeds.Select(seed => QuickArmy.Layout(game, army, new(seed)))
                .Select(laid => laid.Where(piece => ById[piece.Kind].Restrictions.Any(rule => rule.IsColourBinding)))
                .Select(bound => bound.Sum(piece => int.IsEvenInteger(piece.Column + piece.Row) ? 1 : -1)),
        ];

        // Assert
        Assert.All(darkLessLight, difference => Assert.InRange(difference, -1, 1));
    }

    [Fact]
    public void Layout_WhenNoPieceOfItsPartCanMakeWay_LeavesAPieceKeptToOneColourWhereItIs()
    {
        // Arrange - the small board with kingdoms 3 × 3: the leader in its corner, a dark square; a Bishop and a Knight
        // beside it, on a light square and a dark one; the Courtier, alone among the infantry, on a dark square at the
        // front
        QuickGame game = QuickGame.Small with { KingdomDepth = 3 };
        ImmutableList<GrandPiece> army =
        [
            ById[GrandLegionsPieces.WesternKing],
            ById[GrandLegionsPieces.Bishop],
            ById[GrandLegionsPieces.Knight],
            ById[GrandLegionsPieces.Courtier],
        ];

        // Act
        ImmutableList<ArmyPiece> courtiers =
        [
            .. Seeds.Select(seed => QuickArmy.Layout(game, army, new(seed)))
                .Select(laid => laid.Single(piece => piece.Kind == GrandLegionsPieces.Courtier)),
        ];

        // Assert
        Assert.All(courtiers, courtier => Assert.Equal((2, 2), (courtier.Column, courtier.Row)));
    }

    [Fact]
    public void Layout_WhereTheKingdomsTouch_PutsTheLeaderInTheOuterCorner()
    {
        // Arrange - kingdoms 3 × 3 on the small board touch: 3 + 3 cells fill its side of 6 (the small game's own,
        // 3 × 2 since 2026-11-26, touch no longer)
        QuickGame game = QuickGame.Small with { KingdomDepth = 3 };

        // Act
        ImmutableList<ArmyPiece> leaders = [.. Seeds.Select(seed => LeaderOf(game, seed))];

        // Assert
        Assert.All(leaders, leader => Assert.Equal((0, 0), (leader.Column, leader.Row)));
    }

    [Fact]
    public void Layout_WhereNeutralGroundLiesBetweenTheKingdoms_PutsTheLeaderAnywhereInTheBackRank()
    {
        // Arrange
        QuickGame game = QuickGame.Large;

        // Act
        ImmutableHashSet<int> columns = [.. Seeds.Select(seed => LeaderOf(game, seed).Column)];

        // Assert
        Assert.True(columns.Count > 1);
    }

    [Fact]
    public void Dealt_BySeed_DealsEachSeatItsOwnArmyTheSameEachTime()
    {
        // Arrange
        QuickGame game = QuickGame.Medium;

        // Act
        ImmutableList<Placement> dealt = QuickArmy.Dealt(game, 21);

        // Assert
        Assert.Equal(dealt, QuickArmy.Dealt(game, 21));
        Assert.NotEqual(dealt, QuickArmy.Dealt(game, 22));
        Assert.Equal(Pinwheel.SeatCount, dealt.Select(placed => placed.Owner).Distinct().Count());
        Assert.All(
            dealt.GroupBy(placed => placed.Owner),
            army => _ = Assert.Single(army, placed => GrandLegionsRules.Leaders.Contains(placed.Kind))
        );
        Assert.Contains(
            Seeds,
            seed => ArmyOf(QuickArmy.Dealt(game, seed), 0) != ArmyOf(QuickArmy.Dealt(game, seed), 1)
        );
    }

    [Fact]
    public void Dealt_WhenTheArmiesAreAlike_DealsEverySeatTheFirstSeatsArmy()
    {
        // Arrange
        QuickGame game = QuickGame.Large;

        // Act
        ImmutableList<Placement> dealt = QuickArmy.Dealt(game, 21, areAlike: true);

        // Assert
        string first = ArmyOf(QuickArmy.Dealt(game, 21), 0);
        Assert.Equal(
            Enumerable.Repeat(first, Pinwheel.SeatCount),
            Enumerable.Range(0, Pinwheel.SeatCount).Select(seat => ArmyOf(dealt, seat))
        );
    }

    /// <summary>A kingdom of 3 × 1: a leader and one infantry required, 400 to spend.</summary>
    private static QuickGame Roomy =>
        new(
            "roomy",
            "Roomy",
            6,
            3,
            1,
            400,
            ImmutableDictionary<PieceClass, int>.Empty.Add(Leader, 1).Add(Infantry, 1)
        );

    private static bool IsHeld(PieceKindId kind) =>
        PalaceConfinement.Confined.Contains(kind) && !GrandLegionsRules.Leaders.Contains(kind);

    private static bool IsHeld(ArmyPiece piece) => IsHeld(piece.Kind);

    private static string Name(PieceKindId kind) => kind.Value;

    /// <summary>A game on 8 × 8, where a leader and a heavy cost what the sheet says, on a tight budget.</summary>
    private static QuickGame Tight(int budget) =>
        new(
            "tight",
            "Tight",
            8,
            3,
            3,
            budget,
            ImmutableDictionary<PieceClass, int>.Empty.Add(Leader, 1).Add(Heavy, 1)
        );

    private static ArmyPiece LeaderOf(QuickGame game, int seed) =>
        QuickArmy.Layout(game, QuickArmy.Pick(game, new(seed)), new(seed))
            .Single(piece => GrandLegionsRules.Leaders.Contains(piece.Kind));

    private static string ArmyOf(ImmutableList<Placement> dealt, int seat) =>
        string.Join(
            ",",
            dealt
                .Where(placed => placed.Owner == new SeatId(seat))
                .Select(placed => placed.Kind.Value)
                .Order(StringComparer.Ordinal)
        );
}
