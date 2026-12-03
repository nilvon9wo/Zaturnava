using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Midas, a little less careless (Stated 2026-11-13: "A less careless Midas might be an additional bot"): rich and
/// greedy, like the king who learned caution only from his ruin, it takes whichever legal action scores the most at
/// once, as Midas does; but among those that score as much, or when nothing scores, it would rather make one that
/// leaves none of its team's pieces newly open to capture (Proposed: no more exposed, as <see cref="Careful"/> weighs
/// the worst an enemy could do in reply, than before), choosing at random among those, and only if there are none at
/// random among all. It still never weighs what it gives away for what it grabs, if nothing as good is safe. It trades
/// prisoners, answers proposals and seizes chances as Midas.
/// </summary>
public sealed class CroesusBot(Random random) : IBotPlaying
{
    public const string BotId = "croesus";

    private readonly Random _random = random;

    public BotProfile Profile { get; } = new(
        BotId,
        "Croesus",
        "Greedy, a little careful. Takes whatever scores the most right now, without asking what it might lose "
            + "for it, unless something scoring as much is safer; when nothing scores, it moves at random, but among "
            + "moves that leave no piece newly open to capture. Trades prisoners only at a profit. As an ally: scores "
            + "quickly, but may trade a strong piece for a weak one. As an enemy: grabs any bait, so a guarded piece "
            + "left in its reach is a trap it will walk into. A plain algorithm: no AI.",
        UsesAi: false
    );

    /// <summary>A chance that gains its team points (<see cref="Chances"/>).</summary>
    public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        Chances.Gainful(request, cancellationToken);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<GameAction>(cancellationToken)
            : Task.FromResult(
                Ending.AnswerTo(request)
                    ?? Trading.AnswerTo(request, 0, ByWorth.AndPoints)
                    ?? Trading.TradesOf(request, ByWorth.AndPoints)
                        .Where(trade => trade.Gain > 0)
                        .MaxBy(trade => trade.Gain)?.Offer
                    ?? this.Played(request)
            );

    /// <summary>
    /// Of Midas's choices, whether they score the most or nothing scores, those that leave the team no more exposed
    /// than now, if any do (the user's report of 2026-11-29, #449: of the cells its Rook could escape to, all scoring
    /// alike, Croesus chose one where Yellow's Rook took it at once).
    /// </summary>
    private GameAction Played(DecisionRequest request)
    {
        ImmutableList<GameAction> choices = Greedy.Choices(request);
        ImmutableList<GameAction> safe = Safe(request, choices);
        ImmutableList<GameAction> kept = safe.IsEmpty ? choices : safe;
        return kept[this._random.Next(kept.Count)];
    }

    /// <remarks>
    /// Nor any that gives a piece away (<see cref="Careful.Hangs"/>), though the exposure counts no more: the user's
    /// report of 2026-12-01, #446, where Croesus's Boat stepped to where a Yellow Pawn took it for nothing, Yellow
    /// having more to take already.
    /// </remarks>
    private static ImmutableList<GameAction> Safe(DecisionRequest request, ImmutableList<GameAction> choices)
    {
        int now = Careful.Exposure(request, request.State);
        return
        [
            .. choices.Where(action =>
                !Careful.Hangs(request, action)
                && Careful.Exposure(request, request.Rules.ApplyLegal(request.State, action).State) <= now
            ),
        ];
    }
}
