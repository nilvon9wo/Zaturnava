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
/// Converting by the edge, converting leaders, and converting without moving (the user, 2026-12-24, #759;
/// docs/grand/pieces.md), given here to Chaturaji 2027's pieces: the Raja converts as an Othello leader does, the Horse
/// as the Witness does, one piece a direction. Black moves; Yellow and Red are its enemies, Green its ally, each of
/// their Rajas far off (Yellow's on h8, Green's on g1, Red's on h6).
/// </summary>
public sealed class OthelloConversionTest
{
    private const int HorseDie = 2;
    private const int ElephantDie = 3;
    private const int RajaDie = 5;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SeatId Red = new(3);
    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);

    /// <summary>Kingdoms of two squares each, a1 and b1 as Black sees its own: Yellow's a8 and a7.</summary>
    private static readonly Drafting Kingdoms = new(
        6,
        [new ArmySquare(0, 0), new ArmySquare(1, 0)],
        _ => [Chaturaji2027Pieces.Pawn, Chaturaji2027Pieces.Boat],
        fill => new ArmyFilled([], fill.Throne ?? new ArmySquare(0, 0))
    );

    /// <summary>
    /// Rules that exist only in these tests, so that conversion can be checked among Chaturaji 2027's pieces: no real
    /// ruleset lets a Raja or a Horse convert, and no Othello Horse is to be had. The real converters are Grand
    /// Legions' Othello-inspired pieces, tried on its own boards there; the bots' tests use those (the user,
    /// 2026-12-24: "it should make enhancement and maintenance less confusing and the results more meaningful").
    /// </summary>
    private static readonly Chaturaji2027Variant TestOnlyConverters = Chaturaji2027Variant.Standard with
    {
        Converters = [Chaturaji2027Pieces.Raja, Chaturaji2027Pieces.Horse],
        ConverterReaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(Chaturaji2027Pieces.Horse, 1),
    };

    private readonly Chaturaji2027Rules _rules = RulesOf(TestOnlyConverters);

    [Theory]
    [InlineData(false, "0")]
    [InlineData(true, "0,0,0")]
    public void Apply_WhenTheEdgeClosesALine_ConvertsOnePieceAtOnceAndALongerLineWithAnotherOthelloPieceBeside(
        bool isLonger,
        string owners
    )
    {
        // Arrange - Black's Horse leaping from c3 to b1, Yellow's Pawn on a1 against the edge; or Black's Raja
        // stepping from d3 to d2, Yellow's Pawns on c2, b2 and a2, and Black's Horse on c3 beside them (the user,
        // 2026-12-24: "edge conversion is meant")
        GameState state = isLonger
            ? BlackToMove(
                RajaDie,
                (Cell(3, 2), Raja(10, Black)),
                (Cell(2, 1), Pawn(11, Yellow)),
                (Cell(1, 1), Pawn(12, Yellow)),
                (Cell(0, 1), Pawn(13, Yellow)),
                (Cell(2, 2), Horse(14, Black))
            )
            : BlackToMove(HorseDie, (Cell(2, 2), Horse(10, Black)), (Cell(0, 0), Pawn(11, Yellow)));
        MoveAction move = isLonger
            ? new MoveAction(Black, Cell(3, 2), Cell(3, 1))
            : new MoveAction(Black, Cell(2, 2), Cell(1, 0));

        // Act
        Transition transition = this._rules.Apply(state, move);

        // Assert - the seat owning the Pawn on a1, or those on c2, b2 and a2
        Assert.Equal(owners, OwnersOf(transition, isLonger ? [Cell(2, 1), Cell(1, 1), Cell(0, 1)] : [Cell(0, 0)]));
    }

    [Theory]
    [InlineData("elephant", false, 2)]
    [InlineData("pawn", false, 0)]
    [InlineData("elephant", true, 0)]
    public void Apply_WhenAPieceIsConverted_ScoresHalfWhatTakingItWouldRoundedDown(
        string kind,
        bool isRetired,
        int points
    )
    {
        // Arrange - Black's Horse leaping from c3 to b1, Yellow's Elephant (4) or Pawn (1) on a1 against the edge; or
        // Yellow retired (the user, 2026-12-26: conversion scores "less than capture", half agreed)
        GameState state = BlackToMove(
            HorseDie,
            (Cell(2, 2), Horse(10, Black)),
            (Cell(0, 0), kind == "pawn" ? Pawn(11, Yellow) : Elephant(11, Yellow))
        ) with
        {
            Retired = isRetired ? [Yellow] : [],
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(2, 2), Cell(1, 0)));

        // Assert - Black's gain, and the conversion telling it
        Assert.Equal(
            (points, points),
            (
                transition.State.Scores[Black] - state.Scores[Black],
                transition.Events.OfType<PieceConverted>().Single().Points
            )
        );
    }

    [Fact]
    public void Apply_WhenTheEdgeClosesALongerLineAndNoOtherOthelloPieceIsBeside_ConvertsNothing()
    {
        // Arrange - Black's Raja stepping from d3 to d2, Yellow's Pawns on c2, b2 and a2, Black's Elephant on c3
        GameState state = BlackToMove(
            RajaDie,
            (Cell(3, 2), Raja(10, Black)),
            (Cell(2, 1), Pawn(11, Yellow)),
            (Cell(1, 1), Pawn(12, Yellow)),
            (Cell(0, 1), Pawn(13, Yellow)),
            (Cell(2, 2), Elephant(14, Black))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(3, 2), Cell(3, 1)));

        // Assert
        Assert.Empty(transition.Events.OfType<PieceConverted>());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Apply_WhenAWitnessLikeConverterMeetsALineOfSeveralAgainstTheEdge_ConvertsNothing(
        bool hasLeader,
        bool isOnePieceReach
    )
    {
        // Arrange - under rules where the Horse converts lines of any length, but is no leader, or one piece a
        // direction: Black's Horse leaping from d4 to c2, Yellow's Pawn on b2 and Pawn or Raja on a2, and Black's Horse
        // on b3 beside them ("Several, no leader, from an Othello leader"; a Witness converts a leader alone)
        Chaturaji2027Rules rules = isOnePieceReach
            ? this._rules
            : RulesOf(TestOnlyConverters with { ConverterReaches = [] });
        GameState state = BlackToMove(
            HorseDie,
            (Cell(3, 3), Horse(10, Black)),
            (Cell(1, 1), Pawn(11, Yellow)),
            (Cell(0, 1), hasLeader ? Raja(12, Yellow) : Pawn(12, Yellow)),
            (Cell(1, 2), Horse(13, Black))
        );

        // Act
        Transition transition = rules.Apply(state, new MoveAction(Black, Cell(3, 3), Cell(2, 1)));

        // Assert
        Assert.Empty(transition.Events.OfType<PieceConverted>());
    }

    [Theory]
    [InlineData("Horse", "0")]
    [InlineData("Elephant", "1")]
    public void Apply_WhenAnOthelloLeaderClosesALineHoldingALeader_ConvertsItOnlyIfAnOthelloPieceCloses(
        string closer,
        string owner
    )
    {
        // Arrange - Black's Raja stepping from e1 to d2, Yellow's Raja on d3, and Black's Horse or Elephant beyond on
        // d4 (the user, 2026-12-24: "A leader among them, from an Othello leader ... any Othello piece ... nothing
        // more")
        GameState state = BlackToMove(
            RajaDie,
            (Cell(4, 0), Raja(10, Black)),
            (Cell(3, 2), Raja(11, Yellow)),
            (Cell(3, 3), closer == "Horse" ? Horse(12, Black) : Elephant(12, Black))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(4, 0), Cell(3, 1)));

        // Assert
        Assert.Equal(owner, OwnersOf(transition, [Cell(3, 2)]));
    }

    [Theory]
    [InlineData("none", "1,1")]
    [InlineData("one Horse beside the line", "1,1")]
    [InlineData("two Horses beside the line", "0,0")]
    [InlineData("a Horse beside the leader", "0,0")]
    [InlineData("a Raja beside the line", "0,0")]
    public void Apply_WhenALineHoldingALeaderIsClosedByAnotherPiece_ConvertsItWithEnoughOthelloPiecesBeside(
        string beside,
        string owners
    )
    {
        // Arrange - Black's Raja stepping from e1 to d2, Yellow's Pawn on d3 and Raja on d4, Black's Elephant beyond
        // on d5 (the user, 2026-12-24: "a second Othello leader adjacent to the line, an Othello piece adjacent to the
        // leader, or two other Othello pieces adjacent to the line")
        ImmutableList<(CellId, Piece)> others = beside switch
        {
            "one Horse beside the line" => [(Cell(2, 1), Horse(20, Black))],
            "two Horses beside the line" => [(Cell(2, 1), Horse(20, Black)), (Cell(4, 1), Horse(21, Black))],
            "a Horse beside the leader" => [(Cell(2, 4), Horse(20, Black))],
            "a Raja beside the line" => [(Cell(2, 1), Raja(20, Black))],
            _ => [],
        };
        GameState state = BlackToMove(
            RajaDie,
            [
                (Cell(4, 0), Raja(10, Black)),
                (Cell(3, 2), Pawn(11, Yellow)),
                (Cell(3, 3), Raja(12, Yellow)),
                (Cell(3, 4), Elephant(13, Black)),
                .. others,
            ]
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(4, 0), Cell(3, 1)));

        // Assert - the seats owning the Pawn and the Raja
        Assert.Equal(owners, OwnersOf(transition, [Cell(3, 2), Cell(3, 3)]));
    }

    [Theory]
    [InlineData("one Horse beside both", "0,0")]
    [InlineData("one Horse beside the first only", "1,1")]
    [InlineData("a Horse beside each", "0,0")]
    public void Apply_WhenALineHoldsSeveralLeaders_NeedsOneMoreOthelloPieceForEachLeaderWithNoneBeside(
        string beside,
        string owners
    )
    {
        // Arrange - Black's Raja stepping from e1 to d2, Yellow's Rajas on d3 and d4, Black's Elephant beyond on d5;
        // Black's Horse on c3, beside both, or on c2, beside d3 only, and another on c5, beside d4 (the user,
        // 2026-12-24: "increase the number of othello pieces by one for each leader who doesn't have an Othello piece
        // immediately next to him")
        ImmutableList<(CellId, Piece)> others = beside switch
        {
            "one Horse beside both" => [(Cell(2, 2), Horse(20, Black))],
            "one Horse beside the first only" => [(Cell(2, 1), Horse(20, Black))],
            _ => [(Cell(2, 1), Horse(20, Black)), (Cell(2, 4), Horse(21, Black))],
        };
        GameState state = BlackToMove(
            RajaDie,
            [
                (Cell(4, 0), Raja(10, Black)),
                (Cell(3, 2), Raja(11, Yellow)),
                (Cell(3, 3), Raja(12, Yellow)),
                (Cell(3, 4), Elephant(13, Black)),
                .. others,
            ]
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(4, 0), Cell(3, 1)));

        // Assert - the seats owning the two Rajas
        Assert.Equal(owners, OwnersOf(transition, [Cell(3, 2), Cell(3, 3)]));
    }

    [Theory]
    [InlineData("Raja", 0, "0")]
    [InlineData("Horse", 0, "1")]
    [InlineData("Horse", 1, "0")]
    [InlineData("Elephant", 1, "1")]
    [InlineData("Elephant", 2, "0")]
    public void Apply_WhenAWitnessLikeConverterHoldsALeader_ConvertsItWithWhatThePieceOppositeAsks(
        string opposite,
        int beside,
        string owner
    )
    {
        // Arrange - Black's Horse leaping from c3 to d5, next to Yellow's Raja on e5, with Black's Raja, Horse or
        // Elephant opposite on f5, and Black's Horses on e6 and e4, as many as said (the user, 2026-12-24: "an Othello
        // leader; any Othello piece, with a third adjacent to the leader; any other piece ..., with a second and a
        // third Othello piece adjacent")
        Piece across = opposite switch
        {
            "Raja" => Raja(12, Black),
            "Horse" => Horse(12, Black),
            _ => Elephant(12, Black),
        };
        GameState state = BlackToMove(
            HorseDie,
            [
                (Cell(2, 2), Horse(10, Black)),
                (Cell(4, 4), Raja(11, Yellow)),
                (Cell(5, 4), across),
                .. new[] { (Cell(4, 5), Horse(20, Black)), (Cell(4, 3), Horse(21, Black)) }.Take(beside),
            ]
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(2, 2), Cell(3, 4)));

        // Assert
        Assert.Equal(owner, OwnersOf(transition, [Cell(4, 4)]));
    }

    [Theory]
    [InlineData(false, 1, "1")]
    [InlineData(false, 2, "0")]
    [InlineData(true, 0, "1")]
    [InlineData(true, 1, "0")]
    public void Apply_WhenAWitnessLikeConverterHoldsALeaderAgainstTheEdge_CountsEachOtherEdgeAsAPieceBeside(
        bool isCorner,
        int beside,
        string owner
    )
    {
        // Arrange - Black's Horse leaping from c3 to e2, over Yellow's Raja on e1, against the edge, Black's Horses on
        // d1 and f1, as many as said; or from c3 to b1, beside Yellow's Raja in the corner, on a1, Black's Horse on a2
        // if said (the user, 2026-12-24: "a leader against one edge needs two more Othello pieces about it ... in a
        // corner, one")
        CellId leader = isCorner ? Cell(0, 0) : Cell(4, 0);
        CellId to = isCorner ? Cell(1, 0) : Cell(4, 1);
        CellId[] others = isCorner ? [Cell(0, 1)] : [Cell(3, 0), Cell(5, 0)];
        GameState state = BlackToMove(
            HorseDie,
            [
                (Cell(2, 2), Horse(10, Black)),
                (leader, Raja(11, Yellow)),
                .. others.Take(beside).Select((cell, index) => (cell, Horse(20 + index, Black))),
            ]
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(2, 2), to));

        // Assert
        Assert.Equal(owner, OwnersOf(transition, [leader]));
    }

    [Theory]
    [InlineData("a8, at home", false, "1")]
    [InlineData("a8, at home", true, "0")]
    [InlineData("a6, away", false, "0")]
    public void Apply_WhenTheEdgeClosesALineOnAPieceInItsOwnKingdom_ConvertsItOnlyWithOneMoreOthelloPieceBeside(
        string where,
        bool isBesideOne,
        string owner
    )
    {
        // Arrange - Yellow's Pawn on a8, in Yellow's kingdom, or on a6, in none, against the edge; Black's Horse
        // leaping from c6 to b8, or from c4 to b6, next to it; Black's Horse on b7 beside it, if said (the user,
        // 2026-12-24: "a piece in its own kingdom needs one more adjacent Othello piece")
        Chaturaji2027Rules rules = RulesOf(TestOnlyConverters with { Drafting = Kingdoms });
        int row = where.StartsWith("a8", StringComparison.Ordinal) ? 7 : 5;
        GameState state = BlackToMove(
            HorseDie,
            [
                (Cell(2, row - 2), Horse(10, Black)),
                (Cell(0, row), Pawn(11, Yellow)),
                .. isBesideOne ? [(Cell(1, row - 1), Horse(12, Black))] : Array.Empty<(CellId, Piece)>(),
            ]
        );

        // Act
        Transition transition = rules.Apply(state, new MoveAction(Black, Cell(2, row - 2), Cell(1, row)));

        // Assert
        Assert.Equal(owner, OwnersOf(transition, [Cell(0, row)]));
    }

    [Theory]
    [InlineData(true, "0")]
    [InlineData(false, "1")]
    public void Apply_WhenAnOthelloPieceMovesBesideALine_ConvertsItOnlyIfTheLineNeededIt(bool isLeader, string owner)
    {
        // Arrange - Black's Raja on d2, Yellow's Raja or Pawn on d3, Black's Elephant on d4; Black's Horse leaping
        // from e5 to c4, beside it: the Raja needed it, the Pawn, having stepped in, did not (the user, 2026-12-24:
        // "an enemy that steps between Othello pieces is not converted for stepping there")
        GameState state = BlackToMove(
            HorseDie,
            (Cell(3, 1), Raja(10, Black)),
            (Cell(3, 2), isLeader ? Raja(11, Yellow) : Pawn(11, Yellow)),
            (Cell(3, 3), Elephant(12, Black)),
            (Cell(4, 4), Horse(13, Black))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(4, 4), Cell(2, 3)));

        // Assert
        Assert.Equal(owner, OwnersOf(transition, [Cell(3, 2)]));
    }

    [Theory]
    [InlineData("on its own throne", 2)]
    [InlineData("on another's throne", 1)]
    public void Apply_WhenALeaderIsConvertedOnAThrone_ScoresTheThronesBonus(string where, int points)
    {
        // Arrange - Yellow's Raja on its own throne, a5, or on Red's, h4, against the edge; Black's Raja stepping next
        // to it, from c5 to b5 or from f4 to g4, Black's Horse beside it on a6 or h5 (the user, 2026-12-24: "a bonus
        // for converting a leader on a throne, with extra if on its own throne"); the bonus besides the half of the
        // Raja's 5 any conversion of it scores (2)
        bool isOwn = where == "on its own throne";
        (CellId throne, CellId from, CellId to, CellId beside, SeatId whose) = isOwn
            ? (Cell(0, 4), Cell(2, 4), Cell(1, 4), Cell(0, 5), Yellow)
            : (Cell(7, 3), Cell(5, 3), Cell(6, 3), Cell(7, 4), Red);
        Piece raja = Raja(11, Yellow);
        GameState state = BlackToMove(
            RajaDie,
            (from, Raja(10, Black)),
            (throne, raja),
            (beside, Horse(12, Black))
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, from, to));

        // Assert
        Assert.Equal(
            (points + 2, new LeaderConvertedOnThrone(raja, Black, whose, points)),
            (transition.State.Scores[Black], transition.Events.OfType<LeaderConvertedOnThrone>().Single())
        );
    }

    [Theory]
    [InlineData("with a Horse's die", true)]
    [InlineData("at the start of the turn", true)]
    [InlineData("with an Elephant's die", false)]
    [InlineData("retired", false)]
    public void LegalActions_WhenAnEnemyStandsBetweenAnOthelloPieceAndTheEdge_OffersToConvertItWithoutMoving(
        string how,
        bool isOffered
    )
    {
        // Arrange - Black's Horse on b2, Yellow's Horse on a1, against the edge, trapped, as a leaper never steps out
        // (the user, 2026-12-24: "a moveless conversion requires the player to use an action")
        GameState state = BlackToMove(
            how == "with an Elephant's die" ? ElephantDie : HorseDie,
            (Cell(1, 1), Horse(10, Black)),
            (Cell(0, 0), Horse(11, Yellow))
        ) with
        {
            Dice = how switch
            {
                "at the start of the turn" => [],
                "with an Elephant's die" => [ElephantDie],
                _ => [HorseDie],
            },
            Retired = how == "retired" ? [Black] : [],
        };
        ImmutableList<ConvertAction> expected = isOffered ? [new ConvertAction(Black, Cell(1, 1), Cell(0, 0))] : [];

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(expected, actions.OfType<ConvertAction>());
    }

    [Fact]
    public void LegalActions_WhenTheEnemyCouldStepOut_OffersNoConversionWithoutMoving()
    {
        // Arrange - Black's Horse on b2, Yellow's Pawn on a1, against the edge, free to step forward (the user,
        // 2026-12-25: "we need comparable rules for Tafl and Othello pieces which can do moveless captures and
        // conversions")
        GameState state = BlackToMove(HorseDie, (Cell(1, 1), Horse(10, Black)), (Cell(0, 0), Pawn(11, Yellow)));

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Empty(actions.OfType<ConvertAction>());
    }

    [Theory]
    [InlineData("a Pawn, an Elephant beyond")]
    [InlineData("two Pawns, a Horse beyond")]
    [InlineData("a Raja, a Horse beyond")]
    public void LegalActions_WhenNoSinglePieceStandsConvertedWithoutMoving_OffersNoConversion(string held)
    {
        // Arrange - Black's Raja on d2; north of it, Yellow's Pawn on d3 and Black's Elephant on d4, a line any move
        // closing it converts; Yellow's Pawns on d3 and d4 and Black's Horse on d5; or Yellow's Raja on d3 and Black's
        // Horse on d4, with no Othello piece more beside it (the user, 2026-12-24: "only for single piece conversions,
        // not line conversions"; "a leader, one more adjacent")
        ImmutableList<(CellId, Piece)> line = held switch
        {
            "a Pawn, an Elephant beyond" => [(Cell(3, 2), Pawn(11, Yellow)), (Cell(3, 3), Elephant(12, Black))],
            "two Pawns, a Horse beyond" =>
            [
                (Cell(3, 2), Pawn(11, Yellow)),
                (Cell(3, 3), Pawn(12, Yellow)),
                (Cell(3, 4), Horse(13, Black)),
            ],
            _ => [(Cell(3, 2), Raja(11, Yellow)), (Cell(3, 3), Horse(12, Black))],
        };
        GameState state = BlackToMove(RajaDie, [(Cell(3, 1), Raja(10, Black)), .. line]) with { Dice = [] };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Empty(actions.OfType<ConvertAction>());
    }

    [Fact]
    public void LegalActions_WhenALeaderStandsBetweenOthelloPiecesWithOneMoreBeside_OffersToConvertIt()
    {
        // Arrange - Black's Raja on d2, Yellow's Raja on d3, Black's Horse on d4, and another on c3, beside it (the
        // user, 2026-12-24: "a leader, one more adjacent"); Black's Pawns on c2, e2, e3, c4 and e4, so that the Raja
        // is trapped
        GameState state = BlackToMove(
            RajaDie,
            (Cell(3, 1), Raja(10, Black)),
            (Cell(3, 2), Raja(11, Yellow)),
            (Cell(3, 3), Horse(12, Black)),
            (Cell(2, 2), Horse(13, Black)),
            (Cell(2, 1), Pawn(20, Black)),
            (Cell(4, 1), Pawn(21, Black)),
            (Cell(4, 2), Pawn(22, Black)),
            (Cell(2, 3), Pawn(23, Black)),
            (Cell(4, 3), Pawn(24, Black))
        ) with
        {
            Dice = [],
        };
        ImmutableList<ConvertAction> expected =
        [
            new(Black, Cell(3, 1), Cell(3, 2)),
            new(Black, Cell(3, 3), Cell(3, 2)),
        ];

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert - by the Raja and by the Horse beyond, each from its side
        Assert.Equal(expected, actions.OfType<ConvertAction>().OrderBy(convert => convert.Cell.Value));
    }

    [Fact]
    public void Apply_WhenAConversionWithoutMovingIsChosen_ConvertsThePieceUsingTheConvertersDie()
    {
        // Arrange - Black's Horse on b2, Yellow's Horse on a1, against the edge, Black's Elephant on e5; a Horse's die
        // and an Elephant's left
        GameState state = BlackToMove(
            HorseDie,
            (Cell(1, 1), Horse(10, Black)),
            (Cell(0, 0), Horse(11, Yellow)),
            (Cell(4, 4), Elephant(12, Black))
        ) with
        {
            Dice = [ElephantDie, HorseDie],
        };

        // Act
        Transition transition = this._rules.Apply(state, new ConvertAction(Black, Cell(1, 1), Cell(0, 0)));

        // Assert
        Assert.Equal(
            ("0", new PieceConverted(Horse(11, Yellow), Black, Cell(0, 0)) { Points = 1 }, ElephantDie),
            (
                OwnersOf(transition, [Cell(0, 0)]),
                transition.Events.OfType<PieceConverted>().Single(),
                transition.State.Dice.Single()
            )
        );
    }

    [Fact]
    public void Apply_WhenAConversionWithoutMovingTurnsTheEnemiesLastPiece_EndsTheGame()
    {
        // Arrange - Black's Horse on b2 and Green's Raja on g1; Yellow's Horse on a1, against the edge, the last piece
        // of Black's enemies
        GameState state = BlackToMove(HorseDie) with
        {
            Position = Position.Empty
                .Place(Cell(1, 1), Horse(10, Black))
                .Place(Cell(6, 0), Raja(3, Green))
                .Place(Cell(0, 0), Horse(11, Yellow)),
        };

        // Act
        Transition transition = this._rules.Apply(state, new ConvertAction(Black, Cell(1, 1), Cell(0, 0)));

        // Assert
        Assert.Equal(Chaturaji2027Endings.OneTeamLeft, transition.State.Outcome?.Ending);
    }

    [Theory]
    [InlineData("by moving", true)]
    [InlineData("without moving", true)]
    [InlineData("retired", false)]
    [InlineData("with no Othello pieces", false)]
    public void ConvertingOf_WhenAnArmyCouldConvertAnEnemyAgainstTheEdge_TellsHowAndWhichPiece(
        string how,
        bool isTold
    )
    {
        // Arrange - Yellow's Horse on a1, against the edge, trapped; Black's Horse on c3, a leap from b1, or on b2,
        // beside it (the user, 2026-12-24: bots should "fear this more than capture because converts can't escape",
        // so the rules tell them where a conversion threatens)
        bool isStanding = how == "without moving";
        CellId horse = isStanding ? Cell(1, 1) : Cell(2, 2);
        CellId target = isStanding ? Cell(0, 0) : Cell(1, 0);
        GameState state = BlackToMove(
            HorseDie,
            (horse, Horse(10, Black)),
            (Cell(0, 0), Horse(11, Yellow)),
            (Cell(0, 3), Pawn(12, Black)), // a leap the Horse may not make, onto its own
            (Cell(4, 3), Pawn(13, Yellow)) // and one it may, taking, which converts nothing
        ) with
        {
            Retired = how == "retired" ? [Black] : [],
        };
        Chaturaji2027Rules rules = how == "with no Othello pieces"
            ? RulesOf(Chaturaji2027Variant.Standard)
            : this._rules;

        // Act
        ImmutableList<Converting> converting = rules.ConvertingOf(state, Black);

        // Assert
        Assert.Equal(
            (isTold, isTold),
            (
                converting.Any(each => each.Mover == Horse(10, Black) && each.From == horse && each.Target == target
                    && each.Converted.SetEquals([Cell(0, 0)])
                ),
                !converting.IsEmpty
            )
        );
    }

    [Theory]
    [InlineData("horse", true)]
    [InlineData("pawn", false)]
    public void IsConverter_WhenAsked_IsSoOnlyOfTheVariantsConverters(string kind, bool isConverter)
    {
        // Act
        bool converter = this._rules.IsConverter(new PieceKindId(kind));

        // Assert
        Assert.Equal(isConverter, converter);
    }

    private static Chaturaji2027Rules RulesOf(Chaturaji2027Variant variant) =>
        new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: variant
        );

    /// <summary>The seats owning the pieces on <paramref name="cells"/> after, by number, joined by commas.</summary>
    private static string OwnersOf(Transition transition, CellId[] cells) =>
        string.Join(',', cells.Select(cell => transition.State.Position.PieceAt(cell)!.Owner.Value));

    private static CellId Cell(int column, int row) => Grid.CellAt(column, row);

    private static Piece Raja(int id, SeatId owner) => new(new PieceId(id), Chaturaji2027Pieces.Raja, owner);

    private static Piece Horse(int id, SeatId owner) => new(new PieceId(id), Chaturaji2027Pieces.Horse, owner);

    private static Piece Pawn(int id, SeatId owner) => new(new PieceId(id), Chaturaji2027Pieces.Pawn, owner);

    private static Piece Elephant(int id, SeatId owner) => new(new PieceId(id), Chaturaji2027Pieces.Elephant, owner);

    /// <summary>
    /// Black to move, having rolled <paramref name="die"/>, with the pieces placed and the other seats' Rajas far off.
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
                    .Place(Cell(7, 7), Raja(2, Yellow))
                    .Place(Cell(6, 0), Raja(3, Green))
                    .Place(Cell(7, 5), Raja(4, Red)),
                (position, placed) => position.Place(placed.Cell, placed.Piece)
            ),
        };
}
