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

    private static string Brief(GameAction action) =>
        action is MoveAction move ? $"{move.From.Value}->{move.To.Value}" : action.GetType().Name;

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

    [Fact]
    public async Task Guard()
    {
        const string game = "a72947a8b0d6420295bf232ba6609b56";
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Large);
        string folder = Path.Combine(Root(), "artifacts", "reports");
        string path = Path.Combine(folder, game + ".json");
        Assert.SkipUnless(File.Exists(path), "No game is given.");
        using JsonDocument games = JsonDocument.Parse(
            await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)
        );
        ImmutableList<ActionDescriptor> described =
            [.. games.RootElement[0].GetProperty("actions").EnumerateArray().Select(Described)];
        GameState state = Application.Scenarios.ScenarioStart.StateOf(described, rules);
        StringBuilder text = new();
        for (int index = 1; index < described.Count; index++)
        {
            if (Application.Scenarios.ScenarioStart.IsReplayed(described, index))
            {
                state = rules.Apply(state, rules.Parse(described[index])).State;
            }
        }

        _ = text.Append("lifts ").AppendJoin(", ", state.Lifts).AppendLine();
        _ = text.Append("palaces ").AppendJoin("; ", (state.Palaces ?? []).Select(p => $"{p.Key.Value}:" + string.Join(",", p.Value.Select(c => c.Value)))).AppendLine();
        _ = text.Append("thrones ").AppendJoin("; ", (state.Thrones ?? []).Select(p => $"{p.Key.Value}:{p.Value.Value}")).AppendLine();
        foreach (KeyValuePair<CellId, Piece> occupant in state.Position.Occupants.Where(o => o.Value.Kind.Value == "janggi-guard"))
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"guard {occupant.Value} at {occupant.Key.Value} lifted {state.IsLifted(occupant.Value, LiftKind.Area)} attacks ")
                .AppendJoin(",", rules.AttacksOf(state, occupant.Value.Owner).Where(a => a.From == occupant.Key).Select(a => a.Target.Value))
                .AppendLine();
        }

        _ = text.Append(CultureInfo.InvariantCulture, $"deciding {state.DecidingSeat?.Value} dice {string.Join(",", state.Dice)} legal ")
            .AppendJoin("; ", rules.LegalActions(state).Take(80))
            .AppendLine();
        await File.WriteAllTextAsync(Path.Combine(folder, game[..8] + ".txt"), text.ToString(), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("04c502888a544c5f8acd77747a2cc059", 8)]
    public async Task Blunder(string report, int last)
    {
        Chaturaji2027Rules rules = new();
        string folder = Path.Combine(Root(), "artifacts", "reports");
        string path = Path.Combine(folder, report + ".game.json");
        Assert.SkipUnless(File.Exists(path), "No game is given.");
        using JsonDocument games = JsonDocument.Parse(
            await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)
        );
        ImmutableList<ActionDescriptor> described =
            [.. games.RootElement[0].GetProperty("actions").EnumerateArray().Select(Described)];
        GameState state = rules.CreateInitialState();
        StringBuilder text = new();
        for (int index = 0; index < described.Count; index++)
        {
            GameAction action = rules.Parse(described[index]);
            if (index >= described.Count - last)
            {
                _ = text.Append(CultureInfo.InvariantCulture, $"=== before #{index}: {action}  dice {string.Join(",", state.Dice)}").AppendLine();
                DrawSized(state, text, 8);
                if (state.DecidingSeat is { } seat && rules.LegalActions(state).Count(a => a is MoveAction) > 1)
                {
                    DecisionRequest request = new(rules, state, seat, rules.LegalActions(state));
                    GameAction? sage = await new SageBot(new Random(1)).Decide(request, TestContext.Current.CancellationToken);
                    _ = text.Append(CultureInfo.InvariantCulture, $"sage now would: {sage}").AppendLine();
                }
            }

            state = rules.Apply(state, action).State;
        }

        _ = text.AppendLine("=== at the report");
        DrawSized(state, text, 8);
        await File.WriteAllTextAsync(Path.Combine(folder, report[..8] + ".txt"), text.ToString(), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Blunders()
    {
        string[] reports =
        [
            "414532f8fed64a66a8fbf40bb24f674d", "c120936a88994fb9be4fb9c04d0b3cc5", "f678d3854eeb47188fbbd90dec3194dd",
            "8032be18d80d4158b903b9ebc5000d5d", "0f64197440f44f54bb8ca04b5a3c4a28", "8ebe0f6557d442beb7d074a2bda3f168",
            "f37ea2c065b84b08b01589992fe27336", "c04f5015bdf841a68ec6fc8d42a4fcc0", "7d6f2a5d651e4ed99713ac11c9896aba",
        ];
        ImmutableList<IBotPlaying> all =
        [
            new AthenaBot(new Random(1)), new PythiaBot(new Random(1)), new TacticianBot(new Random(1)),
            new SageBot(new Random(1)), new ArgusBot(new Random(1)), new CroesusBot(new Random(1)),
            new MidasBot(new Random(1)), new SolomonBot(new Random(1)), .. FamilyBot.All(new Random(1)),
        ];
        ImmutableDictionary<string, IBotPlaying> bots = all.ToImmutableDictionary(bot => bot.Profile.Id);
        Chaturaji2027Rules rules = new();
        string folder = Path.Combine(Root(), "artifacts", "reports");
        StringBuilder text = new();
        foreach (string report in reports)
        {
            string path = Path.Combine(folder, report + ".game.json");
            using JsonDocument games = JsonDocument.Parse(
                await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)
            );
            using JsonDocument told = JsonDocument.Parse(
                await File.ReadAllTextAsync(Path.Combine(folder, report + ".report.json"), TestContext.Current.CancellationToken)
            );
            JsonElement game = games.RootElement[0];
            ImmutableDictionary<int, string> players = game.GetProperty("seats").EnumerateArray().ToImmutableDictionary(
                seat => seat.GetProperty("id").GetInt32(),
                seat => seat.GetProperty("player").GetString() ?? "?"
            );
            ImmutableList<GameAction> actions =
                [.. game.GetProperty("actions").EnumerateArray().Select(a => rules.Parse(Described(a)))];
            ImmutableList<GameState> before = [];
            GameState state = rules.CreateInitialState();
            foreach (GameAction action in actions)
            {
                before = before.Add(state);
                state = rules.Apply(state, action).State;
            }

            _ = text.Append(CultureInfo.InvariantCulture, $"##### {report[..8]}: {told.RootElement.GetProperty("description").GetString()}").AppendLine()
                .Append("players ").AppendJoin(", ", players.OrderBy(p => p.Key).Select(p => $"{p.Key}:{p.Value}")).AppendLine();
            ImmutableList<int> botMoves =
            [
                .. Enumerable.Range(0, actions.Count)
                    .Where(i => actions[i] is MoveAction && players.GetValueOrDefault(actions[i].Actor.Value) is not "person")
                    .TakeLast(4),
            ];
            foreach (int at in botMoves)
            {
                GameState was = before[at];
                SeatId seat = actions[at].Actor;
                string player = players[seat.Value];
                ImmutableList<GameAction> legal = rules.LegalActions(was);
                string now = "?";
                if (bots.TryGetValue(player, out IBotPlaying? bot) && legal.Count(a => a is MoveAction) > 1)
                {
                    now = (await bot.Decide(new DecisionRequest(rules, was, seat, legal), TestContext.Current.CancellationToken))?.ToString() ?? "null";
                }

                _ = text.Append(CultureInfo.InvariantCulture, $"--- #{at} {player} (seat {seat.Value}) dice {string.Join(",", was.Dice)} made {Short(actions[at])}; now {now}").AppendLine();
                DrawSized(was, text, 8);
            }

            _ = text.AppendLine("--- at the report");
            DrawSized(state, text, 8);
        }

        await File.WriteAllTextAsync(Path.Combine(folder, "blunders.txt"), text.ToString(), TestContext.Current.CancellationToken);

        static string Short(GameAction action) =>
            action is MoveAction move ? $"{move.From.Value}->{move.To.Value}" : action.ToString();
    }

    [Theory]
    [InlineData("414532f8fed64a66a8fbf40bb24f674d", 88, 2, 63)]
    [InlineData("8032be18d80d4158b903b9ebc5000d5d", 79, 1, 7)]
    [InlineData("8032be18d80d4158b903b9ebc5000d5d", 77, 1, 5)]
    [InlineData("8ebe0f6557d442beb7d074a2bda3f168", 163, 1, 58)]
    public async Task PythiaRook(string report, int index, int seatId, int to)
    {
        Chaturaji2027Rules rules = new();
        string folder = Path.Combine(Root(), "artifacts", "reports");
        using JsonDocument games = JsonDocument.Parse(
            await File.ReadAllTextAsync(Path.Combine(folder, report + ".game.json"), TestContext.Current.CancellationToken)
        );
        ImmutableList<GameAction> actions =
            [.. games.RootElement[0].GetProperty("actions").EnumerateArray().Select(a => rules.Parse(Described(a)))];
        GameState state = actions.Take(index).Aggregate(rules.CreateInitialState(), (s, a) => rules.Apply(s, a).State);
        SeatId green = new(seatId);
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));
        StringBuilder text = new();
        _ = text.Append(CultureInfo.InvariantCulture, $"made {actions[index]}; legal {request.LegalActions.Count}").AppendLine();
        _ = text.AppendJoin("\n", request.LegalActions).AppendLine();
        _ = text.Append(CultureInfo.InvariantCulture, $"acting {state.ActingFor}; dice {string.Join(",", state.Dice)}; prior {actions[index - 2]} {actions[index - 1]}").AppendLine();
        DrawSized(state, text, 8);
        Bots.Learning.ValueNetworkData data = Bots.Learning.ValueNetworks.Learned[rules.Id];
        Bots.Learning.NetworkValuing valuing = new(
            Bots.Learning.PositionEncoder.Fitting(rules, data.Inputs)!,
            Bots.Learning.ValueNetwork.From(data),
            SageWeights.Learned.GetValueOrDefault(rules.Id, SageWeights.Default)
        );
        foreach (GameAction option in request.LegalActions.Where(a => a is MoveAction or PassAction))
        {
            GameState after = rules.ApplyLegal(state, option).State;
            if (rules.LegalActions(after) is [PassAction pass])
            {
                after = rules.ApplyLegal(after, pass).State;
            }

            if (option is PassAction || (option is MoveAction m && m.To.Value == to))
            {
                GameState judged = after;
                foreach (Seat enemy in after.Seats.Where(s => !after.Teams.AreAllied(s.Id, green)))
                {
                    foreach (Engine.Moves.Attack attack in rules.AttacksOf(after, enemy.Id)
                        .Where(a => judged.Position.PieceAt(a.Target) is { } p && judged.Teams.AreAllied(p.Owner, green)))
                    {
                        _ = text.Append(CultureInfo.InvariantCulture, $"   threat by {enemy.Id.Value}: {attack.Attacker.Kind} {attack.From}->{attack.Target} on {judged.Position.PieceAt(attack.Target)!.Kind} of {judged.Position.PieceAt(attack.Target)!.Owner.Value} worth {rules.KeepingWorthOf(judged.Position.PieceAt(attack.Target)!.Kind)}").AppendLine();
                    }
                }
            }

            _ = text.Append(
                CultureInfo.InvariantCulture,
                $"{option}: value {valuing.ValueOf(request, after):F4} exposure {Careful.Exposure(request, after)} appraisal {Appraisal.ValueOf(request, after, SageWeights.Default):F1} next {after.DecidingSeat?.Value}"
            ).AppendLine();
        }

        Appraiser sageValuing = new(SageWeights.Learned.GetValueOrDefault(rules.Id, SageWeights.Default));
        foreach ((GameAction action, double worth) in new Foresight(sageValuing, 3, 3).Worths(request).OrderByDescending(w => w.Worth).Take(6))
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"foresight {Brief(action)}: {worth:F2}").AppendLine();
        }

        if (request.LegalActions.FirstOrDefault(a => a is RollAction) is { } roll)
        {
            GameState rolled = rules.ApplyLegal(state, roll).State;
            foreach ((ImmutableList<int> values, double chance) in Foresight.Outcomes(rolled.AwaitedDice!))
            {
                GameState diced = rules.ApplyLegal(rolled, new DiceAction(green, values)).State;
                DecisionRequest now = request with { State = diced, LegalActions = rules.LegalActions(diced) };
                (GameAction Action, double Worth) best = now.LegalActions
                    .Select(a => (a, sageValuing.ValueOf(request, rules.ApplyLegal(diced, a).State)))
                    .MaxBy(p => p.Item2);
                _ = text.Append(CultureInfo.InvariantCulture, $"  dice {string.Join(",", values)} p{chance:F3}: as is {sageValuing.ValueOf(request, diced):F2}, best first {Brief(best.Action)} {best.Worth:F2}").AppendLine();
            }
        }

        foreach (int seed in new[] { 1, 2 })
        {
            foreach (int iterations in new[] { 1000 })
            {
                GameAction pythia = await new PythiaBot(new Random(seed), iterations, PythiaBot.Horizon, Bots.Learning.ValueNetworks.Learned)
                    .Decide(request, TestContext.Current.CancellationToken);
                _ = text.Append(CultureInfo.InvariantCulture, $"pythia seed {seed} x{iterations}: {pythia}").AppendLine();
            }
        }

        foreach (IBotPlaying bot in new IBotPlaying[] { new SageBot(new Random(1)), new TacticianBot(new Random(1)), new AthenaBot(new Random(1)) })
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"{bot.Profile.Id}: {await bot.Decide(request, TestContext.Current.CancellationToken)}").AppendLine();
        }

        await File.WriteAllTextAsync(Path.Combine(folder, $"decide-{report[..8]}-{index}.txt"), text.ToString(), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("7d6f2a5d651e4ed99713ac11c9896aba", 212, 2, 38)]
    [InlineData("f37ea2c065b84b08b01589992fe27336", 179, 3, 61)]
    [InlineData("c120936a88994fb9be4fb9c04d0b3cc5", 267, 3, 29)]
    [InlineData("0f64197440f44f54bb8ca04b5a3c4a28", 42, 2, 27)]
    [InlineData("f678d3854eeb47188fbbd90dec3194dd", 171, 0, 22)]
    public async Task ArgusWorths(string report, int index, int seatId, int to)
    {
        Chaturaji2027Rules rules = new();
        string folder = Path.Combine(Root(), "artifacts", "reports");
        using JsonDocument games = JsonDocument.Parse(
            await File.ReadAllTextAsync(Path.Combine(folder, report + ".game.json"), TestContext.Current.CancellationToken)
        );
        ImmutableList<GameAction> actions =
            [.. games.RootElement[0].GetProperty("actions").EnumerateArray().Select(a => rules.Parse(Described(a)))];
        GameState state = actions.Take(index).Aggregate(rules.CreateInitialState(), (s, a) => rules.Apply(s, a).State);
        SeatId seat = new(seatId);
        DecisionRequest request = new(rules, state, seat, rules.LegalActions(state));
        StringBuilder text = new();
        _ = text.Append(CultureInfo.InvariantCulture, $"made {actions[index]}; acting {state.ActingFor}; dice {string.Join(",", state.Dice)}; deciding {state.DecidingSeat}").AppendLine();
        foreach (int at in Enumerable.Range(index - 8, 8))
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"  #{at}: {actions[at]}").AppendLine();
        }

        DrawSized(state, text, 8);
        int allied = Teamwork.ThreatOf(request, state);
        _ = text.Append(CultureInfo.InvariantCulture, $"exposure now {Careful.Exposure(request, state)}; allied {allied}").AppendLine();
        foreach (GameAction option in Playable.Of(request))
        {
            GameState after = rules.ApplyLegal(state, option).State;
            _ = text.Append(
                CultureInfo.InvariantCulture,
                $"{Short(option)}: gain {Greedy.Gain(request, option, after)} exposure {Careful.Exposure(request, after)} team {Teamwork.ThreatOf(request, after)}"
            ).AppendLine();
            if (option is MoveAction move && move.To.Value == to)
            {
                foreach (Seat enemy in after.Seats.Where(s => !after.Teams.AreAllied(s.Id, seat)))
                {
                    foreach (Engine.Moves.Attack attack in rules.AttacksOf(after, enemy.Id)
                        .Where(a => after.Position.PieceAt(a.Target) is { } p && after.Teams.AreAllied(p.Owner, seat)))
                    {
                        _ = text.Append(CultureInfo.InvariantCulture, $"   threat {attack.Attacker.Kind} {attack.From}->{attack.Target}").AppendLine();
                    }
                }

                foreach (Engine.Moves.Attack attack in after.Seats.Where(s => after.Teams.AreAllied(s.Id, seat)).SelectMany(s => rules.AttacksOf(after, s.Id)).Where(a => a.Target.Value == to))
                {
                    _ = text.Append(CultureInfo.InvariantCulture, $"   guard {attack.Attacker.Kind} of {attack.Attacker.Owner.Value} {attack.From}->{attack.Target}").AppendLine();
                }

                foreach (Seat any in after.Seats)
                {
                    _ = text.Append(CultureInfo.InvariantCulture, $"   movers of {any.Id.Value}: {string.Join(",", rules.MoversOf(after, any.Id).Select(m => m.Value))}; turn {Careful.ArmyTurnsOf(request, after).GetValueOrDefault(any.Id)}").AppendLine();
                }

                foreach (string kind in new[] { "raja", "elephant", "pawn" })
                {
                    _ = text.Append(CultureInfo.InvariantCulture, $"   {kind}: keep {rules.KeepingWorthOf(new PieceKindId(kind))} moves {rules.MovesPerTurn(new PieceKindId(kind))}").AppendLine();
                }
            }
        }

        _ = text.Append(CultureInfo.InvariantCulture, $"argus now: {Short(await new ArgusBot(new Random(1)).Decide(request, TestContext.Current.CancellationToken))}").AppendLine();
        await File.WriteAllTextAsync(Path.Combine(folder, $"argus-{report[..8]}.txt"), text.ToString(), TestContext.Current.CancellationToken);

        static string Short(GameAction action) =>
            action is MoveAction move ? $"{move.From.Value}->{move.To.Value}" : action.GetType().Name;
    }

    [Fact]
    public async Task RajaHome()
    {
        const string report = "1932c2e24de9491f9eaa5fa4b34af194";
        string folder = Path.Combine(Root(), "artifacts", "reports");
        using JsonDocument games = JsonDocument.Parse(
            await File.ReadAllTextAsync(Path.Combine(folder, report + ".game.json"), TestContext.Current.CancellationToken)
        );
        ImmutableList<ActionDescriptor> described =
            [.. games.RootElement[0].GetProperty("actions").EnumerateArray().Select(Described)];
        ImmutableList<GameAction> actions = [.. described.Skip(1).Select(this._rules.Parse)];
        GameState state = Application.Scenarios.ScenarioStart.StateOf(described, this._rules);
        StringBuilder text = new();
        ImmutableList<int> blackMoves =
            [.. Enumerable.Range(0, actions.Count).Where(i => actions[i] is MoveAction { Actor.Value: 0 }).TakeLast(3)];
        for (int at = 0; at < actions.Count; at++)
        {
            if (blackMoves.Contains(at))
            {
                ImmutableList<GameAction> legal = this._rules.LegalActions(state);
                DecisionRequest request = new(this._rules, state, new SeatId(0), legal);
                GameAction now = await new TacticianBot(new Random(1)).Decide(request, TestContext.Current.CancellationToken);
                _ = text.Append(CultureInfo.InvariantCulture, $"#{at} dice {string.Join(",", state.Dice)} made {actions[at]}; tactician now {now}").AppendLine();
                foreach (MoveAction move in legal.OfType<MoveAction>().Where(m => state.Position.PieceAt(m.From) is { } p && this._rules.IsLeader(p.Kind)))
                {
                    GameState after = this._rules.ApplyLegal(state, move).State;
                    _ = text.Append(CultureInfo.InvariantCulture, $"   leader {move.From.Value}->{move.To.Value}: gain {Greedy.Gain(request, move, after)} exposure {Careful.Exposure(request, after)} appraisal {Appraisal.ValueOf(request, after, SageWeights.Default):F1}").AppendLine();
                }

                Draw(state, text);
            }

            state = this._rules.Apply(state, actions[at]).State;
        }

        _ = text.AppendLine("=== at the report");
        Draw(state, text);
        _ = text.Append(CultureInfo.InvariantCulture, $"thrones {string.Join(", ", this._rules.Thrones.Select(t => $"{t.Key.Value}:{t.Value.Value}"))}").AppendLine();
        await File.WriteAllTextAsync(Path.Combine(folder, $"raja-{report[..8]}.txt"), text.ToString(), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TacticianBoat()
    {
        const string report = "c04f5015bdf841a68ec6fc8d42a4fcc0";
        Chaturaji2027Rules rules = new();
        string folder = Path.Combine(Root(), "artifacts", "reports");
        using JsonDocument games = JsonDocument.Parse(
            await File.ReadAllTextAsync(Path.Combine(folder, report + ".game.json"), TestContext.Current.CancellationToken)
        );
        ImmutableList<GameAction> actions =
            [.. games.RootElement[0].GetProperty("actions").EnumerateArray().Select(a => rules.Parse(Described(a)))];
        StringBuilder text = new();
        GameState state = rules.CreateInitialState();
        for (int at = 0; at < actions.Count; at++)
        {
            ImmutableList<GameAction> legal = rules.LegalActions(state);
            if (actions[at] is MoveAction arrive && (arrive.To.Value == 27 || arrive.From.Value == 27 || state.Position.PieceAt(arrive.From)?.Owner.Value == 0))
            {
                SeatId seat = actions[at].Actor;
                DecisionRequest request = new(rules, state, seat, legal);
                string bot = seat.Value == 2
                    ? (await new TacticianBot(new Random(1)).Decide(request, TestContext.Current.CancellationToken)) is MoveAction m2 ? $"{m2.From.Value}->{m2.To.Value}" : "other"
                    : "-";
                _ = text.Append(CultureInfo.InvariantCulture, $"MOVE #{at} seat {seat.Value} {state.Position.PieceAt(arrive.From)?.Kind.Value} of {state.Position.PieceAt(arrive.From)?.Owner.Value} {arrive.From.Value}->{arrive.To.Value} dice {string.Join(",", state.Dice)}; tactician now {bot}; legal {string.Join(" ", legal.OfType<MoveAction>().Select(m => $"{m.From.Value}->{m.To.Value}"))}").AppendLine();
                DrawSized(state, text, 8);
            }

            ImmutableList<MoveAction> boat = [.. legal.OfType<MoveAction>().Where(m => m.Actor.Value == 2 && m.From.Value == 27 && m.Captures)];
            if (!boat.IsEmpty)
            {
                SeatId seat = actions[at].Actor;
                DecisionRequest request = new(rules, state, seat, legal);
                GameAction now = await new TacticianBot(new Random(1)).Decide(request, TestContext.Current.CancellationToken);
                _ = text.Append(CultureInfo.InvariantCulture, $"#{at} dice {string.Join(",", state.Dice)} made {actions[at]}; captures {string.Join(" ", boat.Select(b => b.To.Value))}; tactician now {now}").AppendLine();
                foreach (MoveAction take in boat)
                {
                    GameState after = rules.ApplyLegal(state, take).State;
                    _ = text.Append(CultureInfo.InvariantCulture, $"   27->{take.To.Value}: exposure {Careful.Exposure(request, after)} vs now {Careful.Exposure(request, state)}").AppendLine();
                }

                DrawSized(state, text, 8);
            }

            state = rules.Apply(state, actions[at]).State;
        }

        await File.WriteAllTextAsync(Path.Combine(folder, $"tactician-{report[..8]}.txt"), text.ToString(), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TacticianSpeed()
    {
        Chaturaji2027Rules rules = GrandLegionsRules.RulesOf(QuickGame.Small);
        GameState state = rules.CreateInitialState();
        Random random = new(3);
        TacticianBot tactician = new(new Random(1));
        RandomBot mover = new(random);
        StringBuilder text = new();
        int decisions = 0;
        for (int step = 0; step < 600 && state.Outcome is null && decisions < 30; step++)
        {
            SeatId seat = state.DecidingSeat!.Value;
            ImmutableList<GameAction> legal = rules.LegalActions(state);
            GameAction action;
            if (state.AwaitedDice is { } dice)
            {
                action = new DiceAction(seat, [.. Enumerable.Range(0, dice.Count).Select(_ => random.Next(1, dice.Sides + 1))]);
            }
            else if (step > 60 && legal.Count(a => a is MoveAction) > 1)
            {
                DecisionRequest request = new(rules, state, seat, legal);
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                action = await tactician.Decide(request, TestContext.Current.CancellationToken);
                decisions++;
                _ = text.Append(CultureInfo.InvariantCulture, $"step {step} legal {legal.Count}: {watch.Elapsed.TotalSeconds:F1} s").AppendLine();
            }
            else
            {
                action = await mover.Decide(new DecisionRequest(rules, state, seat, legal), TestContext.Current.CancellationToken);
            }

            state = rules.Apply(state, action).State;
        }

        await File.WriteAllTextAsync(Path.Combine(Root(), "artifacts", "reports", "tactician-speed.txt"), text.ToString(), TestContext.Current.CancellationToken);
    }

    private static void DrawSized(GameState state, StringBuilder text, int side)
    {
        for (int row = side - 1; row >= 0; row--)
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"{row * side,3} ");
            for (int column = 0; column < side; column++)
            {
                Piece? piece = state.Position.PieceAt(new CellId((row * side) + column));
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
            .AppendLine();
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
