using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

/// <summary>
/// The Checkers pieces' execution (the user's issue #742), given here to Chaturaji 2027's Boat: Black acts; Yellow's
/// pieces are its enemies, Green's its allies.
/// </summary>
public sealed class ExecutionTest
{
    private const int BoatDie = 1;
    private const int ElephantDie = 3;
    private const int NoDie = 0;
    private const int Edition = 38;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);

    private static readonly Piece BlackRaja = new(new PieceId(1), Chaturaji2027Pieces.Raja, Black);
    private static readonly Piece YellowRaja = new(new PieceId(2), Chaturaji2027Pieces.Raja, Yellow);
    private static readonly Piece Horse = new(new PieceId(3), Chaturaji2027Pieces.Horse, Yellow);
    private static readonly Piece BlackPawn = new(new PieceId(4), Chaturaji2027Pieces.Pawn, Black);
    private static readonly Piece GreenBoat = new(new PieceId(5), Chaturaji2027Pieces.Boat, Green);

    /// <summary>Green's Raja, on the board, so that Green commands its own army.</summary>
    private static readonly Piece GreenRaja = new(new PieceId(6), Chaturaji2027Pieces.Raja, Green);

    private readonly Chaturaji2027Rules _rules = new(
        DiceProfile.WeightedSixSided,
        Chaturaji2027Rules.DefaultIdleRounds,
        PawnPromotion.OtherArmies,
        variant: Chaturaji2027Variant.Standard with
        {
            Encirclements =
            [
                new Encirclement("Boat", [Chaturaji2027Pieces.Boat], EncirclementRing.Diagonal, 2),
                new Encirclement("Elephant", [Chaturaji2027Pieces.Elephant], EncirclementRing.Orthogonal, 1),
            ],
        }
    );

    [Theory]
    [InlineData("ringed", Edition, BoatDie, "10,11,12,13")]
    [InlineData("ringed", Edition - 1, BoatDie, "")]
    [InlineData("ringed", Edition, ElephantDie, "")]
    [InlineData("ringed", Edition, NoDie, "10,11,12,13")]
    [InlineData("gap", Edition, BoatDie, "")]
    [InlineData("edge", Edition, BoatDie, "10,11")]
    [InlineData("corner", Edition, BoatDie, "")]
    [InlineData("ally", Edition, BoatDie, "10,11,12")]
    [InlineData("pawn", Edition, BoatDie, "")]
    [InlineData("executed", Edition, BoatDie, "10,11,12")]
    public void LegalActions_WhenBoatsHemInAnEnemyDiagonally_OfferEachOfThoseOfTheSeatToExecuteIt(
        string ring,
        int edition,
        int die,
        string expected
    )
    {
        // Arrange - the user's issue #742: "all of its available diagonal escape positions are blocked by either:
        // Friendly checker pieces; or The board boundary", "At least TWO friendly checker pieces must participate";
        // "The activating checker must be diagonally adjacent to the target". Yellow's Horse on d4 ringed by Black's
        // Boats on c3, e3, c5 and e5; or with e5 empty; or the Horse on d1, the Boats on c2 and e2; or the Horse on a1,
        // a Boat on b2; or Green's Boat on e5; or Black's Pawn on e5; or the Boat on e5 having executed this turn
        CellId target = ring switch
        {
            "edge" => Cell(3, 0),
            "corner" => Cell(0, 0),
            _ => Cell(3, 3),
        };
        ImmutableList<CellId> around = ring switch
        {
            "edge" => [Cell(2, 1), Cell(4, 1)],
            "corner" => [Cell(1, 1)],
            "gap" => [Cell(2, 2), Cell(4, 2), Cell(2, 4)],
            _ => [Cell(2, 2), Cell(4, 2), Cell(2, 4), Cell(4, 4)],
        };
        ImmutableList<(CellId, Piece)> pieces =
        [
            (target, Horse),
            .. around.Select((cell, index) => (cell, Boat(10 + index))),
        ];
        ImmutableList<(CellId, Piece)> placed = ring switch
        {
            "ally" => pieces.SetItem(4, (Cell(4, 4), GreenBoat)).Add((Cell(0, 7), GreenRaja)),
            "pawn" => pieces.SetItem(4, (Cell(4, 4), BlackPawn)),
            _ => pieces,
        };
        GameState state = BlackToMove(die, [.. placed]) with
        {
            Edition = edition,
            Executioners = ring == "executed" ? [new PieceId(13)] : [],
        };

        // Act
        IEnumerable<ExecuteAction> executions = this._rules.LegalActions(state).OfType<ExecuteAction>();

        // Assert
        Assert.Equal(
            expected,
            string.Join(',', executions.Select(each => state.Position.PieceAt(each.Cell)!.Id.Value).Order())
        );
    }

    [Fact]
    public void Apply_WhenABoatExecutes_TakesTheEnemyWhereItStandsMovingNothingUsingItsDieOnceThisTurn()
    {
        // Arrange - Yellow's Horse on d4 ringed by Black's Boats on c3, e3, c5 and e5; two Boat dice
        GameState state = BlackToMove(
            BoatDie,
            (Cell(3, 3), Horse),
            (Cell(2, 2), Boat(10)),
            (Cell(4, 2), Boat(11)),
            (Cell(2, 4), Boat(12)),
            (Cell(4, 4), Boat(13))
        ) with
        {
            Edition = Edition,
            Dice = [BoatDie, BoatDie],
        };

        // Act
        Transition transition = this._rules.Apply(state, new ExecuteAction(Black, Cell(2, 2), Cell(3, 3)));

        // Assert - executed, taken, gone from d4, the Boat still on c3, marked, one die left
        GameState after = transition.State;
        Assert.Equal(
            (
                (GameEvent)new PieceExecuted(Boat(10), Cell(2, 2), Horse, Cell(3, 3), Black),
                Horse,
                (Piece?)null,
                (Piece?)Boat(10),
                "10",
                $"{BoatDie}"
            ),
            (
                transition.Events[0],
                transition.Events.OfType<PieceCaptured>().Single().Piece,
                after.Position.PieceAt(Cell(3, 3)),
                after.Position.PieceAt(Cell(2, 2)),
                string.Join(',', after.Executioners.Select(id => id.Value)),
                string.Join(',', after.Dice)
            )
        );
    }

    [Theory]
    [InlineData("corner", "30,31")]
    [InlineData("edge", "30,31,32")]
    [InlineData("edge, one short", "")]
    [InlineData("boats", "")]
    public void LegalActions_WhenElephantsHemInAnEnemyOrthogonally_OfferEachOfThemToExecuteIt(
        string ring,
        string expected
    )
    {
        // Arrange - the user's issue #741, for Tafl: "all four orthogonally adjacent positions are occupied by either:
        // Friendly Tafl pieces; or The board boundary", "including at corners", given here to the Elephant. Yellow's
        // Horse on a1, Black's Elephants on a2 and b1; or the Horse on d1, the Elephants on c1, e1 and d2; or without
        // the one on d2; or the Horse on d4 ringed orthogonally by Boats, which hem in diagonally. At a turn's start
        CellId target = ring switch
        {
            "corner" => Cell(0, 0),
            "boats" => Cell(3, 3),
            _ => Cell(3, 0),
        };
        ImmutableList<CellId> around = ring switch
        {
            "corner" => [Cell(0, 1), Cell(1, 0)],
            "edge" => [Cell(2, 0), Cell(4, 0), Cell(3, 1)],
            "edge, one short" => [Cell(2, 0), Cell(4, 0)],
            _ => [Cell(2, 3), Cell(4, 3), Cell(3, 2), Cell(3, 4)],
        };
        GameState state = BlackToMove(
            NoDie,
            [
                (target, Horse),
                .. around.Select((cell, index) => (cell, ring == "boats" ? Boat(30 + index) : Elephant(30 + index))),
            ]
        ) with
        {
            Edition = Edition,
        };

        // Act
        IEnumerable<ExecuteAction> executions = this._rules.LegalActions(state).OfType<ExecuteAction>();

        // Assert
        Assert.Equal(
            expected,
            string.Join(',', executions.Select(each => state.Position.PieceAt(each.Cell)!.Id.Value).Order())
        );
    }

    [Theory]
    [InlineData("diagonal", false, "10,11,12,13")]
    [InlineData("orthogonal", false, "10,11,12,13")]
    [InlineData("mixed", false, "")]
    [InlineData("two and pawns", false, "")]
    [InlineData("two and pawns", true, "10,11")]
    [InlineData("one and pawns", true, "")]
    [InlineData("mixed", true, "")]
    public void LegalActions_WhenBoatsHemOnEitherRing_OfferItsExecutionOnlyForAWholeRing(
        string ring,
        bool isClosedByAnyFriend,
        string expected
    )
    {
        // Arrange - the user, 2026-12-23, of the Checkers pieces, bound to one colour: "allow for encirclement which
        // is orthogonal as well as diagonal", "maybe we should count other pieces if at least 2 are checker pieces",
        // given here to the Boat. Yellow's Horse on d4 ringed by Black's Boats on c3, e3, c5 and e5; or on c4, e4, d3
        // and d5; or on c3, e3, d3 and d5, two of each ring, which hems in nothing; or by Boats on c3 and e3 and
        // Black's Pawns on c5 and e5; or a Boat on c3 and Pawns on e3, c5 and e5
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Encirclements =
                [
                    new Encirclement(
                        "Boat",
                        [Chaturaji2027Pieces.Boat],
                        EncirclementRing.Either,
                        2,
                        isClosedByAnyFriend
                    ),
                ],
            }
        );
        ImmutableList<CellId> around = ring switch
        {
            "orthogonal" => [Cell(2, 3), Cell(4, 3), Cell(3, 2), Cell(3, 4)],
            "mixed" => [Cell(2, 2), Cell(4, 2), Cell(3, 2), Cell(3, 4)],
            _ => [Cell(2, 2), Cell(4, 2), Cell(2, 4), Cell(4, 4)],
        };
        int boats = ring switch
        {
            "two and pawns" => 2,
            "one and pawns" => 1,
            _ => 4,
        };
        GameState state = BlackToMove(
            BoatDie,
            [
                (Cell(3, 3), Horse),
                .. around.Select((cell, index) => (cell, index < boats ? Boat(10 + index) : Pawn(20 + index))),
            ]
        ) with
        {
            Edition = Edition,
        };

        // Act
        IEnumerable<ExecuteAction> executions = rules.LegalActions(state).OfType<ExecuteAction>();

        // Assert
        Assert.Equal(
            expected,
            string.Join(',', executions.Select(each => state.Position.PieceAt(each.Cell)!.Id.Value).Order())
        );
    }

    [Theory]
    [InlineData(false, "or holds a Boat piece of your team, 2 of them at least, is hemmed in. As its move, one of")]
    [InlineData(true, "or holds a piece of your team, 2 Boat pieces at least, is hemmed in. As its move, one of")]
    public void GuideOf_WhenTheKindHemsOnEitherRing_TellsBothRingsAndAnExampleOfEach(
        bool isClosedByAnyFriend,
        string expected
    )
    {
        // Arrange - the Boat hemming in on either ring, two at least; the ring closed by its own kind, or by any
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Encirclements =
                [
                    new Encirclement(
                        "Boat",
                        [Chaturaji2027Pieces.Boat],
                        EncirclementRing.Either,
                        2,
                        isClosedByAnyFriend
                    ),
                ],
            }
        );
        const string opening =
            "Execution: an enemy whose every diagonal neighbour, or every orthogonal one, is off the board ";

        // Act
        string told = rules.GuideOf(Chaturaji2027Pieces.Boat).SpecialPowers
            .Single(power => power.StartsWith(opening, StringComparison.Ordinal));

        // Assert
        Assert.Equal(
            (expected, true),
            (
                told[opening.Length..(opening.Length + expected.Length)],
                told.EndsWith("and so is one on a1 with your pieces on a2 and b1.", StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void LegalActions_WhenNoKindExecutes_OfferNoExecution()
    {
        // Arrange - Chaturaji 2027's own rules, no kind executing; Yellow's Horse on d4 ringed by Black's Boats
        GameState state = BlackToMove(
            BoatDie,
            (Cell(3, 3), Horse),
            (Cell(2, 2), Boat(10)),
            (Cell(4, 2), Boat(11)),
            (Cell(2, 4), Boat(12)),
            (Cell(4, 4), Boat(13))
        ) with
        {
            Edition = Edition,
        };

        // Act
        IEnumerable<GameAction> actions = new Chaturaji2027Rules().LegalActions(state);

        // Assert
        Assert.DoesNotContain(actions, action => action is ExecuteAction);
    }

    [Fact]
    public void Apply_WhenAnExecutionTakesTheEnemyTeamsLastRaja_EndsTheGame()
    {
        // Arrange - Yellow's Raja, its team's last, on d4, ringed by Black's Boats
        GameState placed = BlackToMove(
            BoatDie,
            (Cell(2, 2), Boat(10)),
            (Cell(4, 2), Boat(11)),
            (Cell(2, 4), Boat(12)),
            (Cell(4, 4), Boat(13))
        );
        GameState state = placed with
        {
            Edition = Edition,
            Position = new Position(placed.Position.Occupants.Remove(Cell(7, 7))).Place(Cell(3, 3), YellowRaja),
        };

        // Act
        Transition transition = this._rules.Apply(state, new ExecuteAction(Black, Cell(2, 2), Cell(3, 3)));

        // Assert
        Assert.NotNull(transition.State.Outcome);
    }

    [Fact]
    public void Apply_WhenTheTurnPassesAfterAnExecution_LetsEveryPieceExecuteAgain()
    {
        // Arrange - a Boat has executed this turn, one Boat die left
        GameState state = BlackToMove(BoatDie, (Cell(2, 2), Boat(10))) with
        {
            Edition = Edition,
            Executioners = [new PieceId(10)],
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Empty(transition.State.Executioners);
    }

    [Fact]
    public void Apply_WhenAnExecutionIsTheOnlyUseOfTheDieLeft_KeepsTheTurn()
    {
        // Arrange - Yellow's Horses on b1 and f1, each hemmed in by Black's Boats on a2 and c2, and e2 and g2, every
        // Boat's leap blocked by Black's Pawns on a4, c4, e4 and g4; two Boat dice
        GameState state = BlackToMove(
            BoatDie,
            (Cell(1, 0), Horse),
            (Cell(5, 0), Horse with { Id = new PieceId(7) }),
            (Cell(0, 1), Boat(10)),
            (Cell(2, 1), Boat(11)),
            (Cell(4, 1), Boat(12)),
            (Cell(6, 1), Boat(13)),
            (Cell(0, 3), Pawn(20)),
            (Cell(2, 3), Pawn(21)),
            (Cell(4, 3), Pawn(22)),
            (Cell(6, 3), Pawn(23))
        ) with
        {
            Edition = Edition,
            Dice = [BoatDie, BoatDie],
        };

        // Act
        Transition transition = this._rules.Apply(state, new ExecuteAction(Black, Cell(0, 1), Cell(1, 0)));

        // Assert - Black still decides, with a die to execute the other Horse
        Assert.Equal(
            (Black, $"{BoatDie}"),
            (transition.State.DecidingSeat!.Value, string.Join(',', transition.State.Dice))
        );
    }

    [Theory]
    [InlineData("boat", "diagonal neighbour is off the board or holds a Boat piece of your team, 2 of them at least,")]
    [InlineData("elephant", "orthogonal neighbour is off the board or holds a Elephant piece of your team,")]
    [InlineData("horse", "")]
    public void GuideOf_WhenTheKindExecutes_TellsHowItsFamilyHemsAnEnemyIn(string kind, string expected)
    {
        // Arrange - the Boat hems in diagonally, two at least; the Elephant orthogonally; the Horse not at all
        const string opening = "Execution: an enemy whose every ";
        const string closing = " is hemmed in.";

        // Act
        string told = this._rules.GuideOf(new PieceKindId(kind)).SpecialPowers
            .Where(power => power.StartsWith(opening, StringComparison.Ordinal))
            .Select(power => power[opening.Length..power.IndexOf(closing, StringComparison.Ordinal)])
            .FirstOrDefault("");

        // Assert
        Assert.Equal(expected, told);
    }

    private static Piece Boat(int id) => new(new PieceId(id), Chaturaji2027Pieces.Boat, Black);

    private static Piece Pawn(int id) => BlackPawn with { Id = new PieceId(id) };

    private static Piece Elephant(int id) => new(new PieceId(id), Chaturaji2027Pieces.Elephant, Black);

    private static CellId Cell(int column, int row) => Grid.CellAt(column, row);

    /// <summary>Black to act, the die rolled (none if 0), its Raja on h1, Yellow's on h8, the pieces placed.</summary>
    private static GameState BlackToMove(int die, params (CellId Cell, Piece Piece)[] placements) =>
        new Chaturaji2027Rules().CreateInitialState() with
        {
            TurnNumber = 2,
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = die == NoDie ? [] : [die],
            Position = placements.Aggregate(
                Position.Empty.Place(Cell(7, 0), BlackRaja).Place(Cell(7, 7), YellowRaja),
                (position, placed) => position.Place(placed.Cell, placed.Piece)
            ),
        };
}
