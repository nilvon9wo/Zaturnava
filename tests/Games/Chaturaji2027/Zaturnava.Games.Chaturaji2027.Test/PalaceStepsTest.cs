using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

/// <summary>
/// Steps along palace lines, given here to Chaturaji 2027's Boat (its own move a leap two squares diagonally), and in
/// one test forward only. Black's palace is a1 to c3. What a piece gains is told apart from its own moves by the rules
/// without steppers.
/// </summary>
public sealed class PalaceStepsTest
{
    private const int BoatDie = 1;
    private const int RajaDie = 5;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);

    private static readonly Piece BlackBoat = new(new PieceId(1), Chaturaji2027Pieces.Boat, Black);
    private static readonly Piece BlackRaja = new(new PieceId(2), Chaturaji2027Pieces.Raja, Black);
    private static readonly Piece YellowPawn = new(new PieceId(3), Chaturaji2027Pieces.Pawn, Yellow);

    private static readonly ImmutableList<CellId> BlackPalace =
    [
        .. Enumerable.Range(0, 3).SelectMany(row => Enumerable.Range(0, 3).Select(column => Cell(column, row))),
    ];

    private static readonly Chaturaji2027Rules Plain = RulesWith([], []);

    private readonly Chaturaji2027Rules _rules = RulesWith([Chaturaji2027Pieces.Boat], []);

    [Fact]
    public void AttacksOf_WhenTheThroneIsInTheMiddleAndTheStepperInACorner_ReachesTheThroneDiagonally()
    {
        // Arrange - the throne b2, the Boat on a1
        GameState state = BlackToMove(Cell(1, 1), (Cell(0, 0), BlackBoat));

        // Act
        string gained = Gained(this._rules, state);

        // Assert
        Assert.Equal("b2", gained);
    }

    [Fact]
    public void AttacksOf_WhenTheThroneIsInACorner_StepsAlongEachLineThroughTheCellToTheCellsItPasses()
    {
        // Arrange - the throne a1, the Boat on b2: on the lines from c2 and from b3, a knight's move off the throne,
        // each passing b2 and then b1 or a2; on those from c3 and b2 itself, straight to a1
        GameState state = BlackToMove(Cell(0, 0), (Cell(1, 1), BlackBoat));

        // Act
        string gained = Gained(this._rules, state);

        // Assert
        Assert.Equal("a1,a2,b1,b3,c2,c3", gained);
    }

    [Fact]
    public void AttacksOf_WhenTheStepperGoesForwardOnly_StepsOnlyTowardItsFront()
    {
        // Arrange - the throne b2, the Boat on it
        Chaturaji2027Rules forward = RulesWith([Chaturaji2027Pieces.Boat], [Chaturaji2027Pieces.Boat]);
        GameState state = BlackToMove(Cell(1, 1), (Cell(1, 1), BlackBoat));

        // Act
        string gained = Gained(forward, state);

        // Assert
        Assert.Equal("a3,b3,c3", gained);
    }

    public static TheoryData<string, GameState> NoSteps =>
        new()
        {
            { "outside the palace", BlackToMove(Cell(1, 1), (Cell(4, 4), BlackBoat)) },
            { "no throne set", BlackToMove(null, (Cell(0, 0), BlackBoat)) },
            { "no thrones at all", BlackToMove(Cell(1, 1), (Cell(0, 0), BlackBoat)) with { Thrones = null } },
            { "no palaces", BlackToMove(Cell(1, 1), (Cell(0, 0), BlackBoat)) with { Palaces = null } },
            { "not a stepper", BlackToMove(Cell(1, 1), (Cell(0, 0), BlackRaja)) },
        };

    [Theory]
    [MemberData(nameof(NoSteps), DisableDiscoveryEnumeration = true)]
    public void AttacksOf_WhenThePieceMayNotStepAlongAPalaceLine_GainsNothing(string why, GameState state)
    {
        // Arrange - as given

        // Act
        string gained = Gained(this._rules, state);

        // Assert
        Assert.Equal(string.Empty, gained);
        Assert.NotEmpty(why);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegalActions_WhenTheStepperMayStepToTheThrone_OffersTheStepAndTakesAnEnemyThere(bool isTaking)
    {
        // Arrange - the throne b2, the Boat on a1, a Yellow Pawn on b2 if taking
        GameState start = BlackToMove(Cell(1, 1), (Cell(0, 0), BlackBoat));
        GameState state = isTaking ? start with { Position = start.Position.Place(Cell(1, 1), YellowPawn) } : start;

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Contains(new MoveAction(Black, Cell(0, 0), Cell(1, 1)), actions);
    }

    [Fact]
    public void LegalActions_WhenItsOwnPieceStandsOnTheNextCell_OffersNoStepThere()
    {
        // Arrange - the throne b2, the Boat on a1, Black's Raja on b2
        GameState state = BlackToMove(Cell(1, 1), (Cell(0, 0), BlackBoat), (Cell(1, 1), BlackRaja));

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.DoesNotContain(new MoveAction(Black, Cell(0, 0), Cell(1, 1)), actions);
    }

    [Theory]
    [InlineData(0, 1, "20,24,50,56,60", 50)]
    [InlineData(1, 0, "20,24,48,56,60", 48)]
    public void DiagramAt_WhenAStepperStandsInItsPalace_DrawsThatPalaceAboutItAsItsArmyFacesIt(
        int forwardColumns,
        int forwardRows,
        string moves,
        int throne
    )
    {
        // Arrange - the throne b2, the Boat on a1, facing up or right: from the centre of the diagram, 40, the throne
        // is ahead and to the right, 50, or ahead and to the left, 48; the Boat leaps two squares diagonally
        GameState state = Facing(
            BlackToMove(Cell(1, 1), (Cell(0, 0), BlackBoat)),
            new Direction(forwardColumns, forwardRows)
        );

        // Act
        MoveDiagram? diagram = this._rules.DiagramAt(state, Cell(0, 0));

        // Assert
        Assert.Equal(
            (moves, moves, (int?)throne, 9, "20,24,56,60"),
            (
                string.Join(",", diagram!.Moves),
                string.Join(",", diagram.Captures),
                diagram.Throne,
                diagram.Palace.Count,
                string.Join(",", diagram.Elsewhere!.Moves)
            )
        );
    }

    [Fact]
    public void DiagramAt_WhenAForwardOnlyStepperStandsOnItsThrone_DrawsItsStepsTowardItsFrontOnly()
    {
        // Arrange - the throne b2, the Boat on it, facing up
        Chaturaji2027Rules forward = RulesWith([Chaturaji2027Pieces.Boat], [Chaturaji2027Pieces.Boat]);
        GameState state = Facing(BlackToMove(Cell(1, 1), (Cell(1, 1), BlackBoat)), new Direction(0, 1));

        // Act
        MoveDiagram? diagram = forward.DiagramAt(state, Cell(1, 1));

        // Assert
        Assert.Equal("20,24,48,49,50,56,60", string.Join(",", diagram!.Moves));
    }

    public static TheoryData<string, GameState, CellId> NotDrawn =>
        new()
        {
            { "an empty cell", BlackToMove(Cell(1, 1), (Cell(0, 0), BlackBoat)), Cell(2, 2) },
            { "not a stepper", BlackToMove(Cell(1, 1), (Cell(0, 0), BlackRaja)), Cell(0, 0) },
            { "outside the palace", BlackToMove(Cell(1, 1), (Cell(4, 4), BlackBoat)), Cell(4, 4) },
            { "no throne set", BlackToMove(null, (Cell(0, 0), BlackBoat)), Cell(0, 0) },
            {
                "no thrones at all",
                BlackToMove(Cell(1, 1), (Cell(0, 0), BlackBoat)) with { Thrones = null },
                Cell(0, 0)
            },
            {
                "no palaces",
                BlackToMove(Cell(1, 1), (Cell(0, 0), BlackBoat)) with { Palaces = null },
                Cell(0, 0)
            },
        };

    [Theory]
    [MemberData(nameof(NotDrawn), DisableDiscoveryEnumeration = true)]
    public void DiagramAt_WhenNoStepperStandsInAPalaceWithAThrone_DrawsNothing(
        string why,
        GameState state,
        CellId cell
    )
    {
        // Arrange - as given

        // Act
        MoveDiagram? diagram = this._rules.DiagramAt(state, cell);

        // Assert
        Assert.Null(diagram);
        Assert.NotEmpty(why);
    }

    [Theory]
    [InlineData(1, 0, false, "a1,b2,c1")]
    [InlineData(0, 0, false, "a2,b1,b2")]
    [InlineData(1, 0, true, "a1,a2,b2,c1,c2")]
    [InlineData(4, 4, false, "d4,d5,d6,e4,e6,f4,f5,f6")]
    public void LegalActions_WhenItsDiagonalStepsKeepToThePalacesLines_StepsDiagonallyOnlyAlongThem(
        int column,
        int row,
        bool isLifted,
        string expected
    )
    {
        // Arrange - the throne b2, the Raja's diagonal steps kept to the palace's lines (the user's report of
        // 2026-12-02, of the Xiangqi Advisor): from b1, no line runs diagonally; from a1, one runs to b2; its area
        // restriction bought off, or outside the palace, it steps every way
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { PalaceLineDiagonals = [Chaturaji2027Pieces.Raja] }
        );
        GameState placed = BlackToMove(Cell(1, 1), (Cell(column, row), BlackRaja)) with { Dice = [RajaDie] };
        GameState state = isLifted
            ? placed with { Lifts = [new Lift(BlackRaja.Id, BlackRaja.Kind, LiftKind.Area)] }
            : placed;

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);

        // Assert
        Assert.Equal(
            expected,
            string.Join(
                ',',
                actions.OfType<MoveAction>()
                    .Select(move => Grid.NameOf(move.To))
                    .Order(StringComparer.Ordinal)
            )
        );
    }

    [Fact]
    public void LegalActions_WhenThereAreNoPalaces_StepsDiagonallyAsItsKindDoes()
    {
        // Arrange - the Raja on b1, its diagonal steps kept to the palace's lines, but no palace
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { PalaceLineDiagonals = [Chaturaji2027Pieces.Raja] }
        );
        GameState state = BlackToMove(Cell(1, 1), (Cell(1, 0), BlackRaja)) with { Dice = [RajaDie], Palaces = null };

        // Act
        ImmutableList<GameAction> actions = rules.LegalActions(state);

        // Assert
        Assert.Contains(new MoveAction(Black, Cell(1, 0), Cell(0, 1)), actions);
    }

    [Fact]
    public void DiagramAt_WhenAPieceKeepingToTheLinesStandsBesideTheThrone_DrawsNoDiagonalStep()
    {
        // Arrange - the throne b2, the Raja on b1, facing up: from the diagram's centre, 40, it steps to 39, 41 and
        // 49, the throne, but not diagonally, to 48 or 50
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { PalaceLineDiagonals = [Chaturaji2027Pieces.Raja] }
        );
        GameState state = Facing(BlackToMove(Cell(1, 1), (Cell(1, 0), BlackRaja)), new Direction(0, 1));

        // Act
        MoveDiagram? diagram = rules.DiagramAt(state, Cell(1, 0));

        // Assert
        Assert.Equal(
            ("31,39,41,49", true, true),
            (string.Join(",", diagram!.Moves), diagram.IsPalaceLined, diagram.IsDiagonalOnLines)
        );
    }

    [Fact]
    public void GuideOf_WhenAKindsDiagonalStepsKeepToThePalacesLines_DrawsItOnTheThroneAndBesideIt()
    {
        // Arrange - the Raja on the throne, 40, steps every way; beside it, the throne ahead on 49, not diagonally
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { PalaceLineDiagonals = [Chaturaji2027Pieces.Raja] }
        );

        // Act
        MoveDiagram diagram = rules.GuideOf(Chaturaji2027Pieces.Raja).Diagram;

        // Assert
        NamedDiagram beside = Assert.Single(diagram.Alternates, alternate => alternate.Name == "Beside the throne");
        Assert.Equal(
            ("30,31,32,39,41,48,49,50", 9, "31,39,41,49"),
            (string.Join(",", diagram.Moves), diagram.Palace.Count, string.Join(",", beside.Diagram.Moves))
        );
    }

    /// <summary><paramref name="state"/>, Black's army facing <paramref name="forward"/>.</summary>
    private static GameState Facing(GameState state, Direction forward) =>
        state with { Seats = state.Seats.SetItem(Black.Value, state.Seats[Black.Value] with { Forward = forward }) };

    /// <summary>
    /// The cells Black's pieces attack under <paramref name="rules"/>, but not without steppers, by name.
    /// </summary>
    private static string Gained(Chaturaji2027Rules rules, GameState state)
    {
        ImmutableHashSet<CellId> plain = [.. Plain.AttacksOf(state, Black).Select(attack => attack.Target)];
        return string.Join(
            ',',
            rules.AttacksOf(state, Black)
                .Select(attack => attack.Target)
                .Where(target => !plain.Contains(target))
                .Distinct()
                .Select(Grid.NameOf)
                .Order(StringComparer.Ordinal)
        );
    }

    private static CellId Cell(int column, int row) => Grid.CellAt(column, row);

    private static Chaturaji2027Rules RulesWith(
        ImmutableHashSet<PieceKindId> steppers,
        ImmutableHashSet<PieceKindId> forwardOnly
    ) =>
        new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                PalaceSteppers = steppers,
                ForwardPalaceSteppers = forwardOnly,
            }
        );

    /// <summary>
    /// Black to move a Boat, its palace a1 to c3 and its throne <paramref name="throne"/>, if set, with the pieces
    /// placed.
    /// </summary>
    private static GameState BlackToMove(CellId? throne, params (CellId Cell, Piece Piece)[] placements) =>
        new Chaturaji2027Rules().CreateInitialState() with
        {
            TurnNumber = 2,
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = [BoatDie],
            Palaces = ImmutableDictionary<SeatId, ImmutableList<CellId>>.Empty.Add(Black, BlackPalace),
            Thrones = throne is { } set ? Plain.Thrones.SetItem(Black, set) : Plain.Thrones.Remove(Black),
            Position = placements.Aggregate(
                Position.Empty,
                (position, placed) => position.Place(placed.Cell, placed.Piece)
            ),
        };
}
