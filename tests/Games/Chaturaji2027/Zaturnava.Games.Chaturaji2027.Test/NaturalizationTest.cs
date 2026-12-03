using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

/// <summary>
/// Naturalization (the user, 2026-12-03), in a variant whose kingdoms are two squares each, a1 and b1 as Black sees
/// its own, and where a piece two turns in a row in an ally's kingdom may petition to become the ally's.
/// </summary>
public sealed class NaturalizationTest
{
    private const int Turns = 2;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);

    /// <summary>A square of Green's kingdom, Black's a1 turned half way round the board: h8.</summary>
    private static readonly CellId InGreens = new(63);

    /// <summary>A square of Black's own kingdom: b1.</summary>
    private static readonly CellId InOwn = new(1);

    /// <summary>A square of no one's kingdom: e4.</summary>
    private static readonly CellId Outside = new(28);

    private static readonly Drafting Kingdoms = new(
        6,
        [new ArmySquare(0, 0), new ArmySquare(1, 0)],
        (_, _) => [Chaturaji2027Pieces.Pawn, Chaturaji2027Pieces.Boat],
        fill => new ArmyFilled([], fill.Throne ?? new ArmySquare(0, 0))
    );

    private readonly Chaturaji2027Rules _rules = new(
        DiceProfile.WeightedSixSided,
        Chaturaji2027Rules.DefaultIdleRounds,
        PawnPromotion.OtherArmies,
        variant: Chaturaji2027Variant.Standard with
        {
            Drafting = Kingdoms,
            Naturalization = new Naturalization(Turns),
        }
    );

    [Theory]
    [InlineData(Turns - 1, false)]
    [InlineData(Turns, true)]
    public void LegalActions_WhenAPieceHasStoodInAnAllysKingdom_OffersAPetitionOnlyOnceItHasStoodLongEnough(
        int turns,
        bool isOffered
    )
    {
        // Arrange - Black's Boat in Green's kingdom
        GameState state = this.BlackDeciding(InGreens, Chaturaji2027Pieces.Boat, turns);

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(isOffered, actions.Contains(new PetitionAction(Black, InGreens)));
    }

    [Theory]
    [InlineData("retired")]
    [InlineData("resigned")]
    [InlineData("refused")]
    [InlineData("regent")]
    [InlineData("own retired")]
    public void LegalActions_WhenTheAllyCannotAnswerOrHasRefusedThisTurn_OffersNoPetition(string why)
    {
        // Arrange - Black's Boat long enough in Green's kingdom; or Black acting for Green, or retired itself
        GameState state = this.BlackDeciding(InGreens, Chaturaji2027Pieces.Boat, Turns);
        GameState barred = why switch
        {
            "retired" => state with { Retired = [Green] },
            "resigned" => state with { Resigned = [Green] },
            "regent" => state with { ActingFor = Green },
            "own retired" => state with { Retired = [Black] },
            _ => state with { PetitionRefusedOn = [new(new PieceId(1), state.TurnNumber)] },
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(barred);

        // Assert
        Assert.DoesNotContain(actions, action => action is PetitionAction);
    }

    [Theory]
    [InlineData("boat", 63, Turns + 1)]
    [InlineData("boat", 1, 0)]
    [InlineData("boat", 28, 0)]
    [InlineData("raja", 63, 0)]
    public void Apply_WhenATurnPasses_CountsATurnMoreOnlyForAPieceNotALeaderInAnAllysKingdom(
        string kind,
        int cell,
        int counted
    )
    {
        // Arrange - Black's piece in Green's kingdom, its own, or no one's, some turns counted already
        GameState state = this.BlackDeciding(new CellId(cell), new PieceKindId(kind), Turns);

        // Act
        GameState passed = this._rules.Apply(state, new PassAction(Black)).State;

        // Assert - anywhere else, the count starts again
        Assert.Equal(counted, passed.KingdomTenure.GetValueOrDefault(new PieceId(1)));
    }

    [Fact]
    public void Apply_WhenAPetitionIsMade_WaitsOnTheAllysAnswerAloneTimed()
    {
        // Arrange
        GameState state = this.BlackDeciding(InGreens, Chaturaji2027Pieces.Boat, Turns);

        // Act
        Transition petitioned = this._rules.Apply(state, new PetitionAction(Black, InGreens));

        // Assert - Green answers, or refuses once its time is up; no one may propose ending the game, nor take a
        // chance out of turn, meanwhile
        GameState waiting = petitioned.State;
        Assert.Equal(
            [new AnswerPetitionAction(Green, true), new AnswerPetitionAction(Green, false)],
            this._rules.LegalActions(waiting)
        );
        Assert.Empty(this._rules.ChancesOf(waiting, Yellow));
        Assert.Equal(
            (
                (SeatId?)Green,
                (DecisionTimer?)new DecisionTimer("petition-answer", new AnswerPetitionAction(Green, false)),
                false,
                typeof(PetitionMade)
            ),
            (
                waiting.DecidingSeat,
                this._rules.TimerOf(waiting),
                this._rules.MayProposeEnd(waiting, Yellow),
                Assert.Single(petitioned.Events).GetType()
            )
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_WhenThePetitionIsAnswered_MakesThePieceTheAllysOnlyIfItAgreesAndHandsTheTurnBack(bool agrees)
    {
        // Arrange
        GameState state = this.BlackDeciding(InGreens, Chaturaji2027Pieces.Boat, Turns);
        GameState waiting = this._rules.Apply(state, new PetitionAction(Black, InGreens)).State;

        // Act
        Transition answered = this._rules.Apply(waiting, new AnswerPetitionAction(Green, agrees));

        // Assert - refused, it may not ask again this turn
        GameState after = answered.State;
        Assert.Equal(
            (
                (SeatId?)Black,
                (Piece?)new Piece(new PieceId(1), Chaturaji2027Pieces.Boat, agrees ? Green : Black),
                agrees ? 0 : Turns,
                false,
                agrees ? typeof(PieceNaturalized) : typeof(PetitionRefused)
            ),
            (
                after.DecidingSeat,
                after.Position.PieceAt(InGreens),
                after.KingdomTenure.GetValueOrDefault(new PieceId(1)),
                this._rules.LegalActions(after).Any(action => action is PetitionAction),
                Assert.Single(answered.Events).GetType()
            )
        );
    }

    /// <summary>
    /// Black to decide, at the start of its turn, with a piece of <paramref name="kind"/> on <paramref name="cell"/>,
    /// counted <paramref name="turns"/> turns in an ally's kingdom, and each other seat's Raja on the board.
    /// </summary>
    private GameState BlackDeciding(CellId cell, PieceKindId kind, int turns) =>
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
                .Place(cell, new Piece(new PieceId(1), kind, Black)),
            KingdomTenure = [new(new PieceId(1), turns)],
        };
}
