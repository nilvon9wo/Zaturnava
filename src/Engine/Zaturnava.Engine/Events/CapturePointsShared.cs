using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary>
/// Of the points for taking <paramref name="Piece"/>, <paramref name="Points"/> pass from <paramref name="From"/>, who
/// took it, to <paramref name="To"/>, the ally who took part: the one who moved, or whose piece was moved.
/// </summary>
public sealed record CapturePointsShared(Piece Piece, SeatId From, SeatId To, int Points) : GameEvent;
