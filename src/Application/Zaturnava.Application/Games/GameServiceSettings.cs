using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Players;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// <see cref="MaximumBotSteps"/> caps how many bot decisions a request to create a game or take an
/// action runs before it answers. The default is none: bots then play one
/// <see cref="GameService.Advance"/> at a time, at whatever pace the clients advance them, so that
/// people can follow every turn. A host for scripts or self-play may raise it.
/// <see cref="Timers"/> gives how long each timed decision a ruleset names may take, by name;
/// <see cref="DefaultTimer"/>, any it does not name. <see cref="AwayGrace"/> is how long a person may take
/// over a decision no timer limits before the others may vote to stop waiting for them. <see cref="FillWait"/> is how
/// long a game waits for people to take its open seats before the first of those seated may fill them with bots
/// (anyone seated may, after twice as long). <see cref="ReplaceWait"/> is how long, once a person away may be voted
/// on, before anyone at the game, not only the first to have arrived, may have a bot take their seat.
/// <see cref="GuestGamesKept"/> is how long a game not over with a guest at it is kept once nothing more happens;
/// <see cref="AwaitedGamesKept"/>, a game waiting for a signed-in player who has not signed in for as long.
/// </summary>
public sealed record GameServiceSettings(
    int MaximumBotSteps,
    TimeSpan DefaultTimer,
    ImmutableDictionary<string, TimeSpan> Timers
)
{
    public const int DefaultMaximumBotSteps = 0;

    public static readonly TimeSpan DefaultTimerLength = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan DefaultAwayGrace = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan DefaultFillWait = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan DefaultReplaceWait = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan DefaultGuestGamesKept = TimeSpan.FromHours(24);

    public static readonly TimeSpan DefaultAwaitedGamesKept = TimeSpan.FromDays(31);

    public static readonly GameServiceSettings Default = new(DefaultMaximumBotSteps, DefaultTimerLength, []);

    public TimeSpan GuestGamesKept { get; init; } = DefaultGuestGamesKept;

    public TimeSpan AwaitedGamesKept { get; init; } = DefaultAwaitedGamesKept;

    public TimeSpan AwayGrace { get; init; } = DefaultAwayGrace;

    public TimeSpan FillWait { get; init; } = DefaultFillWait;

    public TimeSpan ReplaceWait { get; init; } = DefaultReplaceWait;

    /// <summary>How strictly outside bots are held to good conduct.</summary>
    public BotConductSettings Conduct { get; init; } = BotConductSettings.Default;

    /// <summary>How long the decision timed by <paramref name="timer"/> may take.</summary>
    public TimeSpan LengthOf([Required] string timer) => this.Timers.GetValueOrDefault(timer, this.DefaultTimer);
}
