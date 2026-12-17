using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// The armies to deal a game by <paramref name="Seed"/>: each seat's the same, if <paramref name="AreAlike"/>; on the
/// terrain dealt it (<paramref name="Terrain"/>, <see cref="Chaturaji2027Variant.TerrainDealer"/>); with the pieces a
/// palace holds, in their palace, if <paramref name="HasPalacePieces"/>, which a game dealt before they could be, or
/// without palaces, never is.
/// </summary>
public sealed record ArmyDealing(int Seed, bool AreAlike, int Terrain, bool HasPalacePieces)
{
    /// <summary>
    /// Whether a kingdom too small for a palace has one standing partly outside it (<see
    /// cref="PalaceSquares.EdgeCentres(System.Collections.Immutable.ImmutableList{ArmySquare}, int, int)"/>):
    /// never, in a game dealt before it could, or without palaces.
    /// </summary>
    public bool HasEdgePalaces { get; init; }

    /// <summary>
    /// Whether each army is dealt a palace, about its throne (<see cref="GameState.Palaces"/>), so that its dealer may
    /// place the palace first, and the throne in it.
    /// </summary>
    public bool HasPalaces { get; init; }

    /// <summary>The edition of the pieces its armies are drawn from (<see cref="GameState.Edition"/>).</summary>
    public int Edition { get; init; }

    /// <summary>What each army spends, if the game's creator set it; else what the variant gives.</summary>
    public int? Budget { get; init; }

    /// <summary>
    /// The family of pieces each seat's army is dealt from, by seat, where one is named (a bot's own, as Naresuan's
    /// Makruk pieces); none, for any.
    /// </summary>
    public ImmutableList<string?>? Families { get; init; }

    /// <summary>
    /// What each seat's army keeps back of what its pieces leave, by seat, to start as its score before any of it goes
    /// to dearer pieces or lifts (issue 675: "excess budget as initial score"); none, for a game dealt before, whose
    /// armies keep nothing back.
    /// </summary>
    public ImmutableList<int>? Reserves { get; init; }
}
