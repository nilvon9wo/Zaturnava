namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A seat an outside bot is invited to take (<see cref="GameRoutes.Invitations"/>): the game, the seat, by number, and
/// the game's ruleset. The bot claims it as any seat is claimed, with its own token, within a minute; else one of the
/// server's bots takes it.
/// </summary>
public sealed record InvitationDto(string GameId, int Seat, string RulesetId);
