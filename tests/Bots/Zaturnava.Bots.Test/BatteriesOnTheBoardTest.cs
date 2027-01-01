using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Batteries of real pieces (<see cref="Hunting.Batteries"/>), on Grand Legions' small board (6 × 6, a cell's number
/// its row times six and its column): pieces that move along lines, stacked on one, the one behind taking after the
/// one in front (the user, 2027-01-01: "two rooks can be a battery, a rook and a queen can be a battery, two bishops
/// can be a battery, a bishop and a queen can be a battery"); a piece that leaps, as a Knight, backs nothing.
/// </summary>
public sealed class BatteriesOnTheBoardTest
{
    private const int Side = 6;
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly Chaturaji2027Rules Rules = GrandLegionsRules.RulesOf(QuickGame.Small);

    private static readonly SageWeights Plain = SageWeights.Default;

    private static readonly SageWeights WithBatteries =
        Plain with { Hunting = Plain.Hunting with { Batteries = true } };

    [Theory]
    [InlineData(new[] { "rook", "rook" }, true, new[] { "rook", "rook" })]
    [InlineData(new[] { "queen", "rook" }, true, new[] { "rook", "queen" })]
    [InlineData(new[] { "rook", "queen" }, true, new[] { "queen", "rook" })]
    [InlineData(new[] { "rook", "rook", "queen" }, true, new[] { "queen", "rook", "rook" })]
    [InlineData(new[] { "knight", "rook" }, true, new[] { "rook" })]
    [InlineData(new[] { "bishop", "bishop" }, false, new[] { "bishop", "bishop" })]
    [InlineData(new[] { "queen", "bishop" }, false, new[] { "bishop", "queen" })]
    public void BatteryOf_WhenPiecesStackOnALine_TakesInTheOrderTheLineAllows(
        string[] stack,
        bool isFile,
        string[] order
    )
    {
        // Arrange - Black's pieces stacked, back first, on the c file (c1, c2, c3) or the a1 diagonal (a1, b2), the
        // front one attacking Yellow's Knight on c5 or d4: the front one takes first, however dear (the user,
        // 2027-01-01: a Queen in front "really depends on the entire position")
        (int Row, int Column)[] line = isFile ? [(0, 2), (1, 2), (2, 2)] : [(0, 0), (1, 1), (2, 2)];
        CellId target = isFile ? Cell(4, 2) : Cell(3, 3);
        GameState state = BlackDeciding(
            [
                .. stack.Select((kind, at) => (
                    Cell(line[at].Row, line[at].Column),
                    new Piece(new PieceId(10 + at), new PieceKindId(kind), Black)
                )),
                (target, new Piece(new PieceId(20), GrandLegionsPieces.Knight, Yellow)),
            ]
        );
        DecisionRequest request = new(Rules, state, Black, [new PassAction(Black)]);

        // Act
        ImmutableList<int> worths = Appraisal.BatteryOf(
            request,
            state,
            target,
            [.. Careful.AttacksBy(request, state, isAllied: true)[target]]
        );

        // Assert
        Assert.Equal(order.Select(kind => Rules.KeepingWorthOf(new PieceKindId(kind))), worths);
    }

    [Fact]
    public void BatteryOf_WhenTwoRooksStandBetweenTargetsOnBothSides_BacksEachOtherEitherWay()
    {
        // Arrange - Black's Rooks on c3 and c4, Yellow's Knights on c1 and c6, either end of the file: each Rook is the
        // front of the battery one way and its back the other (the user, 2027-01-01: enemies on two sides, so "a
        // battery might prove useful in an order not originally intended")
        GameState state = BlackDeciding(
            (Cell(2, 2), new Piece(new PieceId(10), GrandLegionsPieces.Rook, Black)),
            (Cell(3, 2), new Piece(new PieceId(11), GrandLegionsPieces.Rook, Black)),
            (Cell(0, 2), new Piece(new PieceId(20), GrandLegionsPieces.Knight, Yellow)),
            (Cell(5, 2), new Piece(new PieceId(21), GrandLegionsPieces.Knight, Yellow))
        );
        DecisionRequest request = new(Rules, state, Black, [new PassAction(Black)]);
        ILookup<CellId, Attack> ours = Careful.AttacksBy(request, state, isAllied: true);

        // Act
        int below = Appraisal.BatteryOf(request, state, Cell(0, 2), [.. ours[Cell(0, 2)]]).Count;
        int above = Appraisal.BatteryOf(request, state, Cell(5, 2), [.. ours[Cell(5, 2)]]).Count;

        // Assert
        Assert.Equal((2, 2), (below, above));
    }

    [Fact]
    public void ValueOf_WhenARookBacksTheOneAttackingADefendedKnight_CountsTheExchangeItWins()
    {
        // Arrange - Black's Rooks on c1 and c2, Yellow's Knight on c5 defended by its Rook on c6: the first Rook to
        // take is lost to the defender, the second takes back, so the Knight is won
        GameState state = BlackDeciding(
            (Cell(0, 2), new Piece(new PieceId(10), GrandLegionsPieces.Rook, Black)),
            (Cell(1, 2), new Piece(new PieceId(11), GrandLegionsPieces.Rook, Black)),
            (Cell(4, 2), new Piece(new PieceId(20), GrandLegionsPieces.Knight, Yellow)),
            (Cell(5, 2), new Piece(new PieceId(21), GrandLegionsPieces.Rook, Yellow))
        );
        DecisionRequest request = new(Rules, state, Black, [new PassAction(Black)]);

        // Act
        double plain = new Appraiser(Plain).ValueOf(request, state);
        double battery = new Appraiser(WithBatteries).ValueOf(request, state);

        // Assert
        Assert.True(battery > plain);
    }

    [Fact]
    public void ValueOf_WhenNothingDefendsTheTarget_ChangesNothingForTheBattery()
    {
        // Arrange - Black's Rooks on c1 and c2, Yellow's Knight on c5 undefended: the first Rook wins it alone
        GameState state = BlackDeciding(
            (Cell(0, 2), new Piece(new PieceId(10), GrandLegionsPieces.Rook, Black)),
            (Cell(1, 2), new Piece(new PieceId(11), GrandLegionsPieces.Rook, Black)),
            (Cell(4, 2), new Piece(new PieceId(20), GrandLegionsPieces.Knight, Yellow))
        );
        DecisionRequest request = new(Rules, state, Black, [new PassAction(Black)]);

        // Act
        double plain = new Appraiser(Plain).ValueOf(request, state);
        double battery = new Appraiser(WithBatteries).ValueOf(request, state);

        // Assert
        Assert.Equal(plain, battery, 6);
    }

    private static CellId Cell(int row, int column) => new((row * Side) + column);

    /// <summary>Black to move, with each piece given, and the two Kings in far corners, out of the way.</summary>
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
