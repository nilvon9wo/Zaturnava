using System.Collections.Immutable;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Test.Rules;

public sealed class GameStateJsonTest
{
    [Fact]
    public void Read_WhenGivenWhatWasWritten_GivesTheStateAsItWas()
    {
        // Arrange - the user, 2027-01-01: the host should see a game's "current status ... without replaying it".
        // Pieces on cells, a prisoner, teams, scores by seat, a dictionary by piece, a set of pieces, dice, a draft
        Piece raja = new(new PieceId(1), new PieceKindId("raja"), new SeatId(0));
        Piece boat = new(new PieceId(2), new PieceKindId("boat"), new SeatId(1));
        GameState state = new(
            new Position(ImmutableDictionary<CellId, Piece>.Empty.Add(new CellId(4), raja)),
            [new Seat(new SeatId(0), new Direction(0, 1)), new Seat(new SeatId(1), new Direction(1, 0))],
            TeamGraph.FromTeams([[new SeatId(0)], [new SeatId(1)]]),
            new SeatId(1),
            7,
            ImmutableDictionary<SeatId, int>.Empty.Add(new SeatId(0), 3),
            [new Prisoner(boat, new SeatId(0))]
        )
        {
            Dice = [2, 5],
            ThroneTenure = ImmutableDictionary<PieceId, int>.Empty.Add(new PieceId(1), 2),
            PromotionsKept = [new PieceId(2)],
            Draft = new ArmyDraft(9, ImmutableDictionary<SeatId, int>.Empty.Add(new SeatId(1), 40), [new SeatId(0)]),
        };
        string json = GameStateJson.Write(state);

        // Act
        GameState read = GameStateJson.Read(json);

        // Assert - the same JSON again, the same teams, and the pieces where they were
        Assert.Equal(
            (json, false, raja, boat),
            (
                GameStateJson.Write(read),
                read.Teams.AreAllied(new SeatId(0), new SeatId(1)),
                read.Position.PieceAt(new CellId(4)),
                read.Prisoners[0].Piece
            )
        );
    }

    [Fact]
    public void Read_WhenTheStateWasSavedAsNull_Throws() =>
        // Act and assert
        Assert.Throws<JsonException>(() => GameStateJson.Read("null"));
}
