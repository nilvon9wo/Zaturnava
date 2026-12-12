using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>
/// A person who has signed in: the name they are shown by, and every login that is theirs; and the page's settings
/// they keep, by name (<see cref="PlayerService.Prefer"/>), so that every browser they sign in on starts from them;
/// and what their profile shows anyone (<see cref="PlayerService.Describe"/>).
/// </summary>
public sealed record Player(PlayerId Id, string Name, ImmutableList<Login> Logins)
{
    public static readonly ImmutableSortedDictionary<string, string> NoPreferences =
        ImmutableSortedDictionary<string, string>.Empty.WithComparers(StringComparer.Ordinal);

    public static readonly ImmutableSortedSet<string> NoneShown =
        ImmutableSortedSet.Create<string>(StringComparer.Ordinal);

    public ImmutableSortedDictionary<string, string> Preferences { get; init; } = NoPreferences;

    /// <summary>The description of themselves their profile shows anyone; none, at first.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// The services they chose to have their profile show anyone; none, at first (Proposed). Only those they still
    /// sign in with are shown (<see cref="ShownServices"/>).
    /// </summary>
    public ImmutableSortedSet<string> Shown { get; init; } = NoneShown;

    /// <summary>
    /// For an outside bot, the player who registered it, and controls it (<see cref="PlayerService.RegisterBot"/>):
    /// it has an identity of its own, its results kept under it, apart from people's and the server's bots'
    /// (the user, 2026-12-09); null for a person.
    /// </summary>
    public PlayerId? Owner { get; init; }

    /// <summary>For an outside bot, how it has behaved (<see cref="BotConduct"/>); clean, for a person.</summary>
    public BotConduct Conduct { get; init; } = BotConduct.Clean;

    /// <summary>Whether this is an outside bot (<see cref="Owner"/>), not a person.</summary>
    public bool IsBot => this.Owner is not null;

    /// <summary>
    /// How many times they have signed in, since this was kept: a person with at least
    /// <see cref="StandingService.TrustedSignIns"/> is trusted to confirm an outside bot's rating.
    /// </summary>
    public int SignIns { get; init; }

    /// <summary>The services their profile shows anyone: those they chose to that they still sign in with.</summary>
    public ImmutableList<string> ShownServices =>
        [.. this.Logins.Select(login => login.Provider).Distinct().Where(this.Shown.Contains)];
}
