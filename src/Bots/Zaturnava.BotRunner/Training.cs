using System.Globalization;
using Net.NowhereAtAll.Zaturnava.Bots;

namespace Net.NowhereAtAll.Zaturnava.BotRunner;

/// <summary>
/// Tunes Sage's weights by playing it against itself: each round, each weight in turn is nudged up - and,
/// if that does not win, down, unless it is nothing already - and a nudge is kept when Sage with it beats
/// Sage without it (<paramref name="match"/>) clearly enough: winning more than it loses by twice the
/// spread chance alone would give (the square root of the games won or lost), as two evenly matched would
/// so win about one time in forty-four. What each nudge did is written to <paramref name="progress"/>, as it
/// goes.
/// </summary>
/// <remarks>
/// Proposed. It was a tenth of the games won or lost; but over 60 games that let a nudge changing nothing at all
/// be kept (35 won to 25), and with some forty nudges a round, several such each round.
/// </remarks>
internal sealed class Training(
    Func<SageWeights, SageWeights, CancellationToken, Task<(int Won, int Lost)>> match,
    TextWriter progress
)
{
    /// <summary>
    /// How a tuning paused begins its line saying the step to go on from (scripts/sage-rounds.py).
    /// </summary>
    public const string NextStep = "paused; next step ";

    private const double Spreads = 2;
    private const double Up = 1.3;
    private const double Down = 0.7;
    private const double FromNothing = 0.3;

    private readonly Func<SageWeights, SageWeights, CancellationToken, Task<(int Won, int Lost)>> _match = match;
    private readonly TextWriter _progress = TextWriter.Synchronized(progress);

    public Task<SageWeights> Tune(SageWeights start, int rounds, CancellationToken cancellationToken) =>
        this.Tune(start, rounds, 1, () => false, cancellationToken);

    /// <summary>
    /// The weights tuned from <paramref name="start"/>, from the step numbered <paramref name="first"/> (each weight of
    /// each round a step, counted from 1), until the steps are done or, before one begins, it is to pause
    /// (<paramref name="isPausing"/>): then it says which step is next, for a later run to go on from, so that one
    /// tuning never holds the background run for half a day (the user, 2026-12-29: "save-and-yield after every step").
    /// </summary>
    public async Task<SageWeights> Tune(
        SageWeights start,
        int rounds,
        int first,
        Func<bool> isPausing,
        CancellationToken cancellationToken
    )
    {
        SageWeights tuned = start;
        IEnumerable<(int Round, int Index, int Number)> steps = Enumerable
            .Range(1, rounds)
            .SelectMany(round => start.Names.Select((_, index) => (Round: round, Index: index)))
            .Select((step, at) => (step.Round, step.Index, Number: at + 1))
            .Skip(first - 1);
        foreach ((int round, int index, int number) in steps)
        {
            if (isPausing())
            {
                await this._progress.WriteLineAsync(
                    string.Create(CultureInfo.InvariantCulture, $"{NextStep}{number}")
                );
                return tuned;
            }

            tuned = await this.Nudged(tuned, round, index, cancellationToken);
        }

        return tuned;
    }

    /// <summary>The weights with the one at <paramref name="index"/> nudged up, or else down, if either wins.</summary>
    private async Task<SageWeights> Nudged(
        SageWeights current,
        int round,
        int index,
        CancellationToken cancellationToken
    )
    {
        double value = current.Values[index];
        SageWeights up = current.With(index, value > 0 ? value * Up : FromNothing);
        SageWeights down = current.With(index, value * Down);
        // both played at once, the up kept first, as before: one nudge's games alone left most cores idle while
        // its slowest games ended (2026-12-29: 3 of 16 busy, eleven hours into a Grand Legions round)
        Task<SageWeights?> upKept = this.Kept(current, up, round, index, cancellationToken);
        Task<SageWeights?> downKept = value == 0 // none lower
            ? Task.FromResult<SageWeights?>(null)
            : this.Kept(current, down, round, index, cancellationToken);
        return await upKept ?? await downKept ?? current;
    }

    /// <summary>The candidate, if it beats the current weights clearly enough; else null.</summary>
    private async Task<SageWeights?> Kept(
        SageWeights current,
        SageWeights candidate,
        int round,
        int index,
        CancellationToken cancellationToken
    )
    {
        (int won, int lost) = await this._match(candidate, current, cancellationToken);
        bool isKept = won - lost > Spreads * Math.Sqrt(won + lost);
        await this._progress.WriteLineAsync(
            string.Create(
                CultureInfo.InvariantCulture,
                $"round {round}, {current.Names[index]} {current.Values[index]:0.###} to "
                    + $"{candidate.Values[index]:0.###}: won {won}, lost {lost}{(isKept ? ", kept" : string.Empty)}"
            )
        );
        return isKept ? candidate : null;
    }
}
