using Net.NowhereAtAll.Zaturnava.Engine.Boards;

namespace Net.NowhereAtAll.Zaturnava.Engine.Moves;

/// <summary>
/// A move by a special power: the cell it goes to, or, for a face-off, the leader faced (<paramref name="To"/>); which
/// power (<paramref name="Power"/>); and the other cell it involves, if any (<paramref name="Also"/>): the rook a
/// castling moves, the piece taken in passing.
/// </summary>
public sealed record SpecialMove(CellId To, SpecialPower Power, CellId? Also = null);
