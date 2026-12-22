using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// How a family of pieces hems an enemy in, to execute it (<see cref="Execution"/>): <paramref name="Kinds"/>, the
/// family, called <paramref name="Family"/>; on every diagonal neighbour if <paramref name="IsDiagonal"/>, else every
/// orthogonal one, each off the board or holding a friendly piece of the family, <paramref name="Fewest"/> of them at
/// least.
/// </summary>
public sealed record Encirclement(string Family, ImmutableHashSet<PieceKindId> Kinds, bool IsDiagonal, int Fewest);
