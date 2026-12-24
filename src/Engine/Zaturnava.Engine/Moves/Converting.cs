using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Engine.Moves;

/// <summary>
/// A conversion an army could make: <see cref="Mover"/>, going from <see cref="From"/> to <see cref="Target"/> (or,
/// converting where it stands, from its own cell to the one it converts), and the cells of the enemy pieces that would
/// become its player's, <see cref="Converted"/>.
/// </summary>
public sealed record Converting(Piece Mover, CellId From, CellId Target, ImmutableHashSet<CellId> Converted);
