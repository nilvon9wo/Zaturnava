using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

/// <summary>
/// A piece's own promotion, in a variant where a Pawn may become an Elephant or a Boat in the far two rows, and a
/// Horse an Elephant on the last row, and an Elephant a Boat on the a-file.
/// </summary>
public sealed class OwnPromotionTest
{
    private static readonly SeatId Black = new(0);

    private static readonly Chaturaji2027Variant Promoting = Chaturaji2027Variant.Standard with
    {
        OwnPromotions = ImmutableDictionary<PieceKindId, OwnPromotion>.Empty
            .Add(
                Chaturaji2027Pieces.Pawn,
                new OwnPromotion([Chaturaji2027Pieces.Elephant, Chaturaji2027Pieces.Boat], 2)
            )
            .Add(Chaturaji2027Pieces.Horse, new OwnPromotion([Chaturaji2027Pieces.Elephant], 1))
            .Add(
                Chaturaji2027Pieces.Elephant,
                new OwnPromotion([Chaturaji2027Pieces.Boat], 0)
                {
                    Zone = (_, grid, _, cell) => grid.ColumnOf(cell) == 0,
                    Where = "on the a-file",
                    IsKept = true,
                }
            ),
    };

    private readonly Chaturaji2027Rules _rules = new(
        DiceProfile.WeightedSixSided,
        Chaturaji2027Rules.DefaultIdleRounds,
        PawnPromotion.OtherArmies,
        variant: Promoting
    );

    [Theory]
    [InlineData("pawn", "elephant boat", "in the far 2 rows")]
    [InlineData("horse", "elephant", "on the last row")]
    [InlineData("elephant", "boat", "on the a-file")]
    public void GuideOf_WhenAKindHasAPromotionOfItsOwn_TellsWhatAndWhereAsPlayed(
        string kind,
        string into,
        string where
    )
    {
        // Arrange - nothing beyond the rules

        // Act
        PieceGuide guide = this._rules.GuideOf(new PieceKindId(kind));

        // Assert
        Assert.Equal(
            (into, true, where),
            (string.Join(" ", guide.PromotesTo.Select(promoted => promoted.Value)), guide.IsPromotionPlayed,
                guide.PromotesWhere)
        );
    }

    [Theory]
    [InlineData(1, "elephant boat")]
    [InlineData(2, "")]
    public void LegalActions_WhenAPawnStandsRowsShortOfTheFarEdge_OffersItsOwnPromotionOnlyInItsRows(
        int rowsAhead,
        string expected
    )
    {
        // Arrange
        GameState state = this.BlackDeciding(Ahead(rowsAhead), Chaturaji2027Pieces.Pawn);

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(
            expected,
            string.Join(" ", actions.OfType<PromoteOwnAction>().Select(promotion => promotion.Becomes.Value))
        );
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 0)]
    public void LegalActions_WhenAPromotionHasAZone_OffersItOnlyThereWhateverTheRows(int column, int expected)
    {
        // Arrange - Black's Elephant on the fourth row, on the a-file or the c-file
        GameState state = this.BlackDeciding(new CellId(24 + column), Chaturaji2027Pieces.Elephant);

        // Act
        int offered = this._rules.LegalActions(state).OfType<PromoteOwnAction>().Count();

        // Assert
        Assert.Equal(expected, offered);
    }

    [Theory]
    [InlineData(24, 26, true, false)]
    [InlineData(26, 24, true, true)]
    [InlineData(26, 27, false, false)]
    public void Apply_WhenAPieceMovesIntoOrOutOfItsZone_KeepsItsPromotionWaitingOnlyWhereTheMoveBroughtIt(
        int from,
        int to,
        bool isKept,
        bool isWaited
    )
    {
        // Arrange - Black's Elephant slides along the fourth row: from a4, on the a-file, to c4; back; or from c4 to
        // d4, never on it (the user, 2026-12-19: no piece "looses the option to promote once it gets it"; 2026-12-23:
        // "I shouldn't need to actively decline it every time")
        GameState state = this.BlackDeciding(new CellId(from), Chaturaji2027Pieces.Elephant);

        // Act
        GameState moved = this._rules.Apply(state, new MoveAction(Black, new CellId(from), new CellId(to))).State;

        // Assert
        Assert.Equal(
            (isKept, isWaited),
            (moved.PromotionsKept.Contains(new PieceId(1)),
                this._rules.LegalActions(moved)
                    .Contains(new PromoteOwnAction(Black, new CellId(to), Chaturaji2027Pieces.Boat)))
        );
    }

    [Fact]
    public void Apply_WhenAPieceWhosePromotionIsNotKeptMovesWhereItMayBePromoted_KeepsNothingForIt()
    {
        // Arrange - Black's Horse, whose promotion is the last row's alone, leaps from c6 to d8
        GameState state = this.BlackDeciding(Ahead(2), Chaturaji2027Pieces.Horse);

        // Act
        GameState moved = this._rules.Apply(state, new MoveAction(Black, Ahead(2), new CellId(59))).State;

        // Assert
        Assert.Empty(moved.PromotionsKept);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void LegalActions_WhenAPieceOnceInItsZoneStandsOutsideIt_OffersItsPromotionOnlyIfKept(
        bool isKept,
        bool isOffered
    )
    {
        // Arrange - Black's Elephant on c4, off the a-file, which it may or may not have stood on before
        CellId cell = new(26);
        GameState state = this.BlackDeciding(cell, Chaturaji2027Pieces.Elephant) with
        {
            PromotionsKept = isKept ? [new PieceId(1)] : [],
        };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Equal(isOffered, actions.Contains(new PromoteOwnAction(Black, cell, Chaturaji2027Pieces.Boat)));
    }

    [Fact]
    public void Apply_WhenAKeptPromotionIsTaken_ForgetsThePieceKeepingIt()
    {
        // Arrange
        CellId cell = new(26);
        GameState state = this.BlackDeciding(cell, Chaturaji2027Pieces.Elephant) with
        {
            Edition = 1,
            PromotionsKept = [new PieceId(1)],
        };

        // Act
        GameState promoted = this._rules.Apply(state, new PromoteOwnAction(Black, cell, Chaturaji2027Pieces.Boat))
            .State;

        // Assert
        Assert.Empty(promoted.PromotionsKept);
    }

    [Fact]
    public void LegalActions_WhenThePiecesSeatHasRetired_OffersNoOwnPromotion()
    {
        // Arrange
        GameState state = this.BlackDeciding(Ahead(0), Chaturaji2027Pieces.Horse) with { Retired = [Black] };

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.DoesNotContain(actions, action => action is PromoteOwnAction);
    }

    [Fact]
    public void Apply_WhenAPawnIsPromotedByItsOwnPromotion_IsThatKindStillItselfAndTheTurnGoesOn()
    {
        // Arrange
        CellId cell = Ahead(1);
        GameState state = this.BlackDeciding(cell, Chaturaji2027Pieces.Pawn);

        // Act
        GameState promoted = this._rules.Apply(
            state,
            new PromoteOwnAction(Black, cell, Chaturaji2027Pieces.Boat)
        ).State;

        // Assert
        Assert.Equal(
            (new Piece(new PieceId(1), Chaturaji2027Pieces.Boat, Black), (SeatId?)Black),
            (promoted.Position.PieceAt(cell), promoted.DecidingSeat)
        );
    }

    [Theory]
    [InlineData("boat", "boat:Area")]
    [InlineData("elephant", "")]
    public void Apply_WhenAPawnWithALiftIsPromoted_KeepsTheLiftOnlyIfWhatItBecomesHasOne(string into, string expected)
    {
        // Arrange - a Boat's area restriction may be bought off, an Elephant's not; the Pawn's own, and another's
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Promoting with
            {
                Drafting = new Drafting(6, [], _ => [], _ => new ArmyFilled([], new ArmySquare(0, 0)))
                {
                    LiftPrice = (kind, restriction) =>
                        restriction == LiftKind.Area && kind != Chaturaji2027Pieces.Elephant ? 1 : null,
                },
            }
        );
        CellId cell = Ahead(1);
        Lift other = new(new PieceId(2), Chaturaji2027Pieces.Pawn, LiftKind.Area);
        GameState state = this.BlackDeciding(cell, Chaturaji2027Pieces.Pawn) with
        {
            Lifts = [new Lift(new PieceId(1), Chaturaji2027Pieces.Pawn, LiftKind.Area), other],
        };

        // Act
        GameState promoted = rules.Apply(state, new PromoteOwnAction(Black, cell, new PieceKindId(into))).State;

        // Assert
        Assert.Equal(
            (expected, true),
            (
                string.Join(
                    ",",
                    promoted.Lifts.Where(lift => lift.Piece == new PieceId(1))
                        .Select(lift => $"{lift.Kind.Value}:{lift.Restriction}")
                ),
                promoted.Lifts.Contains(other)
            )
        );
    }

    /// <summary>The cell of the c-file <paramref name="rows"/> rows short of Black's far edge.</summary>
    private static CellId Ahead(int rows) => new(((7 - rows) * 8) + 2);

    /// <summary>
    /// Black to decide, at the start of its turn, with a piece of <paramref name="kind"/> on <paramref name="cell"/>,
    /// and a Pawn of Yellow's on e5, so that the game goes on.
    /// </summary>
    private GameState BlackDeciding(CellId cell, PieceKindId kind) =>
        this._rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Position = Position.Empty
                .Place(new CellId(36), new Piece(new PieceId(2), Chaturaji2027Pieces.Pawn, new SeatId(1)))
                .Place(cell, new Piece(new PieceId(1), kind, Black)),
        };
}
