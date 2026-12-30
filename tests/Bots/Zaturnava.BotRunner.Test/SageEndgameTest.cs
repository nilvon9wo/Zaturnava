using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>
/// The endgame plan's test (docs/bots/strategy-plan.md, "Endgame tables"), played to the end: a class of its own,
/// apart from <see cref="StrategicPositionsTest"/>, as the longest of them, so that the test runner plays it beside
/// the others rather than after them.
/// </summary>
public sealed class SageEndgameTest
{
    /// <summary>How many decisions, every seat's, the endgame test allows before calling it not converted.</summary>
    private const int MostEndgameDecisions = 120;

    private const int Side = 8;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SeatId Red = new(3);

    private readonly Chaturaji2027Rules _rules = new();
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sage_WhenTwoElephantsFaceALoneRaja_PlaysItToTheEndAndWins()
    {
        // Arrange - Black's two Elephants (the Rooks) and its Raja against Red's Raja alone in the middle, no one else
        // on the board; Sage plays every side, so the lone Raja flees as well as Sage can. Black ahead on points, so
        // that Red's retiring would lose, not save a draw (Playable: a lone Raja level on points retires for the draw).
        // Its endgame search ends by its budget alone, not the clock (Untimed), so that it plays alike on any machine
        // (2026-11-26: on CI, the clock cut it short, every decision, and it played on for eight minutes and lost)
        GameState state = this._rules.WithoutDice(
            this._rules.CreateInitialState() with
            {
                RollOff = [],
                AwaitedDice = null,
                DecidingSeat = Black,
                Dice = [],
                Position = new (CellId Cell, Piece Piece)[]
                {
                    (CellAt(0, 0), new Piece(new PieceId(1), Chaturaji2027Pieces.Elephant, Black)),
                    (CellAt(7, 0), new Piece(new PieceId(2), Chaturaji2027Pieces.Elephant, Black)),
                    (CellAt(4, 0), new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Black)),
                    (CellAt(3, 4), new Piece(new PieceId(4), Chaturaji2027Pieces.Raja, Red)),
                }.Aggregate(Position.Empty, (board, placed) => board.Place(placed.Cell, placed.Piece)),
            }
        ) with
        {
            Scores = ImmutableDictionary<SeatId, int>.Empty.Add(Black, 5).Add(Yellow, 0).Add(Green, 0).Add(Red, 0),
        };
        SageBot sage = new(new Random(7)) { EndgameBudget = 2_000 };

        // Act
        int decisions = 0;
        while (state.Outcome is null && decisions < MostEndgameDecisions)
        {
            SeatId seat = state.DecidingSeat!.Value;
            DecisionRequest request = new(this._rules, state, seat, this._rules.LegalActions(state));
            state = this._rules.Apply(state, await sage.Decide(request, this._cancellation)).State;
            decisions++;
        }

        // Assert
        Assert.Equal(
            (true, true),
            (state.Outcome is not null, state.Outcome?.Winners.Contains(Black) == true)
        );
    }

    private static CellId CellAt(int column, int row) => new((row * Side) + column);
}
