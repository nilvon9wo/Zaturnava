using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>
/// Which outside bots wait for invitations now, and the seats each is invited to (the user's spec of 2026-12-09,
/// point 3: never assumed available or willing). A bot waits by asking for its invitations with a long poll
/// (<see cref="Wait"/>): the request is held open until an invitation comes, or for as long as the bot asked, at most
/// <see cref="LongestWait"/>; so an idle bot asks about once a minute, and is answered at once when invited. It stays
/// available while it waits, and for <see cref="AvailableFor"/> after. Everything is kept in memory, by this host only,
/// so that asking costs the free server nothing but the request (the user, 2026-12-12: polling invites a DoS); after
/// a restart, invitations still standing are read back once from the games (<see cref="Prime"/>). Limits, so that no
/// bot, nor many, wear the server out: one request held open per bot; a bot asking without waiting, at most once each
/// <see cref="ShortestGap"/>; at most <see cref="MostWaiting"/> requests held open at once. A request beyond them is
/// refused, and counted against the bot (<see cref="RefusalsOf"/>).
/// </summary>
public sealed class OutsideBotLobby(TimeProvider clock)
{
    /// <summary>The longest a bot's request for invitations is held open.</summary>
    public static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(50);

    /// <summary>How long a bot stays available after its last request for invitations was answered.</summary>
    public static readonly TimeSpan AvailableFor = TimeSpan.FromSeconds(60);

    /// <summary>How often, at most, a bot may ask for invitations without waiting for them.</summary>
    public static readonly TimeSpan ShortestGap = TimeSpan.FromSeconds(10);

    /// <summary>The most requests for invitations held open at once, all bots together (Proposed).</summary>
    public const int MostWaiting = 200;

    private readonly TimeProvider _clock = clock;
    private readonly Lock _lock = new();
    private readonly Dictionary<PlayerId, Presence> _bots = [];
    private int _waiting;

    /// <summary>Whether the invitations standing in the games have been read back since this host started.</summary>
    public bool IsPrimed { get; private set; }

    /// <summary>Every bot available now (<see cref="IsAvailable"/>), in no order.</summary>
    public ImmutableList<PlayerId> Available
    {
        get
        {
            lock (this._lock)
            {
                return [.. this._bots.Where(bot => this.IsAvailable(bot.Value)).Select(bot => bot.Key)];
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="bot"/> waits for invitations now, or did within <see cref="AvailableFor"/>.
    /// </summary>
    public bool IsAvailable(PlayerId bot)
    {
        lock (this._lock)
        {
            return this._bots.TryGetValue(bot, out Presence? presence) && this.IsAvailable(presence);
        }
    }

    /// <summary>
    /// The games <paramref name="bot"/> said, when it last asked for invitations, that it plays, each a game's id
    /// (every size of it) or a ruleset's (that one alone); none, if it plays every game (the user, 2026-12-12: "there
    /// isn't any way to tell the system which games a bot plays").
    /// </summary>
    public ImmutableHashSet<string> GamesOf(PlayerId bot)
    {
        lock (this._lock)
        {
            return this._bots.TryGetValue(bot, out Presence? presence) ? presence.Games : [];
        }
    }

    /// <summary>
    /// Whether <paramref name="bot"/> plays the ruleset <paramref name="rulesetId"/>, of the game
    /// <paramref name="gameId"/> (<see cref="GamesOf"/>).
    /// </summary>
    public bool Plays(PlayerId bot, string rulesetId, string gameId)
    {
        ImmutableHashSet<string> games = this.GamesOf(bot);
        return games.IsEmpty || games.Contains(rulesetId) || games.Contains(gameId);
    }

    /// <summary>Keeps the games <paramref name="bot"/> says it plays (<see cref="GamesOf"/>).</summary>
    public void Declare(PlayerId bot, ImmutableHashSet<string> games)
    {
        lock (this._lock)
        {
            this.PresenceOf(bot).Games = games;
        }
    }

    /// <summary>
    /// How many of <paramref name="bot"/>'s requests for invitations were refused, since this host started.
    /// </summary>
    public int RefusalsOf(PlayerId bot)
    {
        lock (this._lock)
        {
            return this._bots.TryGetValue(bot, out Presence? presence) ? presence.Refusals : 0;
        }
    }

    /// <summary>
    /// Whether <paramref name="bot"/> tries a move not allowed in <paramref name="game"/> for the first time since this
    /// host started: a bot takes one strike for illegal moves in a game, however many it tries
    /// (<see cref="BotConduct.Struck"/>).
    /// </summary>
    public bool IsFirstIllegal(PlayerId bot, GameId game)
    {
        lock (this._lock)
        {
            return this.PresenceOf(bot).Illegal.Add(game);
        }
    }

    /// <summary>
    /// How many times, at most, a bot may send one move again, already taken, its answer lost (Proposed: a slow host
    /// may lose a few; more is a bot gone wrong).
    /// </summary>
    public const int MostRetries = 5;

    /// <summary>
    /// Whether <paramref name="bot"/>, sending again the move it took as action <paramref name="action"/> of
    /// <paramref name="game"/>, is within <see cref="MostRetries"/> for that move; counts it.
    /// </summary>
    public bool IsRetryTolerated(PlayerId bot, GameId game, int action)
    {
        lock (this._lock)
        {
            Presence presence = this.PresenceOf(bot);
            int retries = presence.Retries.TryGetValue(game, out (int Action, int Count) kept) && kept.Action == action
                ? kept.Count + 1
                : 1;
            presence.Retries[game] = (action, retries);
            return retries <= MostRetries;
        }
    }

    /// <summary>
    /// Whether a refusal of <paramref name="bot"/>'s request, just counted, makes <paramref name="refusalsPerStrike"/>
    /// more (<see cref="BotConductSettings.RefusalsPerStrike"/>), so that the bot takes a strike for asking too eagerly
    /// (<see cref="Misconduct.TooEager"/>).
    /// </summary>
    public bool IsStruckForRefusals(PlayerId bot, int refusalsPerStrike) =>
        this.RefusalsOf(bot) % refusalsPerStrike == 0;

    /// <summary>Keeps the invitations standing in the games, read back after this host started.</summary>
    public void Prime(IEnumerable<(PlayerId Bot, Invitation Invitation)> standing)
    {
        lock (this._lock)
        {
            foreach ((PlayerId bot, Invitation invitation) in standing)
            {
                this.Invite(bot, invitation);
            }

            this.IsPrimed = true;
        }
    }

    /// <summary>Invites <paramref name="bot"/> to the seat, answering at once its request held open, if any.</summary>
    public void Invite(PlayerId bot, Invitation invitation)
    {
        lock (this._lock)
        {
            Presence presence = this.PresenceOf(bot);
            presence.Invitations = presence.Invitations.Add(invitation);
            _ = presence.Invited.TrySetResult();
        }
    }

    /// <summary>Takes back the invitation to the seat, whoever it was for: taken, or given to another.</summary>
    public void Withdraw(GameId game, SeatId seat)
    {
        lock (this._lock)
        {
            foreach (Presence presence in this._bots.Values)
            {
                presence.Invitations =
                    [.. presence.Invitations.Where(invitation => invitation.Game != game || invitation.Seat != seat)];
            }
        }
    }

    /// <summary>
    /// The seats <paramref name="bot"/> is invited to: at once, if any, or if it asks without waiting; else once one
    /// comes, or once <paramref name="wait"/> (at most <see cref="LongestWait"/>) has passed, none. Refused (none at
    /// all), if the bot has a request held open already, asks again without waiting sooner than
    /// <see cref="ShortestGap"/>, or too many requests are held open.
    /// </summary>
    public async Task<ImmutableList<Invitation>?> Wait(
        PlayerId bot,
        TimeSpan wait,
        CancellationToken cancellationToken
    )
    {
        TimeSpan held = TimeSpan.FromTicks(Math.Clamp(wait.Ticks, 0, LongestWait.Ticks));
        Task invited;
        lock (this._lock)
        {
            Presence presence = this.PresenceOf(bot);
            DateTimeOffset now = this._clock.GetUtcNow();
            bool isRefused = presence.IsWaiting
                || (held == TimeSpan.Zero && presence.Invitations.IsEmpty && now - presence.Answered < ShortestGap)
                || (held > TimeSpan.Zero && this._waiting >= MostWaiting);
            if (isRefused)
            {
                presence.Refusals++;
                return null;
            }

            if (!presence.Invitations.IsEmpty || held == TimeSpan.Zero)
            {
                presence.Answered = now;
                return [.. presence.Invitations];
            }

            presence.IsWaiting = true;
            this._waiting++;
            if (presence.Invited.Task.IsCompleted)
            {
                presence.Invited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            invited = presence.Invited.Task;
        }

        try
        {
            _ = await Task.WhenAny(invited, Task.Delay(held, this._clock, cancellationToken));
        }
        finally
        {
            lock (this._lock)
            {
                this._waiting--;
                this._bots[bot].IsWaiting = false;
                this._bots[bot].Answered = this._clock.GetUtcNow();
            }
        }

        lock (this._lock)
        {
            return [.. this._bots[bot].Invitations];
        }
    }

    private bool IsAvailable(Presence presence) =>
        presence.IsWaiting || this._clock.GetUtcNow() - presence.Answered <= AvailableFor;

    private Presence PresenceOf(PlayerId bot)
    {
        if (!this._bots.TryGetValue(bot, out Presence? presence))
        {
            presence = new Presence();
            this._bots[bot] = presence;
        }

        return presence;
    }

    /// <summary>
    /// What is kept of a bot: its invitations, whether it waits, when it was last answered, the games it plays.
    /// </summary>
    private sealed class Presence
    {
        public ImmutableHashSet<Invitation> Invitations { get; set; } = [];

        public TaskCompletionSource Invited { get; set; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsWaiting { get; set; }

        public DateTimeOffset Answered { get; set; } = DateTimeOffset.MinValue;

        public int Refusals { get; set; }

        public HashSet<GameId> Illegal { get; } = [];

        /// <summary>In each game, the last move sent again, by its place among the actions, and how often.</summary>
        public Dictionary<GameId, (int Action, int Count)> Retries { get; } = [];

        public ImmutableHashSet<string> Games { get; set; } = [];
    }
}
