using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary>
/// <see cref="Captor"/>, on <see cref="Cell"/>, captured <see cref="Piece"/> in place on <see cref="Target"/>, hemmed
/// in, as <see cref="CapturedBy"/> chose (<see cref="Actions.CaptureAction"/>); the capture itself follows.
/// </summary>
public sealed record PieceCapturedInPlace(Piece Captor, CellId Cell, Piece Piece, CellId Target, SeatId CapturedBy)
    : GameEvent;
