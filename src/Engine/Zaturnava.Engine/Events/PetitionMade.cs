using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary><see cref="Piece"/>, on <see cref="Cell"/>, asked to become <see cref="To"/>'s.</summary>
public sealed record PetitionMade(Piece Piece, CellId Cell, SeatId To) : GameEvent;
