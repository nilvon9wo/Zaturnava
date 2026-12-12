namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// An outside bot a player registered (<see cref="GameRoutes.MyBots"/>): a program of theirs that plays as itself, by
/// <see cref="Name"/>, its results kept under it, shown apart from people's and the server's bots'. Its
/// <see cref="Token"/>, given only as it is registered or as another is asked for, is sent as a player's is: the seats
/// it claims are its own, and it may not change any account. Its games against its owner, or another of their bots,
/// are never rated.
/// </summary>
public sealed record OutsideBotDto(string Id, string Name)
{
    /// <summary>The bot's token, only as it is issued: the server keeps only its hash.</summary>
    public string? Token { get; init; }

    /// <summary>How it has behaved, in the owner's list of their bots; none, elsewhere.</summary>
    public ConductDto? Conduct { get; init; }
}
