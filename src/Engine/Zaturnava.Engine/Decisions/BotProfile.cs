using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Engine.Decisions;

/// <summary>
/// A bot as it is offered to whoever seats one: <see cref="Id"/> to ask for it by, a <see cref="Name"/>
/// and <see cref="Description"/> for people, and whether it <see cref="UsesAi"/> (a language model or
/// any other inference) rather than a plain algorithm. A bot that <see cref="IsPaid"/> costs whoever
/// supplied its key for each use (tokens): it is never seated but by someone choosing it.
/// </summary>
public sealed record BotProfile(string Id, string Name, string Description, bool UsesAi, bool IsPaid = false)
{
    /// <summary>
    /// How it plays as an ally, a field of its own, apart from <see cref="Description"/> (the user's report of
    /// 2026-12-03: "the As an ally and As an Enemy could each be their own separate field"; and of 2026-12-04, of a
    /// profile that only looked so: "Is it really a field or are you just using markup to make it look like one").
    /// </summary>
    public string AsAlly { get; init; } = string.Empty;

    /// <summary>How it plays as an enemy, a field of its own, as <see cref="AsAlly"/> is.</summary>
    public string AsEnemy { get; init; } = string.Empty;

    /// <summary>
    /// How strongly it plays each ruleset, by the ruleset's id: its Elo rating, from games between the bots;
    /// none for a ruleset it has not been rated at.
    /// </summary>
    public ImmutableDictionary<string, int> Ratings { get; init; } = [];

    /// <summary>
    /// The rulesets, by id, where its rating (<see cref="Ratings"/>) is unconfirmed: fitted on the server from the few
    /// games it has played there, not shipped from a long run of them (the user, 2026-12-04: "indicate ... when a
    /// rating is speculative, subject to confirmation through more playing/testing verse when are pretty sure it is
    /// correct"). Every other rating it has is confirmed.
    /// </summary>
    public ImmutableHashSet<string> Unconfirmed { get; init; } = [];

    /// <summary>Whether it is rated at the ruleset of <paramref name="rulesetId"/>, and its rating confirmed.</summary>
    public bool IsConfirmedAt(string rulesetId) =>
        this.Ratings.ContainsKey(rulesetId) && !this.Unconfirmed.Contains(rulesetId);

    /// <summary>
    /// The rulesets, by id, it knows how to play (<see cref="IBotPlaying.Knows"/>), and so is offered for; null, if
    /// not told, for every one.
    /// </summary>
    public ImmutableHashSet<string>? Rulesets { get; init; }

    /// <summary>
    /// The family of pieces it plays (<see cref="Pieces.PieceGuide.Origin"/>: "Makruk", say), its army dealt of them in
    /// a game whose armies are dealt; none, for a bot that plays any.
    /// </summary>
    public string? Family { get; init; }

    /// <summary>How strong it is built to be: in between, unless it says otherwise.</summary>
    public BotGrade Grade { get; init; }

    /// <summary>
    /// The grade it is offered at at each ruleset it is rated at, by the ruleset's id: as its rating there bears out
    /// (<see cref="BotGrading"/>), whatever it is built to be.
    /// </summary>
    public ImmutableDictionary<string, BotGrade> Graded { get; init; } = [];

    /// <summary>
    /// The grade it is offered at at the ruleset of <paramref name="rulesetId"/>: as rated there; if not rated there,
    /// medium, until its games show otherwise (the user, 2026-12-04: "they should be considered medium until we have
    /// enough data ... to prove otherwise and grade them appropriately").
    /// </summary>
    public BotGrade GradeAt(string rulesetId) => this.Graded.GetValueOrDefault(rulesetId, BotGrade.Medium);

    /// <summary><see cref="Rulesets"/> in order of id, as a list to send; null, if not told.</summary>
    public ImmutableList<string>? RulesetsInOrder =>
        this.Rulesets is { } known ? [.. known.Order(StringComparer.Ordinal)] : null;

    /// <summary>Whether it is offered for the ruleset of <paramref name="rulesetId"/>.</summary>
    public bool Plays(string rulesetId) => this.Rulesets?.Contains(rulesetId) ?? true;
}
