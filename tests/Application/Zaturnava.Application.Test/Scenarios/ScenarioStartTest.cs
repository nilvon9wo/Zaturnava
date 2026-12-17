using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Scenarios;

public sealed class ScenarioStartTest
{
    private static readonly SeatId First = new(0);
    private static readonly SeatId Second = new(1);

    private readonly TinyRules _rules = new(6);

    [Theory]
    [InlineData("tiny-start", "tiny-start")]
    [InlineData("", null)]
    [InlineData("no id", null)]
    [InlineData("another kind", null)]
    [InlineData("none", null)]
    public void ScenarioIdOf_WhenTheGameStartsFromAScenario_SaysWhichIfItHasAnId(string start, string? expected)
    {
        // Arrange - the user's report of 2026-11-19: playing a scenario again should replay the scenario; or a game
        // started anew
        ImmutableList<ActionDescriptor> actions = start switch
        {
            "none" => [],
            "another kind" => [new ActionDescriptor("pass", ImmutableSortedDictionary<string, string>.Empty)],
            "no id" => [ScenarioStart.Describe(Tiny() with { Id = null! })],
            _ => [ScenarioStart.Describe(Tiny() with { Id = start })],
        };

        // Act
        string? scenario = ScenarioStart.ScenarioIdOf(actions);

        // Assert
        Assert.Equal(expected, scenario);
    }

    [Fact]
    public void StateFrom_WhenGivenPiecesTurnScoresPrisonersAndDice_SetsThemUpWithTheirStartingIds()
    {
        // Arrange - two Pawns of the first seat's, where a new game has one; the second seat's Pawn held
        Scenario scenario = Tiny() with
        {
            Pieces = ImmutableSortedDictionary<string, string>.Empty
                .Add("a1", "seat 0 pawn")
                .Add("c1", "Seat 0 Pawn")
                .Add("d1", "Seat 1 King"),
            Turn = "Seat 1",
            Scores = ImmutableSortedDictionary<string, int>.Empty.Add("Seat 1", 4),
            Prisoners = [new ScenarioPrisoner("Seat 1 Pawn", "Seat 0")],
            Dice = [2, 2],
        };

        // Act
        GameState state = ScenarioStart.StateFrom(scenario, this._rules);

        // Assert
        Assert.Equal(
            (
                new Piece(new PieceId(0), TinyRules.Pawn, First),
                new Piece(new PieceId(4), TinyRules.Pawn, First),
                new Piece(new PieceId(5), TinyRules.King, Second)
            ),
            (
                state.Position.PieceAt(new CellId(0)),
                state.Position.PieceAt(new CellId(2)),
                state.Position.PieceAt(new CellId(3))
            )
        );
        Assert.Equal(
            (Second, 1, 0, 4),
            (state.DecidingSeat, state.TurnNumber, state.Scores.GetValueOrDefault(First), state.Scores[Second])
        );
        Assert.Equal([new Prisoner(new Piece(new PieceId(2), TinyRules.Pawn, Second), First)], state.Prisoners);
        Assert.Equal([2, 2], state.Dice);
    }

    [Fact]
    public void StateFrom_WhenItGivesPalaces_SetsEachAboutItsCentreOnTheBoard()
    {
        // Arrange - the first seat's palace about b1, on the tiny board, where no step leads anywhere: b1 alone (the
        // user's report of 2026-11-19: the Mercenaries scenario had no palace to place a mercenary in)
        Scenario scenario = Tiny() with
        {
            Palaces = ImmutableSortedDictionary<string, string>.Empty.Add("Seat 0", "b1"),
        };

        // Act
        GameState state = ScenarioStart.StateFrom(scenario, this._rules);

        // Assert
        Assert.Equal(
            ("1", 1),
            (string.Join(",", state.Palaces![First].Select(cell => cell.Value)), state.Palaces.Count)
        );
    }

    [Fact]
    public void StateFrom_WhenItSaysLittle_StartsTheFirstSeatOnAnEmptyBoard()
    {
        // Arrange - nothing but its name

        // Act
        GameState state = ScenarioStart.StateFrom(Tiny(), this._rules);

        // Assert
        Assert.Equal((First, 0, true), (state.DecidingSeat, state.Position.Occupants.Count, state.RollOff.IsEmpty));
    }

    [Theory]
    [InlineData("e1", "Seat 0 Pawn", "There is no cell 'e1'.")]
    [InlineData("a1", "Seat 7 Pawn", "'Seat 7 Pawn' is not a seat and a kind of piece, as 'Black Pawn' is.")]
    [InlineData("a1", "Seat 0 Queen", "There is no kind of piece 'Queen'.")]
    public void StateFrom_WhenItNamesWhatTheRulesetLacks_ThrowsInvalidScenarioException(
        string cell,
        string piece,
        string expected
    )
    {
        // Arrange
        Scenario scenario = Tiny() with { Pieces = ImmutableSortedDictionary<string, string>.Empty.Add(cell, piece) };

        // Act
        InvalidScenarioException exception =
            Assert.Throws<InvalidScenarioException>(() => ScenarioStart.StateFrom(scenario, this._rules));

        // Assert
        Assert.Equal(expected, exception.Message);
    }

    [Fact]
    public void StateOf_WhenTheFirstActionCarriesAScenario_StartsFromIt()
    {
        // Arrange
        ImmutableList<ActionDescriptor> actions = [ScenarioStart.Describe(Tiny() with { Turn = "Seat 1" })];

        // Act
        GameState state = ScenarioStart.StateOf(actions, this._rules);

        // Assert
        Assert.Equal((Second, 0), (state.DecidingSeat, state.Position.Occupants.Count));
    }

    [Fact]
    public void StateOf_WhenTheFirstActionDealsTheGame_DealsItByItsSeed()
    {
        // Arrange - the loaded dice roll the seed, 4, which the tiny rules score to the first seat
        ImmutableList<ActionDescriptor> actions = [ScenarioStart.Dealt(new LoadedDice(4))];

        // Act
        GameState state = ScenarioStart.StateOf(actions, new TinyRules(6, isDealt: true));

        // Assert
        Assert.Equal(
            (true, false, 4),
            (
                ScenarioStart.IsStart(actions[0]),
                ScenarioStart.IsStart(new PassAction(First).Describe()),
                state.Scores[First]
            )
        );
    }

    [Fact]
    public void StateOf_WhenTheDealKeepsWhatItDealt_StartsFromThatWhateverTheSeedDealsNow()
    {
        // Arrange - a deal keeping a piece, a throne, a palace and terrain the tiny rules would never deal (the
        // user's word of 2026-11-20: a change to dealing must not change a game dealt before it)
        Piece rook = new(new PieceId(7), new PieceKindId("rook"), First);
        KeptDeal kept = new(
            [new KeptPiece(2, 7, "rook", First.Value)],
            ImmutableSortedDictionary<int, int>.Empty.Add(First.Value, 2),
            ImmutableSortedDictionary<int, ImmutableList<int>>.Empty.Add(First.Value, [1, 2]),
            5
        );
        ActionDescriptor deal = ScenarioStart.Dealt(new LoadedDice(4));
        ImmutableList<ActionDescriptor> actions =
            [deal with { Arguments = deal.Arguments.Add(ScenarioStart.KeptArgument, kept.Serialized()) }];

        // Act
        GameState state = ScenarioStart.StateOf(actions, new TinyRules(6, isDealt: true));

        // Assert - the seed still scored, and the rest as kept
        Assert.Equal(
            (4, rook, rook, new CellId(2), "1,2", 5),
            (
                state.Scores[First],
                state.Position.Occupants[new CellId(2)],
                state.Start!.Occupants[new CellId(2)],
                state.Thrones![First],
                string.Join(",", state.Palaces![First].Select(cell => cell.Value)),
                state.Terrain
            )
        );
    }

    [Fact]
    public void FamiliesOf_ADealNamingSeatsFamiliesOrNone_GivesThemBackBySeat()
    {
        // Arrange - a bot of Makruk's pieces at the second seat; no seat of any family; no deal at all
        ActionDescriptor named = ScenarioStart.Dealt(new LoadedDice(4), families: [null, "Makruk+Western"]);
        ActionDescriptor unnamed = ScenarioStart.Dealt(new LoadedDice(4), families: [null, null]);

        // Act
        ImmutableList<string?>? families = ScenarioStart.FamiliesOf([named]);

        // Assert
        Assert.Equal(
            ("-|Makruk+Western", true, true, true),
            (
                string.Join('|', families!.Select(family => family ?? "-")),
                ScenarioStart.FamiliesOf([unnamed]) is null,
                ScenarioStart.FamiliesOf([]) is null,
                ScenarioStart.FamiliesOf([new PassAction(First).Describe()]) is null
            )
        );
    }

    [Fact]
    public void ReservesOf_ADealKeepingSomeBackOrNone_GivesThemBackBySeat()
    {
        // Arrange - the user's issue 675: the second and fourth seats keep 20 back; none keeps any; a draft keeps none
        ActionDescriptor kept = ScenarioStart.Dealt(new LoadedDice(4), reserves: [0, 20, 0, 20]);
        ActionDescriptor none = ScenarioStart.Dealt(new LoadedDice(4), reserves: [0, 0, 0, 0]);
        ActionDescriptor drafted =
            ScenarioStart.Dealt(new LoadedDice(4), drafting: new DraftSettings(100, null), reserves: [0, 20, 0, 20]);

        // Act
        ImmutableList<int>? reserves = ScenarioStart.ReservesOf([kept]);

        // Assert
        Assert.Equal(
            ("0|20|0|20", true, true, true, true),
            (
                string.Join('|', reserves!),
                ScenarioStart.ReservesOf([none]) is null,
                ScenarioStart.ReservesOf([drafted]) is null,
                ScenarioStart.ReservesOf([]) is null,
                ScenarioStart.ReservesOf([new PassAction(First).Describe()]) is null
            )
        );
    }

    [Theory]
    [InlineData(SurplusUse.Stronger, null, new int[0], "0|0|0|0")]
    [InlineData(SurplusUse.Diverse, null, new int[0], "20|20|20|20")]
    [InlineData(SurplusUse.Diverse, 7, new int[0], "7|7|7|7")]
    [InlineData(SurplusUse.Diverse, -3, new int[0], "0|0|0|0")]
    [InlineData(SurplusUse.Random, null, new[] { 1 }, "0|0|0|0")]
    [InlineData(SurplusUse.Random, null, new[] { 2 }, "20|20|20|20")]
    [InlineData(SurplusUse.RandomEach, null, new[] { 1, 2, 2, 1 }, "0|20|20|0")]
    [InlineData(SurplusUse.Surprise, null, new[] { 1 }, "0|0|0|0")]
    [InlineData(SurplusUse.Surprise, null, new[] { 2 }, "20|20|20|20")]
    [InlineData(SurplusUse.Surprise, null, new[] { 4, 2, 1, 1, 2 }, "20|0|0|20")]
    [InlineData(SurplusUse.Diverse, null, new int[0], "65|65|65|65", 145)]
    [InlineData(SurplusUse.Diverse, null, new int[0], "20|20|20|20", 80)]
    [InlineData(SurplusUse.Diverse, 30, new int[0], "30|30|30|30", 145)]
    public void ReservesOf_EachUse_KeepsBackWhatItSaysForEachSeat(
        SurplusUse use,
        int? most,
        int[] rolls,
        string expected,
        int? asked = null
    )
    {
        // Arrange - the user's issue 675, on a budget of 100 recommended, so 20 starting points recommended, and all a
        // budget asked is above it (the user, 2026-12-17: "it isn't a real problem if there is an excess on starting
        // score")
        Surplus surplus = new(use, most);

        // Act
        ImmutableList<int> reserves = ScenarioStart.ReservesOf(new ScriptedDice(rolls), surplus, 100, 4, asked);

        // Assert
        Assert.Equal(expected, string.Join('|', reserves));
    }

    [Fact]
    public void Kept_WhenTheGameIsDealtOrNot_KeepsWhatADealDealtOnce()
    {
        // Arrange
        TinyRules rules = new(6, isDealt: true);
        ActionDescriptor deal = ScenarioStart.Dealt(new LoadedDice(4));
        ActionDescriptor pass = new PassAction(First).Describe();

        // Act
        ActionDescriptor kept = ScenarioStart.Kept(deal, rules);

        // Assert - kept as dealt, once; a game not dealt, and one begun no way of its own, keep nothing
        Assert.Equal(
            (false, true, kept, pass, true, true),
            (
                ScenarioStart.IsKept([deal]),
                ScenarioStart.IsKept([kept]),
                ScenarioStart.Kept(kept, rules),
                ScenarioStart.Kept(pass, rules),
                ScenarioStart.IsKept([pass]),
                ScenarioStart.IsKept([])
            )
        );
        GameState fresh = ScenarioStart.StateOf([deal], rules);
        GameState again = ScenarioStart.StateOf([kept], rules);
        Assert.Equal(
            (fresh.Scores[First], fresh.Terrain, fresh.Position.Occupants.Count, fresh.Palaces is null),
            (again.Scores[First], again.Terrain, again.Position.Occupants.Count, again.Palaces is null)
        );
    }

    [Fact]
    public void KeptDeal_WhenADealHasThronesAndPalacesOrNone_KeepsThemSo()
    {
        // Arrange
        GameState initial = new TinyRules(6).CreateInitialState();
        GameState dealt = initial with
        {
            Position = Position.Empty.Place(new CellId(3), new Piece(new PieceId(1), new PieceKindId("king"), Second)),
            Thrones = ImmutableDictionary<SeatId, CellId>.Empty.Add(Second, new CellId(3)),
            Palaces = ImmutableDictionary<SeatId, ImmutableList<CellId>>.Empty.Add(Second, [new CellId(3)]),
            Terrain = 2,
        };
        GameState bare = initial with { Thrones = null, Palaces = null };

        // Act
        GameState again = KeptDeal.Parsed(KeptDeal.Of(dealt).Serialized()).Applied(initial);
        GameState bareAgain = KeptDeal.Of(bare).Applied(dealt);

        // Assert
        Assert.Equal(
            (
                dealt.Position.Occupants[new CellId(3)],
                new CellId(3),
                new CellId(3),
                2,
                (ImmutableDictionary<SeatId, CellId>?)null,
                (ImmutableDictionary<SeatId, ImmutableList<CellId>>?)null
            ),
            (
                again.Position.Occupants[new CellId(3)],
                again.Thrones![Second],
                again.Palaces![Second].Single(),
                again.Terrain,
                bareAgain.Thrones,
                bareAgain.Palaces
            )
        );
    }

    [Fact]
    public void StateOf_WhenTheArmiesAreDealtABudget_DealsThemIt()
    {
        // Arrange - the tiny rules keep the budget dealt as the third seat's score
        ImmutableList<ActionDescriptor> actions = [ScenarioStart.Dealt(new LoadedDice(4), budget: 40)];

        // Act
        GameState state = ScenarioStart.StateOf(actions, new TinyRules(6, isDealt: true));

        // Assert
        Assert.Equal((40, 40), (state.Scores[new SeatId(2)], ScenarioStart.ArmyBudgetOf(actions)));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("played")]
    [InlineData("unbudgeted")]
    [InlineData("drafted")]
    public void ArmyBudgetOf_WhenNoArmyIsDealtABudget_IsNone(string start)
    {
        // Arrange - no actions; one played; a deal with no budget; a draft, whose budget is the draft's
        ImmutableList<ActionDescriptor> actions = start switch
        {
            "none" => [],
            "played" => [new PassAction(First).Describe()],
            "unbudgeted" => [ScenarioStart.Dealt(new LoadedDice(4))],
            _ => [ScenarioStart.Dealt(new LoadedDice(4), drafting: new DraftSettings(40), budget: 40)],
        };

        // Act
        int? budget = ScenarioStart.ArmyBudgetOf(actions);

        // Assert
        Assert.Null(budget);
    }

    [Fact]
    public void StateOf_WhenTheGameWasDealtBeforeTerrainWas_DealsItNone()
    {
        // Arrange - a deal of seed 4 as games were dealt before terrain was, and one dealt now
        ActionDescriptor now = ScenarioStart.Dealt(new LoadedDice(4));
        ActionDescriptor before = now with { Arguments = now.Arguments.Remove("terrain") };
        TinyRules rules = new(6, isDealt: true);

        // Act
        (int Before, int Now) terrain = (
            ScenarioStart.StateOf([before], rules).Terrain,
            ScenarioStart.StateOf([now], rules).Terrain
        );

        // Assert
        Assert.Equal((0, 1), terrain);
    }

    [Fact]
    public void StateOf_WhenTheGameWasDealtBeforePalacePiecesWere_DealsItsArmiesNone()
    {
        // Arrange - a deal of seed 4 as games were dealt before armies held palace pieces, and one dealt now
        ActionDescriptor now = ScenarioStart.Dealt(new LoadedDice(4));
        ActionDescriptor before = now with { Arguments = now.Arguments.Remove("palace-pieces") };
        TinyRules rules = new(6, isDealt: true);

        // Act
        (bool Before, bool Now) held = (
            ScenarioStart.StateOf([before], rules).HasPalacePieces,
            ScenarioStart.StateOf([now], rules).HasPalacePieces
        );

        // Assert
        Assert.Equal((false, true), held);
    }

    [Fact]
    public void StateOf_WhenTheGameWasDealtBeforeEdgePalacesWere_DealsItNone()
    {
        // Arrange - a deal of seed 4 as games were dealt before a palace could stand partly outside a kingdom
        ActionDescriptor now = ScenarioStart.Dealt(new LoadedDice(4));
        ActionDescriptor before = now with { Arguments = now.Arguments.Remove("edge-palaces") };
        TinyRules rules = new(6, isDealt: true);

        // Act
        (bool Before, bool Now) atEdge = (
            ScenarioStart.StateOf([before], rules).HasEdgePalaces,
            ScenarioStart.StateOf([now], rules).HasEdgePalaces
        );

        // Assert
        Assert.Equal((false, true), atEdge);
    }

    [Fact]
    public void StateOf_WhenTheGameWasDealtBeforeThereWasAnotherEditionOfThePieces_DealsItFromTheFirst()
    {
        // Arrange - a deal of seed 4 as games were dealt before the Checkers and Tafl pieces, and one dealt now
        ActionDescriptor now = ScenarioStart.Dealt(new LoadedDice(4));
        ActionDescriptor before = now with { Arguments = now.Arguments.Remove("edition") };
        TinyRules rules = new(6, isDealt: true);

        // Act
        (int Before, int Now) editions = (
            ScenarioStart.StateOf([before], rules).Edition,
            ScenarioStart.StateOf([now], rules).Edition
        );

        // Assert
        Assert.Equal((0, ScenarioStart.Edition), editions);
    }

    [Fact]
    public void StateOf_WhenTheGameWasDealtToPromoteAtTheSide_ReplaysItSo()
    {
        // Arrange - a deal of seed 4 asked to promote at the side, one not, and a game not dealt
        ImmutableList<ActionDescriptor> sided = [ScenarioStart.Dealt(new LoadedDice(4), promotesAtSide: true)];
        ImmutableList<ActionDescriptor> unsided = [ScenarioStart.Dealt(new LoadedDice(4))];
        ImmutableList<ActionDescriptor> scenario = [ScenarioStart.Describe(Tiny())];
        TinyRules rules = new(6, isDealt: true);

        // Act
        (bool Sided, bool Unsided, bool Scenario, bool None) promoting = (
            ScenarioStart.StateOf(sided, rules).PromotesAtSide,
            ScenarioStart.StateOf(unsided, rules).PromotesAtSide,
            ScenarioStart.PromotesAtSide(scenario),
            ScenarioStart.PromotesAtSide([])
        );

        // Assert
        Assert.Equal((true, false, false, false), promoting);
    }

    [Fact]
    public void SpentOf_WhenTheArmiesWereDealtDraftedOrNeither_TellsWhatEachHadToSpend()
    {
        // Arrange - none set, so the tiny rules' own, which is none; one set for the deal; one for the draft
        TinyRules rules = new(6, isDealt: true);
        ImmutableList<ActionDescriptor> dealt = [ScenarioStart.Dealt(new LoadedDice(4))];
        ImmutableList<ActionDescriptor> budgeted = [ScenarioStart.Dealt(new LoadedDice(4), budget: 90)];
        ImmutableList<ActionDescriptor> drafted =
            [ScenarioStart.Dealt(new LoadedDice(4), drafting: new DraftSettings(70))];

        // Act
        (int? Dealt, int? Budgeted, int? Drafted, int? Scenario, int? None) spent = (
            ScenarioStart.SpentOf(dealt, rules),
            ScenarioStart.SpentOf(budgeted, rules),
            ScenarioStart.SpentOf(drafted, rules),
            ScenarioStart.SpentOf([ScenarioStart.Describe(Tiny())], rules),
            ScenarioStart.SpentOf([], rules)
        );

        // Assert
        Assert.Equal(((int?)null, (int?)90, (int?)70, (int?)null, (int?)null), spent);
    }

    [Fact]
    public void TerrainOf_WhenTheGameWasDealtOnTerrainChosenOrNot_TellsWhatWasChosen()
    {
        // Arrange - a deal whose creator chose a bit of its terrain, one that chose none, and a game not dealt
        ImmutableList<ActionDescriptor> chosen =
            [ScenarioStart.Dealt(new LoadedDice(4), terrain: new TerrainChoice(0b10, 0b11))];
        ImmutableList<ActionDescriptor> unchosen =
            [ScenarioStart.Dealt(new LoadedDice(4), terrain: new TerrainChoice(0, 0b11))];

        // Act
        (TerrainChoice? Chosen, TerrainChoice? Unchosen, TerrainChoice? Scenario, TerrainChoice? None) terrains = (
            ScenarioStart.TerrainOf(chosen),
            ScenarioStart.TerrainOf(unchosen),
            ScenarioStart.TerrainOf([ScenarioStart.Describe(Tiny())]),
            ScenarioStart.TerrainOf([])
        );

        // Assert
        Assert.Equal((new TerrainChoice(0b10, 0b10), null, null, null), terrains);
    }

    [Fact]
    public void StateOf_WhenTheGameBeganWithoutDice_ReplaysItSo()
    {
        // Arrange - dealt without dice, dealt with them, begun without them undealt, and from a scenario
        ImmutableList<ActionDescriptor> dealt =
            [ScenarioStart.Dealt(new LoadedDice(4), choices: new GameChoices(AreDiceOff: true))];
        ImmutableList<ActionDescriptor> withDice = [ScenarioStart.Dealt(new LoadedDice(4))];
        ImmutableList<ActionDescriptor> setUp = [ScenarioStart.WithoutDice()];
        ImmutableList<ActionDescriptor> scenario = [ScenarioStart.Describe(Tiny())];
        TinyRules rules = new(6, isDealt: true);

        // Act
        (bool Dealt, bool WithDice, bool SetUp, bool Scenario, bool None, bool IsStart) off = (
            ScenarioStart.StateOf(dealt, rules).AreDiceOff,
            ScenarioStart.StateOf(withDice, rules).AreDiceOff,
            ScenarioStart.StateOf(setUp, rules).AreDiceOff,
            ScenarioStart.StateOf(scenario, rules).AreDiceOff,
            ScenarioStart.AreDiceOff([]),
            ScenarioStart.IsStart(setUp[0])
        );

        // Assert
        Assert.Equal((true, false, true, false, false, true), off);
    }

    [Theory]
    [InlineData(true, 4, true, 6)]
    [InlineData(true, null, false, 6)]
    [InlineData(false, 4, true, null)]
    [InlineData(false, null, false, null)]
    public void Chosen_WhateverTheDealSaid_SaysAsAsked(bool wasOff, int? wasIdle, bool isAsked, int? idleAsked)
    {
        // Arrange
        ActionDescriptor deal =
            ScenarioStart.Dealt(new LoadedDice(4), choices: new GameChoices(wasOff, wasIdle, wasOff ? 2 : null));

        // Act
        ActionDescriptor again = ScenarioStart.Chosen(deal, new GameChoices(isAsked, idleAsked, isAsked ? 1 : null));

        // Assert - an opener said only of a game without dice
        int? opener = isAsked ? 1 : null;
        Assert.Equal(
            (isAsked, idleAsked, opener),
            (ScenarioStart.AreDiceOff([again]), ScenarioStart.IdleRoundsOf([again]), ScenarioStart.OpenerOf([again]))
        );
    }

    [Fact]
    public void SetUp_WhenNothingIsSet_IsNoneButWhenIdleRoundsAreReplaysThem()
    {
        // Arrange
        TinyRules rules = new(6);

        // Act
        (ActionDescriptor? None, int? Idle, bool AreDiceOff) set = (
            ScenarioStart.SetUp(GameChoices.None),
            ScenarioStart.StateOf([ScenarioStart.SetUp(new GameChoices(IdleRounds: 7))!], rules).IdleRounds,
            ScenarioStart.StateOf([ScenarioStart.SetUp(new GameChoices(IdleRounds: 7))!], rules).AreDiceOff
        );

        // Assert
        (ActionDescriptor? None, int? Idle, bool AreDiceOff) expected = (null, 7, false);
        Assert.Equal(expected, set);
    }

    [Fact]
    public void StateFrom_WhenTheScenarioPromotesAtTheSide_StartsSo()
    {
        // Arrange
        Scenario scenario = Tiny() with { PromotesAtSide = true };

        // Act
        GameState state = ScenarioStart.StateFrom(scenario, this._rules);

        // Assert
        Assert.True(state.PromotesAtSide);
    }

    [Fact]
    public void StateOf_WhenTheGameIsDrafted_DealsItThenHasItsArmiesDraftedBySeed()
    {
        // Arrange
        ImmutableList<ActionDescriptor> actions =
            [ScenarioStart.Dealt(new LoadedDice(4), drafting: DraftSettings.Default)];

        // Act
        GameState state = ScenarioStart.StateOf(actions, new TinyRules(6, isDealt: true));

        // Assert
        Assert.Equal((4, 4, 1), (state.Draft!.Seed, state.Scores[First], state.Terrain));
    }

    [Theory]
    [InlineData(null, null, false, false, false)]
    [InlineData(30, 1, false, false, false)]
    [InlineData(null, null, true, false, false)]
    [InlineData(null, null, true, true, false)]
    [InlineData(null, null, false, true, false)]
    [InlineData(null, null, true, false, true)]
    [InlineData(30, 1, false, false, true)]
    public void DraftingOf_WhenTheGameWasDraftedAsSet_ReplaysItSoAndSaysHow(
        int? budget,
        int? drafter,
        bool isSecret,
        bool isHiddenFromAllies,
        bool isSimultaneous
    )
    {
        // Arrange - hidden from allies only if in secret; all at once only if each drafts their own
        DraftSettings set = new(budget, drafter is { } seat ? new SeatId(seat) : null)
        {
            IsSecret = isSecret,
            IsHiddenFromAllies = isHiddenFromAllies,
            IsSimultaneous = isSimultaneous,
        };
        ImmutableList<ActionDescriptor> actions = [ScenarioStart.Dealt(new LoadedDice(4), drafting: set)];

        // Act
        GameState state = ScenarioStart.StateOf(actions, new TinyRules(6, isDealt: true));

        // Assert
        DraftSettings replayed = set with
        {
            IsHiddenFromAllies = isSecret && isHiddenFromAllies,
            IsSimultaneous = isSimultaneous && drafter is null,
        };
        Assert.Equal(
            (replayed, budget ?? 0, set.Drafter),
            (ScenarioStart.DraftingOf(actions), state.Draft!.Left[First], state.Draft.Drafter)
        );
    }

    [Fact]
    public void RulesOf_WhenTheGamesBoardWasSet_PlaysItOnThatBoardAndElseAsTheRulesetIs()
    {
        // Arrange
        TinyRules rules = new(6, isDealt: true) { SizableBoard = new BoardSize(4, 4, 1, 1) };
        ImmutableList<ActionDescriptor> sized =
            [ScenarioStart.Dealt(new LoadedDice(4), board: new BoardSize(3, 5, 1, 1))];
        ImmutableList<ActionDescriptor> square =
            [ScenarioStart.Dealt(new LoadedDice(4), board: new BoardSize(3, 3, 1, 1))];
        ImmutableList<ActionDescriptor> unsized = [ScenarioStart.Dealt(new LoadedDice(4))];

        // Act
        (string Sized, string Square, string Unsized) names = (
            ScenarioStart.RulesOf(sized, rules).Name,
            ScenarioStart.RulesOf(square, rules).Name,
            ScenarioStart.RulesOf(unsized, rules).Name
        );

        // Assert
        Assert.Equal(
            (("Tiny 3 × 5", "Tiny 3 × 3", "Tiny"), (BoardSize?)new BoardSize(3, 5, 1, 1), (BoardSize?)null, false),
            (
                names,
                ScenarioStart.BoardOf(sized),
                ScenarioStart.BoardOf(unsized),
                square[0].Arguments.ContainsKey("height")
            )
        );
    }

    [Fact]
    public void RulesOf_WhenTheGamesBoardMayNoLongerBeSet_ThrowsArgumentException()
    {
        // Arrange - a board of one cell a side, which the tiny rules are never played on
        ImmutableList<ActionDescriptor> actions =
            [ScenarioStart.Dealt(new LoadedDice(4), board: new BoardSize(1, 1, 1, 1))];
        TinyRules rules = new(6, isDealt: true) { SizableBoard = new BoardSize(4, 4, 1, 1) };

        // Act
        ArgumentException exception = Assert.Throws<ArgumentException>(() => ScenarioStart.RulesOf(actions, rules));

        // Assert
        Assert.StartsWith(
            "Tiny is not played on BoardSize { Width = 1, Height = 1, KingdomWidth = 1, KingdomDepth = 1 }.",
            exception.Message,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void IsDrafted_WhenTheGameWasNotDrafted_IsFalseElseTrue()
    {
        // Arrange
        ImmutableList<ImmutableList<ActionDescriptor>> games =
        [
            [],
            [ScenarioStart.Describe(Tiny())],
            [ScenarioStart.Dealt(new LoadedDice(4), areAlike: true)],
            [ScenarioStart.Dealt(new LoadedDice(4), drafting: DraftSettings.Default)],
        ];

        // Act
        ImmutableList<bool> drafted = [.. games.Select(ScenarioStart.IsDrafted)];

        // Assert
        Assert.Equal([false, false, false, true], drafted);
    }

    [Fact]
    public void AreAlike_WhenTheGameWasNotDealtAlike_IsFalseElseTrue()
    {
        // Arrange
        ImmutableList<ImmutableList<ActionDescriptor>> games =
        [
            [],
            [ScenarioStart.Describe(Tiny())],
            [ScenarioStart.Dealt(new LoadedDice(4))],
            [ScenarioStart.Dealt(new LoadedDice(4), areAlike: true)],
        ];

        // Act
        ImmutableList<bool> alike = [.. games.Select(ScenarioStart.AreAlike)];

        // Assert
        Assert.Equal([false, false, false, true], alike);
    }

    [Fact]
    public void StateOf_WhenNoActionCarriesAScenario_StartsANewGame()
    {
        // Arrange - no actions at all

        // Act
        GameState state = ScenarioStart.StateOf([], this._rules);

        // Assert
        Assert.Equal(this._rules.CreateInitialState().Position.Occupants, state.Position.Occupants);
    }

    private static Scenario Tiny() => new(TinyRules.RulesetId, "Tiny", "For trying");
}
