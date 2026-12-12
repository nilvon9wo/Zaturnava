namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// An outside bot waiting for invitations now (<see cref="GameRoutes.WaitingBots"/>): its id, to name it in a new
/// game's bots as <c>outside:{id}</c>; its name; and the name of the player who registered it.
/// </summary>
public sealed record WaitingBotDto(string Id, string Name, string Owner);
