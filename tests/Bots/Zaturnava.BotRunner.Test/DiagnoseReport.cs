using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>TEMPORARY: a reported game's end, and why Green does not propose to end it. Not to be committed.</summary>
public sealed class DiagnoseReport
{
    private readonly Chaturaji2027Rules _rules = GrandLegionsRules.RulesOf(QuickGame.Small);

    [Fact]
    public async Task Ending()
    {
        const string game = "c36ebe9067d845378c448ed34d79183f";
        string folder = Path.Combine(Root(), "artifacts", "reports");
        string path = Path.Combine(folder, game + ".json");
        Assert.SkipUnless(File.Exists(path), "No game is given.");
        using JsonDocument games = JsonDocument.Parse(
            await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)
        );
        ImmutableList<ActionDescriptor> described =
            [.. games.RootElement[0].GetProperty("actions").EnumerateArray().Select(Described)];
        ImmutableList<GameAction> actions = [.. described.Skip(1).Select(this._rules.Parse)];
        StringBuilder text = new();
        GameState state = Application.Scenarios.ScenarioStart.StateOf(described, this._rules);
        foreach (GameAction made in actions)
        {
            if (made is ProposeEndAction or AnswerEndAction or RetireAction)
            {
                _ = text.Append(CultureInfo.InvariantCulture, $"### {made}").AppendLine();
            }

            state = this._rules.Apply(state, made).State;
        }

        _ = text.AppendLine("=== at the end");
        Draw(state, text);
        SeatId green = new(2);
        DecisionRequest request = new(this._rules, state, green, this._rules.LegalActions(state));
        _ = text.Append(CultureInfo.InvariantCulture, $"deciding {state.DecidingSeat?.Value}; hope {Hope.Of(request)}; ")
            .Append(CultureInfo.InvariantCulture, $"clear lead {this._rules.ClearLead}; may propose ")
            .Append(this._rules.MayProposeEnd(state, green))
            .AppendLine();
        foreach (KeyValuePair<CellId, Piece> occupant in state.Position.Occupants.OrderBy(entry => entry.Key.Value))
        {
            Piece piece = occupant.Value;
            _ = text.Append(
                CultureInfo.InvariantCulture,
                $"  {occupant.Key.Value,3} seat {piece.Owner.Value} {piece.Kind.Value,-18} worth "
                    + $"{this._rules.WorthOf(piece.Kind),4} leader {this._rules.IsLeader(piece.Kind)} heavy "
                    + $"{this._rules.IsHeavy(piece.Kind)} steps {this._rules.StepsToPromotion(state, occupant.Key)}"
            ).AppendLine();
        }

        foreach (Prisoner prisoner in state.Prisoners)
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"  prisoner {prisoner}").AppendLine();
        }

        _ = text.Append("refused ").AppendJoin(", ", state.RefusedOn.Select(entry => $"{entry.Key.Value}@{entry.Value}"))
            .Append(CultureInfo.InvariantCulture, $"  turn {state.TurnNumber}")
            .AppendLine();
        await File.WriteAllTextAsync(
            Path.Combine(folder, game[..8] + ".txt"),
            text.ToString(),
            TestContext.Current.CancellationToken
        );
    }

    private static void Draw(GameState state, StringBuilder text)
    {
        for (int row = 5; row >= 0; row--)
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"{row * 6,3} ");
            for (int column = 0; column < 6; column++)
            {
                Piece? piece = state.Position.PieceAt(new CellId((row * 6) + column));
                _ = text.Append(
                    piece is null
                        ? " .. "
                        : $" {"BYGR"[piece.Owner.Value]}{char.ToUpperInvariant(piece.Kind.Value[0])}{piece.Kind.Value[1]}"
                );
            }

            _ = text.AppendLine();
        }

        _ = text.Append("scores ")
            .AppendJoin(", ", state.Scores.OrderBy(score => score.Key.Value).Select(s => $"{s.Key.Value}:{s.Value}"))
            .Append("  retired ")
            .AppendJoin(",", state.Retired.Select(seat => seat.Value))
            .Append("  resigned ")
            .AppendJoin(",", state.Resigned.Select(seat => seat.Value))
            .AppendLine();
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
