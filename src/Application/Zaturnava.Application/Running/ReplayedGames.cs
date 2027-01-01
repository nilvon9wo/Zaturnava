using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Application.Running;

/// <summary>
/// The last replay of each game this host has read or saved, so that a game is replayed once for each version it is
/// saved at, not once for every request that reads it (the user, 2026-12-23: "IF A GAME IS NOT RECEIVING REQUESTS, I
/// EXPECT IT TO BE DORMANT"; report 989d89de, the lobby frozen by replays). A replay is good while the game's stored
/// version is the one it replayed and its rules are the same: every save counts a version, and the rest of what is
/// kept beside a game (whether it is over, who decides) is taken from the record read, never from the replay. One per
/// host, in memory, as <see cref="GameGate"/> is; at most <see cref="Most"/> games kept, and none unread for
/// <see cref="Idle"/>, the rest replayed again. A game no one watches is so let go of, and its memory with it (the
/// user, 2027-01-01, the host's memory near its limit long after the game was left: "I expected that unwatched, the
/// game would stop being played and the garbage collector would remove it from memory").
/// </summary>
/// <param name="now">The time, as the host's clock tells it; the system's, unless a test sets it.</param>
public sealed class ReplayedGames(Func<DateTimeOffset>? now = null)
{
    /// <summary>The most games kept: past it, all are let go of, and each replayed again as it is next read.</summary>
    public const int Most = 16;

    /// <summary>How long a game is kept unread: ten minutes.</summary>
    public static readonly TimeSpan Idle = TimeSpan.FromMinutes(10);

    private readonly Func<DateTimeOffset> _now = now ?? (() => DateTimeOffset.UtcNow);
    private readonly Lock _lock = new();
    private readonly Dictionary<GameId, Kept> _kept = [];

    /// <summary>A game kept: the rules that replayed it, the replay, and when it was last read.</summary>
    private readonly record struct Kept(IRulesApplying Offered, GameSnapshot Snapshot, DateTimeOffset Read);

    /// <summary>How many games are kept.</summary>
    public int Count
    {
        get
        {
            lock (this._lock)
            {
                return this._kept.Count;
            }
        }
    }

    /// <summary>
    /// The game <paramref name="record"/> describes, as last replayed by <paramref name="offered"/> at its version,
    /// with the record read; none, if it was not, or was at another version.
    /// </summary>
    public GameSnapshot? Find([Required] GameRecord record, [Required] IRulesApplying offered)
    {
        lock (this._lock)
        {
            if (!this._kept.TryGetValue(record.Id, out Kept kept)
                || kept.Snapshot.Record.Version != record.Version
                || !ReferenceEquals(kept.Offered, offered))
            {
                return null;
            }

            this._kept[record.Id] = kept with { Read = this._now() };
            return kept.Snapshot with { Record = record };
        }
    }

    /// <summary>
    /// Keeps <paramref name="snapshot"/>, replayed by <paramref name="offered"/>, as its game's, letting go of every
    /// game unread for <see cref="Idle"/>.
    /// </summary>
    public void Keep([Required] GameSnapshot snapshot, [Required] IRulesApplying offered)
    {
        lock (this._lock)
        {
            DateTimeOffset now = this._now();
            foreach (GameId idle in this._kept.Where(each => now - each.Value.Read > Idle).Select(each => each.Key)
                .ToList())
            {
                _ = this._kept.Remove(idle);
            }

            if (this._kept.Count >= Most && !this._kept.ContainsKey(snapshot.Record.Id))
            {
                this._kept.Clear();
            }

            this._kept[snapshot.Record.Id] = new Kept(offered, snapshot, now);
        }
    }
}
