using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Bots.Learning;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

public sealed class SelfPlayCommandTest
{
    private readonly StringWriter _output = new();
    private readonly StringWriter _errors = new();
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Run_WhenGivenGames_WritesEachAsOneLineOfJson()
    {
        // Arrange
        string[] args = ["--games", "3", "--max-steps", "5"];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        string[] lines = this._output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        JsonElement first = JsonElement.Parse(lines[0]);
        Assert.Equal(
            (SelfPlayCommand.Succeeded, 3, "chaturaji-2027", 4, "random", 5, JsonValueKind.Null),
            (
                exitCode,
                lines.Length,
                first.GetProperty("rulesetId").GetString(),
                first.GetProperty("seats").GetArrayLength(),
                first.GetProperty("seats")[0].GetProperty("player").GetString(),
                first.GetProperty("actions").EnumerateArray()
                    .Count(action => action.GetProperty("kind").GetString() != "dice"),
                first.GetProperty("outcome").ValueKind
            )
        );
    }

    [Fact]
    public async Task Run_WhenSeeded_RollsTheSameDiceInEachGameAsOftenAsItIsPlayed()
    {
        // Arrange - random bots, so that only the dice are the same each time: three games, played twice
        string[] args = ["--games", "3", "--max-steps", "12", "--seed", "7"];
        StringWriter again = new();

        // Act
        _ = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);
        _ = await SelfPlayCommand.Run(args, again, this._errors, this._cancellation);

        // Assert - each game's first roll the same both times, game by game, in order
        Assert.Equal(FirstRolls(this._output), FirstRolls(again));
    }

    [Fact]
    public async Task Run_WhenAGameEnds_SaysWhoWonItAndHow()
    {
        // Arrange - a game begun near its end, so that it ends in a few rounds, by a win or by the rounds it may go
        // without a piece taken: Black's Raja and Elephant against Red's lone Raja. A win is a team's, a draw no one's
        string file = Path.GetTempFileName();
        await File.WriteAllTextAsync(
            file,
            """
            {
              "rulesetId": "chaturaji-2027",
              "name": "A lone Raja",
              "description": "Black's Raja and Elephant against Red's Raja.",
              "pieces": { "d1": "Black Raja", "a1": "Black Elephant", "e5": "Red Raja" }
            }
            """,
            this._cancellation
        );
        string[] args =
        [
            "--games", "1", "--max-steps", "10000", "--bots", "argus,argus,argus,argus", "--starts", file,
            "--pieces", "3", "--seed", "7",
        ];

        // Act
        _ = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        File.Delete(file);
        JsonElement outcome = JsonElement.Parse(this._output.ToString().Trim()).GetProperty("outcome");
        int winners = outcome.GetProperty("winners").GetArrayLength();
        Assert.Equal((true, true), (winners is 0 or 2, outcome.GetProperty("ending").GetString()!.Length > 0));
    }

    [Fact]
    public async Task Run_WhenGivenABotAssembly_SeatsItsBotsBesideOurs()
    {
        // Arrange - this assembly, with its own bots
        string[] args =
        [
            "--games", "1", "--max-steps", "20", "--bots", "seeded-own,sage,plain-own,random",
            "--bot-assembly", typeof(SeededOwnBot).Assembly.Location,
        ];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        JsonElement game = JsonElement.Parse(this._output.ToString());
        Assert.Equal(
            (SelfPlayCommand.Succeeded, "seeded-own,sage,plain-own,random"),
            (exitCode, string.Join(',', game.GetProperty("seats").EnumerateArray().Select(Player)))
        );
    }

    [Fact]
    public async Task Run_WhenTheBotAssemblyCannotBeLoaded_SaysSoAndExitsAsMisused()
    {
        // Arrange
        string[] args = ["--bot-assembly", Path.Combine(Path.GetTempPath(), $"zaturnava-{Guid.NewGuid():N}.dll")];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        Assert.Equal(
            (SelfPlayCommand.Misused, true),
            (exitCode, this._errors.ToString().StartsWith("No bots could be loaded", StringComparison.Ordinal))
        );
    }

    [Fact]
    public async Task Run_WhenGivenAFile_WritesTheGamesThere()
    {
        // Arrange
        string file = Path.Combine(Path.GetTempPath(), $"zaturnava-{Guid.NewGuid():N}.jsonl");
        string[] args = ["--games", "2", "--max-steps", "3", "--bots", "random,random,random,random", "--out", file];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        string[] lines = await File.ReadAllLinesAsync(file, this._cancellation);
        File.Delete(file);
        Assert.Equal((SelfPlayCommand.Succeeded, 2, string.Empty), (exitCode, lines.Length, this._output.ToString()));
    }

    [Fact]
    public async Task Run_WhenToldWhereToSayHowGamesStand_WritesTheGamesAndTakesThatFileAwayOnceAllHaveEnded()
    {
        // Arrange - the user, 2026-12-26: an arena's heartbeat "doesn't suggest anything"; told often, so that the
        // file is written while the games play
        string live = Path.Combine(Path.GetTempPath(), $"zaturnava-{Guid.NewGuid():N}.live");
        string[] args = ["--games", "2", "--max-steps", "300", "--seed", "7", "--live", live];
        SelfPlay.LiveEvery = TimeSpan.FromMilliseconds(1);

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        string[] lines = this._output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal((SelfPlayCommand.Succeeded, 2, false), (exitCode, lines.Length, File.Exists(live)));
    }

    [Fact]
    public void Progress_WhenAGameStarts_IsARowUnderTheHeaderOfEachTeamsAndSeatsPointsPiecesAndWorth()
    {
        // Arrange
        Chaturaji2027Rules rules = new();
        GameState state = ScenarioStart.StateOf([], rules);
        int worth = state.Position.Occupants.Values
            .Where(piece => piece.Owner.Value == 0)
            .Sum(piece => rules.WorthOf(piece.Kind));

        // Act
        string[] header = SelfPlay.ProgressHeader(state).Split('\t');
        string[] row = SelfPlay.Progress(rules, 3, state).Split('\t');

        // Assert - a column for each name; the game's, its two teams', then its four seats'
        string team = $"0\t16\t{2 * worth}";
        string seat = $"0\t8\t{worth}";
        Assert.Equal(
            (
                "game\tturn\tquiet\tteam 0 pts\tteam 0 pcs\tteam 0 worth\tteam 1 pts",
                "seat 3 worth",
                header.Length,
                $"3\t{state.TurnNumber}\t0\t{team}\t{team}\t{seat}\t{seat}\t{seat}\t{seat}"
            ),
            (string.Join('\t', header.Take(7)), header[^1], row.Length, string.Join('\t', row))
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Table_WhenSomeGamesArePlaying_IsTheHeaderAndARowEachOrNothingIfNone(int playing)
    {
        // Arrange
        Chaturaji2027Rules rules = new();
        GameState state = ScenarioStart.StateOf([], rules);
        ImmutableList<KeyValuePair<int, GameState>> games =
            [.. Enumerable.Range(4, playing).Select(game => KeyValuePair.Create(game, state))];

        // Act
        ImmutableList<string> table = SelfPlay.Table(rules, games);

        // Assert
        Assert.Equal(
            playing == 0
                ? []
                :
                [
                    SelfPlay.ProgressHeader(state),
                    SelfPlay.Progress(rules, 4, state),
                    SelfPlay.Progress(rules, 5, state),
                ],
            table
        );
    }

    [Fact]
    public async Task Of_WhenWatchingABot_TellsEachPositionItDecidesInAndKeepsWhatTheBotIs()
    {
        // Arrange
        Chaturaji2027Rules rules = new();
        GameState state = ScenarioStart.StateOf([], rules);
        SeatId seat = state.DecidingSeat!.Value;
        DecisionRequest request = new(rules, state, seat, [new PassAction(seat)]);
        RandomBot bot = new(new Random(1));
        GameState? seen = null;
        IDeciding watched = Watched.Of(bot, decided => seen = decided);

        // Act
        GameAction action = await watched.Decide(request, this._cancellation);
        GameAction? seized = await watched.Seize(request with { LegalActions = [] }, this._cancellation);

        // Assert
        IBotPlaying asBot = Assert.IsType<IBotPlaying>(watched, exactMatch: false);
        Assert.Equal(
            (state, true, (GameAction?)null, bot.Profile, true),
            (seen, request.LegalActions.Contains(action), seized, asBot.Profile, asBot.Knows(rules))
        );
    }

    [Fact]
    public async Task Of_WhenWatchingAPlayerNotABot_WatchesItAsAPlayerOnly()
    {
        // Arrange
        Chaturaji2027Rules rules = new();
        GameState state = ScenarioStart.StateOf([], rules);
        SeatId seat = state.DecidingSeat!.Value;
        DecisionRequest request = new(rules, state, seat, [new PassAction(seat)]);
        GameState? seen = null;
        IDeciding watched = Watched.Of(new FirstLegal(), decided => seen = decided);

        // Act
        GameAction action = await watched.Decide(request, this._cancellation);

        // Assert
        Assert.Equal((false, state, request.LegalActions[0]), (watched is IBotPlaying, seen, action));
    }

    /// <summary>A player, not a bot, that plays the first legal action.</summary>
    private sealed class FirstLegal : IDeciding
    {
        public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(request.LegalActions[0]);
    }

    [Fact]
    public async Task Run_WhenTraining_WritesTheTunedWeightsAndHowEachNudgeWent()
    {
        // Arrange - one round, a game a side for each nudge, two steps a game, from what Sage has learned; from the
        // round's last step, so that one nudge is played, not every weight's (45 s), to the round's end
        ImmutableList<string> names = SageWeights.Learned
            .GetValueOrDefault(new Chaturaji2027Rules().Id, SageWeights.Default)
            .WeighingMeasuresOf(new Chaturaji2027Rules())
            .Names;
        string last = names.Count.ToString(CultureInfo.InvariantCulture);
        string[] args = ["--train", "1", "--games", "1", "--max-steps", "2", "--first-step", last];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        SageWeights? tuned =
            JsonSerializer.Deserialize<SageWeights>(this._output.ToString(), JsonSerializerOptions.Web);
        Assert.Equal(
            (SelfPlayCommand.Succeeded, true, true),
            (
                exitCode,
                tuned is not null,
                Unstamped(this._errors.ToString()).StartsWith($"round 1, {names[^1]} ", StringComparison.Ordinal)
            )
        );
    }

    [Theory]
    [InlineData("1", "round 1, ", "paused; next step 20")]
    [InlineData("2", "round 1, ", "paused; next step 21")]
    public async Task Run_WhenTrainingOnFromWeightsKept_GoesOnFromTheirStepForTheStepsAsked(
        string steps,
        string first,
        string last
    )
    {
        // Arrange - the weights a tuning paused left, from its 19th step; one step this run, or two
        string file = Path.GetTempFileName();
        SageWeights kept = SageWeights.Default with { Chances = 0.9 };
        string written = JsonSerializer.Serialize(kept, JsonSerializerOptions.Web);
        await File.WriteAllTextAsync(file, written, this._cancellation);
        string[] args =
        [
            "--train", "1", "--games", "1", "--max-steps", "2", "--tune-from", file, "--first-step", "19",
            "--steps", steps,
        ];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert - the weights kept go on; the 19th step played first, and the step next said last
        File.Delete(file);
        SageWeights? tuned =
            JsonSerializer.Deserialize<SageWeights>(this._output.ToString(), JsonSerializerOptions.Web);
        string[] said = this._errors.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(
            (SelfPlayCommand.Succeeded, kept.Leaders, true, true),
            (
                exitCode,
                tuned?.Leaders,
                Unstamped(said[0]).StartsWith(first, StringComparison.Ordinal),
                Unstamped(said[^1]).StartsWith(last, StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public async Task Run_WhenTrainingOnFromAFileOfNoWeights_SaysSoAndFails()
    {
        // Arrange
        string file = Path.GetTempFileName();
        await File.WriteAllTextAsync(file, "null", this._cancellation);

        // Act
        int exitCode = await SelfPlayCommand.Run(
            ["--train", "1", "--tune-from", file],
            this._output,
            this._errors,
            this._cancellation
        );

        // Assert
        File.Delete(file);
        Assert.Equal(
            (SelfPlayCommand.Misused, true),
            (exitCode, this._errors.ToString().Contains("no weights", StringComparison.Ordinal))
        );
    }

    [Fact]
    public async Task Run_WhenWeighing_WritesHowManyGamesTheWeightsWonAndLostAgainstThoseShipped()
    {
        // Arrange - the weights shipped for Chaturaji 2027 themselves, a game a side, two steps a game
        string file = Path.GetTempFileName();
        await File.WriteAllTextAsync(
            file,
            JsonSerializer.Serialize(SageWeights.Learned["chaturaji-2027"], JsonSerializerOptions.Web),
            this._cancellation
        );
        string[] args = ["--weigh", file, "--games", "1", "--max-steps", "2"];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert - two games, each won, lost or even
        File.Delete(file);
        using JsonDocument weighed = JsonDocument.Parse(this._output.ToString());
        int won = weighed.RootElement.GetProperty("won").GetInt32();
        int lost = weighed.RootElement.GetProperty("lost").GetInt32();
        Assert.Equal((SelfPlayCommand.Succeeded, true), (exitCode, won + lost <= 2));
    }

    [Theory]
    [InlineData(true, "{ not weights")]
    [InlineData(false, "")]
    public async Task Run_WhenWeighingAFileUnreadable_SaysSoAndFails(bool exists, string content)
    {
        // Arrange - a file that is not JSON, or none at all
        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        if (exists)
        {
            await File.WriteAllTextAsync(file, content, this._cancellation);
        }

        // Act
        int exitCode = await SelfPlayCommand.Run(["--weigh", file], this._output, this._errors, this._cancellation);

        // Assert
        File.Delete(file);
        Assert.Equal(
            (SelfPlayCommand.Misused, true),
            (exitCode, this._errors.ToString().Contains("could not be read", StringComparison.Ordinal))
        );
    }

    [Fact]
    public async Task Run_WhenWeighingAFileOfNoWeights_SaysSoAndFails()
    {
        // Arrange
        string file = Path.GetTempFileName();
        await File.WriteAllTextAsync(file, "null", this._cancellation);

        // Act
        int exitCode = await SelfPlayCommand.Run(["--weigh", file], this._output, this._errors, this._cancellation);

        // Assert
        File.Delete(file);
        Assert.Equal(
            (SelfPlayCommand.Misused, true),
            (exitCode, this._errors.ToString().Contains("no weights", StringComparison.Ordinal))
        );
    }

    [Fact]
    public async Task Run_WhenLearning_WritesTheNetworkAndHowEachEpochWent()
    {
        // Arrange - a finished game, to learn from in two epochs
        string file = Path.GetTempFileName();
        await File.WriteAllTextAsync(file, FinishedGames.First, this._cancellation);
        string[] args = ["--learn", file, "--epochs", "2", "--hidden", "4"];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        File.Delete(file);
        ValueNetworkData? network =
            JsonSerializer.Deserialize<ValueNetworkData>(this._output.ToString(), JsonSerializerOptions.Web);
        Assert.Equal(
            (SelfPlayCommand.Succeeded, "chaturaji-2027", 4, 2),
            (
                exitCode,
                network?.RulesetId,
                network?.Hidden,
                this._errors.ToString().Split('\n').Count(line => line.StartsWith("epoch ", StringComparison.Ordinal))
            )
        );
    }

    [Fact]
    public async Task Run_WhenLearningFromANetwork_GoesOnFromIt()
    {
        // Arrange - a finished game, and a network of 3 hidden units to go on from
        string games = Path.GetTempFileName();
        string start = Path.GetTempFileName();
        await File.WriteAllTextAsync(games, FinishedGames.First, this._cancellation);
        await File.WriteAllTextAsync(start, NetworkJson(Size), this._cancellation);
        string[] args = ["--learn", games, "--from", start, "--epochs", "1", "--hidden", "4", "--lambda", "0.5"];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        File.Delete(games);
        File.Delete(start);
        ValueNetworkData? network =
            JsonSerializer.Deserialize<ValueNetworkData>(this._output.ToString(), JsonSerializerOptions.Web);
        Assert.Equal((SelfPlayCommand.Succeeded, 3), (exitCode, network?.Hidden));
    }

    [Theory]
    [InlineData("athena,sage,athena,sage")]
    [InlineData("pythia,sage,pythia,sage")]
    public async Task Run_WhenGivenANetwork_AthenaAndPythiaPlayByIt(string seats)
    {
        // Arrange - two steps: a decision by the network's bot and one by Sage (each of Pythia's, a thousand searches)
        string file = Path.GetTempFileName();
        await File.WriteAllTextAsync(file, NetworkJson(Size), this._cancellation);
        string[] args = ["--games", "1", "--max-steps", "2", "--bots", seats, "--network", file];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        File.Delete(file);
        JsonElement game = JsonElement.Parse(this._output.ToString());
        Assert.Equal(
            (SelfPlayCommand.Succeeded, seats),
            (exitCode, string.Join(',', game.GetProperty("seats").EnumerateArray().Select(Player)))
        );
    }

    [Theory]
    [InlineData("not json", "There is no network to read in ")]
    [InlineData("null", "")]
    [InlineData("{\"rulesetId\": \"other\"}", "")]
    [InlineData("small", "")]
    public async Task Run_WhenTheNetworkIsNotOneForTheRuleset_SaysSoAndExitsAsMisused(string content, string expected)
    {
        // Arrange - a network for positions of 2 numbers is no network for Chaturaji 2027's
        string file = Path.GetTempFileName();
        await File.WriteAllTextAsync(file, content == "small" ? NetworkJson(2) : content, this._cancellation);

        // Act
        int exitCode = await SelfPlayCommand.Run(["--network", file], this._output, this._errors, this._cancellation);

        // Assert
        File.Delete(file);
        string said = this._errors.ToString();
        Assert.Equal(
            (SelfPlayCommand.Misused, true),
            (exitCode, said.StartsWith(expected.Length > 0 ? expected : file, StringComparison.Ordinal))
        );
    }

    [Fact]
    public async Task Run_WhenTheNetworksFileIsNotThere_SaysSoAndExitsAsMisused()
    {
        // Arrange
        string[] args = ["--from", Path.Combine(Path.GetTempPath(), $"zaturnava-{Guid.NewGuid():N}.json")];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        Assert.Equal(
            (SelfPlayCommand.Misused, true),
            (exitCode, this._errors.ToString().StartsWith("There is no network to read in ", StringComparison.Ordinal))
        );
    }

    [Theory]
    [InlineData("chaturaji-2027", false)]
    [InlineData("grand-legions-small", true)]
    public async Task Run_WhenListingBots_WritesThoseThatPlayTheRulesetOnePerLine(string ruleset, bool hasFamilies)
    {
        // Arrange - a family's bot plays Grand Legions only, where its pieces are to be had
        string[] args = ["--ruleset", ruleset, "--list", "bots"];

        // Act
        int exitCode = await SelfPlayCommand.Run(args, this._output, this._errors, this._cancellation);

        // Assert
        string[] ids = this._output.ToString()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(
            (SelfPlayCommand.Succeeded, true, true, hasFamilies, hasFamilies),
            (
                exitCode,
                ids.Contains("sage"),
                ids.Contains("random"),
                ids.Contains("naresuan"),
                ids.Contains("desdemona")
            )
        );
    }

    [Theory]
    [InlineData("--ruleset", "checkers", "There is no 'checkers' ruleset.")]
    [InlineData("--bots", "random,genius,random,random", "There is no 'genius' bot.")]
    [InlineData("--games", "none", "--games must be a whole number above 0")]
    [InlineData("--list", "games", "--list lists only bots, not 'games'.")]
    public async Task Run_WhenMisused_SaysWhyAndExitsWithMisused(string name, string value, string expected)
    {
        // Arrange - nothing beyond the arguments

        // Act
        int exitCode = await SelfPlayCommand.Run([name, value], this._output, this._errors, this._cancellation);

        // Assert
        Assert.Equal(
            (SelfPlayCommand.Misused, true),
            (exitCode, this._errors.ToString().StartsWith(expected, StringComparison.Ordinal))
        );
    }

    private static string? Player(JsonElement seat) => seat.GetProperty("player").GetString();

    /// <summary>Each game's first roll, as its arguments say, in the order the games were written.</summary>
    private static string[] FirstRolls(StringWriter games) =>
    [
        .. games.ToString()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonElement.Parse(line).GetProperty("actions").EnumerateArray()
                .First(action => action.GetProperty("kind").GetString() == "dice")
                .GetProperty("arguments")
                .GetRawText()
            ),
    ];

    /// <summary>How many numbers a Chaturaji 2027 position is.</summary>
    private static int Size => new PositionEncoder(new Chaturaji2027Rules()).Size;

    /// <summary>A Chaturaji 2027 network of 3 hidden units, for positions of so many numbers, as JSON.</summary>
    private static string NetworkJson(int inputs) =>
        JsonSerializer.Serialize(
            ValueNetwork.Untrained(inputs, 3, new Random(7)).ToData("chaturaji-2027"),
            JsonSerializerOptions.Web
        );

    /// <summary>A line of tuning's progress without the time of day before it, "22:51:07 " (StampedWriter).</summary>
    private static string Unstamped(string line) => line[9..];
}
