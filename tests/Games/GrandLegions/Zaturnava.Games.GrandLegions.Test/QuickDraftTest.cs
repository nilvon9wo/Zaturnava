using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.GrandLegionsPieces;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.PieceClass;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

public sealed class QuickDraftTest
{
    private static readonly ImmutableList<int> Seeds = [.. Enumerable.Range(0, 20)];

    [Theory]
    [InlineData("xiangqi-elephant", LiftKind.Area, 3)]
    [InlineData("xiangqi-soldier", LiftKind.Area, 3)]
    [InlineData("xiangqi-general", LiftKind.Area, 5)]
    [InlineData("janggi-guard", LiftKind.Area, 5)]
    [InlineData("janggi-soldier", LiftKind.Area, 3)]
    [InlineData("xiangqi-horse", LiftKind.Movement, 2)]
    [InlineData("grasshopper", LiftKind.Movement, 9)]
    [InlineData("rook", LiftKind.Area, null)]
    [InlineData("rook", LiftKind.Movement, null)]
    public void Of_ForEachRestriction_PricesItsLiftAsTheCatalogueDoes(
        string kind,
        LiftKind restriction,
        int? expected
    )
    {
        // Arrange
        Drafting drafting = QuickDraft.Of(QuickGame.Medium);

        // Act
        int? price = drafting.LiftPrice(new PieceKindId(kind), restriction);

        // Assert
        Assert.Equal(expected, price);
    }

    [Fact]
    public void Of_ForTheSmallGame_GivesItsBudgetAndEverySquareOfItsKingdom()
    {
        // Arrange
        QuickGame game = QuickGame.Small;

        // Act
        Drafting drafting = QuickDraft.Of(game);

        // Assert - a palace's pieces offered apart, for the game's palaces
        Assert.Equal(
            (110, 6, true),
            (drafting.Budget, drafting.Kingdom.Count, drafting.PalaceBound.SetEquals(PalaceConfinement.Confined))
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Of_OnEachTerrain_OffersAPieceARiverOnlyHindersRiverOrNot(int terrain)
    {
        // Arrange - the Xiangqi Elephant may not cross a river, but is not held to one (the user, 2026-11-28: "Every
        // piece should be eligible")
        Drafting drafting = QuickDraft.Of(QuickGame.Medium);

        // Act
        ImmutableHashSet<PieceKindId> offered = drafting.Offered(terrain);

        // Assert
        Assert.Equal((true, true), (offered.Contains(XiangqiElephant), offered.Contains(Rook)));
    }

    [Fact]
    public void Filled_FromNothing_DealsAWholeArmyItsLeadersSquareItsThrone()
    {
        // Arrange
        QuickGame game = QuickGame.Small;

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Seeds.Select(seed => QuickDraft.Filled(game, new ArmyFill(0, game.Budget, [], null, new(seed)))),
        ];

        // Assert
        Assert.All(
            filled,
            army => Assert.Equal(
                Leader,
                ById[
                    army.Added.Single(piece => piece.Column == army.Throne.Column && piece.Row == army.Throne.Row).Kind
                ].Class
            )
        );
    }

    [Fact]
    public void Filled_FromNothingWithItsPalacePlaced_SetsTheThroneAndPutsThePiecesAPalaceHoldsInThatPalace()
    {
        // Arrange - the large game; a palace placed about e2, nothing else drafted (the user's report of 2026-11-19)
        QuickGame game = QuickGame.Large;
        ImmutableList<ArmySquare> palace = PalaceSquares.Window(new ArmySquare(4, 1));

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Seeds.Select(seed => QuickDraft.Filled(
                game,
                new ArmyFill(0, game.Budget, [], null, new(seed))
                {
                    Palace = palace,
                    HasPalacePieces = true,
                }
            )),
        ];

        // Assert - its throne in the palace, under its leader; each piece a palace holds in it
        ImmutableList<ArmyPiece> held = [.. filled.SelectMany(army => army.Added).Where(IsHeld)];
        Assert.NotEmpty(held);
        Assert.All(held, piece => Assert.Contains(new ArmySquare(piece.Column, piece.Row), palace));
        Assert.All(
            filled,
            army =>
            {
                Assert.Contains(army.Throne, palace);
                Assert.Equal(
                    Leader,
                    ById[army.Added.Single(piece => new ArmySquare(piece.Column, piece.Row) == army.Throne).Kind].Class
                );
                Assert.Equal(
                    army.Added.Count,
                    army.Added.Select(piece => (piece.Column, piece.Row)).Distinct().Count()
                );
            }
        );
    }

    [Fact]
    public void Filled_WhenTheArmyHasAThroneButNoLeader_PutsALeaderOnItAndSpendsNoMoreThanIsLeft()
    {
        // Arrange - a throne on b1, nothing bought yet, the whole budget left
        QuickGame game = QuickGame.Small;
        ArmySquare throne = new(1, 0);
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On();

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Seeds.Select(seed => QuickDraft.Filled(game, new ArmyFill(0, game.Budget, [], throne, new(seed)))),
        ];

        // Assert
        Assert.All(
            filled,
            army =>
            {
                Assert.Equal(throne, army.Throne);
                Assert.Contains(
                    army.Added,
                    piece => ById[piece.Kind].Class == Leader && piece is { Row: 0, Column: 1 }
                );
                Assert.InRange(army.Added.Sum(piece => prices[piece.Kind]), 0, game.Budget);
                Assert.Equal(
                    army.Added.Count,
                    army.Added.Select(piece => (piece.Column, piece.Row)).Distinct().Count()
                );
            }
        );
    }

    [Fact]
    public void Filled_WhenTheArmyHasALeader_AddsNoOtherAndPutsInfantryInFrontOfTheRest()
    {
        // Arrange - a King on its throne, a1
        QuickGame game = QuickGame.Small;
        ArmyFill fill = new(0, 60, [new ArmyPiece(WesternKing, 0, 0)], new ArmySquare(0, 0), new(3));

        // Act
        ArmyFilled filled = QuickDraft.Filled(game, fill);

        // Assert
        Assert.DoesNotContain(filled.Added, piece => ById[piece.Kind].Class == Leader);
        Assert.All(
            filled.Added.Where(piece => ById[piece.Kind].Class == Infantry),
            infantry => Assert.True(
                filled.Added.Where(piece => ById[piece.Kind].Class != Infantry).All(other => other.Row <= infantry.Row)
            )
        );
    }

    [Fact]
    public void Filled_WithPalacePieces_PutsThoseItAddsOnFreeSquaresOfThePalaceButTheThrone()
    {
        // Arrange - the large game; a palace about b2, its throne b1, a Rook bought on a1
        QuickGame game = QuickGame.Large;
        ImmutableList<ArmySquare> palace = PalaceSquares.Window(new ArmySquare(1, 1));
        ArmySquare throne = new(1, 0);

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Seeds.Select(seed => QuickDraft.Filled(
                game,
                new ArmyFill(0, game.Budget, [new ArmyPiece(Rook, 0, 0)], throne, new(seed))
                {
                    Palace = palace,
                    HasPalacePieces = true,
                }
            )),
        ];

        // Assert
        ImmutableList<ArmyPiece> held = [.. filled.SelectMany(army => army.Added).Where(IsHeld)];
        Assert.NotEmpty(held);
        Assert.All(
            held,
            piece => Assert.Contains(
                new ArmySquare(piece.Column, piece.Row),
                palace.Remove(throne).Remove(new ArmySquare(0, 0))
            )
        );
    }

    [Fact]
    public void Filled_WithPalacePiecesWhenThePalaceIsFull_AddsNoneButOthers()
    {
        // Arrange - the large game; a palace about b2, every square of it bought, a King on its throne b1
        QuickGame game = QuickGame.Large;
        ImmutableList<ArmySquare> palace = PalaceSquares.Window(new ArmySquare(1, 1));
        ImmutableList<ArmyPiece> army =
        [
            .. palace.Select(square => new ArmyPiece(
                square == new ArmySquare(1, 0) ? WesternKing : Courtier,
                square.Column,
                square.Row
            )),
        ];

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Seeds.Select(seed => QuickDraft.Filled(
                game,
                new ArmyFill(0, game.Budget, army, new ArmySquare(1, 0), new(seed))
                {
                    Palace = palace,
                    HasPalacePieces = true,
                }
            )),
        ];

        // Assert
        Assert.All(filled, each => Assert.NotEmpty(each.Added));
        Assert.DoesNotContain(filled.SelectMany(each => each.Added), IsHeld);
    }

    [Fact]
    public void Filled_WithAThrone_FillsFourFifthsOfTheKingdomInTheCompositionAimedAt()
    {
        // Arrange - the small game; a throne on b1, nothing bought yet, the whole budget left (playtest 2026-11-15, E1)
        QuickGame game = QuickGame.Small;
        int budget = QuickArmy.BudgetOf(game);
        ArmySquare throne = new(1, 0);
        ImmutableDictionary<PieceClass, int> target = QuickArmy.TargetOf(QuickArmy.AimOf(game));

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Seeds.Select(seed => QuickDraft.Filled(
                game,
                new ArmyFill(0, budget, [], throne, new(seed))
            )),
        ];

        // Assert
        Assert.All(
            filled,
            army =>
            {
                Assert.Contains(
                    army.Added,
                    piece => ById[piece.Kind].Class == Leader && piece is { Row: 0, Column: 1 }
                );
                Assert.All(
                    target,
                    aim => Assert.True(army.Added.Count(piece => ById[piece.Kind].Class == aim.Key) >= aim.Value)
                );
            }
        );
    }

    [Fact]
    public void Filled_WhenAPieceStandsOnTheThrone_PutsALeaderElsewhere()
    {
        // Arrange - a custom game of kingdoms 8 × 4, wanting two leaders; a King on b2, a Rook on its throne b1
        QuickGame game = QuickGame.CustomOf(new BoardSize(20, 20, 8, 4))!;
        ArmyFill fill = new(
            0,
            QuickArmy.BudgetOf(game),
            [new ArmyPiece(WesternKing, 1, 1), new ArmyPiece(Rook, 1, 0)],
            new ArmySquare(1, 0),
            new(5)
        );

        // Act
        ArmyFilled filled = QuickDraft.Filled(game, fill);

        // Assert
        Assert.Contains(filled.Added, piece => ById[piece.Kind].Class == Leader);
        Assert.DoesNotContain(filled.Added, piece => piece is { Row: 0, Column: 1 });
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    public void Filled_FromAThrone_PutsALeaderOnItAndSpendsAllButAFewPoints(int column, int row)
    {
        // Arrange - the small game as the report's (#435), its throne on the back rank, or the front, where infantry
        // went once, leaving no square for a leader; then a quarter of the budget and more went unspent
        QuickGame game = QuickGame.Small with
        {
            HasPalacePieces = true,
            HasEdgePalaces = true,
        };
        ArmySquare throne = new(column, row);
        int budget = QuickArmy.BudgetOf(game);

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Seeds.Select(seed => QuickDraft.Filled(
                game,
                new ArmyFill(0, budget, [], throne, new(seed))
                {
                    HasPalacePieces = true,
                    HasEdgePalaces = true,
                }
            )),
        ];

        // Assert
        Assert.All(
            filled,
            army =>
            {
                Assert.Contains(army.Added, piece => IsLeaderOn(piece, throne));
                Assert.Equal(game.Cells, army.Added.Count);
                // a few: what no step to a dearer core piece fits, left for lifts (the designer, 2026-12-03: 80% core)
                Assert.InRange(
                    budget - army.Added.Sum(piece => BoardPrices.On()[piece.Kind]),
                    0,
                    QuickArmy.FewLeft
                );
            }
        );
    }

    [Fact]
    public void Filled_FromNothingOnTwiceTheBudget_SpendsAllButAFewPointsTwoPiecesAtATimeIfNeedBe()
    {
        // Arrange - the small game on twice its budget: once the kingdom is full and no one piece can rise by what is
        // left, two are swapped at once (the user, 2026-12-04: "STRIVE TO EXHAUST THE ENTIRE BUDGET")
        QuickGame game = QuickGame.Small;
        int budget = QuickArmy.BudgetOf(game) * 2;

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Seeds.Select(seed => QuickDraft.Filled(game, new ArmyFill(0, budget, [], game.Kingdom[0], new(seed)))),
        ];

        // Assert
        Assert.All(
            filled,
            army => Assert.InRange(
                budget - army.Added.Sum(piece => BoardPrices.On()[piece.Kind]),
                0,
                QuickArmy.FewLeft
            )
        );
    }

    [Fact]
    public void Filled_FromNothingOnHalfTheBudget_StillGivesTheLargeGameItsLeastOfEachClass()
    {
        // Arrange - the large game on half its budget: a class whose group drawn has nothing the share pays for takes
        // its cheapest that what is left pays for, or one of the other group, or, while the army has fewer than the
        // game's least of it, its cheapest whatever it costs
        QuickGame game = QuickGame.Large;
        int budget = QuickArmy.BudgetOf(game) / 2;

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Enumerable.Range(0, 30)
                .Select(seed => QuickDraft.Filled(game, new ArmyFill(0, budget, [], game.Kingdom[0], new(seed)))),
        ];

        // Assert
        Assert.All(
            filled,
            army => Assert.All(
                game.Minimums,
                least => Assert.True(
                    army.Added.Count(piece => ById[piece.Kind].Class == least.Key) >= least.Value,
                    $"{least.Key} below {least.Value}"
                )
            )
        );
    }

    [Fact]
    public void Filled_FromNothingWithPalacesOnTwiceTheBudget_FillsTheKingdomLeavingTheLiftsTheirShare()
    {
        // Arrange - the large game with palaces on twice its budget: once no piece can rise but by what the lifts
        // would take, the rest is left to them
        QuickGame game = QuickGame.Large with { HasPalacePieces = true, HasEdgePalaces = true };
        int budget = QuickArmy.BudgetOf(game) * 2;

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Enumerable.Range(0, 30).Select(seed => QuickDraft.Filled(
                game,
                new ArmyFill(0, budget, [], game.Kingdom[0], new(seed))
                {
                    HasPalacePieces = true,
                    HasEdgePalaces = true,
                }
            )),
        ];

        // Assert
        Assert.All(
            filled,
            army => Assert.Equal(
                (game.Cells, true),
                (army.Added.Count, army.Added.Sum(piece => BoardPrices.On()[piece.Kind]) <= budget)
            )
        );
    }

    [Fact]
    public void Filled_WhenItsThroneHoldsAnotherPieceAndEveryOtherClassHasItsShare_StillFillsTheSquareFree()
    {
        // Arrange - Morpheus's army in the report (#435): a Courtier on its throne, so no leader may join it, its
        // infantry, heavies and cavalry all it aims at, one square free and 75 points left, which it kept
        ArmyFill fill = new(
            0,
            75,
            [
                new ArmyPiece(Courtier, 1, 1),
                new ArmyPiece(Queen, 0, 1),
                new ArmyPiece(Knightrider, 0, 0),
                new ArmyPiece(Courier, 2, 1),
                new ArmyPiece(Courier, 2, 0),
            ],
            new ArmySquare(1, 1),
            new(7)
        );

        // Act
        ArmyFilled filled = QuickDraft.Filled(QuickGame.Small, fill);

        // Assert
        ArmyPiece added = Assert.Single(filled.Added);
        Assert.Equal((1, 0), (added.Column, added.Row));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Filled_WhenEveryClassHasItsShareOfAFullKingdomAndTheThroneHoldsAnother_FillsTheSquareFreeWithAnyClass(
        bool isRich
    )
    {
        // Arrange - as Morpheus's army (#435) on a kingdom of 15: an infantry piece on the throne, so no leader may
        // join, and every other class all it aims at for the kingdom full, one square left free; what an infantry
        // piece costs left, no more to raise it with, or 500, which had raised the piece added into a leader off the
        // throne
        QuickGame game = QuickGame.CustomOf(new BoardSize(14, 14, 5, 3))!;
        ImmutableDictionary<PieceClass, int> full = QuickArmy.TargetOf(game.Cells);
        Assert.All(
            QuickArmy.TargetOf(QuickArmy.AimOf(game)),
            each => Assert.True(each.Value <= full[each.Key], $"{each.Key} aims past the kingdom full's")
        );
        ImmutableList<GrandPiece> dealable = QuickArmy.Dealable(game);
        ImmutableList<PieceKindId> kinds =
        [
            .. new[] { Infantry, Heavy, Cavalry, Artillery }.SelectMany(pieceClass => Enumerable.Repeat(
                dealable.First(piece => piece.Class == pieceClass && !PalaceConfinement.Confined.Contains(piece.Id)).Id,
                full[pieceClass]
            )),
        ];
        ImmutableList<ArmySquare> kingdom = game.Kingdom;
        ArmySquare throne = kingdom[0];
        ArmyFill fill = new(
            0,
            isRich ? 500 : ById[kinds[0]].Value,
            [.. kinds.Select((kind, at) => new ArmyPiece(kind, kingdom[at].Column, kingdom[at].Row))],
            throne,
            new(7)
        );

        // Act
        ArmyFilled filled = QuickDraft.Filled(game, fill);

        // Assert
        ArmyPiece added = Assert.Single(filled.Added);
        Assert.Equal(kingdom[^1], new ArmySquare(added.Column, added.Row));
        Assert.NotEqual(Leader, ById[added.Kind].Class);
    }

    [Fact]
    public void Filled_AfterADraft_KeepsWhatWasDraftedAndBalancesTheRestAroundIt()
    {
        // Arrange - the designer (2026-12-03): dealing what a drafting player leaves weighs what was drafted, striving
        // for comparable balances, but "whatever the player chose already is gospel"; here a King and all the heavies
        // the small army aims at, Rooks
        QuickGame game = QuickGame.Small;
        ArmySquare throne = game.Kingdom[1];
        int heavies = QuickArmy.TargetOf(QuickArmy.AimOf(game))[Heavy];
        ImmutableList<ArmyPiece> drafted =
        [
            new(WesternKing, throne.Column, throne.Row),
            .. game.Kingdom
                .Where(square => square != throne)
                .Take(heavies)
                .Select(square => new ArmyPiece(Rook, square.Column, square.Row)),
        ];
        int left = QuickArmy.BudgetOf(game) - drafted.Sum(piece => ById[piece.Kind].Value);
        int most = QuickArmy.TargetOf(game.Cells)[Heavy] - heavies;

        // Act
        ImmutableList<ArmyFilled> filled =
        [
            .. Seeds.Select(seed => QuickDraft.Filled(
                game,
                new ArmyFill(0, left, drafted, throne, new(seed))
            )),
        ];

        // Assert
        Assert.All(
            filled,
            army =>
            {
                Assert.DoesNotContain(
                    army.Added,
                    piece => drafted.Any(kept => (kept.Column, kept.Row) == (piece.Column, piece.Row))
                );
                Assert.DoesNotContain(army.Added, piece => ById[piece.Kind].Class == Leader);
                Assert.InRange(army.Added.Count(piece => ById[piece.Kind].Class == Heavy), 0, Math.Max(0, most));
                Assert.Equal(game.Cells, drafted.Count + army.Added.Count);
            }
        );
    }

    [Fact]
    public void Filled_WhenNothingIsLeftToSpend_AddsNothingPastTheGamesLeastOfEachClass()
    {
        // Arrange - a King, nothing left; the small game asks at least a heavy, a cavalry and three infantry, which an
        // army dealt on too small a budget may be given whatever they cost, but nothing past them
        ArmyFill fill = new(0, 0, [new ArmyPiece(WesternKing, 0, 0)], new ArmySquare(0, 0), new(3));

        // Act
        ArmyFilled filled = QuickDraft.Filled(QuickGame.Small, fill);

        // Assert
        Assert.All(
            filled.Added.GroupBy(piece => GrandLegionsPieces.ById[piece.Kind].Class),
            ofClass => Assert.InRange(ofClass.Count(), 1, QuickGame.Small.Minimums.GetValueOrDefault(ofClass.Key))
        );
    }

    [Fact]
    public void Drafted_ForAQuickGame_LetsItsPlayersDraftAndStartsOnceEachArmyIsFilled()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        GameState drafted = rules.Drafted(rules.Deal(rules.CreateInitialState(), 5), 5);

        // Act
        GameState started = Enumerable.Range(0, 4).Aggregate(
            drafted,
            (state, _) => rules.Apply(state, rules.LegalActions(state).OfType<Engine.Actions.FillArmyAction>().Single())
                .State
        );

        // Assert
        Assert.Equal(
            (true, true, null as ArmyDraft, 4, 4),
            (
                rules.IsDraftable,
                rules.MayPromoteAtSide,
                started.Draft,
                started.Thrones!.Count,
                started.Position.Occupants.Values.Count(piece => rules.IsLeader(piece.Kind))
            )
        );
    }

    private static bool IsHeld(ArmyPiece piece) =>
        PalaceConfinement.Confined.Contains(piece.Kind) && ById[piece.Kind].Class != Leader;

    private static bool IsLeaderOn(ArmyPiece piece, ArmySquare square) =>
        ById[piece.Kind].Class == Leader && piece.Column == square.Column && piece.Row == square.Row;
}
