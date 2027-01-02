using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class EndgameTest
{
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(8, 1, true)]
    [InlineData(8, 2, false)]
    [InlineData(64, 8, true)]
    [InlineData(64, 9, false)]
    public void IsEndgame_WhenSoManyPiecesAreLeftOnABoardOfSoManyCells_IsSoOnlyForFew(
        int cells,
        int pieces,
        bool expected
    )
    {
        // Arrange - pieces one a cell, as many as said
        DecisionRequest request = OnBoardOf(
            cells,
            LineRules.Request(
                [],
                [.. Enumerable.Range(0, pieces).Select(cell => (cell, LineRules.Pawn, LineRules.Enemy))]
            )
        );

        // Act
        bool isEndgame = Endgame.IsEndgame(request.Rules, request.State);

        // Assert
        Assert.Equal(expected, isEndgame);
    }

    [Theory]
    [InlineData(4, -0.5)]
    [InlineData(7, -0.25)]
    public void Pressure_WhenTheEnemysLeaderIsFree_CountsEachCellItMayFleeTo(int raja, double expected)
    {
        // Arrange - the enemy's Raja alone, in the middle of the line or at its end
        DecisionRequest request = LineRules.Request([], (raja, LineRules.Raja, LineRules.Enemy));

        // Act
        double pressure = Pressure(request);

        // Assert
        Assert.Equal(expected, pressure);
    }

    [Fact]
    public void Pressure_WhenTheTeamAttacksTheLeaderAndOneOfItsEscapes_CountsBothForIt()
    {
        // Arrange - the Boat attacks up the line as far as the Raja, so its cell and the one below it
        DecisionRequest request = LineRules.Request(
            [],
            (0, LineRules.Boat, LineRules.Seat),
            (4, LineRules.Raja, LineRules.Enemy)
        );

        // Act
        double pressure = Pressure(request);

        // Assert - attacked, 0.5; the cell above it free, -0.25
        Assert.Equal(0.25, pressure);
    }

    [Fact]
    public async Task Decide_WhenTheEnemysLeaderIsAloneInACorner_TakesItsLastEscapeRatherThanWanderOff()
    {
        // Arrange - two Pawns against a lone Raja at the end of the line, on a board as large as Chaturaji 2027's:
        // one may step away, or up beside the cell the Raja could flee to, out of its reach
        DecisionRequest request = OnBoardOf(
            64,
            LineRules.Request(
                [LineRules.Move(3, 2), LineRules.Move(3, 5)],
                (3, LineRules.Pawn, LineRules.Seat),
                (0, LineRules.Pawn, LineRules.Seat),
                (7, LineRules.Raja, LineRules.Enemy)
            )
        );

        // Act
        GameAction action = await new SageBot(new Random(1), SageWeights.Default).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(3, 5), action);
    }

    [Fact]
    public async Task Decide_WhenTacticianIsInAnEndgame_TakesTheLeadersLastEscapeToo()
    {
        // Arrange - as Sage's, a budget too small to see past the first move but for the endgame's
        DecisionRequest request = OnBoardOf(
            64,
            LineRules.Request(
                [LineRules.Move(3, 2), LineRules.Move(3, 5)],
                (3, LineRules.Pawn, LineRules.Seat),
                (0, LineRules.Pawn, LineRules.Seat),
                (7, LineRules.Raja, LineRules.Enemy)
            )
        );

        // Act
        GameAction action = await new TacticianBot(new Random(1), 1, 1, SageWeights.Default)
            .Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(3, 5), action);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, -1.75)]
    public void Pressure_WhenAnEnemyHeavyIsFree_CountsItsEscapesOnlyIfHeaviesAreHunted(bool isHunted, double expected)
    {
        // Arrange - the enemy's Boat alone at the line's end, a heavy piece: it may flee to any of the 7 cells below
        DecisionRequest request = LineRules.Request([], (7, LineRules.Boat, LineRules.Enemy));
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions]) { Heavies = [LineRules.Boat] },
        };

        // Act
        double pressure = Pressure(request, isHunted ? Hunting.OfHeavies : Hunting.OfLeaders);

        // Assert
        Assert.Equal(expected, pressure);
    }

    [Theory]
    [InlineData(1, false, -0.25)]
    [InlineData(0.5, false, -0.125)]
    [InlineData(1, true, 0.25)]
    public void Pressure_WhenOnlyOneEscapeCounts_CountsItAsLikelyAsThePieceMovesAndTheAttackBesides(
        double pace,
        bool isAttacked,
        double expected
    )
    {
        // Arrange - the enemy's Boat, a heavy piece, at the line's end, free to flee to 6 cells or more: one counts,
        // as likely as the dice let it move; attacked or not by our Boat at the line's start, which covers all between
        // (the user, 2026-11-27: "it only just needs one unguarded square")
        DecisionRequest request = LineRules.Request(
            [],
            [(7, LineRules.Boat, LineRules.Enemy), .. isAttacked ? [(0, LineRules.Boat, LineRules.Seat)] : Nothing]
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions]) { Heavies = [LineRules.Boat], Pace = pace },
        };
        Hunting hunting = Hunting.OfHeavies with { Escapes = 1 };

        // Act
        double pressure = Pressure(request, hunting);

        // Assert - attacked, the Boat on 0 covers every cell it could flee to
        Assert.Equal(expected, pressure);
    }

    [Theory]
    [InlineData(3, 1, 0)]
    [InlineData(3, 0.5, -0.0625)]
    [InlineData(1, 1, -0.25)]
    [InlineData(1, 0.5, -0.125)]
    public void Pressure_WhenEscapesAreTimed_CountsACellAsSafeAsTheChasersMovingFirstLeaveIt(
        int owner,
        double pace,
        double expected
    )
    {
        // Arrange - an enemy Raja on 5, of seat 3, which moves after our ally, or of seat 1, which moves before it; it
        // could flee to 4 or 6, but the ally's Pawn on 7 attacks 6, and its Pawn on 2 could cover 4 in one step: so 4
        // is as safe as the dice leave it, the Pawn moving first (the user, 2026-11-27: "the (im)probability should be
        // weighed towards the safety of the square")
        DecisionRequest request = LineRules.Request(
            [],
            (5, LineRules.Raja, new SeatId(owner)),
            (7, LineRules.Pawn, Ally),
            (2, LineRules.Pawn, Ally)
        );
        request = request with { Rules = new LineRules([.. request.LegalActions]) { Pace = pace } };
        Hunting hunting = Hunting.OfLeaders with { Escapes = 1, Timed = true };

        // Act
        double pressure = Pressure(request, hunting);

        // Assert
        Assert.Equal(expected, pressure);
    }

    [Theory]
    [InlineData(false, -0.95)]
    [InlineData(true, -0.35)]
    public void Pressure_WhenTheBoxIsCounted_CountsEachCellTheLeaderCouldWalkTo(bool isWalled, double expected)
    {
        // Arrange - the enemy's Raja on 0: it could walk to any of the 7 cells above; or, its own Pawn on 2, to 1 alone
        DecisionRequest request = LineRules.Request(
            [],
            [(0, LineRules.Raja, LineRules.Enemy), .. isWalled ? [(2, LineRules.Pawn, LineRules.Enemy)] : Nothing]
        );

        // Act
        double pressure = Pressure(request, Hunting.OfLeaders, confines: true);

        // Assert - one escape, 0.25; and 0.1 each cell of the box
        Assert.Equal(expected, pressure, 9);
    }

    [Fact]
    public void Pressure_WhenTheBoxIsCounted_CountsAPieceOfTheTeamsTheLeaderCouldTakeAsNoWall()
    {
        // Arrange - Chaturaji 2027: Red's Raja on a1, Black's Elephant alone on h8, attacking the 8th rank and the h
        // file, not its own cell, which the Raja could walk to from g7
        Chaturaji2027Rules rules = new();
        SeatId black = new(0);
        GameState state = rules.CreateInitialState() with
        {
            Position = Position.Empty
                .Place(new CellId(0), new Piece(new PieceId(1), Chaturaji2027Pieces.Raja, new SeatId(3)))
                .Place(new CellId(63), new Piece(new PieceId(2), Chaturaji2027Pieces.Elephant, black)),
        };
        DecisionRequest request = new(rules, state, black, []);

        // Act
        double pressure = Pressure(request, Hunting.OfLeaders, confines: true);

        // Assert - three escapes, 0.75; and 0.1 each of the 49 cells of the box, h8 among them
        Assert.Equal(-5.65, pressure, 9);
    }

    [Fact]
    public void Pressure_WhenAHeavyIsHuntedWithTheBoxCounted_CountsNoBoxForIt()
    {
        // Arrange - the enemy's Boat alone at the line's end, a heavy piece
        DecisionRequest request = LineRules.Request([], (7, LineRules.Boat, LineRules.Enemy));
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions]) { Heavies = [LineRules.Boat] },
        };

        // Act
        double pressure = Pressure(request, Hunting.OfHeavies, confines: true);

        // Assert - its 7 escapes, as without the box
        Assert.Equal(-1.75, pressure, 9);
    }

    private static readonly SeatId Ally = new(2);

    private static readonly (int, PieceKindId, SeatId)[] Nothing = [];

    [Fact]
    public void Pressure_WhenHeaviesAreHunted_CountsALeaderAtItsShare()
    {
        // Arrange - the enemy's Raja alone at the line's end: one escape, at half its share
        DecisionRequest request = LineRules.Request([], (7, LineRules.Raja, LineRules.Enemy));

        // Act
        double pressure = Pressure(request, Hunting.OfHeavies);

        // Assert
        Assert.Equal(-0.125, pressure);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Pressure_WhenTheApproachIsWeighed_CountsEachStepFromTheTeamsNearestPieceAgainstIt(
        bool hasPieces,
        int steps
    )
    {
        // Arrange - the enemy's Raja at the line's end; our Pawns on 0 and 3, the nearer three steps from standing
        // beside it; or none of ours on the board, nothing to draw near (X3: meandering on a near-empty board)
        DecisionRequest request = LineRules.Request(
            [],
            [
                (7, LineRules.Raja, LineRules.Enemy),
                .. hasPieces ? [(0, LineRules.Pawn, LineRules.Seat), (3, LineRules.Pawn, LineRules.Seat)] : Nothing,
            ]
        );
        Hunting approaching = Hunting.OfLeaders with { Approach = 0.1 };

        // Act
        double pressure = Pressure(request, approaching);

        // Assert - against the same without the approach, a tenth of a point of material for each step
        Assert.Equal(
            Pressure(request, Hunting.OfLeaders) - (0.1 * steps * Endgame.ScaleOf(SageWeights.Default)),
            pressure,
            9
        );
    }

    [Theory]
    [InlineData(4, 2, 1, 3)]
    [InlineData(4, 0, 0, 0)]
    [InlineData(2, 2, 1, 0)]
    public void Pressure_WhenFinishingOffAnEnemyTurnsArePassedOrRepeated_CountsEachAgainstTheTeam(
        int ours,
        int repeated,
        int passes,
        int stalls
    )
    {
        // Arrange - Pawns against one: four, lopsided, with turns repeated and passed; or two, not lopsided
        DecisionRequest request = LineRules.Request(
            [],
            [
                (7, LineRules.Pawn, LineRules.Enemy),
                .. Enumerable.Range(0, ours).Select(cell => (cell, LineRules.Pawn, LineRules.Seat)),
            ]
        );
        request = request with
        {
            State = request.State with { RepeatedTurns = repeated, IdlePasses = passes },
        };

        // Act
        double pressure = Pressure(request);

        // Assert - no leader or heavy to press, so only the stalls count, 0.25 each
        Assert.Equal(-Endgame.PerStall * stalls * Endgame.ScaleOf(SageWeights.Default), pressure, 9);
    }

    [Theory]
    [InlineData(4, 1, true)]
    [InlineData(2, 1, false)]
    [InlineData(3, 1, true)]
    [InlineData(4, 0, false)]
    [InlineData(1, 2, false)]
    public void IsLopsided_WhenTheEnemyHasSoMuchAgainstTheTeam_IsSoOnlyForAQuarterOrLessButSomething(
        int ours,
        int theirs,
        bool expected
    )
    {
        // Arrange - Pawns, all alike: ours from the line's start, theirs from its end; three against one, worth a third
        // as much, but with one move against five (the user, 2026-12-31: "population count and composition, not just
        // piece value")
        DecisionRequest request = LineRules.Request(
            [],
            [
                .. Enumerable.Range(0, ours).Select(cell => (cell, LineRules.Pawn, LineRules.Seat)),
                .. Enumerable.Range(0, theirs).Select(cell => (7 - cell, LineRules.Pawn, LineRules.Enemy)),
            ]
        );

        // Act
        bool isLopsided = Endgame.IsLopsided(request, request.State);

        // Assert
        Assert.Equal(expected, isLopsided);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void IsLopsided_WhenTheEnemyHasOnlyItsKingLeft_IsSoIfTheTeamHasAPieceBesidesItsLeaders(
        bool hasRook,
        bool expected
    )
    {
        // Arrange - Grand Legions' medium board, Yellow retired: Black's Shogi King (65) on b1 and perhaps its Rook
        // (14) on g6, Green's Draughts King (72) on c5, against Red's Western King (70) alone on g2: worth 70 against
        // 151, more than a quarter, and with 8 moves against 29, more than a quarter too; yet a lone King is to be
        // finished off (2027-01-01: Sage shuffled its Rook back and forth for fifty turns there)
        Chaturaji2027Rules rules = Games.GrandLegions.GrandLegionsRules.RulesOf(Games.GrandLegions.QuickGame.Medium);
        GameState start = rules.CreateInitialState();
        Dictionary<int, Piece> leader = start.Position.Occupants
            .Where(occupant => rules.IsLeader(occupant.Value.Kind))
            .ToDictionary(occupant => occupant.Value.Owner.Value, occupant => occupant.Value);
        Position position = Position.Empty
            .Place(new CellId(1), leader[0])
            .Place(new CellId(34), leader[2])
            .Place(new CellId(14), leader[3]);
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(0),
            Retired = start.Retired.Add(new SeatId(1)),
            Position = hasRook
                ? position.Place(
                    new CellId(46),
                    new Piece(new PieceId(999), Games.GrandLegions.GrandLegionsPieces.Rook, new SeatId(0))
                )
                : position,
        };
        DecisionRequest request = new(rules, state, new SeatId(0), rules.LegalActions(state));

        // Act
        bool isLopsided = Endgame.IsLopsided(request, state);

        // Assert
        Assert.Equal(expected, isLopsided);
    }

    [Theory]
    [InlineData(7, 0)]
    [InlineData(9, 1)]
    [InlineData(-1, Endgame.MostMoves + 1)]
    public void MovesTo_ALoneKingInACorner_CountsTheMovesTheNearestPieceNeedsAsItMovesNotAKingsSteps(
        int rook,
        int expected
    )
    {
        // Arrange - Grand Legions' medium board, Yellow retired: Red's Western King alone on h8; Black's Shogi King on
        // a1, seven King's steps off, and perhaps its Rook: on h1, on the King's file, attacking it already; or on b2,
        // six King's steps off, yet a move from attacking it (to b8 or h2). With no Rook, neither Black's King, six
        // moves off, nor Green's Draughts King on c5, which can never jump a piece in the corner, gets there in three
        // (the user, 2027-01-02: bots "always decide to go nowhere rather than make a detour or open a path")
        Chaturaji2027Rules rules = Games.GrandLegions.GrandLegionsRules.RulesOf(Games.GrandLegions.QuickGame.Medium);
        GameState start = rules.CreateInitialState();
        Dictionary<int, Piece> leader = start.Position.Occupants
            .Where(occupant => rules.IsLeader(occupant.Value.Kind))
            .ToDictionary(occupant => occupant.Value.Owner.Value, occupant => occupant.Value);
        Position position = Position.Empty
            .Place(new CellId(0), leader[0])
            .Place(new CellId(34), leader[2])
            .Place(new CellId(63), leader[3]);
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(0),
            Retired = start.Retired.Add(new SeatId(1)),
            Position = rook < 0
                ? position
                : position.Place(
                    new CellId(rook),
                    new Piece(new PieceId(999), Games.GrandLegions.GrandLegionsPieces.Rook, new SeatId(0))
                ),
        };
        DecisionRequest request = new(rules, state, new SeatId(0), rules.LegalActions(state));

        // Act
        int moves = Endgame.MovesTo(request, state, new CellId(63));

        // Assert
        Assert.Equal(expected, moves);
    }

    [Theory]
    [InlineData(false, 4, false)]
    [InlineData(true, 4, true)]
    [InlineData(true, 2, false)]
    public void Pressure_WhenFinishingAnEnemyNearlyGone_PressesEvenItsLightPiecesOnlyIfLopsided(
        bool finishes,
        int ours,
        bool isPressed
    )
    {
        // Arrange - the enemy's last Pawn, no leader nor heavy, at the line's end; ours from its start (the user's
        // report da258131, 2026-12-26: "The intelligent bots don't know how to play end games or otherwise finish off
        // their opponents")
        DecisionRequest request = LineRules.Request(
            [],
            [
                (7, LineRules.Pawn, LineRules.Enemy),
                .. Enumerable.Range(0, ours).Select(cell => (cell, LineRules.Pawn, LineRules.Seat)),
            ]
        );

        // Act
        double pressure = Pressure(request, Hunting.OfLeaders with { Finishes = finishes });

        // Assert - pressed, its escapes and the steps to it count against the team
        Assert.Equal(isPressed, pressure < 0);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(2, false)]
    public void ValueOf_WhenFinishingOffTheEndgame_JudgesItAsAnEndgameOnlyIfAnEnemyIsNearlyGone(int ours, bool differs)
    {
        // Arrange - four Pawns against one, too many on the line for an endgame, but lopsided; or two, not
        DecisionRequest request = LineRules.Request(
            [],
            [
                (7, LineRules.Pawn, LineRules.Enemy),
                .. Enumerable.Range(0, ours).Select(cell => (cell, LineRules.Pawn, LineRules.Seat)),
            ]
        );
        // (Sage finishes by default since 2027-01-02: without it, its Rook trailed a lone King for eighty turns)
        SageWeights unfinishing = SageWeights.Default with
        {
            Hunting = SageWeights.Default.Hunting with { Finishes = false },
        };

        // Act
        double finished = Appraisal.ValueOf(request, request.State, SageWeights.Default);
        double judged = Appraisal.ValueOf(request, request.State, unfinishing);

        // Assert
        Assert.Equal(differs, Math.Abs(judged - finished) > 1e-9);
    }

    [Theory]
    [InlineData(10, 0, 0)]
    [InlineData(10, 20, 0)]
    [InlineData(10, 30, 0.25)]
    [InlineData(10, 40, 1)]
    [InlineData(10, 80, 1)]
    [InlineData(null, 40, 0)]
    public void ClockOf_WhenSoManyTurnsHavePassedWithNoPieceTaken_IsTheSquareOfTheSecondHalfGone(
        int? rounds,
        int turns,
        double expected
    )
    {
        // Arrange - four seats playing, so that ten rounds are forty turns
        DecisionRequest request = Quiet(rounds, turns, lead: 0);

        // Act
        double clock = Endgame.ClockOf(request, request.State);

        // Assert
        Assert.Equal(expected, clock, 9);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(-5, false)]
    public void ValueOf_WhenTheQuietRoundsRunOut_CountsTheLeadOnPointsMore(int lead, bool isBetter)
    {
        // Arrange - the same position, the game about to end on points, or not
        DecisionRequest fresh = Quiet(10, 0, lead);
        DecisionRequest late = Quiet(10, 36, lead);

        // Act
        double early = Appraisal.ValueOf(fresh, fresh.State, SageWeights.Default);
        double ending = Appraisal.ValueOf(late, late.State, SageWeights.Default);

        // Assert
        Assert.Equal(isBetter, ending > early);
    }

    /// <summary>
    /// A Pawn each on the line, the team <paramref name="lead"/> points ahead, <paramref name="turns"/> turns gone with
    /// no piece taken of the <paramref name="rounds"/> rounds that may.
    /// </summary>
    private static DecisionRequest Quiet(int? rounds, int turns, int lead)
    {
        DecisionRequest request = LineRules.Request(
            [],
            (0, LineRules.Pawn, LineRules.Seat),
            (7, LineRules.Pawn, LineRules.Enemy)
        );
        return request with
        {
            Rules = new LineRules([.. request.LegalActions]) { QuietRounds = rounds },
            State = request.State with
            {
                TurnsSinceCapture = turns,
                Scores = ImmutableDictionary<SeatId, int>.Empty.Add(LineRules.Seat, lead),
            },
        };
    }

    private static double Pressure(DecisionRequest request) => Pressure(request, Hunting.OfLeaders);

    /// <summary>
    /// The pressure, the box a leader is shut in left out, unless counted (<see cref="Hunting.Confines"/>).
    /// </summary>
    private static double Pressure(DecisionRequest request, Hunting hunting, bool confines = false) =>
        Endgame.Pressure(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: true),
            Endgame.ScaleOf(SageWeights.Default),
            confines ? hunting : hunting with { Confines = 0 }
        );

    /// <summary>The request, its line counted as a board of <paramref name="cells"/> cells.</summary>
    private static DecisionRequest OnBoardOf(int cells, DecisionRequest request) =>
        request with
        {
            Rules = new LineRules([.. request.LegalActions]) { Topology = new LineTopology(cells) },
        };
}
