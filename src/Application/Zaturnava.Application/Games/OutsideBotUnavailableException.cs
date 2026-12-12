namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// A new game names an outside bot that is not waiting for invitations now (<see cref="Players.OutsideBotLobby"/>),
/// or is not an outside bot at all (the user's spec of 2026-12-09, point 5: the creator is told).
/// </summary>
public sealed class OutsideBotUnavailableException(string botId)
    : GameRequestException($"The outside bot '{botId}' is not waiting for invitations now.")
{
    public override GameRequestFailure Failure => GameRequestFailure.Conflict;
}
