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
/// Slides and hops along palace lines, given here to Chaturaji 2027's Horse (its own move a Knight's leap), and, where
/// a line ends a Knight's leap away, to its Elephant (a Rook's slide) to slide and its Boat (a leap two squares
/// diagonally) to hop. Black's palace is a1 to c3. What a piece gains is told apart from its own moves by the rules
/// without slides or hops.
/// </summary>
public sealed class PalaceSlidesTest
{
    private const int HorseDie = 2;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);

    private static readonly Piece BlackHorse = new(new PieceId(1), Chaturaji2027Pieces.Horse, Black);
    private static readonly Piece BlackRaja = new(new PieceId(2), Chaturaji2027Pieces.Raja, Black);
    private static readonly Piece BlackElephant = new(new PieceId(6), Chaturaji2027Pieces.Elephant, Black);
    private static readonly Piece BlackBoat = new(new PieceId(7), Chaturaji2027Pieces.Boat, Black);
    private static readonly Piece YellowPawn = new(new PieceId(3), Chaturaji2027Pieces.Pawn, Yellow);
    private static readonly Piece YellowElephant = new(new PieceId(4), Chaturaji2027Pieces.Elephant, Yellow);

    private static readonly ImmutableList<CellId> BlackPalace =
    [
        .. Enumerable.Range(0, 3).SelectMany(row => Enumerable.Range(0, 3).Select(column => Cell(column, row))),
    ];

    private static readonly Chaturaji2027Rules Plain = RulesWith([], []);

    private static readonly Chaturaji2027Rules Sliding =
        RulesWith([Chaturaji2027Pieces.Horse, Chaturaji2027Pieces.Elephant], []);

    private static readonly Chaturaji2027Rules Hopping =
        RulesWith([], [Chaturaji2027Pieces.Horse, Chaturaji2027Pieces.Boat]);

    public static TheoryData<string, CellId, Piece, CellId, string> Slides =>
        new()
        {
            // the throne b2: the line from a1 to it runs on straight to c3, Janggi's X
            { "from a corner through a centre throne", Cell(1, 1), BlackHorse, Cell(0, 0), "b2,c3" },
            // the throne b2: from a2, on to c2 straight, never turning onto another line
            { "past the throne straight on only", Cell(1, 1), BlackHorse, Cell(0, 1), "b2,c2" },
            // the throne a1: from c3 along the diagonal to it, and no line runs on beyond
            { "to a throne in the corner", Cell(0, 0), BlackHorse, Cell(2, 2), "a1,b2" },
            // the throne c1: the line from a2 passes b1 and b2 side by side, either a stop; b2 the Elephant's own
            { "past two cells side by side", Cell(2, 0), BlackElephant, Cell(0, 1), "b1,c1" },
        };

    [Theory]
    [MemberData(nameof(Slides), DisableDiscoveryEnumeration = true)]
    public void AttacksOf_WhenASliderStandsInItsPalace_SlidesAlongEachLineThroughItsCell(
        string why,
        CellId throne,
        Piece slider,
        CellId from,
        string expected
    )
    {
        // Arrange
        GameState state = BlackToMove(throne, (from, slider));

        // Act
        string gained = Gained(Sliding, state);

        // Assert
        Assert.Equal(expected, gained);
        Assert.NotEmpty(why);
    }

    [Theory]
    [InlineData(1, 0, "b1")]
    [InlineData(1, 1, "b1")]
    public void AttacksOf_WhenAPieceStandsOnEitherOfTwoCellsSideBySide_StopsTheSlideThere(
        int column,
        int row,
        string expected
    )
    {
        // Arrange - the throne c1, the Elephant on a2, an enemy on b1 or on b2: the stage blocks the way to c1 (the
        // user, 2026-12-20: "if there is anyone on the line or a square the line goes through, that should be
        // blocking")
        GameState state = BlackToMove(Cell(2, 0), (Cell(0, 1), BlackElephant), (Cell(column, row), YellowPawn));

        // Act
        string gained = Gained(Sliding, state);

        // Assert
        Assert.Equal(expected, gained);
    }

    [Fact]
    public void LegalActions_WhenTheSliderMeetsAnEnemyOnTheLine_TakesItAndGoesNoFurther()
    {
        // Arrange - the throne b2, the Horse on a1, an enemy on b2
        GameState state = BlackToMove(Cell(1, 1), (Cell(0, 0), BlackHorse), (Cell(1, 1), YellowPawn));

        // Act
        ImmutableList<GameAction> actions = Sliding.LegalActions(state);

        // Assert
        Assert.Equal(
            (true, false),
            (
                actions.Contains(new MoveAction(Black, Cell(0, 0), Cell(1, 1))),
                actions.Contains(new MoveAction(Black, Cell(0, 0), Cell(2, 2)))
            )
        );
    }

    [Fact]
    public void LegalActions_WhenItsOwnPieceStandsOnTheLine_NeitherTakesItNorPasses()
    {
        // Arrange - the throne b2, the Horse on a1, Black's Raja on b2
        GameState state = BlackToMove(Cell(1, 1), (Cell(0, 0), BlackHorse), (Cell(1, 1), BlackRaja));

        // Act
        ImmutableList<GameAction> actions = Sliding.LegalActions(state);

        // Assert
        Assert.Equal(
            (false, false),
            (
                actions.Contains(new MoveAction(Black, Cell(0, 0), Cell(1, 1))),
                actions.Contains(new MoveAction(Black, Cell(0, 0), Cell(2, 2)))
            )
        );
    }

    public static TheoryData<string, GameState> NoSlides =>
        new()
        {
            { "outside the palace", BlackToMove(Cell(1, 1), (Cell(4, 4), BlackHorse)) },
            { "no throne set", BlackToMove(null, (Cell(0, 0), BlackHorse)) },
            { "no thrones at all", BlackToMove(Cell(1, 1), (Cell(0, 0), BlackHorse)) with { Thrones = null } },
            { "no palaces", BlackToMove(Cell(1, 1), (Cell(0, 0), BlackHorse)) with { Palaces = null } },
            { "not a slider", BlackToMove(Cell(1, 1), (Cell(0, 0), BlackRaja)) },
        };

    [Theory]
    [MemberData(nameof(NoSlides), DisableDiscoveryEnumeration = true)]
    public void AttacksOf_WhenThePieceMayNotSlideAlongAPalaceLine_GainsNothing(string why, GameState state)
    {
        // Arrange - as given

        // Act
        string gained = Gained(Sliding, state);

        // Assert
        Assert.Equal(string.Empty, gained);
        Assert.NotEmpty(why);
    }

    [Fact]
    public void AttacksOf_WhenTheGameWasDealtBeforeTheSlides_GainsNothing()
    {
        // Arrange - the throne b2, the Horse on a1, the slides since edition 1, the game dealt at 0
        Chaturaji2027Rules since = RulesWith([Chaturaji2027Pieces.Horse], [], since: 1);
        GameState state = BlackToMove(Cell(1, 1), (Cell(0, 0), BlackHorse));

        // Act
        string gained = Gained(since, state);

        // Assert
        Assert.Equal(string.Empty, gained);
    }

    [Theory]
    [InlineData(false, "c3")]
    [InlineData(true, "")]
    public void AttacksOf_WhenAHopperMeetsOnePieceOnTheLine_HopsItUnlessItIsUnhoppable(
        bool isUnhoppable,
        string expected
    )
    {
        // Arrange - the throne b2, the Horse on a1, an enemy Pawn on b2, the Pawn unhoppable or not
        Chaturaji2027Rules rules = RulesWith(
            [],
            [Chaturaji2027Pieces.Horse],
            unhoppable: isUnhoppable ? [Chaturaji2027Pieces.Pawn] : []
        );
        GameState state = BlackToMove(Cell(1, 1), (Cell(0, 0), BlackHorse), (Cell(1, 1), YellowPawn));

        // Act
        string gained = Gained(rules, state);

        // Assert
        Assert.Equal(expected, gained);
    }

    [Fact]
    public void AttacksOf_WhenAnUnhoppableHopperIsLifted_HopsAndTakesTheUnhoppable()
    {
        // Arrange - the throne b2, the Horse on a1, its movement restriction lifted, enemy Pawns on b2 and c3, Pawns
        // unhoppable
        Chaturaji2027Rules rules = RulesWith([], [Chaturaji2027Pieces.Horse], unhoppable: [Chaturaji2027Pieces.Pawn]);
        GameState placed = BlackToMove(
            Cell(1, 1),
            (Cell(0, 0), BlackHorse),
            (Cell(1, 1), YellowPawn),
            (Cell(2, 2), YellowPawn with { Id = new PieceId(5) })
        );
        GameState state = placed with { Lifts = [new Lift(BlackHorse.Id, BlackHorse.Kind, LiftKind.Movement)] };

        // Act
        string gained = Gained(rules, state);

        // Assert
        Assert.Equal("c3", gained);
    }

    [Theory]
    [InlineData(false, "c1")]
    [InlineData(true, "")]
    public void AttacksOf_WhenAHopperMeetsPiecesOnTwoCellsSideBySide_HopsOnlyOne(bool isBothFilled, string expected)
    {
        // Arrange - the throne c1, the Boat on a2, an enemy on b1, and on b2 too if both filled: the stage the line
        // passes holds exactly one piece to hop, or two
        GameState one = BlackToMove(Cell(2, 0), (Cell(0, 1), BlackBoat), (Cell(1, 0), YellowPawn));
        GameState state = isBothFilled ? one with { Position = one.Position.Place(Cell(1, 1), YellowElephant) } : one;

        // Act
        string gained = Gained(Hopping, state);

        // Assert
        Assert.Equal(expected, gained);
    }

    [Fact]
    public void AttacksOf_WhenAHopperMeetsNoPieceOnTheLine_GainsNothing()
    {
        // Arrange - the throne b2, the Horse on a1, nothing to hop
        GameState state = BlackToMove(Cell(1, 1), (Cell(0, 0), BlackHorse));

        // Act
        string gained = Gained(Hopping, state);

        // Assert
        Assert.Equal(string.Empty, gained);
    }

    [Fact]
    public void LegalActions_WhenTheHopperLandsOnAnEnemyBeyondItsScreen_TakesIt()
    {
        // Arrange - the throne b2, the Horse on a1, Black's Raja on b2 to hop, an enemy on c3
        GameState state = BlackToMove(
            Cell(1, 1),
            (Cell(0, 0), BlackHorse),
            (Cell(1, 1), BlackRaja),
            (Cell(2, 2), YellowPawn)
        );

        // Act
        ImmutableList<GameAction> actions = Hopping.LegalActions(state);

        // Assert
        Assert.Contains(new MoveAction(Black, Cell(0, 0), Cell(2, 2)), actions);
    }

    [Fact]
    public void DiagramAt_WhenASliderStandsInItsPalace_DrawsItsSlidesAlongThePalaceLines()
    {
        // Arrange - the throne b2, the Horse on a1, facing up: from the centre of the diagram, 40, the throne is 50 and
        // the far corner 60; its own leaps a Knight's, none of those
        GameState state = FacingUp(BlackToMove(Cell(1, 1), (Cell(0, 0), BlackHorse)));

        // Act
        MoveDiagram? diagram = Sliding.DiagramAt(state, Cell(0, 0));

        // Assert
        Assert.Equal(
            (true, true, (int?)50),
            (diagram!.Moves.Contains(50), diagram.Moves.Contains(60), diagram.Throne)
        );
    }

    [Fact]
    public void DiagramAt_WhenAHopperStandsInItsPalace_DrawsAPieceToHopOnItsMiddleAndTheHopBeyond()
    {
        // Arrange - the throne b2, the Horse on a1, facing up: the palace's middle, b2, is 50, the far corner 60
        GameState state = FacingUp(BlackToMove(Cell(1, 1), (Cell(0, 0), BlackHorse)));

        // Act
        MoveDiagram? diagram = Hopping.DiagramAt(state, Cell(0, 0));

        // Assert
        Assert.Equal(
            ("50", true, false),
            (string.Join(",", diagram!.Screens), diagram.Moves.Contains(60), diagram.Moves.Contains(50))
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Of_WhenAKindSlidesOrHopsAlongPalaceLines_DrawsItInAPalaceWithTheThroneElsewhereToo(bool isSliding)
    {
        // Arrange
        Chaturaji2027Rules rules = isSliding ? Sliding : Hopping;

        // Act
        MoveDiagram diagram = rules.GuideOf(Chaturaji2027Pieces.Horse).Diagram;

        // Assert
        Assert.Equal(
            (true, 9, 2),
            (diagram.IsPalaceLined, diagram.Palace.Count, diagram.Alternates.Count)
        );
    }

    [Fact]
    public void Of_WhenAKindHopsOnAnOpenBoardAndAlongPalaceLines_DrawsItInACornerWithBothAndNoScreenBehindAnother()
    {
        // Arrange - the Horse given a Cannon's hops, straight, as well as along palace lines (the user's report of
        // 2026-12-20, 294d109a: the Janggi Cannon's palace looked no different from an open board)
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Kinds = Chaturaji2027Variant.Standard.Kinds.SetItem(
                    Chaturaji2027Pieces.Horse,
                    Chaturaji2027Variant.Standard.Kinds[Chaturaji2027Pieces.Horse] with
                    {
                        Movement = [MovementRule.Hop(DirectionSets.Orthogonal, int.MaxValue)],
                    }
                ),
                PalaceHoppers = [Chaturaji2027Pieces.Horse],
            }
        );

        // Act
        MoveDiagram diagram = rules.GuideOf(Chaturaji2027Pieces.Horse).Diagram;

        // Assert - in a corner of its palace, the throne, 50, to hop to the far corner, 60, beside its straight hops
        // over 22, 38, 42 and 58; its throne on a side, the palace's own screen, 49, ahead, and none behind it on 58
        Assert.Equal(
            ("50,22,38,42,58", true, true, "49,22,38,42"),
            (
                string.Join(",", diagram.Screens),
                diagram.Moves.Contains(60),
                diagram.Moves.Contains(44),
                string.Join(",", diagram.Alternates.Single(other => other.Name == "Throne on a side").Diagram.Screens)
            )
        );
    }

    /// <summary><paramref name="state"/>, Black's army facing up.</summary>
    private static GameState FacingUp(GameState state) =>
        state with
        {
            Seats = state.Seats.SetItem(Black.Value, state.Seats[Black.Value] with { Forward = new Direction(0, 1) }),
        };

    /// <summary>The cells Black's pieces attack under <paramref name="rules"/>, not plain ones, by name.</summary>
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
        ImmutableHashSet<PieceKindId> sliders,
        ImmutableHashSet<PieceKindId> hoppers,
        ImmutableHashSet<PieceKindId>? unhoppable = null,
        int since = 0
    ) =>
        new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                PalaceSliders = sliders,
                PalaceHoppers = hoppers,
                PalaceUnhoppable = unhoppable ?? [],
                PalaceSlidesSince = since,
            }
        );

    /// <summary>
    /// Black to move a Horse, its palace a1 to c3 and its throne <paramref name="throne"/>, if set, with the pieces
    /// placed.
    /// </summary>
    private static GameState BlackToMove(CellId? throne, params (CellId Cell, Piece Piece)[] placements) =>
        new Chaturaji2027Rules().CreateInitialState() with
        {
            TurnNumber = 2,
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = [HorseDie],
            Palaces = ImmutableDictionary<SeatId, ImmutableList<CellId>>.Empty.Add(Black, BlackPalace),
            Thrones = throne is { } set ? Plain.Thrones.SetItem(Black, set) : Plain.Thrones.Remove(Black),
            Position = placements.Aggregate(
                Position.Empty,
                (position, placed) => position.Place(placed.Cell, placed.Piece)
            ),
        };
}
