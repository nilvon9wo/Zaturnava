using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

/// <summary>
/// Desperation kept as each turn ends (the user's comment on #722: "Once a player has reached Desperation ... he/she
/// remains in Desparation"), in a variant whose rules say Red's army is in it now.
/// </summary>
public sealed class DesperationTest
{
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Red = new(1);

    [Theory]
    [InlineData(true, "1")]
    [InlineData(false, "")]
    public void Apply_WhenATurnEnds_KeepsTheSeatsInDesperationForGood(bool knowsDesperation, string desperate)
    {
        // Arrange - Black passing; the rules say Red is in Desperation, or know none
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                IsDesperate = knowsDesperation ? (_, seat) => seat == Red : null,
            }
        );
        GameState state = rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Position = Position.Empty
                .Place(new CellId(0), new Piece(new PieceId(1), Chaturaji2027Pieces.Pawn, Black))
                .Place(new CellId(36), new Piece(new PieceId(2), Chaturaji2027Pieces.Pawn, Red)),
        };

        // Act
        GameState passed = rules.Apply(state, new PassAction(Black)).State;

        // Assert
        Assert.Equal(desperate, string.Join(',', passed.Desperate.Select(seat => seat.Value)));
    }
}
