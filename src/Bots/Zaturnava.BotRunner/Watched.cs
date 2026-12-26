using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.BotRunner;

/// <summary>
/// A player, each position it is asked to decide in told to <paramref name="seen"/> first, so that a game's progress
/// may be shown while it is played (the user, 2026-12-26: an arena's heartbeat "doesn't suggest anything ... it could
/// be useful to see current scores, number of pieces left, collective value of piece left").
/// </summary>
internal class Watched(IDeciding player, Action<GameState> seen) : IDeciding
{
    private readonly IDeciding _player = player;
    private readonly Action<GameState> _seen = seen;

    /// <summary>
    /// The player, watched: as a bot, if it is one, so that what it is (its family's army, say) still counts.
    /// </summary>
    public static IDeciding Of([Required] IDeciding player, [Required] Action<GameState> seen) =>
        player is IBotPlaying bot ? new WatchedBot(bot, seen) : new Watched(player, seen);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken)
    {
        this._seen(request.State);
        return this._player.Decide(request, cancellationToken);
    }

    public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        this._player.Seize(request, cancellationToken);

    private sealed class WatchedBot(IBotPlaying bot, Action<GameState> seen) : Watched(bot, seen), IBotPlaying
    {
        public BotProfile Profile { get; } = bot.Profile;

        public bool Knows([Required] IRulesApplying rules) => bot.Knows(rules);
    }
}
