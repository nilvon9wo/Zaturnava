namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>
/// Something an outside bot's owner is told of (<see cref="BotConduct.Events"/>): at <see cref="At"/>, a strike, by
/// its <see cref="Misconduct"/>'s name, or a penalty or its end (<see cref="Benched"/>, <see cref="Barred"/>,
/// <see cref="Returned"/>); in <see cref="Game"/>, if it came of one.
/// </summary>
public sealed record ConductEvent(DateTimeOffset At, string Kind, string? Game)
{
    /// <summary>Left out of random selection, until it has finished enough games reliably.</summary>
    public const string Benched = "Benched";

    /// <summary>Left out of random selection for good.</summary>
    public const string Barred = "Barred";

    /// <summary>Let back into random selection.</summary>
    public const string Returned = "Returned";
}
