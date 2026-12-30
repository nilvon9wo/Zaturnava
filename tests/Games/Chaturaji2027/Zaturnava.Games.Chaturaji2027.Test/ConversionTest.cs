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
/// Converting, as the Evangelist does, given here to Chaturaji 2027's Raja: Black moves its Raja from d1 to d2; Yellow
/// and Red are its enemies, Green its ally.
/// </summary>
public sealed class ConversionTest
{
    private const int RajaDie = 5;
    private const int ElephantDie = 3;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SeatId Red = new(3);
    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);
    private static readonly CellId From = Cell(3, 0);
    private static readonly CellId To = Cell(3, 1);

    private readonly Chaturaji2027Rules _rules = new(
        DiceProfile.WeightedSixSided,
        Chaturaji2027Rules.DefaultIdleRounds,
        PawnPromotion.OtherArmies,
        variant: Chaturaji2027Variant.Standard with { Converters = [Chaturaji2027Pieces.Raja] }
    );

    [Fact]
    public void Apply_WhenTheConverterBracketsLinesOfOneEnemysPieces_MakesThemItsPlayersAndTakesNone()
    {
        // Arrange - Yellow's Horses on d3 and d4, Black's Pawn on d5; Yellow's Horse on e3, Black's Pawn on f4;
        // Black's Pawn on c2, right next to it
        GameState state = BlackToMove(
            (Cell(3, 2), Horse(10, Yellow)),
            (Cell(3, 3), Horse(11, Yellow)),
            (Cell(3, 4), Pawn(12, Black)),
            (Cell(4, 2), Horse(13, Yellow)),
            (Cell(5, 3), Pawn(14, Black)),
            (Cell(2, 1), Pawn(15, Black))
        ) with
        {
            TurnsSinceCapture = 5,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, From, To));

        // Assert
        Assert.Equal(
            ("10,11,13", "10,11,13", 0, 0),
            (
                string.Join(
                    ',',
                    transition.Events.OfType<PieceConverted>().Select(converted => converted.Piece.Id.Value).Order()
                ),
                string.Join(
                    ',',
                    transition.State.Position.Occupants.Values
                        .Where(piece => piece.Kind == Chaturaji2027Pieces.Horse && piece.Owner == Black)
                        .Select(piece => piece.Id.Value)
                        .Order()
                ),
                transition.Events.OfType<PieceCaptured>().Count(),
                transition.State.TurnsSinceCapture
            )
        );
    }

    [Fact]
    public void Apply_WhenNoLineEndsInOneOfItsPlayersPiecesUnbroken_ConvertsNothing()
    {
        // Arrange - west: Yellow's Horses on c2, b2 and a2, to the edge; north: Green's Pawn, an ally's, on d3, with
        // Black's on d4; east: Yellow's Horse on e2 and Raja on f2, with Black's Pawn on g2; north-west: Yellow's
        // Horse on c3 and Red's on b4, with Black's Pawn on a5; north-east: Yellow's Horse on e3, with f4 empty
        GameState state = BlackToMove(
            (Cell(2, 1), Horse(10, Yellow)),
            (Cell(1, 1), Horse(11, Yellow)),
            (Cell(0, 1), Horse(12, Yellow)),
            (Cell(3, 2), Pawn(13, Green)),
            (Cell(3, 3), Pawn(14, Black)),
            (Cell(4, 1), Horse(15, Yellow)),
            (Cell(5, 1), new Piece(new PieceId(16), Chaturaji2027Pieces.Raja, Yellow)),
            (Cell(6, 1), Pawn(17, Black)),
            (Cell(2, 2), Horse(18, Yellow)),
            (Cell(1, 3), Horse(19, Red)),
            (Cell(0, 4), Pawn(20, Black)),
            (Cell(4, 2), Horse(21, Yellow))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, From, To));

        // Assert
        Assert.Empty(transition.Events.OfType<PieceConverted>());
    }

    [Fact]
    public void Apply_WhenAnyPieceOfItsTeamClosesTheLineOnAConverterStanding_ConvertsItToTheConvertersPlayer()
    {
        // Arrange - Black's Raja, the converter, stands on d1; Yellow's Horses on d2 and d3; Black's Elephant slides
        // from h4 to d4, closing the line (the user, 2026-12-04: "any piece arrives at the opposite flank")
        GameState state = BlackToMove(
            ElephantDie,
            (Cell(3, 1), Horse(10, Yellow)),
            (Cell(3, 2), Horse(11, Yellow)),
            (Cell(7, 3), Elephant(12, Black))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(7, 3), Cell(3, 3)));

        // Assert
        Assert.Equal(
            (Black, Black, "10,11"),
            (
                transition.State.Position.PieceAt(Cell(3, 1))!.Owner,
                transition.State.Position.PieceAt(Cell(3, 2))!.Owner,
                string.Join(',', transition.Events.OfType<PieceConverted>().Select(each => each.Piece.Id.Value).Order())
            )
        );
    }

    [Fact]
    public void Apply_WhenAnAllysPieceClosesTheLineOnAConverterStanding_ConvertsNothing()
    {
        // Arrange - Black's Raja, the converter, on d1; Yellow's Horse on d2; Green's Elephant, Black's ally, slides
        // from h3 to d3 (the user, 2026-12-04: an ally's piece closing it "would be inconsistent with how the
        // Evangelist worked when it moved before")
        GameState state = BlackToMove(
            ElephantDie,
            (Cell(3, 1), Horse(10, Yellow)),
            (Cell(7, 2), Elephant(12, Green))
        ) with
        {
            DecidingSeat = Green,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Green, Cell(7, 2), Cell(3, 2)));

        // Assert
        Assert.Empty(transition.Events.OfType<PieceConverted>());
    }

    [Fact]
    public void Apply_WhenAPieceWouldBeBothTakenInCustodyAndConverted_ConvertsIt()
    {
        // Arrange - Black's Raja, the converter, on d1; Yellow's Horse on d2; Black's Elephant, a custodian here,
        // slides from h3 to d3 (the user, 2026-12-04: "conversion takes priority over custody")
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Converters = [Chaturaji2027Pieces.Raja],
                Custodians = [Chaturaji2027Pieces.Elephant],
            }
        );
        GameState state = BlackToMove(ElephantDie, (Cell(3, 1), Horse(10, Yellow)), (Cell(7, 2), Elephant(12, Black)));

        // Act
        Transition transition = rules.Apply(state, new MoveAction(Black, Cell(7, 2), Cell(3, 2)));

        // Assert
        Assert.Equal(
            (Black, 1, 0),
            (
                transition.State.Position.PieceAt(Cell(3, 1))!.Owner,
                transition.Events.OfType<PieceConverted>().Count(),
                transition.Events.OfType<PieceCaptured>().Count()
            )
        );
    }

    [Fact]
    public void EffectsAt_WhenAMoveOfThePieceWouldCloseALineOnAConverter_HintsAtThePiecesItWouldConvert()
    {
        // Arrange - Black's Raja, the converter, on d1; Yellow's Horses on d2 and d3; Black's Elephant on h4, which
        // could slide to d4, closing the line, or to g4, closing nothing (the user, 2026-12-11: "converted (faint
        // blinking conversion colour?)")
        GameState state = BlackToMove(
            ElephantDie,
            (Cell(3, 1), Horse(10, Yellow)),
            (Cell(3, 2), Horse(11, Yellow)),
            (Cell(7, 3), Elephant(12, Black))
        );

        // Act
        MoveEffects effects = this._rules.EffectsAt(state, Cell(7, 3), [Cell(3, 3), Cell(6, 3)]);

        // Assert
        Assert.Equal(("", Cells(Cell(3, 1), Cell(3, 2))), (Cells([.. effects.Taken]), Cells([.. effects.Converted])));
    }

    [Fact]
    public void EffectsAt_WhenAMoveOfThePieceWouldHoldAPieceInCustody_HintsAtThePieceItWouldTake()
    {
        // Arrange - Black's Raja on d1; Yellow's Horse on d2; Black's Elephant, a custodian, on h3, which could slide
        // to d3, holding the Horse between it and the Raja (the user, 2026-12-11: "which pieces could be captured by
        // vikings and checkers (faint blinking handcuffs?)")
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { Custodians = [Chaturaji2027Pieces.Elephant] }
        );
        GameState state = BlackToMove(ElephantDie, (Cell(3, 1), Horse(10, Yellow)), (Cell(7, 2), Elephant(12, Black)));

        // Act
        MoveEffects effects = rules.EffectsAt(state, Cell(7, 2), [Cell(3, 2)]);

        // Assert
        Assert.Equal((Cells(Cell(3, 1)), ""), (Cells([.. effects.Taken]), Cells([.. effects.Converted])));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EffectsAt_WhenNoPieceOnTheBoardTakesOrConvertsFromAfarOrTheCellIsEmpty_AreNone(bool isConverting)
    {
        // Arrange - the Rajas alone, converters or not; a converter's rules asked of an empty cell, d4
        Chaturaji2027Rules rules = isConverting ? this._rules : new Chaturaji2027Rules();
        GameState state = BlackToMove();
        CellId cell = isConverting ? Cell(3, 3) : From;

        // Act
        MoveEffects effects = rules.EffectsAt(state, cell, [To]);

        // Assert
        Assert.Same(MoveEffects.None, effects);
    }

    [Fact]
    public void TakenAt_WhenAMoveOfThePieceWouldHoldAPieceInCustody_IsThePieceItWouldTake()
    {
        // Arrange - the same board: Black's Elephant, a custodian, on h3, could slide to d3, holding Yellow's Horse on
        // d2 between it and Black's Raja (2026-12-30: counted for the bots without the moves by special powers)
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { Custodians = [Chaturaji2027Pieces.Elephant] }
        );
        GameState state = BlackToMove(ElephantDie, (Cell(3, 1), Horse(10, Yellow)), (Cell(7, 2), Elephant(12, Black)));

        // Act
        ImmutableList<CellId> taken = rules.TakenAt(state, Cell(7, 2), Cell(3, 2));

        // Assert - as the hints have it
        Assert.Equal(
            (Cells(Cell(3, 1)), Cells([.. rules.EffectsAt(state, Cell(7, 2), [Cell(3, 2)]).Taken])),
            (Cells([.. taken]), Cells([.. taken]))
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TakenAt_WhenNoPieceOnTheBoardTakesOrConvertsFromAfarOrTheCellIsEmpty_IsNothing(bool isConverting)
    {
        // Arrange - the Rajas alone, converters or not; a converter's rules asked of an empty cell, d4
        Chaturaji2027Rules rules = isConverting ? this._rules : new Chaturaji2027Rules();
        GameState state = BlackToMove();
        CellId cell = isConverting ? Cell(3, 3) : From;

        // Act
        ImmutableList<CellId> taken = rules.TakenAt(state, cell, To);

        // Assert
        Assert.Empty(taken);
    }

    [Fact]
    public void GuideOf_WhenTheKindConverts_TellsSo()
    {
        // Arrange - nothing beyond the rules

        // Act
        PieceGuide guide = this._rules.GuideOf(Chaturaji2027Pieces.Raja);

        // Assert
        Assert.Contains(guide.SpecialPowers, power => power.StartsWith("Converts", StringComparison.Ordinal));
    }

    private static CellId Cell(int column, int row) => Grid.CellAt(column, row);

    private static string Cells(params CellId[] cells) => string.Join(',', cells.Select(cell => cell.Value));

    private static Piece Horse(int id, SeatId owner) => new(new PieceId(id), Chaturaji2027Pieces.Horse, owner);

    private static Piece Pawn(int id, SeatId owner) => new(new PieceId(id), Chaturaji2027Pieces.Pawn, owner);

    private static Piece Elephant(int id, SeatId owner) => new(new PieceId(id), Chaturaji2027Pieces.Elephant, owner);

    /// <summary>
    /// Black to move a Raja, its Raja on d1 and the other Rajas far off (Yellow's on h8, Green's on h1, Red's on a8),
    /// with the pieces placed.
    /// </summary>
    private static GameState BlackToMove(params (CellId Cell, Piece Piece)[] placements) =>
        BlackToMove(RajaDie, placements);

    /// <summary>
    /// As <see cref="BlackToMove(ValueTuple{CellId, Piece}[])"/>, Black having rolled <paramref name="die"/>.
    /// </summary>
    private static GameState BlackToMove(int die, params (CellId Cell, Piece Piece)[] placements) =>
        new Chaturaji2027Rules().CreateInitialState() with
        {
            TurnNumber = 2,
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = [die],
            Position = placements.Aggregate(
                Position.Empty
                    .Place(From, new Piece(new PieceId(1), Chaturaji2027Pieces.Raja, Black))
                    .Place(Cell(7, 7), new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, Yellow))
                    .Place(Cell(7, 0), new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Green))
                    .Place(Cell(0, 7), new Piece(new PieceId(4), Chaturaji2027Pieces.Raja, Red)),
                (position, placed) => position.Place(placed.Cell, placed.Piece)
            ),
        };
}
