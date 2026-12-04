using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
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
            ImmutableDictionary<string, ImmutableDictionary<string, BotGrade>> graded = ratings.ToImmutableDictionary(
                ruleset => ruleset.Key,
                ruleset => BotGrading.Graded(ruleset.Value, this.UnconfirmedAt(ruleset.Key, ruleset.Value))
            );
            return
            [
                .. this._bots.Values
                    .Select(bot => this.Rated(bot.Profile, ratings, graded))
                    .OrderBy(profile => profile.Id, StringComparer.Ordinal),
            ];
        }
    }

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
    /// shipped so: unconfirmed.
    /// </summary>
    private ImmutableHashSet<string> UnconfirmedAt(string ruleset, ImmutableDictionary<string, int> rated) =>
        [.. rated.Keys.Except(this.Shipped.GetValueOrDefault(ruleset, []).Keys)];

    private BotProfile Rated(
        BotProfile profile,
        ImmutableDictionary<string, ImmutableDictionary<string, int>> ratings,
        ImmutableDictionary<string, ImmutableDictionary<string, BotGrade>> graded
    ) =>
        profile with
        {
            Ratings = ratings
                .Where(ruleset => ruleset.Value.ContainsKey(profile.Id))
                .ToImmutableDictionary(ruleset => ruleset.Key, ruleset => ruleset.Value[profile.Id]),
            Unconfirmed =
            [
                .. ratings
                    .Where(ruleset => ruleset.Value.ContainsKey(profile.Id))
                    .Select(ruleset => ruleset.Key)
                    .Where(ruleset => !this.Shipped.GetValueOrDefault(ruleset, []).ContainsKey(profile.Id)),
            ],
            Graded = graded
                .Where(ruleset => ruleset.Value.ContainsKey(profile.Id))
                .ToImmutableDictionary(ruleset => ruleset.Key, ruleset => ruleset.Value[profile.Id]),
        };
}
