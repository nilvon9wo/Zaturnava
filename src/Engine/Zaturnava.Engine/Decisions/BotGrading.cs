using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;

namespace Net.NowhereAtAll.Zaturnava.Engine.Decisions;

/// <summary>
/// The grade each bot rated at a ruleset is offered at there, by its skill alone, measured against two marks either
/// side of one middling reference bot's (<see cref="ReferenceBot"/>) and never against the strongest or weakest. The
/// user, 2026-12-04:
/// <list type="bullet">
/// <item>"It's not enough that a hard bot is built for hard, but also it must be tested as hard and rated as
/// hard."</item>
/// <item>The same holds for easy.</item>
/// <item>"Bots not 'built for' a particular grade can be any grade, as long as it is consistent and there are enough
/// games to have reasonable certainty".</item>
/// </list>
/// A bot is rated only once it has played every bot already rated there enough games.
/// <para>
/// Skills are TrueSkill's, as it ranks (the skill a player very likely has at least), counted in performance
/// deviations (TrueSkill's β): the user, 2026-12-25, "under the hood we should use trueskill to define what these
/// ranges are", whichever system a viewer sees ratings by. The two marks:
/// </para>
/// <list type="bullet">
/// <item><b>Hard:</b> <see cref="Margin"/> or more above the reference's: it wins about three games in four against
/// it, or more.</item>
/// <item><b>Easy:</b> <see cref="Margin"/> or more below: it wins about one game in four against it, or fewer.</item>
/// <item><b>Medium:</b> between, as wide as the medium grade was before.</item>
/// </list>
/// With a bot's rating sure (as each shipped is, for now), a deviation is 200 Elo. Until 2026-12-25 hard was within 200
/// Elo of the strongest bot rated there, which the user objected to: "Having Sage as an absolute bar ... disqualifies
/// multiple other very strong bots ... and also may become a self-fulfilling prophecy if other bots are not competing
/// in [hard] games any more". Marks fixed from Random's skill were tried that day, but in Chaturaji 2027 nearly every
/// bot beats Random almost every game, so the distance from Random told weak from strong poorly; a middling bot that
/// loses and wins in earnest tells it well (Proposed, the user agreeing, 2026-12-25).
/// A bot built hard or easy and rated otherwise is offered as rated (<see cref="Unproven"/>), which is a defect to put
/// right.
/// </summary>
public static class BotGrading
{
    /// <summary>Random's Elo rating, the mark every Elo scale is anchored on.</summary>
    public const int RandomRating = 1000;

    /// <summary>
    /// The bot the marks are set from: Solomon, middling in every ruleset, rated in each, and built for no grade.
    /// </summary>
    public const string ReferenceBot = "solomon";

    /// <summary>How far from the reference's skill a hard or easy bot's is, at least, in deviations.</summary>
    public const double Margin = 1;

    /// <summary>How far a skill may miss a mark by rounding alone, as a sum of fractions may, yet meet it.</summary>
    private const double Rounding = 1e-9;

    /// <summary>
    /// The grade of each bot by its id, from its <paramref name="skills"/> at one ruleset, each in performance
    /// deviations, against the <see cref="ReferenceBot"/>'s among them; every one medium where it is not rated, as a
    /// bot not rated is.
    /// </summary>
    public static ImmutableDictionary<string, BotGrade> Graded([Required] ImmutableDictionary<string, double> skills) =>
        Graded(skills, hard: null);

    /// <summary>
    /// The grade of each bot by its id, as <see cref="Graded(ImmutableDictionary{string, double})"/> has it, but hard
    /// at <paramref name="hard"/> or above, if given, in deviations as the skills are: the ruleset's own mark, set from
    /// the bots the user judged hard there (the user, 2026-12-26: "Maybe we need a different interpretation of hard
    /// depending on game and board size"). Easy stays measured from the reference.
    /// </summary>
    public static ImmutableDictionary<string, BotGrade> Graded(
        [Required] ImmutableDictionary<string, double> skills,
        double? hard
    )
    {
        if (!skills.TryGetValue(ReferenceBot, out double reference))
        {
            return skills.ToImmutableDictionary(rated => rated.Key, _ => BotGrade.Medium);
        }

        double defaultMark = reference + Margin;
        double hardMark = hard ?? defaultMark;
        return skills.ToImmutableDictionary(
            rated => rated.Key,
            rated => rated.Value >= hardMark - Rounding ? BotGrade.Hard
                : reference - rated.Value >= Margin - Rounding ? BotGrade.Easy
                : BotGrade.Medium
        );
    }

    /// <summary>
    /// Whether a bot <paramref name="built"/> hard or easy is <paramref name="rated"/> otherwise: built for a grade
    /// its games do not bear out. A bot built for no grade, medium, may be rated any.
    /// </summary>
    public static bool Unproven(BotGrade built, BotGrade rated) => built != BotGrade.Medium && built != rated;
}
