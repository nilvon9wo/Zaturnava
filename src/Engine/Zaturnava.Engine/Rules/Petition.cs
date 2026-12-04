using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Rules;

/// <summary>
/// <see cref="Piece"/>, on <see cref="Cell"/>, asks to become <see cref="To"/>'s, whose kingdom it has long stood in;
/// the game waits on <see cref="To"/>'s answer, then its owner decides again.
/// </summary>
public sealed record Petition(Piece Piece, CellId Cell, SeatId To);
