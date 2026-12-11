namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A move a piece could make by a special power, for the board to mark as what it is: the cell it goes to, or, for a
/// face-off, the leader faced (<paramref name="To"/>); the power, one of "castling", "flying-capture", "double-step",
/// "in-passing" or "face-off" (<paramref name="Power"/>); and the other cell it involves, if any: the rook a castling
/// moves, the piece taken in passing (<paramref name="Also"/>).
/// </summary>
public sealed record SpecialMoveDto(int To, string Power, int? Also);
