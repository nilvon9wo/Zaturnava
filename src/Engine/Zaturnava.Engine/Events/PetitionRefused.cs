using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary><see cref="By"/> refused the petition of <see cref="Piece"/>, on <see cref="Cell"/>.</summary>
public sealed record PetitionRefused(Piece Piece, CellId Cell, SeatId By) : GameEvent;
