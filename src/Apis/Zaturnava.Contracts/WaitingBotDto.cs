using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// An outside bot waiting for invitations now (<see cref="GameRoutes.WaitingBots"/>): its id, to name it in a new
/// game's bots as <c>outside:{id}</c>; its name; and the name of the player who registered it.
/// </summary>
public sealed record WaitingBotDto(string Id, string Name, string Owner)
{
    /// <summary>
    /// The games it plays, as it said asking for invitations: each a game's id (<see cref="RulesetDto.Game"/>, every
    /// size of it) or a ruleset's (that one alone); none, if it plays every game.
    /// </summary>
    public ImmutableList<string> Games { get; init; } = [];

    /// <summary>Whether it plays <paramref name="ruleset"/> (<see cref="Games"/>).</summary>
    public bool Plays(RulesetDto ruleset) =>
        this.Games.IsEmpty || this.Games.Contains(ruleset.Id) || this.Games.Contains(ruleset.Game);
}
