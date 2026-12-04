using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary><see cref="Was"/>, on <see cref="Cell"/>, defected: it is <see cref="Now"/>, the enemy's.</summary>
public sealed record PieceDefected(Piece Was, Piece Now, CellId Cell) : GameEvent;
