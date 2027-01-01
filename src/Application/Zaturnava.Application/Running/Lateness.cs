using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using Net.NowhereAtAll.Zaturnava.Application.Games;

namespace Net.NowhereAtAll.Zaturnava.Application.Running;

/// <summary>
/// The bots' late decisions in each game on this host, with how many each made in all, kept until reported: a bot late
/// to move is a bug to be found, not hidden by a move played for it (the user, 2027-01-01: "the server should keep a
/// record if bots are late to move and create a high priority bug report at the end of the game saying which bots,
/// how frequently and how long, as well as any other data which might useful or interesting (such as CPU, memory,
/// etc.)"). Of a game with none late, only how many each bot made, so that little is kept.
/// </summary>
public sealed class Lateness
{
    private readonly Lock _lock = new();
    private readonly Dictionary<GameId, Kept> _games = [];

    /// <summary>The decision, counted under its game and bot, and kept if late.</summary>
    public void Record([Required] Decided decided)
    {
        lock (this._lock)
        {
            Kept kept = this._games.GetValueOrDefault(decided.Game, Nothing);
            this._games[decided.Game] = new Kept(
                kept.Counts.SetItem(decided.Bot, kept.Counts.GetValueOrDefault(decided.Bot) + 1),
                decided.IsLate ? kept.Late.Add(decided) : kept.Late
            );
        }
    }

    /// <summary>Each game with a late decision kept, and when the first of them was.</summary>
    public ImmutableList<(GameId Game, DateTimeOffset Since)> Late()
    {
        lock (this._lock)
        {
            return
            [
                .. this._games
                    .Where(game => !game.Value.Late.IsEmpty)
                    .Select(game => (game.Key, game.Value.Late[0].At)),
            ];
        }
    }

    /// <summary>What a report of the game's late decisions says (<see cref="Summary"/>); none kept after.</summary>
    public string Take([Required] GameId game, bool isOver)
    {
        Kept kept;
        lock (this._lock)
        {
            kept = this._games.GetValueOrDefault(game, Nothing);
            _ = this._games.Remove(game);
        }

        return Summary(game, kept, isOver);
    }

    /// <summary>What is kept of a game before any of its decisions.</summary>
    private static readonly Kept Nothing = new([], []);

    /// <summary>
    /// For each bot late in the game, how many of its decisions were late, of how many, the longest and the average of
    /// them, of the time it was given, and how many it never answered; then the host's processor time and memory as
    /// the latest ended.
    /// </summary>
    private static string Summary(GameId game, Kept kept, bool isOver)
    {
        StringBuilder text = new();
        _ = text.Append(
            CultureInfo.InvariantCulture,
            $"HIGH PRIORITY: bots late to move in game {game.Value} ({(isOver ? "over" : "still going")}):"
        );
        foreach (IGrouping<string, Decided> bot in kept.Late.GroupBy(decided => decided.Bot))
        {
            _ = text.Append(
                CultureInfo.InvariantCulture,
                $" {bot.Key}: {bot.Count()} of {kept.Counts.GetValueOrDefault(bot.Key)} late, longest "
                    + $"{bot.Max(each => each.Took).TotalSeconds:0.0} s, average "
                    + $"{bot.Average(each => each.Took.TotalSeconds):0.0} s, given "
                    + $"{bot.First().Limit.TotalSeconds:0} s, {bot.Count(each => each.IsStopped)} asked to stop, "
                    + $"{bot.Count(each => !each.IsAnswered)} never answered;"
            );
        }

        if (kept.Late.LastOrDefault() is { } last)
        {
            _ = text.Append(
                CultureInfo.InvariantCulture,
                $" host: processor time {last.Processor.TotalMinutes:0.0} min, memory {last.Memory / (1024 * 1024)} MB."
            );
        }

        return text.ToString();
    }

    /// <summary>How many decisions each bot made in a game, and those of them late.</summary>
    private sealed record Kept(ImmutableDictionary<string, int> Counts, ImmutableList<Decided> Late);
}

/// <summary>
/// One bot's decision: in which game, by which bot, how long it took of the time it was given, whether it answered
/// at all, and the host's processor time and memory in use as it ended.
/// </summary>
public sealed record Decided(
    GameId Game,
    string Bot,
    TimeSpan Took,
    TimeSpan Limit,
    bool IsAnswered,
    TimeSpan Processor,
    long Memory,
    DateTimeOffset At
)
{
    /// <summary>Whether the host had to ask it to stop, its own searches not stopping it in time.</summary>
    public bool IsStopped { get; init; }

    /// <summary>Whether it was asked to stop, took longer than it was given, or never answered.</summary>
    public bool IsLate => this.IsStopped || !this.IsAnswered || this.Took > this.Limit;
}
