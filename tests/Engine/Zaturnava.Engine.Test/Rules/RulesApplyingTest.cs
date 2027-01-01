using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Test.Rules;

public sealed class RulesApplyingTest
{
    private static readonly SeatId Seat = new(0);

    [Fact]
    public void Game_WhenTheRulesetSaysNoOther_IsItsOwnAtNoSizeAndNoPreview()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        (string Id, string Name, string? Size, bool IsPreview) game = GameOf(rules);

        // Assert
        Assert.Equal(("solo", "Solo", null, false), game);
    }

    [Fact]
    public void MarkOf_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        PieceMark? mark = MarkOf(rules, new PieceKindId("pawn"));

        // Assert
        Assert.Null(mark);
    }

    [Fact]
    public void Kinds_WhenTheRulesetSaysNoOther_AreNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        ImmutableList<PieceKindId> kinds = KindsOf(rules);

        // Assert
        Assert.Empty(kinds);
    }

    [Fact]
    public void ClearLead_WhenTheRulesetSaysNoOther_IsChaturajis()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        int clear = ClearLeadOf(rules);

        // Assert
        Assert.Equal(10, clear);
    }

    [Fact]
    public void GuideOf_WhenTheRulesetSaysNoOther_TellsNothingButTheKind()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        PieceGuide guide = GuideOf(rules, new PieceKindId("pawn"));

        // Assert
        Assert.Equal(
            ("pawn", 0, (string?)null, 0, 0),
            (guide.Kind.Id.Value, guide.Kind.Movement.Count, guide.Class, guide.Powers.Count, guide.Restrictions.Count)
        );
    }

    [Fact]
    public void MovesPerTurn_WhenTheRulesetSaysNoOther_IsOne()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        double moves = MovesPerTurnOf(rules, new PieceKindId("pawn"));

        // Assert
        Assert.Equal(1, moves);
    }

    [Fact]
    public void TwiceChance_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        double twice = TwiceChanceOf(rules, new PieceKindId("pawn"));

        // Assert
        Assert.Equal(0, twice);
    }

    [Fact]
    public void TurnRoll_WhenTheRulesetSaysNoOther_IsNoDiceAndNoFalls()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        TurnRoll roll = TurnRollOf(rules);

        // Assert
        Assert.Equal((TurnRoll.None, 0), (roll, roll.Falls.Count()));
    }

    [Fact]
    public void Falls_WhenTwoDiceOfTwoFacesAreRolled_AreTheFourWaysTheyFall()
    {
        // Arrange
        PieceKindId pawn = new("pawn");
        PieceKindId rook = new("rook");
        TurnRoll roll = new(2, [[pawn], [rook]]);

        // Act
        ImmutableList<string> falls =
        [
            .. roll.Falls.Select(fall => string.Join('+', fall.Select(face => face.Single().Value))),
        ];

        // Assert
        Assert.Equal(["pawn+pawn", "pawn+rook", "rook+pawn", "rook+rook"], falls);
    }

    [Fact]
    public void DoublesChance_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        double doubles = DoublesChanceOf(rules, new PieceKindId("pawn"));

        // Assert
        Assert.Equal(0, doubles);
    }

    [Fact]
    public void IsArtillery_WhenTheRulesetSaysNoOther_IsNever()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        bool isArtillery = IsArtilleryOf(rules, new PieceKindId("pawn"));

        // Assert
        Assert.False(isArtillery);
    }

    [Fact]
    public void IsMercenary_WhenTheRulesetSaysNoOther_IsNever()
    {
        // Arrange
        OneSizeRules rules = new();
        Piece piece = new(new PieceId(1), new PieceKindId("pawn"), new SeatId(0));

        // Act
        bool isMercenary = IsMercenaryOf(rules, OneSizeRules.State, piece);

        // Assert
        Assert.False(isMercenary);
    }

    [Fact]
    public void HireCostOf_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange
        OneSizeRules rules = new();
        Piece piece = new(new PieceId(1), new PieceKindId("pawn"), new SeatId(0));

        // Act
        int? cost = HireCostOf(rules, OneSizeRules.State, piece);

        // Assert
        Assert.Null(cost);
    }

    [Fact]
    public void DiagramAt_WhenTheRulesetSaysNoOther_DrawsNothingButWhatItsKindsTell()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        MoveDiagram? diagram = DiagramAt(rules, OneSizeRules.State, new CellId(0));

        // Assert
        Assert.Null(diagram);
    }

    [Fact]
    public void LiftedDiagramAt_WhenTheRulesetSaysNoOther_DrawsNothing()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        MoveDiagram? diagram = LiftedDiagramAt(rules, OneSizeRules.State, new CellId(0));

        // Assert
        Assert.Null(diagram);
    }

    [Fact]
    public void BlockadesAt_WhenTheRulesetSaysNoOther_AreNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        Blockades blockades = BlockadesAt(rules, OneSizeRules.State, new CellId(0));

        // Assert
        Assert.Same(Blockades.None, blockades);
    }

    [Fact]
    public void FacingAt_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        Direction? facing = FacingAt(rules, OneSizeRules.State, new CellId(0));

        // Assert
        Assert.Null(facing);
    }

    [Fact]
    public void EffectsAt_WhenTheRulesetSaysNoOther_AreNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        MoveEffects effects = EffectsAt(rules, OneSizeRules.State, new CellId(0), [new CellId(1)]);

        // Assert
        Assert.Same(MoveEffects.None, effects);
    }

    [Fact]
    public void TakesFromAfar_WhenTheRulesetSaysNoOther_IsFalse()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        bool afar = TakesFromAfar(rules, OneSizeRules.State);

        // Assert
        Assert.False(afar);
    }

    [Fact]
    public void LinesOfAndTerrainOf_WhenTheRulesetSaysNoOther_AreNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        (int Lines, string? Terrain) board = BoardOf(rules, OneSizeRules.State);

        // Assert
        Assert.Equal((0, null), board);
    }

    [Fact]
    public void Defection_WhenTheRulesetSaysNoOther_IsNeverCounted()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        (int? Turns, SeatId? Host) defection = DefectionOf(rules, OneSizeRules.State);

        // Assert
        Assert.Equal((null, null), defection);
    }

    [Fact]
    public void Families_WhenTheRulesetSaysNoOther_AreThoseItsGuidesTell()
    {
        // Arrange - a Shogi Pawn, a fairy Horse that Othello plays too, and a kind whose guide tells no game
        ToldRules rules = new();

        // Act
        ImmutableHashSet<string> families = FamiliesOf(rules);

        // Assert
        Assert.Equal(["Fairy", "Othello", "Shogi"], families.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Deal_WhenTheRulesetSaysNoOther_DealsNothingAndLeavesTheGameAsItIs()
    {
        // Arrange
        OneSizeRules rules = new();
        GameState initial = OneSizeRules.State;

        // Act
        (bool IsDealt, GameState Dealt, int Axes) dealt = DealOf(rules, initial);

        // Assert
        Assert.Equal((false, initial, 0), dealt);
    }

    [Theory]
    [InlineData(0b101, 0b100, 0b000, 0b001)]
    [InlineData(0b011, 0b110, 0b111, 0b111)]
    [InlineData(0b100, 0b100, 0b100, 0b100)]
    public void Applied_WhenSomeOfTheTerrainIsChosen_SetsThoseBitsAsChosenAndKeepsTheRestDealt(
        int dealt,
        int mask,
        int value,
        int expected
    )
    {
        // Arrange
        TerrainChoice choice = new(mask, value);

        // Act
        int terrain = choice.Applied(dealt);

        // Assert
        Assert.Equal(expected, terrain);
    }

    [Fact]
    public void WithoutDice_WhenTheRulesetSaysNoOther_HasNoDiceAndOnlySaysTheGameIsWithoutThem()
    {
        // Arrange
        OneSizeRules rules = new();
        GameState initial = OneSizeRules.State;

        // Act
        (bool HasDice, GameState Without, int? IdleRounds, int? QuietRounds) dice = WithoutDiceOf(rules, initial);

        // Assert
        Assert.Equal((false, initial with { AreDiceOff = true }, null as int?, null as int?), dice);
    }

    [Fact]
    public void StartRows_WhenTheRulesetSaysNoOther_AreNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        int? rows = StartRowsOf(rules);

        // Assert
        Assert.Null(rows);
    }

    private static int? StartRowsOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.StartRows;

    [Fact]
    public void HasFaceOff_WhenTheRulesetSaysNoOther_IsFalse()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        bool hasFaceOff = HasFaceOffOf(rules);

        // Assert
        Assert.False(hasFaceOff);
    }

    private static bool HasFaceOffOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.HasFaceOff;

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void ThronesOf_WhenTheGameWasOrWasNotDealtItsOwn_IsItsOwnElseTheRulesets(bool isDealt, int expected)
    {
        // Arrange - the ruleset's throne is cell 0; the game's own, if dealt, cell 2
        OneSizeRules rules = new();
        GameState state = isDealt
            ? OneSizeRules.State with { Thrones = ImmutableDictionary<SeatId, CellId>.Empty.Add(Seat, new CellId(2)) }
            : OneSizeRules.State;

        // Act
        ImmutableDictionary<SeatId, CellId> thrones = ThronesOf(rules, state);

        // Assert
        Assert.Equal(expected, thrones[Seat].Value);
    }

    [Fact]
    public void ChancesOf_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        ImmutableList<GameAction> chances = ChancesOf(rules, OneSizeRules.State);

        // Assert
        Assert.Empty(chances);
    }

    [Fact]
    public void KeepingWorthOf_WhenTheRulesetSaysNoOther_IsWhatThePieceIsWorth()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        int worth = KeepingWorthOf(rules, new PieceKindId("pawn"));

        // Assert
        Assert.Equal(4, worth);
    }

    [Fact]
    public void MovesOf_WhenTheRulesetSaysNoOther_IsWhereItsPiecesAttack()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        ImmutableList<Attack> moves = MovesOf(rules);

        // Assert
        Assert.Equal(OneSizeRules.Attacks, moves);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void AttacksFrom_WhenTheRulesetSaysNoOther_AreItsArmysAttacksFromTheCell(int cell, int expected)
    {
        // Arrange - the one attack is made from cell 0
        OneSizeRules rules = new();

        // Act
        ImmutableList<Attack> attacks = AttacksFrom(rules, new CellId(cell));

        // Assert
        Assert.Equal(expected, attacks.Count);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void MovesAt_WhenTheRulesetSaysNoOther_AreItsArmysMovesFromTheCell(int cell, int expected)
    {
        // Arrange - the one move, where it attacks, is made from cell 0
        OneSizeRules rules = new();

        // Act
        ImmutableList<Attack> moves = MovesAt(rules, new CellId(cell));

        // Assert
        Assert.Equal(expected, moves.Count);
    }

    [Fact]
    public void OpenedBy_WhenTheRulesetSaysNoOther_IsAnyPiece()
    {
        // Arrange - a ruleset that does not know its pieces reach only along lines
        OneSizeRules rules = new();

        // Act
        ImmutableList<CellId>? openers = OpenedBy(rules);

        // Assert - null: any piece might come to attack, so a bot counts them all
        Assert.Null(openers);
    }

    [Fact]
    public void TakenAt_WhenTheRulesetSaysNoOther_IsNothing()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        ImmutableList<CellId> taken = TakenAt(rules);

        // Assert
        Assert.Empty(taken);
    }

    [Fact]
    public void ConvertingOf_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange - a ruleset with no conversions
        OneSizeRules rules = new();

        // Act
        ImmutableList<Converting> converting = ConvertingOf(rules);

        // Assert
        Assert.Empty(converting);
    }

    [Fact]
    public void IsConverter_WhenTheRulesetSaysNoOther_IsNot()
    {
        // Arrange - a ruleset with no conversions
        OneSizeRules rules = new();

        // Act
        bool converter = IsConverter(rules, new PieceKindId("pawn"));

        // Assert
        Assert.False(converter);
    }

    [Fact]
    public void HomeOf_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        CellId? home = HomeOf(rules);

        // Assert
        Assert.Null(home);
    }

    [Fact]
    public void MoversOf_WhenTheRulesetSaysNoOther_IsTheArmysOwnSeat()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        ImmutableHashSet<SeatId> movers = MoversOf(rules);

        // Assert
        Assert.Equal([Seat], movers);
    }

    [Fact]
    public void StepsToPromotion_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        int? steps = StepsToPromotionOf(rules);

        // Assert
        Assert.Null(steps);
    }

    [Fact]
    public void PromotionsOf_WhenTheRulesetSaysNoOther_IsNone()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        ImmutableList<PieceKindId> kinds = PromotionsOf(rules);

        // Assert
        Assert.Empty(kinds);
    }

    [Fact]
    public void Drafted_WhenTheRulesetSaysNoOther_IsNotDraftableAndLeavesTheGameAsDealtOfferingNothing()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        (bool IsDraftable, int? Budget, int? Limit, int? Cheapest, GameState Drafted, int Offered) drafted =
            DraftedOf(rules, OneSizeRules.State);

        // Assert
        Assert.Equal((false, (int?)null, (int?)null, (int?)null, OneSizeRules.State, 0), drafted);
    }

    [Fact]
    public void Sized_WhenTheRulesetSaysNoOther_MayNotBeSetToAnotherSize()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        (bool HasBoard, bool IsSized, bool IsTold) sized = SizedOf(rules, new BoardSize(10, 10, 4, 3));

        // Assert
        Assert.Equal((false, false, false), sized);
    }

    [Fact]
    public void MayPromoteAtSide_WhenTheRulesSayNothing_IsNot()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        bool mayPromoteAtSide = MayPromoteAtSideOf(rules);

        // Assert
        Assert.False(mayPromoteAtSide);
    }

    [Fact]
    public void ApplyLegal_WhenTheRulesSayNothing_AppliesAsApplyDoes()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        Transition applied = ApplyLegalOf(rules, OneSizeRules.State, new PassAction(Seat));

        // Assert
        Assert.Equal(OneSizeRules.State.TurnNumber + 1, applied.State.TurnNumber);
    }

    [Fact]
    public void Knows_WhenTheBotSaysNoOther_KnowsEveryGame()
    {
        // Arrange
        PassingBot bot = new();

        // Act
        bool knows = KnowsOf(bot, new OneSizeRules());

        // Assert
        Assert.True(knows);
    }

    private static bool KnowsOf<TBot>(TBot bot, IRulesApplying rules)
        where TBot : IBotPlaying =>
        bot.Knows(rules);

    private static Transition ApplyLegalOf<TRules>(TRules rules, GameState state, GameAction action)
        where TRules : IRulesApplying =>
        rules.ApplyLegal(state, action);

    private static bool MayPromoteAtSideOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.MayPromoteAtSide;

    private static (bool HasBoard, bool IsSized, bool IsTold) SizedOf<TRules>(TRules rules, BoardSize board)
        where TRules : IRulesApplying =>
        (rules.SizableBoard is not null, rules.Sized(board) is not null, rules.Board is not null);

    private static (
        bool IsDraftable,
        int? Budget,
        int? Limit,
        int? StartingPoints,
        GameState Drafted,
        int Offered
    ) DraftedOf<TRules>(TRules rules, GameState dealt)
        where TRules : IRulesApplying =>
    (
        rules.IsDraftable,
        rules.DraftBudget,
        rules.DraftBudgetLimit,
        rules.RecommendedStartingPoints,
        rules.Drafted(dealt, 7),
        rules.DraftOffered(dealt).Count
    );

    private static ImmutableList<Attack> MovesOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.MovesOf(OneSizeRules.State, Seat);

    private static ImmutableList<CellId> TakenAt<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.TakenAt(OneSizeRules.State, new CellId(0), new CellId(1));

    private static ImmutableList<CellId>? OpenedBy<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.OpenedBy(OneSizeRules.State, new CellId(0), new CellId(1));

    private static ImmutableList<Attack> AttacksFrom<TRules>(TRules rules, CellId cell)
        where TRules : IRulesApplying =>
        rules.AttacksFrom(OneSizeRules.State, Seat, cell);

    private static ImmutableList<Attack> MovesAt<TRules>(TRules rules, CellId cell)
        where TRules : IRulesApplying =>
        rules.MovesAt(OneSizeRules.State, Seat, cell);

    private static ImmutableList<Converting> ConvertingOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.ConvertingOf(OneSizeRules.State, Seat);

    private static CellId? HomeOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.HomeOf(OneSizeRules.State, new PieceId(1));

    private static ImmutableHashSet<SeatId> MoversOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.MoversOf(OneSizeRules.State, Seat);

    private static int? StepsToPromotionOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.StepsToPromotion(OneSizeRules.State, new CellId(0));

    [Fact]
    public void DraftKept_WhenTheRulesetDraftsNoArmies_LeavesTheGameAsItIs()
    {
        // Arrange
        OneSizeRules rules = new();

        // Act
        GameState kept = DraftKept(rules);

        // Assert
        Assert.Same(OneSizeRules.State, kept);
    }

    private static GameState DraftKept<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.DraftKept(OneSizeRules.State, []);

    private static ImmutableList<PieceKindId> PromotionsOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.PromotionsOf(OneSizeRules.State, new CellId(0));

    private static int KeepingWorthOf<TRules>(TRules rules, PieceKindId kind)
        where TRules : IRulesApplying =>
        rules.KeepingWorthOf(kind);

    private static ImmutableList<GameAction> ChancesOf<TRules>(TRules rules, GameState state)
        where TRules : IRulesApplying =>
        rules.ChancesOf(state, Seat);

    private static ImmutableDictionary<SeatId, CellId> ThronesOf<TRules>(TRules rules, GameState state)
        where TRules : IRulesApplying =>
        rules.ThronesOf(state);

    private static (bool HasDice, GameState Without, int? IdleRounds, int? QuietRounds) WithoutDiceOf<TRules>(
        TRules rules,
        GameState initial
    )
        where TRules : IRulesApplying =>
        (rules.HasDice, rules.WithoutDice(initial), rules.IdleRounds, rules.QuietRounds);

    private static (bool IsDealt, GameState Dealt, int Axes) DealOf<TRules>(TRules rules, GameState initial)
        where TRules : IRulesApplying =>
        (rules.IsDealt, rules.Deal(initial, 7), rules.TerrainAxes.Count);

    private static PieceMark? MarkOf<TRules>(TRules rules, PieceKindId kind)
        where TRules : IRulesApplying =>
        rules.MarkOf(kind);

    private static bool IsConverter<TRules>(TRules rules, PieceKindId kind)
        where TRules : IRulesApplying =>
        rules.IsConverter(kind);

    private static ImmutableList<PieceKindId> KindsOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.Kinds;

    private static int ClearLeadOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.ClearLead;

    private static PieceGuide GuideOf<TRules>(TRules rules, PieceKindId kind)
        where TRules : IRulesApplying =>
        rules.GuideOf(kind);

    private static bool IsMercenaryOf<TRules>(TRules rules, GameState state, Piece piece)
        where TRules : IRulesApplying =>
        rules.IsMercenary(state, piece);

    private static int? HireCostOf<TRules>(TRules rules, GameState state, Piece piece)
        where TRules : IRulesApplying =>
        rules.HireCostOf(state, piece);

    private static MoveDiagram? DiagramAt<TRules>(TRules rules, GameState state, CellId cell)
        where TRules : IRulesApplying =>
        rules.DiagramAt(state, cell);

    private static MoveDiagram? LiftedDiagramAt<TRules>(TRules rules, GameState state, CellId cell)
        where TRules : IRulesApplying =>
        rules.LiftedDiagramAt(state, cell);

    private static Blockades BlockadesAt<TRules>(TRules rules, GameState state, CellId cell)
        where TRules : IRulesApplying =>
        rules.BlockadesAt(state, cell);

    private static Direction? FacingAt<TRules>(TRules rules, GameState state, CellId cell)
        where TRules : IRulesApplying =>
        rules.FacingAt(state, cell);

    private static MoveEffects EffectsAt<TRules>(
        TRules rules,
        GameState state,
        CellId cell,
        IEnumerable<CellId> targets
    )
        where TRules : IRulesApplying =>
        rules.EffectsAt(state, cell, targets);

    private static bool TakesFromAfar<TRules>(TRules rules, GameState state)
        where TRules : IRulesApplying =>
        rules.TakesFromAfar(state);

    private static (int Lines, string? Terrain) BoardOf<TRules>(TRules rules, GameState state)
        where TRules : IRulesApplying =>
        (rules.LinesOf(state).Count, rules.TerrainOf(state));

    private static (int? Turns, SeatId? Host) DefectionOf<TRules>(TRules rules, GameState state)
        where TRules : IRulesApplying =>
        (
            rules.DefectionTurns,
            rules.DefectionHostOf(state, new CellId(0), new Piece(new PieceId(1), new PieceKindId("p"), Seat))
        );

    private static ImmutableHashSet<string> FamiliesOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.Families;

    private static double MovesPerTurnOf<TRules>(TRules rules, PieceKindId kind)
        where TRules : IRulesApplying =>
        rules.MovesPerTurn(kind);

    private static double TwiceChanceOf<TRules>(TRules rules, PieceKindId kind)
        where TRules : IRulesApplying =>
        rules.TwiceChance(kind);

    private static bool IsArtilleryOf<TRules>(TRules rules, PieceKindId kind)
        where TRules : IRulesApplying =>
        rules.IsArtillery(kind);

    private static TurnRoll TurnRollOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        rules.TurnRoll;

    private static double DoublesChanceOf<TRules>(TRules rules, PieceKindId kind)
        where TRules : IRulesApplying =>
        rules.DoublesChance(kind);

    /// <summary>The game any rules play, as the interface tells it.</summary>
    private static (string Id, string Name, string? Size, bool IsPreview) GameOf<TRules>(TRules rules)
        where TRules : IRulesApplying =>
        (rules.GameId, rules.GameName, rules.Size, rules.IsPreview);
}

/// <summary>A bot that always passes, and says nothing of the games it knows.</summary>
file sealed class PassingBot : IBotPlaying
{
    public BotProfile Profile { get; } = new("passer", "Passer", "Passes.", UsesAi: false);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        Task.FromResult<GameAction>(new PassAction(request.Seat));
}

/// <summary>
/// Rules whose guides tell where three kinds come from: a Shogi Pawn, a fairy Horse that Othello plays too, and a
/// Stone, from no game told; asked nothing else.
/// </summary>
file sealed class ToldRules : IRulesApplying
{
    private static readonly ImmutableDictionary<PieceKindId, PieceGuide> Told =
        ImmutableDictionary<PieceKindId, PieceGuide>.Empty
            .Add(new PieceKindId("pawn"), GuideFor("pawn") with { Origin = "Shogi" })
            .Add(new PieceKindId("horse"), GuideFor("horse") with { Origin = "Fairy", AlsoIn = ["Othello"] })
            .Add(new PieceKindId("stone"), GuideFor("stone"));

    private static PieceGuide GuideFor(string kind) => new(new PieceKind(new PieceKindId(kind), []));

    public ImmutableList<PieceKindId> Kinds { get; } = [.. Told.Keys];

    public PieceGuide GuideOf(PieceKindId kind) => Told[kind];

    public string Id => "told";

    public string Name => "Told";

    public ICellNavigating Topology => throw new NotSupportedException();

    public ImmutableDictionary<SeatId, CellId> Thrones => throw new NotSupportedException();

    public GameState CreateInitialState() => throw new NotSupportedException();

    public ImmutableList<GameAction> LegalActions([Required] GameState state) => throw new NotSupportedException();

    public Transition Apply([Required] GameState state, [Required] GameAction action) =>
        throw new NotSupportedException();

    public bool MayOffer([Required] GameState state) => throw new NotSupportedException();

    public bool MayGoBack([Required] GameState state, [Required] Prisoner prisoner) =>
        throw new NotSupportedException();

    public bool MayProposeEnd([Required] GameState state, SeatId seat) => throw new NotSupportedException();

    public bool MayRejoin([Required] GameState state, SeatId seat) => throw new NotSupportedException();

    public bool MayVoteAway([Required] GameState state, SeatId voter, SeatId absent) =>
        throw new NotSupportedException();

    public DecisionTimer TimerOf([Required] GameState state) => throw new NotSupportedException();

    public GameAction Parse([Required] ActionDescriptor descriptor) => throw new NotSupportedException();

    public string NameOf(PieceKindId kind) => throw new NotSupportedException();

    public string NameOf(SeatId seat) => throw new NotSupportedException();

    public int WorthOf(PieceKindId kind) => throw new NotSupportedException();

    public int RansomPointsOf([Required] GameState state, [Required] RansomOffer offer) =>
        throw new NotSupportedException();

    public ImmutableList<Attack> AttacksOf([Required] GameState state, SeatId seat) =>
        throw new NotSupportedException();

    public bool IsLeader(PieceKindId kind) => throw new NotSupportedException();

    public bool IsHeavy(PieceKindId kind) => throw new NotSupportedException();

    public string NameOfDie(int value) => throw new NotSupportedException();

    public bool MayUseDie([Required] GameState state, int value) => throw new NotSupportedException();
}

/// <summary>Rules of a game played at one size, by one seat with its throne on cell 0, asked little else.</summary>
file sealed class OneSizeRules : IRulesApplying
{
    /// <summary>A game of these rules, its one seat to decide.</summary>
    public static GameState State { get; } = new(
        Position.Empty,
        [new Seat(new SeatId(0), new Direction(0, 1))],
        TeamGraph.FromTeams([[new SeatId(0)]]),
        new SeatId(0),
        1,
        [],
        []
    );

    public string Id => "solo";

    public string Name => "Solo";

    public ICellNavigating Topology => throw new NotSupportedException();

    public ImmutableDictionary<SeatId, CellId> Thrones { get; } =
        ImmutableDictionary<SeatId, CellId>.Empty.Add(new SeatId(0), new CellId(0));

    public GameState CreateInitialState() => throw new NotSupportedException();

    public ImmutableList<GameAction> LegalActions([Required] GameState state) => throw new NotSupportedException();

    /// <summary>The game as it was, its seat's turn counted on: so that it can be told this applied.</summary>
    public Transition Apply([Required] GameState state, [Required] GameAction action) =>
        new(state with { TurnNumber = state.TurnNumber + 1 }, []);

    public bool MayOffer([Required] GameState state) => throw new NotSupportedException();

    public bool MayGoBack([Required] GameState state, [Required] Prisoner prisoner) =>
        throw new NotSupportedException();

    public bool MayProposeEnd([Required] GameState state, SeatId seat) => throw new NotSupportedException();

    public bool MayRejoin([Required] GameState state, SeatId seat) => throw new NotSupportedException();

    public bool MayVoteAway([Required] GameState state, SeatId voter, SeatId absent) =>
        throw new NotSupportedException();

    public DecisionTimer TimerOf([Required] GameState state) => throw new NotSupportedException();

    public GameAction Parse([Required] ActionDescriptor descriptor) => throw new NotSupportedException();

    public string NameOf(PieceKindId kind) => throw new NotSupportedException();

    public string NameOf(SeatId seat) => throw new NotSupportedException();

    /// <summary>Every piece is worth 4.</summary>
    public int WorthOf(PieceKindId kind) => 4;

    public int RansomPointsOf([Required] GameState state, [Required] RansomOffer offer) =>
        throw new NotSupportedException();

    /// <summary>The one attack its seat makes, wherever its pieces stand.</summary>
    public static ImmutableList<Attack> Attacks { get; } =
        [new(new Piece(new PieceId(1), new PieceKindId("pawn"), new SeatId(0)), new CellId(0), new CellId(1))];

    public ImmutableList<Attack> AttacksOf([Required] GameState state, SeatId seat) => Attacks;

    public bool IsLeader(PieceKindId kind) => throw new NotSupportedException();

    public bool IsHeavy(PieceKindId kind) => throw new NotSupportedException();

    public string NameOfDie(int value) => throw new NotSupportedException();

    public bool MayUseDie([Required] GameState state, int value) => throw new NotSupportedException();
}
