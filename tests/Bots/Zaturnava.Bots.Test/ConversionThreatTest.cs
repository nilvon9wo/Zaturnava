using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class ConversionThreatTest
{
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);

    /// <summary>Chaturaji 2027 with its Horses and Rajas converting, a Horse a single piece at most.</summary>
    private static readonly Chaturaji2027Variant Othello = Chaturaji2027Variant.Standard with
    {
        Converters = [Chaturaji2027Pieces.Raja, Chaturaji2027Pieces.Horse],
        ConverterReaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(Chaturaji2027Pieces.Horse, 1),
    };

    [Theory]
    [InlineData("an Othello Horse", true)]
    [InlineData("a Horse that converts nothing", false)]
    public void ConversionThreat_WhenAnEnemyCouldConvertAPieceAgainstTheEdge_CountsItTwiceItsWorth(
        string horse,
        bool isThreatened
    )
    {
        // Arrange - Black's Pawn on a1, against the edge; Yellow's Horse on c3, a leap from b1, from where it converts
        // the Pawn (the user, 2026-12-24: bots should "fear this more than capture because converts can't escape")
        Chaturaji2027Rules rules = RulesOf(horse == "an Othello Horse" ? Othello : Chaturaji2027Variant.Standard);
        Piece pawn = new(new PieceId(10), Chaturaji2027Pieces.Pawn, Black);
        GameState state = new Chaturaji2027Rules().CreateInitialState() with
        {
            TurnNumber = 2,
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = [1],
            Position = Position.Empty
                .Place(Grid.CellAt(0, 0), pawn)
                .Place(Grid.CellAt(2, 2), new Piece(new PieceId(11), Chaturaji2027Pieces.Horse, Yellow))
                .Place(Grid.CellAt(7, 7), new Piece(new PieceId(1), Chaturaji2027Pieces.Raja, Black))
                .Place(Grid.CellAt(7, 0), new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, Yellow)),
        };
        DecisionRequest request = new(rules, state, Black, rules.LegalActions(state));

        // Act
        int threat = Careful.ConversionThreat(request, state);

        // Assert
        Assert.Equal(isThreatened ? Careful.ConversionCost * rules.KeepingWorthOf(pawn.Kind) : 0, threat);
    }

    private static Chaturaji2027Rules RulesOf(Chaturaji2027Variant variant) =>
        new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: variant
        );
}
