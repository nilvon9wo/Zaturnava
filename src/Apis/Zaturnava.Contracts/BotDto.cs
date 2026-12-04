using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A bot that can take a seat: <see cref="Id"/> to seat it by, then a name and description for people
/// choosing, whether it uses AI (rather than a plain algorithm), and whether it <see cref="IsPaid"/> for each use
/// (tokens), and so is seated only when chosen.
/// </summary>
public sealed record BotDto(string Id, string Name, string Description, bool UsesAi, bool IsPaid = false)
{
    /// <summary>How it plays as an ally, apart from its <see cref="Description"/>; empty, if not said.</summary>
    public string AsAlly { get; init; } = string.Empty;

    /// <summary>How it plays as an enemy, apart from its <see cref="Description"/>; empty, if not said.</summary>
    public string AsEnemy { get; init; } = string.Empty;

    /// <summary>
    /// Its Elo rating at each ruleset, by the ruleset's id, from games between the bots: 400 more wins about
    /// ten games in eleven. None for a ruleset it has not been rated at.
    /// </summary>
    public ImmutableDictionary<string, int> Ratings { get; init; } = [];

    /// <summary>
    /// The rulesets, by id, where its rating is unconfirmed: fitted on the server from the few games it has played
    /// there, not from a long run of them, and so subject to more (the user, 2026-12-04); its others are confirmed.
    /// </summary>
    public ImmutableList<string> Unconfirmed { get; init; } = [];

    /// <summary>Whether it is rated at the ruleset of <paramref name="rulesetId"/>, and its rating confirmed.</summary>
    public bool IsConfirmedAt(string rulesetId) =>
        this.Ratings.ContainsKey(rulesetId) && !this.Unconfirmed.Contains(rulesetId);

    /// <summary>
    /// Its TrueSkill rating at each ruleset, as TrueSkill ranks (the skill it very likely has at least), from its Elo
    /// there, sure of it; to one decimal. Its Glicko-2 rating is its Elo. None for a ruleset it has not been rated at.
    /// </summary>
    public ImmutableDictionary<string, double> TrueSkills { get; init; } = [];

    /// <summary>
    /// The rulesets, by id, it knows how to play, and is offered for; null, from a server that does not say, every one.
    /// </summary>
    public ImmutableList<string>? Rulesets { get; init; }

    /// <summary>
    /// The family of pieces its army is made of ("Makruk", say), so that it is not offered where every army is alike,
    /// which its family would not be (the user's word of 2026-11-20); none, for a bot that plays any pieces.
    /// </summary>
    public string? Family { get; init; }

    /// <summary>
    /// How strong it is built to be (<see cref="BotGrades"/>): "medium", unless it says otherwise. Offered as such
    /// only where its ratings bear it out.
    /// </summary>
    public string Grade { get; init; } = BotGrades.Medium;

    /// <summary>
    /// The grade it is offered at at each ruleset it is rated at, by the ruleset's id (<see cref="BotGrades"/>): as its
    /// rating there bears out, whatever it is built to be. None for a ruleset it has not been rated at.
    /// </summary>
    public ImmutableDictionary<string, string> Grades { get; init; } = [];

    /// <summary>
    /// The grade it is offered at at the ruleset of <paramref name="rulesetId"/>: as rated; else medium, until its
    /// games show otherwise (the user, 2026-12-04).
    /// </summary>
    public string GradeAt(string rulesetId) => this.Grades.GetValueOrDefault(rulesetId, BotGrades.Medium);

    /// <summary>Whether it is offered for the ruleset of <paramref name="rulesetId"/>.</summary>
    public bool Plays(string rulesetId) => this.Rulesets?.Contains(rulesetId) ?? true;
}
