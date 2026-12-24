using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// How a family of pieces hems an enemy in, to capture it in place (<see cref="InPlaceCapture"/>):
/// <paramref name="Kinds"/>, the family, called <paramref name="Family"/>; on every neighbour of
/// <paramref name="Ring"/> (of either, for <see cref="EncirclementRing.Either"/>), each off the board or holding a
/// friendly piece of the family, or, if <paramref name="IsClosedByAnyFriend"/>, of any kind, <paramref name="Fewest"/>
/// of the family at least.
/// </summary>
public sealed record Encirclement(
    string Family,
    ImmutableHashSet<PieceKindId> Kinds,
    EncirclementRing Ring,
    int Fewest,
    bool IsClosedByAnyFriend = false
);

/// <summary>Which neighbours of an enemy hem it in (<see cref="Encirclement"/>).</summary>
public enum EncirclementRing
{
    /// <summary>The four orthogonal neighbours.</summary>
    Orthogonal,

    /// <summary>The four diagonal neighbours.</summary>
    Diagonal,

    /// <summary>
    /// The four diagonal neighbours, or the four orthogonal ones: for pieces bound to one colour, whose diagonal ring
    /// is of their colour and whose orthogonal ring of the other (the user, 2026-12-23: "a player could have hundreds
    /// on dark and none left on light and then just be completely destroyed").
    /// </summary>
    Either,
}
