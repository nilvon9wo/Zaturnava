using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Conversions, as the bots see them, on Grand Legions' small board (6 × 6, a cell's number its row times six and its
/// column), with its own Othello-inspired pieces: the Witness converts a single piece, as Desdemona's armies may.
/// </summary>
public sealed class ConversionThreatTest
{
    private const int Side = 6;
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly Chaturaji2027Rules Rules = GrandLegionsRules.RulesOf(QuickGame.Small);

    [Theory]
    [InlineData("a Witness", true)]
    [InlineData("a Knight, which converts nothing", false)]
    public void ConversionThreat_WhenAnEnemyCouldConvertAPieceAgainstTheEdge_CountsItTwiceItsWorth(
        string beside,
        bool isThreatened
    )
    {
        // Arrange - Yellow's Pawn on a1, against the edge, in Black's kingdom (in its own, a lone Witness could not
        // convert it); Black's Witness on b2, beside it, from where it converts the Pawn without moving: as Yellow sees
        // it (the user, 2026-12-24: bots should "fear this more than capture because converts can't escape")
        Piece pawn = new(new PieceId(10), GrandLegionsPieces.WesternPawn, Yellow);
        PieceKindId kind = isThreatened ? GrandLegionsPieces.Witness : GrandLegionsPieces.Knight;
        GameState state = BlackDeciding(
            (Cell(0, 0), pawn),
            (Cell(1, 1), new Piece(new PieceId(11), kind, Black))
        );
        DecisionRequest request = new(Rules, state, Yellow, Rules.LegalActions(state));

        // Act
        int threat = Careful.ConversionThreat(request, state);

        // Assert
        Assert.Equal(
            (beside, isThreatened ? Careful.ConversionCost * Rules.KeepingWorthOf(pawn.Kind) : 0),
            (beside, threat)
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Sage_WhenItsWitnessCanConvertAnEnemy_ConvertsIt(int seed)
    {
        // Arrange - Black's Witness on b2, Yellow's Pawn on a1 against the edge, in Black's kingdom; two Pawns each,
        // far from promoting, so that it is no endgame: Desdemona plays as Sage does out of the draft (backlog
        // "Othello: do conversions work?": "positions where a conversion is there to make, and whether the bots make
        // it"). In an endgame, Sage searches as Tactician does, and may rather hunt a lone King
        GameState state = BlackDeciding(
            (Cell(1, 1), new Piece(new PieceId(10), GrandLegionsPieces.Witness, Black)),
            (Cell(0, 0), new Piece(new PieceId(11), GrandLegionsPieces.WesternPawn, Yellow)),
            (Cell(1, 4), new Piece(new PieceId(3), GrandLegionsPieces.WesternPawn, Black)),
            (Cell(1, 5), new Piece(new PieceId(4), GrandLegionsPieces.WesternPawn, Black)),
            (Cell(4, 0), new Piece(new PieceId(5), GrandLegionsPieces.WesternPawn, Yellow)),
            (Cell(4, 1), new Piece(new PieceId(6), GrandLegionsPieces.WesternPawn, Yellow))
        );
        DecisionRequest request = new(Rules, state, Black, Rules.LegalActions(state));

        // Act
        GameAction action = await new SageBot(new Random(seed)).Decide(request, TestContext.Current.CancellationToken);

        // Assert - the Pawn Black's, whether converted where the Witness stands or by its step to b1, beside it
        GameState after = Rules.ApplyLegal(state, action).State;
        Assert.Equal(
            (false, Black),
            (Endgame.IsEndgame(Rules, state), after.Position.PieceAt(Cell(0, 0))?.Owner)
        );
    }

    private static CellId Cell(int row, int column) => new((row * Side) + column);

    /// <summary>
    /// Black to decide, at the start of its turn, with <paramref name="pieces"/> on the board, and each army's King in
    /// a far corner of its own, out of the way: Black's on f6, Yellow's on a6.
    /// </summary>
    private static GameState BlackDeciding(params (CellId Cell, Piece Piece)[] pieces) =>
        Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Position = pieces.Aggregate(
                Position.Empty
                    .Place(Cell(5, 5), new Piece(new PieceId(1), GrandLegionsPieces.WesternKing, Black))
                    .Place(Cell(5, 0), new Piece(new PieceId(2), GrandLegionsPieces.WesternKing, Yellow)),
                (board, placed) => board.Place(placed.Cell, placed.Piece)
            ),
        };
}
