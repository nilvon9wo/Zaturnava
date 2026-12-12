namespace Net.NowhereAtAll.Zaturnava.Persistence.EfCore.Entities;

/// <summary>A player who has signed in, and the logins that are theirs.</summary>
/// <remarks>
/// Its strings are unset (null) until assigned, not defaulted, as <see cref="ActionEntity"/>'s are. The model in
/// <see cref="GameDbContext"/> keeps those columns required.
/// </remarks>
public sealed class PlayerEntity
{
    public string Id { get; set; } = null!;

    public string Name { get; set; } = null!;

    /// <summary>When the player last signed in, in UTC; null for one not signed in since this was kept.</summary>
    public DateTime? LastSignedIn { get; set; }

    /// <summary>The page's settings the player prefers, by name, as JSON; null for none kept.</summary>
    public string? Preferences { get; set; }

    /// <summary>The description of themselves their profile shows anyone; null for none given.</summary>
    public string? Description { get; set; }

    /// <summary>The services their profile shows anyone, as a JSON array; null for none chosen.</summary>
    public string? Shown { get; set; }

    /// <summary>For an outside bot, the id of the player who registered it; null for a person.</summary>
    public string? OwnerId { get; set; }

    /// <summary>How many times the player has signed in, since this was kept.</summary>
    public int SignIns { get; set; }

    /// <summary>For an outside bot, how it has behaved, as JSON; null for one that has done nothing wrong.</summary>
    public string? Conduct { get; set; }

    public List<LoginEntity> Logins { get; set; } = [];
}
