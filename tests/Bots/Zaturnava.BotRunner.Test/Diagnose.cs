using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Bots.Learning;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>TEMPORARY: Athena's judgement of each move in a blunder's position. Not to be committed.</summary>
public sealed class Diagnose
{
    private readonly Chaturaji2027Rules _rules = new();

    [Theory]
    [InlineData("1a5428314ccd4cab8b38426c1953bb9f", 22)]
    [InlineData("04bf00f0b7e24aa39f3919d0e3db20aa", 25)]
    [InlineData("47ecf56d1a4c4820ac4756ed185bfe53", 21)]
    [InlineData("f3063572b2844f1db44763b54e112d07", 21)]
    public async Task Athena(string game, int at)
    {
        string folder = Path.Combine(Root(), "artifacts", "blunders");
        string gamesPath = Path.Combine(folder, "histories.json");
        Assert.SkipUnless(File.Exists(gamesPath), "No games are given.");
        using JsonDocument games = JsonDocument.Parse(
            await File.ReadAllTextAsync(gamesPath, TestContext.Current.CancellationToken)
        );
        JsonElement played = games.RootElement.EnumerateArray()
            .First(each => each.GetProperty("gameId").GetString() == game);
        ImmutableList<GameAction> actions =
            [.. played.GetProperty("actions").EnumerateArray().Select(action => this._rules.Parse(Described(action)))];
        GameState state = actions.Take(at)
            .Aggregate(this._rules.CreateInitialState(), (sofar, action) => this._rules.Apply(sofar, action).State);
        GameAction made = actions[at];
        ImmutableList<GameAction> legal = this._rules.LegalActions(state);
        DecisionRequest request = new(this._rules, state, made.Actor, legal);
        ValueNetworkData data = ValueNetworks.Learned[this._rules.Id];
        PositionEncoder encoder = PositionEncoder.Fitting(this._rules, data.Inputs)!;
        ValueNetwork network = ValueNetwork.From(data);
        SageWeights weights = SageWeights.Learned.GetValueOrDefault(this._rules.Id, SageWeights.Default);
        NetworkValuing valuing = new(encoder, network, weights);
        StringBuilder text = new();
        _ = text.Append("made ").Append(made).Append(" dice ").AppendJoin(',', state.Dice).AppendLine();
        _ = text.AppendLine("total | net outcome | margin | exposure | appraisal | action");
        foreach (GameAction action in legal)
        {
            GameState after = this._rules.ApplyLegal(state, action).State;
            (double outcome, double margin) = network.Evaluate(encoder.Encode(after, made.Actor));
            _ = text.Append(CultureInfo.InvariantCulture, $"{valuing.ValueOf(request, after),8:0.000} ")
                .Append(CultureInfo.InvariantCulture, $"{outcome,8:0.000} {margin,8:0.000} ")
                .Append(CultureInfo.InvariantCulture, $"{Careful.Exposure(request, after),4} ")
                .Append(CultureInfo.InvariantCulture, $"{Appraisal.ValueOf(request, after, weights),8:0.00} ")
                .Append(action)
                .AppendLine();
        }

        GameAction athena = await new AthenaBot(new Random(1)).Decide(request, TestContext.Current.CancellationToken);
        _ = text.Append("athena now: ").Append(athena).AppendLine();
        await File.WriteAllTextAsync(
            Path.Combine(folder, $"athena-{game[..4]}-{at}.txt"),
            text.ToString(),
            TestContext.Current.CancellationToken
        );
    }

    private static ActionDescriptor Described(JsonElement action) =>
        new(
            action.GetProperty("kind").GetString()!,
            action.GetProperty("arguments").EnumerateObject().ToImmutableSortedDictionary(
                argument => argument.Name,
                argument => argument.Value.GetString() ?? string.Empty,
                StringComparer.Ordinal
            )
        );

    private static string Root()
    {
        DirectoryInfo folder = new(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Zaturnava.slnx")))
        {
            folder = folder.Parent!;
        }

        return folder.FullName;
    }
}
