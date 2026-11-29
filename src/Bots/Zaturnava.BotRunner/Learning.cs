using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Bots.Learning;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.BotRunner;

/// <summary>
/// Trains a network to judge positions (<see cref="ValueNetwork"/>, which Athena plays by) on games played:
/// each game's history, as self-play writes it or a server gives it, replayed; each position seen from every
/// seat (<see cref="PositionEncoder"/>), and taught how the game went for that seat's team: won, drawn or
/// lost, and by how many points. Games of another ruleset, and games that did not end, are passed over. Every
/// position is learned from, not only those a turn begins with, as Athena looks through the rest of its turn
/// and judges positions in the middle of it too. Each round (<c>epoch</c>) works out what every position is
/// to be taught, then goes through them once, shuffled across games and seats (a game's positions taught one
/// after another would pull the network towards how that one game went), and how far off the network was on
/// average is written to
/// <paramref name="progress"/>. A network may start from one learned before, or from <see cref="Start"/>:
/// judging as Sage does, so that what it learns corrects Sage.
/// </summary>
internal sealed class Learning(IRulesApplying rules, TextWriter progress)
{
    private readonly IRulesApplying _rules = rules;
    private readonly TextWriter _progress = progress;

    /// <summary>
    /// A network that has learned nothing yet but judges as Sage does, by Sage's weights for the ruleset: its
    /// <paramref name="hidden"/> units change nothing until it learns; seeing the board square by square too, if
    /// <paramref name="seesBoard"/> (<see cref="PositionEncoder.SeesBoard"/>).
    /// </summary>
    public ValueNetwork Start([Range(1, int.MaxValue)] int hidden, [Required] Random random, bool seesBoard = false)
    {
        PositionEncoder encoder = new(this._rules, seesBoard);
        SageWeights weights = SageWeights.Learned.GetValueOrDefault(this._rules.Id, SageWeights.Default);
        return ValueNetwork.Judging(encoder.Size, hidden, encoder.Weighing(weights), ValueNetwork.MarginScale, random);
    }

    public async Task<ValueNetworkData> Learn(
        [Required] IEnumerable<string> histories,
        [Required] ValueNetwork network,
        [Required] LearningPace pace,
        [Required] Random random,
        CancellationToken cancellationToken
    )
    {
        PositionEncoder encoder = PositionEncoder.Fitting(this._rules, network.Inputs)!; // made, or read, to fit
        // each game encoded as soon as it is replayed, so that its states go at once: kept for every game till all
        // were replayed, a tournament's 476 Grand Legions games ran the machine out of memory (2026-11-28)
        List<Sequence> sequences = [];
        int unplayable = 0;
        int games = 0;
        int encoded = 0;
        foreach (GameHistory history in histories
            .Where(line => line.Length > 0)
            .Select(line => JsonSerializer.Deserialize<GameHistory>(line, JsonSerializerOptions.Web)!)
            .Where(history => history.RulesetId == this._rules.Id && history.Outcome is not null))
        {
            if (this.Replayed(history) is { } states)
            {
                ImmutableList<Sequence> seen = [.. SequencesOf(encoder, history, states)];
                sequences.AddRange(seen);
                encoded += seen.Sum(sequence => sequence.Inputs.Length);
            }
            else
            {
                unplayable++;
            }

            // a heartbeat, apart from the progress the result is read from, so that a long replay is seen to go on
            games++;
            await Console.Error.WriteLineAsync(
                string.Create(CultureInfo.InvariantCulture, $"replayed {games} games, {encoded} positions")
            );
        }

        if (unplayable > 0)
        {
            await this._progress.WriteLineAsync(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{unplayable} games left out: they no longer replay by the rules as they are now"
                )
            );
        }

        int positions = sequences.Sum(sequence => sequence.Inputs.Length);
        for (int epoch = 1; epoch <= pace.Epochs; epoch++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Console.Error.WriteLineAsync(
                string.Create(CultureInfo.InvariantCulture, $"epoch {epoch} of {pace.Epochs}, from {DateTime.Now:T}")
            );
            double error = sequences
                .SelectMany(sequence => TargetsOf(network, sequence, pace.Lambda)
                    .Select((target, at) => (Input: sequence.Inputs[at], target.Outcome, target.Margin))
                )
                .ToList()
                .OrderBy(_ => random.Next())
                .Sum(sample => Taught(network, sample.Input, sample.Outcome, sample.Margin, pace.Rate));
            await this._progress.WriteLineAsync(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"epoch {epoch}: {positions} positions, error {error / Math.Max(1, positions):0.####}"
                )
            );
        }

        return network.ToData(this._rules.Id);
    }

    /// <summary>
    /// The network taught one position; how far off it was, squared. The step is the rate shared out over how
    /// big the position's numbers are (normalized least mean squares): a position of big numbers (a late game's
    /// scores and counts) would otherwise move the network past what it is taught, further each time, until its
    /// numbers are no numbers at all.
    /// </summary>
    private static double Taught(
        ValueNetwork network,
        (int Index, double Value)[] input,
        double outcome,
        double margin,
        double rate
    ) =>
        network.Learn(input, outcome, margin, rate / (1 + input.Sum(entry => entry.Value * entry.Value)));

    /// <summary>
    /// What each position is taught (its λ-return, as temporal-difference learning has it): from the last
    /// back, how the game went, mixed with what the network now judges of the position after it, by
    /// <paramref name="lambda"/>. At 1, each is taught how the game went, alone; at 0, how the network judges
    /// the next position, alone, but the last.
    /// </summary>
    private static (double Outcome, double Margin)[] TargetsOf(ValueNetwork network, Sequence sequence, double lambda)
    {
        (double Outcome, double Margin)[] targets = new (double, double)[sequence.Inputs.Length];
        (double Outcome, double Margin) target = (sequence.Outcome, sequence.Margin);
        for (int at = targets.Length - 1; at >= 0; at--)
        {
            targets[at] = target;
            (double outcome, double margin) = network.Evaluate(sequence.Inputs[at]);
            target = (
                ((1 - lambda) * outcome) + (lambda * target.Outcome),
                ((1 - lambda) * margin) + (lambda * target.Margin)
            );
        }

        return targets;
    }

    /// <summary>The game as each seat saw it, position by position, with how it went for the seat's team.</summary>
    private static IEnumerable<Sequence> SequencesOf(
        PositionEncoder encoder,
        GameHistory history,
        ImmutableList<GameState> positions
    ) =>
        positions.Take(1).SelectMany(start => start.Seats.Select(seat => new Sequence(
            [.. positions.Select(state => encoder.Encode(state, seat.Id).ToArray())],
            OutcomeFor(start, history.Outcome!, seat.Id),
            LeadOf(start, history, seat.Id) / ValueNetwork.MarginScale
        )));

    /// <summary>
    /// The game replayed (<see cref="PositionsOf"/>); or none, if the rules no longer allow one of its actions
    /// (2026-11-25: a night's learning stopped on a game self-played before games kept what they were dealt, dealt
    /// anew from its seed by a catalogue since grown by the Shogi Knight, and so other armies).
    /// </summary>
    private ImmutableList<GameState>? Replayed(GameHistory history)
    {
        try
        {
            return this.PositionsOf(history);
        }
        catch (IllegalActionException)
        {
            return null;
        }
    }

    /// <summary>The game replayed: where it stood after each action, while it went on.</summary>
    private ImmutableList<GameState> PositionsOf(GameHistory history)
    {
        GameState start = ScenarioStart.StateOf(history.Actions, this._rules);
        return
        [
            .. history.Actions
                .Where((_, index) => ScenarioStart.IsReplayed(history.Actions, index))
                .Aggregate(
                    ImmutableList.Create(start),
                    (sofar, action) => sofar.Add(this._rules.Apply(sofar[^1], this._rules.Parse(action)).State)
                )
                .Where(state => state.Outcome is null),
        ];
    }

    /// <summary>1 if the seat's team won, -1 if it lost, 0 if no one did.</summary>
    private static double OutcomeFor(GameState state, HistoryOutcome outcome, SeatId seat) =>
        (outcome.Winners.IsEmpty, outcome.Winners.Any(winner => IsAllied(state, winner, seat))) switch
        {
            (true, _) => 0,
            (_, true) => 1,
            _ => -1,
        };

    /// <summary>The final points of the seat's team, less its enemies'.</summary>
    private static int LeadOf(GameState state, GameHistory history, SeatId seat) =>
        history.Seats.Sum(other => (IsAllied(state, other.Id, seat) ? 1 : -1) * other.Score);

    private static bool IsAllied(GameState state, int other, SeatId seat) =>
        state.Teams.AreAllied(new SeatId(other), seat);

    /// <summary>
    /// A game as one seat saw it, as a network sees each position, and how it went for that seat. Arrays, not
    /// immutable lists: every position of every game is held at once, and a list's tree takes several times
    /// the memory.
    /// </summary>
    private sealed record Sequence(
        (int Index, double Value)[][] Inputs,
        double Outcome,
        double Margin
    );
}

/// <summary>
/// How a network learns: in so many rounds (<see cref="Epochs"/>); by how much each position is taught how the
/// game went rather than what follows it (<see cref="Lambda"/>, from 0 to 1); and how big a step it takes
/// towards each (<see cref="Rate"/>).
/// </summary>
internal sealed record LearningPace(int Epochs, double Lambda, double Rate);
