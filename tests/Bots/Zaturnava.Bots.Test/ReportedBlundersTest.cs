using System.Collections.Immutable;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// The blunders the user reported in games played, each replayed from the game's history (Histories) to the move
/// the bot made, and put to the bot as it plays now.
/// </summary>
public sealed class ReportedBlundersTest
{
    private static readonly SeatId Yellow = new(1);

    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task YiSunSin_WhenItsElephantsOnlyMoveIsIntoAnEnemysReach_StandsStill(int seed)
    {
        // Arrange - the user's report of 2026-12-04, the small game: Yellow, having rolled 3 and 2, its Elephant on d3,
        // Black's leader on a5, Yellow's own throne; "the elephant moved to b6 where it could and was immediately taken
        // by the green king.... a twice over stupid move for an allegedly hard bot". Red's Zebra on c3 blocked the
        // Elephant's way to a5, so b6 was its only move; passing left the user, on Yellow's throne, to move it there,
        // or not: "I could have used my turn to do something else and left the elephant to live another turn"
        (IRulesApplying rules, GameState state) = Replayed("0b62c823.json", Yellow, 15, 31);
        DecisionRequest request = new(rules, state, Yellow, rules.LegalActions(state));
        MoveAction blunder = new(Yellow, new CellId(15), new CellId(31));
        Assert.True(
            Careful.Exposure(request, rules.ApplyLegal(state, new PassAction(Yellow)).State)
                < Careful.Exposure(request, rules.ApplyLegal(state, blunder).State)
        );
        FamilyBot bot = FamilyBot.All(new Random(seed)).Single(family => family.Profile.Id == "yi-sun-sin");

        // Act
        GameAction action = await bot.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new PassAction(Yellow), action);
    }

    [Fact]
    public void HandOver_WhenAnEnemyHoldsTheThrone_LeavesTheEnemyItsMovesOnceTheAllyPasses()
    {
        // Arrange - the same turn: Black's leader on Yellow's throne (the user, 2026-12-04: "Letting an ally take
        // your turn should not take the occupier's moves away!")
        (IRulesApplying rules, GameState state) = Replayed("0b62c823.json", Yellow, 15, 31);
        SeatId red = new(3);
        GameState handed = rules.ApplyLegal(state, new HandOverAction(Yellow, red)).State;

        // Act
        GameState passed = rules.ApplyLegal(handed, new PassAction(red)).State;

        // Assert - Black moves Yellow's army, as had Yellow passed itself
        Assert.Equal(
            (new SeatId(0), Yellow),
            (passed.DecidingSeat, passed.ActingFor)
        );
    }

    /// <summary>
    /// The rules of the game in <paramref name="file"/>, and its state just before <paramref name="seat"/> moved
    /// from <paramref name="from"/> to <paramref name="to"/>, the last time it did.
    /// </summary>
    private static (IRulesApplying Rules, GameState State) Replayed(string file, SeatId seat, int from, int to)
    {
        using JsonDocument history = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Histories", file))
        );
        string rulesetId = history.RootElement.GetProperty("rulesetId").GetString()!;
        ImmutableList<ActionDescriptor> described =
        [
            .. history.RootElement.GetProperty("actions").EnumerateArray().Select(action => new ActionDescriptor(
                action.GetProperty("kind").GetString()!,
                action.GetProperty("arguments").EnumerateObject().ToImmutableSortedDictionary(
                    argument => argument.Name,
                    argument => argument.Value.GetString() ?? string.Empty,
                    StringComparer.Ordinal
                )
            )),
        ];
        IRulesApplying rules = ScenarioStart.RulesOf(
            described,
            GrandLegionsRules.RulesOf(QuickGame.All.Single(game => game.Id == rulesetId))
        );
        MoveAction made = new(seat, new CellId(from), new CellId(to));
        int at = described.FindLastIndex(action => action.Kind == "move" && rules.Parse(action) == made);
        GameState state = Enumerable.Range(0, at)
            .Where(index => ScenarioStart.IsReplayed(described, index))
            .Aggregate(
                ScenarioStart.StateOf(described, rules),
                (before, index) => rules.Apply(before, rules.Parse(described[index])).State
            );
        return (rules, state);
    }
}
