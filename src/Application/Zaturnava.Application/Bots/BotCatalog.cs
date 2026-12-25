using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Application.Bots;

/// <summary>
/// The bots, and how each is rated at each ruleset (<paramref name="ratings"/>: by the ruleset's id, then
/// the bot's), which their profiles then say; rated anew at a ruleset as the server rates them
/// (<see cref="Rate"/>).
/// </summary>
public sealed class BotCatalog(
    ImmutableList<IBotPlaying> bots,
    ImmutableDictionary<string, ImmutableDictionary<string, int>> ratings
) : IBotLocating
{
    private readonly ImmutableDictionary<string, IBotPlaying> _bots = bots.ToImmutableDictionary(bot => bot.Profile.Id);
    private ImmutableDictionary<string, ImmutableDictionary<string, int>> _ratings = ratings;
    private ImmutableDictionary<string, ImmutableHashSet<string>> _drifted = [];

    /// <summary>The bots, rated at nothing.</summary>
    public BotCatalog(ImmutableList<IBotPlaying> bots)
        : this(bots, [])
    {
    }

    /// <summary>The ratings the catalog began with, by ruleset, then bot: those shipped, never rated anew.</summary>
    public ImmutableDictionary<string, ImmutableDictionary<string, int>> Shipped { get; } = ratings;

    /// <summary>The bots, each with its ratings and the grade each bears out (<see cref="BotGrading"/>).</summary>
    public ImmutableList<BotProfile> Bots
    {
        get
        {
            ImmutableDictionary<string, ImmutableDictionary<string, int>> ratings = Volatile.Read(ref this._ratings);
            ImmutableDictionary<string, ImmutableHashSet<string>> drifted = Volatile.Read(ref this._drifted);
            ImmutableDictionary<string, ImmutableHashSet<string>> unconfirmed = ratings.ToImmutableDictionary(
                ruleset => ruleset.Key,
                ruleset => this.UnconfirmedAt(ruleset.Key, ruleset.Value, drifted.GetValueOrDefault(ruleset.Key, []))
            );
            ImmutableDictionary<string, ImmutableDictionary<string, BotGrade>> graded = ratings.ToImmutableDictionary(
                ruleset => ruleset.Key,
                ruleset => BotGrading.Graded(
                    ruleset.Value.ToImmutableDictionary(rated => rated.Key, rated => SkillOf(rated.Value)),
                    SkillOf(BotGrading.RandomRating)
                )
            );
            return
            [
                .. this._bots.Values
                    .Select(bot => Rated(bot.Profile, ratings, unconfirmed, graded))
                    .OrderBy(profile => profile.Id, StringComparer.Ordinal),
            ];
        }
    }

    /// <summary>
    /// A bot's skill, as its grade is measured (<see cref="BotGrading"/>): its TrueSkill as TrueSkill ranks, from its
    /// Elo, sure of it, in performance deviations.
    /// </summary>
    private static double SkillOf(int elo) =>
        TrueSkill.FromElo(elo, TrueSkill.BotDeviation).Conservative / TrueSkill.Beta;

    /// <summary>
    /// Marks as unconfirmed, by ruleset, the bots whose play in games there has drifted too far from the ratings they
    /// shipped with (<see cref="Players.StandingService.Drifted"/>), and no others: a rating confirmed by a long run of
    /// games between the bots stands only while the games played here bear it out.
    /// </summary>
    public void Drifted([Required] ImmutableDictionary<string, ImmutableHashSet<string>> drifted) =>
        Volatile.Write(ref this._drifted, drifted);

    public IDeciding Find([Required] string botId) =>
        this._bots.GetValueOrDefault(botId) ?? throw new UnknownBotException(botId);

    /// <summary>Whether the bot knows the ruleset, as it says; no unknown bot knows any.</summary>
    public bool Knows([Required] string botId, [Required] IRulesApplying rules) =>
        this._bots.GetValueOrDefault(botId)?.Knows(rules) ?? false;

    /// <summary>
    /// Rates the bots <paramref name="ratings"/> name at <paramref name="ruleset"/> anew, as it says; the others keep
    /// theirs.
    /// </summary>
    public void Rate([Required] string ruleset, [Required] ImmutableDictionary<string, int> ratings) =>
        _ = ImmutableInterlocked.Update(
            ref this._ratings,
            rated => rated.SetItem(
                ruleset,
                rated.GetValueOrDefault(ruleset, []).SetItems(ratings)
            )
        );

    /// <summary>
    /// The bots, by id, rated at <paramref name="ruleset"/> (<paramref name="rated"/>) on the server alone, not
    /// shipped so, or whose play there has <paramref name="drifted"/> from their ratings: unconfirmed.
    /// </summary>
    private ImmutableHashSet<string> UnconfirmedAt(
        string ruleset,
        ImmutableDictionary<string, int> rated,
        ImmutableHashSet<string> drifted
    ) =>
        [
            .. rated.Keys.Where(bot =>
                !this.Shipped.GetValueOrDefault(ruleset, []).ContainsKey(bot) || drifted.Contains(bot)
            ),
        ];

    private static BotProfile Rated(
        BotProfile profile,
        ImmutableDictionary<string, ImmutableDictionary<string, int>> ratings,
        ImmutableDictionary<string, ImmutableHashSet<string>> unconfirmed,
        ImmutableDictionary<string, ImmutableDictionary<string, BotGrade>> graded
    ) =>
        profile with
        {
            Ratings = ratings
                .Where(ruleset => ruleset.Value.ContainsKey(profile.Id))
                .ToImmutableDictionary(ruleset => ruleset.Key, ruleset => ruleset.Value[profile.Id]),
            Unconfirmed =
            [
                .. unconfirmed.Where(ruleset => ruleset.Value.Contains(profile.Id)).Select(ruleset => ruleset.Key),
            ],
            Graded = graded
                .Where(ruleset => ruleset.Value.ContainsKey(profile.Id))
                .ToImmutableDictionary(ruleset => ruleset.Key, ruleset => ruleset.Value[profile.Id]),
        };
}
