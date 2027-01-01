using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

public sealed class Chaturaji2027RulesTest
{
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SeatId Red = new(3);
    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);

    /// <summary>Black's throne, the square its Raja starts on.</summary>
    private static readonly CellId BlackThrone = Grid.CellAt(3, 0);

    /// <summary>Yellow's throne, the square its Raja starts on.</summary>
    private static readonly CellId YellowThrone = Grid.CellAt(0, 4);

    /// <summary>Green's throne.</summary>
    private static readonly CellId GreenThrone = Grid.CellAt(4, 7);

    /// <summary>Red's throne.</summary>
    private static readonly CellId RedThrone = Grid.CellAt(7, 3);

    private readonly Chaturaji2027Rules _rules = new();

    [Fact]
    public void Identity_WhenRead_IsChaturaji2027()
    {
        // Arrange - nothing beyond the rules

        // Act
        (string Id, string Name, CellLayout Corner) identity = (
            this._rules.Id,
            this._rules.Name,
            this._rules.Topology.LayoutOf(new CellId(63))
        );

        // Assert
        Assert.Equal(("chaturaji-2027", "Chaturaji 2027", new CellLayout(7, 7, "square")), identity);
    }

    [Fact]
    public void CreateInitialState_WhenCalled_WaitsOnBlacksDieToSeeWhoGoesFirst()
    {
        // Arrange - nothing beyond the rules

        // Act
        GameState state = this._rules.CreateInitialState();

        // Assert
        Assert.Equal(
            (Black, 0, 0, 0, new DiceRequest(1, 6), 4),
            (
                state.DecidingSeat,
                state.TurnNumber,
                state.Scores.Values.Sum(),
                state.Prisoners.Count,
                state.AwaitedDice,
                state.RollOff.Count
            )
        );
    }

    [Fact]
    public void LegalActions_WhileTheGameWaitsOnTheRollOff_IsEmpty()
    {
        // Arrange
        GameState state = this._rules.CreateInitialState();

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Empty(actions);
    }

    [Fact]
    public void Apply_WhenASeatRollsOff_WaitsOnTheNextSeatsDie()
    {
        // Arrange
        GameState state = this._rules.CreateInitialState();

        // Act
        Transition transition = this._rules.Apply(state, new DiceAction(Black, [4]));

        // Assert
        Assert.Equal(
            (Yellow, new DiceRequest(1, 6), "4"),
            (transition.State.DecidingSeat, transition.State.AwaitedDice, string.Join(',', transition.State.Dice))
        );
        Assert.Equal([new RollOffRolled(Black, 4)], transition.Events);
    }

    [Fact]
    public void Apply_WhenOneSeatRollsOffHighest_ItGoesFirstPlayingThatDie()
    {
        // Arrange
        GameState state = this._rules.CreateInitialState();

        // Act
        Transition transition = this.RollOff(state, 2, 5, 3, 1);

        // Assert
        GameState opened = transition.State;
        Assert.Equal(
            (Yellow, 1, "5", 0, null),
            (
                opened.DecidingSeat,
                opened.TurnNumber,
                string.Join(',', opened.Dice),
                opened.RollOff.Count,
                opened.AwaitedDice
            )
        );
        Assert.Equal(new RollOffWon(Yellow, 5), transition.Events[^1]);
        Assert.Equal(7, this._rules.LegalActions(opened).Count);
    }

    [Fact]
    public void Apply_WhenSeatsTieForHighest_OnlyTheyRollAgain()
    {
        // Arrange
        GameState state = this._rules.CreateInitialState();

        // Act
        Transition tied = this.RollOff(state, 5, 5, 2, 5);
        Transition settled = this.RollOff(tied.State, 3, 6, 1);

        // Assert
        Assert.Equal(new RollOffTied([Black, Yellow, Red]), tied.Events[^1]);
        Assert.Equal((Black, 3), (tied.State.DecidingSeat, tied.State.RollOff.Count));
        Assert.Equal(new RollOffWon(Yellow, 6), settled.Events[^1]);
    }

    [Fact]
    public void Apply_WhenTheWinningDieCannotBeUsed_PassesTheOpeningTurn()
    {
        // Arrange - the winner rolled an elephant, still hemmed in by its own pawn
        GameState state = this._rules.CreateInitialState();

        // Act
        Transition transition = this.RollOff(state, 2, 1, 4, 3);

        // Assert
        Assert.Equal((Red, 2), (transition.State.DecidingSeat, transition.State.TurnNumber));
        Assert.Equal(
            [new RollOffWon(Green, 4), new DiceForfeited(Green, [4]), new TurnPassed(Green, Red)],
            transition.Events.TakeLast(3)
        );
    }

    [Fact]
    public void Apply_WhenRollingOffWithFourSidedDice_WaitsOnAFourSidedDie()
    {
        // Arrange
        Chaturaji2027Rules rules = new(
            DiceProfile.FourSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies
        );

        // Act
        GameState state = rules.CreateInitialState();

        // Assert
        Assert.Equal(new DiceRequest(1, 4), state.AwaitedDice);
    }

    [Fact]
    public void LegalActions_WhenATurnStarts_OffersAPassARollAndNineMoves()
    {
        // Arrange
        GameState state = this.Later();

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            (1, 1, 9),
            (
                actions.OfType<PassAction>().Count(),
                actions.OfType<RollAction>().Count(),
                actions.OfType<MoveAction>().Count()
            )
        );
    }

    [Fact]
    public void LegalActions_WhenTheGameWaitsOnDice_IsEmpty()
    {
        // Arrange
        GameState state = this.Later() with { AwaitedDice = new DiceRequest(2, 6) };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Empty(actions);
    }

    [Fact]
    public void LegalActions_WhenDiceAreRolled_OffersAPassAndMovesOfTheirKindsOnly()
    {
        // Arrange
        GameState state = this.PawnAndBoat() with { Dice = [1] };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            [new PassAction(Black), new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(2, 2))],
            actions
        );
    }

    [Fact]
    public void LegalActions_WhenNoSeatIsDeciding_IsEmpty()
    {
        // Arrange
        GameState state = this.Later() with { DecidingSeat = null };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Empty(actions);
    }

    [Fact]
    public void LegalActions_WhenAPawnHasAnEnemyAndAnAllyDiagonallyAhead_CapturesOnlyTheEnemy()
    {
        // Arrange
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(2, 4), Piece(2, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(4, 4), Piece(3, Chaturaji2027Pieces.Pawn, Green))
        );

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            [
                new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4)),
                new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(2, 4)),
            ],
            actions.OfType<MoveAction>().OrderBy(move => move.To.Value).Reverse()
        );
    }

    [Fact]
    public void LegalActions_WhenARajaSitsOnAnEnemyThrone_ItsSeatMovesThatArmyTheWayItFacesTakingAnything()
    {
        // Arrange - Red's pawns face left; one of Red's own pieces and one of Yellow's are ahead of it
        GameState state = this.StateWith(
            (RedThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(6, 1), Piece(2, Chaturaji2027Pieces.Pawn, Red)),
            (Grid.CellAt(5, 2), Piece(3, Chaturaji2027Pieces.Elephant, Red)),
            (Grid.CellAt(5, 0), Piece(4, Chaturaji2027Pieces.Pawn, Yellow))
        );

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            [Grid.CellAt(5, 0), Grid.CellAt(5, 1), Grid.CellAt(5, 2)],
            actions
                .OfType<MoveAction>()
                .Where(move => move.From == Grid.CellAt(6, 1))
                .Select(move => move.To)
                .OrderBy(cell => cell.Value)
        );
    }

    [Theory]
    [InlineData(Chaturaji2027PiecesKind.Raja, true)]
    [InlineData(Chaturaji2027PiecesKind.Pawn, false)]
    public void LegalActions_WhenAnAllyHasNoRaja_ASeatWithOneMovesTheAllysArmy(
        Chaturaji2027PiecesKind own,
        bool expected
    )
    {
        // Arrange
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, KindOf(own), Black)),
            (Grid.CellAt(4, 6), Piece(2, Chaturaji2027Pieces.Pawn, Green)),
            (Grid.CellAt(0, 7), Piece(3, Chaturaji2027Pieces.Pawn, Yellow))
        );

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(expected, actions.Contains(new MoveAction(Black, Grid.CellAt(4, 6), Grid.CellAt(4, 5))));
    }

    [Fact]
    public void LegalActions_WhenAnEnemyRajaSitsOnTheSeatsThrone_OffersOnlyARoll()
    {
        // Arrange
        GameState state = this.SharedTurn();

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state with { Dice = [] });

        // Assert
        Assert.Equal([new RollAction(Yellow)], actions);
    }

    [Fact]
    public void LegalActions_WhenAnEnemyRajaSitsOnTheThroneOfASeatWithoutDice_OffersOnlyAPass()
    {
        // Arrange
        GameState state = this.SharedTurn() with { Dice = [], AreDiceOff = true };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal([new PassAction(Yellow)], actions);
    }

    [Fact]
    public void WithoutDice_WhenTheGameIsNew_HasBlackOpenItWithNoRollAtAll()
    {
        // Arrange
        GameState initial = this._rules.CreateInitialState();

        // Act
        GameState state = this._rules.WithoutDice(initial);
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            (true, true, Black, 1, null, 0, false, true),
            (
                this._rules.HasDice,
                state.AreDiceOff,
                state.DecidingSeat,
                state.TurnNumber,
                state.AwaitedDice,
                state.RollOff.Count,
                actions.OfType<RollAction>().Any(),
                actions.OfType<MoveAction>().Any()
            )
        );
    }

    [Fact]
    public void WithoutDice_WhenAnOpenerIsSet_LetsItOpenRatherThanTheFirstSeat()
    {
        // Arrange - the user's request of 2026-11-19
        GameState initial = this._rules.CreateInitialState() with { Opener = Yellow };

        // Act
        GameState state = this._rules.WithoutDice(initial);

        // Assert
        Assert.Equal((Yellow, true), (state.DecidingSeat, state.AwaitedDice is null));
    }

    [Fact]
    public void WithoutDice_WhenTheGameHasBegunAlready_OnlySaysSo()
    {
        // Arrange
        GameState later = this.Later();

        // Act
        GameState state = this._rules.WithoutDice(later);

        // Assert
        Assert.Equal(later with { AreDiceOff = true }, state);
    }

    [Fact]
    public void Apply_WhenTheActionIsNotLegal_ThrowsIllegalActionException()
    {
        // Arrange
        GameState state = this.Later();
        PassAction outOfTurn = new(Yellow);

        // Act
        IllegalActionException exception = Assert.Throws<IllegalActionException>(
            () => this._rules.Apply(state, outOfTurn)
        );

        // Assert
        Assert.Contains("is not allowed now", exception.Message);
    }

    [Fact]
    public void Apply_WhenPassing_HandsTheTurnClockwiseAndCountsTheIdlePass()
    {
        // Arrange
        GameState state = this.Later();

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(
            (Yellow, 3, 1),
            (transition.State.DecidingSeat, transition.State.TurnNumber, transition.State.IdlePasses)
        );
        Assert.Equal([new TurnPassed(Black, Yellow)], transition.Events);
    }

    [Fact]
    public void Apply_WhenTheLastSeatPasses_HandsTheTurnBackToTheFirst()
    {
        // Arrange
        GameState state = this.Later() with { DecidingSeat = Red };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Red));

        // Assert
        Assert.Equal(Black, transition.State.DecidingSeat);
    }

    [Fact]
    public void Apply_WhenTheNextSeatHasNoPiecesLeft_SkipsIt()
    {
        // Arrange
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(4, 6), Piece(2, Chaturaji2027Pieces.Pawn, Green)),
            (Grid.CellAt(6, 1), Piece(3, Chaturaji2027Pieces.Pawn, Red))
        );

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal([new TurnPassed(Black, Green)], transition.Events);
    }

    [Fact]
    public void MeasuresOf_WhenAPawnHasStepped_CountsTheRowsItsArmysPawnsHaveCome()
    {
        // Arrange - Black's Pawn on a2 steps to a3, and again to a4
        GameState state = this.Later();
        GameState once = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 1), Grid.CellAt(0, 2))).State;
        GameState twice = once with
        {
            Position = once.Position.Relocate(Grid.CellAt(0, 2), Grid.CellAt(0, 3)),
        };

        // Act
        ImmutableList<double> black = this._rules.MeasuresOf(twice, Black);

        // Assert
        Assert.Equal(
            ("pawn-progress", 2d, 0d),
            (this._rules.Measures[0], black[0], this._rules.MeasuresOf(twice, Yellow)[0])
        );
    }

    [Fact]
    public void MeasuresOf_WhenAPrisonerStartedNowhere_MeasuresAndOffersItsEscapesAsAnyOther()
    {
        // Arrange - Yellow holds a Pawn of Black's that no game starts with, as a scenario may set one up (the user's
        // report of 2026-11-19: every bot's move in the Mercenaries scenario answered 500)
        GameState state = this.Later() with
        {
            Prisoners = [new Prisoner(Piece(99, Chaturaji2027Pieces.Pawn, Black), Yellow)],
        };

        // Act
        ImmutableList<double> black = this._rules.MeasuresOf(state, Yellow);

        // Assert
        Assert.Equal(this._rules.Measures.Count, black.Count);
    }

    [Fact]
    public void MeasuresOf_WhenAPawnIsARowFromPromotingAndARajaIsInMidBoard_CountsTheirPartsWhereTheyStand()
    {
        // Arrange - Black's Pawn on d7, a row short of the far edge, with one move; its Raja on d4, with eight, three
        // of them back
        GameState state = this.StateWith(
            (Grid.CellAt(3, 6), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(3, 3), Piece(2, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(0, 7), Piece(3, Chaturaji2027Pieces.Pawn, Yellow))
        );

        // Act
        ImmutableList<double> black = this._rules.MeasuresOf(state, Black);

        // Assert - its progress, its nearness to promoting, its reach and its retreats; no danger, no command; its
        // Raja's eight cells, none attacked
        Assert.Equal(
            [
                "pawn-progress", "pawns-near-promotion", "reach", "retreat", "leaders-attacked", "thrones-in-danger",
                "commanded", "under-escapes", "held-back", "leader-room", "in-lanes",
            ],
            this._rules.Measures
        );
        Assert.Equal([5d, 1d, 9d, 3d, 0d, 0d, 0d, 0d, 0d, 8d, 0d], black);
    }

    [Theory]
    [InlineData("open", 3)]
    [InlineData("walled", 0)]
    [InlineData("watched", 1)]
    public void MeasuresOf_WhenItsRajaStandsInItsCorner_CountsTheCellsItCouldStepToThatNoEnemyAttacks(
        string around,
        int room
    )
    {
        // Arrange - Black's Raja on a1, with three cells about it: open; walled in by Black's own Pawns; or two of
        // them, b1 and b2, watched by Red's Elephant down the b-file from b8
        ImmutableList<(CellId, Piece)> pieces = around switch
        {
            "walled" =>
            [
                (Grid.CellAt(0, 1), Piece(2, Chaturaji2027Pieces.Pawn, Black)),
                (Grid.CellAt(1, 0), Piece(3, Chaturaji2027Pieces.Pawn, Black)),
                (Grid.CellAt(1, 1), Piece(4, Chaturaji2027Pieces.Pawn, Black)),
            ],
            "watched" => [(Grid.CellAt(1, 7), Piece(2, Chaturaji2027Pieces.Elephant, Red))],
            _ => [(Grid.CellAt(7, 7), Piece(2, Chaturaji2027Pieces.Pawn, Yellow))],
        };
        GameState state = this.StateWith([(Grid.CellAt(0, 0), Piece(1, Chaturaji2027Pieces.Raja, Black)), .. pieces]);

        // Act
        double leaderRoom = this._rules.MeasuresOf(state, Black)[9];

        // Assert
        Assert.Equal(room, leaderRoom);
    }

    [Theory]
    [InlineData("ally", 1)]
    [InlineData("enemy", 0)]
    [InlineData("swapped", 0)]
    public void MeasuresOf_WhenAPawnFacesAnotherPiece_CountsItHeldBackOnlyByAnAlly(string ahead, int held)
    {
        // Arrange - Black's Pawn on d4 faces Green's, its ally's, on d5, or Red's, its enemy's; or the two allies have
        // swapped, and face away
        (int blackRow, int otherRow, SeatId other) = ahead switch
        {
            "ally" => (3, 4, Green),
            "enemy" => (3, 4, Red),
            _ => (4, 3, Green),
        };
        GameState state = this.StateWith(
            (Grid.CellAt(3, blackRow), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(3, otherRow), Piece(2, Chaturaji2027Pieces.Pawn, other))
        );

        // Act
        double heldBack = this._rules.MeasuresOf(state, Black)[8];

        // Assert
        Assert.Equal(held, heldBack);
    }

    [Theory]
    [InlineData("ally behind", 4, 1)]
    [InlineData("ally ahead", 4, 1)]
    [InlineData("ally beside", 4, 0)]
    [InlineData("own behind", 4, 0)]
    [InlineData("enemy behind", 4, 0)]
    [InlineData("ally behind", 3, 0)]
    [InlineData("ally's pawn behind", 4, 0)]
    public void MeasuresOf_WhenAPieceStandsInALaneOfAPawnNearPromoting_CountsItOnlyIfAnAllysAndThePawnNear(
        string where,
        int pawnRow,
        int inLanes
    )
    {
        // Arrange - Black's Pawn on the d-file, three rows from promoting on row 5 (the user's report of 2026-12-01,
        // #451: Green's Boat behind Black's Pawn blocked the file it would use, promoted), four on row 4; another
        // piece behind it on d2, ahead on d8, or beside it on e2; or Green's Pawn behind it, passing it
        (int column, int row, SeatId owner) = where switch
        {
            "ally ahead" => (3, 7, Green),
            "ally beside" => (4, 1, Green),
            "own behind" => (3, 1, Black),
            "enemy behind" => (3, 1, Red),
            _ => (3, 1, Green),
        };
        PieceKindId kind = where == "ally's pawn behind" ? Chaturaji2027Pieces.Pawn : Chaturaji2027Pieces.Boat;
        GameState state = this.StateWith(
            (Grid.CellAt(3, pawnRow), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(column, row), Piece(2, kind, owner))
        );

        // Act
        double lanes = this._rules.MeasuresOf(state, Black)[10];

        // Assert
        Assert.Equal(inLanes, lanes);
    }

    [Fact]
    public void MeasuresOf_WhenItsPieceStandsWhereAnEnemysPrisonerWouldLandEscaping_CountsWhatItIsWorth()
    {
        // Arrange - Green holds Yellow's Raja, whose starting square, Yellow's throne, Black's Raja sits on; Yellow
        // holds a Black Pawn, Black's own; Black's Elephant on c3 is where no prisoner would land
        Piece yellowRaja = this._rules.CreateInitialState().Position.PieceAt(YellowThrone)!;
        Piece blackPawn = this._rules.CreateInitialState().Position.PieceAt(Grid.CellAt(0, 1))!;
        GameState state = this.StateWith(
            (YellowThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(2, 2), Piece(2, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(7, 7), Piece(3, Chaturaji2027Pieces.Pawn, Yellow))
        ) with
        {
            Prisoners = [new Prisoner(yellowRaja, Green), new Prisoner(blackPawn, Yellow)],
        };

        // Act
        double underEscapes = this._rules.MeasuresOf(state, Black)[7];

        // Assert
        Assert.Equal(this._rules.WorthOf(Chaturaji2027Pieces.Raja), underEscapes);
    }

    [Fact]
    public void MeasuresOf_WhenItsRajaSitsOnAnEnemysThroneWhereAnEnemyCouldTakeIt_CountsItAndTheThroneInDanger()
    {
        // Arrange - Black's Raja on Yellow's throne, a5, where Red's Elephant on a8 could take it; Yellow's Pawn on h8
        // is Black's to command
        GameState state = this.StateWith(
            (YellowThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(0, 7), Piece(2, Chaturaji2027Pieces.Elephant, Red)),
            (Grid.CellAt(7, 7), Piece(3, Chaturaji2027Pieces.Pawn, Yellow))
        );

        // Act
        ImmutableList<double> black = this._rules.MeasuresOf(state, Black);

        // Assert - its leaders attacked, its thrones in danger, the pieces of others it commands
        Assert.Equal([1d, 1d, 1d], black.Skip(4).Take(3));
    }

    [Fact]
    public void MeasuresOf_WhenAnEnemyRajaCouldStepOntoItsEmptyThrone_CountsTheThroneInDanger()
    {
        // Arrange - Black's Raja on d4, far from Yellow's on e2, which could step onto Black's throne, d1
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(4, 1), Piece(2, Chaturaji2027Pieces.Raja, Yellow))
        );

        // Act
        ImmutableList<double> black = this._rules.MeasuresOf(state, Black);

        // Assert
        Assert.Equal([0d, 1d, 0d], black.Skip(4).Take(3));
    }

    [Fact]
    public void MeasuresOf_WhenItsRajaSitsSafeOnItsOwnThroneAndAnAllyHasNone_CountsOnlyTheAllysPiecesItCommands()
    {
        // Arrange - Black's Raja on its throne, d1, out of reach of Yellow's Pawn on h8; Green, without its Raja, has
        // a Pawn on e7
        GameState state = this.StateWith(
            (BlackThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(7, 7), Piece(2, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(4, 6), Piece(3, Chaturaji2027Pieces.Pawn, Green))
        );

        // Act
        ImmutableList<double> black = this._rules.MeasuresOf(state, Black);

        // Assert
        Assert.Equal([0d, 0d, 1d], black.Skip(4).Take(3));
    }

    [Fact]
    public void MeasuresOf_WhenAPawnHasJustStarted_CountsItFarFromPromoting()
    {
        // Arrange - Black's Pawn on a2, six rows short of the far edge
        GameState state = this.StateWith((Grid.CellAt(0, 1), Piece(1, Chaturaji2027Pieces.Pawn, Black)));

        // Act
        double near = this._rules.MeasuresOf(state, Black)[1];

        // Assert
        Assert.Equal(1 / 6d, near, 6);
    }

    [Fact]
    public void Apply_WhenMovingToAnEmptySquare_MovesThePieceAndScoresNothing()
    {
        // Arrange
        GameState state = this.Later() with { IdlePasses = 5 };
        MoveAction pawnForward = new(Black, Grid.CellAt(0, 1), Grid.CellAt(0, 2));
        Piece pawn = state.Position.PieceAt(pawnForward.From)!;

        // Act
        Transition transition = this._rules.Apply(state, pawnForward);

        // Assert
        Assert.Equal(
            [new PieceMoved(pawn, pawnForward.From, pawnForward.To, Black), new TurnPassed(Black, Yellow)],
            transition.Events
        );
        Assert.Equal(0, transition.State.IdlePasses);
    }

    [Fact]
    public void Apply_WhenCapturing_ScoresThePieceAndTakesItPrisoner()
    {
        // Arrange
        Piece elephant = Piece(1, Chaturaji2027Pieces.Elephant, Black);
        Piece horse = Piece(2, Chaturaji2027Pieces.Horse, Yellow);
        GameState state = this.StateWith(
            (Grid.CellAt(0, 0), elephant),
            (Grid.CellAt(0, 5), horse),
            (Grid.CellAt(6, 1), Piece(3, Chaturaji2027Pieces.Pawn, Red))
        );
        MoveAction capture = new(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5));

        // Act
        Transition transition = this._rules.Apply(state, capture);

        // Assert
        Assert.Equal((3, new PieceCaptured(horse, Black, 3)), (transition.State.Scores[Black], transition.Events[1]));
        Assert.Equal([new Prisoner(horse, Black)], transition.State.Prisoners);
    }

    [Fact]
    public void Apply_WhenARajaEntersAnEnemyThrone_ScoresItsOwnerTheBonus()
    {
        // Arrange
        Piece raja = Piece(1, Chaturaji2027Pieces.Raja, Black);
        GameState state = this.StateWith(
            (Grid.CellAt(1, 3), raja),
            (Grid.CellAt(6, 1), Piece(2, Chaturaji2027Pieces.Pawn, Red))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(1, 3), YellowThrone));

        // Assert
        Assert.Equal((1, new ThroneEntered(raja, Yellow, 1)), (transition.State.Scores[Black], transition.Events[1]));
    }

    [Theory]
    [InlineData(Chaturaji2027PiecesKind.Raja, 4, 6)]
    [InlineData(Chaturaji2027PiecesKind.Pawn, 0, 3)]
    public void Apply_WhenAnythingButARajaEntersAThroneOrARajaEntersAnAllysThrone_ScoresNoBonus(
        Chaturaji2027PiecesKind kind,
        int fromColumn,
        int fromRow
    )
    {
        // Arrange - Green's throne is at e8; Yellow's at a5
        GameState state = this.StateWith(
            (Grid.CellAt(fromColumn, fromRow), Piece(1, KindOf(kind), Black)),
            (Grid.CellAt(6, 1), Piece(2, Chaturaji2027Pieces.Pawn, Red))
        );
        CellId target = kind == Chaturaji2027PiecesKind.Raja ? Grid.CellAt(4, 7) : YellowThrone;
        MoveAction move = new(Black, Grid.CellAt(fromColumn, fromRow), target);

        // Act
        Transition transition = this._rules.Apply(state, move);

        // Assert
        Assert.Equal(0, transition.State.Scores[Black]);
    }

    [Fact]
    public void Apply_WhenTakingARajaOnItsOwnThrone_ScoresTheBonusOnTop()
    {
        // Arrange
        Piece raja = Piece(2, Chaturaji2027Pieces.Raja, Red);
        GameState state = this.StateWith(
            (Grid.CellAt(7, 0), Piece(1, Chaturaji2027Pieces.Elephant, Black)),
            (RedThrone, raja),
            (Grid.CellAt(0, 7), Piece(3, Chaturaji2027Pieces.Pawn, Yellow))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(7, 0), RedThrone));

        // Assert
        Assert.Equal(
            (7, new RajaCapturedOnThrone(raja, Black, 2)),
            (transition.State.Scores[Black], transition.Events[2])
        );
    }

    [Fact]
    public void Apply_WhenTakingARajaOnAnotherSeatsThrone_ScoresTheForeignThroneBonusOnTop()
    {
        // Arrange - Red's Raja sitting on Yellow's throne, taken there by Black's Elephant (the user, 2026-12-24: "Is
        // there no bonus for capture on a foreign throne? That seems like a gap we should fill")
        Piece raja = Piece(2, Chaturaji2027Pieces.Raja, Red);
        GameState state = this.StateWith(
            (Grid.CellAt(0, 0), Piece(1, Chaturaji2027Pieces.Elephant, Black)),
            (YellowThrone, raja),
            (Grid.CellAt(7, 7), Piece(3, Chaturaji2027Pieces.Pawn, Yellow))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), YellowThrone));

        // Assert
        Assert.Equal(
            (6, new RajaCapturedOnThrone(raja, Black, 1) { Throne = Yellow }),
            (transition.State.Scores[Black], transition.Events[2])
        );
    }

    [Fact]
    public void Apply_WhenABoatCompletesEveryArmysBoatOnOneSquare_TakesTheEnemiesBoatsAndScoresTheTriumph()
    {
        // Arrange - rules.md §9: Black's Boat leaps from b2 to d4, beside Yellow's on e4, Green's on d5 and Red's on
        // e5; every Raja far off, on its throne
        GameState state = this.Triumph(Piece(4, Chaturaji2027Pieces.Boat, Red));

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(1, 1), Grid.CellAt(3, 3)));

        // Assert - Yellow's and Red's Boats taken, 2 each; Black scores them twice, Green once; the capturing Boats,
        // Black's and Green's, shared
        Assert.Equal(
            (8, 4, "1,3", false, false, new BoatTriumph(Black, Green, 4)),
            (
                transition.State.Scores[Black],
                transition.State.Scores[Green],
                string.Join(",", transition.State.Shared.Select(piece => piece.Value).Order()),
                transition.State.Position.Occupants.ContainsKey(Grid.CellAt(4, 3)),
                transition.State.Position.Occupants.ContainsKey(Grid.CellAt(4, 4)),
                transition.Events.OfType<BoatTriumph>().Last()
            )
        );
    }

    [Fact]
    public void Apply_WhenABoatEscapesHomeToCompleteEveryArmysBoatOnOneSquare_MakesATriumph()
    {
        // Arrange - Stated 2026-11-26, escaping counts: Black's Boat, held by Yellow, escapes on double Boats home to
        // a1, beside Yellow's on b1, Green's on a2 and Red's on b2
        GameState state = this.WithRajas(
            (Grid.CellAt(1, 0), Piece(2, Chaturaji2027Pieces.Boat, Yellow)),
            (Grid.CellAt(0, 1), Piece(3, Chaturaji2027Pieces.Boat, Green)),
            (Grid.CellAt(1, 1), Piece(4, Chaturaji2027Pieces.Boat, Red))
        ) with
        {
            Dice = [1, 1],
            Prisoners = [new Prisoner(Piece(0, Chaturaji2027Pieces.Boat, Black), Yellow)],
        };

        // Act
        Transition transition = this._rules.Apply(state, new EscapeAction(Black, new PieceId(0), Grid.CellAt(0, 0)));

        // Assert - Yellow's and Red's Boats taken and the triumph scored, as by a move
        Assert.Equal((8, 4), (transition.State.Scores[Black], transition.State.Scores[Green]));
    }

    [Fact]
    public void Apply_WhenAPawnIsPromotedIntoABoatCompletingEveryArmysBoatOnOneSquare_MakesATriumph()
    {
        // Arrange - Stated 2026-11-26, promoting counts: Black's Pawn on b8, its far edge, becomes Black's Boat, held
        // by Red, beside Yellow's on c8, Green's on b7 and Red's on c7
        GameState state = this.WithRajas(
            (Grid.CellAt(1, 7), Piece(5, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(2, 7), Piece(2, Chaturaji2027Pieces.Boat, Yellow)),
            (Grid.CellAt(1, 6), Piece(3, Chaturaji2027Pieces.Boat, Green)),
            (Grid.CellAt(2, 6), Piece(4, Chaturaji2027Pieces.Boat, Red))
        ) with
        {
            Prisoners = [new Prisoner(Piece(1, Chaturaji2027Pieces.Boat, Black), Red)],
        };

        // Act
        Transition transition = this._rules.Apply(state, new PromoteAction(Black, Grid.CellAt(1, 7), new PieceId(1)));

        // Assert - the promoted Boat and Green's shared
        Assert.Equal(
            (8, 4, "1,3"),
            (
                transition.State.Scores[Black],
                transition.State.Scores[Green],
                string.Join(",", transition.State.Shared.Select(piece => piece.Value).Order())
            )
        );
    }

    [Theory]
    [InlineData(1, 1, 3, 3, false)]
    [InlineData(2, 2, 0, 0, true)]
    [InlineData(5, 5, 7, 7, true)]
    public void Apply_WhenABoatMakesNoSquareOfEveryArmysBoats_MakesNoTriumph(
        int fromColumn,
        int fromRow,
        int toColumn,
        int toRow,
        bool hasRedBoat
    )
    {
        // Arrange - a second Black Boat on e5, where Red's would be, so only three armies'; or Black's Boat going to a
        // corner, nowhere near the others
        GameState state = this.Triumph(Piece(4, Chaturaji2027Pieces.Boat, hasRedBoat ? Red : Black));
        GameState moving = state with
        {
            Position = state.Position.Relocate(Grid.CellAt(1, 1), Grid.CellAt(fromColumn, fromRow)),
        };

        // Act
        Transition transition = this._rules.Apply(
            moving,
            new MoveAction(Black, Grid.CellAt(fromColumn, fromRow), Grid.CellAt(toColumn, toRow))
        );

        // Assert
        Assert.Equal(
            (0, true),
            (transition.State.Scores[Black], transition.State.Shared.IsEmpty)
        );
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void LegalActions_WhenABoatIsShared_LetItsOwnersAllyMoveIt(int seat, bool mayMove)
    {
        // Arrange - Black's Boat on b2, shared after a triumph; Green (2), its ally, or Yellow (1), an enemy, to move
        GameState state = this.Triumph(Piece(4, Chaturaji2027Pieces.Boat, Red)) with
        {
            DecidingSeat = new SeatId(seat),
            Shared = [new PieceId(1)],
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            mayMove,
            actions.Contains(new MoveAction(new SeatId(seat), Grid.CellAt(1, 1), Grid.CellAt(3, 3)))
        );
    }

    [Fact]
    public void Apply_WhenASharedBoatIsTaken_IsNoLongerShared()
    {
        // Arrange - Black's shared Boat on b2; Yellow's Elephant on b8 takes it
        GameState state = this.StateWith(
            (Grid.CellAt(1, 1), Piece(1, Chaturaji2027Pieces.Boat, Black)),
            (Grid.CellAt(1, 7), Piece(2, Chaturaji2027Pieces.Elephant, Yellow)),
            (Grid.CellAt(7, 7), Piece(3, Chaturaji2027Pieces.Pawn, Green))
        ) with
        {
            DecidingSeat = Yellow,
            Shared = [new PieceId(1)],
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Yellow, Grid.CellAt(1, 7), Grid.CellAt(1, 1)));

        // Assert
        Assert.Empty(transition.State.Shared);
    }

    [Theory]
    [InlineData("elephant")]
    [InlineData("pawn")]
    public void Apply_WhenAnAllyMovesAnotherAllysPieceToTakeOne_SharesThePointsTheMoverTheOddOne(string kind)
    {
        // Arrange - the user, 2026-12-18: "when both players are somehow involved in a capture ... perhaps the points
        // should be somehow divided ... no points should be added or lost to rounding"; Green moves Black's shared
        // Boat, b2 to d4, taking Yellow's piece there
        GameState state = this.StateWith(
            (Grid.CellAt(1, 1), Piece(1, Chaturaji2027Pieces.Boat, Black)),
            (Grid.CellAt(3, 3), Piece(2, new PieceKindId(kind), Yellow)),
            (Grid.CellAt(7, 7), Piece(3, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(6, 0), Piece(4, Chaturaji2027Pieces.Pawn, Red)),
            (Grid.CellAt(0, 7), Piece(5, Chaturaji2027Pieces.Pawn, Green))
        ) with
        {
            DecidingSeat = Green,
            Shared = [new PieceId(1)],
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Green, Grid.CellAt(1, 1), Grid.CellAt(3, 3)));

        // Assert - in Chaturaji 2027 too (open question Q8, answered 2026-12-23)
        int points = transition.Events.OfType<PieceCaptured>().Single().Points;
        int green = transition.State.Scores[Green] - state.Scores[Green];
        int black = transition.State.Scores[Black] - state.Scores[Black];
        Assert.Equal(((points + 1) / 2, points / 2), (green, black));
    }

    [Fact]
    public void Apply_WhenTheLastEnemyPieceIsTaken_EndsTheGameWithThatTeamWinning()
    {
        // Arrange
        GameState state = this.StateWith(
            (Grid.CellAt(0, 0), Piece(1, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(0, 5), Piece(2, Chaturaji2027Pieces.Horse, Yellow))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        GameOutcome won = new([Black, Green], "one-team-left", "only one team has pieces left");
        Assert.Equal((null, won), (transition.State.DecidingSeat, transition.State.Outcome));
        Assert.Equal(new GameEnded(won), transition.Events[^1]);
        Assert.Empty(this._rules.LegalActions(transition.State));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void Apply_WhenAnEnemyRajaIsTakenAndATeamLosesWithoutLeaders_EndsTheGameOnlyIfSoChosenAndItWasTheLast(
        bool isChosen,
        bool hasRedRaja,
        bool isOver
    )
    {
        // Arrange - Black's Elephant takes Yellow's Raja, its team's last leader unless Red, its ally, has one;
        // Yellow's Horse plays on
        (CellId Cell, Piece Piece)[] pieces =
        [
            (Grid.CellAt(0, 0), Piece(1, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(0, 5), Piece(2, Chaturaji2027Pieces.Raja, Yellow)),
            (Grid.CellAt(7, 7), Piece(3, Chaturaji2027Pieces.Horse, Yellow)),
            (Grid.CellAt(3, 3), Piece(4, Chaturaji2027Pieces.Raja, Black)),
        ];
        (CellId Cell, Piece Piece) redRaja = (Grid.CellAt(5, 1), Piece(5, Chaturaji2027Pieces.Raja, Red));
        GameState state = this.StateWith(hasRedRaja ? [.. pieces, redRaja] : pieces) with
        {
            IsLostWithoutLeaders = isChosen,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        GameOutcome won = new([Black, Green], "leaders-lost", "only one team has a leader left");
        Assert.Equal(isOver ? won : null, transition.State.Outcome);
    }

    [Fact]
    public void Apply_WhenNoTeamHasALeaderLeftAndTheyLoseWithoutLeaders_EndsTheGameInADraw()
    {
        // Arrange - Black's Elephant takes Yellow's Raja, the last leader on the board
        GameState state = this.StateWith(
            (Grid.CellAt(0, 0), Piece(1, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(0, 5), Piece(2, Chaturaji2027Pieces.Raja, Yellow)),
            (Grid.CellAt(7, 7), Piece(3, Chaturaji2027Pieces.Horse, Yellow))
        ) with
        {
            IsLostWithoutLeaders = true,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        Assert.Equal(
            new GameOutcome([], "leaders-lost", "no team has a leader left: a draw"),
            transition.State.Outcome
        );
    }

    [Theory]
    [InlineData(5, 8, 3)]
    [InlineData(4, 12, 5)]
    public void Apply_WhenTheLastEnemyRajaIsTakenByOneCommandingAnAlly_CreatesTheEmpire(
        int row,
        int score,
        int empire
    )
    {
        // Arrange - Green has no Raja, so Black commands it; Red's Raja is gone; Yellow's is on a6, or a5, its throne
        GameState state = this.Empire(Grid.CellAt(3, 3), hasGreenRaja: false, yellowRajaRow: row);

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, row)));

        // Assert
        Assert.Equal([new EmpireCreated(Black, empire)], transition.Events.OfType<EmpireCreated>());
        Assert.Equal(score, transition.State.Scores[Black]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Apply_WhenTheTurnComesToOneCommandingEveryPiece_ScoresTheBonusOnce(bool hasRetiredRed)
    {
        // Arrange - Green has no Raja, so Black commands it; Red has nothing, or only its Raja, retired
        GameState state = this.EveryPiece(hasRetiredRed);

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Green));

        // Assert
        Assert.Equal([new EveryPieceCommanded(Black, 2)], transition.Events.OfType<EveryPieceCommanded>());
        Assert.Equal((2, true), (transition.State.Scores[Black], transition.State.IsEveryPieceScored));
    }

    [Fact]
    public void Apply_WhenARajaTakesTheThroneThatLeavesItCommandingEveryPieceWithDiceLeft_ScoresTheBonus()
    {
        // Arrange - Black's Raja beside Yellow's throne, with a 5 to move it and a 6 still to use
        GameState every = this.EveryPiece(hasRetiredRed: false);
        GameState state = every with
        {
            DecidingSeat = Black,
            Position = every.Position.Relocate(YellowThrone, Grid.CellAt(1, 4)),
            Dice = [5, 6],
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(1, 4), YellowThrone));

        // Assert
        Assert.Equal([new EveryPieceCommanded(Black, 2)], transition.Events.OfType<EveryPieceCommanded>());
        Assert.Equal((3, Black), (transition.State.Scores[Black], transition.State.DecidingSeat));
    }

    [Fact]
    public void Apply_WhenEveryPieceIsCommandedAgainBeforeEverySeatIsBackOnTheBoard_ScoresNothingMore()
    {
        // Arrange - the bonus already scored, and not every seat on the board since
        GameState state = this.EveryPiece(hasRetiredRed: false) with { IsEveryPieceScored = true };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Green));

        // Assert
        Assert.Empty(transition.Events.OfType<EveryPieceCommanded>());
        Assert.Equal((0, true), (transition.State.Scores[Black], transition.State.IsEveryPieceScored));
    }

    [Fact]
    public void Apply_WhenEverySeatIsOnTheBoard_LetsTheBonusForCommandingEveryPieceBeScoredAgain()
    {
        // Arrange - the bonus scored once, and every seat back on the board
        GameState state = this.Later() with { IsEveryPieceScored = true };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.False(transition.State.IsEveryPieceScored);
    }

    [Fact]
    public void Apply_WhenARajaStepsBackOntoAThroneItLeftIdly_FarmsTheEntrysPoint()
    {
        // Arrange - Black's Raja stepped off Yellow's throne to b6, idly, and has done nothing since
        GameState state = this.Farm(Grid.CellAt(1, 5)) with { SteppedOff = [Black] };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(1, 5), YellowThrone));

        // Assert
        Assert.Equal(
            (1, 1, false),
            (
                transition.State.Scores[Black],
                transition.State.Farmed.GetValueOrDefault(Black),
                transition.State.SteppedOff.Contains(Black)
            )
        );
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Apply_WhenARajaStepsOffAnEnemyThrone_IsIdleOnlyIfItAttacksAndGuardsNothingThere(
        bool isGuarding,
        bool isIdle
    )
    {
        // Arrange - Black's Raja on Yellow's throne, with Black's Pawn on c4, beside b5, if guarding
        GameState farm = this.Farm(YellowThrone) with { Farmed = ImmutableDictionary<SeatId, int>.Empty.Add(Black, 2) };
        GameState state = isGuarding
            ? farm with { Position = farm.Position.Place(Grid.CellAt(2, 3), Piece(4, Chaturaji2027Pieces.Pawn, Black)) }
            : farm;

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, YellowThrone, Grid.CellAt(1, 4)));

        // Assert
        Assert.Equal(
            (isIdle, isIdle ? 2 : 0),
            (transition.State.SteppedOff.Contains(Black), transition.State.Farmed.GetValueOrDefault(Black))
        );
    }

    [Fact]
    public void Apply_WhenAFarmerMovesAnythingElse_StopsFarmingAndKeepsWhatItFarmed()
    {
        // Arrange - Black farmed 3 points and stepped off; now it moves its Pawn
        GameState farm = this.Farm(Grid.CellAt(1, 5));
        GameState state = farm with
        {
            Position = farm.Position.Place(Grid.CellAt(6, 1), Piece(4, Chaturaji2027Pieces.Pawn, Black)),
            Scores = farm.Scores.SetItem(Black, 3),
            Farmed = ImmutableDictionary<SeatId, int>.Empty.Add(Black, 3),
            SteppedOff = [Black],
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(6, 1), Grid.CellAt(6, 2)));

        // Assert
        Assert.Equal(
            (3, 0, false),
            (
                transition.State.Scores[Black],
                transition.State.Farmed.Count,
                transition.State.SteppedOff.Contains(Black)
            )
        );
    }

    [Fact]
    public void Apply_WhenAFarmersRajaIsTaken_ItLosesWhatItFarmedAndItsCaptorScoresTwiceThat()
    {
        // Arrange - Black farmed 2 of its 3 points; Yellow's Elephant on c8 takes its Raja on c3
        GameState farm = this.Farm(Grid.CellAt(2, 2));
        GameState state = farm with
        {
            Position = farm.Position.Place(Grid.CellAt(2, 7), Piece(10, Chaturaji2027Pieces.Elephant, Yellow)),
            DecidingSeat = Yellow,
            Scores = farm.Scores.SetItem(Black, 3),
            Farmed = ImmutableDictionary<SeatId, int>.Empty.Add(Black, 2),
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Yellow, Grid.CellAt(2, 7), Grid.CellAt(2, 2)));

        // Assert
        Assert.Equal(
            [new FarmedPointsLost(Black, Yellow, 2, 4)],
            transition.Events.OfType<FarmedPointsLost>()
        );
        Assert.Equal(
            (1, 9, 0),
            (transition.State.Scores[Black], transition.State.Scores[Yellow], transition.State.Farmed.Count)
        );
    }

    [Fact]
    public void Apply_WhenAFarmersRajaIsTakenByItsOwnTeam_ItLosesWhatItFarmedAndNoOneScores()
    {
        // Arrange - Green commands Red's Pawn, which takes Black's farming Raja on e7; Yellow's Raja holds Black's
        // throne
        GameState state = this.StateWith(
            (RedThrone, Piece(19, Chaturaji2027Pieces.Raja, Green)),
            (Grid.CellAt(5, 5), Piece(2, Chaturaji2027Pieces.Pawn, Red)),
            (Grid.CellAt(4, 6), Piece(3, Chaturaji2027Pieces.Raja, Black)),
            (BlackThrone, Piece(11, Chaturaji2027Pieces.Raja, Yellow))
        ) with
        {
            DecidingSeat = Green,
            Scores = this.Later().Scores.SetItem(Black, 2),
            Farmed = ImmutableDictionary<SeatId, int>.Empty.Add(Black, 2),
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Green, Grid.CellAt(5, 5), Grid.CellAt(4, 6)));

        // Assert
        Assert.Equal([new FarmedPointsLost(Black, Green, 2, 0)], transition.Events.OfType<FarmedPointsLost>());
        Assert.Equal((0, 0), (transition.State.Scores[Black], transition.State.Scores[Green]));
    }

    [Fact]
    public void Apply_WhenAFarmerLetsAPieceEscape_StopsFarming()
    {
        // Arrange - Black farmed a point
        GameState state = this.Escapes() with
        {
            Dice = [5, 5],
            Farmed = ImmutableDictionary<SeatId, int>.Empty.Add(Black, 1),
            SteppedOff = [Black],
        };

        // Act
        Transition transition = this._rules.Apply(state, new EscapeAction(Black, new PieceId(3), BlackThrone));

        // Assert
        Assert.Equal((0, 0), (transition.State.Farmed.Count, transition.State.SteppedOff.Count));
    }

    [Fact]
    public void Apply_WhenTheLastEnemyRajaIsTakenWithBlacksRajaOnGreensThrone_CreatesTheEmpire()
    {
        // Arrange - Green has its Raja, but Black's sits on Green's throne
        GameState state = this.Empire(GreenThrone, hasGreenRaja: true);

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        Assert.Equal([new EmpireCreated(Black, 3)], transition.Events.OfType<EmpireCreated>());
    }

    [Fact]
    public void Apply_WhenTheLastEnemyRajaComesBackAndIsTakenAgain_CreatesTheEmpireAgainAndKeepsTheFirst()
    {
        // Arrange - the empire created once; then Yellow's Raja is back on a7, as by a ransom, on Black's next turn
        GameState state = this.Empire(GreenThrone, hasGreenRaja: true);
        GameState first = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5))).State;
        GameState returned = state with
        {
            Position = first.Position.Place(Grid.CellAt(0, 6), Piece(11, Chaturaji2027Pieces.Raja, Yellow)),
            Scores = first.Scores,
        };

        // Act
        Transition transition = this._rules.Apply(
            returned,
            new MoveAction(Black, Grid.CellAt(0, 5), Grid.CellAt(0, 6))
        );

        // Assert - each time 5 for the Raja and 3 for the empire
        Assert.Equal([new EmpireCreated(Black, 3)], transition.Events.OfType<EmpireCreated>());
        Assert.Equal(16, transition.State.Scores[Black]);
    }

    [Fact]
    public void Apply_WhenTheLastEnemyRajaIsTakenByOneCommandingNoAlly_CreatesNoEmpire()
    {
        // Arrange - Black's Raja holds Red's throne, an enemy's; Green has its Raja
        GameState state = this.Empire(RedThrone, hasGreenRaja: true);

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        Assert.Equal((5, false), (transition.State.Scores[Black], transition.Events.OfType<EmpireCreated>().Any()));
    }

    [Fact]
    public void Apply_WhenAnotherEnemyRajaIsLeft_CreatesNoEmpire()
    {
        // Arrange - Red's Raja is still on the board
        GameState empire = this.Empire(Grid.CellAt(3, 3), hasGreenRaja: false);
        GameState state = empire with
        {
            Position = empire.Position.Place(Grid.CellAt(7, 7), Piece(27, Chaturaji2027Pieces.Raja, Red)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        Assert.DoesNotContain(transition.Events, happened => happened is EmpireCreated);
    }

    [Fact]
    public void Apply_WhenTheCaptorCommandsNoAllyButItsAllyDoes_CreatesTheEmpireForTheAllyOnly()
    {
        // Arrange - Green, with no Raja, takes with its Elephant; Black, with its Raja, commands Green
        GameState empire = this.Empire(Grid.CellAt(3, 3), hasGreenRaja: false);
        GameState state = empire with
        {
            DecidingSeat = Green,
            Position = empire.Position.Place(Grid.CellAt(0, 0), Piece(18, Chaturaji2027Pieces.Elephant, Green)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Green, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        Assert.Equal([new EmpireCreated(Black, 1)], transition.Events.OfType<EmpireCreated>());
        Assert.Equal((1, 5), (transition.State.Scores[Black], transition.State.Scores[Green]));
    }

    [Fact]
    public void Apply_WhenOnlyRajasAreLeft_EndsTheGameInADraw()
    {
        // Arrange
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(4, 4), Piece(2, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(7, 0), Piece(3, Chaturaji2027Pieces.Raja, Red))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(4, 4)));

        // Assert
        Assert.Equal(
            (true, "only Rajas are left, an honourable peace"),
            (transition.State.Outcome?.IsDraw, transition.State.Outcome?.Reason)
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BlockadesAt_WhenAPieceNothingBlocksSoOrNoneStands_GivesNone(bool hasPiece)
    {
        // Arrange - a Horse here leaps over anything; or an empty cell
        GameState state = hasPiece
            ? this.StateWith((Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Horse, Black)))
            : this.StateWith();

        // Act
        Blockades blockades = this._rules.BlockadesAt(state, Grid.CellAt(3, 3));

        // Assert
        Assert.Equal((0, 0), (blockades.Blockers.Count, blockades.Blocked.Count));
    }

    [Theory]
    [InlineData("pawn", true)]
    [InlineData("raja", false)]
    [InlineData(null, false)]
    public void FacingAt_WhenAPieceStands_GivesItsArmysForwardOnlyIfItsMovesDependOnIt(string? kind, bool isFacing)
    {
        // Arrange - a Pawn moves forward only; a Raja alike every way round; or an empty cell (the user, 2026-12-11:
        // "a thin faint arrow showing which way it can/will go")
        GameState state = kind is null
            ? this.StateWith()
            : this.StateWith((Grid.CellAt(3, 3), Piece(1, new PieceKindId(kind), Black)));

        // Act
        Direction? facing = this._rules.FacingAt(state, Grid.CellAt(3, 3));

        // Assert
        Assert.Equal(isFacing ? state.SeatOf(Black).Forward : null, facing);
    }

    [Fact]
    public void Apply_WhenTheArmiesStartWithOnlyRajas_EndsTheGameInADrawBeforeAnyoneRollsOrMoves()
    {
        // Arrange - every piece dealt a leader (the user's report of 2026-12-05: drawn only after Black's first move,
        // which even took a leader); the seats about to roll for who goes first
        GameState state = this._rules.CreateInitialState() with
        {
            Position = Position.Empty
                .Place(Grid.CellAt(3, 0), Piece(1, Chaturaji2027Pieces.Raja, Black))
                .Place(Grid.CellAt(0, 4), Piece(2, Chaturaji2027Pieces.Raja, Red)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new DiceAction(Black, [6]));

        // Assert
        Assert.Equal(
            (true, "only Rajas are left, an honourable peace", 0),
            (
                transition.State.Outcome?.IsDraw,
                transition.State.Outcome?.Reason,
                transition.Events.OfType<RollOffRolled>().Count()
            )
        );
    }

    [Fact]
    public void Apply_WhenAGameDrawnBeforeItsFirstRollIsRolledFor_IsIllegal()
    {
        // Arrange - only Rajas dealt, the game drawn at the first roll for who goes first
        GameState state = this._rules.CreateInitialState() with
        {
            Position = Position.Empty.Place(Grid.CellAt(3, 0), Piece(1, Chaturaji2027Pieces.Raja, Black)),
        };
        GameState drawn = this._rules.Apply(state, new DiceAction(Black, [6])).State;

        // Act
        Exception? thrown = Record.Exception(() => this._rules.Apply(drawn, new DiceAction(Black, [6])));

        // Assert
        _ = Assert.IsType<IllegalActionException>(thrown);
    }

    [Fact]
    public void Apply_WhenNothingIsOnTheBoardYet_RollsForWhoGoesFirstAsEver()
    {
        // Arrange
        GameState state = this._rules.CreateInitialState() with { Position = Position.Empty };

        // Act
        Transition transition = this._rules.Apply(state, new DiceAction(Black, [6]));

        // Assert - not drawn for want of anything but leaders
        Assert.Equal(
            (new RollOffRolled(Black, 6), false),
            (
                Assert.Single(transition.Events.OfType<RollOffRolled>()),
                transition.State.Outcome?.Ending == Chaturaji2027Endings.OnlyRajasLeft
            )
        );
    }

    [Fact]
    public void Apply_WhenAGameWithoutDiceHasBegunWithOnlyRajas_EndsItOnlyAfterTheMove()
    {
        // Arrange - Black's Raja and Red's, the first turn begun
        GameState opened = this._rules.WithoutDice(this._rules.CreateInitialState());
        GameState state = opened with
        {
            Position = Position.Empty
                .Place(Grid.CellAt(3, 0), Piece(1, Chaturaji2027Pieces.Raja, Black))
                .Place(Grid.CellAt(0, 4), Piece(2, Chaturaji2027Pieces.Raja, Red)),
            TurnStart = new TurnStart(opened.TurnNumber, 0, 0),
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 0), Grid.CellAt(3, 1)));

        // Assert - the Raja moved, then the game ended
        Assert.Equal(
            (true, true),
            (
                transition.State.Outcome?.IsDraw,
                transition.State.Position.Occupants.ContainsKey(Grid.CellAt(3, 1))
            )
        );
    }

    [Fact]
    public void Apply_WhenAGameWithoutDiceStartsWithOnlyLeadersOfSeveralKinds_EndsItInADrawSayingSoBeforeAnyMove()
    {
        // Arrange - Elephants leaders too; Black's Elephant and Red's Raja, the game opened without dice
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Leaders = [Chaturaji2027Pieces.Raja, Chaturaji2027Pieces.Elephant],
            }
        );
        GameState state = rules.WithoutDice(rules.CreateInitialState()) with
        {
            Position = Position.Empty
                .Place(Grid.CellAt(3, 0), Piece(1, Chaturaji2027Pieces.Elephant, Black))
                .Place(Grid.CellAt(0, 4), Piece(2, Chaturaji2027Pieces.Raja, Red)),
        };

        // Act
        Transition transition = rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 0), Grid.CellAt(3, 1)));

        // Assert - the Elephant has not moved
        Assert.Equal(
            (true, "only leaders are left, an honourable peace", true),
            (
                transition.State.Outcome?.IsDraw,
                transition.State.Outcome?.Reason,
                transition.State.Position.Occupants.ContainsKey(Grid.CellAt(3, 0))
            )
        );
    }

    [Theory]
    [InlineData(3, "0,2")]
    [InlineData(0, "")]
    public void Apply_WhenNoOneHasMovedForThreeRounds_EndsTheGameOnPoints(int blacksPoints, string winners)
    {
        // Arrange
        GameState state = this.Later() with
        {
            IdlePasses = 11,
            Scores = this.Later().Scores.SetItem(Black, blacksPoints),
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        GameOutcome? outcome = transition.State.Outcome;
        Assert.Equal(
            (winners, "no one moved for 3 rounds, so points decide"),
            (string.Join(',', outcome!.Winners.Select(seat => seat.Value)), outcome.Reason)
        );
    }

    [Theory]
    [InlineData(0, 1, null, 0)]
    [InlineData(3, 4, null, 1)]
    [InlineData(5, 6, Chaturaji2027Endings.Repeated, 0)]
    public void Apply_WhenATurnEndsWhereTheGameHasBeen_CountsItTillThreeRoundsEndTheGame(
        int repeated,
        int expected,
        string? ending,
        int warned
    )
    {
        // Arrange - two seats playing: Black moves its Pawn and passes, as it did once before
        GameState start = this.PawnAndBoat() with { Dice = [5, 1] };
        MoveAction pawnForward = new(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4));
        GameState before = this._rules.Apply(this._rules.Apply(start, pawnForward).State, new PassAction(Black)).State;
        GameState again = this._rules.Apply(start with { Seen = before.Seen, RepeatedTurns = repeated }, pawnForward)
            .State;

        // Act
        Transition transition = this._rules.Apply(again, new PassAction(Black));

        // Assert
        Assert.Equal(
            (0, expected, ending, warned),
            (
                before.RepeatedTurns,
                transition.State.RepeatedTurns,
                transition.State.Outcome?.Ending,
                transition.Events.Count(happened => happened == new RepetitionWarned(Yellow, 2))
            )
        );
    }

    [Fact]
    public void Apply_WhenTheSafetyNetsAreSetTighter_EndsTheGameAtTheirLimits()
    {
        // Arrange - one idle round, of four seats
        Chaturaji2027Rules rules = new(new SafetyNets(1, 50, 3));
        GameState state = this.Later() with { IdlePasses = 3 };

        // Act
        Transition transition = rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(Chaturaji2027Endings.Idle, transition.State.Outcome?.Ending);
    }

    [Fact]
    public void Apply_WhenATurnIsPassedIdly_LeavesTheCountOfRepeatedTurnsToTheIdleCount()
    {
        // Arrange
        GameState state = this.Later() with { RepeatedTurns = 2 };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal((2, 1), (transition.State.RepeatedTurns, transition.State.Seen.Count));
    }

    [Fact]
    public void Apply_WhenATurnEndsWithACapture_ForgetsEveryPositionBeforeIt()
    {
        // Arrange - Black's Raja takes Yellow's Pawn with its last die, whether its turn then passes or not
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(4, 4), Piece(2, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(4, 5), Piece(4, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(7, 0), Piece(3, Chaturaji2027Pieces.Raja, Red))
        ) with
        {
            Dice = [5],
            Seen = [1L, 2L],
            RepeatedTurns = 3,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(4, 4)));

        // Assert
        Assert.Equal((0, false), (transition.State.RepeatedTurns, transition.State.Seen.Overlaps([1L, 2L])));
    }

    [Theory]
    [InlineData(159, 40, 10)]
    [InlineData(195, 49, 1)]
    public void Apply_WhenATurnPassesNearTheEndOfQuietRounds_WarnsEveryoneTheGameMayEnd(
        int turns,
        int rounds,
        int left
    )
    {
        // Arrange - four seats playing: 160 turns are 40 rounds
        GameState state = this.Later() with { TurnsSinceCapture = turns };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(
            (turns + 1, new QuietWarned(transition.State.DecidingSeat!.Value, rounds, left)),
            (transition.State.TurnsSinceCapture, transition.Events.OfType<QuietWarned>().Single())
        );
    }

    [Theory]
    [InlineData(199, true, 0)]
    [InlineData(150, false, 0)]
    public void Apply_WhenFiftyRoundsPassWithNoPieceTaken_EndsTheGameOnPoints(int turns, bool isOver, int warned)
    {
        // Arrange - four seats playing: 200 turns are 50 rounds
        GameState state = this.Later() with { TurnsSinceCapture = turns };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(
            (isOver ? Chaturaji2027Endings.Quiet : null, warned),
            (transition.State.Outcome?.Ending, transition.Events.OfType<QuietWarned>().Count())
        );
    }

    [Fact]
    public void Apply_WhenAPieceIsTaken_StartsTheCountOfQuietTurnsAgain()
    {
        // Arrange - Black's Raja takes Yellow's Pawn
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(4, 4), Piece(2, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(4, 5), Piece(4, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(7, 0), Piece(3, Chaturaji2027Pieces.Raja, Red))
        ) with
        {
            TurnsSinceCapture = 120,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(4, 4)));

        // Assert
        Assert.Equal(0, transition.State.TurnsSinceCapture);
    }

    [Theory]
    [InlineData(120, 100)]
    [InlineData(12, 0)]
    public void Apply_WhenAPawnIsPromoted_TakesFiveRoundsOffTheCountOfQuietTurns(int turns, int expected)
    {
        // Arrange - the designer, 2026-12-26: a promotion, a hire, a ransom or an escape is "not a complete reset",
        // but time to make use of it; four seats playing: five rounds are 20 turns, and the count goes no lower than 0.
        // Black's Pawn on b8, its far edge, becomes Black's Boat, held by Red
        GameState state = this.WithRajas((Grid.CellAt(1, 7), Piece(5, Chaturaji2027Pieces.Pawn, Black))) with
        {
            Prisoners = [new Prisoner(Piece(1, Chaturaji2027Pieces.Boat, Black), Red)],
            TurnsSinceCapture = turns,
        };

        // Act
        Transition transition = this._rules.Apply(state, new PromoteAction(Black, Grid.CellAt(1, 7), new PieceId(1)));

        // Assert
        Assert.Equal(
            (true, expected),
            (transition.Events.OfType<PiecePromoted>().Any(), transition.State.TurnsSinceCapture)
        );
    }

    [Theory]
    [InlineData(7, 1)]
    [InlineData(6, 0)]
    [InlineData(8, 0)]
    public void Apply_WhenAPassBeginsTheLastIdleRound_WarnsEveryoneTheGameMayEnd(int idlePasses, int expected)
    {
        // Arrange - four seats playing: eight passes are two rounds of three
        GameState state = this.Later() with { IdlePasses = idlePasses };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(
            Enumerable.Repeat(new IdleWarned(Black, 2), expected),
            transition.Events.OfType<IdleWarned>()
        );
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(2, true)]
    public void Apply_WhenTheGamesCreatorSetTheIdleRounds_EndsTheGameAfterThemRatherThanTheServers(
        int? rounds,
        bool isOver
    )
    {
        // Arrange - four seats playing, seven passes made: the eighth ends two rounds, but not the server's three
        GameState state = this.Later() with { IdlePasses = 7, IdleRounds = rounds };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal((isOver, 3), (transition.State.Outcome is not null, this._rules.IdleRounds));
    }

    [Fact]
    public void QuietRounds_WhenTheRulesAreMadeWithSomeRounds_TellsThemForTheBotsToCount()
    {
        // Arrange
        Chaturaji2027Rules rules = new(DiceProfile.WeightedSixSided, 3, PawnPromotion.OtherArmies, quietRounds: 7);

        // Act
        int? rounds = rules.QuietRounds;

        // Assert
        Assert.Equal(7, rounds);
    }

    [Theory]
    [InlineData(2, false, 11, true, 12)]
    [InlineData(2, false, 4, false, 5)]
    [InlineData(1, true, 11, false, 0)]
    [InlineData(1, false, 4, false, 5)]
    public void Apply_WhenASeatPassesHavingRolled_CountsItIdleUnlessItMoved(
        int diceLeft,
        bool isMoved,
        int idlePasses,
        bool isOver,
        int expected
    )
    {
        // Arrange - Black rolled two dice, of which it has used any not left; the board moved since the turn began,
        // or was put back as it was, "effectively a pass" (the user's word of 2026-11-20): with no start given, the
        // rules take the board as it is for the turn's start
        GameState later = this.Later();
        GameState state = later with
        {
            Dice = diceLeft == 2 ? [5, 1] : [5],
            IdlePasses = isMoved ? 0 : idlePasses,
            TurnStart = isMoved ? new TurnStart(later.TurnNumber, 0, idlePasses) : null,
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal((isOver, expected), (transition.State.Outcome is not null, transition.State.IdlePasses));
    }

    [Fact]
    public void Apply_WhenRolling_WaitsOnTwoDiceWithoutPassingTheTurn()
    {
        // Arrange
        GameState state = this.Later();

        // Act
        Transition transition = this._rules.Apply(state, new RollAction(Black));

        // Assert
        Assert.Equal(
            (new DiceRequest(2, 6), Black, 0),
            (transition.State.AwaitedDice, transition.State.DecidingSeat, transition.Events.Count)
        );
    }

    [Fact]
    public void Apply_WhenTheDiceComeUpUsable_KeepsThemForTheRoller()
    {
        // Arrange
        GameState state = this.Later() with { AwaitedDice = new DiceRequest(2, 6) };

        // Act
        Transition transition = this._rules.Apply(state, new DiceAction(Black, [5, 1]));

        // Assert
        Assert.Equal(
            ("5,1", Black, null),
            (string.Join(',', transition.State.Dice), transition.State.DecidingSeat, transition.State.AwaitedDice)
        );
        Assert.Equal([new DiceRolled(Black, [5, 1])], transition.Events);
    }

    [Fact]
    public void Apply_WhenNoPieceCanUseTheDice_ForfeitsThemAndPassesTheTurn()
    {
        // Arrange - both dice show an elephant, still hemmed in by its own pawn
        GameState state = this.Later() with { AwaitedDice = new DiceRequest(2, 6) };

        // Act
        Transition transition = this._rules.Apply(state, new DiceAction(Black, [3, 4]));

        // Assert
        Assert.Equal((Yellow, 0), (transition.State.DecidingSeat, transition.State.Dice.Count));
        Assert.Equal(
            [new DiceRolled(Black, [3, 4]), new DiceForfeited(Black, [3, 4]), new TurnPassed(Black, Yellow)],
            transition.Events
        );
    }

    [Theory]
    [MemberData(nameof(UnawaitedDice), DisableDiscoveryEnumeration = true)]
    public void Apply_WhenTheDiceAreNotTheOnesAwaited_ThrowsIllegalActionException(
        DiceRequest? awaited,
        DiceAction dice
    )
    {
        // Arrange
        GameState state = this.Later() with { AwaitedDice = awaited };

        // Act
        IllegalActionException exception = Assert.Throws<IllegalActionException>(
            () => this._rules.Apply(state, dice)
        );

        // Assert
        Assert.Contains("is not allowed now", exception.Message);
    }

    [Fact]
    public void Apply_WhenTheGameIsOver_RefusesDice()
    {
        // Arrange
        GameState state = this.Later() with { AwaitedDice = new DiceRequest(2, 6), DecidingSeat = null };

        // Act
        IllegalActionException exception = Assert.Throws<IllegalActionException>(
            () => this._rules.Apply(state, new DiceAction(Black, [5, 1]))
        );

        // Assert
        Assert.Contains("is not allowed now", exception.Message);
    }

    public static TheoryData<DiceRequest?, DiceAction> UnawaitedDice =>
        new()
        {
            { null, new DiceAction(Black, [5, 1]) },
            { new DiceRequest(2, 6), new DiceAction(Yellow, [5, 1]) },
            { new DiceRequest(2, 6), new DiceAction(Black, [5]) },
            { new DiceRequest(2, 6), new DiceAction(Black, [0, 1]) },
            { new DiceRequest(2, 6), new DiceAction(Black, [5, 7]) },
        };

    [Fact]
    public void Apply_WhenMovingWithOneOfTwoDice_UsesItUpAndKeepsTheTurn()
    {
        // Arrange
        GameState state = this.PawnAndBoat() with { Dice = [5, 1] };
        MoveAction pawnForward = new(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4));

        // Act
        Transition transition = this._rules.Apply(state, pawnForward);

        // Assert
        Assert.Equal(("1", Black), (string.Join(',', transition.State.Dice), transition.State.DecidingSeat));
    }

    [Fact]
    public void Apply_WhenTheLastDieIsUsed_PassesTheTurn()
    {
        // Arrange
        GameState state = this.PawnAndBoat() with { Dice = [1] };
        MoveAction boatLeap = new(Black, Grid.CellAt(0, 0), Grid.CellAt(2, 2));

        // Act
        Transition transition = this._rules.Apply(state, boatLeap);

        // Assert
        Assert.Equal((Yellow, 0), (transition.State.DecidingSeat, transition.State.Dice.Count));
    }

    [Fact]
    public void Apply_WhenAPieceNoDieShowsIsMoved_ThrowsIllegalActionException()
    {
        // Arrange
        GameState state = this.PawnAndBoat() with { Dice = [1] };
        MoveAction pawnForward = new(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4));

        // Act
        IllegalActionException exception = Assert.Throws<IllegalActionException>(
            () => this._rules.Apply(state, pawnForward)
        );

        // Assert
        Assert.Contains("is not allowed now", exception.Message);
    }

    [Fact]
    public void Apply_WhenDoublesAreRolled_LetsTheSamePieceMoveTwice()
    {
        // Arrange
        GameState state = this.PawnAndBoat() with { Dice = [5, 5] };
        MoveAction first = new(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4));
        GameState once = this._rules.Apply(state, first).State;
        MoveAction second = new(Black, Grid.CellAt(3, 4), Grid.CellAt(3, 5));

        // Act
        Transition twice = this._rules.Apply(once, second);

        // Assert
        Assert.Equal(
            (Chaturaji2027Pieces.Pawn, Yellow),
            (twice.State.Position.PieceAt(Grid.CellAt(3, 5))?.Kind, twice.State.DecidingSeat)
        );
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    public void MayUseDie_WhenAPieceItLetsMoveMayOrNot_SaysSo(int die, bool expected)
    {
        // Arrange - Black has a Pawn and a Boat, but no Horse or Elephant
        GameState state = this.PawnAndBoat() with { Dice = [die] };

        // Act
        bool mayUse = this._rules.MayUseDie(state, die);

        // Assert
        Assert.Equal(expected, mayUse);
    }

    [Fact]
    public void MayUseDie_WhenTheDoublesOnlyLetACapturedPieceEscape_IsFalse()
    {
        // Arrange - Boats rolled, and Black has no Boat on the board, but Yellow holds one of Black's
        GameState state = this.Escapes() with { Dice = [1, 1] };

        // Act
        bool mayUse = this._rules.MayUseDie(state, 1);

        // Assert
        Assert.False(mayUse);
        Assert.Contains(this._rules.LegalActions(state), action => action is EscapeAction);
    }

    [Fact]
    public void MayUseDie_WhenNoOneDecides_IsFalse()
    {
        // Arrange
        GameState state = this.PawnAndBoat() with { Dice = [5], DecidingSeat = null };

        // Act
        bool mayUse = this._rules.MayUseDie(state, 5);

        // Assert
        Assert.False(mayUse);
    }

    [Fact]
    public void Apply_WhenPassingWithBothDiceLeft_ForfeitsThemCountingAnIdlePass()
    {
        // Arrange - a roll and then a pass is a pass (rules.md §10)
        GameState state = this.PawnAndBoat() with { Dice = [5, 1], IdlePasses = 4 };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(
            (Yellow, 0, 5),
            (transition.State.DecidingSeat, transition.State.Dice.Count, transition.State.IdlePasses)
        );
    }

    [Fact]
    public void Apply_WhenTheSeatWithAnEnemyOnItsThroneHasMoved_HandsTheOtherDieToTheOccupier()
    {
        // Arrange
        GameState state = this.SharedTurn();

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Yellow, Grid.CellAt(3, 3), Grid.CellAt(4, 3)));

        // Assert
        Assert.Equal(
            (Black, Yellow, "2"),
            (transition.State.DecidingSeat, transition.State.ActingFor, string.Join(',', transition.State.Dice))
        );
        Assert.Equal(new TurnShared(Yellow, Black), transition.Events[^1]);
        Assert.All(
            this._rules.LegalActions(transition.State).OfType<MoveAction>(),
            move => Assert.Equal((Black, Grid.CellAt(1, 1)), (move.Actor, move.From))
        );
    }

    [Fact]
    public void Apply_WhenTheOccupierHasMovedForTheSeat_PassesThatSeatsTurn()
    {
        // Arrange
        GameState shared = this._rules.Apply(
            this.SharedTurn(),
            new MoveAction(Yellow, Grid.CellAt(3, 3), Grid.CellAt(4, 3))
        ).State;

        // Act
        Transition transition = this._rules.Apply(shared, new MoveAction(Black, Grid.CellAt(1, 1), Grid.CellAt(2, 3)));

        // Assert
        Assert.Equal(
            (Green, null, new TurnPassed(Yellow, Green)),
            (transition.State.DecidingSeat, transition.State.ActingFor, transition.Events[^1])
        );
    }

    [Fact]
    public void Apply_WhenTheOccupierPassesForTheSeat_LeavesTheSeatTheDiceItDidNotUse()
    {
        // Arrange - Yellow moved its Pawn with the 5; Black, on Yellow's throne, has the 2
        GameState shared = this._rules.Apply(
            this.SharedTurn(),
            new MoveAction(Yellow, Grid.CellAt(3, 3), Grid.CellAt(4, 3))
        ).State;

        // Act
        Transition transition = this._rules.Apply(shared, new PassAction(Black));

        // Assert - Yellow may move its Horse with the 2
        Assert.Equal([new TurnHandedBack(Black, Yellow)], transition.Events);
        Assert.Equal(
            (Yellow, null, "2"),
            (transition.State.DecidingSeat, transition.State.ActingFor, string.Join(',', transition.State.Dice))
        );
        Assert.Contains(
            new MoveAction(Yellow, Grid.CellAt(1, 1), Grid.CellAt(2, 3)),
            this._rules.LegalActions(transition.State)
        );
    }

    [Fact]
    public void Apply_WhenTheSeatPassesOnWhatItsOccupierLeftIt_PassesItsTurn()
    {
        // Arrange - Yellow passed, Black passed, leaving Yellow both dice
        GameState shared = this._rules.Apply(this.SharedTurn(), new PassAction(Yellow)).State;
        GameState back = this._rules.Apply(shared, new PassAction(Black)).State;

        // Act
        Transition transition = this._rules.Apply(back, new PassAction(Yellow));

        // Assert
        Assert.Equal([new TurnPassed(Yellow, Green)], transition.Events);
        Assert.False(transition.State.IsHandedBack);
    }

    [Fact]
    public void Apply_WhenTheSeatWithAnEnemyOnItsThronePasses_HandsBothDiceToTheOccupier()
    {
        // Arrange
        GameState state = this.SharedTurn();

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Yellow));

        // Assert
        Assert.Equal(
            (Black, Yellow, "5,2", new TurnShared(Yellow, Black) { HasPassed = true }),
            (
                transition.State.DecidingSeat,
                transition.State.ActingFor,
                string.Join(',', transition.State.Dice),
                transition.Events[^1]
            )
        );
    }

    [Fact]
    public void LegalActions_WhenTheSeatPassesDoublesToItsOccupier_OffersTheOccupierNoEscape()
    {
        // Arrange - Yellow's Pawn, held by Green, may escape on Yellow's double 5, until Yellow passes them on
        GameState state = this.SharedTurn() with
        {
            Dice = [5, 5],
            Prisoners = [new Prisoner(Piece(9, Chaturaji2027Pieces.Pawn, Yellow), Green)],
        };
        bool mayEscape = this._rules.LegalActions(state).OfType<EscapeAction>().Any();

        // Act
        GameState shared = this._rules.Apply(state, new PassAction(Yellow)).State;

        // Assert
        Assert.Equal(
            (true, Black, "5,5", false),
            (
                mayEscape,
                shared.DecidingSeat,
                string.Join(',', shared.Dice),
                this._rules.LegalActions(shared).OfType<EscapeAction>().Any()
            )
        );
    }

    [Fact]
    public void Apply_WhenTheOccupierBringsTheSeatsPawnToTheFarEdge_LetsItPromoteThePawnThenWithoutADie()
    {
        // Arrange - Black's Raja on Red's throne; Red's Pawn faces left, a step from the edge; no dice rolled
        Piece elephant = Piece(11, Chaturaji2027Pieces.Elephant, Green);
        GameState state = this.StateWith(
            (RedThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(1, 5), Piece(7, Chaturaji2027Pieces.Pawn, Red)),
            (Grid.CellAt(0, 0), Piece(8, Chaturaji2027Pieces.Raja, Yellow))
        ) with
        {
            Prisoners = [new Prisoner(elephant, Yellow)],
        };
        GameState moved = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(1, 5), Grid.CellAt(0, 5))).State;

        // Act
        Transition transition = this._rules.Apply(moved, new PromoteAction(Black, Grid.CellAt(0, 5), elephant.Id));

        // Assert - the move was deliberate, so the turn passes once the Pawn is promoted
        Assert.Equal(
            (Black, Grid.CellAt(0, 5), elephant, Yellow),
            (
                moved.DecidingSeat,
                moved.PromotionDue,
                transition.State.Position.PieceAt(Grid.CellAt(0, 5)),
                transition.State.DecidingSeat
            )
        );
    }

    [Fact]
    public void Apply_WhenTheOccupierCannotUseTheDieLeft_PassesTheTurn()
    {
        // Arrange - the die left shows a boat, and Yellow has none
        GameState state = this.SharedTurn() with { Dice = [5, 1] };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Yellow, Grid.CellAt(3, 3), Grid.CellAt(4, 3)));

        // Assert
        Assert.Equal(
            [new TurnShared(Yellow, Black), new DiceForfeited(Black, [1]), new TurnPassed(Yellow, Green)],
            transition.Events.TakeLast(3)
        );
    }

    [Fact]
    public void Apply_WhenTheSeatTakesTheEnemyOnItsThrone_KeepsTheRestOfItsTurn()
    {
        // Arrange - Yellow's horse can leap onto its own throne
        GameState state = this.SharedTurn() with
        {
            Position = this.SharedTurn().Position.Relocate(Grid.CellAt(1, 1), Grid.CellAt(1, 2)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Yellow, Grid.CellAt(1, 2), YellowThrone));

        // Assert
        Assert.Equal(
            (Yellow, null, "5"),
            (transition.State.DecidingSeat, transition.State.ActingFor, string.Join(',', transition.State.Dice))
        );
    }

    [Fact]
    public void Apply_WhenTheSeatWithAnEnemyOnItsThroneCannotUseItsDice_HandsThemToTheOccupier()
    {
        // Arrange - Yellow's pawn is blocked by its allies, which Black, moving it, may take
        GameState state = this.StateWith(
            (YellowThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(3, 3), Piece(2, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(4, 3), Piece(3, Chaturaji2027Pieces.Elephant, Red)),
            (Grid.CellAt(4, 4), Piece(4, Chaturaji2027Pieces.Pawn, Red))
        ) with
        {
            DecidingSeat = Yellow,
            AwaitedDice = new DiceRequest(2, 6),
        };

        // Act
        Transition transition = this._rules.Apply(state, new DiceAction(Yellow, [5, 5]));

        // Assert
        Assert.Equal(
            (Black, Yellow, new TurnShared(Yellow, Black)),
            (transition.State.DecidingSeat, transition.State.ActingFor, transition.Events[^1])
        );
    }

    [Theory]
    [InlineData(false, new[] { 13, 21 })]
    [InlineData(true, new[] { 5, 13, 21 })]
    public void LegalActions_WhenACommandedArmyMeetsItsCommandersTeam_TakesItOnlyWhileAnEnemyHoldsItsThrone(
        bool isHeld,
        int[] targets
    )
    {
        // Arrange - Black commands Red; Red's pawn faces left, with Red's and Green's pieces ahead of it, and
        // Yellow's Raja on Green's throne, if held
        GameState commanding = this.StateWith(
            (RedThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(6, 1), Piece(2, Chaturaji2027Pieces.Pawn, Red)),
            (Grid.CellAt(5, 2), Piece(3, Chaturaji2027Pieces.Elephant, Red)),
            (Grid.CellAt(5, 0), Piece(4, Chaturaji2027Pieces.Pawn, Green))
        );
        GameState state = isHeld
            ? commanding with
            {
                Position = commanding.Position.Place(GreenThrone, Piece(5, Chaturaji2027Pieces.Raja, Yellow)),
            }
            : commanding;

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            targets.Select(cell => new CellId(cell)),
            actions
                .OfType<MoveAction>()
                .Where(move => move.From == Grid.CellAt(6, 1))
                .Select(move => move.To)
                .OrderBy(cell => cell.Value)
        );
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void LegalActions_WhenAPieceMeetsAnAllysPiece_TakesItOnlyWhileAnEnemyHoldsTheAllysThrone(
        bool isHeld,
        bool isTaken
    )
    {
        // Arrange - Black's pawn on c3 faces up, Green's Horse on d4 ahead of it; Yellow's Raja on Green's throne,
        // if held
        GameState meeting = this.StateWith(
            (Grid.CellAt(2, 2), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(3, 3), Piece(2, Chaturaji2027Pieces.Horse, Green))
        );
        GameState state = isHeld
            ? meeting with
            {
                Position = meeting.Position.Place(GreenThrone, Piece(3, Chaturaji2027Pieces.Raja, Yellow)),
            }
            : meeting;

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(isTaken, actions.Contains(new MoveAction(Black, Grid.CellAt(2, 2), Grid.CellAt(3, 3))));
    }

    [Fact]
    public void Apply_WhenACommandedArmyTakesThePiecesOfItsCommandersTeam_ScoresNoOne()
    {
        // Arrange - Black commands Red, whose pawn on f7 can take Green's Horse on e6; Yellow's Raja holds Green's
        // throne, e8
        Piece horse = Piece(3, Chaturaji2027Pieces.Horse, Green);
        GameState state = this.StateWith(
            (RedThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(5, 6), Piece(2, Chaturaji2027Pieces.Pawn, Red)),
            (Grid.CellAt(4, 5), horse),
            (GreenThrone, Piece(13, Chaturaji2027Pieces.Raja, Yellow))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(5, 6), Grid.CellAt(4, 5)));

        // Assert
        Assert.Equal(
            (0, new PieceCaptured(horse, Black, 0)),
            (transition.State.Scores[Black], transition.Events[1])
        );
        Assert.Equal([new Prisoner(horse, Black)], transition.State.Prisoners);
        Assert.Equal(state.TurnNumber, transition.State.TakenByOwnTeam[horse.Id]);
    }

    [Fact]
    public void LegalActions_WhenAPawnStandsOnTheFarEdge_MayBecomeEachCapturedPieceButAPawnOfItsOwnArmy()
    {
        // Arrange - Black's pawns face up: one is on the top edge, one is not
        GameState state = PromotionPool(this.StateWith(
            (Grid.CellAt(2, 7), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(3, 3), Piece(2, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(0, 0), Piece(3, Chaturaji2027Pieces.Raja, Yellow))
        ));

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert - the highest-scoring first, then by owner, then by holder; Red holds two Elephants alike
        Assert.Equal(
            [
                new PromoteAction(Black, Grid.CellAt(2, 7), new PieceId(15)),
                new PromoteAction(Black, Grid.CellAt(2, 7), new PieceId(11)),
                new PromoteAction(Black, Grid.CellAt(2, 7), new PieceId(10)),
                new PromoteAction(Black, Grid.CellAt(2, 7), new PieceId(13)),
                new PromoteAction(Black, Grid.CellAt(2, 7), new PieceId(16)),
            ],
            actions.OfType<PromoteAction>()
        );
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 5)]
    public void LegalActions_WhenAPawnStandsOnTheEdgeToItsRight_IsPromotedThereOnlyIfTheGameSaysSo(
        bool promotesAtSide,
        int expected
    )
    {
        // Arrange - Black's pawns face up, so their right is the right-hand edge; one stands on it, one on the left
        GameState state = PromotionPool(this.StateWith(
            (Grid.CellAt(7, 3), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(0, 4), Piece(2, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(4, 0), Piece(3, Chaturaji2027Pieces.Raja, Yellow))
        )) with
        {
            PromotesAtSide = promotesAtSide,
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert - the game's own rules never offer it; the far edge's promotions, at the right-hand one alone
        Assert.Equal(
            (false, expected, expected),
            (
                this._rules.MayPromoteAtSide,
                actions.OfType<PromoteAction>().Count(),
                actions.OfType<PromoteAction>().Count(promotion => promotion.Cell == Grid.CellAt(7, 3))
            )
        );
    }

    [Fact]
    public void LegalActions_WhenPawnsMayNeverBePromotedIntoPawns_OffersNoPawn()
    {
        // Arrange
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.Never
        );
        GameState state = PromotionPool(this.StateWith(
            (Grid.CellAt(2, 7), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(0, 0), Piece(3, Chaturaji2027Pieces.Raja, Yellow))
        ));

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);

        // Assert
        Assert.Equal(
            [new PieceId(15), new PieceId(11), new PieceId(10), new PieceId(13)],
            actions.OfType<PromoteAction>().Select(promotion => promotion.Into)
        );
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(2, false)]
    public void LegalActions_WhenAnEnemyMovesForTheSeat_PromotesItsPawnsOnlyWithADieThatMovesAPawn(
        int die,
        bool mayPromote
    )
    {
        // Arrange - Black moves for Yellow, whose pawns face right; one is on the right edge
        GameState state = this.SharedTurn() with
        {
            DecidingSeat = Black,
            ActingFor = Yellow,
            Dice = [die],
            Position = this.SharedTurn().Position.Place(Grid.CellAt(7, 2), Piece(5, Chaturaji2027Pieces.Pawn, Yellow)),
            Prisoners =
            [
                new Prisoner(Piece(10, Chaturaji2027Pieces.Horse, Black), Yellow),
                new Prisoner(Piece(11, Chaturaji2027Pieces.Elephant, Yellow), Green),
            ],
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            mayPromote ? [new PieceId(11), new PieceId(10)] : [],
            actions.OfType<PromoteAction>().Select(promotion => promotion.Into)
        );
    }

    [Fact]
    public void LegalActions_WhenAnEnemyRajaSitsOnTheSeatsThroneAtTheStartOfItsTurn_MayRollOrPromote()
    {
        // Arrange - Yellow's Raja on Black's throne
        Piece elephant = Piece(11, Chaturaji2027Pieces.Elephant, Green);
        GameState state = this.StateWith(
            (this._rules.Thrones[Black], Piece(3, Chaturaji2027Pieces.Raja, Yellow)),
            (Grid.CellAt(2, 7), Piece(1, Chaturaji2027Pieces.Pawn, Black))
        ) with
        {
            Prisoners = [new Prisoner(elephant, Red)],
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal([new RollAction(Black), new PromoteAction(Black, Grid.CellAt(2, 7), elephant.Id)], actions);
    }

    [Fact]
    public void Apply_WhenAPawnMovesToTheFarEdge_WaitsOnItsPromotionOrAPassBeforeTheTurnGoesOn()
    {
        // Arrange - a deliberate move, which would otherwise end the turn
        Piece elephant = Piece(11, Chaturaji2027Pieces.Elephant, Green);
        GameState state = this.FarEdgeAhead();

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(2, 6), Grid.CellAt(2, 7)));

        // Assert
        Assert.Equal(
            (Black, Grid.CellAt(2, 7), false),
            (transition.State.DecidingSeat, transition.State.PromotionDue, this._rules.MayOffer(transition.State))
        );
        Assert.Equal(
            [new PassAction(Black), new PromoteAction(Black, Grid.CellAt(2, 7), elephant.Id)],
            this._rules.LegalActions(transition.State)
        );
    }

    [Fact]
    public void PromotionsOf_WhenAPawnIsOffTheFarEdge_IsNoKindCaptured()
    {
        // Arrange - Black's Pawn a step short of the far edge, as it is after it steps off it or comes back from being
        // taken there (open question Q8, answered 2026-12-23: "Promotions to captured pieces should only happen on
        // the last row")
        GameState state = this.FarEdgeAhead();

        // Act
        ImmutableList<PieceKindId> kinds = this._rules.PromotionsOf(state, Grid.CellAt(2, 6));

        // Assert
        Assert.Empty(kinds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Apply_WhenAPromotionDueAfterADeliberateMoveIsDecided_ThePawnsTurnPasses(bool isPromoted)
    {
        // Arrange
        GameState moved = this._rules.Apply(
            this.FarEdgeAhead(),
            new MoveAction(Black, Grid.CellAt(2, 6), Grid.CellAt(2, 7))
        ).State;
        GameAction decision = isPromoted
            ? new PromoteAction(Black, Grid.CellAt(2, 7), new PieceId(11))
            : new PassAction(Black);

        // Act
        Transition transition = this._rules.Apply(moved, decision);

        // Assert
        Assert.Equal(
            (Yellow, null, isPromoted ? Chaturaji2027Pieces.Elephant : Chaturaji2027Pieces.Pawn),
            (
                transition.State.DecidingSeat,
                transition.State.PromotionDue,
                transition.State.Position.PieceAt(Grid.CellAt(2, 7))?.Kind
            )
        );
    }

    [Fact]
    public void Apply_WhenAPromotionDueAfterARolledMoveIsPassed_TheTurnGoesOnWithTheDiceLeft()
    {
        // Arrange - Black rolled a Pawn and a Horse
        GameState state = this.FarEdgeAhead() with
        {
            Dice = [5, 2],
            Position = this.FarEdgeAhead()
                .Position.Place(Grid.CellAt(0, 0), Piece(4, Chaturaji2027Pieces.Horse, Black)),
        };
        GameState moved = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(2, 6), Grid.CellAt(2, 7))).State;

        // Act
        Transition transition = this._rules.Apply(moved, new PassAction(Black));

        // Assert
        Assert.Equal(
            (Grid.CellAt(2, 7), "2", Black, null, "2"),
            (
                moved.PromotionDue,
                string.Join(',', moved.Dice),
                transition.State.DecidingSeat,
                transition.State.PromotionDue,
                string.Join(',', transition.State.Dice)
            )
        );
    }

    [Fact]
    public void Apply_WhenOnlyAnEnemysPawnCanUseTheDice_PromotingItUsesADie()
    {
        // Arrange - Black's Raja on Red's throne is boxed in by its Elephants; Red's pawn faces left
        Piece elephant = Piece(11, Chaturaji2027Pieces.Elephant, Green);
        GameState state = this.StateWith(
            (RedThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(6, 2), Piece(2, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(6, 3), Piece(3, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(6, 4), Piece(4, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(7, 2), Piece(5, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(7, 4), Piece(6, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(0, 5), Piece(7, Chaturaji2027Pieces.Pawn, Red)),
            (Grid.CellAt(0, 0), Piece(8, Chaturaji2027Pieces.Raja, Yellow))
        ) with
        {
            AwaitedDice = new DiceRequest(2, 6),
            Prisoners = [new Prisoner(elephant, Yellow)],
        };
        GameState rolled = this._rules.Apply(state, new DiceAction(Black, [5, 6])).State;

        // Act
        Transition transition = this._rules.Apply(rolled, new PromoteAction(Black, Grid.CellAt(0, 5), elephant.Id));

        // Assert - one die is left, which nothing can use, so the turn passes
        Assert.Equal(
            (Black, "5,6", elephant, Yellow),
            (
                rolled.DecidingSeat,
                string.Join(',', rolled.Dice),
                transition.State.Position.PieceAt(Grid.CellAt(0, 5)),
                transition.State.DecidingSeat
            )
        );
    }

    [Fact]
    public void Apply_WhenAMoveChangesTheBoard_StartsTheCountOfIdlePassesAgain()
    {
        // Arrange - a die is left, so the turn does not pass
        GameState state = this.PawnAndBoat() with { Dice = [5, 1], IdlePasses = 5 };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4)));

        // Assert
        Assert.Equal((Black, 0), (transition.State.DecidingSeat, transition.State.IdlePasses));
    }

    [Fact]
    public void Apply_WhenAPromotionChangesThePrisoners_StartsTheCountOfIdlePassesAgain()
    {
        // Arrange - a Pawn at the far edge, promoted without a die
        Piece elephant = Piece(11, Chaturaji2027Pieces.Elephant, Green);
        GameState state = this.StateWith(
            (Grid.CellAt(2, 7), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(0, 0), Piece(3, Chaturaji2027Pieces.Raja, Yellow))
        ) with
        {
            Prisoners = [new Prisoner(elephant, Red)],
            IdlePasses = 5,
        };

        // Act
        Transition transition = this._rules.Apply(state, new PromoteAction(Black, Grid.CellAt(2, 7), elephant.Id));

        // Assert
        Assert.Equal(0, transition.State.IdlePasses);
    }

    [Fact]
    public void Apply_WhenAnEnemyMovingForTheSeatPromotes_ItUsesADieAndGoesOn()
    {
        // Arrange - Black moves for Yellow, with a Pawn's die and a Horse's
        GameState state = this.SharedTurn() with
        {
            DecidingSeat = Black,
            ActingFor = Yellow,
            Position = this.SharedTurn().Position.Place(Grid.CellAt(7, 2), Piece(5, Chaturaji2027Pieces.Pawn, Yellow)),
            Prisoners = [new Prisoner(Piece(10, Chaturaji2027Pieces.Horse, Black), Yellow)],
        };

        // Act
        Transition transition = this._rules.Apply(state, new PromoteAction(Black, Grid.CellAt(7, 2), new PieceId(10)));

        // Assert
        Assert.Equal(
            (Black, Yellow, "2"),
            (transition.State.DecidingSeat, transition.State.ActingFor, string.Join(',', transition.State.Dice))
        );
    }

    [Fact]
    public void Apply_WhenPromoting_ThePawnBecomesTheCapturedPieceForItsOwnArmyAndTheTurnGoesOn()
    {
        // Arrange
        Piece pawn = Piece(1, Chaturaji2027Pieces.Pawn, Black);
        Piece elephant = Piece(11, Chaturaji2027Pieces.Elephant, Green);
        GameState state = this.StateWith(
            (Grid.CellAt(2, 7), pawn),
            (Grid.CellAt(0, 0), Piece(3, Chaturaji2027Pieces.Raja, Yellow))
        ) with
        {
            Prisoners = [new Prisoner(elephant, Red)],
        };

        // Act
        Transition transition = this._rules.Apply(state, new PromoteAction(Black, Grid.CellAt(2, 7), elephant.Id));

        // Assert
        Assert.Equal(
            (elephant, 0, Black, new PiecePromoted(pawn, elephant, Grid.CellAt(2, 7), Black)),
            (
                transition.State.Position.PieceAt(Grid.CellAt(2, 7)),
                transition.State.Prisoners.Count,
                transition.State.DecidingSeat,
                transition.Events.Single()
            )
        );
    }

    [Fact]
    public void Apply_WhenAPromotionLeavesOnlyRajas_EndsTheGameInADraw()
    {
        // Arrange
        Piece raja = Piece(11, Chaturaji2027Pieces.Raja, Green);
        GameState state = this.StateWith(
            (Grid.CellAt(2, 7), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(3, 3), Piece(2, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(0, 0), Piece(3, Chaturaji2027Pieces.Raja, Yellow))
        ) with
        {
            Prisoners = [new Prisoner(raja, Yellow)],
        };

        // Act
        Transition transition = this._rules.Apply(state, new PromoteAction(Black, Grid.CellAt(2, 7), raja.Id));

        // Assert
        Assert.Equal(true, transition.State.Outcome?.IsDraw);
    }

    [Fact]
    public void Apply_WhenAnOfferIsMadeAgainInTheSameTurn_RefusesIt()
    {
        // Arrange
        OfferAction offer = new(Black, Yellow, [new PieceId(12)], [new PieceId(1)]);
        GameState offered = this._rules.Apply(this.Ransoms(), offer).State;
        GameState declined = this._rules.Apply(offered, new DeclineAction(Yellow)).State;

        // Act
        Transition Offering() => this._rules.Apply(declined, offer);

        // Assert
        _ = Assert.Throws<IllegalActionException>(Offering);
    }

    [Fact]
    public void Apply_WhenTheTurnPasses_ForgetsTheOffersMade()
    {
        // Arrange
        GameState state = this.Ransoms() with
        {
            IsRansomWindow = true,
            OffersMade = [new RansomOffer(Black, Yellow, [new PieceId(12)], [])],
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal((Yellow, 0), (transition.State.DecidingSeat, transition.State.OffersMade.Count));
    }

    [Fact]
    public void AttacksOf_WhenAPawnStandsBesideAFriend_AttacksBothForwardDiagonalsButNotAhead()
    {
        // Arrange
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(4, 4), Piece(2, Chaturaji2027Pieces.Pawn, Black))
        );

        // Act
        ImmutableList<Attack> attacks = this._rules.AttacksOf(state, Black);

        // Assert
        Assert.Equal(
            [Grid.CellAt(2, 4), Grid.CellAt(4, 4)],
            attacks
                .Where(attack => attack.From == Grid.CellAt(3, 3))
                .Select(attack => attack.Target)
                .OrderBy(cell => cell.Value)
        );
    }

    [Fact]
    public void MovesOf_WhenAPawnHasNothingToTake_GoesOnlyStraightAheadWhereItDoesNotAttack()
    {
        // Arrange - a Pawn alone, attacking its forward diagonals, empty (2026-11-20: where a threatened piece may
        // flee is where it moves, not where it attacks)
        GameState state = this.StateWith((Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Pawn, Black)));

        // Act
        ImmutableList<Attack> moves = this._rules.MovesOf(state, Black);

        // Assert
        Assert.Equal([Grid.CellAt(3, 4)], moves.Select(move => move.Target));
    }

    [Fact]
    public void HomeOf_WhenAPieceStartedTheGame_IsItsStartingSquare()
    {
        // Arrange - Black's Boat, piece 0, starts in Black's corner
        GameState state = this._rules.CreateInitialState();

        // Act
        CellId? home = this._rules.HomeOf(state, new PieceId(0));

        // Assert
        Assert.Equal(
            (new CellId(0), Chaturaji2027Pieces.Boat),
            (home, state.Position.PieceAt(new CellId(0))?.Kind)
        );
    }

    [Fact]
    public void AttacksOf_WhenOtherArmiesStandOnTheBoard_CountsOnlyTheSeatsOwnPieces()
    {
        // Arrange
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(5, 5), Piece(2, Chaturaji2027Pieces.Raja, Yellow)),
            (Grid.CellAt(1, 1), Piece(3, Chaturaji2027Pieces.Raja, Green))
        );

        // Act
        ImmutableList<Attack> attacks = this._rules.AttacksOf(state, Black);

        // Assert
        Assert.Equal([new PieceId(1)], attacks.Select(attack => attack.Attacker.Id).Distinct());
    }

    [Fact]
    public void AttacksFrom_OnEveryCellForEverySeat_AreTheSeatsAttacksFromThere()
    {
        // Arrange - 2026-12-30: counted for one piece alone, as the bots weigh a single move, they must be what the
        // whole army's are from that cell; for every seat, on every cell, a piece of its own there, another's or none
        GameState state = this._rules.CreateInitialState();

        // Act
        ImmutableList<bool> alike =
        [
            .. state.Seats.SelectMany(seat => this._rules.Topology.Cells.Select(cell =>
                this._rules.AttacksFrom(state, seat.Id, cell).SequenceEqual(
                    this._rules.AttacksOf(state, seat.Id).Where(attack => attack.From == cell)
                )
            )),
        ];

        // Assert - and some cell attacks at all
        Assert.Equal((true, true), (alike.TrueForAll(each => each), state.Seats.Any(seat =>
            this._rules.Topology.Cells.Any(cell => !this._rules.AttacksFrom(state, seat.Id, cell).IsEmpty)
        )));
    }

    [Fact]
    public void MovesAt_OnEveryCellForEverySeat_AreTheSeatsMovesFromThere()
    {
        // Arrange - 2026-12-31: counted for one piece alone, as the bots weigh where one piece may flee, they must be
        // what the whole army's are from that cell; for every seat, on every cell, a piece of its own there, another's
        // or none
        GameState state = this._rules.CreateInitialState();

        // Act
        ImmutableList<bool> alike =
        [
            .. state.Seats.SelectMany(seat => this._rules.Topology.Cells.Select(cell =>
                this._rules.MovesAt(state, seat.Id, cell).SequenceEqual(
                    this._rules.MovesOf(state, seat.Id).Where(move => move.From == cell)
                )
            )),
        ];

        // Assert - and some cell has moves at all
        Assert.Equal((true, true), (alike.TrueForAll(each => each), state.Seats.Any(seat =>
            this._rules.Topology.Cells.Any(cell => !this._rules.MovesAt(state, seat.Id, cell).IsEmpty)
        )));
    }

    [Fact]
    public void OpenedBy_WhenAPieceIsTakenOff_NamesEveryPieceThatComesToAttackTheCell()
    {
        // Arrange - 2026-12-31: a bot counts only the attacks of the pieces the rules say could come to attack a cell
        // once another is taken off; in Chaturaji 2027, whose pieces reach only along lines, those beyond it on the
        // line, in positions of a game played at random
        Random random = new(5);
        GameState state = this._rules.CreateInitialState();
        List<GameState> positions = [];
        for (int step = 0; step < 120 && state.Outcome is null && state.DecidingSeat is { } seat; step++)
        {
            GameAction next = state.AwaitedDice is { } dice
                ? new DiceAction(seat, [.. Enumerable.Range(0, dice.Count).Select(_ => random.Next(1, dice.Sides + 1))])
                : this._rules.LegalActions(state)[random.Next(this._rules.LegalActions(state).Count)];
            state = this._rules.ApplyLegal(state, next).State;
            if (step % 10 == 0)
            {
                positions.Add(state);
            }
        }

        // Act - each cell, each piece taken off, the pieces that came to attack the cell and were not named
        ImmutableList<string> missed =
        [
            .. from position in positions
            from cell in this._rules.Topology.Cells
            from blocker in position.Position.Occupants.Keys
            where blocker != cell
            let named = this._rules.OpenedBy(position, blocker, cell)
            let before = this.AttackersOf(position, cell)
            let after = this.AttackersOf(
                position with { Position = new Position(position.Position.Occupants.Remove(blocker)) },
                cell
            )
            from gained in after.Except(before)
            where named is null || !named.Contains(gained)
            select $"{blocker} off let {gained} attack {cell}",
        ];

        // Assert - and some blocker did open an attack, so that the test tries something
        bool anyOpened = positions.Any(position => this._rules.Topology.Cells.Any(cell =>
            position.Position.Occupants.Keys.Any(blocker => blocker != cell && !this.AttackersOf(
                position with { Position = new Position(position.Position.Occupants.Remove(blocker)) },
                cell
            ).IsSubsetOf(this.AttackersOf(position, cell)))
        ));
        Assert.Equal((string.Empty, true), (string.Join("; ", missed), anyOpened));
    }

    [Fact]
    public void OpenedBy_WhenTheBlockerIsTheCellItself_IsNoPiece()
    {
        // Arrange - a cell's own piece taken off opens no line to it
        GameState state = this._rules.CreateInitialState();
        CellId cell = state.Position.Occupants.Keys.First();

        // Act
        ImmutableList<CellId>? openers = this._rules.OpenedBy(state, cell, cell);

        // Assert
        Assert.Equal(0, openers?.Count);
    }

    [Fact]
    public void OpenedBy_WhenTheVariantHasAPowerReachingOffItsLines_IsAnyPiece()
    {
        // Arrange - custody takes beside a piece, not along a line through it: every piece is tried
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            SafetyNets.Default.IdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { Custodians = [Chaturaji2027Pieces.Pawn] }
        );
        GameState state = rules.CreateInitialState();
        CellId first = rules.Topology.Cells[0];

        // Act
        bool everyOne = rules.Topology.Cells.All(blocker => rules.OpenedBy(state, blocker, first) is null);

        // Assert
        Assert.True(everyOne);
    }

    /// <summary>Which pieces of any seat attack <paramref name="cell"/>, by where they stand.</summary>
    private ImmutableHashSet<CellId> AttackersOf(GameState state, CellId cell) =>
    [
        .. state.Seats.SelectMany(seat => this._rules.AttacksOf(state, seat.Id))
            .Where(attack => attack.Target == cell)
            .Select(attack => attack.From),
    ];

    [Theory]
    [InlineData(true, "2")]
    [InlineData(false, "0,2")]
    public void MoversOf_WhenAnAllyHasARajaAndTheArmyHasOneOrNot_IsItsOwnSeatAndTheCommandingAlly(
        bool hasGreenRaja,
        string expected
    )
    {
        // Arrange - Black's Raja off any throne; Green, Black's ally, with or without its own (rules.md §6.1b: an ally
        // with a Raja moves the army of one without, on its own turns)
        GameState state = this.StateWith(
            [
                (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Raja, Black)),
                (Grid.CellAt(2, 5), Piece(2, Chaturaji2027Pieces.Pawn, Green)),
                .. new[] { (Grid.CellAt(5, 5), Piece(3, Chaturaji2027Pieces.Raja, Green)) }.Where(_ => hasGreenRaja),
            ]
        );

        // Act
        ImmutableHashSet<SeatId> movers = this._rules.MoversOf(state, Green);

        // Assert
        Assert.Equal(expected, string.Join(",", movers.Select(seat => seat.Value).Order()));
    }

    [Fact]
    public void StepsToPromotion_ForAPawnOrAnotherPieceOrNone_IsTheRowsAheadOfThePawnAlone()
    {
        // Arrange - Black's Pawns on d7, a row short of the far edge, and on a2, six short; its Elephant on c3
        GameState state = this.StateWith(
            (Grid.CellAt(3, 6), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(0, 1), Piece(2, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(2, 2), Piece(3, Chaturaji2027Pieces.Elephant, Black))
        );

        // Act
        ImmutableList<int?> steps =
        [
            .. new[] { Grid.CellAt(3, 6), Grid.CellAt(0, 1), Grid.CellAt(2, 2), Grid.CellAt(5, 5) }
                .Select(cell => this._rules.StepsToPromotion(state, cell)),
        ];

        // Assert
        Assert.Equal(new int?[] { 1, 6, null, null }, steps);
    }

    [Fact]
    public void PromotionsOf_ForAPawnOnTheFarEdgeOrNotOrNone_IsEachKindCaptured()
    {
        // Arrange - Black's Pawns on d8, the far edge, and on d7, a row short; Red holding Yellow's Elephant and Horse
        // (rules.md §8: a Pawn on the far edge may become any captured piece)
        GameState state = this.StateWith(
            (Grid.CellAt(3, 7), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(3, 6), Piece(2, Chaturaji2027Pieces.Pawn, Black))
        ) with
        {
            Prisoners =
            [
                new Prisoner(Piece(3, Chaturaji2027Pieces.Horse, Yellow), Red),
                new Prisoner(Piece(4, Chaturaji2027Pieces.Elephant, Yellow), Red),
            ],
        };

        // Act
        ImmutableList<string> kinds =
        [
            .. new[] { Grid.CellAt(3, 7), Grid.CellAt(3, 6), Grid.CellAt(5, 5) }
                .Select(cell => string.Join(",", this._rules.PromotionsOf(state, cell).Select(kind => kind.Value))),
        ];

        // Assert
        Assert.Equal(["elephant,horse", "", ""], kinds);
    }

    [Fact]
    public void MoversOf_WhenOneOfTwoLeadersSitsOnAnAllysThrone_CommandsThatAllysArmy()
    {
        // Arrange - Grand Legions' several leaders in one army (roadmap Stage 3: "everything the rules say of the Raja,
        // said of leaders"): Black's second Raja on Green's throne, its first elsewhere; Green keeps a Raja of its own,
        // so only the throne gives Black command
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (this._rules.Thrones[Green], Piece(2, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(5, 5), Piece(3, Chaturaji2027Pieces.Raja, Green))
        );

        // Act
        ImmutableHashSet<SeatId> movers = this._rules.MoversOf(state, Green);

        // Assert
        Assert.Equal("0,2", string.Join(",", movers.Select(seat => seat.Value).Order()));
    }

    [Theory]
    [InlineData(Chaturaji2027PiecesKind.Elephant, true)]
    [InlineData(Chaturaji2027PiecesKind.Raja, false)]
    [InlineData(Chaturaji2027PiecesKind.Horse, false)]
    public void IsHeavy_WhenGivenAKind_IsTrueOnlyForTheElephant(Chaturaji2027PiecesKind kind, bool expected)
    {
        // Arrange - nothing beyond the rules

        // Act
        bool isHeavy = this._rules.IsHeavy(KindOf(kind));

        // Assert
        Assert.Equal(expected, isHeavy);
    }

    [Theory]
    [InlineData(Chaturaji2027PiecesKind.Elephant)]
    [InlineData(Chaturaji2027PiecesKind.Horse)]
    public void IsArtillery_WhenGivenAKind_IsNeverSo(Chaturaji2027PiecesKind kind)
    {
        // Arrange - nothing beyond the rules: Chaturaji 2027 has no artillery

        // Act
        bool isArtillery = this._rules.IsArtillery(KindOf(kind));

        // Assert
        Assert.False(isArtillery);
    }

    [Theory]
    [InlineData(Chaturaji2027PiecesKind.Raja, true)]
    [InlineData(Chaturaji2027PiecesKind.Pawn, false)]
    public void IsLeader_WhenGivenAKind_IsTrueOnlyForTheRaja(Chaturaji2027PiecesKind kind, bool expected)
    {
        // Arrange - nothing beyond the rules

        // Act
        bool isLeader = this._rules.IsLeader(KindOf(kind));

        // Assert
        Assert.Equal(expected, isLeader);
    }

    [Fact]
    public void WorthOf_WhenAsked_IsWhatTakingThePieceScores()
    {
        // Arrange - nothing beyond the rules

        // Act
        int worth = this._rules.WorthOf(Chaturaji2027Pieces.Elephant);

        // Assert
        Assert.Equal(4, worth);
    }

    [Fact]
    public void KeepingWorthOf_WhenAsked_IsMoreForAPawnThanForABoat()
    {
        // Arrange - a Pawn scores 1 and a Boat 2, but the Pawn may yet be promoted, and the Boat reaches few cells

        // Act
        (int Pawn, int Boat) worth = (
            this._rules.KeepingWorthOf(Chaturaji2027Pieces.Pawn),
            this._rules.KeepingWorthOf(Chaturaji2027Pieces.Boat)
        );

        // Assert
        Assert.Equal((3, 2), worth);
    }

    [Fact]
    public void KeepingWorthOf_WhenTheVariantSetsNone_IsWhatTakingThePieceScores()
    {
        // Arrange
        Chaturaji2027Variant standard = Chaturaji2027Variant.Standard;
        Chaturaji2027Variant variant = new(
            standard.Id,
            standard.Name,
            standard.Width,
            standard.Kinds,
            standard.Points,
            standard.Names,
            standard.Leaders,
            standard.Pawns,
            standard.Start
        );
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: variant
        );

        // Act
        int worth = rules.KeepingWorthOf(Chaturaji2027Pieces.Pawn);

        // Assert
        Assert.Equal(1, worth);
    }

    [Fact]
    public void MovesPerTurn_WhenAsked_IsHowOftenTheTwoDiceShowTheKind()
    {
        // Arrange - an Elephant moves on two faces of six, a Boat on one

        // Act
        (double Elephant, double Boat) moves = (
            this._rules.MovesPerTurn(Chaturaji2027Pieces.Elephant),
            this._rules.MovesPerTurn(Chaturaji2027Pieces.Boat)
        );

        // Assert
        Assert.Equal((2 * 2 / 6.0, 2 / 6.0), moves);
    }

    [Fact]
    public void TwiceChance_WhenAsked_IsHowOftenBothDiceShowTheKind()
    {
        // Arrange - an Elephant moves on two faces of six, a Boat on one

        // Act
        (double Elephant, double Boat) twice = (
            this._rules.TwiceChance(Chaturaji2027Pieces.Elephant),
            this._rules.TwiceChance(Chaturaji2027Pieces.Boat)
        );

        // Assert
        Assert.Equal((2 / 6.0 * (2 / 6.0), 1 / 6.0 * (1 / 6.0)), twice);
    }

    [Fact]
    public void TurnRoll_WhenAsked_IsTwoDiceWithTheKindsEachFaceNames()
    {
        // Arrange - the weighted six-sided dice: 1 a Boat, 2 a Horse, 3 and 4 an Elephant, 5 and 6 a Pawn or Raja

        // Act
        TurnRoll roll = this._rules.TurnRoll;

        // Assert
        Assert.Equal(
            (2, 6, 2, 36),
            (
                roll.Dice,
                roll.Faces.Count,
                roll.Faces.Count(face => face.Contains(Chaturaji2027Pieces.Elephant)),
                roll.Falls.Count()
            )
        );
    }

    [Fact]
    public void DoublesChance_WhenAsked_IsHowOftenBothDiceShowOneValueNamingTheKind()
    {
        // Arrange - the user, 2026-12-19, of a Raja on an enemy throne whose owner's Raja is a prisoner: "if the player
        // rolls the die, the raja will escape". A Raja is named by 5 and 6: it escapes on 5-5 or 6-6, not on 5-6
        // (rules.md §7: "both dice show the same value"); a Boat, named by 1 alone, on 1-1

        // Act
        (double Raja, double Boat) doubles = (
            this._rules.DoublesChance(Chaturaji2027Pieces.Raja),
            this._rules.DoublesChance(Chaturaji2027Pieces.Boat)
        );

        // Assert
        Assert.Equal((2 / 36.0, 1 / 36.0), doubles);
    }

    [Fact]
    public void MayOffer_WhenTheSeatHoldsAnotherSeatsPieceOnItsOwnTurn_IsTrue()
    {
        // Arrange
        GameState state = this.Ransoms();

        // Act
        bool mayOffer = this._rules.MayOffer(state);

        // Assert
        Assert.True(mayOffer);
    }

    [Theory]
    [InlineData("offer waiting")]
    [InlineData("dice awaited")]
    [InlineData("acting for")]
    [InlineData("rolling off")]
    [InlineData("game over")]
    [InlineData("promotion due")]
    [InlineData("own piece, taken lately")]
    public void MayOffer_WhenNotOnItsOwnTurnOrHoldingNothingThatMayGoBack_IsFalse(string why)
    {
        // Arrange
        GameState ransoms = this.Ransoms();
        GameState state = why switch
        {
            "offer waiting" => ransoms with { Offer = new RansomOffer(Black, Yellow, [new PieceId(12)], []) },
            "dice awaited" => ransoms with { AwaitedDice = new DiceRequest(2, 6) },
            "acting for" => ransoms with { ActingFor = Yellow },
            "rolling off" => ransoms with { RollOff = [Black, Yellow] },
            "game over" => ransoms with { DecidingSeat = null },
            "promotion due" => ransoms with { PromotionDue = Grid.CellAt(2, 7) },
            _ => ransoms with
            {
                Prisoners = [new Prisoner(Piece(20, Chaturaji2027Pieces.Pawn, Black), Black)],
                TakenByOwnTeam = ImmutableDictionary<PieceId, int>.Empty.Add(new PieceId(20), ransoms.TurnNumber),
            },
        };

        // Act
        bool mayOffer = this._rules.MayOffer(state);

        // Assert
        Assert.False(mayOffer);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_WhenASeatThatGaveUpItsTurnsIsOffered_RejoinsTheGameOnlyByAccepting(bool accepts)
    {
        // Arrange - Yellow has given up its turns
        GameState state = this.Ransoms() with { Resigned = [Yellow] };
        OfferAction offer = new(Black, Yellow, [new PieceId(12)], [new PieceId(1)]);
        Transition offered = this._rules.Apply(state, offer);

        // Act
        Transition answered = this._rules.Apply(
            offered.State,
            accepts ? new AcceptAction(Yellow) : new DeclineAction(Yellow)
        );

        // Assert
        Assert.Equal(Yellow, offered.State.DecidingSeat);
        Assert.Equal(
            (accepts, !accepts),
            (answered.Events[0] == new Rejoined(Yellow), answered.State.Resigned.Contains(Yellow))
        );
    }

    [Fact]
    public void Apply_WhenOffering_WaitsOnTheReceiversAnswerAgainstTheClock()
    {
        // Arrange
        GameState state = this.Ransoms();
        OfferAction offer = new(Black, Yellow, [new PieceId(12)], [new PieceId(1)]);

        // Act
        Transition transition = this._rules.Apply(state, offer);

        // Assert
        Assert.Equal(
            (Yellow, offer.Offer, new RansomOffered(offer.Offer)),
            (transition.State.DecidingSeat, transition.State.Offer, transition.Events.Single())
        );
        Assert.Equal([new AcceptAction(Yellow), new DeclineAction(Yellow)], this._rules.LegalActions(transition.State));
        DecisionTimer answer = new("ransom-answer", new DeclineAction(Yellow));
        Assert.Equal(answer, this._rules.TimerOf(transition.State));
    }

    [Theory]
    [InlineData(new int[0], true)]
    [InlineData(new[] { 5 }, true)]
    [InlineData(new[] { 2 }, false)]
    public void LegalActions_WhenAPawnFacesAnAlliedPawnBackToBack_MaySwapPlacesAsAPawnMove(int[] dice, bool maySwap)
    {
        // Arrange - Black faces up, Green down
        GameState state = this.BackToBack() with { Dice = [.. dice] };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(maySwap, actions.Contains(new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4))));
    }

    [Fact]
    public void Apply_WhenAPawnSwapsOntoTheFarEdge_OffersItsPromotionToTheSwapper()
    {
        // Arrange - Black's Pawn on c7, Green's back to back with it on c8; Red holds Green's Elephant 11
        GameState farEdge = this.FarEdgeAhead();
        GameState state = farEdge with
        {
            Position = farEdge.Position.Place(Grid.CellAt(2, 7), Piece(20, Chaturaji2027Pieces.Pawn, Green)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(2, 6), Grid.CellAt(2, 7)));

        // Assert
        Assert.Equal(Grid.CellAt(2, 7), transition.State.PromotionDue);
        Assert.Contains(
            new PromoteAction(Black, Grid.CellAt(2, 7), new PieceId(11)),
            this._rules.LegalActions(transition.State)
        );
    }

    public static TheoryData<string, Piece, Piece, int> NoSwaps =>
        new()
        {
            { "not a pawn", Piece(1, Chaturaji2027Pieces.Boat, Black), Piece(2, Chaturaji2027Pieces.Pawn, Green), 3 },
            {
                "facing no pawn",
                Piece(1, Chaturaji2027Pieces.Pawn, Black),
                Piece(2, Chaturaji2027Pieces.Horse, Green),
                3
            },
            { "same army", Piece(1, Chaturaji2027Pieces.Pawn, Black), Piece(2, Chaturaji2027Pieces.Pawn, Black), 3 },
            { "an enemy", Piece(1, Chaturaji2027Pieces.Pawn, Black), Piece(2, Chaturaji2027Pieces.Pawn, Yellow), 3 },
            { "facing away", Piece(1, Chaturaji2027Pieces.Pawn, Black), Piece(2, Chaturaji2027Pieces.Pawn, Yellow), 3 },
            {
                "facing off the board",
                Piece(1, Chaturaji2027Pieces.Pawn, Black),
                Piece(2, Chaturaji2027Pieces.Pawn, Yellow),
                7
            },
        };

    [Theory]
    [MemberData(nameof(NoSwaps), DisableDiscoveryEnumeration = true)]
    public void LegalActions_WhenTheCellAheadHoldsNoAllyBackToBack_OffersNoSwap(
        string why,
        Piece piece,
        Piece ahead,
        int file
    )
    {
        // Arrange - Yellow, facing right, is Black's ally only where it would face away
        GameState placed = this.StateWith((Grid.CellAt(file, 3), piece), (Grid.CellAt(file, 4), ahead));
        GameState state = why.StartsWith("facing ", StringComparison.Ordinal) && ahead.Owner == Yellow
            ? placed with { Teams = TeamGraph.FromTeams([[Black, Yellow], [Green, Red]]) }
            : placed;

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.DoesNotContain(new MoveAction(Black, Grid.CellAt(file, 3), Grid.CellAt(file, 4)), actions);
    }

    [Theory]
    [InlineData(false, "Green Black")]
    [InlineData(true, " Black")]
    public void Apply_WhenASwapperBackToBackMayAlsoBeTaken_OffersBothAndSwapsOrTakesAsChosen(
        bool captures,
        string expected
    )
    {
        // Arrange - Elephants that swap, Black's facing up and Green's down, Yellow's Raja on Green's throne, so that
        // Black may take Green's pieces (the user's request of 2026-11-19: "Swap or capture?")
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Swappers = [Chaturaji2027Pieces.Pawn, Chaturaji2027Pieces.Elephant],
            }
        );
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(3, 4), Piece(2, Chaturaji2027Pieces.Elephant, Green)),
            (rules.Thrones[Green], Piece(3, Chaturaji2027Pieces.Raja, Yellow))
        );
        MoveAction swap = new(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4));
        MoveAction capture = swap with { Captures = true };

        // Act
        GameState moved = rules.Apply(state, captures ? capture : swap).State;

        // Assert
        Assert.Equal(
            (true, true, expected),
            (
                rules.LegalActions(state).Contains(swap),
                rules.LegalActions(state).Contains(capture),
                $"{OwnerName(moved, Grid.CellAt(3, 3))} {OwnerName(moved, Grid.CellAt(3, 4))}"
            )
        );
    }

    private static string? OwnerName(GameState state, CellId cell) =>
        state.Position.PieceAt(cell)?.Owner switch
        {
            null => null,
            { } owner when owner == Black => "Black",
            { } owner when owner == Green => "Green",
            _ => "another",
        };

    [Fact]
    public void Apply_WhenAPawnSwapsBackToBack_TradesPlacesAndTakesNothing()
    {
        // Arrange
        GameState state = this.BackToBack();
        Piece black = state.Position.PieceAt(Grid.CellAt(3, 3))!;
        Piece green = state.Position.PieceAt(Grid.CellAt(3, 4))!;

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4)));

        // Assert
        Assert.Equal(
            new PawnsSwapped(black, green, Grid.CellAt(3, 3), Grid.CellAt(3, 4), Black),
            transition.Events[0]
        );
        Assert.Equal(
            (green, black, 0, 0),
            (
                transition.State.Position.PieceAt(Grid.CellAt(3, 3)),
                transition.State.Position.PieceAt(Grid.CellAt(3, 4)),
                transition.State.Scores[Black],
                transition.State.Prisoners.Count
            )
        );
    }

    public static TheoryData<string, Position, SeatId, bool> Retirements =>
        new()
        {
            { "only its Raja", Alone(), Black, true },
            { "its Raja and a Pawn", Alone().Place(Grid.CellAt(5, 1), BlackPawn), Black, false },
            { "only a Pawn", Alone().Place(Grid.CellAt(3, 3), BlackPawn), Black, false },
            { "enemy on throne", Alone().Place(BlackThrone, Piece(11, Chaturaji2027Pieces.Raja, Yellow)), Black, true },
            { "a regent", new Position(Alone().Occupants.Remove(Grid.CellAt(2, 6))), Green, false },
        };

    private static readonly Piece BlackPawn = Piece(5, Chaturaji2027Pieces.Pawn, Black);

    /// <summary>Black's Raja alone in mid-board; a Pawn each of the others, and Green's Raja.</summary>
    private static Position Alone() =>
        Position.Empty
            .Place(Grid.CellAt(3, 3), Piece(3, Chaturaji2027Pieces.Raja, Black))
            .Place(Grid.CellAt(0, 6), Piece(12, Chaturaji2027Pieces.Pawn, Yellow))
            .Place(Grid.CellAt(2, 6), Piece(21, Chaturaji2027Pieces.Pawn, Green))
            .Place(Grid.CellAt(6, 2), Piece(19, Chaturaji2027Pieces.Raja, Green))
            .Place(Grid.CellAt(6, 6), Piece(29, Chaturaji2027Pieces.Pawn, Red));

    [Theory]
    [MemberData(nameof(Retirements), DisableDiscoveryEnumeration = true)]
    public void LegalActions_WhenOnlyItsRajaIsLeftOnItsOwnTurn_MayRetire(
        string why,
        Position position,
        SeatId deciding,
        bool mayRetire
    )
    {
        // Arrange
        GameState placed = this.Later() with { Position = position };
        GameState state = why == "a regent"
            ? placed with { DecidingSeat = Green, ActingFor = Black }
            : placed;

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(mayRetire, actions.Contains(new RetireAction(deciding)));
    }

    [Fact]
    public void Apply_WhenASeatRetires_PassesItsTurnsFromThenOn()
    {
        // Arrange
        GameState state = this.Later() with { Position = Alone() };

        // Act
        Transition retired = this._rules.Apply(state, new RetireAction(Black));
        Transition round = this._rules.Apply(
            retired.State with { DecidingSeat = Red },
            new PassAction(Red)
        );

        // Assert
        Assert.Equal([new RajaRetired(Black), new TurnPassed(Black, Yellow)], retired.Events);
        Assert.Equal([Black], retired.State.Retired);
        Assert.Equal(Yellow, round.State.DecidingSeat);
    }

    [Theory]
    [InlineData(2, 2, false)]
    [InlineData(3, 1, false)]
    [InlineData(1, 2, true)]
    public void Apply_WhenARetiringRajaLeavesItsTeamOnlyRetiredRajas_EndsTheGameByPoints(
        int blacksPoints,
        int yellowsPoints,
        bool isBehind
    )
    {
        // Arrange - Black's Raja is its team's last piece
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(3, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(0, 6), Piece(12, Chaturaji2027Pieces.Pawn, Yellow))
        ) with
        {
            Scores = this.Later().Scores.SetItem(Black, blacksPoints).SetItem(Yellow, yellowsPoints),
        };

        // Act
        Transition retired = this._rules.Apply(state, new RetireAction(Black));

        // Assert
        GameOutcome ended = isBehind
            ? new(
                [Yellow, Red],
                "only-retired-left",
                "a team has only retired Rajas left, and fewer points than its enemies"
            )
            : new(
                [],
                "only-retired-left",
                "a team has only retired Rajas left, and at least as many points as its enemies: a draw"
            );
        Assert.Equal((null, ended), (retired.State.DecidingSeat, retired.State.Outcome));
        Assert.Equal([new RajaRetired(Black), new GameEnded(ended)], retired.Events);
    }

    [Theory]
    [InlineData(2, 2, "a team has only retired leaders left, and at least as many points as its enemies: a draw")]
    [InlineData(1, 2, "a team has only retired leaders left, and fewer points than its enemies")]
    public void Apply_WhenARetiringLeaderOfSeveralKindsLeavesItsTeamOnlyRetiredLeaders_SaysLeadersNotRajas(
        int blacksPoints,
        int yellowsPoints,
        string reason
    )
    {
        // Arrange - Elephants leaders too, as a Grand Legions game has many kinds (the user's report 0a266207,
        // 2026-12-23: "there is no 'Raja' in Grand Legions"); Black's Raja is its team's last piece
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Leaders = [Chaturaji2027Pieces.Raja, Chaturaji2027Pieces.Elephant],
            }
        );
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(3, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(0, 6), Piece(12, Chaturaji2027Pieces.Pawn, Yellow))
        ) with
        {
            Scores = this.Later().Scores.SetItem(Black, blacksPoints).SetItem(Yellow, yellowsPoints),
        };

        // Act
        Transition retired = rules.Apply(state, new RetireAction(Black));

        // Assert
        Assert.Equal(reason, retired.State.Outcome?.Reason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Apply_WhenTakingAPieceLeavesItsTeamOnlyARetiredRaja_EndsTheGameByPoints(bool hasRedHorse)
    {
        // Arrange - Yellow's Horse on a6 is its team's last piece but Red's retired Raja, and maybe Red's Horse
        GameState placed = this.StateWith(
            (Grid.CellAt(0, 0), Piece(1, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(0, 5), Piece(2, Chaturaji2027Pieces.Horse, Yellow)),
            (Grid.CellAt(7, 7), Piece(27, Chaturaji2027Pieces.Raja, Red))
        ) with
        {
            Retired = [Red],
        };
        GameState state = hasRedHorse
            ? placed with
            {
                Position = placed.Position.Place(Grid.CellAt(7, 5), Piece(26, Chaturaji2027Pieces.Horse, Red)),
            }
            : placed;

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        GameOutcome won = new(
            [Black, Green],
            "only-retired-left",
            "a team has only retired Rajas left, and fewer points than its enemies"
        );
        Assert.Equal(hasRedHorse ? null : won, transition.State.Outcome);
    }

    [Theory]
    [InlineData("nothing", "Green")]
    [InlineData("a piece of its own held", "Yellow")]
    [InlineData("a prisoner of its own", "Yellow")]
    [InlineData("a prisoner, but retired", "Green")]
    public void Apply_WhenTheTurnComesToASeatWithNoPiecesOnTheBoard_GivesItTheTurnWhilePrisonersAreInPlay(
        string held,
        string next
    )
    {
        // Arrange - Yellow has no pieces on the board
        Prisoner own = new(Piece(12, Chaturaji2027Pieces.Pawn, Yellow), Green);
        Prisoner taken = new(Piece(4, Chaturaji2027Pieces.Pawn, Black), Yellow);
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(3, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(6, 2), Piece(19, Chaturaji2027Pieces.Raja, Green)),
            (Grid.CellAt(6, 6), Piece(29, Chaturaji2027Pieces.Pawn, Red))
        ) with
        {
            Prisoners = held switch
            {
                "nothing" => [],
                "a piece of its own held" => [own],
                _ => [taken],
            },
            Retired = held == "a prisoner, but retired" ? [Yellow] : [],
        };

        // Act
        Transition passed = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(next == "Yellow" ? Yellow : Green, passed.State.DecidingSeat);
    }

    [Fact]
    public void Apply_WhenARetiredSeatsRajaIsTaken_ScoresNoOne()
    {
        // Arrange - Yellow's Raja on a6 is the last enemy Raja; Black's Raja holds Green's throne
        GameState empire = this.Empire(GreenThrone, hasGreenRaja: true);
        GameState state = empire with { Retired = [Yellow] };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        Assert.Equal((0, false), (transition.State.Scores[Black], transition.Events.OfType<EmpireCreated>().Any()));
    }

    [Fact]
    public void Apply_WhenOnlyARetiredEnemyRajaIsLeft_CreatesTheEmpire()
    {
        // Arrange - Red's Raja on h8 has retired
        GameState empire = this.Empire(GreenThrone, hasGreenRaja: true);
        GameState state = empire with
        {
            Position = empire.Position.Place(Grid.CellAt(7, 7), Piece(27, Chaturaji2027Pieces.Raja, Red)),
            Retired = [Red],
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        Assert.Equal([new EmpireCreated(Black, 3)], transition.Events.OfType<EmpireCreated>());
        Assert.DoesNotContain(transition.Events, happened => happened is CommandBegun); // Red, retired, commands none
    }

    [Fact]
    public void Apply_WhenARetiredRajaSitsOnAThrone_CommandsNothingThereAndForcesNoRoll()
    {
        // Arrange - Yellow, retired, has its Raja on Black's throne; Black's Raja is beside it
        GameState state = this.Later() with
        {
            Position = Alone().Place(BlackThrone, Piece(11, Chaturaji2027Pieces.Raja, Yellow)),
            Retired = [Yellow],
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4)));

        // Assert
        Assert.Contains(new PassAction(Black), this._rules.LegalActions(state));
        Assert.DoesNotContain(transition.Events, happened => happened is CommandBegun or CommandEnded);
    }

    [Fact]
    public void Apply_WhenARajaEntersAnAllysThroneWithOnlyARetiredEnemyRajaLeft_TellsOfTheEmpire()
    {
        // Arrange - Black's Raja beside Green's throne; Red's Raja, the enemies' only one, has retired
        GameState commands = this.Commands(Grid.CellAt(4, 6), Grid.CellAt(6, 2), hasEnemyRajas: false);
        GameState state = commands with
        {
            Position = commands.Position.Place(Grid.CellAt(7, 0), Piece(27, Chaturaji2027Pieces.Raja, Red)),
            Retired = [Red],
        };

        // Act
        Transition entered = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(4, 6), GreenThrone));

        // Assert
        Assert.Equal(new EmpireBegun([Black, Green]), entered.Events[^1]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_WhenTheOnlyCommandOfAnAllyIsARetiredSeatsOrOverOne_CreatesNoEmpire(bool isBlackRajaless)
    {
        // Arrange - either Black has no Raja, and retired Green has; or Black's Raja holds retired Green's throne;
        // Green has nothing but its Raja
        GameState held = this.Empire(GreenThrone, hasGreenRaja: true);
        GameState empire = isBlackRajaless
            ? held with { Position = new Position(held.Position.Occupants.Remove(GreenThrone)) }
            : held;
        GameState state = empire with
        {
            Position = new Position(empire.Position.Occupants.Remove(Grid.CellAt(2, 6))),
            Retired = [Green],
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(0, 0), Grid.CellAt(0, 5)));

        // Assert
        Assert.DoesNotContain(transition.Events, happened => happened is EmpireCreated);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LegalActions_WhenARetiredAllyHasAPieceBesidesItsRaja_CommandsItWhileItHasARajaOfItsOwn(
        bool hasBlackRaja
    )
    {
        // Arrange - Green, retired, has its Raja on g3 and a Pawn on c7; Black has a Pawn on f2
        GameState state = this.Later() with
        {
            Position = Alone().Place(Grid.CellAt(5, 1), Piece(5, Chaturaji2027Pieces.Pawn, Black)),
            Retired = [Green],
        };
        GameState placed = hasBlackRaja
            ? state
            : state with { Position = new Position(state.Position.Occupants.Remove(Grid.CellAt(3, 3))) };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(placed);

        // Assert
        Assert.Equal(
            (hasBlackRaja, false),
            (
                actions.Any(action => action is MoveAction move && move.From == Grid.CellAt(2, 6)),
                actions.Any(action => action is MoveAction move && move.From == Grid.CellAt(6, 2))
            )
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MayRejoin_WhenRetired_IsWhetherItHasAPieceBesidesItsRaja(bool hasPawn)
    {
        // Arrange - Green, retired, has its Raja on g3, and maybe a Pawn on c7
        GameState state = this.Later() with { Position = Alone(), Retired = [Green] };
        GameState placed = hasPawn
            ? state
            : state with { Position = new Position(state.Position.Occupants.Remove(Grid.CellAt(2, 6))) };

        // Act
        bool mayRejoin = this._rules.MayRejoin(placed, Green);

        // Assert
        Assert.Equal(hasPawn, mayRejoin);
    }

    [Fact]
    public void Apply_WhenARetiredSeatRejoins_TakesBackItsArmyAndItsTurns()
    {
        // Arrange - Green, retired, has its Raja on g3 and a Pawn on c7
        GameState state = this.Later() with { Position = Alone(), Retired = [Green] };

        // Act
        Transition rejoined = this._rules.Apply(state, new RejoinAction(Green));

        // Assert
        Assert.Equal(
            (new Rejoined(Green), new CommandEnded(Black, Green)),
            (rejoined.Events[0], rejoined.Events[1])
        );
        Assert.Empty(rejoined.State.Retired);
        Assert.DoesNotContain(
            this._rules.LegalActions(rejoined.State),
            action => action is MoveAction move && move.From == Grid.CellAt(2, 6)
        );
    }

    public static TheoryData<string, OfferAction> InvalidOffers =>
        new()
        {
            { "game over", new OfferAction(Black, Yellow, [new PieceId(12)], []) },
            { "dice awaited", new OfferAction(Black, Yellow, [new PieceId(12)], []) },
            { "not deciding", new OfferAction(Yellow, Black, [new PieceId(1)], []) },
            { "to oneself, another's prisoner", new OfferAction(Black, Black, [new PieceId(12)], []) },
            { "nothing given", new OfferAction(Black, Yellow, [], [new PieceId(1)]) },
            { "not held", new OfferAction(Black, Yellow, [new PieceId(12), new PieceId(99)], []) },
            { "asked for the enemy's", new OfferAction(Black, Yellow, [new PieceId(12)], [new PieceId(14)]) },
            { "to a retired seat", new OfferAction(Black, Yellow, [new PieceId(12)], []) },
        };

    [Theory]
    [MemberData(nameof(InvalidOffers), DisableDiscoveryEnumeration = true)]
    public void Apply_WhenTheOfferMayNotBeMade_ThrowsIllegalActionException(string why, OfferAction offer)
    {
        // Arrange
        GameState ransoms = this.Ransoms();
        GameState state = why switch
        {
            "game over" => ransoms with { DecidingSeat = null },
            "dice awaited" => ransoms with { AwaitedDice = new DiceRequest(2, 6) },
            "to a retired seat" => ransoms with { Retired = [Yellow] },
            _ => ransoms,
        };

        // Act
        IllegalActionException exception = Assert.Throws<IllegalActionException>(() => this._rules.Apply(state, offer));

        // Assert
        Assert.Contains("is not allowed now", exception.Message);
    }

    [Fact]
    public void Apply_WhenASeatReleasesItsOwnPiece_SendsItHomeAtOnce()
    {
        // Arrange - Black holds its own Elephant, taken long ago
        GameState state = this.Releasing(Piece(2, Chaturaji2027Pieces.Elephant, Black), Black);

        // Act
        Transition transition = this._rules.Apply(state, new OfferAction(Black, Black, [new PieceId(2)], []));

        // Assert
        Assert.Equal(
            (Black, null, true, 0),
            (
                transition.State.DecidingSeat,
                transition.State.Offer,
                transition.Events[0] is PrisonersReleased,
                transition.State.Prisoners.Count
            )
        );
        Assert.Equal(Chaturaji2027Pieces.Elephant, transition.State.Position.PieceAt(Grid.CellAt(2, 0))!.Kind);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Apply_WhenASeatReleasesAPieceItsOwnTeamTook_WaitsUntilEverySeatHasHadATurn(
        int turnsSince,
        bool isReleased
    )
    {
        // Arrange - Black took its own Elephant on turn 10
        GameState state = this.Releasing(Piece(2, Chaturaji2027Pieces.Elephant, Black), Black) with
        {
            TurnNumber = 10 + turnsSince,
            TakenByOwnTeam = ImmutableDictionary<PieceId, int>.Empty.Add(new PieceId(2), 10),
        };
        OfferAction release = new(Black, Black, [new PieceId(2)], []);

        // Act
        bool mayGoBack = this._rules.MayGoBack(state, state.Prisoners[0]);
        bool mayOffer = this._rules.MayOffer(state);
        Exception? refused = Record.Exception(() => this._rules.Apply(state, release));

        // Assert
        Assert.Equal(
            (isReleased, isReleased, !isReleased),
            (mayGoBack, mayOffer, refused is IllegalActionException)
        );
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Apply_WhenASeatReleasesAnAllysPiece_AsksTheAllyOnlyIfAnEnemyHoldsItsThrone(bool isHeld, bool isAtOnce)
    {
        // Arrange - Black holds Green's Horse; Yellow's Raja on Green's throne, if held
        GameState releasing = this.Releasing(Piece(17, Chaturaji2027Pieces.Horse, Green), Black);
        GameState state = isHeld
            ? releasing with
            {
                Position = releasing.Position.Place(GreenThrone, Piece(12, Chaturaji2027Pieces.Raja, Yellow)),
            }
            : releasing;

        // Act
        Transition transition = this._rules.Apply(state, new OfferAction(Black, Green, [new PieceId(17)], []));

        // Assert
        Assert.Equal(
            (isAtOnce, isAtOnce ? Black : Green, isAtOnce ? 0 : 1),
            (transition.Events[0] is PrisonersReleased, transition.State.DecidingSeat, transition.State.Prisoners.Count)
        );
    }

    [Fact]
    public void Apply_WhenASeatOffersItsAllyATrade_WaitsOnTheAllyAndScoresNoOneIfAccepted()
    {
        // Arrange - Black holds Green's Horse; Green holds Black's Boat; Green's throne is free
        GameState releasing = this.Releasing(Piece(17, Chaturaji2027Pieces.Horse, Green), Black);
        GameState state = releasing with
        {
            Prisoners = releasing.Prisoners.Add(new Prisoner(Piece(0, Chaturaji2027Pieces.Boat, Black), Green)),
        };

        // Act
        OfferAction trade = new(Black, Green, [new PieceId(17)], [new PieceId(0)]);
        Transition offered = this._rules.Apply(state, trade);
        Transition accepted = this._rules.Apply(offered.State, new AcceptAction(Green));

        // Assert
        Assert.Equal(
            (Green, 0, state.Scores[Green], 0),
            (
                offered.State.DecidingSeat,
                accepted.Events.OfType<RansomRewarded>().Count(),
                accepted.State.Scores[Green],
                accepted.State.Prisoners.Count
            )
        );
    }

    [Theory]
    [InlineData("asking oneself")]
    [InlineData("asking for a piece taken lately")]
    public void Apply_WhenASeatAsksWhatItMayNotOfItsOwnTeam_ThrowsIllegalActionException(string why)
    {
        // Arrange - Black holds its own Horse, and Green's; Green holds Black's Boat, taken on this turn, if lately
        GameState releasing = this.Releasing(Piece(17, Chaturaji2027Pieces.Horse, Green), Black);
        GameState state = releasing with
        {
            Prisoners = releasing.Prisoners
                .Add(new Prisoner(Piece(1, Chaturaji2027Pieces.Horse, Black), Black))
                .Add(new Prisoner(Piece(0, Chaturaji2027Pieces.Boat, Black), Green)),
            TakenByOwnTeam = why == "asking for a piece taken lately"
                ? ImmutableDictionary<PieceId, int>.Empty.Add(new PieceId(0), releasing.TurnNumber)
                : [],
        };
        OfferAction offer = why == "asking oneself"
            ? new OfferAction(Black, Black, [new PieceId(1)], [new PieceId(1)])
            : new OfferAction(Black, Green, [new PieceId(17)], [new PieceId(0)]);

        // Act
        Exception? refused = Record.Exception(() => this._rules.Apply(state, offer));

        // Assert
        _ = Assert.IsType<IllegalActionException>(refused);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_WhenAReleasedPieceFindsAnEnemyOnItsSquare_TakesNothing(bool isRaja)
    {
        // Arrange - Black holds its own piece; Yellow's Pawn on that piece's square; Black's Raja on its throne, if
        // the piece is not the Raja
        Piece pawn = Piece(13, Chaturaji2027Pieces.Pawn, Yellow);
        (int id, PieceKindId kind, CellId home) = isRaja
            ? (3, Chaturaji2027Pieces.Raja, BlackThrone)
            : (2, Chaturaji2027Pieces.Elephant, Grid.CellAt(2, 0));
        GameState releasing = this.Releasing(Piece(id, kind, Black), Black);
        Position position = releasing.Position.Place(home, pawn);
        GameState state = releasing with
        {
            Position = isRaja ? position : position.Place(BlackThrone, Piece(3, Chaturaji2027Pieces.Raja, Black)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new OfferAction(Black, Black, [new PieceId(id)], []));

        // Assert
        Assert.Equal(
            (0, pawn),
            (transition.Events.OfType<PieceCaptured>().Count(), transition.State.Position.PieceAt(home))
        );
    }

    [Fact]
    public void Apply_WhenAnOfferIsAcceptedAndAPiecesHomeIsTaken_WaitsOnItsOwnerToChooseAmongItsKindsSquares()
    {
        // Arrange - Yellow's pawn 12 starts on b8, where Green's pawn stands; Yellow's other Pawns' are free
        GameState state = this.AcceptingRansom();

        // Act
        Transition transition = this._rules.Apply(state, new AcceptAction(Yellow));

        // Assert - nearest its own square first
        Assert.Equal(
            [
                new PlaceAction(Yellow, Grid.CellAt(1, 6)),
                new PlaceAction(Yellow, Grid.CellAt(1, 5)),
                new PlaceAction(Yellow, Grid.CellAt(1, 4)),
            ],
            this._rules.LegalActions(transition.State)
        );
    }

    [Fact]
    public void Apply_WhenARansomSendingARajaHomeIsAccepted_ScoresTheReceiverTwoForIt()
    {
        // Arrange - Black gives Yellow's pawn 12 back for its Raja, which Yellow holds
        GameState ransoms = this.AcceptingRansom();
        GameState state = ransoms with
        {
            Prisoners = ransoms.Prisoners.Add(new Prisoner(Piece(3, Chaturaji2027Pieces.Raja, Black), Yellow)),
            Offer = new RansomOffer(Black, Yellow, [new PieceId(12)], [new PieceId(3)]),
        };

        // Act
        Transition transition = this._rules.Apply(state, new AcceptAction(Yellow));

        // Assert
        Assert.Equal([new RansomRewarded(Yellow, 1, 2)], transition.Events.OfType<RansomRewarded>());
        Assert.Equal(state.Scores[Yellow] + 2, transition.State.Scores[Yellow]);
    }

    [Fact]
    public void Apply_WhenAGiftIsAccepted_ScoresTheReceiverNothing()
    {
        // Arrange - Black gives Yellow's pawn 12 back, asking nothing
        GameState state = this.AcceptingRansom() with
        {
            Offer = new RansomOffer(Black, Yellow, [new PieceId(12)], []),
        };

        // Act
        Transition transition = this._rules.Apply(state, new AcceptAction(Yellow));

        // Assert
        Assert.Equal(
            (0, state.Scores[Yellow]),
            (transition.Events.OfType<RansomRewarded>().Count(), transition.State.Scores[Yellow])
        );
    }

    [Fact]
    public void Apply_WhenAnOfferIsAcceptedAndEverySquareOfAPiecesKindIsTaken_WaitsOnItsOwnerToChooseAmongTheNearest()
    {
        // Arrange - Yellow's pawn 12 starts on b8, where Green's pawn stands; Yellow faces right
        GameState accepting = this.AcceptingRansom();
        GameState state = accepting with
        {
            Position = accepting.Position
                .Place(Grid.CellAt(1, 6), Piece(20, Chaturaji2027Pieces.Pawn, Green))
                .Place(Grid.CellAt(1, 5), Piece(21, Chaturaji2027Pieces.Pawn, Green))
                .Place(Grid.CellAt(1, 4), Piece(22, Chaturaji2027Pieces.Pawn, Green)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new AcceptAction(Yellow));

        // Assert - nearest Yellow's back rank, then nearest its left
        Assert.Equal([new RansomAccepted(state.Offer!), new RansomRewarded(Yellow, 1, 1)], transition.Events);
        Assert.Equal(state.Scores[Yellow] + 1, transition.State.Scores[Yellow]);
        Assert.Equal(
            (Yellow, null, 2, Black, false),
            (
                transition.State.DecidingSeat,
                transition.State.Offer,
                transition.State.Returning!.Prisoners.Count,
                transition.State.Returning.Resume,
                this._rules.MayOffer(transition.State)
            )
        );
        Assert.Equal(
            [
                new PlaceAction(Yellow, Grid.CellAt(0, 7)),
                new PlaceAction(Yellow, Grid.CellAt(0, 6)),
                new PlaceAction(Yellow, Grid.CellAt(2, 7)),
                new PlaceAction(Yellow, Grid.CellAt(2, 6)),
            ],
            this._rules.LegalActions(transition.State)
        );
        Assert.Equal(
            new DecisionTimer("ransom-return", new PlaceAction(Yellow, Grid.CellAt(0, 7))),
            this._rules.TimerOf(transition.State)
        );
    }

    [Fact]
    public void Apply_WhenAPieceGoingHomeIsPlaced_TheRestFollowAndTheOffererDecidesAgain()
    {
        // Arrange - Black's horse 1 follows Yellow's pawn, to its own free square, b1
        GameState waiting = this._rules.Apply(this.AcceptingRansom(), new AcceptAction(Yellow)).State;

        // Act
        Transition transition = this._rules.Apply(waiting, new PlaceAction(Yellow, Grid.CellAt(1, 5)));

        // Assert
        Piece pawn = Piece(12, Chaturaji2027Pieces.Pawn, Yellow);
        Piece horse = Piece(1, Chaturaji2027Pieces.Horse, Black);
        Assert.Equal(
            [new PieceReturned(pawn, Grid.CellAt(1, 5)), new PieceReturned(horse, Grid.CellAt(1, 0))],
            transition.Events
        );
        Assert.Equal(
            (Black, null, 1, pawn, horse),
            (
                transition.State.DecidingSeat,
                transition.State.Returning,
                transition.State.Prisoners.Count,
                transition.State.Position.PieceAt(Grid.CellAt(1, 5)),
                transition.State.Position.PieceAt(Grid.CellAt(1, 0))
            )
        );
    }

    [Theory]
    [InlineData(5, 5, true)]
    [InlineData(5, 6, false)]
    public void LegalActions_WhenDoublesAreRolled_LetACapturedPieceOfTheirKindEscapeHome(
        int first,
        int second,
        bool mayEscape
    )
    {
        // Arrange - Yellow holds Black's Raja 3, which starts on d1, and Black's Boat 0
        GameState state = this.Escapes() with { Dice = [first, second] };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            mayEscape ? [new EscapeAction(Black, new PieceId(3), BlackThrone)] : [],
            actions.OfType<EscapeAction>()
        );
    }

    [Fact]
    public void Apply_WhenAPieceEscapes_PutsItHomeForItsArmyAndEndsTheTurn()
    {
        // Arrange
        GameState state = this.Escapes() with { Dice = [5, 5] };
        Piece raja = Piece(3, Chaturaji2027Pieces.Raja, Black);

        // Act
        Transition transition = this._rules.Apply(state, new EscapeAction(Black, raja.Id, BlackThrone));

        // Assert
        Assert.Equal(new PieceEscaped(raja, BlackThrone, Black, HeldBy: Yellow), transition.Events[0]);
        Assert.Equal(
            (raja, 1, Yellow, true),
            (
                transition.State.Position.PieceAt(BlackThrone),
                transition.State.Prisoners.Count,
                transition.State.DecidingSeat,
                transition.State.Dice.IsEmpty
            )
        );
    }

    [Fact]
    public void Apply_WhenAnEnemyStandsWhereAPieceEscapesTo_TakesIt()
    {
        // Arrange - Yellow's Pawn stands on d1
        GameState escapes = this.Escapes();
        Piece pawn = Piece(20, Chaturaji2027Pieces.Pawn, Yellow);
        GameState state = escapes with { Dice = [5, 5], Position = escapes.Position.Place(BlackThrone, pawn) };

        // Act
        Transition transition = this._rules.Apply(state, new EscapeAction(Black, new PieceId(3), BlackThrone));

        // Assert
        Assert.Equal(new PieceCaptured(pawn, Black, 1), transition.Events[1]);
        Assert.Equal(
            (1, new Prisoner(pawn, Black)),
            (transition.State.Scores[Black], transition.State.Prisoners[^1])
        );
    }

    [Fact]
    public void Apply_WhenAnEscapeTakesTheLastEnemyPiece_EndsTheGameWithThatTeamWinning()
    {
        // Arrange - Yellow's Pawn on d1 is the last enemy piece
        GameState state = this.Escapes() with
        {
            Dice = [5, 5],
            Position = Position.Empty
                .Place(Grid.CellAt(3, 3), Piece(4, Chaturaji2027Pieces.Pawn, Black))
                .Place(BlackThrone, Piece(13, Chaturaji2027Pieces.Pawn, Yellow)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new EscapeAction(Black, new PieceId(3), BlackThrone));

        // Assert
        GameOutcome won = new([Black, Green], "one-team-left", "only one team has pieces left");
        Assert.Equal((null, won), (transition.State.DecidingSeat, transition.State.Outcome));
    }

    [Fact]
    public void LegalActions_WhenAPrisonerStartedNowhere_OffersItsEscapesAsAPieceGoingHomeFromARansom()
    {
        // Arrange - Black's Raja held by Yellow is one no game starts with, as a scenario may set up (the user's report
        // of 2026-11-19: the Mercenaries scenario answered 500)
        GameState state = this.Escapes() with
        {
            Dice = [5, 5],
            Prisoners = [new Prisoner(Piece(99, Chaturaji2027Pieces.Raja, Black), Yellow)],
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Contains(BlackThrone, actions.OfType<EscapeAction>().Select(escape => escape.Home));
    }

    [Fact]
    public void LegalActions_WhenAnAllyStandsWhereAPieceWouldEscapeTo_OffersTheNearestFreeSquares()
    {
        // Arrange - Green's Pawn stands on d1, and Black has no other Raja's square to go to
        GameState escapes = this.Escapes();
        GameState state = escapes with
        {
            Dice = [5, 5],
            Position = escapes.Position.Place(BlackThrone, Piece(21, Chaturaji2027Pieces.Pawn, Green)),
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert - on its own row first, then nearest the back rank, then nearest the left
        Assert.Equal(
            [Grid.CellAt(2, 0), Grid.CellAt(4, 0), Grid.CellAt(2, 1), Grid.CellAt(3, 1), Grid.CellAt(4, 1)],
            actions.OfType<EscapeAction>().Select(escape => escape.Home)
        );
    }

    [Fact]
    public void Apply_WhenOnlyAnEscapeCanUseTheDoubles_DoesNotForfeitThem()
    {
        // Arrange - Boats rolled, and Black has no Boat on the board, but Yellow holds one of Black's
        GameState state = this.Escapes();
        int[] boats = [1, 1];

        // Act
        Transition transition =
            this._rules.Apply(state with { AwaitedDice = new DiceRequest(2, 6) }, new DiceAction(Black, [.. boats]));

        // Assert
        Assert.Equal(Black, transition.State.DecidingSeat);
        Assert.Equal(
            [new PassAction(Black), new EscapeAction(Black, new PieceId(0), Grid.CellAt(0, 0))],
            this._rules.LegalActions(transition.State)
        );
    }

    [Theory]
    [InlineData(true, "elsewhere", false)]
    [InlineData(false, "elsewhere", true)]
    [InlineData(true, "on Black's throne", true)]
    [InlineData(false, "nowhere", false)]
    public void LegalActions_WhenAnAllyMayBeRegent_LetTheSeatHandItsTurnOver(
        bool hasBlackRaja,
        string greenRaja,
        bool mayHandOver
    )
    {
        // Arrange - Green may be regent while it has a Raja, and Black has none, or Green's is on Black's throne
        CellId? green = greenRaja switch
        {
            "elsewhere" => Grid.CellAt(6, 2),
            "on Black's throne" => BlackThrone,
            _ => null,
        };
        GameState state = this.Regency(hasBlackRaja, green);

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(mayHandOver ? [new HandOverAction(Black, Green)] : [], actions.OfType<HandOverAction>());
    }

    [Fact]
    public void Apply_WhenASeatHandsItsTurnOver_LetsTheRegentMoveTheSeatsOwnArmyOnly()
    {
        // Arrange - Black has no Raja; Green has
        GameState state = this.Regency(hasBlackRaja: false, Grid.CellAt(6, 2));

        // Act
        Transition transition = this._rules.Apply(state, new HandOverAction(Black, Green));

        // Assert
        ImmutableList<GameAction> actions = this._rules.LegalActions(transition.State);
        Assert.Equal((Green, Black), (transition.State.DecidingSeat, transition.State.ActingFor));
        Assert.Equal(
            [new TurnHandedOver(Black, Green), new CommandBegun(Green, Black, CommandBasis.Regency)],
            transition.Events
        );
        Assert.Equal(
            (true, false),
            (actions.Contains(new RollAction(Green)), actions.OfType<HandOverAction>().Any())
        );
        Assert.All(
            actions.OfType<MoveAction>(),
            move => Assert.Equal((Green, Grid.CellAt(0, 0)), (move.Actor, move.From))
        );
    }

    [Fact]
    public void Apply_WhenTheRegentHasUsedTheDice_PassesTheTurnOnFromTheSeat()
    {
        // Arrange - Black rolled two Elephants, then handed the turn to Green
        GameState rolled = this.Regency(hasBlackRaja: false, Grid.CellAt(6, 2)) with { Dice = [3, 4] };
        GameState state = this._rules.Apply(rolled, new HandOverAction(Black, Green)).State;

        // Act
        GameState once = this._rules.Apply(state, new MoveAction(Green, Grid.CellAt(0, 0), Grid.CellAt(0, 1))).State;
        Transition twice = this._rules.Apply(once, new MoveAction(Green, Grid.CellAt(0, 1), Grid.CellAt(0, 2)));

        // Assert
        Assert.Equal((Green, Black), (once.DecidingSeat, once.ActingFor));
        Assert.Equal(
            (Yellow, null, new TurnPassed(Black, Yellow)),
            (twice.State.DecidingSeat, twice.State.ActingFor, twice.Events.OfType<TurnPassed>().Single())
        );
        Assert.Equal(new CommandBegun(Green, Black, CommandBasis.LeaderlessAlly), twice.Events[^1]);
    }

    [Fact]
    public void Apply_WhenTheRegentHasMovedForASeatWithAnEnemyOnItsThrone_HandsTheOtherDieToTheOccupier()
    {
        // Arrange - Black has no Raja, and Yellow's sits on Black's throne; Black handed its turn to Green
        GameState regency = this.Regency(hasBlackRaja: false, Grid.CellAt(6, 2));
        GameState rolled = regency with
        {
            Dice = [3, 4],
            Position = regency.Position.Place(BlackThrone, Piece(11, Chaturaji2027Pieces.Raja, Yellow)),
        };
        GameState state = this._rules.Apply(rolled, new HandOverAction(Black, Green)).State;

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Green, Grid.CellAt(0, 0), Grid.CellAt(0, 1)));

        // Assert
        Assert.Equal(
            (Yellow, Black, new TurnShared(Black, Yellow)),
            (transition.State.DecidingSeat, transition.State.ActingFor, transition.Events.OfType<TurnShared>().Single())
        );
    }

    [Fact]
    public void Apply_WhenASeatWithAnEnemyOnItsThroneHandsOverBeforeRolling_LeavesTheRegentOnlyTheRoll()
    {
        // Arrange - Black has no Raja, and Yellow's sits on Black's throne
        GameState regency = this.Regency(hasBlackRaja: false, Grid.CellAt(6, 2));
        GameState state = regency with
        {
            Position = regency.Position.Place(BlackThrone, Piece(11, Chaturaji2027Pieces.Raja, Yellow)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new HandOverAction(Black, Green));

        // Assert
        Assert.Equal([new RollAction(Black), new HandOverAction(Black, Green)], this._rules.LegalActions(state));
        Assert.Equal([new RollAction(Green)], this._rules.LegalActions(transition.State));
    }

    [Fact]
    public void Apply_WhenASeatProposesEndingTheGame_AsksTheNextSeatClockwiseAgainstTheClock()
    {
        // Arrange - Black's turn; Green proposes, out of turn
        GameState state = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2));

        // Act
        Transition transition = this._rules.Apply(state, new ProposeEndAction(Green, Resigns: false));

        // Assert
        Assert.Equal(
            (Red, new EndProposal(Green, false, Black, null), new EndProposed(Green, false)),
            (transition.State.DecidingSeat, transition.State.Proposal, transition.Events.Single())
        );
        Assert.Equal(
            [new AnswerEndAction(Red, true), new AnswerEndAction(Red, false)],
            this._rules.LegalActions(transition.State)
        );
        Assert.Equal(
            (new DecisionTimer("end-answer", new AnswerEndAction(Red, false)), false),
            (this._rules.TimerOf(transition.State), this._rules.MayProposeEnd(transition.State, Yellow))
        );
    }

    [Fact]
    public void Apply_WhenEverySeatStillPlayingAgrees_EndsTheGameOnPoints()
    {
        // Arrange - Red has no pieces left, so is not asked; Black and Green lead
        GameState state = this.StateWith(
            (Grid.CellAt(3, 3), Piece(3, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(5, 5), Piece(13, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(2, 6), Piece(21, Chaturaji2027Pieces.Pawn, Green))
        ) with
        {
            Scores = this.Later().Scores.SetItem(Green, 4),
        };

        // Act
        GameState proposed = this._rules.Apply(state, new ProposeEndAction(Black, Resigns: false)).State;
        GameState once = this._rules.Apply(proposed, new AnswerEndAction(Yellow, true)).State;
        Transition twice = this._rules.Apply(once, new AnswerEndAction(Green, true));

        // Assert
        GameOutcome won = new([Black, Green], "agreement", "every player agreed to end it, so points decide");
        Assert.Equal((Green, null), (once.DecidingSeat, once.Outcome));
        Assert.Equal(
            (null, null, won),
            (twice.State.DecidingSeat, twice.State.Proposal, twice.State.Outcome)
        );
        Assert.Equal(new EndAgreed(Green), twice.Events[0]);
    }

    [Fact]
    public void Apply_WhenASeatRefusesToEndTheGame_ResumesWhereTheGameWas()
    {
        // Arrange - Green moves for Black, which has no Raja, with dice rolled; Yellow proposes
        GameState rolled = this.Regency(hasBlackRaja: false, Grid.CellAt(6, 2)) with { Dice = [3, 4] };
        GameState regency = this._rules.Apply(rolled, new HandOverAction(Black, Green)).State;
        GameState state = this._rules.Apply(regency, new ProposeEndAction(Yellow, Resigns: false)).State;

        // Act
        Transition transition = this._rules.Apply(state, new AnswerEndAction(Green, false));

        // Assert
        Assert.Equal(
            (Green, Black, null, "3,4", new EndRefused(Green)),
            (
                transition.State.DecidingSeat,
                transition.State.ActingFor,
                transition.State.Proposal,
                string.Join(',', transition.State.Dice),
                transition.Events.Single()
            )
        );
    }

    [Fact]
    public void Apply_WhenASeatRefusesToEndTheGame_RemembersTheTurnTheProposerWasRefusedOn()
    {
        // Arrange - Yellow proposes, on Green's turn
        GameState state = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2));
        GameState proposed = this._rules.Apply(state, new ProposeEndAction(Yellow, Resigns: false)).State;

        // Act
        Transition transition = this._rules.Apply(proposed, new AnswerEndAction(Green, false));

        // Assert
        Assert.Equal([(Yellow, state.TurnNumber)], transition.State.RefusedOn.Select(pair => (pair.Key, pair.Value)));
    }

    [Fact]
    public void Apply_WhenASeatThatGaveUpItsTurnsWouldBeAsked_TakesItsAgreementAsGiven()
    {
        // Arrange - Yellow gave up its turns earlier
        GameState state = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2)) with { Resigned = [Yellow] };

        // Act
        Transition transition = this._rules.Apply(state, new ProposeEndAction(Black, Resigns: false));

        // Assert
        Assert.Equal(Green, transition.State.DecidingSeat);
    }

    [Fact]
    public void Apply_WhenTheLastOfATeamGivesUpItsTurns_EndsTheGameOnPoints()
    {
        // Arrange - Green gave up its turns earlier; Black leads Yellow and Red by ten points, and 15 to 2 on the board
        GameState state = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2)) with
        {
            Resigned = [Green],
            Scores = this.Later().Scores.SetItem(Black, 10),
        };

        // Act
        Transition transition = this._rules.Apply(state, new ProposeEndAction(Black, Resigns: true));

        // Assert
        GameOutcome outcome = new([Black, Green], "team-gave-up", "a whole team gave up their turns, so points decide");
        Assert.Equal(
            (outcome, null, null),
            (transition.State.Outcome, transition.State.Proposal, transition.State.DecidingSeat)
        );
        Assert.Equal([new EndProposed(Black, true, IsAhead: true), new GameEnded(outcome)], transition.Events);
    }

    [Theory]
    [InlineData(true, 9, 0, "on")]
    [InlineData(false, 10, 0, "on")]
    [InlineData(true, 0, 0, "on")]
    [InlineData(true, 0, 1, "Yellow")]
    public void Apply_WhenTheLastOfATeamGivesUpItsTurns_EndsTheGameOnlyIfItTrailsOrLeadsByFar(
        bool hasBlackRaja,
        int black,
        int yellow,
        string expected
    )
    {
        // Arrange - Green gave up its turns earlier; on the board, Black and Green have 15, or 10 without
        // Black's Raja, to Yellow and Red's 2
        GameState state = this.Regency(hasBlackRaja, Grid.CellAt(6, 2)) with
        {
            Resigned = [Green],
            Scores = this.Later().Scores.SetItem(Black, black).SetItem(Yellow, yellow),
        };

        // Act
        Transition transition = this._rules.Apply(state, new ProposeEndAction(Black, Resigns: true));

        // Assert
        Assert.Equal(
            expected == "Yellow" ? [Yellow, Red] : null,
            transition.State.Outcome?.Winners
        );
    }

    [Fact]
    public void Apply_WhenTheEnemiesOfATeamThatGaveUpCatchUp_EndsTheGameOnPoints()
    {
        // Arrange - Black and Green gave up their turns earlier, a point ahead; Red has since drawn ahead
        GameState state = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2)) with
        {
            Resigned = [Black, Green],
            Scores = this.Later().Scores.SetItem(Black, 1).SetItem(Red, 2),
            DecidingSeat = Yellow,
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Yellow));

        // Assert
        Assert.Equal([Yellow, Red], transition.State.Outcome?.Winners);
    }

    [Fact]
    public void Apply_WhenOneOfATeamGivesUpItsTurnsWithAnAllyStillPlaying_AsksTheOthers()
    {
        // Arrange - Green, Black's ally, still plays
        GameState state = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2));

        // Act
        Transition transition = this._rules.Apply(state, new ProposeEndAction(Black, Resigns: true));

        // Assert
        Assert.Equal((null, Yellow), (transition.State.Outcome, transition.State.DecidingSeat));
    }

    [Fact]
    public void Apply_WhenTheProposerGaveUpItsTurnsAndIsRefused_PassesItsTurn()
    {
        // Arrange - Black, deciding, gives up its turns
        GameState state = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2));
        GameState proposed = this._rules.Apply(state, new ProposeEndAction(Black, Resigns: true)).State;

        // Act
        Transition transition = this._rules.Apply(proposed, new AnswerEndAction(Yellow, false));

        // Assert
        Assert.Equal(
            (Yellow, true),
            (transition.State.DecidingSeat, transition.State.Resigned.Contains(Black))
        );
        Assert.Equal(
            [new EndRefused(Yellow), new TurnGivenUp(Black), new TurnPassed(Black, Yellow)],
            transition.Events
        );
    }

    [Fact]
    public void Apply_WhenASeatGivesUpItsTurnsWhileItMayOfferRansoms_PassesOnOfferingOnceRefused()
    {
        // Arrange - Black's turn is over, and it may still offer ransoms; it gives up its turns
        GameState window = this.Ransoms() with { IsRansomWindow = true };
        GameState proposed = this._rules.Apply(window, new ProposeEndAction(Black, Resigns: true)).State;

        // Act
        Transition transition = this._rules.Apply(proposed, new AnswerEndAction(Yellow, false));

        // Assert
        Assert.Equal(
            (Yellow, false, new TurnGivenUp(Black)),
            (transition.State.DecidingSeat, transition.State.IsRansomWindow, transition.Events[1])
        );
    }

    [Fact]
    public void Apply_WhenTheTurnComesToASeatThatGaveUpWithAnAllyToRule_HandsItToTheRegent()
    {
        // Arrange - Black, with no Raja, gave up its turns; Green has a Raja
        GameState state = this.Regency(hasBlackRaja: false, Grid.CellAt(6, 2)) with
        {
            DecidingSeat = Red,
            Resigned = [Black],
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Red));

        // Assert
        Assert.Equal((Green, Black), (transition.State.DecidingSeat, transition.State.ActingFor));
        Assert.Equal(
            [
                new TurnPassed(Red, Black),
                new TurnHandedOver(Black, Green),
                new CommandBegun(Green, Black, CommandBasis.Regency),
            ],
            transition.Events
        );
    }

    [Fact]
    public void Apply_WhenTheTurnComesToASeatThatGaveUpWithNoRegent_PassesItOn()
    {
        // Arrange - Black, with its Raja, gave up its turns
        GameState state = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2)) with
        {
            DecidingSeat = Red,
            Resigned = [Black],
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Red));

        // Assert
        Assert.Equal(Yellow, transition.State.DecidingSeat);
        Assert.Equal(
            [new TurnPassed(Red, Black), new TurnGivenUp(Black), new TurnPassed(Black, Yellow)],
            transition.Events
        );
    }

    [Fact]
    public void Apply_WhenASeatThatGaveUpMustAnswerAgainstTheClock_LeavesItToTheClock()
    {
        // Arrange - Yellow gave up its turns; Red, its ally, still plays
        GameState ransoms = this.Ransoms();
        GameState state = ransoms with
        {
            Position = ransoms.Position.Place(Grid.CellAt(7, 7), Piece(27, Chaturaji2027Pieces.Pawn, Red)),
            Resigned = [Yellow],
        };

        // Act
        Transition transition = this._rules.Apply(state, new OfferAction(Black, Yellow, [new PieceId(12)], []));

        // Assert
        Assert.Equal(
            (Yellow, false),
            (transition.State.DecidingSeat, transition.Events.OfType<TurnGivenUp>().Any())
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Apply_WhenPassingWhileItMayOffer_PassesTheTurnWithoutARansomWindow(bool hasRolled)
    {
        // Arrange - Black holds prisoners, so could have offered before passing
        GameState state = this.Ransoms() with { Dice = hasRolled ? [5] : [] };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(
            (Yellow, false, false),
            (
                transition.State.DecidingSeat,
                transition.State.IsRansomWindow,
                transition.Events.OfType<RansomWindowOpened>().Any()
            )
        );
    }

    [Fact]
    public void Apply_WhenARollLetsNothingMoveWithPrisonersHeld_OpensTheRansomWindow()
    {
        // Arrange - Black, with only its Raja, waits on its dice
        GameState state = this.Ransoms() with { AwaitedDice = new DiceRequest(2, 6) };

        // Act
        Transition transition = this._rules.Apply(state, new DiceAction(Black, [2, 3]));

        // Assert
        Assert.Equal((Black, true), (transition.State.DecidingSeat, transition.State.IsRansomWindow));
    }

    [Fact]
    public void Apply_WhenATurnEndsWithPrisonersHeldByASeatThatGaveUp_PassesTheTurnWithoutARansomWindow()
    {
        // Arrange - Black holds prisoners, but gave up its turns while deciding; its last die moves its Raja
        GameState state = this.Ransoms() with { Resigned = [Black], Dice = [5] };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4)));

        // Assert
        Assert.Equal((Yellow, false), (transition.State.DecidingSeat, transition.State.IsRansomWindow));
    }

    [Theory]
    [InlineData("game over")]
    [InlineData("proposal waiting")]
    [InlineData("dice awaited")]
    [InlineData("rolling off")]
    [InlineData("no pieces")]
    [InlineData("gave up")]
    public void MayProposeEnd_WhenTheGameCannotPauseOrTheSeatGaveUp_IsFalse(string situation)
    {
        // Arrange - Red has no pieces left in the ransoms' position, nor, without prisoners, anything to play for
        GameState playing = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2));
        (GameState state, SeatId seat) = situation switch
        {
            "game over" => (playing with { Outcome = new GameOutcome([], "over", "over") }, Black),
            "proposal waiting" => (playing with { Proposal = new EndProposal(Yellow, false, Black, null) }, Black),
            "dice awaited" => (playing with { AwaitedDice = new DiceRequest(2, 6) }, Black),
            "rolling off" => (this._rules.CreateInitialState() with { AwaitedDice = null }, Black),
            "gave up" => (playing with { Resigned = [Black] }, Black),
            _ => (this.Ransoms() with { Prisoners = [] }, Red),
        };

        // Act
        bool mayPropose = this._rules.MayProposeEnd(state, seat);

        // Assert
        Assert.False(mayPropose);
    }

    [Fact]
    public void Apply_WhenASeatThatGaveUpRejoins_PlaysItsOwnTurnsAgain()
    {
        // Arrange - Black's turn; Yellow gave up its turns
        GameState state = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2)) with { Resigned = [Yellow] };

        // Act
        Transition rejoined = this._rules.Apply(state, new RejoinAction(Yellow));
        Transition passed = this._rules.Apply(rejoined.State, new PassAction(Black));

        // Assert
        Assert.Equal(
            (Black, true, new Rejoined(Yellow)),
            (rejoined.State.DecidingSeat, rejoined.State.Resigned.IsEmpty, rejoined.Events.Single())
        );
        Assert.Equal([new TurnPassed(Black, Yellow)], passed.Events);
    }

    [Theory]
    [InlineData("playing")]
    [InlineData("proposal waiting")]
    [InlineData("game over")]
    public void MayRejoin_WhenTheSeatPlaysOnOrMayNotYet_IsFalse(string situation)
    {
        // Arrange - Black gave up its turns, unless still playing
        GameState gaveUp = this.Regency(hasBlackRaja: true, Grid.CellAt(6, 2)) with { Resigned = [Black] };
        GameState state = situation switch
        {
            "playing" => gaveUp with { Resigned = [] },
            "proposal waiting" => gaveUp with { Proposal = new EndProposal(Black, true, Black, null) },
            _ => gaveUp with { Outcome = new GameOutcome([], "over", "over") },
        };

        // Act
        (bool May, bool Before) mayRejoin = (this._rules.MayRejoin(state, Black), this._rules.MayRejoin(gaveUp, Black));

        // Assert
        Assert.Equal((false, true), mayRejoin);
    }

    [Fact]
    public void Apply_WhenASeatMayNotRejoin_ThrowsIllegalActionException()
    {
        // Arrange - Yellow never gave up its turns
        GameState state = this.Later();

        // Act
        IllegalActionException exception = Assert.Throws<IllegalActionException>(
            () => this._rules.Apply(state, new RejoinAction(Yellow))
        );

        // Assert
        Assert.Contains("is not allowed now", exception.Message);
    }

    [Fact]
    public void Apply_WhenASeatMayNotProposeEndingTheGame_ThrowsIllegalActionException()
    {
        // Arrange - the dice are awaited
        GameState state = this.Later() with { AwaitedDice = new DiceRequest(2, 6) };
        ProposeEndAction propose = new(Yellow, Resigns: false);

        // Act
        IllegalActionException exception = Assert.Throws<IllegalActionException>(
            () => this._rules.Apply(state, propose)
        );

        // Assert
        Assert.Contains("is not allowed now", exception.Message);
    }

    [Fact]
    public void Apply_WhenARajaEntersAndLeavesAnEnemysThrone_TellsOfTheControlItGainsAndLoses()
    {
        // Arrange - Black's Raja beside Yellow's throne; every seat has its Raja
        GameState state = this.Commands(Grid.CellAt(1, 4), Grid.CellAt(6, 2));

        // Act
        Transition entered = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(1, 4), YellowThrone));
        Transition left = this._rules.Apply(
            entered.State with { DecidingSeat = Black },
            new MoveAction(Black, YellowThrone, Grid.CellAt(1, 4))
        );

        // Assert
        Assert.Equal(new CommandBegun(Black, Yellow, CommandBasis.EnemyThrone), entered.Events[^1]);
        Assert.Equal(new CommandEnded(Black, Yellow), left.Events[^1]);
    }

    [Fact]
    public void Apply_WhenARajaEntersAnAllysThroneWithNoEnemyRajaLeft_TellsOfTheControlAndTheEmpire()
    {
        // Arrange - Black's Raja beside Green's throne; Yellow and Red have no Raja
        GameState state = this.Commands(Grid.CellAt(4, 6), Grid.CellAt(6, 2), hasEnemyRajas: false);

        // Act
        Transition entered = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(4, 6), GreenThrone));
        Transition left = this._rules.Apply(
            entered.State with { DecidingSeat = Black },
            new MoveAction(Black, GreenThrone, Grid.CellAt(4, 6))
        );

        // Assert
        Assert.Equal(
            [new CommandBegun(Black, Green, CommandBasis.AllyThrone), new EmpireBegun([Black, Green])],
            entered.Events.TakeLast(2)
        );
        Assert.Equal([new CommandEnded(Black, Green), new EmpireEnded([Black, Green])], left.Events.TakeLast(2));
    }

    [Fact]
    public void Apply_WhenTakingTheLastEnemyRajaCreatesTheEmpire_TellsOfItOnlyOnce()
    {
        // Arrange - Green has no Raja, so Black commands its army; Black's Raja is beside Yellow's, the last
        GameState commands = this.Commands(Grid.CellAt(3, 3), greenRaja: null, hasEnemyRajas: false);
        GameState state = commands with
        {
            Position = commands.Position.Place(Grid.CellAt(4, 4), Piece(11, Chaturaji2027Pieces.Raja, Yellow)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(4, 4)));

        // Assert
        Assert.Equal(
            (1, false),
            (transition.Events.OfType<EmpireCreated>().Count(), transition.Events.OfType<EmpireBegun>().Any())
        );
    }

    [Fact]
    public void Apply_WhenAnAllyLosesItsRaja_TellsThatTheOtherNowHasPartialControlOfItsArmy()
    {
        // Arrange - Yellow's Elephant may take Green's Raja
        GameState state = this.Commands(Grid.CellAt(3, 3), Grid.CellAt(6, 2)) with { DecidingSeat = Yellow };
        GameState armed = state with
        {
            Position = state.Position.Place(Grid.CellAt(6, 0), Piece(12, Chaturaji2027Pieces.Elephant, Yellow)),
            Dice = [3],
        };

        // Act
        Transition transition = this._rules.Apply(armed, new MoveAction(Yellow, Grid.CellAt(6, 0), Grid.CellAt(6, 2)));

        // Assert
        Assert.Contains(new CommandBegun(Black, Green, CommandBasis.LeaderlessAlly), transition.Events);
    }

    [Fact]
    public void Apply_WhenASeatVotesOnWaitingForAnother_StandsByItUntilChanged()
    {
        // Arrange - Black's turn
        GameState state = this.Commands(Grid.CellAt(3, 3), Grid.CellAt(6, 2));

        // Act
        Transition stopped = this._rules.Apply(state, new VoteAwayAction(Yellow, Black, Stops: true));
        Transition waits = this._rules.Apply(stopped.State, new VoteAwayAction(Yellow, Black, Stops: false));

        // Assert
        Assert.Equal([Yellow], stopped.State.Absence.StoppingFor(Black));
        Assert.Equal(
            (new AwayVoted(Yellow, Black, true), Black),
            (stopped.Events.Single(), stopped.State.DecidingSeat)
        );
        Assert.Equal(
            (true, new AwayVoted(Yellow, Black, false)),
            (waits.State.Absence.StopVotes.IsEmpty, waits.Events.Single())
        );
    }

    [Theory]
    [InlineData("game over")]
    [InlineData("oneself")]
    [InlineData("voter has no pieces")]
    [InlineData("voter gave up")]
    [InlineData("absent has no pieces")]
    public void MayVoteAway_WhenEitherSeatIsOutOrTheyAreOne_IsFalse(string why)
    {
        // Arrange - in the ransoms' position, Red has no pieces; without prisoners, nothing to play for
        GameState playing = this.Ransoms();
        GameState freed = playing with { Prisoners = [] };
        (GameState state, SeatId voter, SeatId absent) = why switch
        {
            "game over" => (playing with { Outcome = new GameOutcome([], "over", "over") }, Yellow, Black),
            "oneself" => (playing, Black, Black),
            "voter has no pieces" => (freed, Red, Black),
            "voter gave up" => (playing with { Resigned = [Yellow] }, Yellow, Black),
            _ => (freed, Yellow, Red),
        };

        // Act
        (bool May, bool Otherwise) mayVote =
            (this._rules.MayVoteAway(state, voter, absent), this._rules.MayVoteAway(playing, Yellow, Black));

        // Assert
        Assert.Equal((false, true), mayVote);
    }

    [Fact]
    public void Apply_WhenASeatMayNotVoteOnWaiting_ThrowsIllegalActionException()
    {
        // Arrange
        GameState state = this.Later();

        // Act
        IllegalActionException exception = Assert.Throws<IllegalActionException>(
            () => this._rules.Apply(state, new VoteAwayAction(Black, Black, Stops: true))
        );

        // Assert
        Assert.Contains("is not allowed now", exception.Message);
    }

    [Fact]
    public void Apply_WhenASeatAwayPasses_CountsTheTurnItMissed()
    {
        // Arrange - Black's turn; it had said it was back
        GameState state = this.Commands(Grid.CellAt(3, 3), Grid.CellAt(6, 2)) with
        {
            Absence = Absence.None with { Returning = [Black] },
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAwayAction(Black));

        // Assert
        Assert.Equal(
            (Yellow, 1, false, false),
            (
                transition.State.DecidingSeat,
                transition.State.Absence.MissedBy(Black),
                transition.State.Absence.Returning.Contains(Black),
                transition.State.Resigned.Contains(Black)
            )
        );
        Assert.Equal([new TurnPassedAway(Black, 1, 3), new TurnPassed(Black, Yellow)], transition.Events);
    }

    [Fact]
    public void Apply_WhenASeatAwayMissesItsLastTurnAllowed_GivesUpItsTurns()
    {
        // Arrange - Black missed two turns already
        GameState state = this.Commands(Grid.CellAt(3, 3), Grid.CellAt(6, 2)) with
        {
            Absence = Absence.None with { Missed = Absence.None.Missed.Add(Black, 2) },
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAwayAction(Black));

        // Assert
        Assert.Equal(
            (true, true, new TurnPassedAway(Black, 3, 3)),
            (
                transition.State.Resigned.Contains(Black),
                this._rules.MayRejoin(transition.State, Black),
                transition.Events[0]
            )
        );
    }

    [Theory]
    [InlineData("not deciding")]
    [InlineData("game over")]
    [InlineData("dice awaited")]
    [InlineData("timed")]
    public void Apply_WhenASeatMayNotPassAsAway_ThrowsIllegalActionException(string why)
    {
        // Arrange
        GameState state = why switch
        {
            "game over" => this.Later() with { DecidingSeat = null, Outcome = new GameOutcome([], "over", "over") },
            "dice awaited" => this.Later() with { AwaitedDice = new DiceRequest(2, 6) },
            "timed" => this.Ransoms() with { IsRansomWindow = true },
            _ => this.Later(),
        };
        SeatId seat = why == "not deciding" ? Yellow : Black;

        // Act
        IllegalActionException exception = Assert.Throws<IllegalActionException>(
            () => this._rules.Apply(state, new PassAwayAction(seat))
        );

        // Assert
        Assert.Contains("is not allowed now", exception.Message);
    }

    [Fact]
    public void Apply_WhenASeatThatWasAwayPlays_ForgetsItsAbsence()
    {
        // Arrange - Black missed a turn, and Yellow would stop waiting for it
        GameState state = this.Later() with
        {
            Absence = new Absence([new KeyValuePair<SeatId, int>(Black, 1)], [new AwayVote(Yellow, Black)], []),
        };

        // Act
        Transition transition = this._rules.Apply(state, new RollAction(Black));

        // Assert
        Assert.Equal((0, true), (transition.State.Absence.MissedBy(Black), transition.State.Absence.StopVotes.IsEmpty));
    }

    [Fact]
    public void Apply_WhenASeatThatMissedTurnsSaysItIsBack_IsWaitedForAgainButStillCountsThem()
    {
        // Arrange - Black missed a turn; Yellow decides
        GameState state = this.Later() with
        {
            DecidingSeat = Yellow,
            Absence = Absence.None with { Missed = Absence.None.Missed.Add(Black, 1) },
        };

        // Act
        Transition transition = this._rules.Apply(state, new RejoinAction(Black));

        // Assert
        Assert.Equal(
            (true, 1, false, new Rejoined(Black)),
            (
                transition.State.Absence.Returning.Contains(Black),
                transition.State.Absence.MissedBy(Black),
                this._rules.MayRejoin(transition.State, Black),
                transition.Events.Single()
            )
        );
    }

    [Fact]
    public void Apply_WhenAnOfferIsDeclined_KeepsThePrisonersAndTheOffererDecidesAgain()
    {
        // Arrange
        GameState state = this.Ransoms() with
        {
            DecidingSeat = Yellow,
            Offer = new RansomOffer(Black, Yellow, [new PieceId(12)], []),
        };

        // Act
        Transition transition = this._rules.Apply(state, new DeclineAction(Yellow));

        // Assert
        Assert.Equal(
            (Black, null, 3, new RansomDeclined(state.Offer)),
            (
                transition.State.DecidingSeat,
                transition.State.Offer,
                transition.State.Prisoners.Count,
                transition.Events.Single()
            )
        );
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void RansomPointsOf_WhenAskedForBlacksHorse_IsWhatTheReceiverWouldScore(int receiver, int expected)
    {
        // Arrange - an enemy (Yellow) scores for sending a prisoner home; an ally (Green), nothing
        RansomOffer offer = new(Black, new SeatId(receiver), [new PieceId(12)], [new PieceId(1)]);

        // Act
        int points = this._rules.RansomPointsOf(this.Ransoms(), offer);

        // Assert
        Assert.Equal(expected, points);
    }

    [Fact]
    public void Apply_WhenAnOfferIsDeclined_RemembersItForTheRestOfTheGame()
    {
        // Arrange
        RansomOffer offer = new(Black, Yellow, [new PieceId(12)], []);
        GameState state = this.Ransoms() with { DecidingSeat = Yellow, Offer = offer };

        // Act
        Transition transition = this._rules.Apply(state, new DeclineAction(Yellow));

        // Assert
        Assert.Equal(
            [new DeclinedOffer(offer, state.TurnNumber, state.Position)],
            transition.State.OffersDeclined
        );
    }

    [Fact]
    public void Apply_WhenASeatOffersOneWhoseOfferItDeclined_ForgetsThatDecline()
    {
        // Arrange - Black declined offers of Yellow's and of Red's; now Black offers Yellow
        DeclinedOffer yellows = new(new RansomOffer(Yellow, Black, [new PieceId(98)], []), 0, Position.Empty);
        DeclinedOffer reds = new(new RansomOffer(Red, Black, [new PieceId(99)], []), 0, Position.Empty);
        GameState state = this.Ransoms() with { OffersDeclined = [yellows, reds] };

        // Act
        Transition transition = this._rules.Apply(state, new OfferAction(Black, Yellow, [new PieceId(12)], []));

        // Assert
        Assert.Equal([reds], transition.State.OffersDeclined);
    }

    [Fact]
    public void Apply_WhenATurnEndsWithPrisonersHeld_OpensTheRansomWindowAgainstTheClock()
    {
        // Arrange - Black's last die moves its Raja, which ends its turn
        GameState state = this.Ransoms() with { Dice = [5] };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Grid.CellAt(3, 3), Grid.CellAt(3, 4)));

        // Assert
        Assert.Equal(
            (Black, true, 0, 2, new RansomWindowOpened(Black)),
            (
                transition.State.DecidingSeat,
                transition.State.IsRansomWindow,
                transition.State.IdlePasses,
                transition.State.TurnNumber,
                transition.Events[^1]
            )
        );
        Assert.Equal([new PassAction(Black)], this._rules.LegalActions(transition.State));
        Assert.Equal(
            (new DecisionTimer("ransom-window", new PassAction(Black)), true),
            (this._rules.TimerOf(transition.State), this._rules.MayOffer(transition.State))
        );
    }

    [Fact]
    public void Apply_WhenDoneOffering_PassesTheTurnKeepingTheIdlePasses()
    {
        // Arrange
        GameState state = this.Ransoms() with { IsRansomWindow = true, IdlePasses = 1 };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(
            (Yellow, false, 1, new TurnPassed(Black, Yellow)),
            (
                transition.State.DecidingSeat,
                transition.State.IsRansomWindow,
                transition.State.IdlePasses,
                transition.Events.Single()
            )
        );
    }

    [Fact]
    public void TimerOf_WhenNoOfferWaitsAndTheTurnGoesOn_IsNull()
    {
        // Arrange
        GameState state = this.Ransoms();

        // Act
        DecisionTimer? timer = this._rules.TimerOf(state);

        // Assert
        Assert.Null(timer);
    }

    [Fact]
    public void Parse_WhenGivenADescribedMove_ReturnsTheMove()
    {
        // Arrange
        MoveAction move = new(Black, Grid.CellAt(0, 1), Grid.CellAt(0, 2));

        // Act
        GameAction parsed = this._rules.Parse(move.Describe());

        // Assert
        Assert.Equal(move, parsed);
    }

    [Fact]
    public void NameOf_WhenGivenAPieceKind_ReturnsItsChaturajiName()
    {
        // Arrange - nothing beyond the rules

        // Act
        string name = this._rules.NameOf(Chaturaji2027Pieces.Elephant);

        // Assert
        Assert.Equal("Elephant", name);
    }

    [Fact]
    public void NameOf_WhenGivenASeat_ReturnsItsColour()
    {
        // Arrange - nothing beyond the rules

        // Act
        string name = this._rules.NameOf(Green);

        // Assert
        Assert.Equal("Green", name);
    }

    [Theory]
    [InlineData(1, "Boat")]
    [InlineData(2, "Horse")]
    [InlineData(3, "Elephant")]
    [InlineData(6, "Pawn or Raja")]
    [InlineData(7, "Nothing")]
    public void NameOfDie_WhenGivenAValue_NamesTheKindsItLetsMove(int value, string expected)
    {
        // Arrange - nothing beyond the rules

        // Act
        string name = this._rules.NameOfDie(value);

        // Assert
        Assert.Equal(expected, name);
    }

    [Fact]
    public void Thrones_WhenRead_AreWhereEachRajaStarts()
    {
        // Arrange
        GameState state = this._rules.CreateInitialState();

        // Act
        ImmutableDictionary<SeatId, CellId> thrones = this._rules.Thrones;

        // Assert
        Assert.Equal(
            "raja 0|raja 1|raja 2|raja 3",
            string.Join(
                "|",
                state.Seats.Select(seat => state.Position.PieceAt(thrones[seat.Id]))
                    .Select(raja => $"{raja?.Kind.Value} {raja?.Owner.Value}")
            )
        );
    }

    private static Position Placed(Position position, (CellId Cell, Piece Piece) placed) =>
        position.Place(placed.Cell, placed.Piece);

    private static Piece Piece(int id, PieceKindId kind, SeatId owner) => new(new PieceId(id), kind, owner);

    private static PieceKindId KindOf(Chaturaji2027PiecesKind kind) =>
        kind switch
        {
            Chaturaji2027PiecesKind.Raja => Chaturaji2027Pieces.Raja,
            Chaturaji2027PiecesKind.Elephant => Chaturaji2027Pieces.Elephant,
            Chaturaji2027PiecesKind.Horse => Chaturaji2027Pieces.Horse,
            _ => Chaturaji2027Pieces.Pawn,
        };

    /// <summary>Each seat in turn rolls one value, in the order the roll-off asks for them.</summary>
    private Transition RollOff(GameState state, params int[] values) =>
        values.Aggregate(
            new Transition(state, []),
            (rolled, value) =>
            {
                SeatId roller = rolled.State.DecidingSeat!.Value;
                Transition next = this._rules.Apply(rolled.State, new DiceAction(roller, [value]));
                return next with { Events = rolled.Events.AddRange(next.Events) };
            }
        );

    /// <summary>The starting position on the second turn, past the roll-off.</summary>
    private GameState Later() =>
        this._rules.CreateInitialState() with { TurnNumber = 2, RollOff = [], AwaitedDice = null };

    /// <summary>Black's pawn and Green's, back to back in mid-board, with a Yellow pawn, on a later turn.</summary>
    private GameState BackToBack() =>
        this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(3, 4), Piece(2, Chaturaji2027Pieces.Pawn, Green)),
            (Grid.CellAt(0, 7), Piece(3, Chaturaji2027Pieces.Pawn, Yellow))
        );

    /// <summary>Black's pawn in mid-board and its boat in the corner, with a Yellow pawn, on a later turn.</summary>
    private GameState PawnAndBoat() =>
        this.StateWith(
            (Grid.CellAt(3, 3), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(0, 0), Piece(2, Chaturaji2027Pieces.Boat, Black)),
            (Grid.CellAt(0, 7), Piece(3, Chaturaji2027Pieces.Pawn, Yellow))
        );

    /// <summary>
    /// Yellow's turn, with dice 5 and 2 rolled, and Black's Raja on Yellow's throne: Yellow has a pawn
    /// facing right and a horse; Green has a pawn to take the next turn.
    /// </summary>
    private GameState SharedTurn() =>
        this.StateWith(
            (YellowThrone, Piece(1, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(3, 3), Piece(2, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(1, 1), Piece(3, Chaturaji2027Pieces.Horse, Yellow)),
            (Grid.CellAt(4, 6), Piece(4, Chaturaji2027Pieces.Pawn, Green))
        ) with
        {
            DecidingSeat = Yellow,
            Dice = [5, 2],
        };

    /// <summary>
    /// Black's turn, before rolling: Black holds Yellow's pawn 12 (which starts on b8, where Green's
    /// pawn stands) and Red's pawn 14; Yellow holds Black's horse 1, which starts on b1.
    /// </summary>
    private GameState Ransoms() =>
        this.StateWith(
            (Grid.CellAt(3, 3), Piece(2, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(1, 7), Piece(3, Chaturaji2027Pieces.Pawn, Green)),
            (Grid.CellAt(5, 5), Piece(4, Chaturaji2027Pieces.Raja, Yellow))
        ) with
        {
            Prisoners =
            [
                new Prisoner(Piece(12, Chaturaji2027Pieces.Pawn, Yellow), Black),
                new Prisoner(Piece(14, Chaturaji2027Pieces.Pawn, Red), Black),
                new Prisoner(Piece(1, Chaturaji2027Pieces.Horse, Black), Yellow),
            ],
        };

    /// <summary>
    /// Captured pieces to promote into: Black's Horse and Pawn, Green's Elephant (twice held by Red, once
    /// by Black), Yellow's Boat and Pawn.
    /// </summary>
    private static GameState PromotionPool(GameState state) =>
        state with
        {
            Prisoners =
            [
                new Prisoner(Piece(10, Chaturaji2027Pieces.Horse, Black), Yellow),
                new Prisoner(Piece(11, Chaturaji2027Pieces.Elephant, Green), Red),
                new Prisoner(Piece(12, Chaturaji2027Pieces.Pawn, Black), Yellow),
                new Prisoner(Piece(13, Chaturaji2027Pieces.Boat, Yellow), Black),
                new Prisoner(Piece(15, Chaturaji2027Pieces.Elephant, Green), Black),
                new Prisoner(Piece(16, Chaturaji2027Pieces.Pawn, Yellow), Green),
                new Prisoner(Piece(17, Chaturaji2027Pieces.Elephant, Green), Red),
            ],
        };

    /// <summary>
    /// Black's turn, before rolling: its pawn is a step from the top edge; Red holds Green's Elephant
    /// 11, and Yellow has a Raja to play on.
    /// </summary>
    private GameState FarEdgeAhead() =>
        this.StateWith(
            (Grid.CellAt(2, 6), Piece(1, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(5, 5), Piece(3, Chaturaji2027Pieces.Raja, Yellow))
        ) with
        {
            Prisoners = [new Prisoner(Piece(11, Chaturaji2027Pieces.Elephant, Green), Red)],
        };

    /// <summary>Yellow answering Black's offer of Yellow's pawn 12 back, for Black's horse 1.</summary>
    /// <summary>
    /// Black's turn, with a Pawn in mid-board: Yellow holds Black's Raja 3 (which starts on d1, Black's
    /// throne) and Black's Boat 0 (which starts on a1); Yellow has a Pawn to take the next turn.
    /// </summary>
    private GameState Escapes() =>
        this.StateWith(
            (Grid.CellAt(3, 3), Piece(4, Chaturaji2027Pieces.Pawn, Black)),
            (Grid.CellAt(5, 5), Piece(13, Chaturaji2027Pieces.Pawn, Yellow))
        ) with
        {
            Prisoners =
            [
                new Prisoner(Piece(3, Chaturaji2027Pieces.Raja, Black), Yellow),
                new Prisoner(Piece(0, Chaturaji2027Pieces.Boat, Black), Yellow),
            ],
        };

    /// <summary>
    /// Black's Elephant on a1, with Black's Raja on <paramref name="blackRaja"/>; Yellow's Raja on the a-file, the
    /// last enemy Raja, beside a Pawn each of Yellow's and Red's; and Green's Pawn, and its Raja if
    /// <paramref name="hasGreenRaja"/>.
    /// </summary>
    private GameState Empire(CellId blackRaja, bool hasGreenRaja, int yellowRajaRow = 5)
    {
        GameState state = this.StateWith(
            (Grid.CellAt(0, 0), Piece(2, Chaturaji2027Pieces.Elephant, Black)),
            (blackRaja, Piece(3, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(0, yellowRajaRow), Piece(11, Chaturaji2027Pieces.Raja, Yellow)),
            (Grid.CellAt(5, 5), Piece(13, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(6, 6), Piece(29, Chaturaji2027Pieces.Pawn, Red)),
            (Grid.CellAt(2, 6), Piece(21, Chaturaji2027Pieces.Pawn, Green))
        );
        return hasGreenRaja
            ? state with
            {
                Position = state.Position.Place(Grid.CellAt(6, 2), Piece(19, Chaturaji2027Pieces.Raja, Green)),
            }
            : state;
    }

    /// <summary>
    /// Black's turn, its Raja on <paramref name="blackRaja"/>, nothing near it; a Pawn each of Yellow's, Green's
    /// and Red's far away.
    /// </summary>
    private GameState Farm(CellId blackRaja) =>
        this.StateWith(
            (blackRaja, Piece(3, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(7, 7), Piece(13, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(6, 7), Piece(21, Chaturaji2027Pieces.Pawn, Green)),
            (Grid.CellAt(7, 0), Piece(29, Chaturaji2027Pieces.Pawn, Red))
        );

    /// <summary>
    /// Green's turn, with no Raja of its own but a Pawn; Black's Raja on Yellow's throne; Yellow's Pawn; and, if
    /// <paramref name="hasRetiredRed"/>, Red's Raja, Red retired, else nothing of Red's.
    /// </summary>
    private GameState EveryPiece(bool hasRetiredRed)
    {
        GameState state = this.StateWith(
            (YellowThrone, Piece(3, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(2, 6), Piece(21, Chaturaji2027Pieces.Pawn, Green)),
            (Grid.CellAt(5, 5), Piece(13, Chaturaji2027Pieces.Pawn, Yellow))
        ) with
        {
            DecidingSeat = Green,
        };
        return hasRetiredRed
            ? state with
            {
                Position = state.Position.Place(Grid.CellAt(7, 7), Piece(27, Chaturaji2027Pieces.Raja, Red)),
                Retired = [Red],
            }
            : state;
    }

    /// <summary>
    /// Black's turn, with its Elephant on a1, and its Raja on d4 if <paramref name="hasBlackRaja"/>; Green's
    /// Pawn, and Green's Raja on <paramref name="greenRaja"/> if any; a Pawn each of Yellow's and Red's.
    /// </summary>
    private GameState Regency(bool hasBlackRaja, CellId? greenRaja)
    {
        GameState state = this.StateWith(
            (Grid.CellAt(0, 0), Piece(2, Chaturaji2027Pieces.Elephant, Black)),
            (Grid.CellAt(5, 5), Piece(13, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(6, 6), Piece(29, Chaturaji2027Pieces.Pawn, Red)),
            (Grid.CellAt(2, 6), Piece(21, Chaturaji2027Pieces.Pawn, Green))
        );
        Position black = hasBlackRaja
            ? state.Position.Place(Grid.CellAt(3, 3), Piece(3, Chaturaji2027Pieces.Raja, Black))
            : state.Position;
        return state with
        {
            Position = greenRaja is { } cell ? black.Place(cell, Piece(19, Chaturaji2027Pieces.Raja, Green)) : black,
        };
    }

    /// <summary>
    /// Black's turn, before rolling, with Black's Raja on <paramref name="blackRaja"/>, and Green's Pawn, and
    /// its Raja on <paramref name="greenRaja"/> if any; Yellow and Red each have a Pawn, and a Raja if
    /// <paramref name="hasEnemyRajas"/>.
    /// </summary>
    private GameState Commands(CellId blackRaja, CellId? greenRaja, bool hasEnemyRajas = true)
    {
        GameState state = this.StateWith(
            (blackRaja, Piece(3, Chaturaji2027Pieces.Raja, Black)),
            (Grid.CellAt(2, 6), Piece(21, Chaturaji2027Pieces.Pawn, Green)),
            (Grid.CellAt(5, 5), Piece(13, Chaturaji2027Pieces.Pawn, Yellow)),
            (Grid.CellAt(6, 6), Piece(29, Chaturaji2027Pieces.Pawn, Red))
        );
        Position green = greenRaja is { } cell
            ? state.Position.Place(cell, Piece(19, Chaturaji2027Pieces.Raja, Green))
            : state.Position;
        Position all = hasEnemyRajas
            ? green
                .Place(Grid.CellAt(1, 1), Piece(11, Chaturaji2027Pieces.Raja, Yellow))
                .Place(Grid.CellAt(7, 7), Piece(27, Chaturaji2027Pieces.Raja, Red))
            : green;
        return state with { Position = all };
    }

    /// <summary>
    /// Black's turn, on turn 10, <paramref name="holder"/> holding <paramref name="prisoner"/>; Green's Pawn and
    /// Yellow's in mid-board, on no one's starting square.
    /// </summary>
    private GameState Releasing(Piece prisoner, SeatId holder) =>
        this.StateWith(
            (Grid.CellAt(3, 4), Piece(21, Chaturaji2027Pieces.Pawn, Green)),
            (Grid.CellAt(4, 3), Piece(14, Chaturaji2027Pieces.Pawn, Yellow))
        ) with
        {
            TurnNumber = 10,
            Prisoners = [new Prisoner(prisoner, holder)],
        };

    private GameState AcceptingRansom() =>
        this.Ransoms() with
        {
            DecidingSeat = Yellow,
            Offer = new RansomOffer(Black, Yellow, [new PieceId(12)], [new PieceId(1)]),
        };

    /// <summary>
    /// Black's turn: its Boat on b2, Yellow's on e4, Green's on d5, and <paramref name="onE5"/>; every Raja on its
    /// throne.
    /// </summary>
    private GameState Triumph(Piece onE5) =>
        this.WithRajas(
            (Grid.CellAt(1, 1), Piece(1, Chaturaji2027Pieces.Boat, Black)),
            (Grid.CellAt(4, 3), Piece(2, Chaturaji2027Pieces.Boat, Yellow)),
            (Grid.CellAt(3, 4), Piece(3, Chaturaji2027Pieces.Boat, Green)),
            (Grid.CellAt(4, 4), onE5)
        );

    /// <summary>Black's turn, with these pieces, and every Raja on its throne.</summary>
    private GameState WithRajas(params (CellId Cell, Piece Piece)[] placements) =>
        this.StateWith(
            [
                .. placements,
                (this._rules.Thrones[Black], Piece(10, Chaturaji2027Pieces.Raja, Black)),
                (this._rules.Thrones[Yellow], Piece(11, Chaturaji2027Pieces.Raja, Yellow)),
                (this._rules.Thrones[Green], Piece(12, Chaturaji2027Pieces.Raja, Green)),
                (this._rules.Thrones[Red], Piece(13, Chaturaji2027Pieces.Raja, Red)),
            ]
        );

    private GameState StateWith(params (CellId Cell, Piece Piece)[] placements) =>
        this.Later() with
        {
            Position = placements.Aggregate(Position.Empty, Placed),
        };
}

/// <summary>Kinds a theory can name: attributes take no piece kind ids.</summary>
public enum Chaturaji2027PiecesKind
{
    Raja,
    Pawn,
    Elephant,
    Horse,
}
