using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;

namespace Net.NowhereAtAll.Zaturnava.Engine.Decisions;

/// <summary>
/// The grade each bot rated at a ruleset is offered at there, by its rating alone, measured against two fixed marks
/// and never against the grade any other bot is built for. The user, 2026-12-04:
/// <list type="bullet">
/// <item>"It's not enough that a hard bot is built for hard, but also it must be tested as hard and rated as
/// hard."</item>
/// <item>The same holds for easy.</item>
/// <item>"Bots not 'built for' a particular grade can be any grade, as long as it is consistent and there are enough
/// games to have reasonable certainty".</item>
/// </list>
/// A bot is rated only once it has played every bot already rated there enough games.
/// <para>The two marks:</para>
/// <list type="bullet">
/// <item><b>Easy:</b> within <see cref="EasyWithin"/> of Random, at <see cref="RandomRating"/> on every scale.
/// Random scores 3 games in 100 or more against it.</item>
/// <item><b>Hard:</b> within <see cref="HardWithin"/> of the strongest bot rated there. It scores a game in four or
/// more against that bot.</item>
/// <item><b>Medium:</b> the rest.</item>
/// </list>
/// A bot built hard or easy and rated otherwise is offered as rated (<see cref="Unproven"/>), which is a defect to put
/// right.
/// </summary>
public static class BotGrading
{
    /// <summary>Random's rating, the mark every scale is anchored on.</summary>
    public const int RandomRating = 1000;

    /// <summary>How far above Random, at most, an easy bot is rated.</summary>
    public const int EasyWithin = 600;

    /// <summary>How far below the strongest bot, at most, a hard bot is rated.</summary>
    public const int HardWithin = 200;

    /// <summary>
    /// The grade of each bot rated, by its id, among the <paramref name="ratings"/> at one ruleset: the hard mark set
    /// by the strongest of those whose ratings are not <paramref name="unconfirmed"/>, if any are, so that a bot rated
    /// on a few games alone, lucky in them, moves no other bot's grade (the user, 2026-12-04, of ratings "speculative,
    /// subject to confirmation"); by the strongest of all, else. An unconfirmed bot's grade is as unconfirmed.
    /// </summary>
    public static ImmutableDictionary<string, BotGrade> Graded(
        [Required] ImmutableDictionary<string, int> ratings,
        ImmutableHashSet<string>? unconfirmed = null
    )
    {
        ImmutableList<int> sure =
            [.. ratings.Where(rated => unconfirmed?.Contains(rated.Key) != true).Select(rated => rated.Value)];
        int strongest = (sure.IsEmpty ? ratings.Values : sure).DefaultIfEmpty(RandomRating).Max();
        return ratings.ToImmutableDictionary(
            rated => rated.Key,
            rated => rated.Value <= RandomRating + EasyWithin ? BotGrade.Easy
                : rated.Value >= strongest - HardWithin ? BotGrade.Hard
                : BotGrade.Medium
        );
    }

    /// <summary>
    /// Whether a bot <paramref name="built"/> hard or easy is <paramref name="rated"/> otherwise: built for a grade
    /// its games do not bear out. A bot built for no grade, medium, may be rated any.
    /// </summary>
    public static bool Unproven(BotGrade built, BotGrade rated) => built != BotGrade.Medium && built != rated;
}
