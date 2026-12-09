using Net.NowhereAtAll.Zaturnava.Application.Games;

namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>An outside bot was to be registered with no name (<see cref="PlayerService.RegisterBot"/>).</summary>
public sealed class BotNameMissingException() : GameRequestException("A bot needs a name to be registered by.")
{
    public override GameRequestFailure Failure => GameRequestFailure.Invalid;
}
