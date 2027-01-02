using System.Collections.Immutable;
using System.Globalization;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

public sealed class GrandLegionsRulesTest
{
    /// <summary>The roll-off: the first seat throws a six, the others ones.</summary>
    private static readonly ImmutableList<int> OpeningSix = [6, 1, 1, 1];

    [Fact]
    public void Families_WhenOfEachQuickGame_AreThoseItsDrawnGuidesTell()
    {
        // Arrange - the games every piece comes from, and the families it belongs to beyond, as its guide tells them,
        // drawn: as the family bots found them, until drawing every piece of every ruleset took each server seconds
        // (the server tests timed out, 2026-12-24)
        ImmutableList<ImmutableList<string>> drawn =
        [
            .. GrandLegionsRules.Quick.Select(rules => Sorted(
                rules.Kinds.Select(rules.GuideOf)
                    .SelectMany(guide => guide.AlsoIn.Concat(guide.Themes).Prepend(guide.Origin))
                    .OfType<string>()
            )),
        ];

        // Act
        ImmutableList<ImmutableList<string>> told =
        [
            .. GrandLegionsRules.Quick.Select(rules => Sorted(rules.Families)),
        ];

        // Assert
        Assert.Equal(drawn, told);
    }

    private static ImmutableList<string> Sorted(IEnumerable<string> families) =>
        [.. families.Distinct().Order(StringComparer.Ordinal)];

    [Fact]
    public void Quick_WhenRead_IsASmallAMediumALargeAndACustomGame()
    {
        // Arrange - nothing beyond the rules

        // Act
        ImmutableList<(string Id, string Name, string Game, string GameName, string? Size, int Cells)> games =
        [
            .. GrandLegionsRules.Quick.Select(rules =>
                (rules.Id, rules.Name, rules.GameId, rules.GameName, rules.Size, rules.Topology.Cells.Count)
            ),
        ];

        // Assert
        Assert.Equal(
            [
                ("grand-legions-small", "Grand Legions (small)", "grand-legions", "Grand Legions", "small", 36),
                ("grand-legions-medium", "Grand Legions (medium)", "grand-legions", "Grand Legions", "medium", 64),
                ("grand-legions-large", "Grand Legions (large)", "grand-legions", "Grand Legions", "large", 144),
                ("grand-legions-custom", "Grand Legions (custom)", "grand-legions", "Grand Legions", "custom", 100),
            ],
            games
        );
    }

    [Fact]
    public void Sized_WhenACustomGamesCreatorSetsItsBoard_PlaysItThereUnderTheSameIdAndElseNowhere()
    {
        // Arrange
        Chaturaji2027Rules custom = GrandLegionsRules.RulesOf(QuickGame.Custom);
        BoardSize board = new(12, 10, 4, 4);

        // Act
        IRulesApplying sized = custom.Sized(board)!;

        // Assert
        Assert.Equal(
            (
                new BoardSize(10, 10, 4, 3),
                "grand-legions-custom",
                "Grand Legions (12 × 10, kingdoms 4 × 4)",
                120,
                (int?)195, // the purists' budget for 16 squares (2026-12-18), the mixed army's 164
                (BoardSize?)board,
                true
            ),
            (
                custom.SizableBoard!,
                sized.Id,
                sized.Name,
                sized.Topology.Cells.Count,
                sized.DraftBudget,
                sized.SizableBoard,
                ReferenceEquals(sized, custom.Sized(board))
            )
        );
        Assert.Equal(
            (true, true, true, (BoardSize?)new BoardSize(8, 8, 4, 2)),
            (
                custom.Sized(new BoardSize(5, 5, 3, 3)) is null,
                GrandLegionsRules.RulesOf(QuickGame.Medium).Sized(board) is null,
                GrandLegionsRules.RulesOf(QuickGame.Medium).SizableBoard is null,
                GrandLegionsRules.RulesOf(QuickGame.Medium).Board
            )
        );
    }

    [Fact]
    public void CustomOf_WhenTheKingdomsAreSet_AsksForAnArmyAndABudgetToFillThem()
    {
        // Arrange - kingdoms of 12 cells, 4 wide
        BoardSize board = new(10, 10, 4, 3);

        // Act
        QuickGame game = QuickGame.CustomOf(board)!;

        // Assert
        Assert.Equal(
            (144, "Artillery 1, Cavalry 1, Heavy 2, Infantry 4, Leader 1"),
            (
                game.Budget,
                string.Join(
                    ", ",
                    game.Minimums.OrderBy(minimum => minimum.Key.ToString(), StringComparer.Ordinal)
                        .Select(minimum => $"{minimum.Key} {minimum.Value}")
                )
            )
        );
    }

    [Fact]
    public void CustomOf_WhenTheBoardIsNotSquare_DealsEachArmyIntoItsOwnKingdom()
    {
        // Arrange - a board 12 across and 9 up, kingdoms 4 x 3, with neutral ground between them
        QuickGame game = QuickGame.CustomOf(new BoardSize(12, 9, 4, 3))!;

        // Act
        ImmutableList<Placement> dealt = QuickArmy.Dealt(game, 7);

        // Assert
        Assert.Equal(
            (true, true, 4),
            (
                game.HasNeutralZone,
                dealt.All(placed => game.Board.Kingdoms[placed.Owner.Value].Contains(placed.Column, placed.Row)),
                dealt.Select(placed => placed.Owner).Distinct().Count()
            )
        );
    }

    [Fact]
    public void Scoring_WhenRead_IsChaturaji2027sTenTimesOver()
    {
        // Arrange
        Scoring standard = Scoring.Standard;

        // Act
        Scoring grand = GrandLegionsRules.Scoring;

        // Assert
        Assert.Equal(
            new Scoring(
                standard.ThroneEntryBonus * 10,
                standard.RajaOnThroneBonus * 10,
                standard.ForeignThroneCaptureBonus * 10,
                standard.EmpireBonus * 10,
                standard.EmpireByCaptureBonus * 10,
                standard.EmpireByThroneCaptureBonus * 10,
                standard.EveryPieceBonus * 10,
                standard.RansomAcceptedBonus * 10,
                standard.RansomRajaBonus * 10,
                standard.ClearLead * 10
            ),
            grand
        );
    }

    [Fact]
    public void Quick_WhenStarted_HasEachLeaderOnItsOwnThroneAtEverySize()
    {
        // Arrange - nothing beyond the rules

        // Act
        ImmutableList<string> thrones =
        [
            .. GrandLegionsRules.Quick.SelectMany(rules =>
                rules.Thrones.Select(throne =>
                    rules.CreateInitialState().Position.PieceAt(throne.Value) is { } piece
                    && piece.Owner == throne.Key
                    && rules.IsLeader(piece.Kind)
                        ? "leader"
                        : $"{rules.Id}: seat {throne.Key.Value}'s throne has no leader of its own"
                )
            ),
        ];

        // Assert
        Assert.Equal(Enumerable.Repeat("leader", 16), thrones);
    }

    [Fact]
    public void Quick_WhenRead_IsNoLongerAPreviewAtAnySize()
    {
        // Arrange - out of preview (the user's word of 2026-11-20)

        // Act
        ImmutableList<bool> previews = [.. GrandLegionsRules.Quick.Select(rules => rules.IsPreview)];

        // Assert
        Assert.Equal([false, false, false, false], previews);
    }

    [Fact]
    public void QuickWith_WhenTheSafetyNetsAreSetTighter_EndsEachGameAtTheirLimits()
    {
        // Arrange - one idle round: every seat but the last has passed it
        ImmutableList<Chaturaji2027Rules> quick = GrandLegionsRules.QuickWith(new SafetyNets(1, 50, 3));

        // Act
        ImmutableList<string?> endings =
        [
            .. quick.Select(rules =>
            {
                GameState state = rules.CreateInitialState() with
                {
                    RollOff = [],
                    AwaitedDice = null,
                    DecidingSeat = new SeatId(0),
                    TurnNumber = 2,
                    IdlePasses = 3,
                };
                return rules.Apply(state, new PassAction(new SeatId(0))).State.Outcome?.Ending;
            }),
        ];

        // Assert
        Assert.Equal(Enumerable.Repeat<string?>(Chaturaji2027Endings.Idle, 4), endings);
    }

    [Fact]
    public void IsHeavy_ForEachPiece_IsTrueOnlyForTheHeavyClass()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Medium);

        // Act
        ImmutableList<bool> heavy = [.. GrandLegionsPieces.Catalogue.Select(piece => rules.IsHeavy(piece.Id))];

        // Assert
        Assert.Equal(
            [.. GrandLegionsPieces.Catalogue.Select(piece => piece.Class == PieceClass.Heavy)],
            heavy
        );
    }

    [Fact]
    public void CreateInitialState_ForTheMediumGame_SetsFourArmiesEachLeaderOnItsThrone()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Medium);

        // Act
        GameState state = rules.CreateInitialState();

        // Assert - eight pieces an army, or seven for one dealt a leader so dear the rest cannot all be paid for (the
        // King (Turkish), at 90 of the medium board's 125, 2027-01-02)
        Assert.InRange(state.Position.Occupants.Count, 28, 4 * QuickGame.Medium.Cells);
        Assert.All(
            rules.Thrones,
            throne => Assert.True(
                state.Position.PieceAt(throne.Value) is { } leader
                && rules.IsLeader(leader.Kind)
                && leader.Owner == throne.Key
            )
        );
    }

    [Theory]
    [InlineData("grand-legions-small")]
    [InlineData("grand-legions-medium")]
    [InlineData("grand-legions-large")]
    public void Deal_ForEachQuickGame_DealsArmiesOfTheGamesOwnEachLeaderOnItsThrone(string id)
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == id);
        GameState initial = rules.CreateInitialState();

        // Act
        GameState dealt = rules.Deal(initial, 9);

        // Assert
        Assert.True(rules.IsDealt);
        Assert.Equal(dealt.Position, dealt.Start);
        Assert.NotEqual(initial.Position.Occupants, dealt.Position.Occupants);
        Assert.All(
            rules.ThronesOf(dealt),
            throne => Assert.True(
                dealt.Position.PieceAt(throne.Value) is { } leader
                && rules.IsLeader(leader.Kind)
                && leader.Owner == throne.Key
            )
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1_000)]
    public void Deal_WhenAnArmyLeavesSomeOfItsBudget_StartsItsScoreWithWhatItKept(int? budget)
    {
        // Arrange - the user, 2026-11-28: "Dealing is just a convenience ... it is the same game! Points should not
        // magically disappear"; the large game, its own budget or one more than its kingdom holds
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == "grand-legions-large");
        GameState initial = rules.CreateInitialState();

        // Act
        GameState dealt = rules.Deal(initial, 9, budget: budget);

        // Assert - each army's score what its pieces and lifts left of the budget, unspent, earned by no one
        int whole = budget ?? QuickArmy.BudgetOf(QuickGame.Large);
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On();
        Assert.All(
            dealt.Seats,
            seat =>
            {
                ImmutableList<Piece> own = [.. dealt.Position.Occupants.Values.Where(piece => piece.Owner == seat.Id)];
                int spent = own.Sum(piece => prices[piece.Kind])
                    + dealt.Lifts.Where(lift => own.Any(piece => piece.Id == lift.Piece))
                        .Sum(lift => QuickDraft.LiftPriceOf(lift.Kind, lift.Restriction)!.Value);
                Assert.Equal(
                    (whole - spent, whole - spent, 0),
                    (dealt.Scores[seat.Id], dealt.Unspent[seat.Id], dealt.EarnedBy(seat.Id))
                );
            }
        );
    }

    [Fact]
    public void Deal_WhenAnArmyIsAPurists_BuysItNoLifts()
    {
        // Arrange - report 2629e224 (the user, 2026-12-12, large): "both Sun Tzu and Yi Sun-sin have many pieces with
        // lifts", though purists were agreed to keep what they cannot spend on pieces as score; Sun Tzu plays
        // Xiangqi's pieces, Yi Sun-sin Janggi's
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == "grand-legions-large");
        GameState initial = rules.CreateInitialState();

        // Act
        GameState dealt = rules.Deal(initial, 9, families: [null, "Xiangqi", null, "Janggi"]);

        // Assert - the purists' pieces unlifted, what they keep their score
        ImmutableDictionary<PieceKindId, int> prices = BoardPrices.On();
        ImmutableList<SeatId> purists = [dealt.Seats[1].Id, dealt.Seats[3].Id];
        ImmutableList<Piece> pure = [.. dealt.Position.Occupants.Values.Where(piece => purists.Contains(piece.Owner))];
        Assert.DoesNotContain(dealt.Lifts, lift => pure.Any(piece => piece.Id == lift.Piece));
        int whole = QuickArmy.BudgetOf(QuickGame.Large);
        Assert.All(
            purists,
            seat => Assert.Equal(
                whole - pure.Where(piece => piece.Owner == seat).Sum(piece => prices[piece.Kind]),
                dealt.Scores[seat]
            )
        );
    }

    [Fact]
    public void Deal_ForAQuickGamesOwnBudget_LeavesLittleOfItUnspent()
    {
        // Arrange - the user, 2026-11-28: "when dealing, only a minimal amount of points should be left over - the
        // rest should be spent on pieces or uplifts"
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == "grand-legions-large");

        // Act
        ImmutableList<int> kept =
        [
            .. Enumerable.Range(0, 20)
                .Select(seed => rules.Deal(rules.CreateInitialState(), seed))
                .SelectMany(dealt => dealt.Unspent.Values),
        ];

        // Assert - never more than a few points (the user, 2026-12-04: "10 is still suspect, but sounds reasonable")
        Assert.InRange(kept.Max(), 0, QuickArmy.FewLeft);
    }

    [Fact]
    public void Drafted_AfterADeal_KeepsOnlyWhatTheDraftLeaves()
    {
        // Arrange - a deal kept some of its budget, then the game was drafted instead
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == "grand-legions-large");
        GameState dealt = rules.Deal(rules.CreateInitialState(), 9, budget: 1_000);

        // Act
        GameState drafted = rules.Drafted(dealt, 9);

        // Assert
        Assert.Equal(
            (true, 0),
            (drafted.Scores.Values.All(score => score == 0), drafted.Unspent.Count)
        );
    }

    [Theory]
    [InlineData(1, "Artillery")]
    [InlineData(2, "Cavalry")]
    [InlineData(5, "Infantry or Leader")]
    public void NameOfDie_WhenRead_NamesTheClassesItMoves(int value, string expected)
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        string name = rules.NameOfDie(value);

        // Assert
        Assert.Equal(expected, name);
    }

    [Fact]
    public void WorthOf_WhenAsked_IsThePiecesPriceOnTheGamesBoard()
    {
        // Arrange - the Dragon King, 74 on 8 × 8 (78, a twentieth off as a mercenary since 2026-12-19), and so on
        // 12 × 12 too (the user, 2026-11-29: "the 8x8 price on every board")
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Large);

        // Act
        (int Worth, string Name) worth = (
            rules.WorthOf(GrandLegionsPieces.DragonKing),
            rules.NameOf(GrandLegionsPieces.DragonKing)
        );

        // Assert
        Assert.Equal((74, "Dragon King (Shogi)"), worth);
    }

    [Fact]
    public void ChancesOf_WhenAJanggiGeneralFacesAnEnemyLeader_IsAFaceOffWhoeverDecides()
    {
        // Arrange - Black's Janggi General on c1 faces Yellow's Western King on the c-file's far end, while Yellow
        // decides
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = (int)Math.Sqrt(rules.Topology.Cells.Count);
        CellId general = new(2);
        CellId king = new(((side - 1) * side) + 2);
        GameState state = rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(1),
            Position = Position.Empty
                .Place(general, new Piece(new PieceId(1), GrandLegionsPieces.JanggiGeneral, new SeatId(0)))
                .Place(king, new Piece(new PieceId(2), GrandLegionsPieces.WesternKing, new SeatId(1))),
        };

        // Act
        ImmutableList<GameAction> chances = rules.ChancesOf(state, new SeatId(0));

        // Assert
        Assert.Equal([new FaceOffAction(new SeatId(0), general, king)], chances);
    }

    [Theory]
    [InlineData("janggi-elephant", false, "0|0")]
    [InlineData("janggi-elephant", true, "1|2")]
    [InlineData("xiangqi-elephant", true, "0|0")]
    [InlineData("xiangqi-horse", true, "1|2")]
    [InlineData("rook", true, "0|0")]
    [InlineData("chancellor", true, "0|0")]
    [InlineData("knight", true, "0|0")]
    [InlineData("xiangqi-cannon", true, "0|0")]
    public void BlockadesAt_WhenALeaperStandsInMidBoard_GivesThePieceInItsWayAndWhereItCannotGo(
        string kind,
        bool isBeside,
        string expected
    )
    {
        // Arrange - one piece in the middle of the large board, alone or with another straight beside it (the user,
        // 2026-12-10: an Elephant that "can clearly jump" shown "surrounded by blockades"; "indicate which piece is
        // blocking and where the elephant can't go"): a Janggi Elephant's two leaps that way pass it, so it blocks
        // them; a Xiangqi Elephant passes only the cells diagonally between; a Xiangqi Horse's two leaps that way pass
        // it too; a Rook's, a Chancellor's or a Cannon's line is not shown blocked, nor a Knight's leap (the user's
        // reports 408dd4f0 and a0082894, 2026-12-11: blockades "should just be for pieces which jump or maybe leap";
        // a Cannon's screen marked a blocker "suggests I can't jump over the very pieces I need to jump!")
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Large);
        int side = (int)Math.Sqrt(rules.Topology.Cells.Count);
        CellId middle = new((side / 2 * side) + (side / 2));
        Position alone = Position.Empty.Place(middle, new Piece(new PieceId(1), new PieceKindId(kind), new SeatId(0)));
        GameState state = rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            Position = isBeside
                ? alone.Place(
                    new CellId(middle.Value + 1),
                    new Piece(new PieceId(2), new PieceKindId("rook"), new SeatId(1))
                )
                : alone,
        };

        // Act
        Blockades blockades = rules.BlockadesAt(state, middle);

        // Assert
        Assert.Equal(expected, $"{blockades.Blockers.Count}|{blockades.Blocked.Count}");
    }

    [Fact]
    public void LegalActions_WhenAnInfantryPieceNotAPawnStandsOnTheFarEdge_OffersItsPromotion()
    {
        // Arrange - Black's Minister on the c-file's far end, a Yellow Rook held prisoner, Black to decide
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = (int)Math.Sqrt(rules.Topology.Cells.Count);
        CellId edge = new(((side - 1) * side) + 2);
        Piece rook = new(new PieceId(2), GrandLegionsPieces.Rook, new SeatId(1));
        GameState state = rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(0),
            Position = Position.Empty
                .Place(edge, new Piece(new PieceId(1), GrandLegionsPieces.Minister, new SeatId(0))),
            Prisoners = [new Prisoner(rook, new SeatId(0))],
        };

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);

        // Assert
        Assert.Contains(new PromoteAction(new SeatId(0), edge, rook.Id), actions);
    }

    [Fact]
    public void Apply_WhenAMinisterStepsBackOffTheFarEdge_MayNoLongerBecomeACapturedPiece()
    {
        // Arrange - Black's Minister on the c-file's far end, a Yellow Rook held prisoner (open question Q8, answered
        // 2026-12-23: "Promotions to captured pieces should only happen on the last row")
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = (int)Math.Sqrt(rules.Topology.Cells.Count);
        CellId edge = new(((side - 1) * side) + 2);
        Piece rook = new(new PieceId(2), GrandLegionsPieces.Rook, new SeatId(1));
        GameState state = rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(0),
            Position = Position.Empty
                .Place(edge, new Piece(new PieceId(1), GrandLegionsPieces.Minister, new SeatId(0)))
                .Place(new CellId(0), new Piece(new PieceId(3), GrandLegionsPieces.Rook, new SeatId(1))),
            Prisoners = [new Prisoner(rook, new SeatId(0))],
        };
        MoveAction back = rules.LegalActions(state)
            .OfType<MoveAction>()
            .First(move => move.From == edge && move.To.Value / side == side - 2);

        // Act
        GameState moved = rules.Apply(state, back).State;

        // Assert
        Assert.Empty(rules.PromotionsOf(moved, back.To));
    }

    [Fact]
    public void Apply_WhenAShogiPawnIsPromotedIntoAHeldQueen_TheQueenIsAMercenary()
    {
        // Arrange - Black's Shogi Pawn, a mercenary by its kind, never hired, on the far edge; a Yellow Queen held
        // (the user, 2026-12-09: a mercenary promoted into a kind that is not one is still one)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = (int)Math.Sqrt(rules.Topology.Cells.Count);
        CellId edge = new(((side - 1) * side) + 2);
        Piece queen = new(new PieceId(2), GrandLegionsPieces.Queen, new SeatId(1));
        GameState state = rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(0),
            Position = Position.Empty
                .Place(edge, new Piece(new PieceId(1), GrandLegionsPieces.ShogiPawn, new SeatId(0))),
            Prisoners = [new Prisoner(queen, new SeatId(0))],
        };

        // Act
        GameState promoted = rules.Apply(state, new PromoteAction(new SeatId(0), edge, queen.Id)).State;

        // Assert
        Piece now = promoted.Position.PieceAt(edge)!;
        Assert.Equal((GrandLegionsPieces.Queen, true), (now.Kind, rules.IsMercenary(promoted, now)));
    }

    [Fact]
    public void GuideOf_WhenAnInfantryPieceNotAPawn_TellsItsFarEdgePromotionAsCommon()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(GrandLegionsPieces.Minister);

        // Assert
        Assert.Equal("Promoted, on reaching the far edge, into a captured piece.", guide.Powers.Single());
    }

    [Theory]
    [InlineData("janggi-guard")]
    [InlineData("xiangqi-advisor")]
    public void GuideOf_WhenAnInfantryPieceAPalaceHolds_TellsItsFarEdgePromotionOnlyShouldItLeaveThePalace(string kind)
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(kind));

        // Assert
        Assert.Equal(
            "Promoted, should it ever leave its palace and reach the far edge, into a captured piece.",
            guide.Powers.Single()
        );
    }

    [Theory]
    [InlineData("knight", "Other", "Horse", "Western")]
    [InlineData("xiangqi-elephant", "Other", "Elephant", "Xiangqi")]
    [InlineData("rook", "Orthogonal", null, "Western")]
    [InlineData("lance", "Forward", null, "Shogi")]
    [InlineData("dragon-king", "Every way", null, "Shogi")]
    public void GuideOf_WhenAsked_TellsWhichWayItGoesWhatSortOfBeastAndWhichGameItComesFrom(
        string kind,
        string bearing,
        string? kin,
        string origin
    )
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(kind));

        // Assert
        Assert.Equal((bearing, kin, origin), (guide.Bearing, guide.Kin, guide.Origin));
    }

    [Theory]
    [InlineData("bishop", "", "One colour of square")]
    [InlineData("lance", "Blocked by pieces in its path", "")]
    [InlineData("rook", "", "")]
    public void GuideOf_WhenAPieceIsHeldBack_TellsTheRulesRestrictionsApartFromItsMovesWeaknesses(
        string kind,
        string restrictions,
        string weaknesses
    )
    {
        // Arrange - a restriction a lift may remove; a weakness, nothing (the user's distinction of 2026-11-19)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(kind));

        // Assert
        Assert.Equal(
            (restrictions, weaknesses),
            (string.Join(",", guide.Restrictions), string.Join(",", guide.Weaknesses))
        );
    }

    [Fact]
    public void StartRows_AtEverySize_AreTheKingdomsDepthUnlessTheGamesCreatorSetsOthers()
    {
        // Arrange (the user, 2026-11-26)
        ImmutableList<QuickGame> games = QuickGame.All;

        // Act
        ImmutableList<int?> rows = [.. games.Select(game => GrandLegionsRules.RulesOf(game).StartRows)];

        // Assert
        Assert.Equal([.. games.Select(game => (int?)game.KingdomDepth)], rows);
    }

    [Fact]
    public void GuideOf_WhenAWesternPawn_TellsItsClassStartRowPowersAndRestriction()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(GrandLegionsPieces.WesternPawn);

        // Assert
        Assert.Equal(
            ("Infantry", 2, 2, "From its start rows, its first move may go two cells straight ahead.",
                "Blocked straight ahead"),
            (guide.Class, guide.Powers.Count, guide.SpecialPowers.Count, guide.SpecialPowers[0],
                guide.Restrictions.Single())
        );
    }

    [Theory]
    [InlineData("western-pawn", "queen rook bishop knight", "on the last row")]
    [InlineData("shogi-pawn", "gold-general", "in the far 3 rows")]
    [InlineData("makruk-pawn", "courtier", "in an enemy kingdom")]
    [InlineData("shogi-rook", "dragon-king", "in an enemy kingdom")]
    [InlineData("shogi-bishop", "dragon-horse", "in an enemy kingdom")]
    public void GuideOf_WhenAPieceHasAPromotionOfItsOwn_TellsItAsPlayedAndWhere(
        string kind,
        string into,
        string where
    )
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(kind));

        // Assert
        Assert.Equal(
            (into, true, where),
            (string.Join(" ", guide.PromotesTo.Select(promoted => promoted.Value)), guide.IsPromotionPlayed,
                guide.PromotesWhere)
        );
    }

    [Fact]
    public void LegalActions_WhenAWesternPawnStandsOnTheLastRow_OffersItsOwnPromotions()
    {
        // Arrange - Black's Western Pawn on the c-file's far end, no prisoners
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        CellId edge = Ahead(rules, 0);
        GameState state = BlackDeciding(rules, (edge, BlackPiece(GrandLegionsPieces.WesternPawn)));

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);

        // Assert
        Assert.Equal(
            ["queen", "rook", "bishop", "knight"],
            actions.OfType<PromoteOwnAction>().Select(promotion => promotion.Becomes.Value)
        );
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    public void LegalActions_WhenAShogiPawnStandsRowsFromTheFarEdge_OffersAGoldGeneralOnlyInTheFarThree(
        int rowsAhead,
        int expected
    )
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        GameState state = BlackDeciding(rules, (Ahead(rules, rowsAhead), BlackPiece(GrandLegionsPieces.ShogiPawn)));

        // Act
        int offered = rules.LegalActions(state).OfType<PromoteOwnAction>().Count();

        // Assert
        Assert.Equal(expected, offered);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void LegalActions_WhenAMakrukPawnStandsInAKingdom_OffersACourtierOnlyInAnEnemys(int seat, int expected)
    {
        // Arrange - Black's Makruk Pawn amid a seat's kingdom: its own, Yellow's, Green's (its ally's) or Red's
        QuickGame game = QuickGame.Small;
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(game);
        Kingdom kingdom = game.Board.Kingdoms[seat];
        CellId amid = new(
            ((kingdom.Row + (kingdom.Height / 2)) * game.Width) + kingdom.Column + (kingdom.Width / 2)
        );
        GameState state = BlackDeciding(rules, (amid, BlackPiece(GrandLegionsPieces.MakrukPawn)));

        // Act
        int offered = rules.LegalActions(state).OfType<PromoteOwnAction>().Count();

        // Assert
        Assert.Equal(expected, offered);
    }

    [Theory]
    [InlineData("shogi-rook", 0, 0)]
    [InlineData("shogi-rook", 1, 1)]
    [InlineData("shogi-rook", 2, 0)]
    [InlineData("shogi-bishop", 3, 1)]
    public void LegalActions_WhenAShogiRookOrBishopStandsInAKingdom_OffersItsPromotionOnlyInAnEnemys(
        string kind,
        int seat,
        int expected
    )
    {
        // Arrange - the user, 2026-12-19, open question Q1: "(b) an enemy kingdom, as the Makruk Pawn"; Black's piece
        // amid a seat's kingdom: its own, Yellow's, Green's (its ally's) or Red's
        QuickGame game = QuickGame.Small;
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(game);
        Kingdom kingdom = game.Board.Kingdoms[seat];
        CellId amid = new(
            ((kingdom.Row + (kingdom.Height / 2)) * game.Width) + kingdom.Column + (kingdom.Width / 2)
        );
        GameState state = BlackDeciding(rules, (amid, BlackPiece(new PieceKindId(kind))));

        // Act
        int offered = rules.LegalActions(state).OfType<PromoteOwnAction>().Count();

        // Assert
        Assert.Equal(expected, offered);
    }

    [Fact]
    public void Apply_WhenASilverGeneralStepsBackOutOfTheFarThreeRows_KeepsItsPromotion()
    {
        // Arrange - the user, 2026-12-19, open question Q1: a piece may promote on a move that starts in the zone and
        // leaves it, "(b) as Shogi", and Q2, never after; Black's Silver General steps diagonally back, from the third
        // row from the far
        // edge to the fourth; its Minister on a1, so that not only leaders are left
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        CellId from = Ahead(rules, 2);
        CellId to = new(Ahead(rules, 3).Value - 1);
        GameState state = BlackDeciding(
            rules,
            (from, BlackPiece(GrandLegionsPieces.SilverGeneral)),
            (new CellId(0), new Piece(new PieceId(2), GrandLegionsPieces.Minister, new SeatId(0)))
        );

        // Act
        GameState moved = rules.Apply(state, new MoveAction(new SeatId(0), from, to)).State;

        // Assert - kept, for its player to take up when they choose, the game not waiting on it
        Assert.Contains(new PieceId(1), moved.PromotionsKept);
    }

    [Fact]
    public void LegalActions_WhenAMakrukPawnOnceInAnEnemyKingdomStandsOutOfIt_OffersItsCourtier()
    {
        // Arrange - the user, 2026-12-19, open question Q2, a promotion never lost: "I'm okay with that, as long as we
        // are consistent"; Black's Makruk Pawn in its own kingdom, a piece that has stood in an enemy's
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        Piece pawn = BlackPiece(GrandLegionsPieces.MakrukPawn);
        GameState state = BlackDeciding(rules, (new CellId(0), pawn)) with { PromotionsKept = [pawn.Id] };

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);

        // Assert
        Assert.Contains(new PromoteOwnAction(new SeatId(0), new CellId(0), GrandLegionsPieces.Courtier), actions);
    }

    [Fact]
    public void LegalActions_WhenTheSeatHasRetired_OffersNoOwnPromotionOfItsLeader()
    {
        // Arrange - Black's Silver General in the far three rows, Black retired
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        GameState state = BlackDeciding(rules, (Ahead(rules, 1), BlackPiece(GrandLegionsPieces.SilverGeneral))) with
        {
            Retired = [new SeatId(0)],
        };

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);

        // Assert
        Assert.DoesNotContain(actions, action => action is PromoteOwnAction);
    }

    [Fact]
    public void Apply_WhenAPieceIsPromotedByItsOwnPromotion_BecomesThatKindStillItself()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        CellId cell = Ahead(rules, 1);
        Piece pawn = BlackPiece(GrandLegionsPieces.ShogiPawn);
        GameState state = BlackDeciding(rules, (cell, pawn));
        PromoteOwnAction promotion = new(new SeatId(0), cell, GrandLegionsPieces.GoldGeneral);

        // Act
        Transition promoted = rules.Apply(state, promotion);

        // Assert
        Piece general = pawn with { Kind = GrandLegionsPieces.GoldGeneral };
        Assert.Equal(general, promoted.State.Position.PieceAt(cell));
        Assert.Contains(new PiecePromoted(pawn, general, cell, new SeatId(0)), promoted.Events);
    }

    [Fact]
    public void Apply_WhenAPieceMovesWhereItMayBePromoted_WaitsOnThatPromotionOrPromotingLater()
    {
        // Arrange - Black's Shogi Pawn steps into the far three rows
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        CellId from = Ahead(rules, 3);
        CellId to = Ahead(rules, 2);
        GameState state = BlackDeciding(rules, (from, BlackPiece(GrandLegionsPieces.ShogiPawn)));

        // Act
        GameState moved = rules.Apply(state, new MoveAction(new SeatId(0), from, to)).State;

        // Assert
        Assert.Equal(
            [new PassAction(new SeatId(0)), new PromoteOwnAction(new SeatId(0), to, GrandLegionsPieces.GoldGeneral)],
            rules.LegalActions(moved)
        );
    }

    [Theory]
    [InlineData(GrandLegionsRules.FieldPromotionTurns - 1, false)]
    [InlineData(GrandLegionsRules.FieldPromotionTurns, true)]
    public void LegalActions_WhenAPieceHasStoodOnAnEnemyThrone_OffersItASilverGeneralOnlyOnceItHasStoodLongEnough(
        int turns,
        bool isOffered
    )
    {
        // Arrange - Black's Rook on Yellow's throne
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        CellId throne = rules.Thrones[new SeatId(1)];
        Piece rook = BlackPiece(GrandLegionsPieces.Rook);
        GameState state = BlackDeciding(rules, (throne, rook)) with { ThroneTenure = [new(rook.Id, turns)] };

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);

        // Assert
        Assert.Equal(
            isOffered,
            actions.Contains(new PromoteOwnAction(new SeatId(0), throne, GrandLegionsPieces.SilverGeneral))
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Apply_WhenATurnPasses_CountsATurnMoreForEachPieceOnAnyThrone(int seat)
    {
        // Arrange - Black's Rook on Black's own throne, Yellow's, an enemy's, or Green's, an ally's, three turns there
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        CellId throne = rules.Thrones[new SeatId(seat)];
        Piece rook = BlackPiece(GrandLegionsPieces.Rook);
        GameState state = BlackDeciding(rules, (throne, rook)) with { ThroneTenure = [new(rook.Id, 3)] };

        // Act
        GameState passed = rules.Apply(state, new PassAction(new SeatId(0))).State;

        // Assert - any throne counts (the user, 2026-12-03)
        Assert.Equal(4, passed.ThroneTenure.GetValueOrDefault(rook.Id));
    }

    [Fact]
    public void Apply_WhenAPieceIsPromotedInTheField_BecomesASilverGeneralAndScoresAsALeaderEnteringTheThrone()
    {
        // Arrange - Black's Rook, ten turns on Yellow's throne
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        CellId throne = rules.Thrones[new SeatId(1)];
        Piece rook = BlackPiece(GrandLegionsPieces.Rook);
        GameState state = BlackDeciding(rules, (throne, rook)) with
        {
            ThroneTenure = [new(rook.Id, GrandLegionsRules.FieldPromotionTurns)],
        };

        // Act
        Transition promoted = rules.Apply(
            state,
            new PromoteOwnAction(new SeatId(0), throne, GrandLegionsPieces.SilverGeneral)
        );

        // Assert
        Piece general = rook with { Kind = GrandLegionsPieces.SilverGeneral };
        int bonus = promoted.Events.OfType<ThroneEntered>().Single().Points;
        Assert.Equal(
            (general, state.Scores[new SeatId(0)] + bonus),
            (promoted.State.Position.PieceAt(throne), promoted.State.Scores[new SeatId(0)])
        );
        Assert.True(bonus > 0);
    }

    [Fact]
    public void Apply_WhenAWitnessIsPromotedInTheField_BecomesAnEvangelistAndScoresAsALeaderEnteringTheThrone()
    {
        // Arrange - Black's Witness, ten turns on Yellow's throne (the user, 2026-12-25: "The field promotion for an
        // othello-piece who spends long enough on the throne should be to an Evangelist instead of a General")
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        CellId throne = rules.Thrones[new SeatId(1)];
        Piece witness = BlackPiece(GrandLegionsPieces.Witness);
        GameState state = BlackDeciding(rules, (throne, witness)) with
        {
            ThroneTenure = [new(witness.Id, GrandLegionsRules.FieldPromotionTurns)],
        };
        PromoteOwnAction promotion = new(new SeatId(0), throne, GrandLegionsPieces.Evangelist);

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);
        Transition promoted = rules.Apply(state, promotion);

        // Assert
        Assert.Equal(
            (true, false, witness with { Kind = GrandLegionsPieces.Evangelist }, true),
            (
                actions.Contains(promotion),
                actions.Contains(promotion with { Becomes = GrandLegionsPieces.SilverGeneral }),
                promoted.State.Position.PieceAt(throne),
                promoted.Events.OfType<ThroneEntered>().Single().Points > 0
            )
        );
    }

    [Fact]
    public void MeasuresOf_WhenAnInfantryPieceNotAPawnIsARowFromTheFarEdge_CountsItNearPromoting()
    {
        // Arrange - Black's Minister, promoted at the far edge as every Infantry piece is
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        GameState state = BlackDeciding(rules, (Ahead(rules, 1), BlackPiece(GrandLegionsPieces.Minister)));

        // Act
        double near = rules.MeasuresOf(state, new SeatId(0))[1];

        // Assert
        Assert.Equal(1d, near, 6);
    }

    [Fact]
    public void Apply_WhenAThreeleaperTakesAnEnemyJanggiGeneral_ScoresItAndHoldsItPrisoner()
    {
        // Arrange - Black's Threeleaper on c1 leaps three up onto Yellow's Janggi General on c4 (playtest 2026-11-15)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Medium);
        int side = (int)Math.Sqrt(rules.Topology.Cells.Count);
        CellId from = new(2);
        CellId to = new((3 * side) + 2);
        Piece general = new(new PieceId(7), GrandLegionsPieces.JanggiGeneral, new SeatId(1));
        GameState state = BlackDeciding(rules, (from, BlackPiece(GrandLegionsPieces.Threeleaper)), (to, general));

        // Act
        GameState taken = rules.Apply(state, new MoveAction(new SeatId(0), from, to)).State;

        // Assert
        Assert.Equal(
            (66, true),
            (taken.Scores[new SeatId(0)], taken.Prisoners.Contains(new Prisoner(general, new SeatId(0))))
        );
    }

    [Theory]
    [InlineData("western-pawn", "western-pawn")]
    [InlineData("lance", "shogi-pawn")]
    [InlineData("makruk-pawn", "western-pawn")]
    [InlineData("western-pawn", "xiangqi-soldier")]
    public void Apply_WhenBlacksPieceMovesOntoGreensBackToBack_SwapsThemIfBothMoveOnlyStraightForward(
        string black,
        string green
    )
    {
        // Arrange - Black's piece on d2, facing up, and Green's on d3, facing down (playtest 2026-11-15)
        (Chaturaji2027Rules rules, GameState state, CellId d2, CellId d3) = BackToBack(black, green);

        // Act
        GameState moved = rules.Apply(state, new MoveAction(new SeatId(0), d2, d3)).State;

        // Assert
        Assert.Equal(
            (new PieceKindId(green), new PieceKindId(black)),
            (moved.Position.PieceAt(d2)?.Kind, moved.Position.PieceAt(d3)?.Kind)
        );
    }

    [Fact]
    public void Apply_WhenAJanggiElephantLeapsOverARiverToItsRight_LetsItAsNoRiverHoldsItBack()
    {
        // Arrange - on the large board, a river north to south between f and g; Black's Janggi Elephant on f2 leaps
        // one right and two diagonally on, to i4 (playtest 2026-11-15: it "cannot move anywhere to its right")
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Large);
        int side = (int)Math.Sqrt(rules.Topology.Cells.Count);
        CellId f2 = new(side + 5);
        CellId i4 = new((3 * side) + 8);
        GameState state = BlackDeciding(rules, (f2, BlackPiece(GrandLegionsPieces.JanggiElephant))) with
        {
            Terrain = 1,
        };

        // Act
        GameState moved = rules.Apply(state, new MoveAction(new SeatId(0), f2, i4)).State;

        // Assert
        Assert.Equal(GrandLegionsPieces.JanggiElephant, moved.Position.PieceAt(i4)?.Kind);
    }

    [Fact]
    public void Apply_WhenAPalaceBoundPieceGoesHomeWithItsSquareTaken_StaysInThePalaceWhileItHasRoom()
    {
        // Arrange - Black's Advisor started on b1, now taken by a Rook; its palace a1-c3 full but for c3, which is
        // as near b1 as d1, d2 and d3 outside it (playtest 2026-11-15: Advisors escaping a palace not full)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Medium);
        Piece advisor = new(new PieceId(5), GrandLegionsPieces.XiangqiAdvisor, new SeatId(0));
        int[] palace = [0, 1, 2, 8, 9, 10, 16, 17, 18];
        (CellId, Piece)[] occupied =
        [
            .. palace
                .Where(cell => cell is not (9 or 18))
                .Select(cell =>
                    (new CellId(cell), new Piece(new PieceId(20 + cell), GrandLegionsPieces.Rook, new SeatId(0)))
                ),
        ];
        GameState state = BlackDeciding(rules, occupied) with
        {
            Start = Position.Empty.Place(new CellId(1), advisor),
            Prisoners = [new Prisoner(advisor, new SeatId(0))],
            Palaces = ImmutableDictionary<SeatId, ImmutableList<CellId>>.Empty.Add(
                new SeatId(0),
                [.. palace.Select(cell => new CellId(cell))]
            ),
        };

        // Act
        GameState given = rules.Apply(state, new OfferAction(new SeatId(0), new SeatId(0), [advisor.Id], [])).State;

        // Assert
        Assert.Equal(advisor, given.Position.PieceAt(new CellId(18)));
    }

    /// <summary>Yellow's palace on the small board, a4-c6 but for c6, kept free as no one's square.</summary>
    private static readonly int[] YellowsPalace = [18, 19, 20, 24, 25, 26, 30, 31];

    [Theory]
    [InlineData(false, new[] { 27, 28, 34 })]
    [InlineData(true, new[] { 32 })]
    public void Apply_WhenAPieceGoesHomeWithItsSquareTaken_GoesToItsKingdomThenToNoOnesSquares(
        bool isKingdomFull,
        int[] expected
    )
    {
        // Arrange - the user's report of 2026-11-28 (game d52e11db): "How did Green's Amazon escape from me into the
        // c5 square in my palace rather than its own kingdom?!" On the small board Green's kingdom is d5-f6; its
        // Amazon started on d6, where its Janggi Guard now stands; c5 (26) is in Yellow's palace, a4-c6. Black, its
        // ally, gives it back; the kingdom full, c6 (32) is the one square a step off in no other army's kingdom or
        // palace, and it goes there at once
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        SeatId green = new(2);
        Piece amazon = new(new PieceId(6), GrandLegionsPieces.Amazon, green);
        int[] kingdom = isKingdomFull ? [27, 28, 29, 33, 34, 35] : [33];
        (CellId, Piece)[] occupied =
        [
            .. kingdom.Select(cell =>
                (new CellId(cell), new Piece(new PieceId(40 + cell), GrandLegionsPieces.JanggiGuard, green))
            ),
        ];
        GameState state = BlackDeciding(rules, occupied) with
        {
            Start = Position.Empty.Place(new CellId(33), amazon),
            Prisoners = [new Prisoner(amazon, new SeatId(0))],
            Palaces = ImmutableDictionary<SeatId, ImmutableList<CellId>>.Empty.Add(
                new SeatId(1),
                [.. YellowsPalace.Select(cell => new CellId(cell))]
            ),
        };

        // Act
        GameState given = rules.Apply(state, new OfferAction(new SeatId(0), green, [amazon.Id], [])).State;

        // Assert - where its owner may choose to put it, or where it went, if only one
        ImmutableList<int> places = given.Returning is null
            ?
            [
                .. given.Position.Occupants
                    .Where(occupant => occupant.Value == amazon)
                    .Select(occupant => occupant.Key.Value),
            ]
            : [.. rules.LegalActions(given).OfType<PlaceAction>().Select(place => place.To.Value).Order()];
        Assert.Equal([.. expected.Order()], places);
    }

    [Theory]
    [InlineData("lance", true)]
    [InlineData("man", false)]
    [InlineData("shogi-knight", false)]
    [InlineData("rook", false)]
    public void GuideOf_WhenAPieceMovesOnlyStraightForward_TellsOfTheSwap(string kind, bool isTold)
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Medium);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(kind));

        // Assert
        Assert.Equal(isTold, guide.Powers.Any(power => power.StartsWith("Swaps places", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(false, "shogi-pawn lance")]
    [InlineData(true, " lance")]
    public void Apply_WhenAnAllyBackToBackMayAlsoBeTaken_OffersBothAndSwapsOrTakesAsChosen(
        bool captures,
        string expected
    )
    {
        // Arrange - Black's Lance on d2 and Green's Shogi Pawn on d3, back to back, with Yellow's King on Green's
        // throne, so that Black may take Green's pieces too (the user's request of 2026-11-19: "Swap or capture?")
        (Chaturaji2027Rules rules, GameState backToBack, CellId d2, CellId d3) = BackToBack("lance", "shogi-pawn");
        CellId yellowsKing = new(9);
        GameState state = backToBack with
        {
            Position = backToBack.Position.Relocate(yellowsKing, rules.Thrones[new SeatId(2)]),
        };
        MoveAction swap = new(new SeatId(0), d2, d3);
        MoveAction capture = swap with { Captures = true };

        // Act
        GameState moved = rules.Apply(state, captures ? capture : swap).State;

        // Assert
        Assert.Equal(
            (true, true, expected),
            (
                rules.LegalActions(state).Contains(swap),
                rules.LegalActions(state).Contains(capture),
                $"{moved.Position.PieceAt(d2)?.Kind.Value} {moved.Position.PieceAt(d3)?.Kind.Value}"
            )
        );
    }

    [Theory]
    [InlineData("rook", "western-pawn")]
    [InlineData("western-pawn", "janggi-soldier")]
    [InlineData("shogi-knight", "western-pawn")]
    [InlineData("berolina-pawn", "man")]
    public void Apply_WhenEitherPieceBackToBackMayMoveOtherThanStraightOn_RefusesTheSwap(string black, string green)
    {
        // Arrange
        (Chaturaji2027Rules rules, GameState state, CellId d2, CellId d3) = BackToBack(black, green);

        // Act
        Exception? refused = Record.Exception(() => rules.Apply(state, new MoveAction(new SeatId(0), d2, d3)));

        // Assert
        _ = Assert.IsType<IllegalActionException>(refused);
    }

    /// <summary>
    /// Black's <paramref name="black"/> on d2 of the medium board, Green's <paramref name="green"/> on d3.
    /// </summary>
    private static (Chaturaji2027Rules Rules, GameState State, CellId D2, CellId D3) BackToBack(
        string black,
        string green
    )
    {
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Medium);
        int side = (int)Math.Sqrt(rules.Topology.Cells.Count);
        CellId d2 = new(side + 3);
        CellId d3 = new((2 * side) + 3);
        GameState state = BlackDeciding(
            rules,
            (d2, new Piece(new PieceId(1), new PieceKindId(black), new SeatId(0))),
            (d3, new Piece(new PieceId(2), new PieceKindId(green), new SeatId(2)))
        );
        return (rules, state, d2, d3);
    }

    /// <summary>The cell of the c-file <paramref name="rows"/> rows short of Black's far edge.</summary>
    private static CellId Ahead(Chaturaji2027Rules rules, int rows)
    {
        int side = (int)Math.Sqrt(rules.Topology.Cells.Count);
        return new CellId(((side - 1 - rows) * side) + 2);
    }

    [Fact]
    public void ApplyLegal_WhenAMissionarySlidesUpToCloseALine_ConvertsItAndTakesNothing()
    {
        // Arrange - the user, 2026-12-17: the Evangelist's kin, "Everything the same as Evangelist except
        // movement"; on the small board, 6 × 6, Black's Missionary on f1 slides to f4, next to Yellow's Rook on f5,
        // Black's Minister beyond on f6
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        CellId from = new(5);
        CellId to = new((3 * side) + 5);
        CellId rook = new((4 * side) + 5);
        GameState state = BlackDeciding(
            rules,
            (from, BlackPiece(GrandLegionsPieces.Missionary)),
            (rook, new Piece(new PieceId(2), GrandLegionsPieces.Rook, new SeatId(1))),
            (new CellId((5 * side) + 5), new Piece(new PieceId(3), GrandLegionsPieces.Minister, new SeatId(0)))
        );
        GameAction slide = rules.LegalActions(state)
            .OfType<MoveAction>()
            .Single(move => move.From == from && move.To == to);

        // Act
        GameState after = rules.ApplyLegal(state, slide).State;

        // Assert
        Assert.Equal((new SeatId(0), 4), (after.Position.PieceAt(rook)?.Owner, after.Position.Occupants.Count));
    }

    [Theory]
    [InlineData("one", "0,-", 4)]
    [InlineData("two in a row", "1,1", 5)]
    [InlineData("two ways", "0,0", 6)]
    public void ApplyLegal_WhenAWitnessStepsToHoldEnemies_ConvertsOneInEachDirectionNeverALine(
        string held,
        string owners,
        int count
    )
    {
        // Arrange - the user's issue #740: "If an opposing piece is directly between the Witness and a friendly piece,
        // it converts that opposing piece. Only one opposing piece can be converted per direction. Multiple directions
        // can resolve simultaneously." On the small board, 6 × 6, Black's Witness steps from a3 to a4: Yellow's Rook
        // on b4, and beyond it Black's Minister on c4, or a Yellow Knight on c4 and the Minister on d4; or Yellow's
        // Rook on b4, the Minister on c4, and Yellow's Knight on a5, a Black Pawn beyond on a6
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        CellId from = new(2 * side);
        CellId to = new(3 * side);
        CellId rook = new((3 * side) + 1);
        CellId knight = held == "two in a row" ? new((3 * side) + 2) : new(4 * side);
        CellId minister = held == "two in a row" ? new((3 * side) + 3) : new((3 * side) + 2);
        SeatId black = new(0);
        SeatId yellow = new(1);
        ImmutableList<(CellId Cell, Piece Piece)> pieces =
        [
            (from, BlackPiece(GrandLegionsPieces.Witness)),
            (rook, new Piece(new PieceId(2), GrandLegionsPieces.Rook, yellow)),
            (minister, new Piece(new PieceId(3), GrandLegionsPieces.Minister, black)),
        ];
        GameState state = BlackDeciding(
            rules,
            [
                .. pieces,
                .. held == "one"
                    ? []
                    : (IEnumerable<(CellId, Piece)>)
                    [
                        (knight, new Piece(new PieceId(4), GrandLegionsPieces.Knight, yellow)),
                        .. held == "two ways"
                            ? [(new CellId(5 * side), new Piece(new PieceId(5), GrandLegionsPieces.WesternPawn, black))]
                            : (IEnumerable<(CellId, Piece)>)[],
                    ],
            ]
        );
        GameAction step = rules.LegalActions(state)
            .OfType<MoveAction>()
            .Single(move => move.From == from && move.To == to);

        // Act
        GameState after = rules.ApplyLegal(state, step).State;

        // Assert - the seats owning the Rook and the Knight after (none, "-", for no Knight); nothing taken
        Assert.Equal(
            (owners, count),
            (
                $"{Owner(rook)},{Owner(knight)}",
                after.Position.Occupants.Count
            )
        );

        string Owner(CellId cell) =>
            after.Position.PieceAt(cell) is { Kind: var kind } piece && kind != GrandLegionsPieces.Minister
                ? piece.Owner.Value.ToString(CultureInfo.InvariantCulture)
                : "-";
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void ApplyLegal_WhenAWitnessHoldsAnEnemyAgainstTheEdgeInItsOwnKingdom_ConvertsItWithOneMoreWitnessBeside(
        bool isBesideOne,
        int owner
    )
    {
        // Arrange - the user, 2026-12-24, #759: "edge conversion is meant"; "a piece in its own kingdom needs one more
        // adjacent Othello piece". On the small board, Yellow's Rook amid the left edge of Yellow's kingdom; Black's
        // Witness stepping in beside it, and another Witness diagonally beside it, if said
        QuickGame game = QuickGame.Small;
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(game);
        Kingdom kingdom = game.Board.Kingdoms[1];
        int row = kingdom.Row + (kingdom.Height / 2);
        CellId rook = new(row * game.Width);
        CellId to = new((row * game.Width) + 1);
        CellId from = new((row * game.Width) + 2);
        CellId beside = new(((row - 1) * game.Width) + 1);
        Piece helper = new(new PieceId(3), GrandLegionsPieces.Witness, new SeatId(0));
        ImmutableList<(CellId Cell, Piece Piece)> pieces =
        [
            (from, BlackPiece(GrandLegionsPieces.Witness)),
            (rook, new Piece(new PieceId(2), GrandLegionsPieces.Rook, new SeatId(1))),
            .. isBesideOne ? [(beside, helper)] : (IEnumerable<(CellId, Piece)>)[],
        ];
        GameState state = BlackDeciding(rules, [.. pieces]);
        GameAction step = rules.LegalActions(state)
            .OfType<MoveAction>()
            .Single(move => move.From == from && move.To == to);

        // Act
        GameState after = rules.ApplyLegal(state, step).State;

        // Assert - Yellow's kingdom runs along the left edge, and its Rook is Black's after only with help
        Assert.Equal((0, new SeatId(owner)), (kingdom.Column, after.Position.PieceAt(rook)!.Owner));
    }

    [Theory]
    [InlineData("witness", "each enemy next to it", 1)]
    [InlineData("preacher", "each enemy next to it", 1)]
    [InlineData("pilgrim", "each enemy next to it", 1)]
    [InlineData("herald", "each enemy next to it", 1)]
    [InlineData("friar", "each enemy next to it", 1)]
    [InlineData("evangelist", "every unbroken line of", 2)]
    [InlineData("apostle", "every unbroken line of", 2)]
    public void GuideOf_WhenAConverter_TellsAndDrawsHowFarItsConversionReaches(
        string kind,
        string told,
        int converted
    )
    {
        // Arrange - the user's issue #740: the Witness converts "one piece at a time", the Evangelist a whole line;
        // the Witness's kin as the Witness (the user's report bf4f745c), the Pilgrim landing as the Knight does
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(kind));

        // Assert - told, the cells converted, and where it lands one of its own moves
        MoveDiagram converting = guide.Diagram.Alternates.Single(other => other.Name == "Converting").Diagram;
        Assert.Equal(
            (true, converted, true),
            (
                guide.SpecialPowers.Single().Contains(told, StringComparison.Ordinal),
                converting.Marks.Single(mark => mark.Mark == CellMark.Converted).Cells.Count,
                guide.Diagram.Moves.Contains(
                    converting.Marks.Single(mark => mark.Mark == CellMark.Lands).Cells.Single()
                )
            )
        );
    }

    [Theory]
    // the Herald, artillery since 2026-12-27, drawn converting as it lands beyond its screen, passing nothing
    [InlineData("herald", 0)]
    [InlineData("preacher", 1)]
    [InlineData("friar", 1)]
    [InlineData("pilgrim", 0)]
    public void GuideOf_WhenAConverterSlides_DrawsItsConversionAtTheEndOfASlide(string kind, int passed)
    {
        // Arrange - the user, 2026-12-26, of the Herald's card landing one step ahead: "poorly representing its
        // movement possibilities"; the Pilgrim leaps, passing nothing
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(kind));

        // Assert - the cells it slides past, each one it may move to
        MoveDiagram converting = guide.Diagram.Alternates.Single(other => other.Name == "Converting").Diagram;
        ImmutableList<int> past = converting.Marks.SingleOrDefault(mark => mark.Mark == CellMark.Trail)?.Cells ?? [];
        Assert.Equal((passed, true), (past.Count, past.All(guide.Diagram.Moves.Contains)));
    }

    [Theory]
    [InlineData("preacher", 2, 0)]
    [InlineData("pilgrim", 1, 1)]
    [InlineData("herald", 2, 0)]
    [InlineData("friar", 1, 1)]
    public void ApplyLegal_WhenAWitnessKinMovesToHoldEnemies_ConvertsOneNeverALineAndTakesNothing(
        string kind,
        int fromRow,
        int fromColumn
    )
    {
        // Arrange - the user's report bf4f745c: "at least one othello-piece for each class ... like the witness they
        // should only be able to convert immediately adjacent pieces". On the small board, Black's piece moves to a4
        // (from a3, or, the Pilgrim and the Friar, from b2 as the Knight leaps): Yellow's Rook on b4, Black's Minister
        // beyond on c4,
        // converted; Yellow's Knight on a5 and Pawn on a6, against the edge, a line of two, not converted
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        CellId from = new((fromRow * side) + fromColumn);
        CellId to = new(3 * side);
        CellId rook = new((3 * side) + 1);
        CellId knight = new(4 * side);
        CellId pawn = new(5 * side);
        SeatId black = new(0);
        SeatId yellow = new(1);
        GameState state = BlackDeciding(
            rules,
            (from, BlackPiece(new PieceKindId(kind))),
            (rook, new Piece(new PieceId(2), GrandLegionsPieces.Rook, yellow)),
            (new CellId((3 * side) + 2), new Piece(new PieceId(3), GrandLegionsPieces.Minister, black)),
            (knight, new Piece(new PieceId(4), GrandLegionsPieces.Knight, yellow)),
            (pawn, new Piece(new PieceId(5), GrandLegionsPieces.WesternPawn, yellow))
        );
        ImmutableList<MoveAction> moves =
            [.. rules.LegalActions(state).OfType<MoveAction>().Where(move => move.From == from)];

        // Act
        GameState after = rules.ApplyLegal(state, moves.Single(move => move.To == to)).State;

        // Assert - the Rook Black's, the Knight and Pawn still Yellow's, nothing taken (as many pieces as before,
        // with the one BlackDeciding adds), and no move onto an enemy
        Assert.Equal(
            (black, yellow, yellow, state.Position.Occupants.Count, false),
            (
                after.Position.PieceAt(rook)!.Owner,
                after.Position.PieceAt(knight)!.Owner,
                after.Position.PieceAt(pawn)!.Owner,
                after.Position.Occupants.Count,
                moves.Any(move => state.Position.PieceAt(move.To) is not null)
            )
        );
    }

    [Fact]
    public void GuideOf_WhenTheHerald_TellsAndDrawsItsHopAsArtillery()
    {
        // Arrange - the user, 2026-12-27: "Artillary must hop or it is not artillary!"; "Be sure to update the
        // Herald's card as well"
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(GrandLegionsPieces.Herald);

        // Assert - its card tells the hop beside the slide, and draws a piece to hop in each of the four directions
        Assert.Equal(
            (true, true, 4),
            (
                guide.Kind.Movement.Any(rule => MovementText.Of(rule, kind => kind.Value).StartsWith(
                    "Hops orthogonally",
                    StringComparison.Ordinal
                )),
                guide.Kind.Movement.Any(rule => MovementText.Of(rule, kind => kind.Value).StartsWith(
                    "Any distance orthogonally",
                    StringComparison.Ordinal
                )),
                guide.Diagram.Screens.Count
            )
        );
    }

    [Fact]
    public void ApplyLegal_WhenAHeraldHopsAScreen_LandsOnAnyEmptyCellBeyondAndConvertsWhatItSandwiches()
    {
        // Arrange - the user, 2026-12-27: "Artillary must hop or it is not artillary! And the conversion needs to be by
        // sandwiching a piece between another of its same colour". On the small board, Black's Herald on a1, its own
        // Pawn on a2 a screen; Yellow's Knight on a5 ending the line beyond; Yellow's Rook on b4, Black's Minister on
        // c4
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        CellId from = new(0);
        CellId screen = new(side);
        CellId to = new(3 * side);
        CellId rook = new((3 * side) + 1);
        CellId knight = new(4 * side);
        SeatId black = new(0);
        SeatId yellow = new(1);
        GameState state = BlackDeciding(
            rules,
            (from, BlackPiece(GrandLegionsPieces.Herald)),
            (screen, new Piece(new PieceId(2), GrandLegionsPieces.WesternPawn, black)),
            (rook, new Piece(new PieceId(3), GrandLegionsPieces.Rook, yellow)),
            (new CellId((3 * side) + 2), new Piece(new PieceId(4), GrandLegionsPieces.Minister, black)),
            (knight, new Piece(new PieceId(5), GrandLegionsPieces.Knight, yellow))
        );
        ImmutableHashSet<int> landings =
        [
            .. rules.LegalActions(state).OfType<MoveAction>()
                .Where(move => move.From == from && move.To.Value % side == 0)
                .Select(move => move.To.Value / side),
        ];

        // Act
        GameState after = rules.ApplyLegal(state, new MoveAction(black, from, to)).State;

        // Assert - over the Pawn to a3 or a4, neither onto the Pawn nor the Knight nor past it; the Rook converted
        Assert.Equal(
            (true, black, yellow),
            (landings.SetEquals([2, 3]), after.Position.PieceAt(rook)!.Owner, after.Position.PieceAt(knight)!.Owner)
        );
    }

    [Theory]
    [InlineData("man", false)]
    [InlineData("draughts-man", true)]
    public void LegalActions_WhenACheckerHasAnEnemyBehindIt_JumpsItBackwardOnlyIfOfDraughts(string kind, bool isOffered)
    {
        // Arrange - the user's issue #742: "Ordinary checker men should be permitted to capture enemy pieces both
        // forward and backward", "Ordinary movement remains forward-only"; then, 2026-12-23, one of each sort, the
        // Man (Draughts) jumping backward, the Man (Checkers) not. On the small board, Black's Man on c3,
        // Yellow's Rook behind it on b2, a1 empty beyond
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        CellId man = new((2 * side) + 2);
        CellId landing = new(0);
        GameState state = BlackDeciding(
            rules,
            (man, BlackPiece(new PieceKindId(kind))),
            (new CellId(side + 1), new Piece(new PieceId(2), GrandLegionsPieces.Rook, new SeatId(1)))
        );

        // Act
        ImmutableList<MoveAction> moves = [.. rules.LegalActions(state).OfType<MoveAction>().Where(m => m.From == man)];

        // Assert
        Assert.Equal(isOffered, moves.Any(move => move.To == landing));
    }

    [Theory]
    [InlineData("checkers-king", "7")]
    [InlineData("draughts-king", "7,21,28,35")]
    public void LegalActions_WhenAKingHasAnEnemyFarAlongItsDiagonal_FliesOverItOnlyIfOfDraughts(
        string kind,
        string expected
    )
    {
        // Arrange - the user's issue #742: "Checker kings should adopt the flying-king movement rules used in
        // International Draughts"; then, 2026-12-23, a King of each sort, the Draughts King flying, the Checkers King
        // stepping. On the small board, Black's King on a1, Yellow's Rook on c3, d4 to f6 empty
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        CellId king = new(0);
        GameState state = BlackDeciding(
            rules,
            (king, BlackPiece(new PieceKindId(kind))),
            (new CellId((2 * side) + 2), new Piece(new PieceId(2), GrandLegionsPieces.Rook, new SeatId(1)))
        );

        // Act
        IEnumerable<int> targets = rules.LegalActions(state)
            .OfType<MoveAction>()
            .Where(move => move.From == king)
            .Select(move => move.To.Value)
            .Order();

        // Assert
        Assert.Equal(expected, string.Join(',', targets));
    }

    [Fact]
    public void ApplyLegal_WhenADraughtsKingFliesOverAnEnemy_TakesItAndLandsWhereChosen()
    {
        // Arrange - as above: Black's Draughts King on a1 flies over Yellow's Rook on c3 to f6
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        CellId rook = new((2 * side) + 2);
        CellId landing = new((5 * side) + 5);
        GameState state = BlackDeciding(
            rules,
            (new CellId(0), BlackPiece(GrandLegionsPieces.DraughtsKing)),
            (rook, new Piece(new PieceId(2), GrandLegionsPieces.Rook, new SeatId(1)))
        );
        GameAction flight = rules.LegalActions(state)
            .OfType<MoveAction>()
            .Single(move => move.From == new CellId(0) && move.To == landing);

        // Act
        GameState after = rules.ApplyLegal(state, flight).State;

        // Assert
        Assert.Equal(
            (null, GrandLegionsPieces.DraughtsKing),
            (after.Position.PieceAt(rook)?.Kind, after.Position.PieceAt(landing)?.Kind)
        );
    }

    [Theory]
    [InlineData("free to step out", "")]
    [InlineData("every way out held", "2,3")]
    public void LegalActions_WhenTwoMenHoldARooksInnerDiagonalsOnTheEdge_CaptureItOnlyIfItCannotStepOut(
        string held,
        string expected
    )
    {
        // Arrange - the user's report 6387f69a, game b072d22e, action 233: Red's Turkish Man and Draughts Man on the
        // two diagonals of a Black Rook on the board's edge captured it in place, though the square beside it was
        // empty: it "was not hemmed in"; the user, 2026-12-25: "the checker pieces shouldn't be able to somehow trap
        // everyone". On the small board, 6 × 6, Yellow's Rook on f4, Black's Men on e5 and e3; f5, f3 and e4 empty,
        // or each held by a Black Pawn
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        SeatId black = new(0);
        ImmutableList<(CellId Cell, Piece Piece)> pawns = held == "every way out held"
            ?
            [
                (new CellId((4 * side) + 5), new Piece(new PieceId(4), GrandLegionsPieces.WesternPawn, black)),
                (new CellId((2 * side) + 5), new Piece(new PieceId(5), GrandLegionsPieces.WesternPawn, black)),
                (new CellId((3 * side) + 4), new Piece(new PieceId(6), GrandLegionsPieces.WesternPawn, black)),
            ]
            : [];
        GameState state = BlackDeciding(
            rules,
            [
                (new CellId((3 * side) + 5), new Piece(new PieceId(1), GrandLegionsPieces.Rook, new SeatId(1))),
                (new CellId((4 * side) + 4), new Piece(new PieceId(2), GrandLegionsPieces.Man, black)),
                (new CellId((2 * side) + 4), new Piece(new PieceId(3), GrandLegionsPieces.Man, black)),
                .. pawns,
            ]
        );

        // Act
        IEnumerable<CaptureAction> captures = rules.LegalActions(state).OfType<CaptureAction>();

        // Assert - the Men that may capture the Rook in place
        Assert.Equal(
            (held, expected),
            (held, string.Join(',', captures.Select(each => state.Position.PieceAt(each.Cell)!.Id.Value).Order()))
        );
    }

    [Theory]
    [InlineData("free to step out", "")]
    [InlineData("every way out held", "2,3,4,5")]
    public void LegalActions_WhenSwedesRingABishopOrthogonally_CaptureItOnlyIfItCannotStepOut(
        string held,
        string expected
    )
    {
        // Arrange - the user, 2026-12-25: "we need comparable rules for Tafl and Othello pieces which can do moveless
        // captures and conversions". On the small board, 6 × 6, Yellow's Bishop on d4, Black's Swedes on d3, d5, c4
        // and e4; its diagonals c3, e3, c5 and e5 empty, or each held by a Black Pawn
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        SeatId black = new(0);
        Piece Swede(int id) => new(new PieceId(id), GrandLegionsPieces.Swede, black);
        Piece Pawn(int id) => new(new PieceId(id), GrandLegionsPieces.WesternPawn, black);
        CellId At(int row, int column) => new((row * side) + column);
        ImmutableList<(CellId Cell, Piece Piece)> pawns = held == "every way out held"
            ? [(At(2, 2), Pawn(6)), (At(2, 4), Pawn(7)), (At(4, 2), Pawn(8)), (At(4, 4), Pawn(10))]
            : [];
        GameState state = BlackDeciding(
            rules,
            [
                (At(3, 3), new Piece(new PieceId(11), GrandLegionsPieces.Bishop, new SeatId(1))),
                (At(2, 3), Swede(2)),
                (At(4, 3), Swede(3)),
                (At(3, 2), Swede(4)),
                (At(3, 4), Swede(5)),
                .. pawns,
            ]
        );

        // Act
        IEnumerable<CaptureAction> captures = rules.LegalActions(state).OfType<CaptureAction>();

        // Assert - the Swedes that may capture the Bishop in place
        Assert.Equal(
            (held, expected),
            (held, string.Join(',', captures.Select(each => state.Position.PieceAt(each.Cell)!.Id.Value).Order()))
        );
    }

    private static Piece BlackPiece(PieceKindId kind) => new(new PieceId(1), kind, new SeatId(0));

    /// <summary>
    /// Black to decide, at the start of its turn, with only <paramref name="pieces"/> on the board, and Yellow's
    /// King on d2, on no throne and out of the way, so that the game goes on.
    /// </summary>
    private static GameState BlackDeciding(Chaturaji2027Rules rules, params (CellId Cell, Piece Piece)[] pieces)
    {
        Position yellow = Position.Empty.Place(
            new CellId(9),
            new Piece(new PieceId(9), GrandLegionsPieces.WesternKing, new SeatId(1))
        );
        return rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(0),
            Position = pieces.Aggregate(yellow, (board, placed) => board.Place(placed.Cell, placed.Piece)),
        };
    }

    [Theory]
    [InlineData("western-king", "Castles with its own Rook")]
    [InlineData("xiangqi-general", "Flying general: ")]
    [InlineData("janggi-general", "Face-off: ")]
    [InlineData("tafl-king", "Takes by custody, ")]
    [InlineData("evangelist", "Converts instead of taking: ")]
    [InlineData("missionary", "Converts instead of taking: ")]
    [InlineData("abbot", "Converts instead of taking: ")]
    [InlineData("apostle", "Converts instead of taking: ")]
    [InlineData("prophet", "Converts instead of taking: ")]
    public void GuideOf_WhenALeaderWithAPowerOfItsOwn_TellsItAsSpecialApartFromLeading(string leader, string power)
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(leader));

        // Assert
        Assert.Equal(
            ("Leader", "Leads its army", true),
            (
                guide.Class,
                guide.Powers.Single()[..14],
                guide.SpecialPowers[0].StartsWith(power, StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void GuideOf_WhenTheTaflKing_TellsItMayEscapeTheBoardFromItsFarCornerAndCaptureInPlaceOrthogonally()
    {
        // Arrange - custody first, then escape, then capture in place (the user's issue #741)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId("tafl-king"));

        // Assert
        Assert.Equal(
            [(false, false), (true, false), (false, true)],
            guide.SpecialPowers.Select(power => (
                power.StartsWith("Escape: ", StringComparison.Ordinal),
                power.StartsWith(
                    "Capture in place: takes a surrounded enemy without moving. Surrounded: every orthogonal "
                    + "neighbour",
                    StringComparison.Ordinal
                )
            ))
        );
    }

    [Fact]
    public void GuideOf_WhenTheMan_TellsItCapturesInPlaceOnEitherRingWithAnotherAtLeast()
    {
        // Arrange - the user's issue #742: "At least TWO friendly checker pieces must participate"; and, 2026-12-23,
        // "allow for encirclement which is orthogonal as well as diagonal", "maybe we should count other pieces if at
        // least 2 are checker pieces"
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(GrandLegionsPieces.Man);

        // Assert
        Assert.Contains(
            guide.SpecialPowers,
            power => power.StartsWith(
                "Capture in place: takes a surrounded enemy without moving. Surrounded: every diagonal neighbour, or "
                + "every orthogonal one, is the board's edge or a piece of your team, at least 2 of them Checkers "
                + "pieces.",
                StringComparison.Ordinal
            )
            && power.EndsWith(
                "Each piece captures so once a turn at most. Not an enemy that could move to an empty square next to "
                + "it.",
                StringComparison.Ordinal
            )
        );
    }

    [Theory]
    [InlineData("man")]
    [InlineData("draughts-man")]
    [InlineData("draughts-king")]
    public void GuideOf_WhenACheckersPiece_TellsItCapturesInPlaceAsTheManDoes(string kind)
    {
        // Arrange - the Draughts pieces (2026-12-23) are Checkers pieces, so they hem in and capture as the Man does
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(kind));

        // Assert
        Assert.Contains(
            guide.SpecialPowers,
            power => power.StartsWith(
                "Capture in place: takes a surrounded enemy without moving. Surrounded: every diagonal neighbour",
                StringComparison.Ordinal
            )
        );
    }

    [Theory]
    [InlineData("man", "checkers-king,draughts-king")]
    [InlineData("draughts-man", "checkers-king,draughts-king")]
    [InlineData("turkish-man", "turkish-king")]
    public void LegalActions_WhenAManReachesTheLastRow_OffersTheKingsMovingAsItDoes(string kind, string expected)
    {
        // Arrange - the user, 2026-12-23: "Standard Man and Backward-Capturing Man, when eligible for promotion to King
        // can be promoted to either King"; but the Turkish ones apart, "like going from janitor to CEO". On the small
        // board, Black's Man (Black facing up) on a8, its last row
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        int side = QuickGame.Small.Width;
        CellId last = new((side - 1) * side);
        GameState state = BlackDeciding(rules, (last, BlackPiece(new PieceKindId(kind))));

        // Act
        string kings = string.Join(
            ',',
            rules.LegalActions(state)
                .OfType<PromoteOwnAction>()
                .Where(promote => promote.Cell == last)
                .Select(promote => promote.Becomes.Value)
                .Order(StringComparer.Ordinal)
        );

        // Assert
        Assert.Equal(expected, kings);
    }

    [Theory]
    [InlineData("xiangqi-elephant", "20,24", 5)]
    [InlineData("alfil", "20,24,56,60", null)]
    public void GuideOf_WhenARiverMayHoldThePieceBack_DrawsTheRiverJustAheadAndNothingAcrossIt(
        string elephant,
        string cells,
        int? riverRow
    )
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(elephant)).Diagram;

        // Assert
        Assert.Equal(
            (cells, cells, riverRow),
            (string.Join(",", diagram.Moves), string.Join(",", diagram.Captures), diagram.RiverRow)
        );
    }

    [Theory]
    [InlineData("janggi-guard", "30,31,32,39,41,48,49,50", "30,31,32,39,40,41,48,49,50")]
    [InlineData("janggi-soldier", "39,41,48,49,50", "30,31,32,39,40,41,48,49,50")]
    [InlineData("minister", "31,39,41,49", "")]
    public void GuideOf_WhenThePieceStepsAlongPalaceLines_DrawsItOnTheThroneOfAPalaceSteppingAndTakingAlongThem(
        string kind,
        string reached,
        string palace
    )
    {
        // Arrange - the diagram is 9 cells square, its centre 40; the palace about it, 30 to 50
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(kind)).Diagram;

        // Assert
        Assert.Equal(
            (reached, reached, palace),
            (string.Join(",", diagram.Moves), string.Join(",", diagram.Captures), string.Join(",", diagram.Palace))
        );
    }

    [Fact]
    public void GuideOf_TheShogiPawn_TakesStraightAheadAsItMovesAndIsNotSaidToBeBlockedThere()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(GrandLegionsPieces.ShogiPawn);

        // Assert - one square ahead, 49, to move and to take
        Assert.Equal(
            ("49", "49", 0),
            (string.Join(",", guide.Diagram.Moves), string.Join(",", guide.Diagram.Captures), guide.Restrictions.Count)
        );
    }

    [Theory]
    [InlineData("man", "48,50", "48,50,64,70", "56,60,72,80")]
    [InlineData("draughts-man", "48,50", "10,16,30,32,48,50,64,70", "0,8,20,24,56,60,72,80")]
    [InlineData("checkers-king", "30,32,48,50", "10,16,30,32,48,50,64,70", "0,8,20,24,56,60,72,80")]
    [InlineData(
        "draughts-king",
        "0,8,10,16,20,24,30,32,48,50,56,60,64,70,72,80",
        "10,16,20,24,30,32,48,50,56,60,64,70",
        "0,8,20,24,56,60,72,80"
    )]
    [InlineData("turkish-man", "39,41,49", "37,39,41,43,49,67", "36,38,42,44,58,76")]
    [InlineData(
        "turkish-king",
        "4,13,22,31,36,37,38,39,41,42,43,44,49,58,67,76",
        "13,22,31,37,38,39,41,42,43,49,58,67",
        "4,22,36,38,42,44,58,76"
    )]
    [InlineData("western-king", "30,31,32,39,41,48,49,50", "30,31,32,39,41,48,49,50", "")]
    public void GuideOf_WhenAKindJumps_DrawsItLandingBeyondEachPieceItTakesAndJumpingOnAgain(
        string kind,
        string moves,
        string captures,
        string jumps
    )
    {
        // Arrange - from the centre, 40: the Checkers Man steps and jumps diagonally forward only; the Draughts Man
        // steps diagonally forward only, but jumps every way diagonally; the Checkers King steps and jumps every way
        // diagonally; the Draughts King slides and flies every way diagonally (the user's issue #742; apart since
        // 2026-12-23), taking a piece one, two or three squares out; the Turkish Man steps and jumps straight forward
        // or sideways, never back, and the Turkish King slides and flies every way orthogonally (2026-12-23); an enemy
        // one and three squares out along each line it jumps; the Western King never jumps
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(kind)).Diagram;

        // Assert
        Assert.Equal(
            (moves, captures, jumps),
            (
                string.Join(",", diagram.Moves),
                string.Join(",", diagram.Captures),
                string.Join(",", diagram.Jumps)
            )
        );
    }

    [Theory]
    [InlineData("chancellor", "21,23,29,33,47,51,57,59")]
    [InlineData("dragon-horse", "")]
    [InlineData("xiangqi-horse", "")]
    [InlineData("alfil", "20,24,56,60")]
    public void GuideOf_WhenAKindLeapsFartherThanTheNextSquare_SaysWhichSquaresItLeapsToRatherThanSlides(
        string kind,
        string leaps
    )
    {
        // Arrange - the Chancellor slides as a Rook, and leaps as a Knight; the Dragon Horse slides as a Bishop and
        // steps as a King; the Xiangqi Horse's leaps a piece blocks; the Alfil leaps two squares diagonally
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(kind)).Diagram;

        // Assert
        Assert.Equal(leaps, string.Join(",", diagram.Leaps));
    }

    [Theory]
    [InlineData("xiangqi-horse", "39,49", "29,47,57,59")]
    [InlineData("xiangqi-elephant", "30,32", "20,24")]
    [InlineData("rook", "39,49", "36,37,38,58,67,76")]
    [InlineData("alfil", "", "")]
    [InlineData("western-king", "", "")]
    public void GuideOf_WhenPiecesInItsWayStopAKind_PutsThemWhereTheyStopItMostAndSaysWhatTheyStop(
        string kind,
        string obstacles,
        string obstructed
    )
    {
        // Arrange - from the centre, 40: the Xiangqi Horse's legs, the foremost first, then the leftmost; the Xiangqi
        // Elephant's eyes short of the river; the Rook's slides; the Alfil leaps over anything, the King only steps.
        // Each captures where it moves, and is stopped capturing as moving (the user's report of 2026-11-19)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(kind)).Diagram;

        // Assert
        Assert.Equal(
            (obstacles, obstructed, obstacles, obstructed),
            (
                string.Join(",", diagram.Obstacles),
                string.Join(",", diagram.Obstructed),
                string.Join(",", diagram.CaptureObstacles),
                string.Join(",", diagram.CaptureObstructed)
            )
        );
    }

    [Fact]
    public void GuideOf_WhenAKindStepsSidewaysOnlyAcrossARiver_DrawsItOnItsOwnSideAndAcross()
    {
        // Arrange - the Xiangqi Soldier, from the centre, 40: forward to 49; once across a river, to 39 and 41 too
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(GrandLegionsPieces.XiangqiSoldier).Diagram;

        // Assert
        NamedDiagram across = Assert.Single(diagram.Alternates, alternate => alternate.Name == "Across a river");
        Assert.Equal(
            ("49", "49", "Across a river", "39,41,49", "39,41,49"),
            (
                string.Join(",", diagram.Moves),
                string.Join(",", diagram.Captures),
                across.Name,
                string.Join(",", across.Diagram.Moves),
                string.Join(",", across.Diagram.Captures)
            )
        );
    }

    [Theory]
    [InlineData(0, "Throne in a corner", "39,41,49,50", 9)]
    [InlineData(1, "Throne on a side", "39,41,48,49,50", 9)]
    public void GuideOf_WhenAKindStepsAlongAPalacesLines_DrawsItOnAThroneOffItsPalacesCentreToo(
        int index,
        string name,
        string moves,
        int cells
    )
    {
        // Arrange - the Janggi Soldier on its throne, 40, in its palace's back left corner, or the middle of its back
        // side (the user's words of 2026-11-20 and 2026-12-02: a throne off the palace's centre, its lines running
        // otherwise)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(GrandLegionsPieces.JanggiSoldier).Diagram;

        // Assert - forward, sideways, and along the lines ahead from the throne
        NamedDiagram drawn = diagram.Alternates[index];
        Assert.Equal(
            (name, moves, 40, true, cells),
            (
                drawn.Name,
                string.Join(",", drawn.Diagram.Moves),
                drawn.Diagram.Throne,
                drawn.Diagram.IsPalaceLined,
                drawn.Diagram.Palace.Count
            )
        );
    }

    [Fact]
    public void GuideOf_WhenAPalaceHoldsAKind_DrawsItInItsPalaceUnlinedAndItsFlyingGeneralOutOfIt()
    {
        // Arrange - the Xiangqi General steps orthogonally, in its palace; its flying general takes a leader on 76
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(GrandLegionsPieces.XiangqiGeneral).Diagram;

        // Assert - and no open board to switch to: out of its palace only by its power (the user's report of
        // 2026-11-19: outside the palace is the exception, not a toggle)
        NamedDiagram flying = Assert.Single(diagram.Alternates);
        Assert.Equal(
            (true, "31,39,41,49", false, 9, "Flying general", 76, "76", 9),
            (
                diagram.Elsewhere is null,
                string.Join(",", diagram.Moves),
                diagram.IsPalaceLined,
                diagram.Palace.Count,
                flying.Name,
                flying.Diagram.Example?.To,
                string.Join(",", flying.Diagram.Example?.Taken ?? []),
                flying.Diagram.Palace.Count
            )
        );
    }

    [Theory]
    [InlineData("western-pawn", "First move,En passant,Swap")]
    [InlineData("western-king", "Castling")]
    [InlineData("janggi-general", "Throne in a corner,Throne on a side,Face-off")]
    [InlineData("evangelist", "Converting")]
    [InlineData("witness", "Converting")]
    [InlineData("tafl-king", "Escape,Berserk")]
    [InlineData("swede", "Berserk")]
    [InlineData("knight", "")]
    [InlineData("man", "Chain of jumps")]
    [InlineData("checkers-king", "Chain of jumps")]
    public void GuideOf_WhenAKindHasSpecialPowers_DrawsEachAtWork(string kind, string names)
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(kind)).Diagram;

        // Assert - each told, its cells marked
        Assert.Equal(
            (names, true),
            (
                string.Join(",", diagram.Alternates.Select(other => other.Name)),
                diagram.Alternates
                    .Where(other => other.Diagram.Told is not null)
                    .All(other => !other.Diagram.Marks.IsEmpty)
            )
        );
    }

    [Theory]
    [InlineData("turkish-man", 58, "49,57", 56)]
    [InlineData("turkish-king", 58, "49,57", 56)]
    [InlineData("man", 56, "48,66", 76)]
    [InlineData("draughts-man", 56, "48,66", 76)]
    public void GuideOf_WhenAKindJumps_DrawsItsChainAlongTheWaysItJumps(string kind, int via, string taken, int to)
    {
        // Arrange - the user's report e042adc7 (#786): the Turkish Man's card drew the diagonal jumps of the other
        // Checkers pieces, and the second jump landed where no line ran through the piece it took
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PlayedExample? chain = rules.GuideOf(new PieceKindId(kind)).Diagram.Alternates
            .Single(other => other.Name == "Chain of jumps")
            .Diagram.Example;

        // Assert - straight ahead and then to the left for the Turkish pieces, ahead to the left and then to the right
        // for the diagonal ones, each piece taken halfway along its jump
        Assert.Equal(((int?)via, taken, (int?)to), (chain?.Via, string.Join(",", chain?.Taken ?? []), chain?.To));
    }

    [Theory]
    [InlineData("western-pawn", false)]
    [InlineData("shogi-pawn", true)]
    public void IsMercenary_WhileTheArmiesAreDrafted_JudgesEachPieceByItsOwnKind(string kind, bool expected)
    {
        // Arrange - a piece drafted under the id that a Shogi piece has as the rules set the board: judged by the
        // ruleset's start, every one of them was a mercenary (the user's report of 2026-11-29)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        GameState drafting = rules.Drafted(
            rules.Deal(rules.CreateInitialState(), 5),
            5
        );
        KeyValuePair<CellId, Piece> shogi = rules.CreateInitialState().Position.Occupants
            .First(occupant => rules.GuideOf(occupant.Value.Kind).IsMercenary);
        Piece drafted = shogi.Value with { Kind = new PieceKindId(kind) };
        GameState state = drafting with { Position = drafting.Position.Place(shogi.Key, drafted) };

        // Act
        bool isMercenary = rules.IsMercenary(state, drafted);

        // Assert
        Assert.Equal(expected, isMercenary);
    }

    [Fact]
    public void GuideOf_WhenAKindIsAMercenary_SaysSoApartFromItsPowers()
    {
        // Arrange - Shogi's pieces are mercenaries
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(GrandLegionsPieces.ShogiPawn);

        // Assert
        Assert.Equal(
            (true, false),
            (guide.IsMercenary, guide.SpecialPowers.Any(power => power.Contains("ercenary", StringComparison.Ordinal)))
        );
    }

    [Theory]
    [InlineData("tafl-king")]
    [InlineData("swede")]
    public void GuideOf_WhenAKindMayGoBerserk_SaysSoAmongItsDrawbacksNotItsPowers(string kind)
    {
        // Arrange - going berserk helps no one use it (the user's word of 2026-11-19)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceGuide guide = rules.GuideOf(new PieceKindId(kind));

        // Assert
        Assert.Equal(
            (true, false),
            (
                guide.Drawbacks.Any(drawback => drawback.StartsWith("Berserk", StringComparison.Ordinal)),
                guide.SpecialPowers.Any(power => power.Contains("Berserk", StringComparison.Ordinal))
            )
        );
    }

    [Theory]
    [InlineData("xiangqi-cannon")]
    [InlineData("grasshopper")]
    [InlineData("xiangqi-horse")]
    public void GuideOf_WhenPiecesInItsWayStopAKindsCaptures_PutsThemThereForItsCaptures(string kind)
    {
        // Arrange - a hopper's capture stopped by a piece where it would land, or between it and its screen; a Xiangqi
        // Horse's, by a piece on its leg (the user's reports of 2026-11-19)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(kind)).Diagram;

        // Assert
        Assert.Equal((false, false), (diagram.CaptureObstacles.IsEmpty, diagram.CaptureObstructed.IsEmpty));
    }

    [Theory]
    [InlineData("tafl-king", 58, 67, 76)]
    [InlineData("swede", 58, 67, 76)]
    public void GuideOf_WhenAKindTakesByCustody_DrawsACaptureWithThePieceThatHoldsTheEnemyBeyond(
        string kind,
        int landing,
        int taken,
        int partner
    )
    {
        // Arrange - from the centre, 40, it slides two squares forward, next to the enemy, its partner beyond
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(kind)).Diagram;

        // Assert - and gone berserk, drawn apart: an enemy on its throne, a piece of its own side taken with an enemy
        // (the user's report of 2026-11-19: berserk only seemed to repeat its capture)
        MoveDiagram berserk = diagram.Alternates.Single(other => other.Name == "Berserk").Diagram;
        Assert.Equal(
            (new CustodyExample(landing, taken, partner), "13", "67", "67,59"),
            (
                diagram.Custody,
                string.Join(",", berserk.Marks.Single(mark => mark.Mark == CellMark.OnThrone).Cells),
                string.Join(",", berserk.Marks.Single(mark => mark.Mark == CellMark.TakenFriend).Cells),
                string.Join(",", berserk.Example?.Taken ?? [])
            )
        );
    }

    [Fact]
    public void GuideOf_WhenARiverHoldsAKindBack_DrawsItOnAnOpenBoardToo()
    {
        // Arrange - the Xiangqi Elephant leaps two squares diagonally, never across its river
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(GrandLegionsPieces.XiangqiElephant).Diagram;

        // Assert - by the river, only back; on an open board, every way
        MoveDiagram open = Assert.IsType<MoveDiagram>(diagram.Elsewhere);
        Assert.Equal(
            ("20,24", true, "20,24,56,60", false, "48,50"),
            (
                string.Join(",", diagram.Moves),
                diagram.RiverRow is not null,
                string.Join(",", open.Moves),
                open.RiverRow is not null,
                string.Join(",", open.Obstacles)
            )
        );
    }

    [Theory]
    [InlineData("janggi-soldier", 0)]
    [InlineData("janggi-guard", null)]
    public void GuideOf_WhenAKindStepsAlongAPalacesLines_DrawsItOnAnOpenBoardTooUnlessItsPalaceHoldsIt(
        string kind,
        int? openPalace
    )
    {
        // Arrange - the Janggi Soldier goes anywhere; the Guard, its palace holds (the user's report of 2026-11-19)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(kind)).Diagram;

        // Assert - in its palace, and out of any, if it may leave
        Assert.Equal((9, openPalace), (diagram.Palace.Count, diagram.Elsewhere?.Palace.Count));
    }

    [Fact]
    public void Deal_WhenAWideKingdomIsDealtPalaces_PlacesThemAnywhereTheThroneAndHeldPiecesIn()
    {
        // Arrange - kingdoms 18 x 6, Black's along the bottom of a 26 x 26 board (the user's words of 2026-11-19: a
        // palace need not stand against any edge of the board; the palace placed, then the throne in it)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.CustomOf(new BoardSize(26, 26, 18, 6))!);
        SeatId black = new(0);

        // Act
        ImmutableList<GameState> dealt =
        [
            .. Enumerable.Range(0, 30).Select(seed =>
                rules.Deal(
                    rules.CreateInitialState(),
                    seed,
                    dealsPalaces: true,
                    dealsPalacePieces: true
                )
            ),
        ];

        // Assert - some of Black's palaces off the board's edge; every throne and piece a palace holds in its palace
        Assert.Equal(
            (true, true),
            (
                dealt.Any(state => state.Palaces![black].All(cell => cell.Value / 26 > 0 && cell.Value % 26 > 0)),
                dealt.All(state => state.Palaces!.All(palace => IsHeldIn(state, palace.Key, palace.Value)))
            )
        );
    }

    [Fact]
    public void Deal_WhenTheCreatorChoseTheRivers_DealsEveryGameOnThem()
    {
        // Arrange - rivers quartering the board, around the kingdoms (asked 2026-11-19)
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Medium);
        int mask = rules.TerrainAxes.Aggregate(0, (all, axis) => all | axis.Mask);
        int quartered = rules.TerrainAxes[0].Options.Single(option => option.Name.Contains("Quarter")).Value;
        int around = rules.TerrainAxes[1].Options.Single(option => option.Name.Contains("Around")).Value;

        // Act
        ImmutableList<int> terrains =
        [
            .. Enumerable.Range(0, 10).Select(seed =>
                rules.Deal(
                    rules.CreateInitialState(),
                    seed,
                    dealsTerrain: true,
                    terrain: new TerrainChoice(mask, quartered | around)
                ).Terrain
            ),
        ];

        // Assert
        Assert.All(
            terrains,
            terrain => Assert.Equal(
                (Rivers.Both, RiverCourse.AroundKingdoms),
                (QuickTerrain.RiversOf(terrain), QuickTerrain.CourseOf(terrain))
            )
        );
    }

    /// <summary>Whether <paramref name="seat"/>'s throne and every piece of its a palace confines are in it.</summary>
    private static bool IsHeldIn(GameState state, SeatId seat, ImmutableList<CellId> palace) =>
        palace.Contains(state.Thrones![seat])
        && state.Position.Occupants
            .Where(placed => placed.Value.Owner == seat && PalaceConfinement.Confined.Contains(placed.Value.Kind))
            .All(placed => palace.Contains(placed.Key));

    [Fact]
    public void GuideOf_WhenNeitherRiverNorPalaceHoldsAKind_DrawsItOnAnOpenBoardAlone()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(GrandLegionsPieces.Rook).Diagram;

        // Assert
        Assert.Null(diagram.Elsewhere);
    }

    [Theory]
    [InlineData("xiangqi-cannon", "31,39,41,49", "4,13,36,37,43,44,67,76", "22,38,42,58")]
    [InlineData(
        "grasshopper",
        "10,13,16,37,43,64,67,70",
        "10,13,16,37,43,64,67,70",
        "20,22,24,38,42,56,58,60"
    )]
    // in a corner of its palace, the throne beside it to hop too, landing in the far corner, 60 (the user's report of
    // 2026-12-20, 294d109a: on the throne, its palace drawn no different from an open board)
    [InlineData("janggi-cannon", "4,13,36,37,43,44,60,67,76", "4,13,36,37,43,44,60,67,76", "50,22,38,42,58")]
    public void GuideOf_WhenAPieceHops_DrawsItWithAPieceToHopTwoSquaresOutOnEachLine(
        string hopper,
        string moves,
        string captures,
        string screens
    )
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        MoveDiagram diagram = rules.GuideOf(new PieceKindId(hopper)).Diagram;

        // Assert
        Assert.Equal(
            (moves, captures, screens),
            (string.Join(",", diagram.Moves), string.Join(",", diagram.Captures), string.Join(",", diagram.Screens))
        );
    }

    [Fact]
    public void ClearLead_WhenAsked_IsTenTimesChaturajis()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Large);

        // Act
        int clear = rules.ClearLead;

        // Assert
        Assert.Equal(100, clear);
    }

    [Fact]
    public void Guides_WhenRead_TellOfEveryPieceOfTheCatalogue()
    {
        // Arrange - nothing beyond the guides

        // Act
        ImmutableList<GrandPiece> untold =
            [.. GrandLegionsPieces.Catalogue.Where(piece => !GrandLegionsRules.Guides.ContainsKey(piece.Id))];

        // Assert
        Assert.Empty(untold);
    }

    [Fact]
    public void MarkOf_WhenAsked_IsThePiecesSymbolAndLetters()
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);

        // Act
        PieceMark? mark = rules.MarkOf(GrandLegionsPieces.MakrukPawn);

        // Assert
        Assert.Equal(new PieceMark("pawn", "M") { Class = "infantry" }, mark);
    }

    [Theory]
    [InlineData("grand-legions-small")]
    [InlineData("grand-legions-medium")]
    [InlineData("grand-legions-large")]
    public void Apply_WhenTheFirstSeatWinsTheRollOffOnASix_MayMoveInfantryOrItsLeader(string id)
    {
        // Arrange
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == id);
        GameState state = rules.CreateInitialState();

        // Act
        GameState opened = OpeningSix.Aggregate(
            state,
            (rolled, value) => rules.Apply(rolled, new DiceAction(rolled.DecidingSeat!.Value, [value])).State
        );

        // Assert
        ImmutableList<MoveAction> moves = [.. rules.LegalActions(opened).OfType<MoveAction>()];
        Assert.Equal(new SeatId(0), opened.DecidingSeat);
        Assert.NotEmpty(moves);
        Assert.All(
            moves,
            move => Assert.Contains(
                GrandLegionsPieces.ById[opened.Position.PieceAt(move.From)!.Kind].Class,
                new[] { PieceClass.Infantry, PieceClass.Leader }
            )
        );
    }

    [Theory]
    [InlineData("grand-legions-small")]
    [InlineData("grand-legions-medium")]
    [InlineData("grand-legions-large")]
    public void Apply_WhenPlayedOutByAnyLegalAction_EndsTheGame(string id)
    {
        // Arrange - dealt, then dice and choices alike at random, the same each run
        Chaturaji2027Rules rules = GrandLegionsRules.Quick.Single(quick => quick.Id == id);
        GameState state = rules.Deal(rules.CreateInitialState(), 2027);
        Random random = new(2027);

        // Act
        for (int step = 0; step < 20_000 && state.Outcome is null; step++)
        {
            ImmutableList<GameAction> legal = rules.LegalActions(state);
            GameAction action = state.AwaitedDice is { } dice
                ? new DiceAction(
                    state.DecidingSeat!.Value,
                    [.. Enumerable.Range(0, dice.Count).Select(_ => random.Next(1, dice.Sides + 1))]
                )
                : legal[random.Next(legal.Count)];
            state = rules.Apply(state, action).State;
        }

        // Assert
        Assert.NotNull(state.Outcome);
    }

    [Fact]
    public void DiceOf_WhenTheDiceNameClasses_LetsEveryPieceOfThemMove()
    {
        // Arrange - nothing beyond the six-sided dice

        // Act
        DiceProfile dice = GrandLegionsRules.DiceOf(ClassDice.SixSided);

        // Assert
        Assert.Equal(
            (6, 4),
            (dice.Sides, dice.KindsOf(1).Count)
        );
        Assert.Contains(GrandLegionsPieces.Grasshopper, dice.KindsOf(1));
        Assert.Contains(GrandLegionsPieces.Herald, dice.KindsOf(1));
        Assert.Contains(GrandLegionsPieces.WesternKing, dice.KindsOf(6));
    }
}
