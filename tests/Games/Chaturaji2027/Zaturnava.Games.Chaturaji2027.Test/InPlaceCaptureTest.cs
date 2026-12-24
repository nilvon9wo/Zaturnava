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
/// The Checkers pieces' capture in place (the user's issue #742), given here to Chaturaji 2027's Boat: Black acts;
/// Yellow's pieces are its enemies, Green's its allies.
/// </summary>
public sealed class InPlaceCaptureTest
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
    [InlineData("ringed", Edition, ElephantDie, "")]
    [InlineData("ringed", Edition, NoDie, "10,11,12,13")]
    [InlineData("gap", Edition, BoatDie, "")]
    [InlineData("edge", Edition, BoatDie, "10,11")]
    [InlineData("corner", Edition, BoatDie, "")]
    [InlineData("ally", Edition, BoatDie, "10,11,12")]
    [InlineData("pawn", Edition, BoatDie, "")]
    [InlineData("captured", Edition, BoatDie, "10,11,12")]
    public void LegalActions_WhenBoatsHemInAnEnemyDiagonally_OfferEachOfThoseOfTheSeatToCaptureItInPlace(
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
        // a Boat on b2; or Green's Boat on e5; or Black's Pawn on e5; or the Boat on e5 having captured so this turn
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
            InPlaceCaptors = ring == "captured" ? [new PieceId(13)] : [],
        };

        // Act
        IEnumerable<CaptureAction> captures = this._rules.LegalActions(state).OfType<CaptureAction>();

        // Assert
        Assert.Equal(
            expected,
            string.Join(',', captures.Select(each => state.Position.PieceAt(each.Cell)!.Id.Value).Order())
        );
    }

    [Fact]
    public void Apply_WhenABoatCapturesInPlace_TakesTheEnemyWhereItStandsMovingNothingUsingItsDieOnceThisTurn()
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
        Transition transition = this._rules.Apply(state, new CaptureAction(Black, Cell(2, 2), Cell(3, 3)));

        // Assert - captured in place, taken, gone from d4, the Boat still on c3, marked, one die left
        GameState after = transition.State;
        Assert.Equal(
            (
                (GameEvent)new PieceCapturedInPlace(Boat(10), Cell(2, 2), Horse, Cell(3, 3), Black),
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
                string.Join(',', after.InPlaceCaptors.Select(id => id.Value)),
                string.Join(',', after.Dice)
            )
        );
    }

    [Theory]
    [InlineData("corner", "30,31")]
    [InlineData("edge", "30,31,32")]
    [InlineData("edge, one short", "")]
    [InlineData("boats", "")]
    public void LegalActions_WhenElephantsHemInAnEnemyOrthogonally_OfferEachOfThemToCaptureItInPlace(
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
        IEnumerable<CaptureAction> captures = this._rules.LegalActions(state).OfType<CaptureAction>();

        // Assert
        Assert.Equal(
            expected,
            string.Join(',', captures.Select(each => state.Position.PieceAt(each.Cell)!.Id.Value).Order())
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
    public void LegalActions_WhenBoatsHemOnEitherRing_OfferItsCaptureInPlaceOnlyForAWholeRing(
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
        IEnumerable<CaptureAction> captures = rules.LegalActions(state).OfType<CaptureAction>();

        // Assert
        Assert.Equal(
            expected,
            string.Join(',', captures.Select(each => state.Position.PieceAt(each.Cell)!.Id.Value).Order())
        );
    }

    [Theory]
    [InlineData("a Horse", "10,11")]
    [InlineData("a Raja beside empty squares", "")]
    [InlineData("a Raja, every square beside it held", "10,11")]
    public void LegalActions_WhenARingIsClosed_OfferTheCaptureOnlyOfAnEnemyWithNoStepOut(
        string enemy,
        string expected
    )
    {
        // Arrange - the user's report 6387f69a, 2026-12-25: a Rook on the edge, its two diagonals inside the board held
        // by Checkers pieces, "was not hemmed in"; and the user's answer: "the checker pieces shouldn't be able to
        // somehow trap everyone". Given here to the Boat. Yellow's piece on d1, Black's Boats on c2 and e2; the Horse,
        // a leaper, never moves next to itself; the Raja may step to c1, e1 or d2, unless Black's Pawns hold them
        Chaturaji2027Rules rules = this._rules;
        Piece target = enemy == "a Horse" ? Horse : YellowRaja with { Id = new PieceId(8) };
        ImmutableList<(CellId, Piece)> held = enemy == "a Raja, every square beside it held"
            ? [(Cell(2, 0), Pawn(20)), (Cell(4, 0), Pawn(21)), (Cell(3, 1), Pawn(22))]
            : [];
        GameState state = BlackToMove(
            BoatDie,
            [(Cell(3, 0), target), (Cell(2, 1), Boat(10)), (Cell(4, 1), Boat(11)), .. held]
        ) with
        {
            Edition = Edition,
        };

        // Act
        IEnumerable<CaptureAction> captures = rules.LegalActions(state).OfType<CaptureAction>();

        // Assert
        Assert.Equal(
            (enemy, expected),
            (enemy, string.Join(',', captures.Select(each => state.Position.PieceAt(each.Cell)!.Id.Value).Order()))
        );
    }

    [Fact]
    public void GuideOf_WhenTheKindCapturesInPlace_TellsAnEnemyThatCouldStepOutIsNotCaptured()
    {
        // Arrange - the Boat hemming in diagonally, two at least

        // Act
        string told = this._rules.GuideOf(Chaturaji2027Pieces.Boat).SpecialPowers
            .Single(power => power.StartsWith("Capture in place: ", StringComparison.Ordinal));

        // Assert
        Assert.EndsWith(
            "Each piece captures so once a turn at most. Not an enemy that could move to an empty square next to it. "
            + "A piece in a corner is never surrounded.",
            told,
            StringComparison.Ordinal
        );
    }

    [Theory]
    [InlineData(false, "a Boat piece of your team, at least 2 of them. One of those Boat pieces")]
    [InlineData(true, "a piece of your team, at least 2 of them Boat pieces. One of those Boat pieces")]
    public void GuideOf_WhenTheKindHemsOnEitherRing_TellsBothRingsWithNoExample(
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
        const string opening = "Capture in place: takes a surrounded enemy without moving. Surrounded: every diagonal "
            + "neighbour, or every orthogonal one, is the board's edge or ";

        // Act
        string told = rules.GuideOf(Chaturaji2027Pieces.Boat).SpecialPowers
            .Single(power => power.StartsWith(opening, StringComparison.Ordinal));

        // Assert
        Assert.Equal(
            (expected, true),
            (
                told[opening.Length..(opening.Length + expected.Length)],
                told.EndsWith(
                    "Each piece captures so once a turn at most. Not an enemy that could move to an empty square next "
                    + "to it.",
                    StringComparison.Ordinal
                )
            )
        );
    }

    [Fact]
    public void LegalActions_WhenNoKindCapturesInPlace_OfferNoCaptureInPlace()
    {
        // Arrange - Chaturaji 2027's own rules, no kind capturing in place; Yellow's Horse on d4 ringed by Black's
        // Boats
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
        Assert.DoesNotContain(actions, action => action is CaptureAction);
    }

    [Fact]
    public void Apply_WhenACaptureInPlaceTakesTheEnemyTeamsLastRaja_EndsTheGame()
    {
        // Arrange - Yellow's Raja, its team's last, on d4, ringed by Black's Boats, Black's Pawns on d3, d5, c4 and e4
        // holding every step out
        GameState placed = BlackToMove(
            BoatDie,
            (Cell(2, 2), Boat(10)),
            (Cell(4, 2), Boat(11)),
            (Cell(2, 4), Boat(12)),
            (Cell(4, 4), Boat(13)),
            (Cell(3, 2), Pawn(20)),
            (Cell(3, 4), Pawn(21)),
            (Cell(2, 3), Pawn(22)),
            (Cell(4, 3), Pawn(23))
        );
        GameState state = placed with
        {
            Edition = Edition,
            Position = new Position(placed.Position.Occupants.Remove(Cell(7, 7))).Place(Cell(3, 3), YellowRaja),
        };

        // Act
        Transition transition = this._rules.Apply(state, new CaptureAction(Black, Cell(2, 2), Cell(3, 3)));

        // Assert
        Assert.NotNull(transition.State.Outcome);
    }

    [Fact]
    public void Apply_WhenTheTurnPassesAfterACaptureInPlace_LetsEveryPieceCaptureSoAgain()
    {
        // Arrange - a Boat has captured in place this turn, one Boat die left
        GameState state = BlackToMove(BoatDie, (Cell(2, 2), Boat(10))) with
        {
            Edition = Edition,
            InPlaceCaptors = [new PieceId(10)],
        };

        // Act
        Transition transition = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Empty(transition.State.InPlaceCaptors);
    }

    [Fact]
    public void Apply_WhenACaptureInPlaceIsTheOnlyUseOfTheDieLeft_KeepsTheTurn()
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
        Transition transition = this._rules.Apply(state, new CaptureAction(Black, Cell(0, 1), Cell(1, 0)));

        // Assert - Black still decides, with a die to capture the other Horse
        Assert.Equal(
            (Black, $"{BoatDie}"),
            (transition.State.DecidingSeat!.Value, string.Join(',', transition.State.Dice))
        );
    }

    [Theory]
    [InlineData("boat", "diagonal neighbour is the board's edge or a Boat piece of your team, at least 2 of them.")]
    [InlineData("elephant", "orthogonal neighbour is the board's edge or an Elephant piece of your team.")]
    [InlineData("horse", "")]
    public void GuideOf_WhenTheKindCapturesInPlace_TellsHowItsFamilyHemsAnEnemyIn(string kind, string expected)
    {
        // Arrange - the Boat hems in diagonally, two at least; the Elephant orthogonally; the Horse not at all
        const string opening = "Capture in place: takes a surrounded enemy without moving. Surrounded: every ";
        const string closing = " One of those ";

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
