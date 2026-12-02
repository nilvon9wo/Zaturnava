using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Picks any action it may, uniformly at random: the baseline every smarter bot must beat. Only a proposal to end
/// the game it answers as every bot does, so as not to keep people playing on at random.
/// </summary>
public sealed class RandomBot(Random random) : IBotPlaying
{
    public const string BotId = "random";

    private readonly Random _random = random;

    public BotProfile Profile { get; } = new(
        BotId,
        "Random",
        "Aimless. Picks any legal move, roll or pass, wholly at random. Agrees to end the game only if its team "
            + "leads, and plays on long after a game looks lost. As an ally: no help, and may hand the enemy points. "
            + "As an enemy: no threat but by chance; a gentle first opponent. A plain algorithm: no AI.",
        UsesAi: false
    )
    {
        Grade = BotGrade.Easy,
    };

    /// <summary>Any chance, or none, at random.</summary>
    public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken)
    {
        int pick = this._random.Next(request.LegalActions.Count + 1);
        return cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<GameAction?>(cancellationToken)
            : Task.FromResult(pick < request.LegalActions.Count ? request.LegalActions[pick] : null);
    }

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken)
    {
        ImmutableList<GameAction> choices = Playable.Of(request);
        return cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<GameAction>(cancellationToken)
            : Task.FromResult(Ending.AnswerTo(request, Temper.Dogged) ?? choices[this._random.Next(choices.Count)]);
    }
}
