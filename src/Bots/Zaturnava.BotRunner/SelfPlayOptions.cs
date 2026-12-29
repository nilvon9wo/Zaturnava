using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Net.NowhereAtAll.Zaturnava.BotRunner;

/// <summary>
/// What to play: <c>--ruleset</c> (default chaturaji-2027), <c>--bots</c> (one id per seat, comma-separated;
/// default every seat random), <c>--games</c> (default 100), <c>--max-steps</c> per game (default
/// 1000), and <c>--out</c>, the file to write (default standard output). With <c>--train</c>, the number of
/// rounds, it tunes Sage's weights for the ruleset instead (<see cref="Training"/>), each nudge tried over
/// <c>--games</c> games with each set of weights on each side, and writes the weights tuned: from those in the file
/// <c>--tune-from</c> names, if any, from the step <c>--first-step</c> (default 1), and only <c>--steps</c> steps,
/// if set.
/// <c>--bot-assembly</c> names an assembly of one's own bots (<see cref="BotAssembly"/>), to seat by their
/// ids beside ours; <c>--network</c>, a network's file for Athena to play by, rather than the one she was
/// built with. With <c>--learn</c>, the files of game histories to learn from (comma-separated), it trains
/// a network to judge the ruleset's positions instead (<see cref="Learning"/>), and writes it: starting from
/// the network in the file <c>--from</c> names, or else from one judging as Sage does, with <c>--hidden</c>
/// units (default 32); in <c>--epochs</c> rounds (default 8), each position taught how the game went by
/// <c>--lambda</c> (default 1) and what follows it by the rest, in steps of <c>--rate</c> (default 0.1),
/// shared out over how big each position's numbers are. With <c>--list bots</c>, it writes the id of each of our bots
/// that plays the ruleset instead, one to a line: those a tournament may rate (scripts/rate-bots.py). With
/// <c>--seed</c>, each game rolls dice of its own, from the seed and its number, and the games are written in order
/// (<see cref="SelfPlay"/>): played again with the same seed, each game rolls the same dice. With <c>--starts</c>, a
/// file of games played before, each game is played on from one of them, where it first came down to
/// <c>--pieces</c> pieces or fewer (default 8) as a turn began (<see cref="Starts"/>). With <c>--view board</c>, a
/// network learned afresh sees the board square by square too, not only summed up
/// (<see cref="Bots.Learning.PositionEncoder.SeesBoard"/>). With <c>--weigh</c>, a file of Sage's weights, it plays
/// Sage by them against Sage by the weights shipped for the ruleset instead, over <c>--games</c> games with each on
/// each side (<see cref="SageMatch"/>), and writes how many each won, as JSON: the background run's check before it
/// ships weights it tuned. With <c>--live</c>, a file, the games still playing are written there as they go, a line
/// each (<see cref="SelfPlay.Progress"/>), and it is taken away once all have ended.
/// </summary>
internal sealed record SelfPlayOptions(
    string RulesetId,
    ImmutableList<string>? Bots,
    int Games,
    int MaximumSteps,
    string? OutputPath,
    int? TrainingRounds = null,
    string? BotAssemblyPath = null,
    ImmutableList<string>? LearningFrom = null,
    int Epochs = 8,
    int Hidden = 32,
    string? NetworkPath = null,
    string? StartPath = null,
    double Lambda = 1,
    double Rate = 0.1,
    bool IsListing = false,
    int? Seed = null,
    string? StartsPath = null,
    int Pieces = 8,
    bool SeesBoard = false,
    string? WeighingPath = null,
    string? LivePath = null,
    string? TuningPath = null,
    int FirstStep = 1,
    int? Steps = null
)
{
    public const string Usage =
        "Usage: Zaturnava.BotRunner [--ruleset chaturaji-2027] [--bots random,random,random,random] [--games 100] "
        + "[--max-steps 1000] [--out games.jsonl] [--bot-assembly MyBots.dll] "
        + "[--network athena.json] [--learn games.jsonl,more.jsonl [--from athena.json] [--hidden 32] "
        + "[--epochs 8] [--lambda 1] [--rate 0.1] [--view board]] [--list bots] [--seed 1] "
        + "[--starts games.jsonl [--pieces 8]] [--weigh weights.json] [--live playing.txt] "
        + "[--train rounds [--tune-from weights.json] [--first-step 1] [--steps 1]]";

    private static readonly SelfPlayOptions Defaults = new("chaturaji-2027", null, 100, 1000, null);

    /// <summary>How each position is to be learned from.</summary>
    public LearningPace Pace => new(this.Epochs, this.Lambda, this.Rate);

    /// <exception cref="ArgumentException">The arguments are not options this command takes.</exception>
    public static SelfPlayOptions Parse([Required] IReadOnlyList<string> args) =>
        args.Chunk(2).Aggregate(Defaults, (options, pair) => options.With(pair));

    private SelfPlayOptions With(string[] pair) =>
        pair.Length == 2
            ? this.With(pair[0], pair[1])
            : throw new ArgumentException($"{pair[0]} needs a value. {Usage}");

    private SelfPlayOptions With(string name, string value) =>
        name switch
        {
            "--ruleset" => this with { RulesetId = value },
            "--bots" => this with { Bots = [.. value.Split(',', StringSplitOptions.TrimEntries)] },
            "--games" => this with { Games = Count(name, value) },
            "--max-steps" => this with { MaximumSteps = Count(name, value) },
            "--out" => this with { OutputPath = value },
            "--train" => this with { TrainingRounds = Count(name, value) },
            "--bot-assembly" => this with { BotAssemblyPath = value },
            "--network" => this with { NetworkPath = value },
            "--learn" => this with { LearningFrom = [.. value.Split(',', StringSplitOptions.TrimEntries)] },
            "--from" => this with { StartPath = value },
            "--epochs" => this with { Epochs = Count(name, value) },
            "--hidden" => this with { Hidden = Count(name, value) },
            "--lambda" => this with { Lambda = Share(name, value) },
            "--rate" => this with { Rate = Share(name, value) },
            "--seed" => this with { Seed = Count(name, value) },
            "--starts" => this with { StartsPath = value },
            "--pieces" => this with { Pieces = Count(name, value) },
            "--weigh" => this with { WeighingPath = value },
            "--live" => this with { LivePath = value },
            "--tune-from" => this with { TuningPath = value },
            "--first-step" => this with { FirstStep = Count(name, value) },
            "--steps" => this with { Steps = Count(name, value) },
            "--view" when value == "board" => this with { SeesBoard = true },
            "--view" when value == "summed" => this with { SeesBoard = false },
            "--view" => throw new ArgumentException($"--view is board or summed, not '{value}'. {Usage}"),
            "--list" when value == "bots" => this with { IsListing = true },
            "--list" => throw new ArgumentException($"--list lists only bots, not '{value}'. {Usage}"),
            _ => throw new ArgumentException($"There is no {name} option. {Usage}"),
        };

    private static int Count(string name, string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int count) && count > 0
            ? count
            : throw new ArgumentException($"{name} must be a whole number above 0, not '{value}'. {Usage}");

    private static double Share(string name, string value) =>
        double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double share)
            && share <= 1
            ? share
            : throw new ArgumentException($"{name} must be a number from 0 to 1, not '{value}'. {Usage}");
}
