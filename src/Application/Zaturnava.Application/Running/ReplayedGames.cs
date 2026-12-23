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
/// host, in memory, as <see cref="GameGate"/> is; at most <see cref="Most"/> games kept, the rest replayed again.
/// </summary>
public sealed class ReplayedGames
{
    /// <summary>The most games kept: past it, all are let go of, and each replayed again as it is next read.</summary>
    public const int Most = 256;

    private readonly Lock _lock = new();
    private readonly Dictionary<GameId, (IRulesApplying Offered, GameSnapshot Snapshot)> _kept = [];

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
            return this._kept.TryGetValue(record.Id, out (IRulesApplying Offered, GameSnapshot Snapshot) kept)
                && kept.Snapshot.Record.Version == record.Version
                && ReferenceEquals(kept.Offered, offered)
                    ? kept.Snapshot with { Record = record }
                    : null;
        }
    }

    /// <summary>Keeps <paramref name="snapshot"/>, replayed by <paramref name="offered"/>, as its game's.</summary>
    public void Keep([Required] GameSnapshot snapshot, [Required] IRulesApplying offered)
    {
        lock (this._lock)
        {
            if (this._kept.Count >= Most && !this._kept.ContainsKey(snapshot.Record.Id))
            {
                this._kept.Clear();
            }

            this._kept[snapshot.Record.Id] = (offered, snapshot);
        }
    }
}
