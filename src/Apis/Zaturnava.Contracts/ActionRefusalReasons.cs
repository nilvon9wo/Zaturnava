namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// Why an action sent was refused, for a client to act on: the "reason" of the refusal's problem (issue 769), beside
/// the game's version now and the actions legal now, as the game's own view gives them to the token.
/// </summary>
public static class ActionRefusalReasons
{
    /// <summary>
    /// The game has moved on since the version the action was chosen in (<see cref="ActionDto.Version"/>): choose
    /// again, from the actions given or from the game fetched again.
    /// </summary>
    public const string Stale = "stale";

    /// <summary>The action is not among those the rules allow now.</summary>
    public const string NotLegal = "not-legal";

    /// <summary>The seat the token holds is not the one to decide now.</summary>
    public const string NotYourTurn = "not-your-turn";

    /// <summary>The action is the seat's last one, sent again: it was taken already.</summary>
    public const string AlreadyTaken = "already-taken";

    /// <summary>The game waits on another seat's choice, as a face-off called out of turn.</summary>
    public const string Paused = "paused";

    /// <summary>The action describes nothing the game knows: its kind or its arguments are wrong.</summary>
    public const string Malformed = "malformed";
}
