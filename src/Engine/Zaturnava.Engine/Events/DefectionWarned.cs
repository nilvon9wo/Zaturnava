using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary>
/// <see cref="Piece"/> on <see cref="Cell"/>, long in <see cref="Host"/>'s kingdom, taking nothing, may defect to
/// <see cref="Host"/> once its army's turn has ended there <see cref="TurnsLeft"/> more times: told a quarter of its
/// stay ahead and on its last turn, not every turn (the user, 2026-12-24: "the log should also include warning when
/// pieces might defect soon, but don't spam the log with notifications").
/// </summary>
public sealed record DefectionWarned(Piece Piece, CellId Cell, SeatId Host, int TurnsLeft) : GameEvent;
