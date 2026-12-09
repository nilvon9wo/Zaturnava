namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// Registers an outside bot for the player who sends it (<see cref="GameRoutes.MyBots"/>), by a name no one else goes
/// by, cut to 40 characters.
/// </summary>
public sealed record RegisterBotRequest(string Name);
