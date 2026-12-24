using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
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

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Sage_WhenItsHorseCanConvertAnEnemyWithoutMoving_ConvertsIt(int seed)
    {
        // Arrange - Black's Othello Horse on b2, Yellow's Pawn on a1 against the edge, a Horse's die rolled, each Raja
        // kept company far off, so that it is no endgame: Desdemona plays as Sage does out of the draft (backlog
        // "Othello: do conversions work?": "positions where a conversion is there to make, and whether the bots make
        // it"). In an endgame, Sage searches as Tactician does, and may rather hunt a lone Raja
        Chaturaji2027Rules rules = RulesOf(Othello);
        GameState state = new Chaturaji2027Rules().CreateInitialState() with
        {
            TurnNumber = 2,
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = [2],
            Position = Position.Empty
                .Place(Grid.CellAt(1, 1), new Piece(new PieceId(10), Chaturaji2027Pieces.Horse, Black))
                .Place(Grid.CellAt(0, 0), new Piece(new PieceId(11), Chaturaji2027Pieces.Pawn, Yellow))
                .Place(Grid.CellAt(7, 7), new Piece(new PieceId(1), Chaturaji2027Pieces.Raja, Black))
                .Place(Grid.CellAt(6, 7), new Piece(new PieceId(3), Chaturaji2027Pieces.Pawn, Black))
                .Place(Grid.CellAt(6, 6), new Piece(new PieceId(4), Chaturaji2027Pieces.Pawn, Black))
                .Place(Grid.CellAt(7, 6), new Piece(new PieceId(5), Chaturaji2027Pieces.Boat, Black))
                .Place(Grid.CellAt(7, 0), new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, Yellow))
                .Place(Grid.CellAt(6, 0), new Piece(new PieceId(6), Chaturaji2027Pieces.Pawn, Yellow))
                .Place(Grid.CellAt(6, 1), new Piece(new PieceId(7), Chaturaji2027Pieces.Pawn, Yellow))
                .Place(Grid.CellAt(7, 1), new Piece(new PieceId(8), Chaturaji2027Pieces.Boat, Yellow)),
        };
        DecisionRequest request = new(rules, state, Black, rules.LegalActions(state));
        ConvertAction converting = new(Black, Grid.CellAt(1, 1), Grid.CellAt(0, 0));

        // Act
        GameAction action = await new SageBot(new Random(seed)).Decide(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(
            (false, true, converting),
            (Endgame.IsEndgame(rules, state), request.LegalActions.Contains(converting), action)
        );
    }

    private static Chaturaji2027Rules RulesOf(Chaturaji2027Variant variant) =>
        new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: variant
        );
}
