using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// A seat an outside bot is invited to take (<see cref="InvitedSeat"/>): its game, and the game's ruleset.
/// </summary>
public sealed record Invitation(GameId Game, SeatId Seat, string RulesetId);
