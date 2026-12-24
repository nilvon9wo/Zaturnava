using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Test.Events;

public sealed class LeadersFacedOffTest
{
    private static readonly Piece Caller = new(new PieceId(1), new PieceKindId("raja"), new SeatId(0));
    private static readonly Piece Faced = new(new PieceId(2), new PieceKindId("raja"), new SeatId(1));

    [Fact]
    public void New_WhenAFaceOffIsCalled_KeepsWhereEachLeaderStood()
    {
        // Arrange - the caller on cell 3, the leader it faces on cell 31

        // Act
        LeadersFacedOff faced = new(Caller, Faced, new SeatId(0), new CellId(3), new CellId(31));

        // Assert
        Assert.Equal((new CellId(3), new CellId(31)), (faced.CallerCell, faced.FacedCell));
    }
}
