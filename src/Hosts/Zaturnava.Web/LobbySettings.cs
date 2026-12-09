namespace Net.NowhereAtAll.Zaturnava.Web;

/// <summary>
/// How the lobby keeps up with the games: there is no push channel yet, so it lists them again, and the games
/// waiting for the player's move, every <see cref="RefreshInterval"/> (the user's report of 2026-12-06, 14a3f0dc:
/// a game long over still listed as waiting for Green's move).
/// </summary>
internal sealed record LobbySettings(TimeSpan RefreshInterval);
