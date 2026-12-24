using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary>
/// <see cref="CalledBy"/> called a face-off: <see cref="Caller"/>, on <see cref="CallerCell"/>, and
/// <see cref="Faced"/>, on <see cref="FacedCell"/>, taken.
/// </summary>
public sealed record LeadersFacedOff(
    Piece Caller,
    Piece Faced,
    SeatId CalledBy,
    CellId CallerCell,
    CellId FacedCell
) : GameEvent;
