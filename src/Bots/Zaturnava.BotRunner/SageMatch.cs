using System.Collections.Immutable;
using System.Globalization;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.BotRunner;

/// <summary>
/// Sage with one set of weights against Sage with another, over <paramref name="games"/> games with each
/// in the first seat's team and as many with each in the other, in parallel: which won each game, by its
/// result, or on points, where it ran out of steps. While they play, how far they have got is written to
/// <paramref name="progress"/>, if given, every <paramref name="every"/> (five minutes, unless said): the user,
/// 2026-12-29, "giving some sort of output at least every 5 minutes so we can see it isn't stuck and perhaps have
/// some idea what it is doing/learning". Each game's dice and bots are drawn from <paramref name="seed"/> and the
/// game's number, so that the same seed plays the same games, however they interleave (2026-12-31: one set of dice
/// and the shared random numbers, drawn from by games in parallel, played other games each run).
/// </summary>
internal sealed class SageMatch(
    IRulesApplying rules,
    int seed,
    int games,
    int maximumSteps,
    TextWriter? progress = null,
    TimeSpan? every = null
)
{
    private readonly IRulesApplying _rules = rules;
    private readonly int _seed = seed;
    private readonly int _games = games;
    private readonly int _maximumSteps = maximumSteps;
    private readonly TextWriter? _progress = progress is null ? null : TextWriter.Synchronized(progress);
    private readonly TimeSpan _every = every ?? TimeSpan.FromMinutes(5);

    /// <summary>
    /// How many games the <paramref name="candidate"/> won, and lost, against the <paramref name="current"/>.
    /// </summary>
    public async Task<(int Won, int Lost)> Play(
        SageWeights candidate,
        SageWeights current,
        CancellationToken cancellationToken
    )
    {
        int[] tally = new int[3]; // done, won, lost
        int total = 2 * this._games;
        using CancellationTokenSource ended = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task beating = this.Beat(candidate, current, tally, total, ended.Token);
        ImmutableList<int> margins =
        [
            .. await Task.WhenAll(
                Enumerable.Range(0, total).Select(game => Task.Run(
                    async () =>
                    {
                        int margin = await this.MarginOf(candidate, current, game, cancellationToken);
                        int sign = Math.Sign(margin);
                        _ = Interlocked.Increment(ref tally[0]);
                        _ = Interlocked.Add(ref tally[1], (sign + 1) / 2); // a win
                        _ = Interlocked.Add(ref tally[2], (1 - sign) / 2); // a loss
                        return margin;
                    },
                    cancellationToken
                ))
            ),
        ];
        await ended.CancelAsync();
        await beating;
        return (margins.Count(margin => margin > 0), margins.Count(margin => margin < 0));
    }

    /// <summary>
    /// What a heartbeat says: the weight tried and to what (or, where more than one differs, the tuned weights
    /// against the shipped), the games done of <paramref name="total"/>, won and lost so far by the candidate, and the
    /// minutes since they began.
    /// </summary>
    internal static string Heartbeat(
        SageWeights candidate,
        SageWeights current,
        int done,
        int total,
        int won,
        int lost,
        TimeSpan elapsed
    )
    {
        ImmutableList<int> differing =
        [
            .. Enumerable.Range(0, current.Values.Count)
                .Where(each => !candidate.Values[each].Equals(current.Values[each])),
        ];
        string tried = differing is [var index]
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{current.Names[index]} {current.Values[index]:0.###} to {candidate.Values[index]:0.###}"
            )
            : "the tuned weights against the shipped";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"   ... {tried}: {done} of {total} games, won {won}, lost {lost}, {elapsed.TotalMinutes:0} min"
        );
    }

    /// <summary>A heartbeat every so often, until the games end (<paramref name="ended"/>).</summary>
    private async Task Beat(
        SageWeights candidate,
        SageWeights current,
        int[] tally,
        int total,
        CancellationToken ended
    )
    {
        if (this._progress is not { } progress)
        {
            return;
        }

        DateTime began = DateTime.UtcNow;
        while (await this.Ticked(ended))
        {
            await progress.WriteLineAsync(Heartbeat(
                candidate,
                current,
                Volatile.Read(ref tally[0]),
                total,
                Volatile.Read(ref tally[1]),
                Volatile.Read(ref tally[2]),
                DateTime.UtcNow - began
            ));
        }
    }

    /// <summary>Whether the time for another heartbeat came before the games ended.</summary>
    private async Task<bool> Ticked(CancellationToken ended)
    {
        _ = await Task.WhenAny(Task.Delay(this._every, ended)); // ended early, not thrown
        return !ended.IsCancellationRequested;
    }

    /// <summary>
    /// How far the team of <paramref name="seat"/> came out ahead at the end: one game won, or lost, if the
    /// game was won; else what it scored, less what the other team did.
    /// </summary>
    internal static int MarginOf(GameState final, SeatId seat) =>
        (final.Outcome, final.Outcome?.Winners.Contains(seat)) switch
        {
            ({ Winners.IsEmpty: false }, true) => 1,
            ({ Winners.IsEmpty: false }, _) => -1,
            _ => final.Scores.Sum(score => final.Teams.AreAllied(score.Key, seat) ? score.Value : -score.Value),
        };

    private async Task<int> MarginOf(
        SageWeights candidate,
        SageWeights current,
        int game,
        CancellationToken cancellationToken
    )
    {
        GameState start = this._rules.CreateInitialState();
        SeatId first = start.Seats[0].Id;
        SeatId candidateSeat = game % 2 == 0
            ? first
            : start.Seats.First(seat => !start.Teams.AreAllied(seat.Id, first)).Id;
        // the game's own numbers, from the seed and the game's number: its dice, and each seat's bot
        Random drawn = new(HashCode.Combine(this._seed, game));
        ImmutableList<IDeciding> players =
        [
            .. start.Seats.Select(seat => new SageBot(
                new Random(drawn.Next()),
                start.Teams.AreAllied(seat.Id, candidateSeat) ? candidate : current
            )),
        ];
        Played played = await DecisionLoop.PlayAll(
            this._rules,
            players,
            new RandomDice(new Random(drawn.Next())),
            this._maximumSteps,
            cancellationToken
        );
        return MarginOf(played.State, candidateSeat);
    }
}
