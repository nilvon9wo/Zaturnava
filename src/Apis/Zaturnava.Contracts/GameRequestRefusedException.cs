using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// The server refused a request, for the reason given; the message says why, for a person. An action refused says
/// more, for a client to recover (issue 769): why, as one of <see cref="ActionRefusalReasons"/>, the game's version
/// now, and the actions the seat may take now.
/// </summary>
public sealed class GameRequestRefusedException(Refusal refusal, string message) : Exception(message)
{
    public Refusal Refusal { get; } = refusal;

    /// <summary>Why an action was refused (<see cref="ActionRefusalReasons"/>); none, for any other request.</summary>
    public string? Reason { get; init; }

    /// <summary>The game's version now, for an action refused; none, for any other request.</summary>
    public int? Version { get; init; }

    /// <summary>The actions the seat may take now, for an action refused; none, for any other request.</summary>
    public ImmutableList<ActionDto> LegalActions { get; init; } = [];
}
