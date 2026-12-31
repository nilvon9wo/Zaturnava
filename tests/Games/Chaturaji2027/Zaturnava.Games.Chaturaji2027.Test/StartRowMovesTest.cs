using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

/// <summary>
/// Start-row powers, given here to Chaturaji 2027's Pawns: Black's face up the board, from row 0; Yellow's pieces
/// face right; Red's, left; Green is Black's ally.
/// </summary>
public sealed class StartRowMovesTest
{
    private const int PawnDie = 5;
    private const int ElephantDie = 3;
    private const int BoatDie = 1;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SeatId Red = new(3);
    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);

    private static readonly Piece BlackPawn = new(new PieceId(1), Chaturaji2027Pieces.Pawn, Black);
    private static readonly Piece YellowElephant = new(new PieceId(2), Chaturaji2027Pieces.Elephant, Yellow);
    private static readonly Piece RedElephant = new(new PieceId(3), Chaturaji2027Pieces.Elephant, Red);
    private static readonly Piece GreenElephant = new(new PieceId(4), Chaturaji2027Pieces.Elephant, Green);

    private readonly Chaturaji2027Rules _rules = RulesWith(2);

    [Fact]
    public void LegalActions_WhenAPawnWithPowersStandsWhereItStarted_MayStepTwoAhead()
    {
        // Arrange
        GameState state = this.BlackToMove(Cell(3, 1), PawnDie, (Cell(3, 1), BlackPawn));

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Contains(new MoveAction(Black, Cell(3, 1), Cell(3, 3)), actions);
    }

    [Fact]
    public void LegalActions_WhenTheGameWasNotDealt_LetsAPawnStepTwoFromWhereTheRulesStartIt()
    {
        // Arrange - Chaturaji 2027's own start, Black's Pawns on its second row
        GameState state = this._rules.CreateInitialState() with
        {
            TurnNumber = 2,
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = [PawnDie],
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Null(state.Start);
        Assert.Contains(new MoveAction(Black, Cell(1, 1), Cell(1, 3)), actions);
    }

    public static TheoryData<string, int, int, int, int> NoDoubleSteps =>
        new()
        {
            { "a piece just ahead", 1, 1, 3, 2 },
            { "a piece two ahead", 1, 1, 3, 3 },
            { "moved on from where it started", 1, 2, 0, 7 },
            { "started beyond the start rows", 2, 2, 0, 7 },
        };

    [Theory]
    [MemberData(nameof(NoDoubleSteps), DisableDiscoveryEnumeration = true)]
    public void LegalActions_WhenTheWayIsBlockedOrThePawnHasMovedOrStartedTooFar_OffersNoDoubleStep(
        string why,
        int startRow,
        int row,
        int blockerColumn,
        int blockerRow
    )
    {
        // Arrange
        GameState state = this.BlackToMove(
            Cell(3, startRow),
            PawnDie,
            (Cell(3, row), BlackPawn),
            (Cell(blockerColumn, blockerRow), YellowElephant)
        );

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.DoesNotContain(new MoveAction(Black, Cell(3, row), Cell(3, row + 2)), actions);
        Assert.NotEmpty(why);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(1, false)]
    public void LegalActions_WhenTheGamesCreatorSetTheStartRows_CountsThemRatherThanTheRulesets(
        int startRows,
        bool mayStepTwo
    )
    {
        // Arrange - a Pawn started on the third row, beyond the ruleset's 2 start rows; the game's creator set more,
        // or fewer
        GameState state = this.BlackToMove(Cell(3, 2), PawnDie, (Cell(3, 2), BlackPawn)) with
        {
            StartRows = startRows,
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(mayStepTwo, actions.Contains(new MoveAction(Black, Cell(3, 2), Cell(3, 4))));
    }

    [Fact]
    public void StartRows_WhenAKindHasStartRowPowers_AreTheVariantsAndElseNone()
    {
        // Arrange
        Chaturaji2027Rules standard = new();

        // Act
        (int?, int?) rows = (this._rules.StartRows, standard.StartRows);

        // Assert
        (int?, int?) expected = (2, null);
        Assert.Equal(expected, rows);
    }

    [Fact]
    public void LegalActions_WhenAPawnStartedNowhereTheGameKnows_OffersNoDoubleStep()
    {
        // Arrange - the start has no piece of the pawn's
        GameState state = this.BlackToMove(Cell(3, 1), PawnDie, (Cell(3, 1), BlackPawn)) with
        {
            Start = Position.Empty,
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.DoesNotContain(new MoveAction(Black, Cell(3, 1), Cell(3, 3)), actions);
    }

    [Fact]
    public void LegalActions_WhenAPawnStartedOnTheFarEdge_HasNoRoomForADoubleStep()
    {
        // Arrange - every row a start row
        Chaturaji2027Rules rules = RulesWith(Chaturaji2027Setup.Side);
        GameState state = this.BlackToMove(Cell(3, 7), PawnDie, (Cell(3, 7), BlackPawn));

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);

        // Assert
        Assert.Empty(actions.OfType<MoveAction>());
    }

    [Fact]
    public void Apply_WhenAPieceGoesTwoOrMoreInALineAnyWay_MayBeTakenInPassing()
    {
        // Arrange - Yellow's Elephant, facing right, goes three down; Black's Pawn's double step, from before, stands
        Passage black = new(BlackPawn, Cell(3, 1), [Cell(3, 2)], Cell(3, 3));
        GameState state = this.YellowToMove(
            (Cell(2, 5), YellowElephant),
            (Cell(3, 3), BlackPawn),
            (Cell(7, 7), GreenElephant),
            (Cell(7, 0), RedElephant)
        ) with
        {
            Passages = [black],
        };

        // Act
        GameState moved = this._rules.Apply(state, new MoveAction(Yellow, Cell(2, 5), Cell(2, 2))).State;

        // Assert - Black's still stands, but not for Yellow, whose turn is over
        Assert.Equal((BlackPawn, Cell(3, 3)), (moved.Passages[0].Piece, moved.Passages[0].To));
        Assert.Equal([Yellow], moved.Passages[0].Closed);
        Passage passage = moved.Passages[1];
        Assert.Equal(
            (YellowElephant, Cell(2, 5), Cell(2, 2)),
            (passage.Piece, passage.From, passage.To)
        );
        Assert.Equal([Cell(2, 4), Cell(2, 3)], passage.Passed);
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(1, 5)]
    public void Apply_WhenAPieceGoesOneAheadOrNotStraightAhead_LeavesNothingToTakeInPassing(int column, int row)
    {
        // Arrange
        GameState state = this.YellowToMove((Cell(1, 4), YellowElephant), (Cell(3, 3), BlackPawn));

        // Act
        GameState moved = this._rules.Apply(state, new MoveAction(Yellow, Cell(1, 4), Cell(column, row))).State;

        // Assert
        Assert.Empty(moved.Passages);
    }

    [Fact]
    public void Apply_WhenAPieceLeapsOverTheCellItPasses_LeavesNothingToTakeInPassing()
    {
        // Arrange - Yellow's Boat leaps from b5 to d7, over c6, where it could never stop
        Piece boat = new(new PieceId(5), Chaturaji2027Pieces.Boat, Yellow);
        GameState state = this.BlackToMove(Cell(3, 1), BoatDie, (Cell(1, 4), boat), (Cell(3, 3), BlackPawn)) with
        {
            DecidingSeat = Yellow,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Yellow, Cell(1, 4), Cell(3, 6)));

        // Assert
        Assert.Equal(boat, transition.State.Position.PieceAt(Cell(3, 6)));
        Assert.Empty(transition.State.Passages);
    }

    /// <summary>
    /// The user's examples, turned up the board: Yellow's Elephants, facing right, and Red's, facing left, going down,
    /// against Black's Pawn on d4, which faces up and started there, beyond the start rows: neither matters.
    /// </summary>
    public static TheoryData<string, Piece, int, int, int, int> Passings =>
        new()
        {
            { "two, from two away", YellowElephant, 2, 5, 2, 3 },
            { "more than two", YellowElephant, 2, 5, 2, 0 },
            { "on the other side", RedElephant, 4, 5, 4, 3 },
            { "more than two, on the other side", RedElephant, 4, 5, 4, 1 },
        };

    [Theory]
    [MemberData(nameof(Passings), DisableDiscoveryEnumeration = true)]
    public void LegalActions_WhenAnEnemyGoesTwoOrMoreAgainstThePawnFromTwoAway_MayTakeItOntoItsFirstStep(
        string why,
        Piece piece,
        int fromColumn,
        int fromRow,
        int toColumn,
        int toRow
    )
    {
        // Arrange
        CellId from = Cell(fromColumn, fromRow);
        CellId to = Cell(toColumn, toRow);
        GameState state = this.Passed(piece, from, to, Cell(3, 3));

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Contains(new MoveAction(Black, Cell(3, 3), Between(from, to)[0]), actions);
        Assert.NotEmpty(why);
    }

    [Fact]
    public void LegalActions_WhenAnEnemyGoesOnPastThePawn_OffersNoTakingInPassingOntoItsLaterSteps()
    {
        // Arrange - Yellow's Elephant went from c6 to c1, over c5, c4, c3 and c2
        GameState passed = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 0));

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(passed);

        // Assert
        Assert.DoesNotContain(new MoveAction(Black, Cell(3, 3), Cell(2, 3)), actions);
    }

    [Fact]
    public void EffectsAt_WhenAPawnMayTakeInPassing_HintsAtItWithThePieceItTakes()
    {
        // Arrange - Yellow's Elephant went from c6 to c2, past Black's Pawn on d4 (the user, 2026-12-11: hints "about
        // various special powers including ... en passant")
        GameState state = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 1));

        // Act
        MoveEffects effects = this._rules.EffectsAt(state, Cell(3, 3), []);

        // Assert
        Assert.Contains(new SpecialMove(Cell(2, 4), SpecialPower.InPassing, Cell(2, 1)), effects.Specials);
    }

    [Fact]
    public void EffectsAt_WhenAPawnStandsWhereItStarted_HintsAtItsTwoCellFirstMove()
    {
        // Arrange
        GameState state = this.BlackToMove(Cell(3, 1), PawnDie, (Cell(3, 1), BlackPawn));

        // Act
        MoveEffects effects = this._rules.EffectsAt(state, Cell(3, 1), []);

        // Assert
        Assert.Equal([new SpecialMove(Cell(3, 3), SpecialPower.DoubleStep)], effects.Specials);
    }

    [Fact]
    public void Apply_WhenAPawnTakesInPassing_TakesThePieceWhereItStopped()
    {
        // Arrange
        GameState state = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 1));

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(3, 3), Cell(2, 4)));

        // Assert
        Assert.Equal(BlackPawn, transition.State.Position.PieceAt(Cell(2, 4)));
        Assert.Null(transition.State.Position.PieceAt(Cell(2, 1)));
        Assert.Contains(new PieceCaptured(YellowElephant, Black, 4), transition.Events);
        Assert.Empty(transition.State.Passages);
    }

    [Fact]
    public void Apply_WhenAPawnTakesAPieceThatPassedWhereItStands_TakesItThereAndNoMoreInPassing()
    {
        // Arrange - Yellow's Elephant went from b5 to e5, across Black's Pawn on d4's way
        GameState state = this.Passed(YellowElephant, Cell(1, 4), Cell(4, 4));

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(3, 3), Cell(4, 4)));

        // Assert
        Assert.Equal(BlackPawn, transition.State.Position.PieceAt(Cell(4, 4)));
        Assert.Empty(transition.State.Passages);
    }

    public static TheoryData<string, Piece, int, int, int, int> NoPassings =>
        new()
        {
            { "an ally", GreenElephant, 2, 5, 2, 3 },
            { "from three away", YellowElephant, 2, 6, 2, 2 },
            { "from beside the pawn", YellowElephant, 2, 4, 2, 1 },
            { "along the pawn's forward", YellowElephant, 2, 1, 2, 5 },
            { "across the pawn's way", YellowElephant, 1, 4, 3, 4 },
            { "across the pawn's way, the other way", RedElephant, 5, 4, 3, 4 },
            { "two rows away", RedElephant, 5, 5, 2, 5 },
            { "two columns away", GreenElephant, 5, 5, 5, 2 },
        };

    [Theory]
    [MemberData(nameof(NoPassings), DisableDiscoveryEnumeration = true)]
    public void LegalActions_WhenThePassingIsNoEnemyFromTwoAwayAgainstThePawn_OffersNoTakingInPassing(
        string why,
        Piece piece,
        int fromColumn,
        int fromRow,
        int toColumn,
        int toRow
    )
    {
        // Arrange
        CellId from = Cell(fromColumn, fromRow);
        CellId to = Cell(toColumn, toRow);
        GameState state = this.Passed(piece, from, to);

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.DoesNotContain(new MoveAction(Black, Cell(3, 3), Between(from, to)[0]), actions);
        Assert.NotEmpty(why);
    }

    [Fact]
    public void LegalActions_WhenTheCellPassedIsTakenSince_OffersNoTakingInPassingOntoIt()
    {
        // Arrange - Green's Elephant has come onto c5 since
        GameState passed = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 2));
        GameState state = passed with { Position = passed.Position.Place(Cell(2, 4), GreenElephant) };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.DoesNotContain(new MoveAction(Black, Cell(3, 3), Cell(2, 4)), actions);
    }

    [Fact]
    public void Apply_WhenASeatsTurnEndsWithoutTakingInPassing_LetsItTakeNoMoreButLeavesItToOthers()
    {
        // Arrange - Yellow's Elephant passed; Green, Black's ally, plays on
        GameState passed = this.Passed(YellowElephant, Cell(1, 4), Cell(4, 4));
        GameState state = passed with { Position = passed.Position.Place(Cell(7, 7), GreenElephant) };

        // Act
        GameState handed = this._rules.Apply(state, new PassAction(Black)).State;

        // Assert
        Assert.Equal([Black], Assert.Single(handed.Passages).Closed);
        Assert.DoesNotContain(new MoveAction(Black, Cell(3, 3), Cell(4, 4)), this._rules.ChancesOf(handed, Black));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_WhenNoEnemyStillPlayingMayTakeAPassingPiece_LeavesNothingToTakeInPassing(bool isGreenPlaying)
    {
        // Arrange - Green, if it plays, has had its turn since Yellow's Elephant passed; then Black's ends
        GameState passed = this.Passed(YellowElephant, Cell(1, 4), Cell(4, 4));
        GameState state = passed with
        {
            Position = isGreenPlaying ? passed.Position.Place(Cell(7, 7), GreenElephant) : passed.Position,
            Passages = [passed.Passages[0] with { Closed = [Green] }],
        };

        // Act
        GameState handed = this._rules.Apply(state, new PassAction(Black)).State;

        // Assert
        Assert.Empty(handed.Passages);
    }

    [Fact]
    public void ChancesOf_WhileAnotherSeatDecides_IsEachTakingInPassingTheSeatMayMake()
    {
        // Arrange - Yellow's Elephant went from c6 to c2, past Black's Pawn on d4, and Yellow decides on
        GameState state = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 1)) with { DecidingSeat = Yellow };

        // Act
        ImmutableList<GameAction> chances = this._rules.ChancesOf(state, Black);

        // Assert
        Assert.Equal([new MoveAction(Black, Cell(3, 3), Cell(2, 4))], chances);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChancesOf_OnItsOwnTurnOrOnceItsTurnHasEnded_IsNoTakingInPassing(bool isOwnTurn)
    {
        // Arrange - on its own turn, taking is an ordinary move, for a die; once that turn has ended, it is too late
        GameState passed = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 1));
        GameState state = isOwnTurn
            ? passed
            : passed with
            {
                DecidingSeat = Yellow,
                Passages = [passed.Passages[0] with { Closed = [Black] }],
            };

        // Act
        ImmutableList<GameAction> chances = this._rules.ChancesOf(state, Black);

        // Assert
        Assert.Empty(chances);
    }

    [Fact]
    public void Apply_WhenAPawnTakesInPassingOutOfTurn_TakesForNoDieAndWhoeverDecidedStillDoes()
    {
        // Arrange - Yellow decides, its die unused; Red's Elephant on h1 plays on
        GameState passed = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 1));
        GameState state = passed with
        {
            DecidingSeat = Yellow,
            Dice = [ElephantDie],
            Position = passed.Position.Place(Cell(7, 0), RedElephant),
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(3, 3), Cell(2, 4)));

        // Assert
        GameState after = transition.State;
        Assert.Equal(
            (BlackPawn, false, Yellow),
            (after.Position.PieceAt(Cell(2, 4)), after.Position.PieceAt(Cell(2, 1)) is not null, after.DecidingSeat)
        );
        Assert.Equal([ElephantDie], after.Dice);
        Assert.Contains(new PieceCaptured(YellowElephant, Black, 4), transition.Events);
        Assert.Empty(after.Passages);
    }

    [Fact]
    public void TakenAt_WhenAPawnWouldTakeInPassing_IsThePiecePassingWhereItStopped()
    {
        // Arrange - Yellow's Elephant went from c6 to c2, past Black's Pawn on d4; Elephants hold in custody, so the
        // bots weigh what moves take beyond where they go
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                StartRowPowers = [Chaturaji2027Pieces.Pawn],
                StartRows = 2,
                Custodians = [Chaturaji2027Pieces.Elephant],
            }
        );
        GameState state = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 1));

        // Act
        ImmutableList<CellId> taken = rules.TakenAt(state, Cell(3, 3), Cell(2, 4));

        // Assert - c2, as the hints have it
        Assert.Equal([Cell(2, 1)], taken);
        Assert.Equal(rules.EffectsAt(state, Cell(3, 3), [Cell(2, 4)]).Taken, taken);
    }

    [Fact]
    public void Apply_WhenNoSeatDecides_StillLetsAPawnTakeInPassing()
    {
        // Arrange - between decisions, no seat deciding; Red's Elephant on h1 plays on
        GameState passed = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 1));
        GameState state = passed with
        {
            DecidingSeat = null,
            Position = passed.Position.Place(Cell(7, 0), RedElephant),
        };

        // Act
        GameState after = this._rules.Apply(state, new MoveAction(Black, Cell(3, 3), Cell(2, 4))).State;

        // Assert
        Assert.Equal(BlackPawn, after.Position.PieceAt(Cell(2, 4)));
    }

    [Fact]
    public void Apply_WhenTakingInPassingOutOfTurnTakesTheLastEnemyPiece_EndsTheGame()
    {
        // Arrange - Yellow's Elephant is all Black's enemies have left
        GameState state = this.Passed(YellowElephant, Cell(2, 5), Cell(2, 1)) with { DecidingSeat = Yellow };

        // Act
        GameState after = this._rules.Apply(state, new MoveAction(Black, Cell(3, 3), Cell(2, 4))).State;

        // Assert
        Assert.NotNull(after.Outcome);
    }

    [Fact]
    public void Apply_WhenAMoveOutOfTurnIsNoChanceTheSeatHas_Throws()
    {
        // Arrange - Yellow decides, and nothing passed Black's Pawn
        GameState state = this.BlackToMove(Cell(3, 1), PawnDie, (Cell(3, 3), BlackPawn)) with { DecidingSeat = Yellow };

        // Act
        Exception? exception = Record.Exception(
            () => this._rules.Apply(state, new MoveAction(Black, Cell(3, 3), Cell(3, 4)))
        );

        // Assert
        _ = Assert.IsType<IllegalActionException>(exception);
    }

    private static Chaturaji2027Rules RulesWith(int rows) =>
        new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                StartRowPowers = [Chaturaji2027Pieces.Pawn],
                StartRows = rows,
            }
        );

    private static CellId Cell(int column, int row) => Grid.CellAt(column, row);

    /// <summary>Black to move with <paramref name="die"/>, its Pawn started on <paramref name="start"/>.</summary>
    private GameState BlackToMove(CellId start, int die, params (CellId Cell, Piece Piece)[] placements) =>
        this._rules.CreateInitialState() with
        {
            TurnNumber = 2,
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = [die],
            Position = placements.Aggregate(
                Position.Empty,
                (position, placed) => position.Place(placed.Cell, placed.Piece)
            ),
            Start = Position.Empty.Place(start, BlackPawn),
        };

    /// <summary>Yellow to move an Elephant.</summary>
    private GameState YellowToMove(params (CellId Cell, Piece Piece)[] placements) =>
        this.BlackToMove(Cell(3, 1), ElephantDie, placements) with { DecidingSeat = Yellow };

    /// <summary>
    /// Black to move its Pawn on d4, which started on <paramref name="start"/>, or d2, once <paramref name="piece"/>
    /// passed.
    /// </summary>
    private GameState Passed(Piece piece, CellId from, CellId to, CellId? start = null) =>
        this.BlackToMove(start ?? Cell(3, 1), PawnDie, (Cell(3, 3), BlackPawn), (to, piece)) with
        {
            Passages = [new Passage(piece, from, Between(from, to), to)],
        };

    /// <summary>The cells strictly between two on one row or column, nearest <paramref name="from"/> first.</summary>
    private static ImmutableList<CellId> Between(CellId from, CellId to)
    {
        int columns = Grid.ColumnOf(to) - Grid.ColumnOf(from);
        int rows = Grid.RowOf(to) - Grid.RowOf(from);
        return
        [
            .. Enumerable
                .Range(1, Math.Max(Math.Abs(columns), Math.Abs(rows)) - 1)
                .Select(step => Cell(
                        Grid.ColumnOf(from) + (step * Math.Sign(columns)),
                        Grid.RowOf(from) + (step * Math.Sign(rows))
                    )
                ),
        ];
    }
}
