namespace Net.NowhereAtAll.Zaturnava.Persistence.EfCore.Entities;

/// <summary>
/// A game as it stood when last saved (the application's <c>SavedGame</c>), in a table of its own, so that listing
/// games never reads it: one row a game, read only with the game itself. Mutable, as Entity Framework needs.
/// </summary>
public sealed class SavedGameEntity
{
    /// <summary>The game's id.</summary>
    public string GameId { get; set; } = null!;

    /// <summary>The version of the game it is the state of.</summary>
    public int Version { get; set; }

    /// <summary>The game's state, as JSON.</summary>
    public string State { get; set; } = null!;

    /// <summary>The game's log as told, as JSON.</summary>
    public string Told { get; set; } = null!;
}
