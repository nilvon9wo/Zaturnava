using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Server.Endpoints;

namespace Net.NowhereAtAll.Zaturnava.Server.Test.Endpoints;

/// <summary>The log as a view carries it; how each thing is told is GameTellingTest's (Application.Test).</summary>
public sealed class GameLogTest
{
    private static readonly Chaturaji2027Rules Rules = new();
    private static readonly SeatId Black = new(0);

    [Fact]
    public void LatestOf_WhenAPieceMovedAfterTheLogWasSaved_CarriesTheLogWithTheMoveToldAfterIt()
    {
        // Arrange - the log saved with one line, then a move read since
        ToldLog saved = GameTelling.Told(Rules, ToldLog.Empty, [new DiceRolled(Black, [2])]);
        Piece horse = new(new PieceId(9), Chaturaji2027Pieces.Horse, Black);
        GameSnapshot snapshot = new(
            new GameRecord(new GameId("g"), Rules.Id, [], [], 0),
            Rules,
            Rules.CreateInitialState(),
            [new PieceMoved(horse, Cell("b1"), Cell("c3"), Black)],
            []
        )
        { Told = saved };

        // Act
        ImmutableList<EventDto> log = GameLog.LatestOf(snapshot);

        // Assert
        EventDto moved = log[^1];
        Assert.Equal(
            (2, 1, EventDto.Moved, 0, (int?)Cell("b1").Value, (int?)Cell("c3").Value, false),
            (log.Count, moved.Number, moved.Kind, moved.Seat, moved.From, moved.To, moved.IsOver)
        );
    }

    private static CellId Cell(string name) => Rules.Topology.Cells.Single(cell => Rules.Topology.NameOf(cell) == name);
}
