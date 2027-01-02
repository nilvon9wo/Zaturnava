using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

/// <summary>
/// Defection (the user, 2026-12-03), in a variant whose kingdoms are two squares each, a1 and b1 as Black sees its
/// own, and where a piece three turns in a row in an enemy's kingdom, taking nothing, may defect to that enemy.
/// </summary>
public sealed class DefectionTest
{
    private const int Turns = 3;
    private const int BoatDie = 1;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly PieceId Defector = new(1);

    /// <summary>A square of Yellow's kingdom, Black's a1 turned a quarter of the way round the board: a8.</summary>
    private static readonly CellId InYellows = new(56);

    private static readonly Drafting Kingdoms = new(
        6,
        [new ArmySquare(0, 0), new ArmySquare(1, 0)],
        _ => [Chaturaji2027Pieces.Pawn, Chaturaji2027Pieces.Boat],
        fill => new ArmyFilled([], fill.Throne ?? new ArmySquare(0, 0))
    );

    private readonly Chaturaji2027Rules _rules = new(
        DiceProfile.WeightedSixSided,
        Chaturaji2027Rules.DefaultIdleRounds,
        PawnPromotion.OtherArmies,
        variant: Chaturaji2027Variant.Standard with
        {
            Drafting = Kingdoms,
            Defecting = new Defecting(Turns),
        }
    );

    [Theory]
    [InlineData(true, 56, Turns, 1)]
    [InlineData(true, 28, Turns, null)]
    [InlineData(false, 56, null, null)]
    public void DefectionTurnsAndHostOf_WhenPiecesMayDefectOrNot_SayHowLongAndInWhoseKingdom(
        bool mayDefect,
        int cell,
        int? turns,
        int? host
    )
    {
        // Arrange - Black's Boat in Yellow's kingdom, or in no one's; under rules that let it defect, or Standard's
        Chaturaji2027Rules rules = mayDefect ? this._rules : new Chaturaji2027Rules();
        GameState state = this.BlackDeciding(InYellows, Chaturaji2027Pieces.Boat, Yellow, 0);
        Piece boat = state.Position.PieceAt(InYellows)!;

        // Act
        (int? Turns, SeatId? Host) defection =
            (rules.DefectionTurns, rules.DefectionHostOf(state, new CellId(cell), boat));

        // Assert
        Assert.Equal((turns, host is { } seat ? new SeatId(seat) : null), defection);
    }

    [Theory]
    [InlineData(56, 0, 2)]
    [InlineData(56, 1, 1)]
    [InlineData(56, 2, null)]
    [InlineData(28, 1, null)]
    public void Apply_WhenATurnPasses_WarnsOfADefectionOnlyAtAQuarterOfTheStayAndOnItsLastTurn(
        int cell,
        int counted,
        int? warned
    )
    {
        // Arrange - Black's Boat in Yellow's kingdom, or in no one's, counted to 0, 1 or 2 of the 3 turns it may stand
        // there: a quarter of 3 is less than 2 turns, so it is told at 2 left, and at 1 (the user, 2026-12-24: "the log
        // should also include warning when pieces might defect soon, but don't spam the log with notifications")
        GameState state = this.BlackDeciding(new CellId(cell), Chaturaji2027Pieces.Boat, Yellow, counted);

        // Act
        Transition passed = this._rules.Apply(state, new PassAction(Black));

        // Assert
        Assert.Equal(
            warned is { } left
                ? [new DefectionWarned(state.Position.PieceAt(new CellId(cell))!, new CellId(cell), Yellow, left)]
                : [],
            passed.Events.OfType<DefectionWarned>()
        );
    }

    [Theory]
    [InlineData("boat", 56, 1, Turns - 1)]
    [InlineData("boat", 7, 1, 1)]
    [InlineData("boat", 63, 1, 0)]
    [InlineData("boat", 28, 1, 0)]
    [InlineData("raja", 48, 1, Turns - 1)]
    [InlineData("raja", 56, 1, 0)]
    public void Apply_WhenATurnPasses_CountsATurnMoreOnlyForAPieceInTheSameEnemysKingdom(
        string kind,
        int cell,
        int countedIn,
        int counted
    )
    {
        // Arrange - Black's piece in Yellow's kingdom, Red's, an ally's, or no one's, counted a turn short of defecting
        // in Yellow's kingdom
        GameState state = this.BlackDeciding(new CellId(cell), new PieceKindId(kind), new SeatId(countedIn), Turns - 2);

        // Act
        GameState passed = this._rules.Apply(state, new PassAction(Black)).State;

        // Assert - anywhere else, the count starts again; in another enemy's kingdom, from nothing
        Assert.Equal(
            (counted, (Defection?)null),
            (passed.EnemyKingdomStay.GetValueOrDefault(Defector)?.Turns ?? 0, passed.Defection)
        );
    }

    [Theory]
    [InlineData(56, 0)]
    [InlineData(20, Turns - 1)]
    public void Apply_WhenATurnPassesWithALeaderOfTheTeamOnAnEnemysThrone_CountsNoneOfItsPieces(
        int leaderAt,
        int counted
    )
    {
        // Arrange - Black's Boat on a7, in Yellow's kingdom, a turn short of defecting, Black's Raja on Yellow's throne
        // a8, or at home (the user, 2027-01-02: a leader on an enemy throne stops and resets the count of the player's
        // and allies' pieces, the count restarting once it leaves)
        GameState state = this.BlackDeciding(new CellId(48), Chaturaji2027Pieces.Boat, Yellow, Turns - 2);
        state = state with { Position = state.Position.Relocate(new CellId(20), new CellId(leaderAt)) };

        // Act
        GameState passed = this._rules.Apply(state, new PassAction(Black)).State;

        // Assert
        Assert.Equal(counted, passed.EnemyKingdomStay.GetValueOrDefault(Defector)?.Turns ?? 0);
    }

    [Fact]
    public void Apply_WhenAPieceHasStoodLongEnoughInAnEnemysKingdom_WaitsOnTheEnemysAnswerAloneTimed()
    {
        // Arrange - Black's Boat a turn short of defecting to Yellow
        GameState state = this.BlackDeciding(InYellows, Chaturaji2027Pieces.Boat, Yellow, Turns - 1);

        // Act
        Transition passed = this._rules.Apply(state, new PassAction(Black));

        // Assert - Yellow answers, or turns it away once its time is up; no one may propose ending the game, nor
        // take a chance out of turn, meanwhile
        GameState waiting = passed.State;
        Assert.Equal(
            [new AnswerDefectionAction(Yellow, true), new AnswerDefectionAction(Yellow, false)],
            this._rules.LegalActions(waiting)
        );
        Assert.Empty(this._rules.ChancesOf(waiting, Green));
        Assert.Equal(
            (
                (SeatId?)Yellow,
                (DecisionTimer?)new DecisionTimer("defection-answer", new AnswerDefectionAction(Yellow, false)),
                false,
                true
            ),
            (
                waiting.DecidingSeat,
                this._rules.TimerOf(waiting),
                this._rules.MayProposeEnd(waiting, Green),
                passed.Events.OfType<DefectionOffered>().Any()
            )
        );
    }

    [Theory]
    [InlineData("retired")]
    [InlineData("resigned")]
    public void Apply_WhenTheEnemyCannotAnswer_AsksNothing(string why)
    {
        // Arrange - Black's Boat a turn short of defecting to Yellow, which no longer plays
        GameState state = this.BlackDeciding(InYellows, Chaturaji2027Pieces.Boat, Yellow, Turns - 1);
        GameState barred = why == "retired" ? state with { Retired = [Yellow] } : state with { Resigned = [Yellow] };

        // Act
        GameState passed = this._rules.Apply(barred, new PassAction(Black)).State;

        // Assert
        Assert.Null(passed.Defection);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_WhenTheDefectionIsAnswered_MakesThePieceTheEnemysOnlyIfItAgreesAndGoesOnWithTheTurn(bool agrees)
    {
        // Arrange
        GameState state = this.BlackDeciding(InYellows, Chaturaji2027Pieces.Boat, Yellow, Turns - 1);
        GameState waiting = this._rules.Apply(state, new PassAction(Black)).State;

        // Act
        Transition answered = this._rules.Apply(waiting, new AnswerDefectionAction(Yellow, agrees));

        // Assert - turned away, its count starts again from nothing
        GameState after = answered.State;
        Assert.Equal(
            (
                (SeatId?)Yellow,
                (Piece?)new Piece(Defector, Chaturaji2027Pieces.Boat, agrees ? Yellow : Black),
                agrees ? null : new KingdomStay(Yellow, 0),
                (Defection?)null,
                agrees ? typeof(PieceDefected) : typeof(DefectionRefused)
            ),
            (
                after.DecidingSeat,
                after.Position.PieceAt(InYellows),
                after.EnemyKingdomStay.GetValueOrDefault(Defector),
                after.Defection,
                Assert.Single(answered.Events).GetType()
            )
        );
    }

    [Fact]
    public void Apply_WhenADefectionIsTakenIn_BilletsThePieceWhereItDefected()
    {
        // Arrange - the user's report of 2026-12-22, 83f9b455: "If a piece defects, is captured, and then returns or
        // escapes, it should return to the square it was standing on when it defected in its new kingdom"
        GameState state = this.BlackDeciding(InYellows, Chaturaji2027Pieces.Boat, Yellow, Turns - 1);
        GameState waiting = this._rules.Apply(state, new PassAction(Black)).State;

        // Act
        GameState after = this._rules.Apply(waiting, new AnswerDefectionAction(Yellow, true)).State;

        // Assert
        Assert.Equal(InYellows, after.Billets.GetValueOrDefault(Defector));
    }

    [Theory]
    [InlineData(28, "48,56")]
    [InlineData(56, "56")]
    public void LegalActions_WhenAPieceThatChangedSidesMayEscape_LandsItOnlyInItsNewArmysKingdom(
        int billet,
        string lands
    )
    {
        // Arrange - Black's Boat, now Yellow's, billeted on e4, in no one's kingdom, or a8, in Yellow's; Black holds
        // it, and Yellow rolls doubles that move Boats (the user's reports of 2026-12-21 and 2026-12-22, 38e3ee80 and
        // 83f9b455: "Any piece which ever returns or escapes, should always return or escape to the kingdom it now
        // belongs to, even if it has been hired, converted, or defected")
        Piece yellows = new(Defector, Chaturaji2027Pieces.Boat, Yellow);
        GameState start = this.BlackDeciding(new CellId(63), Chaturaji2027Pieces.Pawn, Yellow, 0);
        GameState state = start with
        {
            DecidingSeat = Yellow,
            Dice = [BoatDie, BoatDie],
            Position = new Position(start.Position.Occupants.Remove(new CellId(63))),
            Prisoners = [new Prisoner(yellows, Black)],
            Billets = ImmutableDictionary<PieceId, CellId>.Empty.Add(Defector, new CellId(billet)),
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert - out of its kingdom, to the free squares of it nearest its billet, a7 and a8 four steps from e4
        Assert.Equal(
            lands,
            string.Join(",", actions.OfType<EscapeAction>().Select(escape => escape.Home.Value).Order())
        );
    }

    [Fact]
    public void Apply_WhenThePieceTakesAnother_StartsItsCountAgain()
    {
        // Arrange - Black's Boat in Yellow's kingdom, Yellow's Pawns wherever it might land, every die to use
        GameState start = this.BlackDeciding(InYellows, Chaturaji2027Pieces.Boat, Yellow, Turns - 1);
        Position crowded = Enumerable.Range(0, 64)
            .Select(cell => new CellId(cell))
            .Where(cell => start.Position.PieceAt(cell) is null)
            .Aggregate(
                start.Position,
                (position, cell) => position.Place(
                    cell,
                    new Piece(new PieceId(100 + cell.Value), Chaturaji2027Pieces.Pawn, Yellow)
                )
            );
        GameState state = start with { Position = crowded, Dice = [1, 2, 3, 4, 5, 6] };
        MoveAction capture = this._rules.LegalActions(state)
            .OfType<MoveAction>()
            .First(move => move.From == InYellows);

        // Act
        GameState after = this._rules.Apply(state, capture).State;

        // Assert
        Assert.Null(after.EnemyKingdomStay.GetValueOrDefault(Defector));
    }

    /// <summary>
    /// Black to decide, at the start of its turn, with a piece of <paramref name="kind"/> on <paramref name="cell"/>,
    /// counted <paramref name="turns"/> turns in <paramref name="host"/>'s kingdom, and each seat's Raja on the board.
    /// </summary>
    private GameState BlackDeciding(CellId cell, PieceKindId kind, SeatId host, int turns) =>
        this._rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Position = Position.Empty
                .Place(new CellId(36), new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, Yellow))
                .Place(new CellId(44), new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Green))
                .Place(new CellId(52), new Piece(new PieceId(4), Chaturaji2027Pieces.Raja, new SeatId(3)))
                .Place(new CellId(20), new Piece(new PieceId(5), Chaturaji2027Pieces.Raja, Black))
                .Place(cell, new Piece(Defector, kind, Black)),
            EnemyKingdomStay = ImmutableDictionary<PieceId, KingdomStay>.Empty
                .Add(Defector, new KingdomStay(host, turns)),
            Thrones = ImmutableDictionary<SeatId, CellId>.Empty
                .Add(Black, new CellId(0))
                .Add(Yellow, InYellows)
                .Add(Green, new CellId(63))
                .Add(new SeatId(3), new CellId(7)),
        };
}
