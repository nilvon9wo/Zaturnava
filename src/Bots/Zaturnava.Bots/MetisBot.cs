using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Plays for position alone (the user, 2026-12-03: "some bots which don't care about points at all and only play for
/// position so that we have a basis for comparison and can try to then optimize the inbetween"): as Sage does, but
/// weighing no side's points scored (<see cref="Positional"/>), only what stands on the board, what it attacks and
/// what is at stake, and a game won or lost once it ends. Rated beside Sage, it shows what points are worth weighing.
/// Named for the Titaness of craft and counsel, Athena's mother. Built hard, as Sage is: graded medium, rated 2640 at
/// Chaturaji 2027, it set the bar for hard above Pythia and Athena, who were offered as medium, and a custom game asked
/// for hard bots seated Midas (the user's report of 2026-12-04, e5e84868).
/// </summary>
public sealed class MetisBot(Random random) : IBotPlaying
{
    public const string BotId = "metis";

    private readonly SageBot _sage = new(
        random,
        Positional(SageWeights.Default),
        SageWeights.Learned.ToImmutableDictionary(learned => learned.Key, learned => Positional(learned.Value))
    );

    public BotProfile Profile { get; } = new(
        BotId,
        "Metis",
        "Positional. Plays as Sage does, weighing the whole board and planning the rest of its turn, dice included, "
            + "but never counts the points scored: only pieces, leaders, prisoners, thrones, and what each side "
            + "could take next. Wants to win, but takes a piece for what losing it costs the enemy, not for its "
            + "points. An experiment, for comparison with Sage. As an ally: steady, keeps its pieces well placed. "
            + "As an enemy: patient, hard to dislodge. A plain algorithm: no AI.",
        UsesAi: false
    )
    {
        Grade = BotGrade.Hard,
    };

    /// <summary>The weights, but weighing no side's points.</summary>
    internal static SageWeights Positional([Required] SageWeights weights) => weights with { Score = Sided.Alike(0) };

    /// <summary>A chance that gains its team points (<see cref="Chances"/>): taken, as a gift costs nothing.</summary>
    public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        this._sage.Seize(request, cancellationToken);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        this._sage.Decide(request, cancellationToken);
}
