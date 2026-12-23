using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Server.Endpoints;

/// <summary>
/// An action sent and refused (<see cref="Refused"/>), with what a client needs to recover without guessing (issue
/// 769): why, as one of <see cref="ActionRefusalReasons"/>, the game's version now, and the actions the seat may take
/// now. Answered at the status <see cref="Refused"/> has, as it always was (<see cref="RefusalHandler"/>).
/// </summary>
internal sealed class ActionRefusedException(
    Exception refused,
    string reason,
    int version,
    ImmutableList<ActionDto> legalActions
) : Exception(refused.Message, refused)
{
    public Exception Refused { get; } = refused;

    public string Reason { get; } = reason;

    public int Version { get; } = version;

    public ImmutableList<ActionDto> LegalActions { get; } = legalActions;
}
