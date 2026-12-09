using System.Collections.Immutable;
using System.Globalization;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web;

/// <summary>
/// How strong a bot a seat is played by, for a player who would rather not choose each bot: its name ("Easy"), and
/// the bots it may seat at the ruleset, easiest first, by their ratings, then any not rated at it, medium until they
/// are (<see cref="GameStarter.Strengths"/>). Its ratings shown by the <see cref="System"/> chosen on the leaderboard;
/// ordered by Elo, which a bot's other ratings are counted from, and so order alike.
/// </summary>
internal sealed record Strength(string Name, string RulesetId, ImmutableList<BotDto> Bots)
{
    /// <summary>The rating system its ratings are shown by: Elo, unless chosen otherwise on the leaderboard.</summary>
    public RatingSystem System { get; init; }

    /// <summary>
    /// "Easy bot (Elo 1000-1730)", or by another system ("TrueSkill 12.3-24.6"), the ratings of every bot it offers,
    /// confirmed or not, lowest to highest; one rating alone, if they share it; none, if none of its bots is rated at
    /// the ruleset ("Medium bot"). Unconfirmed ones too, so that the label never hides the bots it offers (the user,
    /// 2026-12-06: by their rating, "Hard bot (Elo 2929)" read as Sage alone, though seven hard bots were offered).
    /// </summary>
    public string Label
    {
        get
        {
            ImmutableList<BotDto> rated =
            [
                .. this.Bots.Where(bot => bot.Ratings.ContainsKey(this.RulesetId)).OrderBy(this.RatingOf),
            ];
            (string lowest, string highest) = rated.IsEmpty
                ? (string.Empty, string.Empty)
                : (this.Shown(rated[0]), this.Shown(rated[^1]));
            return (rated.IsEmpty, lowest == highest) switch
            {
                (true, _) => $"{this.Name} bot",
                (_, true) => $"{this.Name} bot ({this.SystemName} {lowest})",
                _ => $"{this.Name} bot ({this.SystemName} {lowest}–{highest})",
            };
        }
    }

    public int RatingOf(BotDto bot) => bot.Ratings.GetValueOrDefault(this.RulesetId);

    /// <summary>
    /// How one of its bots is offered: "Argus (Elo 2341)"; "Oberon (Elo 2657, unconfirmed)", if its rating is not
    /// confirmed; "Metis (Elo unknown)", if it is not rated at all (the user, 2026-12-04: not "unrated", "but perhaps
    /// as having unknown or unconfirmed ratings").
    /// </summary>
    public string LabelOf(BotDto bot) =>
        (bot.Ratings.ContainsKey(this.RulesetId), bot.IsConfirmedAt(this.RulesetId)) switch
        {
            (true, true) => $"{bot.Name} ({this.SystemName} {this.Shown(bot)})",
            (true, false) => $"{bot.Name} ({this.SystemName} {this.Shown(bot)}, unconfirmed)",
            _ => $"{bot.Name} ({this.SystemName} unknown)",
        };

    private string SystemName => RatingSystems.NameOf(this.System);

    /// <summary>
    /// The bot's rating at the ruleset by the system chosen: its TrueSkill, as the server counts it from its Elo
    /// wherever it is rated, or its Elo, which its Glicko-2 rating is.
    /// </summary>
    private string Shown(BotDto bot) =>
        this.System == RatingSystem.TrueSkill
            ? bot.TrueSkills.GetValueOrDefault(this.RulesetId).ToString("0.0", CultureInfo.InvariantCulture)
            : this.RatingOf(bot).ToString(CultureInfo.InvariantCulture);
}
