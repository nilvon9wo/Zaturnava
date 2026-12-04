using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Rules;

/// <summary>
/// <see cref="Piece"/>, on <see cref="Cell"/>, would defect to <see cref="To"/>, the enemy whose kingdom it has long
/// stood in without taking anything; the game waits on <see cref="To"/>'s answer, then goes on with
/// <see cref="Resume"/> deciding, acting for <see cref="ResumeActingFor"/>, as it would have.
/// </summary>
public sealed record Defection(Piece Piece, CellId Cell, SeatId To, SeatId Resume, SeatId? ResumeActingFor);
