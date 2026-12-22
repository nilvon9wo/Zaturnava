using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary>
/// <see cref="Executioner"/>, on <see cref="Cell"/>, took <see cref="Piece"/> on <see cref="Target"/>, hemmed in, as
/// <see cref="ExecutedBy"/> chose (<see cref="Actions.ExecuteAction"/>); the capture itself follows.
/// </summary>
public sealed record PieceExecuted(Piece Executioner, CellId Cell, Piece Piece, CellId Target, SeatId ExecutedBy)
    : GameEvent;
