using System.Collections.Immutable;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>
/// Not a test of the code, but a challenger judged on positions where its feature decides, through the test runner,
/// so that no other command need be allowed to run it (the user, 2026-12-16: "you are still using games (where the
/// things you want to test might not even come up or be deciding) rather than scenarios where we can better
/// understand the outcomes"; again 2026-12-17). When <c>artifacts/positions/request.json</c> asks
/// (<see cref="PositionsRequest"/>), each position named, a game's history cut before an action of it, is put to the
/// challenger and to its base bot; and, where they choose differently, each choice is played out from there
/// <see cref="PositionsRequest.Rollouts"/> times by one fixed bot in every seat, each pair of play-outs with the same
/// dice, so that the two choices meet the same luck. How each fared, for the deciding seat's team, is written to
/// <c>artifacts/positions/results.json</c>, position by position, as it is judged. With
/// <see cref="PositionsRequest.Games"/>, positions are found too, wherever the two bots choose differently in those
/// games. With no request, it is skipped, as on CI.
/// </summary>
public sealed class PositionsRun
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web) { WriteIndented = true };

    [Fact]
    public async Task Judge_WhenPositionsAreRequested_WritesHowEachChoiceFared()
    {
        // Arrange
        CancellationToken token = TestContext.Current.CancellationToken;
        string folder = Path.Combine(Root(), "artifacts", "positions");
        string requestPath = Path.Combine(folder, "request.json");
        Assert.SkipUnless(File.Exists(requestPath), "No positions are requested.");
        PositionsRequest request = JsonSerializer.Deserialize<PositionsRequest>(
            await File.ReadAllTextAsync(requestPath, token),
            Json
        )!;

        // Act - each position judged and written as it is, so that a long run shows what it has found so far
        ImmutableList<Judgement> judged = [];
        await foreach (Cut cut in CutsOf(request, token))
        {
            judged = judged.Add(await Judged(request, cut, token));
            await File.WriteAllTextAsync(
                Path.Combine(folder, "results.json"),
                JsonSerializer.Serialize(new { Summary = Summary(request, judged), Positions = judged }, Json),
                token
            );
        }

        // the request answered, set aside, so that the next run of the tests does not play it again
        File.Move(requestPath, requestPath + ".done", overwrite: true);

        // Assert
        Assert.NotEmpty(judged);
    }

    /// <summary>
    /// The positions named, then those found in <see cref="PositionsRequest.Games"/> where the bots choose
    /// differently, up to <see cref="PositionsRequest.Found"/> of them.
    /// </summary>
    private static async IAsyncEnumerable<Cut> CutsOf(
        PositionsRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken token
    )
    {
        foreach (PositionAsked asked in request.Positions ?? [])
        {
            GameHistory history = JsonSerializer.Deserialize<GameHistory>(
                await File.ReadAllTextAsync(Path.Combine(Root(), asked.History), token),
                Json
            )!;
            yield return CutOf(history, asked);
        }

        if (request.Games is not { } games)
        {
            yield break;
        }

        int found = 0;
        string place = Path.Combine(Root(), games);
        ImmutableList<string> files = Directory.Exists(place)
            ? [.. Directory.EnumerateFiles(place, "*.json").Order(StringComparer.Ordinal)]
            : [place];
        ImmutableList<GameHistory> histories = [];
        foreach (string file in files)
        {
            histories = histories.AddRange(HistoriesIn(await File.ReadAllTextAsync(file, token)));
        }

        foreach (GameHistory history in histories.Where(history =>
            request.Ruleset is null || history.RulesetId == request.Ruleset
        ))
        {
            await foreach (Cut cut in Differing(request, history, token))
            {
                yield return cut;
                found++;
                if (found >= request.Found)
                {
                    yield break;
                }
            }
        }
    }

    /// <summary>
    /// The game's history cut before the <see cref="PositionAsked.Occurrence"/>th of its actions that
    /// <see cref="PositionAsked.Before"/> describes: its kind, and every argument it names, as the history gives them.
    /// </summary>
    private static Cut CutOf(GameHistory history, PositionAsked asked)
    {
        IRulesApplying rules = SelfPlayCommand.Rulesets.Find(history.RulesetId);
        ImmutableList<ActionDescriptor> actions = history.Actions;
        GameState state = ScenarioStart.StateOf(actions, rules);
        ImmutableList<ActionDescriptor> sofar = [.. actions.Where((_, at) => !ScenarioStart.IsReplayed(actions, at))];
        int seen = 0;
        for (int at = 0; at < actions.Count; at++)
        {
            if (!ScenarioStart.IsReplayed(actions, at))
            {
                continue;
            }

            if (Matches(actions[at], asked.Before) && ++seen == asked.Occurrence)
            {
                return new Cut(asked.Name ?? asked.History, rules, new Played(state, sofar));
            }

            state = rules.Apply(state, rules.Parse(actions[at])).State;
            sofar = sofar.Add(actions[at]);
        }

        throw new InvalidOperationException($"{asked.History} has no action {string.Join(' ', asked.Before)}.");
    }

    private static bool Matches(ActionDescriptor action, ImmutableDictionary<string, string> before) =>
        before.All(wanted => wanted.Key == "kind"
            ? action.Kind == wanted.Value
            : action.Arguments.GetValueOrDefault(wanted.Key) == wanted.Value
        );

    /// <summary>
    /// Each position of the game, every <see cref="PositionsRequest.Every"/>th decision of a seat, where the challenger
    /// and its base bot choose differently.
    /// </summary>
    private static async IAsyncEnumerable<Cut> Differing(
        PositionsRequest request,
        GameHistory history,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken token
    )
    {
        IRulesApplying rules = SelfPlayCommand.Rulesets.Find(history.RulesetId);
        ImmutableList<ActionDescriptor> actions = history.Actions;
        GameState state = ScenarioStart.StateOf(actions, rules);
        ImmutableList<ActionDescriptor> sofar = [.. actions.Where((_, at) => !ScenarioStart.IsReplayed(actions, at))];
        int decisions = 0;
        for (int at = 0; at < actions.Count; at++)
        {
            if (!ScenarioStart.IsReplayed(actions, at))
            {
                continue;
            }

            bool isAsked = state.AwaitedDice is null && state.DecidingSeat is not null
                && decisions++ % request.Every == 0;
            if (isAsked)
            {
                Cut cut = new($"{history.GameId ?? "game"} at {at}", rules, new Played(state, sofar));
                (GameAction challenger, GameAction based) = await Choices(request, cut, token);
                if (challenger != based)
                {
                    yield return cut;
                }
            }

            state = rules.Apply(state, rules.Parse(actions[at])).State;
            sofar = sofar.Add(actions[at]);
        }
    }

    /// <summary>What the challenger and its base bot each choose in the position, each with the same seed.</summary>
    private static async Task<(GameAction Challenger, GameAction Base)> Choices(
        PositionsRequest request,
        Cut cut,
        CancellationToken token
    )
    {
        GameState state = cut.Position.State;
        DecisionRequest decision = new(cut.Rules, state, state.DecidingSeat!.Value, cut.Rules.LegalActions(state));
        return (
            await BotOf(request.Challenger, new Random(request.Seed)).Decide(decision, token),
            await BotOf(request.Base, new Random(request.Seed)).Decide(decision, token)
        );
    }

    /// <summary>
    /// The position judged: both bots' choices, and, if they differ, each played out as many times, the same dice for
    /// each pair of play-outs; for the deciding seat's team, each play-out won (1), lost (-1) or neither (0), and its
    /// lead in points at the end.
    /// </summary>
    private static async Task<Judgement> Judged(PositionsRequest request, Cut cut, CancellationToken token)
    {
        (GameAction challenger, GameAction based) = await Choices(request, cut, token);
        SeatId seat = cut.Position.State.DecidingSeat!.Value;
        if (challenger == based)
        {
            return new Judgement(cut.Name, seat.Value, $"{challenger}", $"{based}", true, null, null, null);
        }

        ImmutableList<Rolled> ofChallenger = await RolledOut(request, cut, challenger, seat, token);
        ImmutableList<Rolled> ofBase = await RolledOut(request, cut, based, seat, token);
        ImmutableList<int> pairs = [.. ofChallenger.Zip(ofBase, (one, other) => one.Result - other.Result)];
        ImmutableList<int> leads = [.. ofChallenger.Zip(ofBase, (one, other) => one.Lead - other.Lead)];
        return new Judgement(
            cut.Name,
            seat.Value,
            $"{challenger}",
            $"{based}",
            false,
            Fared.Of(ofChallenger),
            Fared.Of(ofBase),
            new Paired(
                pairs.Count(pair => pair > 0),
                pairs.Count(pair => pair < 0),
                pairs.Count(pair => pair == 0),
                Math.Round(pairs.Average(pair => (double)pair), 3),
                Math.Round(leads.Average(lead => (double)lead), 1)
            )
        );
    }

    /// <summary>
    /// The choice made, then played out <see cref="PositionsRequest.Rollouts"/> times by the
    /// <see cref="PositionsRequest.Rollout"/> bot in every seat, the dice of each from the seed and its number.
    /// </summary>
    private static async Task<ImmutableList<Rolled>> RolledOut(
        PositionsRequest request,
        Cut cut,
        GameAction choice,
        SeatId seat,
        CancellationToken token
    )
    {
        Played start = new(
            cut.Rules.Apply(cut.Position.State, choice).State,
            cut.Position.Actions.Add(choice.Describe())
        );
        Rolled[] rolled = new Rolled[request.Rollouts];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, request.Rollouts),
            new ParallelOptions { MaxDegreeOfParallelism = request.Threads, CancellationToken = token },
            async (number, cancellation) =>
            {
                IDeciding player = BotOf(request.Rollout, new Random(request.Seed + number));
                Played played = await DecisionLoop.PlayWhile(
                    cut.Rules,
                    start,
                    _ => player,
                    new RandomDice(new Random(request.Seed + number)),
                    request.MaximumSteps,
                    cancellation
                );
                rolled[number] = new Rolled(ResultOf(played.State, seat), LeadOf(played.State, seat));
            }
        );
        return [.. rolled];
    }

    private static int ResultOf(GameState state, SeatId seat) =>
        state.Outcome is { IsDraw: false } outcome
            ? outcome.Winners.Any(winner => state.Teams.AreAllied(winner, seat)) ? 1 : -1
            : 0;

    private static int LeadOf(GameState state, SeatId seat) =>
        state.Scores.Sum(score => (state.Teams.AreAllied(score.Key, seat) ? 1 : -1) * score.Value);

    /// <summary>
    /// Over the positions where the bots chose differently: how many pairs of play-outs went each way, the mean of
    /// them all, each from -2 to 2, and its standard error; and which bot chose better, once the mean is two and a half
    /// standard errors or more from even.
    /// </summary>
    private static object Summary(PositionsRequest request, ImmutableList<Judgement> judged)
    {
        ImmutableList<Judgement> differing = [.. judged.Where(judgement => !judgement.Same)];
        ImmutableList<double> means = [.. differing.Select(judgement => judgement.Pairs!.Mean)];
        double mean = means.IsEmpty ? 0 : means.Average();
        double error = means.Count > 1
            ? Math.Sqrt(means.Sum(each => (each - mean) * (each - mean)) / (means.Count - 1) / means.Count)
            : 0;
        string verdict = means.Count >= 2 && Math.Abs(mean) >= 2.5 * error
            ? mean > 0 ? $"{request.Challenger} chose better" : $"{request.Base} chose better"
            : $"no clear difference yet: mean {Math.Round(mean, 3)}, standard error {Math.Round(error, 3)}";
        return new
        {
            request.Challenger,
            request.Base,
            request.Rollout,
            Positions = judged.Count,
            Differing = differing.Count,
            Better = means.Count(each => each > 0),
            Worse = means.Count(each => each < 0),
            Mean = Math.Round(mean, 3),
            StandardError = Math.Round(error, 3),
            Lead = differing.IsEmpty ? 0 : Math.Round(differing.Average(judgement => judgement.Pairs!.Lead), 1),
            LeadBetter = differing.Count(judgement => judgement.Pairs!.Lead > 0),
            LeadWorse = differing.Count(judgement => judgement.Pairs!.Lead < 0),
            Verdict = verdict,
        };
    }

    /// <summary>
    /// The bot of that id, ours or a challenger of this assembly, choosing by <paramref name="random"/>.
    /// </summary>
    private static IDeciding BotOf(string id, Random random) =>
        SelfPlayCommand.BotsWith(random)
            .Concat(BotAssembly.BotsIn(typeof(PositionsRun).Assembly.Location, random))
            .FirstOrDefault(bot => bot.Profile.Id == id)
        ?? throw new InvalidOperationException($"No bot {id}.");

    /// <summary>The games in the text: all in one JSON array, one alone, or one to a line.</summary>
    private static IEnumerable<GameHistory> HistoriesIn(string text)
    {
        string trimmed = text.TrimStart();
        return trimmed.StartsWith('[')
            ? JsonSerializer.Deserialize<ImmutableList<GameHistory>>(trimmed, Json)!
            : trimmed.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line => JsonSerializer.Deserialize<GameHistory>(line, Json)!);
    }

    /// <summary>The repository's root: the nearest folder above the tests holding the solution.</summary>
    private static string Root()
    {
        DirectoryInfo folder = new(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Zaturnava.slnx")))
        {
            folder = folder.Parent!;
        }

        return folder.FullName;
    }

    /// <summary>
    /// The challenger and its base bot; the bot that plays every seat in the play-outs (Athena, unless named), how
    /// many play-outs each choice gets, the most steps in each, and how many play at once; the seed of both bots'
    /// choices and of each play-out's dice; the positions named; and a file of games, or a folder of them, to find more
    /// in, of the ruleset named or any, every so many decisions, up to so many found.
    /// </summary>
    private sealed record PositionsRequest(
        string Challenger,
        string Base,
        string Rollout = "athena",
        int Rollouts = 20,
        int MaximumSteps = 2000,
        int Threads = 4,
        int Seed = 1,
        ImmutableList<PositionAsked>? Positions = null,
        string? Games = null,
        string? Ruleset = null,
        int Every = 4,
        int Found = 20
    );

    /// <summary>
    /// A position: a game's history, from the repository's root, cut before the <paramref name="Occurrence"/>th action
    /// matching <paramref name="Before"/> (its <c>kind</c>, and any of its arguments); named, for the results.
    /// </summary>
    internal sealed record PositionAsked(
        string History,
        ImmutableDictionary<string, string> Before,
        int Occurrence = 1,
        string? Name = null
    );

    private sealed record Cut(string Name, IRulesApplying Rules, Played Position);

    internal sealed record Rolled(int Result, int Lead);

    /// <summary>A choice's play-outs: won, lost, neither, and its team's mean lead in points at the end.</summary>
    internal sealed record Fared(int Won, int Lost, int Neither, double Lead)
    {
        public static Fared Of(ImmutableList<Rolled> rolled) =>
            new(
                rolled.Count(each => each.Result > 0),
                rolled.Count(each => each.Result < 0),
                rolled.Count(each => each.Result == 0),
                Math.Round(rolled.Average(each => (double)each.Lead), 1)
            );
    }

    /// <summary>
    /// The pairs of play-outs, the same dice each: those the challenger's choice did better in, worse, or as well, and
    /// the mean of them, each from -2 to 2; and how much more, on the mean, its team led by at the end, in points: for
    /// a position won or lost either way, where only the margin tells the choices apart.
    /// </summary>
    internal sealed record Paired(int Better, int Worse, int Even, double Mean, double Lead);

    internal sealed record Judgement(
        string Name,
        int Seat,
        string Challenger,
        string Base,
        bool Same,
        Fared? ChallengerFared,
        Fared? BaseFared,
        Paired? Pairs
    );
}
