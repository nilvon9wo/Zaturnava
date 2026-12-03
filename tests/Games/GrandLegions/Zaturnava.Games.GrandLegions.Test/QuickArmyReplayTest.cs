using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

/// <summary>
/// The armies stored games were dealt, which they replay from: each quick game's, by a few seeds, with rivers and
/// without, kept as a digest of every piece placed, as they were dealt before the armies could hold the pieces a
/// palace holds. Should a change to the dealing alter any, a game in progress would replay otherwise. Changed in
/// place, for every game, 2026-11-20: the throne, as the program deals it, is never on the kingdom's front rank or
/// inner side; and the same day, the Shogi Knight added to the catalogue, which a fill on the medium and large boards
/// may now buy; and 2026-11-25, the leader promotion bonus taken off the Lance, the Shogi Pawn, the Shogi Knight and
/// the Man, so much cheaper; and 2026-11-26, the small game's kingdoms 3 × 2; and 2026-11-28, every piece averaged
/// in its class, the river's hindered pieces offered without rivers, and the budget spent on dearer pieces once no
/// more fit (the user's words of 2026-11-28: "Every piece should be elligible"); and 2026-11-29, the palace pieces,
/// the Janggi Soldier and the Amazon repriced; and 2026-12-03, an army filled from its throne spends what is left on
/// dearer pieces, its infantry spares the throne, and a square free past every class's share takes any class (#435);
/// and the same day, on the small and medium boards, no piece a palace or a river hems, none where it can leap into an
/// enemy kingdom, and what is left spent a step at a time through the classes, a core piece only on a core piece, an
/// outlier only on an outlier.
/// Games on the server keep what they
/// were dealt, so replay as dealt whatever this gives.
/// </summary>
public sealed class QuickArmyReplayTest
{
    private static readonly ImmutableList<int> DealSeeds = [0, 1, 21, 2027, 123_456_789];
    private static readonly ImmutableList<int> FillSeeds = [0, 1, 21, 2027];
    private static readonly ImmutableList<Rivers> RiversDealt = [Rivers.None, Rivers.Both];
    private static readonly ImmutableList<bool> Alike = [false, true];
    private static readonly ImmutableList<int> Terrains = [0, 3];

    public static TheoryData<string, string> Deals =>
        new()
        {
            { "grand-legions-small", "05D7FCE7ABD779AB" },
            { "grand-legions-medium", "ECE7F58E318C43E4" },
            { "grand-legions-large", "0C4BD5BCD3618FA8" },
        };

    [Theory]
    [MemberData(nameof(Deals))]
    public void Dealt_WithoutPalacePieces_DealsAsGamesStoredWereDealt(string id, string digest)
    {
        // Arrange
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id);

        // Act
        string dealt = string.Join(
            "|",
            from seed in DealSeeds
            from rivers in RiversDealt
            from areAlike in Alike
            select string.Join(";", QuickArmy.Dealt(game with { Rivers = rivers }, seed, areAlike))
        );

        // Assert
        Assert.Equal(digest, Digest(dealt));
    }

    [Theory]
    [MemberData(nameof(Fills))]
    public void Filled_WithoutPalacePieces_FillsAsGamesStoredWereFilled(string id, string digest)
    {
        // Arrange - from nothing; from a throne on b1; and from a King on a1, its throne, a third of the budget left
        QuickGame game = QuickGame.All.Single(quick => quick.Id == id);
        ImmutableList<ArmyPiece> king = [new(GrandLegionsPieces.WesternKing, 0, 0)];

        // Act
        string filled = string.Join(
            "|",
            from seed in FillSeeds
            from terrain in Terrains
            from fill in FillsOf(game, terrain, seed, king)
            let army = QuickDraft.Filled(game, fill)
            select $"{army.Throne}:{string.Join(";", army.Added)}"
        );

        // Assert
        Assert.Equal(digest, Digest(filled));
    }

    public static TheoryData<string, string> Fills =>
        new()
        {
            { "grand-legions-small", "954A3E65D0C8EE11" },
            { "grand-legions-medium", "86B7DACB53047759" },
            { "grand-legions-large", "2FECACB2F275DB9C" },
        };

    private static ImmutableList<ArmyFill> FillsOf(
        QuickGame game,
        int terrain,
        int seed,
        ImmutableList<ArmyPiece> king
    ) =>
    [
        new(terrain, game.Budget, [], null, new(seed)),
        new(terrain, game.Budget, [], new ArmySquare(1, 0), new(seed)),
        new(terrain, game.Budget / 3, king, new ArmySquare(0, 0), new(seed)),
    ];

    private static string Digest(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
}
