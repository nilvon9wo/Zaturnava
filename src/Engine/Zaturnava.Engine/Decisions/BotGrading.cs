using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;

namespace Net.NowhereAtAll.Zaturnava.Engine.Decisions;

/// <summary>
/// The grade each bot rated at a ruleset is offered at there, by its skill alone, measured against two fixed marks
/// from Random's and never against the grade or skill of any other bot. The user, 2026-12-04:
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
/// <item><b>Easy:</b> within <see cref="EasyWithin"/> of Random's.</item>
/// <item><b>Hard:</b> <see cref="HardAbove"/> or more above Random's.</item>
/// <item><b>Medium:</b> the rest.</item>
/// </list>
/// With a bot's rating sure (as each shipped is, for now), a deviation is 200 Elo, so the marks are 600 and 1000 Elo
/// above Random's 1000. Hard was within 200 Elo of the strongest bot rated there until 2026-12-25, when the user
/// objected: "Having Sage as an absolute bar ... disqualifies multiple other very strong bots ... and also may become a
/// self-fulfilling prophecy if other bots are not competing in [hard] games any more" (Proposed: a fixed mark, as
/// Easy's).
/// A bot built hard or easy and rated otherwise is offered as rated (<see cref="Unproven"/>), which is a defect to put
/// right.
/// </summary>
public static class BotGrading
{
    /// <summary>Random's Elo rating, the mark every Elo scale is anchored on.</summary>
    public const int RandomRating = 1000;

    /// <summary>How far above Random's skill, at most, an easy bot's is, in performance deviations.</summary>
    public const double EasyWithin = 3;

    /// <summary>How far above Random's skill, at least, a hard bot's is, in performance deviations.</summary>
    public const double HardAbove = 5;

    /// <summary>How far a skill may miss a mark by rounding alone, as a sum of fractions does, and still meet it.</summary>
    private const double Rounding = 1e-9;

    /// <summary>
    /// The grade of each bot by its id, from its <paramref name="skills"/> at one ruleset against
    /// <paramref name="random"/>'s, each in performance deviations.
    /// </summary>
    public static ImmutableDictionary<string, BotGrade> Graded(
        [Required] ImmutableDictionary<string, double> skills,
        double random
    ) =>
        skills.ToImmutableDictionary(
            rated => rated.Key,
            rated => rated.Value - random <= EasyWithin + Rounding ? BotGrade.Easy
                : rated.Value - random >= HardAbove - Rounding ? BotGrade.Hard
                : BotGrade.Medium
        );

    /// <summary>
    /// Whether a bot <paramref name="built"/> hard or easy is <paramref name="rated"/> otherwise: built for a grade
    /// its games do not bear out. A bot built for no grade, medium, may be rated any.
    /// </summary>
    public static bool Unproven(BotGrade built, BotGrade rated) => built != BotGrade.Medium && built != rated;
}
