using Net.NowhereAtAll.Zaturnava.Application.Games;

namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>A player asked to register more outside bots than one may (<see cref="PlayerService.MostBots"/>).</summary>
public sealed class TooManyBotsException()
    : GameRequestException($"A player may register at most {PlayerService.MostBots} bots; remove one first.")
{
    public override GameRequestFailure Failure => GameRequestFailure.Conflict;
}
