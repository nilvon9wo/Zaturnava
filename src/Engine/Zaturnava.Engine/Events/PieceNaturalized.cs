using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary><see cref="Was"/>, on <see cref="Cell"/>, became <see cref="Now"/>: the same piece, another army's.</summary>
public sealed record PieceNaturalized(Piece Was, Piece Now, CellId Cell) : GameEvent;
