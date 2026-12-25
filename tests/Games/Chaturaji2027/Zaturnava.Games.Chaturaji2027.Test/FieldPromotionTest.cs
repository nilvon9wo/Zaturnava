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
/// Promotion in the field, in a variant where a piece two turns on an enemy throne may become a Raja there, and a
/// Pawn has its own promotion, into an Elephant, in the far two rows.
/// </summary>
public sealed class FieldPromotionTest
{
    private const int Turns = 2;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Red = new(1);

    private static readonly Chaturaji2027Variant Promoting = Chaturaji2027Variant.Standard with
    {
        FieldPromotion = new FieldPromotion(Chaturaji2027Pieces.Raja, Turns),
        OwnPromotions = ImmutableDictionary<PieceKindId, OwnPromotion>.Empty.Add(
            Chaturaji2027Pieces.Pawn,
            new OwnPromotion([Chaturaji2027Pieces.Elephant], 2)
        ),
    };

    private readonly Chaturaji2027Rules _rules = new(
        DiceProfile.WeightedSixSided,
        Chaturaji2027Rules.DefaultIdleRounds,
        PawnPromotion.OtherArmies,
        variant: Promoting
    );

    private CellId RedThrone => this._rules.Thrones[Red];

    [Theory]
    [InlineData(Turns - 1, false)]
    [InlineData(Turns, true)]
    public void LegalActions_WhenAPieceHasStoodOnAnEnemyThrone_OffersTheLeaderOnlyOnceItHasStoodLongEnough(
        int turns,
        bool isOffered
    )
    {
        // Arrange - Black's Boat on Red's throne
        GameState state = this.BlackDeciding(this.RedThrone, Chaturaji2027Pieces.Boat, turns);

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        PromoteOwnAction promotion = new(Black, this.RedThrone, Chaturaji2027Pieces.Raja);
        Assert.Equal(isOffered, actions.Contains(promotion));
    }

    [Theory]
    [InlineData(Turns, true, Turns)]
    [InlineData(Turns - 1, false, 0)]
    public void Apply_WhenAPieceThatStoodItsTurnsStepsOffTheThrone_KeepsItsPromotion(
        int stood,
        bool isOffered,
        int kept
    )
    {
        // Arrange - Black's Boat, having stood its turns on Red's throne, or a turn short, stepped off it to e4
        // (Stated 2026-12-22, open question Q4: "the promotion option should be kept even if/as/when the piece steps
        // off the throne as long as it qualified before it stepped off"); Black's turn ends
        CellId off = new((3 * 8) + 4);
        GameState state = this.BlackDeciding(off, Chaturaji2027Pieces.Boat, stood);
        GameState passed = this._rules.Apply(state, new PassAction(Black)).State;
        GameState again = passed with { DecidingSeat = Black, AwaitedDice = null, Dice = [] };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(again);

        // Assert - kept, not counted on, off the throne
        Assert.Equal(
            (kept, isOffered),
            (
                passed.ThroneTenure.GetValueOrDefault(new PieceId(1)),
                actions.Contains(new PromoteOwnAction(Black, off, Chaturaji2027Pieces.Raja))
            )
        );
    }

    [Theory]
    [InlineData(Turns, Turns)]
    [InlineData(Turns - 1, 0)]
    public void Apply_WhenAPieceThatStoodItsTurnsIsTaken_KeepsThemWhileHeld(
        int stood,
        int kept
    )
    {
        // Arrange - Black's Boat, having stood its turns on Red's throne, or a turn short, held by Red (open question
        // Q4, answered 2026-12-23: the opportunity "reflects the piece's experience"); Black's turn ends
        Piece boat = new(new PieceId(3), Chaturaji2027Pieces.Boat, Black);
        GameState state = this.BlackDeciding(new CellId(0), Chaturaji2027Pieces.Pawn, 0) with
        {
            Prisoners = [new Prisoner(boat, Red)],
            ThroneTenure = [new(boat.Id, stood)],
        };

        // Act
        GameState passed = this._rules.Apply(state, new PassAction(Black)).State;

        // Assert
        Assert.Equal(kept, passed.ThroneTenure.GetValueOrDefault(boat.Id));
    }

    [Fact]
    public void Apply_WhenAPiecePromotedInTheFieldStandsAnywhere_IsNotOfferedThePromotionAgain()
    {
        // Arrange - a Raja, what the field promotes into, its turns counted, off any throne
        CellId off = new((3 * 8) + 4);
        GameState state = this.BlackDeciding(off, Chaturaji2027Pieces.Raja, Turns);

        // Act
        GameState passed = this._rules.Apply(state, new PassAction(Black)).State;

        // Assert
        Assert.Equal(0, passed.ThroneTenure.GetValueOrDefault(new PieceId(1)));
    }

    [Fact]
    public void LegalActions_WhenThePiecesSeatHasRetired_OffersNoFieldPromotion()
    {
        // Arrange
        GameState state = this.BlackDeciding(this.RedThrone, Chaturaji2027Pieces.Boat, Turns) with
        {
            Retired = [Black],
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.DoesNotContain(actions, action => action is PromoteOwnAction);
    }

    [Theory]
    [InlineData("boat", "red", Turns + 1)]
    [InlineData("boat", "black", Turns + 1)]
    [InlineData("raja", "red", 0)]
    public void Apply_WhenATurnPasses_CountsATurnMoreOnlyForAPieceNotALeaderOnAThrone(
        string kind,
        string throne,
        int counted
    )
    {
        // Arrange - Black's piece on a throne, Red's an enemy's or Black's own, some turns there already
        CellId cell = this._rules.Thrones[throne == "red" ? Red : Black];
        GameState state = this.BlackDeciding(cell, new PieceKindId(kind), Turns);

        // Act
        GameState passed = this._rules.Apply(state, new PassAction(Black)).State;

        // Assert
        Assert.Equal(counted, passed.ThroneTenure.GetValueOrDefault(new PieceId(1)));
    }

    [Fact]
    public void Apply_WhenAnotherArmysTurnPasses_CountsNoTurnMoreForAPieceOnAnEnemysThrone()
    {
        // Arrange - Green's Boat, Black's ally's, on Red's throne some turns already; Black's turn
        Piece boat = new(new PieceId(3), Chaturaji2027Pieces.Boat, new SeatId(2));
        GameState state = this.BlackDeciding(new CellId(0), Chaturaji2027Pieces.Pawn, 0) with
        {
            ThroneTenure = [new(boat.Id, Turns)],
        };
        GameState placed = state with { Position = state.Position.Place(this.RedThrone, boat) };

        // Act
        GameState passed = this._rules.Apply(placed, new PassAction(Black)).State;

        // Assert - only its own army's turns count (Stated 2026-11-25)
        Assert.Equal(Turns, passed.ThroneTenure.GetValueOrDefault(boat.Id));
    }

    [Fact]
    public void Apply_WhenAPieceIsPromotedInTheField_BecomesTheLeaderAndScoresAsOneEnteringTheThrone()
    {
        // Arrange
        GameState state = this.BlackDeciding(this.RedThrone, Chaturaji2027Pieces.Boat, Turns);

        // Act
        Transition promoted = this._rules.Apply(
            state,
            new PromoteOwnAction(Black, this.RedThrone, Chaturaji2027Pieces.Raja)
        );

        // Assert
        Piece raja = new(new PieceId(1), Chaturaji2027Pieces.Raja, Black);
        Assert.Equal(
            (raja, new ThroneEntered(raja, Red, Promoting.Scoring.ThroneEntryBonus)),
            (promoted.State.Position.PieceAt(this.RedThrone), promoted.Events.OfType<ThroneEntered>().Single())
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Apply_WhenAPieceIsPromotedInTheFieldOnItsOwnOrAnAllysThrone_BecomesTheLeaderAndScoresNothing(int seat)
    {
        // Arrange - Black's Boat on Black's own throne, or on Green's, its ally's
        CellId throne = this._rules.Thrones[new SeatId(seat)];
        GameState state = this.BlackDeciding(throne, Chaturaji2027Pieces.Boat, Turns);

        // Act
        Transition promoted = this._rules.Apply(state, new PromoteOwnAction(Black, throne, Chaturaji2027Pieces.Raja));

        // Assert - any throne earns it (the user, 2026-12-03); only an enemy's scores
        Piece raja = new(new PieceId(1), Chaturaji2027Pieces.Raja, Black);
        Assert.Equal(
            (raja, state.Scores[Black], false),
            (
                promoted.State.Position.PieceAt(throne),
                promoted.State.Scores[Black],
                promoted.Events.OfType<ThroneEntered>().Any()
            )
        );
    }

    [Theory]
    [InlineData("horse", "raja", true)]
    [InlineData("boat", "elephant", false)]
    public void Apply_WhenTheRulesPromoteOthelloPiecesApart_PromotesAConverterIntoItsOwnKind(
        string kind,
        string into,
        bool isLeader
    )
    {
        // Arrange - a variant where the Horse converts, and a converter is promoted in the field into the Raja, the
        // leader, as a Witness is into the Evangelist (the user, 2026-12-25), any other piece into an Elephant; Black's
        // piece on Red's throne
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Promoting with
            {
                Converters = [Chaturaji2027Pieces.Horse],
                FieldPromotion = new FieldPromotion(Chaturaji2027Pieces.Elephant, Turns)
                {
                    ConvertersInto = Chaturaji2027Pieces.Raja,
                },
            }
        );
        CellId throne = rules.Thrones[Red];
        GameState state = rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Position = Position.Empty
                .Place(new CellId(36), new Piece(new PieceId(2), Chaturaji2027Pieces.Pawn, Red))
                .Place(throne, new Piece(new PieceId(1), new PieceKindId(kind), Black)),
            ThroneTenure = [new(new PieceId(1), Turns)],
        };
        PromoteOwnAction promotion = new(Black, throne, new PieceKindId(into));

        // Act
        PromoteOwnAction offered = rules.LegalActions(state).OfType<PromoteOwnAction>().Single();
        Transition promoted = rules.Apply(state, promotion);

        // Assert - offered alone; a leader scores as one entering the throne
        Assert.Equal(
            (promotion, isLeader),
            (offered, promoted.Events.OfType<ThroneEntered>().Any())
        );
    }

    [Fact]
    public void Apply_WhenAPieceIsPromotedByItsOwnPromotionWhereTheFieldPromotes_ScoresNothingForIt()
    {
        // Arrange - Black's Pawn a row short of the far edge, its own promotion's row
        CellId cell = new((6 * 8) + 2);
        GameState state = this.BlackDeciding(cell, Chaturaji2027Pieces.Pawn, 0);

        // Act
        Transition promoted = this._rules.Apply(state, new PromoteOwnAction(Black, cell, Chaturaji2027Pieces.Elephant));

        // Assert
        Assert.Equal(
            (state.Scores[Black], false),
            (promoted.State.Scores[Black], promoted.Events.OfType<ThroneEntered>().Any())
        );
    }

    /// <summary>
    /// Black to decide, at the start of its turn, with a piece of <paramref name="kind"/> on <paramref name="cell"/>,
    /// there <paramref name="turns"/> turns, and a Pawn of Red's on e5, so that the game goes on.
    /// </summary>
    private GameState BlackDeciding(CellId cell, PieceKindId kind, int turns) =>
        this._rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Position = Position.Empty
                .Place(new CellId(36), new Piece(new PieceId(2), Chaturaji2027Pieces.Pawn, Red))
                .Place(cell, new Piece(new PieceId(1), kind, Black)),
            ThroneTenure = [new(new PieceId(1), turns)],
        };
}
