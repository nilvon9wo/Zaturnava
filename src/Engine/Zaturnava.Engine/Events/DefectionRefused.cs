using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary><see cref="By"/> turned away <see cref="Piece"/> on <see cref="Cell"/>, which would defect.</summary>
public sealed record DefectionRefused(Piece Piece, CellId Cell, SeatId By) : GameEvent;
