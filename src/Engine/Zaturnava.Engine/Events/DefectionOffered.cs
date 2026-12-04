using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary><see cref="Piece"/> on <see cref="Cell"/>, long in <see cref="To"/>'s kingdom, would defect.</summary>
public sealed record DefectionOffered(Piece Piece, CellId Cell, SeatId To) : GameEvent;
