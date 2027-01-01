using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Bots;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Rulesets;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Persistence.InMemory;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Games;

public sealed class GameServiceTest
{
    private const int GameLength = 6;
    private const int AtOnce = 100;
    private const string SecondFirst = "second-first";
    private const string Rolling = "rolling";
    private static readonly SeatId First = new(0);
    private static readonly SeatId Second = new(1);
    private static readonly SeatPlan Bot = new(FirstChoiceBot.BotId);

    private static readonly ActionDescriptor FaceOff =
        new FaceOffAction(First, new CellId(1), new CellId(3)).Describe();

    private static readonly TimeSpan FiveSeconds = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Grace = GameServiceSettings.DefaultAwayGrace;

    private readonly RecordingNotifier _notifier = new();
    private readonly SteppedTime _time = new();
    private readonly InMemoryPlayerStore _players = new();
    private readonly GameGate _gate = new();
    private readonly OutsideBotLobby _lobby;
    private readonly GameService _service;
    private readonly GameService _paced;
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    /// <summary>Two services: one whose bots reply at once, one whose bots wait to be advanced.</summary>
    public GameServiceTest()
    {
        this._lobby = new OutsideBotLobby(this._time);
        this._service = this.Service(GameServiceSettings.Default with { MaximumBotSteps = AtOnce });
        this._paced = this.Service(GameServiceSettings.Default);
    }

    [Fact]
    public void Rulesets_WhenListed_AreTheRegisteredOnes()
    {
        // Arrange - nothing beyond the service

        // Act
        ImmutableList<IRulesApplying> rulesets = this._service.Rulesets;

        // Assert
        Assert.Equal([TinyRules.RulesetId, RollingRules.RulesetId], rulesets.Select(rules => rules.Id));
    }

    [Fact]
    public void Bots_WhenListed_AreTheRegisteredOnes()
    {
        // Arrange - nothing beyond the service

        // Act
        ImmutableList<BotProfile> bots = this._service.Bots;

        // Assert
        Assert.Equal([FirstChoiceBot.BotId], bots.Select(bot => bot.Id));
    }

    [Fact]
    public async Task Create_WhenTheRulesetIsUnknown_ThrowsUnknownRulesetException()
    {
        // Arrange - nothing beyond the service

        // Act
        Task<GameId> creating = this._service.Create("chess", [SeatPlan.Open, SeatPlan.Open], this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<UnknownRulesetException>(() => creating);
    }

    [Fact]
    public async Task Create_WhenFromAScenario_StartsAndReplaysFromIt()
    {
        // Arrange
        GameId id = await this._paced.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            SecondFirst,
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Equal((ScenarioStart.Kind, Second), (snapshot.Record.Actions[0].Kind, snapshot.State.DecidingSeat));
        Assert.Equal([Rolling, SecondFirst], this._paced.Scenarios.Select(scenario => scenario.Id));
    }

    [Fact]
    public async Task Create_WhenTheRulesetDealsEachGame_DealsItBySeedAndReplaysFromTheDeal()
    {
        // Arrange - the loaded dice roll the seed, 4, which the tiny rules score to the first seat
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert - and keeping what it dealt, so that it replays so however dealing changes (2026-11-20)
        Assert.Equal(
            (ScenarioStart.DealKind, 4, true),
            (
                snapshot.Record.Actions[0].Kind,
                snapshot.State.Scores[First],
                ScenarioStart.IsKept(snapshot.Record.Actions)
            )
        );
    }

    [Fact]
    public async Task Create_WhenABotIsThinkingOnTheHost_DealsOnlyOnceItIsDone()
    {
        // Arrange - MonsterASP, 2026-12-30: the site disabled for its load; dealing a large board's armies takes
        // seconds of a processor, as a bot's search does. A bot thinking on the host, in another game
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        IDisposable thinking = await this._gate.Think();

        // Act
        Task<GameId> creating = service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        await Task.Delay(TimeSpan.FromMilliseconds(100), this._cancellation);
        bool wasDealt = creating.IsCompleted;
        thinking.Dispose();
        _ = await creating;

        // Assert - dealt once the bot was done
        Assert.False(wasDealt);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task Create_WhenABotOfAFamilyIsSeatedInADealtGame_DealsItsArmyOfItsFamilyUnlessArmiesAreAlike(
        bool areAlike,
        int expected
    )
    {
        // Arrange - a bot of Makruk's pieces at the second seat; every army alike, or not (the user's report of
        // 2026-11-20: Naresuan dealt every game's pieces; and word: no bot's family overrides armies alike). The tiny
        // rules score to the fourth seat how many seats were dealt a family, if any were told.
        GameService service = this.Service(
            GameServiceSettings.Default,
            bots: [new FirstChoiceBot(family: "Makruk")],
            isDealt: true,
            isDraftable: false
        );
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, new SeatPlan(FirstChoiceBot.BotId)],
            null,
            new Dealing(areAlike),
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(expected, snapshot.State.Scores.GetValueOrDefault(new SeatId(3)));
    }

    [Fact]
    public async Task KeepDeals_WhenGamesWereDealtBeforeDealsWereKept_KeepsTheirsAloneOfThoseStillPlayed()
    {
        // Arrange - dealt before deals were kept: of an offered ruleset; of one retired; one its rules no longer
        // replay; and one kept already, as is one not dealt
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store, isDealt: true);
        ActionDescriptor deal = ScenarioStart.Dealt(new LoadedDice(4));
        GameRecord unkept = new(new GameId("unkept"), TinyRules.RulesetId, [new OpenSeat(), new OpenSeat()], [deal], 0);
        GameRecord[] games =
        [
            unkept,
            unkept with { Id = new GameId("retired"), RulesetId = "retired" },
            unkept with { Id = new GameId("broken"), Actions = [deal, new PassAction(Second).Describe()] },
            unkept with
            {
                Id = new GameId("kept"),
                Actions = [ScenarioStart.Kept(deal, new TinyRules(6, isDealt: true))],
            },
            unkept with { Id = new GameId("plain"), Actions = [] },
        ];
        foreach (GameRecord game in games)
        {
            await store.Add(game, this._cancellation);
        }

        // Act
        int kept = await service.KeepDeals(this._cancellation);

        // Assert - the one kept, as it was dealt, and none left to keep but those that cannot be
        Assert.Equal(
            (1, true, "broken,retired"),
            (
                kept,
                ScenarioStart.IsKept((await store.Find(new GameId("unkept"), this._cancellation))!.Actions),
                string.Join(
                    ",",
                    (await store.UnkeptDeals(this._cancellation))
                        .Select(game => game.Id.Value)
                        .Order(StringComparer.Ordinal)
                )
            )
        );
    }

    [Fact]
    public async Task Submit_WhenTheDraftEnds_KeepsTheArmiesAsDraftedSoTheGameReplaysWhateverItsPicks()
    {
        // Arrange - the first seat drafts for both; its fill places a King and ends the draft
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store, isDealt: true, filled: KingFilled);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { Drafting = new DraftSettings(Drafter: First) },
            this._cancellation
        );
        string token = await service.Claim(id, First, this._cancellation);

        // Act
        _ = await service.Submit(id, token, new FillArmyAction(First).Describe(), this._cancellation);

        // Assert - kept, and replayed from what it kept: a pick the rules would now refuse is not replayed; a game
        // played again with its armies keeps them, with the pick that drafted them
        GameRecord kept = (await store.Find(id, this._cancellation))!;
        GameRecord refused = kept with { Actions = kept.Actions.SetItem(1, new PassAction(Second).Describe()) };
        GameSnapshot replayed = GameSnapshot.Of(refused, new TinyRules(2, isDealt: true));
        GameId again = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { ArmiesOf = id },
            this._cancellation
        );
        GameRecord replaying = (await store.Find(again, this._cancellation))!;
        Assert.Equal(
            (true, 1, "king", (ArmyDraft?)null, 1, 2),
            (
                ScenarioStart.IsDraftKept(kept.Actions),
                ScenarioStart.KeptDraftActionsOf(kept.Actions),
                replayed.State.Position.PieceAt(new CellId(0))?.Kind.Value,
                replayed.State.Draft,
                ScenarioStart.KeptDraftActionsOf(replaying.Actions),
                replaying.Actions.Count
            )
        );
    }

    [Fact]
    public async Task KeepDrafts_WhenGamesWereDraftedBeforeDraftsWereKept_KeepsThoseWhoseDraftIsOverAndStillReplays()
    {
        // Arrange - drafted before drafts were kept: one whose draft is over; one whose draft goes on; one whose pick
        // its rules no longer allow; and one not drafted at all
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store, isDealt: true, filled: KingFilled);
        ActionDescriptor drafted = ScenarioStart.Dealt(new LoadedDice(4), drafting: new DraftSettings(Drafter: First));
        GameRecord over = new(
            new GameId("over"),
            TinyRules.RulesetId,
            [new OpenSeat(), new OpenSeat()],
            [drafted, new FillArmyAction(First).Describe()],
            0
        );
        GameRecord[] games =
        [
            over,
            over with { Id = new GameId("going"), Actions = [drafted] },
            over with { Id = new GameId("broken"), Actions = [drafted, new PassAction(Second).Describe()] },
            over with { Id = new GameId("retired"), RulesetId = "retired" },
            over with { Id = new GameId("dealt"), Actions = [ScenarioStart.Dealt(new LoadedDice(4))] },
        ];
        foreach (GameRecord game in games)
        {
            await store.Add(game, this._cancellation);
        }

        // Act
        int kept = await service.KeepDrafts(this._cancellation);

        // Assert
        Assert.Equal(
            (1, "broken,going,retired"),
            (
                kept,
                string.Join(
                    ",",
                    (await store.UnkeptDrafts(this._cancellation))
                        .Select(game => game.Id.Value)
                        .Order(StringComparer.Ordinal)
                )
            )
        );
    }

    /// <summary>A fill that places a King for the first seat and ends the draft.</summary>
    private static GameState KingFilled(GameState state) =>
        state with
        {
            Draft = null,
            Position = Position.Empty.Place(new CellId(0), new Piece(new PieceId(0), new PieceKindId("king"), First)),
        };

    [Fact]
    public async Task Create_WhenTheArmiesAreAskedForAlike_DealsThemAlike()
    {
        // Arrange - the tiny rules score 1 to the second seat for a game dealt alike
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing(AreAlike: true),
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (true, 1),
            (ScenarioStart.AreAlike(snapshot.Record.Actions), snapshot.State.Scores[Second])
        );
    }

    [Theory]
    [InlineData(false, null, null, "9|9")]
    [InlineData(true, null, null, "9|9")]
    [InlineData(false, 7, null, "7|7")]
    [InlineData(false, null, 3, "9|9")]
    public async Task Create_WhenTheArmiesAreDealt_KeepsBackWhatTheSurplusChosenSaysForEachSeat(
        bool areAlike,
        int? most,
        int? width,
        string expected
    )
    {
        // Arrange - the user's issue 675: diverse by default, the ruleset's recommended starting points (9) kept back,
        // whatever the board's size or its budget; the tiny rules keep what each seat keeps back as what it has unspent
        GameService service = this.Service(
            GameServiceSettings.Default,
            isDealt: true,
            sizable: new BoardSize(4, 4, 1, 1),
            recommended: 100,
            startingPoints: 9
        );
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing(areAlike)
            {
                Surplus = new Surplus(SurplusUse.Diverse, most),
                Board = width is { } across ? new BoardSize(across, 4, 1, 1) : null,
            },
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            expected,
            string.Join('|', snapshot.State.Unspent.OrderBy(each => each.Key.Value).Select(each => each.Value))
        );
    }

    [Fact]
    public async Task Create_WhenTheRulesHaveNoBudget_KeepsNothingBack()
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            Dealing.Anew,
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Null(ScenarioStart.ReservesOf(snapshot.Record.Actions));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public async Task Create_WhenPromotionAtTheSideIsAsked_DealsItSoIfTheRulesLetTheCreator(
        bool mayPromoteAtSide,
        bool isAsked,
        bool expected
    )
    {
        // Arrange
        GameService service = this.Service(
            GameServiceSettings.Default,
            isDealt: true,
            mayPromoteAtSide: mayPromoteAtSide
        );
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { PromotesAtSide = isAsked },
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (expected, expected),
            (ScenarioStart.PromotesAtSide(snapshot.Record.Actions), snapshot.State.PromotesAtSide)
        );
    }

    [Theory]
    [InlineData(0b11, 0b10, 0b11)]
    [InlineData(0b11, 0b00, 0b01)]
    [InlineData(0b01, 0b00, 0b01)]
    public async Task Create_WhenSomeOfTheTerrainIsChosen_DealsThatOfItTheRulesLetTheCreatorChoose(
        int mask,
        int value,
        int expected
    )
    {
        // Arrange - the tiny rules deal terrain 1, and let the creator choose its second bit only
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { Terrain = new TerrainChoice(mask, value) },
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (expected, mask == 0b01 ? null : new TerrainChoice(0b10, value)),
            (snapshot.State.Terrain, ScenarioStart.TerrainOf(snapshot.Record.Actions))
        );
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task Create_WhenDiceAreAskedOff_PlaysWithoutThemIfTheRulesRollThem(
        bool isDealt,
        bool hasDice,
        bool isAsked
    )
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, isDealt: isDealt, hasDice: hasDice);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { AreDiceOff = isAsked },
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        bool expected = hasDice && isAsked;
        Assert.Equal(
            (expected, expected, isDealt || expected),
            (
                ScenarioStart.AreDiceOff(snapshot.Record.Actions),
                snapshot.State.AreDiceOff,
                !snapshot.Record.Actions.IsEmpty && ScenarioStart.IsStart(snapshot.Record.Actions[0])
            )
        );
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public async Task Create_WhenWithoutDice_RecordsTheOpenerChosenOrElseOneDrawnAtRandom(int? asked, int expected)
    {
        // Arrange - the dice loaded to 4, so seat 1 of 2 drawn (the user's request of 2026-11-19)
        GameService service = this.Service(GameServiceSettings.Default, hasDice: true);

        // Act
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { AreDiceOff = true, Opener = asked },
            this._cancellation
        );

        // Assert
        GameSnapshot snapshot = await service.Get(id, this._cancellation);
        Assert.Equal(
            (expected, new SeatId(expected)),
            (ScenarioStart.OpenerOf(snapshot.Record.Actions), snapshot.State.Opener)
        );
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public async Task Create_WhenTheOpenerIsNoSeatOfTheGame_Refuses(int opener)
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, hasDice: true);

        // Act
        Task<GameId> creating = service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { AreDiceOff = true, Opener = opener },
            this._cancellation
        );

        // Assert
        _ = await Assert.ThrowsAsync<InvalidGameSetupException>(() => creating);
    }

    [Theory]
    [InlineData(true, 3, 5, 5)]
    [InlineData(false, 3, 5, 5)]
    [InlineData(false, null, 5, null)]
    [InlineData(false, 3, null, null)]
    public async Task Create_WhenIdleRoundsAreSet_EndsAfterThemIfTheRulesLetTheCreator(
        bool isDealt,
        int? offered,
        int? asked,
        int? expected
    )
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, isDealt: isDealt, idleRounds: offered);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { IdleRounds = asked },
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (expected, expected),
            (ScenarioStart.IdleRoundsOf(snapshot.Record.Actions), snapshot.State.IdleRounds)
        );
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Create_WhenATeamWithoutLeadersIsToLose_KeepsItInTheGamesFirstActionAndItsState(
        bool isDealt,
        bool isAsked
    )
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, isDealt: isDealt);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { IsLostWithoutLeaders = isAsked },
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (isAsked, isAsked),
            (ScenarioStart.IsLostWithoutLeaders(snapshot.Record.Actions), snapshot.State.IsLostWithoutLeaders)
        );
    }

    [Theory]
    [InlineData(true, 2, 3, 3)]
    [InlineData(false, 2, 1, 1)]
    [InlineData(true, null, 3, null)]
    [InlineData(true, 2, null, null)]
    public async Task Create_WhenStartRowsAreSet_KeepsThemIfTheArmiesHaveStartRows(
        bool isDealt,
        int? offered,
        int? asked,
        int? expected
    )
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, isDealt: isDealt, startRows: offered);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { StartRows = asked },
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (expected, expected),
            (ScenarioStart.StartRowsOf(snapshot.Record.Actions), snapshot.State.StartRows)
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public async Task Create_WhenStartRowsAreOutOfBounds_RefusesThem(int rows)
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, startRows: 2);

        // Act
        InvalidGameSetupException refused = await Assert.ThrowsAsync<InvalidGameSetupException>(() =>
            service.Create(
                TinyRules.RulesetId,
                [SeatPlan.Open, SeatPlan.Open],
                null,
                new Dealing { StartRows = rows },
                this._cancellation
            )
        );

        // Assert
        Assert.Contains("start rows", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Create_WhenFewerThanOneIdleRoundIsSet_RefusesIt()
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, idleRounds: 3);

        // Act
        InvalidGameSetupException refused = await Assert.ThrowsAsync<InvalidGameSetupException>(() =>
            service.Create(
                TinyRules.RulesetId,
                [SeatPlan.Open, SeatPlan.Open],
                null,
                new Dealing { IdleRounds = 0 },
                this._cancellation
            )
        );

        // Assert
        Assert.Contains("idle round", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Create_WhenTheSameArmiesArePlayedAgain_HasDiceAsAskedNowWhateverTheGameBefore(bool isAsked)
    {
        // Arrange - the game before had its dice off as asked now not
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true, hasDice: true);
        GameId before = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { AreDiceOff = !isAsked },
            this._cancellation
        );
        GameId again = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing(ArmiesOf: before) { AreDiceOff = isAsked },
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(again, this._cancellation);

        // Assert
        Assert.Equal(isAsked, snapshot.State.AreDiceOff);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Create_WhenTheArmiesAreAskedToBeDrafted_DraftsThemIfTheRulesLetPlayers(
        bool isDraftable,
        bool isDrafted
    )
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true, isDraftable: isDraftable);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { Drafting = DraftSettings.Default },
            this._cancellation
        );

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (isDrafted, isDrafted),
            (ScenarioStart.IsDrafted(snapshot.Record.Actions), snapshot.State.Draft is not null)
        );
    }

    [Fact]
    public async Task Create_WhenTheArmiesOfAnotherGameAreAskedFor_DealsAsItWasDealt()
    {
        // Arrange - a game dealt alike, played again with its armies though not asked for alike
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        ImmutableList<SeatPlan> seats = [SeatPlan.Open, SeatPlan.Open];
        GameId first =
            await service.Create(TinyRules.RulesetId, seats, null, new Dealing(AreAlike: true), this._cancellation);
        GameId again =
            await service.Create(TinyRules.RulesetId, seats, null, new Dealing(ArmiesOf: first), this._cancellation);

        // Act
        GameSnapshot snapshot = await service.Get(again, this._cancellation);

        // Assert
        GameSnapshot original = await service.Get(first, this._cancellation);
        Assert.Equal(original.Record.Actions[0], snapshot.Record.Actions[0]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Create_WhenTheArmiesOfADraftedGameAreAskedFor_DraftsThemAgainAsFarAsItDid(bool isOver)
    {
        // Arrange - a game drafted, its draft over once the first seat had its army filled, then played on; or left
        // before it was over
        InMemoryGameStore store = new();
        GameService service = this.Service(
            GameServiceSettings.Default,
            store,
            isDealt: true,
            filled: state => state with { Draft = null }
        );
        ImmutableList<SeatPlan> seats = [SeatPlan.Open, SeatPlan.Open];
        GameId first = await service.Create(
            TinyRules.RulesetId,
            seats,
            null,
            new Dealing { Drafting = DraftSettings.Default },
            this._cancellation
        );
        GameRecord kept = (await store.Find(first, this._cancellation))!;
        ActionDescriptor fill = new FillArmyAction(First).Describe();
        await store.Remove([first], this._cancellation);
        ImmutableList<ActionDescriptor> played = isOver ? [fill, new PassAction(First).Describe()] : [];
        await store.Add(kept with { Actions = [kept.Actions[0], .. played] }, this._cancellation);

        // Act
        GameId again =
            await service.Create(TinyRules.RulesetId, seats, null, new Dealing(ArmiesOf: first), this._cancellation);

        // Assert
        GameSnapshot snapshot = await service.Get(again, this._cancellation);
        Assert.Equal(
            (isOver ? "deal,fill-army" : "deal", isOver),
            (string.Join(",", snapshot.Record.Actions.Select(action => action.Kind)), snapshot.State.Draft is null)
        );
    }

    [Fact]
    public void SizedRuleset_WhenTheBoardMayBeSetSo_IsTheRulesetAtThatSizeWithWhatItRecommendsThere()
    {
        // Arrange - 10 points recommended, at most 60, on a board 4 cells a side; as many times more as it is wide
        GameService service = this.Service(
            GameServiceSettings.Default,
            isDealt: true,
            sizable: new BoardSize(4, 4, 1, 1),
            recommended: 10,
            budgetLimit: 60,
            startingPoints: 3
        );

        // Act
        IRulesApplying sized = service.SizedRuleset(TinyRules.RulesetId, new BoardSize(5, 4, 1, 1));

        // Assert
        Assert.Equal(
            ("Tiny 5 × 4", (int?)50, (int?)300, (int?)3),
            (sized.Name, sized.DraftBudget, sized.DraftBudgetLimit, sized.RecommendedStartingPoints)
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SizedRuleset_WhenTheBoardMayNotBeSetSo_RefusesIt(bool isSizable)
    {
        // Arrange - a board 1 cell across, never played; or a ruleset of one size only
        GameService service = this.Service(
            GameServiceSettings.Default,
            isDealt: true,
            sizable: isSizable ? new BoardSize(4, 4, 1, 1) : null
        );

        // Act
        void Sizing() => _ = service.SizedRuleset(TinyRules.RulesetId, new BoardSize(isSizable ? 1 : 5, 4, 1, 1));

        // Assert
        _ = Assert.Throws<InvalidGameSetupException>(Sizing);
    }

    [Fact]
    public void SizedRuleset_WhenThereIsNoSuchRuleset_RefusesIt()
    {
        // Arrange - nothing beyond the service

        // Act
        void Sizing() => _ = this._service.SizedRuleset("no-such-game", new BoardSize(4, 4, 1, 1));

        // Assert
        _ = Assert.Throws<UnknownRulesetException>(Sizing);
    }

    [Fact]
    public async Task Create_WhenTheBoardIsSet_PlaysTheGameOnItAndAgainWithTheSameArmies()
    {
        // Arrange - a game drafted on a board 3 cells a side
        GameService service =
            this.Service(GameServiceSettings.Default, isDealt: true, sizable: new BoardSize(4, 4, 1, 1));
        ImmutableList<SeatPlan> seats = [SeatPlan.Open, SeatPlan.Open];
        GameId first = await service.Create(
            TinyRules.RulesetId,
            seats,
            null,
            new Dealing { Drafting = DraftSettings.Default, Board = new BoardSize(3, 3, 1, 1) },
            this._cancellation
        );

        // Act
        GameId again =
            await service.Create(TinyRules.RulesetId, seats, null, new Dealing(ArmiesOf: first), this._cancellation);

        // Assert
        Assert.Equal(
            ("Tiny 3 × 3", "Tiny 3 × 3"),
            (
                (await service.Get(first, this._cancellation)).Rules.Name,
                (await service.Get(again, this._cancellation)).Rules.Name
            )
        );
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    public async Task Create_WhenTheBoardMayNotBeSetSo_ThrowsInvalidGameSetupException(bool isSizable, int side)
    {
        // Arrange - the tiny rules are played on boards of 2 cells a side or more, if at all
        GameService service = this.Service(
            GameServiceSettings.Default,
            isDealt: true,
            sizable: isSizable ? new BoardSize(4, 4, 1, 1) : null
        );
        Dealing dealing = new() { Board = new BoardSize(side, side + 1, 1, 1) };

        // Act
        Task<GameId> creating =
            service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], null, dealing, this._cancellation);

        // Assert
        InvalidGameSetupException exception = await Assert.ThrowsAsync<InvalidGameSetupException>(() => creating);
        Assert.Equal(
            $"Tiny is not played on a board of {side} × {side + 1} with kingdoms of 1 × 1.",
            exception.Message
        );
    }

    [Fact]
    public async Task Create_WhenOneSeatDraftsForAll_HoldsTheOthersBackUntilItIsDone()
    {
        // Arrange - the first seat drafts for both; its draft is over once it has its army filled
        InMemoryGameStore store = new();
        GameService service = this.Service(
            GameServiceSettings.Default,
            store,
            isDealt: true,
            filled: state => state with { Draft = null }
        );
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open with { IsForPlayers = true }],
            null,
            new Dealing { Drafting = new DraftSettings(Drafter: First) },
            this._cancellation
        );
        string token = await service.Claim(id, First, this._cancellation);
        GameRecord drafting = (await store.Find(id, this._cancellation))!;
        Task<string> claiming = service.Claim(id, Second, this._cancellation);

        // Act
        GameSnapshot done = await service.Submit(id, token, new FillArmyAction(First).Describe(), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<SeatUnavailableException>(() => claiming);
        Assert.Equal(
            (new HeldSeat { IsForPlayers = true }, false, new OpenSeat { IsForPlayers = true }, true),
            (drafting.Controllers[1], drafting.IsWaiting, done.Record.Controllers[1], done.Record.IsWaiting)
        );
    }

    [Theory]
    [InlineData(0, null, "A draft's budget is at least 1.")]
    [InlineData(null, -1, "The game has no seat -1 to draft.")]
    [InlineData(5, 2, "The game has no seat 2 to draft.")]
    public async Task Create_WhenTheDraftIsSetAmiss_ThrowsInvalidGameSetupException(
        int? budget,
        int? drafter,
        string expected
    )
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        Dealing dealing = new() { Drafting = new DraftSettings(budget, drafter is { } seat ? new SeatId(seat) : null) };

        // Act
        Task<GameId> creating =
            service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], null, dealing, this._cancellation);

        // Assert
        InvalidGameSetupException exception = await Assert.ThrowsAsync<InvalidGameSetupException>(() => creating);
        Assert.Equal(expected, exception.Message);
    }

    [Fact]
    public async Task Create_WhenTheArmiesDealtAreGivenABudget_DealsThemIt()
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        Dealing dealing = new() { Budget = 30 };

        // Act
        ImmutableList<SeatPlan> seats = [SeatPlan.Open, SeatPlan.Open];
        GameId id = await service.Create(TinyRules.RulesetId, seats, null, dealing, this._cancellation);

        // Assert
        GameSnapshot snapshot = await service.Get(id, this._cancellation);
        Assert.Equal(30, ScenarioStart.ArmyBudgetOf(snapshot.Record.Actions));
    }

    [Theory]
    [InlineData(99_999, null, 50)]
    [InlineData(40, null, 40)]
    [InlineData(99_999, 4, 200)]
    public async Task Create_WhenTheArmiesDealtAreGivenMoreThanTheMost_HoldsTheirBudgetToIt(
        int budget,
        int? across,
        int expected
    )
    {
        // Arrange - the most an army may have, 50; on a board 4 cells across, 200 (the user's report of 2026-11-30:
        // a budget of 99999 was taken)
        GameService service = this.Service(
            GameServiceSettings.Default,
            isDealt: true,
            sizable: new BoardSize(3, 3, 1, 1),
            budgetLimit: 50
        );
        Dealing dealing = new()
        {
            Budget = budget,
            Board = across is { } width ? new BoardSize(width, 3, 1, 1) : null,
        };

        // Act
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            dealing,
            this._cancellation
        );

        // Assert
        GameSnapshot snapshot = await service.Get(id, this._cancellation);
        Assert.Equal(expected, ScenarioStart.ArmyBudgetOf(snapshot.Record.Actions));
    }

    [Fact]
    public async Task Create_WhenTheArmiesDealtAreGivenNothingToSpend_ThrowsInvalidGameSetupException()
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        Dealing dealing = new() { Budget = 0 };

        // Act
        Task<GameId> creating =
            service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], null, dealing, this._cancellation);

        // Assert
        InvalidGameSetupException exception = await Assert.ThrowsAsync<InvalidGameSetupException>(() => creating);
        Assert.Equal("An army's budget is at least 1.", exception.Message);
    }

    [Fact]
    public async Task Create_WhenTheArmiesOfAGameNotDealtOrUnknownAreAskedFor_DealsAnew()
    {
        // Arrange - a rolling game, not dealt, and a game that never was
        GameService service = this.Service(GameServiceSettings.Default, isDealt: true);
        ImmutableList<SeatPlan> seats = [SeatPlan.Open, SeatPlan.Open];
        GameId rolling = await service.Create(RollingRules.RulesetId, seats, this._cancellation);

        // Act
        ImmutableList<GameId> anew =
        [
            await service.Create(TinyRules.RulesetId, seats, null, new Dealing(ArmiesOf: rolling), this._cancellation),
            await service.Create(
                TinyRules.RulesetId,
                seats,
                null,
                new Dealing(ArmiesOf: GameId.New()),
                this._cancellation
            ),
        ];

        // Assert
        foreach (GameId id in anew)
        {
            GameSnapshot snapshot = await service.Get(id, this._cancellation);
            Assert.Equal((ScenarioStart.DealKind, 0), (snapshot.Record.Actions[0].Kind, snapshot.State.Scores[Second]));
        }
    }

    [Fact]
    public async Task Create_WhenTheScenarioIsForAnotherRuleset_ThrowsInvalidScenarioException()
    {
        // Arrange - nothing beyond the service

        // Act
        Task<GameId> creating =
            this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], Rolling, this._cancellation);

        // Assert
        InvalidScenarioException exception = await Assert.ThrowsAsync<InvalidScenarioException>(() => creating);
        Assert.Equal("The 'rolling' scenario is for the 'rolling' ruleset, not 'tiny'.", exception.Message);
    }

    [Fact]
    public async Task Create_WhenNotEverySeatHasAPlan_ThrowsInvalidGameSetupException()
    {
        // Arrange - nothing beyond the service

        // Act
        Task<GameId> creating = this._service.Create(TinyRules.RulesetId, [SeatPlan.Open], this._cancellation);

        // Assert
        InvalidGameSetupException exception = await Assert.ThrowsAsync<InvalidGameSetupException>(() => creating);
        Assert.Equal("The game has 2 seats, not 1.", exception.Message);
    }

    [Fact]
    public async Task Create_WhenASeatIsOpen_WaitsForItWithNothingPlayed()
    {
        // Arrange - the bot would play first
        GameId id = await this._service.Create(TinyRules.RulesetId, [Bot, SeatPlan.Open], this._cancellation);

        // Act
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (true, 0, 0, null),
            (snapshot.Record.IsWaiting, snapshot.Record.Actions.Count, snapshot.LegalActions.Count, snapshot.Away)
        );
    }

    [Fact]
    public async Task Claim_WhenTheLastOpenSeatIsTaken_BeginsTheGameLettingTheBotsPlayUntilAPersonMustDecide()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [Bot, SeatPlan.Open], this._cancellation);

        // Act
        _ = await this._service.Claim(id, Second, this._cancellation);

        // Assert
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);
        Assert.Equal(
            (false, 1, Second),
            (snapshot.Record.IsWaiting, snapshot.Record.Actions.Count, snapshot.State.DecidingSeat)
        );
    }

    [Fact]
    public async Task Claim_WhenAPlayerSignedInClaims_RemembersThemAtTheSeat()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        PlayerId player = new("ada");

        // Act
        _ = await this._service.Claim(id, First, player, "Impostor", this._cancellation);

        // Assert
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);
        HumanSeat seat = (HumanSeat)snapshot.Record.Controllers[0];
        Assert.Equal<(PlayerId?, string?, bool)>((player, null, false), (seat.Claimant, seat.Nickname, seat.IsAi));
    }

    [Fact]
    public async Task Claim_WhenAGuestClaimsASeatForPlayers_ThrowsSeatForPlayersException()
    {
        // Arrange
        SeatPlan forPlayers = SeatPlan.Open with { IsForPlayers = true };
        GameId id = await this._service.Create(TinyRules.RulesetId, [forPlayers, Bot], this._cancellation);

        // Act
        Task<string> claiming = this._service.Claim(id, First, null, "Guest", this._cancellation);

        // Assert
        SeatForPlayersException refused = await Assert.ThrowsAsync<SeatForPlayersException>(() => claiming);
        Assert.Equal(GameRequestFailure.Forbidden, refused.Failure);
    }

    [Fact]
    public async Task Claim_WhenAPlayerSignedInClaimsASeatForPlayers_SeatsThemAtASeatStillForPlayers()
    {
        // Arrange
        SeatPlan forPlayers = SeatPlan.Open with { IsForPlayers = true };
        GameId id = await this._service.Create(TinyRules.RulesetId, [forPlayers, Bot], this._cancellation);
        PlayerId player = new("ada");

        // Act
        _ = await this._service.Claim(id, First, player, null, this._cancellation);

        // Assert
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);
        HumanSeat seat = (HumanSeat)snapshot.Record.Controllers[0];
        Assert.Equal<(PlayerId?, bool)>((player, true), (seat.Claimant, seat.IsForPlayers));
    }

    [Fact]
    public async Task Claim_WhenAnAiClaims_MarksTheSeatAsAnAis()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);

        // Act
        _ = await this._service.Claim(id, First, null, "Hal", true, this._cancellation);

        // Assert
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);
        HumanSeat seat = (HumanSeat)snapshot.Record.Controllers[0];
        Assert.Equal(("Hal", true), (seat.Nickname, seat.IsAi));
    }

    [Theory]
    [InlineData("ada", "Impostor", false, "ada", null)]
    [InlineData(null, "  Hal  ", false, null, "Hal")]
    [InlineData("ada", " Sage ", true, "ada", "Sage")]
    [InlineData(null, "Hal", true, null, "Hal")]
    public async Task Identify_WhenTheSeatsHolderSaysWhoTheyAreNow_KnowsThemSoAndKeepsTheRest(
        string? player,
        string? nickname,
        bool isAi,
        string? claimant,
        string? kept
    )
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        string token = await this._service.Claim(id, First, null, null, isAi, this._cancellation);
        PlayerId? who = player is null ? null : new PlayerId(player);

        // Act
        await this._service.Identify(id, First, token, who, nickname, this._cancellation);

        // Assert
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);
        HumanSeat seat = (HumanSeat)snapshot.Record.Controllers[0];
        Assert.Equal(
            (claimant, kept, isAi, true),
            (seat.Claimant?.Value, seat.Nickname, seat.IsAi, seat.IsHeldBy(token))
        );
    }

    [Fact]
    public async Task Claim_WhenOnePlayersAisClaimSeveralSeats_SeatsEachByItsOwnNickname()
    {
        // Arrange
        GameId id = await this._service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            this._cancellation
        );
        PlayerId player = new("ada");

        // Act
        string sage = await this._service.Claim(id, First, player, "Sage", true, this._cancellation);
        string hal = await this._service.Claim(id, new SeatId(1), player, "Hal", true, this._cancellation);

        // Assert
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);
        HumanSeat first = (HumanSeat)snapshot.Record.Controllers[0];
        HumanSeat second = (HumanSeat)snapshot.Record.Controllers[1];
        Assert.Equal(
            ("ada Sage", true, "ada Hal", true),
            (
                $"{first.Claimant?.Value} {first.Nickname}",
                first.IsHeldBy(sage),
                $"{second.Claimant?.Value} {second.Nickname}",
                second.IsHeldBy(hal)
            )
        );
    }

    [Fact]
    public async Task Get_WhenAGameWaitsForItsSeats_SaysTheFirstToArriveMayFillThemAfterTheWait()
    {
        // Arrange
        GameId id = await this.CreateOpen();
        _ = await this._service.Claim(id, Second, this._cancellation);
        _ = await this._service.Get(id, this._cancellation);
        this._time.Pass(FiveSeconds);

        // Act
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);

        // Assert
        TimeSpan wait = GameServiceSettings.DefaultFillWait;
        Assert.Equal(new Vacancy(Second, wait - FiveSeconds, (wait * 2) - FiveSeconds), snapshot.Vacancy);
    }

    [Fact]
    public async Task Get_WhenNoOneHasTakenASeat_NamesNoOneToFillThemFirst()
    {
        // Arrange
        GameId id = await this.CreateOpen();

        // Act
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);

        // Assert
        Assert.Null(snapshot.Vacancy?.FirstArrival);
    }

    [Fact]
    public async Task FillOpenSeats_WhenTheFirstToArriveHasWaited_SeatsABotAndTheGameBegins()
    {
        // Arrange
        GameId id = await this.CreateOpen();
        string token = await this._service.Claim(id, First, this._cancellation);
        _ = await this._service.Get(id, this._cancellation);
        this._time.Pass(GameServiceSettings.DefaultFillWait);

        // Act
        GameSnapshot filled = await this._service.FillOpenSeats(id, token, this._cancellation);

        // Assert
        Assert.Equal<(SeatController, bool, Vacancy?, bool)>(
            (new BotSeat(FirstChoiceBot.BotId), false, null, false),
            (filled.Record.Controllers[1], filled.Record.IsWaiting, filled.Vacancy, filled.Record.HasChangedHands)
        );
    }

    [Fact]
    public async Task FillOpenSeats_WhenNoBotIsLeftToSeat_LeavesTheSeatOpen()
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, bots: []);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string token = await service.Claim(id, First, this._cancellation);
        _ = await service.Get(id, this._cancellation);
        this._time.Pass(GameServiceSettings.DefaultFillWait);

        // Act
        GameSnapshot filled = await service.FillOpenSeats(id, token, this._cancellation);

        // Assert
        Assert.True(filled.Record.Controllers[1].IsOpen);
    }

    [Fact]
    public async Task FillOpenSeats_WhenTooSoon_Refuses()
    {
        // Arrange
        GameId id = await this.CreateOpen();
        string token = await this._service.Claim(id, First, this._cancellation);

        // Act
        Task<GameSnapshot> filling = this._service.FillOpenSeats(id, token, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<TooSoonToFillException>(() => filling);
    }

    [Fact]
    public async Task FillOpenSeats_WhenTheTokenHoldsNoSeat_Refuses()
    {
        // Arrange
        GameId id = await this.CreateOpen();

        // Act
        Task<GameSnapshot> filling = this._service.FillOpenSeats(id, "no-ones", this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotAPlayerException>(() => filling);
    }

    [Fact]
    public async Task FillOpenSeats_WhenNoSeatIsOpen_LeavesTheGameAsItIs()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        string token = await this._service.Claim(id, First, this._cancellation);
        GameSnapshot before = await this._service.Get(id, this._cancellation);

        // Act
        GameSnapshot after = await this._service.FillOpenSeats(id, token, this._cancellation);

        // Assert
        Assert.Equal(before.Record.Version, after.Record.Version);
    }

    [Fact]
    public async Task TakeBack_WhenThePlayerClaimedTheSeat_HandsThemATokenForItAndTheOldOneNoMore()
    {
        // Arrange
        PlayerId ada = new("ada");
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        string old = await this._service.Claim(id, First, ada, null, this._cancellation);

        // Act
        string token = await this._service.TakeBack(id, First, ada, this._cancellation);

        // Assert
        HumanSeat seat = (HumanSeat)(await this._service.Get(id, this._cancellation)).Record.Controllers[0];
        Assert.Equal((true, false, ada), (seat.IsHeldBy(token), seat.IsHeldBy(old), seat.Claimant));
    }

    [Fact]
    public async Task Get_WhenItsRulesNoLongerReplayTheGame_ThrowsGameUnreplayableException()
    {
        // Arrange - a game whose first action, the second seat passing, is not one its rules allow
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        GameRecord kept = (await store.Find(id, this._cancellation))!;
        await store.Remove([id], this._cancellation);
        await store.Add(kept with { Actions = [new PassAction(Second).Describe()], Saved = null }, this._cancellation);

        // Act
        Task<GameSnapshot> getting = service.Get(id, this._cancellation);

        // Assert
        GameUnreplayableException refused = await Assert.ThrowsAsync<GameUnreplayableException>(() => getting);
        Assert.Equal(GameRequestFailure.Gone, refused.Failure);
    }

    [Fact]
    public async Task Awaiting_WhenGamesWaitForThePlayerOrAnother_ListsThoseWaitingForThemEarliestChangedFirst()
    {
        // Arrange - Ada plays first at both games, Bob after Ada; the game created last is the one changed earliest
        PlayerId ada = new("ada");
        PlayerId bob = new("bob");
        GameId later = await this.CreateOpen();
        this._time.Pass(FiveSeconds);
        GameId earlier = await this.CreateOpen();
        foreach (GameId id in new[] { earlier, later })
        {
            _ = await this._service.Claim(id, First, ada, null, this._cancellation);
            _ = await this._service.Claim(id, Second, bob, null, this._cancellation);
            this._time.Pass(FiveSeconds);
        }

        // Act
        ImmutableList<AwaitedGame> awaited = await this._service.Awaiting(ada, this._cancellation);

        // Assert
        Assert.Equal(
            ($"{earlier},{later}", $"{First},{First}", 0),
            (
                string.Join(",", awaited.Select(game => game.Record.Id)),
                string.Join(",", awaited.Select(game => game.Seat)),
                (await this._service.Awaiting(bob, this._cancellation)).Count
            )
        );
    }

    [Fact]
    public async Task Awaiting_WhenAGameWaitsForThePlayer_ListsItAsSavedWithoutReplayingIt()
    {
        // Arrange - report 989d89de: a game saved as waiting for Ada whose actions no longer replay; listed, it was
        // read as saved, not replayed (the user: "The server should not have to play/replay games just to list them")
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        await store.Add(
            Waiting("unreplayable", "ada", this._time.Now) with { Actions = [new PassAction(Second).Describe()] },
            this._cancellation
        );
        // and one saved before who decides was kept, not yet summarized: replayed, the once
        await store.Add(
            Waiting("unsummarized", "ada", this._time.Now + FiveSeconds) with { IsOver = null, Deciding = null },
            this._cancellation
        );

        // Act
        ImmutableList<AwaitedGame> awaited = await service.Awaiting(new PlayerId("ada"), this._cancellation);

        // Assert
        Assert.Equal("unreplayable,unsummarized", string.Join(",", awaited.Select(game => game.Record.Id.Value)));
    }

    [Fact]
    public async Task Claim_WhenTheGamesRulesNoLongerReplayIt_RefusesAsReadingItDoes()
    {
        // Arrange - an open seat at a game whose actions its rules no longer replay
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        await store.Add(
            Waiting("unreplayable", "ada", this._time.Now) with { Actions = [new PassAction(Second).Describe()] },
            this._cancellation
        );

        // Act
        Task Claimed() => service.Claim(new GameId("unreplayable"), Second, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<GameUnreplayableException>(Claimed);
    }

    [Fact]
    public async Task Get_WhenTheGameWasSavedAsItStood_ReadsItSoWithoutReplayingItsActions()
    {
        // Arrange - the user: "Never assume that reconstructing game state from historical moves is an acceptable
        // way to access game information"; its actions made ones its rules refuse, its state saved as it stood
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        GameRecord kept = (await store.Find(id, this._cancellation))!;
        await store.Remove([id], this._cancellation);
        await store.Add(kept with { Actions = [new PassAction(Second).Describe()] }, this._cancellation);

        // Act
        GameSnapshot read = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal((First, kept.Version), (read.State.DecidingSeat, read.Record.Version));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(null, false)]
    public async Task Identify_WhenTheGameWasSavedAtItsVersionOrBeforeOrNever_CarriesWhatWasSavedOnlyIfAtItsVersion(
        bool? isStale,
        bool isCarried
    )
    {
        // Arrange - a seat taken, then the game kept as saved at its version, at the one before, or not at all
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string token = await service.Claim(id, First, this._cancellation);
        GameRecord kept = (await store.Find(id, this._cancellation))!;
        await store.Remove([id], this._cancellation);
        await store.Add(
            kept with
            {
                Saved = isStale is { } stale ? kept.Saved! with { Version = kept.Version - (stale ? 1 : 0) } : null,
            },
            this._cancellation
        );

        // Act
        await service.Identify(id, First, token, null, "ada", this._cancellation);

        // Assert - a saved game is good only at its record's version: one of another is never carried
        GameRecord found = (await store.Find(id, this._cancellation))!;
        Assert.Equal(isCarried ? kept.Version + 1 : null, found.Saved?.Version);
    }

    [Fact]
    public async Task Get_WhenTheGameWasSavedBeforeItsStateWasKept_ReplaysItOnceAndKeepsItsState()
    {
        // Arrange - a game saved before each was saved as it stood
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        GameRecord kept = (await store.Find(id, this._cancellation))!;
        await store.Remove([id], this._cancellation);
        await store.Add(kept with { Saved = null }, this._cancellation);

        // Act
        _ = await service.Get(id, this._cancellation);

        // Assert
        GameRecord found = (await store.Find(id, this._cancellation))!;
        Assert.Equal((kept.Version, kept.Version), (found.Version, found.Saved?.Version));
    }

    [Theory]
    [InlineData(true, TinyRules.RulesetId)]
    [InlineData(false, "retired")]
    public async Task Awaiting_WhenTheSeatIsTheirAisOrTheRulesetIsGone_ListsNothing(bool isAi, string ruleset)
    {
        // Arrange
        PlayerId ada = new("ada");
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        _ = await service.Claim(id, First, ada, null, isAi, this._cancellation);
        _ = await service.Claim(id, Second, this._cancellation);
        GameRecord kept = (await store.Find(id, this._cancellation))!;
        await store.Remove([id], this._cancellation);
        await store.Add(kept with { RulesetId = ruleset }, this._cancellation);

        // Act
        ImmutableList<AwaitedGame> awaited = await service.Awaiting(ada, this._cancellation);

        // Assert
        Assert.Empty(awaited);
    }

    [Theory]
    [InlineData("someone else's")]
    [InlineData("a guest's")]
    [InlineData("their AI's")]
    [InlineData("a bot's")]
    [InlineData("no seat")]
    public async Task TakeBack_WhenTheSeatIsNotOneThePlayerPlays_Refuses(string whose)
    {
        // Arrange
        PlayerId ada = new("ada");
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        _ = whose switch
        {
            "someone else's" => await this._service.Claim(id, First, new PlayerId("bob"), null, this._cancellation),
            "a guest's" => await this._service.Claim(id, First, this._cancellation),
            _ => await this._service.Claim(id, First, ada, null, true, this._cancellation),
        };
        SeatId seat = whose switch
        {
            "a bot's" => Second,
            "no seat" => new SeatId(7),
            _ => First,
        };

        // Act
        Task<string> taking = this._service.TakeBack(id, seat, ada, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourSeatException>(() => taking);
    }

    [Fact]
    public async Task TakeOver_WhenABotPlaysTheSeat_HandsItToThePlayerForGood()
    {
        // Arrange - the game set up for players only, so that the seat taken over is too
        PlayerId ada = new("ada");
        SeatPlan forPlayers = SeatPlan.Open with { IsForPlayers = true };
        SeatPlan bot = Bot with { IsForPlayers = true };
        GameId id = await this._service.Create(TinyRules.RulesetId, [forPlayers, bot], this._cancellation);
        _ = await this._service.Claim(id, First, new PlayerId("bob"), null, this._cancellation);

        // Act
        string token = await this._service.TakeOver(id, Second, ada, null, this._cancellation);

        // Assert
        GameRecord record = (await this._service.Get(id, this._cancellation)).Record;
        HumanSeat seat = (HumanSeat)record.Controllers[1];
        Assert.Equal<(bool, PlayerId?, bool, bool, int, bool)>(
            (true, ada, false, true, record.Version, true),
            (seat.IsHeldBy(token), seat.Claimant, seat.IsAi, seat.IsForPlayers, seat.Arrival, record.HasChangedHands)
        );
    }

    [Fact]
    public async Task TakeOver_WhenAGuestTakesABotsSeatOpenToAnyone_SeatsThemByTheirNickname()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);

        // Act
        string token = await this._service.TakeOver(id, Second, null, "Gus", this._cancellation);

        // Assert
        HumanSeat seat = (HumanSeat)(await this._service.Get(id, this._cancellation)).Record.Controllers[1];
        Assert.Equal<(bool, PlayerId?, string?)>(
            (true, null, "Gus"),
            (seat.IsHeldBy(token), seat.Claimant, seat.Nickname)
        );
    }

    [Fact]
    public async Task TakeOver_WhenAGuestAsksForASeatOnlyForPlayers_ThrowsSeatForPlayersException()
    {
        // Arrange
        SeatPlan bot = Bot with { IsForPlayers = true };
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, bot], this._cancellation);

        // Act
        Task<string> taking = this._service.TakeOver(id, Second, null, "Gus", this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<SeatForPlayersException>(() => taking);
    }

    [Fact]
    public async Task TakeOver_WhenTheGameStillWaitsForItsOpenSeats_ChangesNoHands()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);

        // Act
        _ = await this._service.TakeOver(id, Second, new PlayerId("ada"), null, this._cancellation);

        // Assert
        Assert.False((await this._service.Get(id, this._cancellation)).Record.HasChangedHands);
    }

    [Theory]
    [InlineData("bob", true, true)]
    [InlineData("ada", true, false)]
    [InlineData("bob", false, false)]
    public async Task Identify_WhenTheGameHasBegun_ChangesHandsOnlyForAnotherPlayer(
        string who,
        bool hasBegun,
        bool expected
    )
    {
        // Arrange - the game begins once its first seat is taken, if a bot plays the second
        SeatPlan second = hasBegun ? Bot : SeatPlan.Open;
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, second], this._cancellation);
        string token = await this._service.Claim(id, First, new PlayerId("ada"), null, this._cancellation);

        // Act
        await this._service.Identify(id, First, token, new PlayerId(who), null, this._cancellation);

        // Assert
        Assert.Equal(expected, (await this._service.Get(id, this._cancellation)).Record.HasChangedHands);
    }

    [Theory]
    [InlineData("a person's")]
    [InlineData("no seat")]
    [InlineData("seated already")]
    public async Task TakeOver_WhenNoBotPlaysTheSeatOrThePlayerSitsThere_Refuses(string why)
    {
        // Arrange
        PlayerId ada = new("ada");
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        _ = await this._service.Claim(id, First, why == "seated already" ? ada : null, null, this._cancellation);
        SeatId seat = why switch
        {
            "a person's" => First,
            "no seat" => new SeatId(7),
            _ => Second,
        };

        // Act
        Task<string> taking = this._service.TakeOver(id, seat, ada, null, this._cancellation);

        // Assert
        SeatNotTakenOverException refused = await Assert.ThrowsAsync<SeatNotTakenOverException>(() => taking);
        Assert.Equal(GameRequestFailure.Conflict, refused.Failure);
    }

    [Fact]
    public async Task TakeOver_WhenTheGameIsOver_Refuses()
    {
        // Arrange - a game the second seat ended, its seat then handed to a bot
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string token = await Sit(service, id, Second, this._cancellation);
        _ = await service.Submit(id, token, new ProposeEndAction(Second, false).Describe(), this._cancellation);
        GameRecord ended = (await store.Find(id, this._cancellation))!;
        await store.Remove([id], this._cancellation);
        await store.Add(
            ended with { Controllers = ended.Controllers.SetItem(1, new BotSeat(FirstChoiceBot.BotId)) },
            this._cancellation
        );

        // Act
        Task<string> taking = service.TakeOver(id, Second, new PlayerId("ada"), null, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<SeatNotTakenOverException>(() => taking);
    }

    [Fact]
    public async Task Identify_WhenTheTokenDoesNotHoldTheSeat_Refuses()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        _ = await this._service.Claim(id, First, this._cancellation);

        // Act
        Task identifying = this._service.Identify(id, Second, "not-a-seat", null, "Hal", this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourSeatException>(() => identifying);
    }

    [Fact]
    public async Task Identify_WhenTheTokenHoldsAnotherSeat_Refuses()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        _ = await this._service.Claim(id, First, this._cancellation);

        // Act
        Task identifying = this._service.Identify(id, First, "not-its-token", null, "Hal", this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourSeatException>(() => identifying);
    }

    [Theory]
    [InlineData("  Ada  ", "Ada")]
    [InlineData("A nickname far too long to keep", "A nickname far too l")]
    [InlineData("Ad\u0007a", "Ada")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public async Task Claim_WhenAGuestGivesANickname_KeepsItCleanedAndCut(string? given, string? kept)
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);

        // Act
        _ = await this._service.Claim(id, First, null, given, this._cancellation);

        // Assert
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);
        Assert.Equal(kept, ((HumanSeat)snapshot.Record.Controllers[0]).Nickname);
    }

    [Fact]
    public async Task Submit_WhileASeatIsStillOpen_ThrowsNotYourTurnException()
    {
        // Arrange
        GameId id = await this.CreateOpen();
        string token = await this._service.Claim(id, First, this._cancellation);

        // Act
        Task<GameSnapshot> submitting = this._service.Submit(id, token, Pass(First), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourTurnException>(() => submitting);
    }

    [Fact]
    public async Task Create_WhenEverySeatIsABot_PlaysTheWholeGame()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [Bot, Bot], this._cancellation);

        // Act
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);

        // Assert
        Assert.Equal((GameLength, null), (snapshot.Record.Actions.Count, snapshot.State.DecidingSeat));
    }

    [Fact]
    public async Task Finished_WhenGamesGoOnOrAreOfARulesetNoLongerOffered_ReplaysOnlyTheOfferedOnesOver()
    {
        // Arrange
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameRecord ended = await this.Ended(service, store, "over", 0);
        GameRecord kept = ended with { Id = new GameId("retired"), RulesetId = "retired" };
        await store.Add(kept, this._cancellation);
        GameId over = ended.Id;

        // Act
        ImmutableList<GameSnapshot> finished = await service.Finished(new GameQuery(), this._cancellation);

        // Assert
        Assert.Equal(
            [(over, TinyRules.RulesetId, true)],
            finished.Select(snapshot => (snapshot.Record.Id, snapshot.Rules.Id, snapshot.State.Outcome is not null))
        );
    }

    [Fact]
    public async Task Finished_WhenAGameNoLongerReplays_ListsOnlyTheOthers()
    {
        // Arrange - a game over whose actions its rules no longer allow, as after the rules change
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameRecord kept = await this.Ended(service, store, "over", 0);
        ActionDescriptor move = new MoveAction(First, new CellId(0), new CellId(1)).Describe();
        await store.Add(kept with { Id = new GameId("broken"), Actions = [move], Saved = null }, this._cancellation);
        GameId id = kept.Id;

        // Act
        ImmutableList<GameSnapshot> finished = await service.Finished(new GameQuery(), this._cancellation);

        // Assert
        Assert.Equal([id], finished.Select(snapshot => snapshot.Record.Id));
    }

    [Fact]
    public async Task Finished_WhenAskedForASecondPage_ReplaysOnlyTheGamesOnIt()
    {
        // Arrange
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameRecord older = await this.Ended(service, store, "older", 0);
        _ = await this.Ended(service, store, "newer", 5);

        // Act
        ImmutableList<GameSnapshot> finished = await service.Finished(
            new GameQuery(Page: 2, PageSize: 1),
            this._cancellation
        );

        // Assert
        Assert.Equal([older.Id], finished.Select(snapshot => snapshot.Record.Id));
    }

    /// <summary>
    /// A game the first seat ended, kept as <paramref name="id"/>, last changed <paramref name="seconds"/> after the
    /// first such: one game going on stays in the store beside it.
    /// </summary>
    private async Task<GameRecord> Ended(GameService service, InMemoryGameStore store, string id, int seconds)
    {
        GameId open = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        GameRecord kept = (await store.Find(open, this._cancellation))!;
        GameRecord ended = kept with
        {
            Id = new GameId(id),
            Actions = kept.Actions.Add(new ProposeEndAction(First, false).Describe()),
            IsOver = true,
            LastChanged = DateTimeOffset.UnixEpoch.AddSeconds(seconds),
            // its actions changed here, not played: kept as a game saved before each was saved as it stood
            Saved = null,
        };
        await store.Add(ended, this._cancellation);
        return ended;
    }

    [Fact]
    public async Task Page_WhenGamesChanged_ListsTheOfferedOnesLastChangedFirst()
    {
        // Arrange
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId older = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        this._time.Pass(FiveSeconds);
        GameId newer = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        this._time.Pass(FiveSeconds);
        _ = await Sit(service, older, First, this._cancellation);
        GameRecord kept = (await store.Find(newer, this._cancellation))!;
        await store.Add(kept with { Id = new GameId("retired"), RulesetId = "retired" }, this._cancellation);

        // Act
        GamePage page = await service.Page(new GameQuery(), this._cancellation);

        // Assert
        Assert.Equal([older, newer], page.Games.Select(game => game.Id));
    }

    [Fact]
    public async Task Page_WhenAskedForOneRuleset_ListsOnlyItsGames()
    {
        // Arrange
        GameId tiny = await this.CreateOpen();
        _ = await this._service.Create(RollingRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);

        // Act
        GamePage page = await this._service.Page(new GameQuery(TinyRules.RulesetId), this._cancellation);

        // Assert
        Assert.Equal(tiny, Assert.Single(page.Games).Id);
    }

    [Fact]
    public async Task Page_WhenAskedForOneGame_ListsItsGamesAtAnySize()
    {
        // Arrange
        _ = await this.CreateOpen();
        GameId rolling =
            await this._service.Create(RollingRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);

        // Act
        GamePage page = await this._service.Page(new GameQuery(GameId: RollingRules.RulesetId), this._cancellation);

        // Assert
        Assert.Equal(rolling, Assert.Single(page.Games).Id);
    }

    [Theory]
    [InlineData(false, "False")]
    [InlineData(true, "True")]
    public async Task Page_WhenAskedForScenarioGamesOrNot_ListsOnlyThoseOrOnlyOthers(bool scenario, string expected)
    {
        // Arrange - the user's request of 2026-11-19: to hide scenario games on a development server
        _ = await this.CreateOpen();
        _ = await this.CreateSecondFirst();

        // Act
        GamePage page = await this._service.Page(new GameQuery(IsScenario: scenario), this._cancellation);

        // Assert
        Assert.Equal(expected, $"{Assert.Single(page.Games).IsScenario}");
    }

    [Fact]
    public async Task RemoveScenarioGames_WhenScenariosAreOffered_LetsGoOfEveryGameStartedFromOneAndNoOther()
    {
        // Arrange - the user's request of 2026-11-19: to be rid of the games trying scenarios out leaves
        GameId kept = await this.CreateOpen();
        _ = await this.CreateSecondFirst();
        _ = await this._service.Create(
            RollingRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            Rolling,
            this._cancellation
        );

        // Act
        int removed = await this._service.RemoveScenarioGames(this._cancellation);

        // Assert
        GamePage left = await this._service.Page(new GameQuery(), this._cancellation);
        Assert.Equal((2, kept), (removed, Assert.Single(left.Games).Id));
    }

    [Fact]
    public async Task RemoveScenarioGames_WhenNoScenariosAreOffered_ThrowsScenariosNotOfferedException()
    {
        // Arrange - a live server's
        GameService service = this.Service(GameServiceSettings.Default, offersScenarios: false);
        _ = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);

        // Act
        Task<int> removing = service.RemoveScenarioGames(this._cancellation);

        // Assert
        ScenariosNotOfferedException exception = await Assert.ThrowsAsync<ScenariosNotOfferedException>(() => removing);
        Assert.Equal(
            (GameRequestFailure.Forbidden, 1),
            (exception.Failure, (await service.Page(new GameQuery(), this._cancellation)).Total)
        );
    }

    [Theory]
    [InlineData(false, TinyRules.RulesetId)]
    [InlineData(true, RollingRules.RulesetId)]
    public async Task Page_WhenAskedForPreviewsOrNot_ListsOnlyThoseOrOnlyOthers(bool preview, string expected)
    {
        // Arrange
        _ = await this.CreateOpen();
        _ = await this._service.Create(RollingRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);

        // Act
        GamePage page = await this._service.Page(new GameQuery(IsPreview: preview), this._cancellation);

        // Assert
        Assert.Equal(expected, Assert.Single(page.Games).RulesetId);
    }

    [Fact]
    public async Task Page_WhenAskedForTooBigAPage_ListsAPageOfTheMost()
    {
        // Arrange
        _ = await this.CreateOpen();

        // Act
        GamePage page = await this._service.Page(new GameQuery(Page: 0, PageSize: 1000), this._cancellation);

        // Assert
        Assert.Equal(1, page.Total);
    }

    [Fact]
    public async Task All_WhenMoreGamesMatchThanAPageHolds_ListsEachOfTheRulesetAskedFor()
    {
        // Arrange
        ImmutableList<GameId> tiny = [.. await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => this.CreateOpen()))];
        _ = await this._service.Create(RollingRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);

        // Act
        ImmutableList<GameListing> all =
            await this._service.All(new GameQuery(TinyRules.RulesetId, Page: 2, PageSize: 1), this._cancellation);

        // Assert
        Assert.Equal(tiny.Select(id => id.Value).Order(), all.Select(game => game.Id.Value).Order());
    }

    [Fact]
    public async Task PurgeAbandoned_WhenAGuestsGameWasLeftLongEnough_LetsGoOfItAlone()
    {
        // Arrange - a guest's game, a signed-in player's and nobody's, left long enough; and a guest's game since
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId guest = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        _ = await service.Claim(guest, First, this._cancellation);
        GameId player = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        _ = await service.Claim(player, First, new PlayerId("ada"), null, this._cancellation);
        GameId nobody = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        this._time.Pass(GameServiceSettings.DefaultGuestGamesKept + FiveSeconds);
        GameId recent = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        _ = await service.Claim(recent, First, this._cancellation);

        // Act
        int purged = await service.PurgeAbandoned(this._cancellation);

        // Assert
        ImmutableList<GameRecord> kept = await store.List(this._cancellation);
        IEnumerable<string> expected = new[] { player, nobody, recent }.Select(id => id.Value);
        Assert.Equal(
            (1, string.Join(",", expected.Order(StringComparer.Ordinal))),
            (purged, string.Join(",", kept.Select(game => game.Id.Value)))
        );
    }

    [Fact]
    public async Task PurgeAbandoned_WhenAGameOfBotsAloneWasLeftLongEnough_LetsGoOfIt()
    {
        // Arrange - bots alone, as "Just watch" seats them, left long enough; and a game of a bot and a person (the
        // user, 2026-12-20: a huge game of bots alone, which no route deletes, kept the server from answering)
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        DateTimeOffset longAgo = this._time.Now - GameServiceSettings.DefaultGuestGamesKept - FiveSeconds;
        BotSeat bot = new(FirstChoiceBot.BotId);
        await store.Add(Waiting("watched", "ada", longAgo) with { Controllers = [bot, bot] }, this._cancellation);
        GameRecord played = Waiting("played", "ada", longAgo) with { Controllers = [bot, new OpenSeat()] };
        await store.Add(played, this._cancellation);

        // Act
        int purged = await service.PurgeAbandoned(this._cancellation);

        // Assert
        ImmutableList<GameRecord> kept = await store.List(this._cancellation);
        Assert.Equal(
            (1, "played"),
            (purged, string.Join(",", kept.Select(game => game.Id.Value)))
        );
    }

    [Fact]
    public async Task PurgeAbandoned_WhenGamesWaitLongForPlayersGoneAsLong_LetsGoOfThoseAlone()
    {
        // Arrange - each game but the last left long enough, the first seat to decide in each
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        DateTimeOffset now = this._time.Now;
        DateTimeOffset longAgo = now - GameServiceSettings.DefaultAwaitedGamesKept - FiveSeconds;
        await this._players.MarkSignedIn(new PlayerId("gone"), longAgo, this._cancellation);
        await this._players.MarkSignedIn(new PlayerId("back"), now, this._cancellation);
        GameRecord[] games =
        [
            Waiting("gone", "gone", longAgo),
            Waiting("back", "back", longAgo),
            Waiting("unknown", "unknown", longAgo),
            Waiting("guest", "gone", longAgo) with { Controllers = [new HumanSeat("hash"), new OpenSeat()] },
            Waiting("retired", "gone", longAgo) with { RulesetId = "retired" },
            // saved before who decides was kept, so replayed, and its rules no longer replay it
            Waiting("broken", "gone", longAgo) with { Actions = [new PassAction(Second).Describe()], IsOver = null },
            Waiting("bot", "gone", longAgo) with { Controllers = [new BotSeat(FirstChoiceBot.BotId), new OpenSeat()] },
            Waiting("recent", "gone", now),
        ];
        foreach (GameRecord game in games)
        {
            await store.Add(game, this._cancellation);
        }

        // Act
        int purged = await service.PurgeAbandoned(this._cancellation);

        // Assert
        ImmutableList<GameRecord> kept = await store.List(this._cancellation);
        Assert.Equal(
            (2, "back,bot,broken,recent,retired,unknown"),
            (purged, string.Join(",", kept.Select(game => game.Id.Value)))
        );
    }

    [Fact]
    public async Task Create_WhenCalled_SavesWhenTheGameWasCreated()
    {
        // Arrange
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);

        // Act
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);

        // Assert
        GameRecord? saved = await store.Find(id, this._cancellation);
        Assert.Equal((this._time.Now, this._time.Now), (saved?.Created, saved?.LastChanged));
    }

    [Fact]
    public async Task Submit_WhenItEndsTheGame_SavesItAsOverAndWhen()
    {
        // Arrange
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string token = await Sit(service, id, Second, this._cancellation);
        bool? wasOver = (await store.Find(id, this._cancellation))?.IsOver;
        this._time.Pass(FiveSeconds);

        // Act
        _ = await service.Submit(id, token, new ProposeEndAction(Second, false).Describe(), this._cancellation);

        // Assert
        GameRecord? saved = await store.Find(id, this._cancellation);
        Assert.Equal((false, true, this._time.Now), (wasOver, saved?.IsOver, saved?.LastChanged));
    }

    [Fact]
    public async Task Summarize_WhenGamesWereSavedBeforeItWasKeptWhetherTheyAreOver_WorksItOutAndWhoDecidesNext()
    {
        // Arrange
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        GameId going = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        GameId over = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string token = await Sit(service, over, Second, this._cancellation);
        _ = await service.Submit(over, token, new ProposeEndAction(Second, false).Describe(), this._cancellation);
        GameRecord kept = (await store.Find(going, this._cancellation))!;
        ActionDescriptor move = new MoveAction(First, new CellId(0), new CellId(1)).Describe();
        GameRecord[] unsummarized =
        [
            kept with { Id = new GameId("going"), IsOver = null, Deciding = null },
            (await store.Find(over, this._cancellation))! with { Id = new GameId("over"), IsOver = null },
            kept with { Id = new GameId("retired"), RulesetId = "retired", IsOver = null },
            kept with { Id = new GameId("broken"), Actions = [move], IsOver = null, Saved = null },
        ];
        foreach (GameRecord record in unsummarized)
        {
            await store.Add(record, this._cancellation);
        }

        // Act
        await service.Summarize(this._cancellation);

        // Assert
        (bool? IsOver, SeatId? Deciding)[] summaries =
        [
            .. await Task.WhenAll(
                unsummarized.Select(async record => (await store.Find(record.Id, this._cancellation))!)
                    .Select(async found => ((await found).IsOver, (await found).Deciding))
            ),
        ];
        Assert.Equal([(false, First), (true, null), (true, null), (true, null)], summaries);
    }

    [Fact]
    public async Task Get_WhenTheGameIsUnknown_ThrowsGameNotFoundException()
    {
        // Arrange - nothing beyond the service

        // Act
        Task<GameSnapshot> getting = this._service.Get(new GameId("missing"), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<GameNotFoundException>(() => getting);
    }

    [Fact]
    public async Task Claim_WhenTheSeatIsOpen_ReturnsATokenThatHoldsIt()
    {
        // Arrange
        GameId id = await this.CreateOpen();

        // Act
        string token = await Sit(this._service, id, First, this._cancellation);

        // Assert
        GameSnapshot snapshot = await this._service.Get(id, this._cancellation);
        Assert.True(snapshot.Record.Controllers[0].IsHeldBy(token));
    }

    [Fact]
    public async Task Claim_WhenClaimed_NotifiesTheChange()
    {
        // Arrange
        GameId id = await this.CreateOpen();

        // Act
        _ = await this._service.Claim(id, First, this._cancellation);

        // Assert
        Assert.Equal([(id, 1)], this._notifier.Changes);
    }

    [Fact]
    public async Task Claim_WhenTheSeatIsABots_ThrowsSeatUnavailableException()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);

        // Act
        Task<string> claiming = this._service.Claim(id, Second, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<SeatUnavailableException>(() => claiming);
    }

    [Fact]
    public async Task Claim_WhenTheSeatDoesNotExist_ThrowsSeatUnavailableException()
    {
        // Arrange
        GameId id = await this.CreateOpen();

        // Act
        Task<string> claiming = this._service.Claim(id, new SeatId(5), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<SeatUnavailableException>(() => claiming);
    }

    [Fact]
    public async Task Submit_WhenTheTokenHoldsTheDecidingSeat_AppliesTheActionAndLetsBotsReply()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        string token = await Sit(this._service, id, First, this._cancellation);

        // Act
        GameSnapshot snapshot = await this._service.Submit(id, token, Pass(First), this._cancellation);

        // Assert
        Assert.Equal(
            (2, First, 2),
            (snapshot.Record.Actions.Count, snapshot.State.DecidingSeat, snapshot.Record.Version)
        );
    }

    [Fact]
    public async Task Submit_WhenThePlayerRolls_RollsTheirDiceAtOnce()
    {
        // Arrange
        GameId id =
            await this._service.Create(RollingRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string token = await Sit(this._service, id, First, this._cancellation);
        ActionDescriptor roll = new RollAction(First).Describe();

        // Act
        GameSnapshot snapshot = await this._service.Submit(id, token, roll, this._cancellation);

        // Assert
        Assert.Equal(
            ("roll dice", Second, 4),
            (
                string.Join(' ', snapshot.Record.Actions.Select(action => action.Kind)),
                snapshot.State.DecidingSeat,
                snapshot.State.Scores[First]
            )
        );
    }

    [Theory]
    [InlineData(6, 6)]
    [InlineData(null, 4)]
    public async Task Submit_WhenThePlayerRollsInAScenarioWithDiceFaked_RollsThemAsFaked(int? face, int expected)
    {
        // Arrange - the user's request of 2026-11-19: in a scenario, on a development server, to "roll" a face; the
        // loaded dice roll 4s
        GameId id = await this._service.Create(
            RollingRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            Rolling,
            this._cancellation
        );
        string token = await Sit(this._service, id, First, this._cancellation);
        ActionDescriptor roll = new RollAction(First).Describe();

        // Act
        GameSnapshot snapshot = await this._service.Submit(id, token, roll, [face], this._cancellation);

        // Assert
        Assert.Equal(expected, snapshot.State.Scores[First]);
    }

    [Theory]
    [InlineData("no scenarios", "Dice may be faked only on a development server.")]
    [InlineData("not a scenario", "Dice may be faked only in a scenario.")]
    [InlineData("not a roll", "Only a roll's dice may be faked.")]
    [InlineData("too many", "At most 1 dice may be faked, each from 1 to 6.")]
    [InlineData("too high", "At most 1 dice may be faked, each from 1 to 6.")]
    [InlineData("too low", "At most 1 dice may be faked, each from 1 to 6.")]
    public async Task Submit_WhenDiceAreFakedOtherThanForARollInAScenarioOnADevelopmentServer_RefusesThem(
        string where,
        string expected
    )
    {
        // Arrange - the user's request of 2026-11-19: the server must never take faked dice anywhere else
        GameService service = where == "no scenarios"
            ? this.Service(GameServiceSettings.Default, offersScenarios: false)
            : this._service;
        GameId id = where switch
        {
            "no scenarios" or "not a scenario" =>
                await service.Create(RollingRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation),
            "not a roll" => await service.Create(
                TinyRules.RulesetId,
                [SeatPlan.Open, SeatPlan.Open],
                SecondFirst,
                this._cancellation
            ),
            _ => await service.Create(
                RollingRules.RulesetId,
                [SeatPlan.Open, SeatPlan.Open],
                Rolling,
                this._cancellation
            ),
        };
        SeatId seat = where == "not a roll" ? Second : First;
        string token = await Sit(service, id, seat, this._cancellation);
        ActionDescriptor action = where == "not a roll" ? Pass(Second) : new RollAction(First).Describe();
        ImmutableList<int?> faked = where switch
        {
            "too many" => [6, 6],
            "too high" => [7],
            "too low" => [0],
            _ => [6],
        };

        // Act
        Task<GameSnapshot> submitting = service.Submit(id, token, action, faked, this._cancellation);

        // Assert
        FakedDiceRefusedException exception = await Assert.ThrowsAsync<FakedDiceRefusedException>(() => submitting);
        Assert.Equal(
            (expected, GameRequestFailure.Invalid, 0),
            (exception.Message, exception.Failure, (await service.Get(id, this._cancellation)).Record.Actions.Count(
                recorded => recorded.Kind is "roll" or "pass"
            ))
        );
    }

    [Fact]
    public async Task Submit_WhenTheActionIsHowDiceCameUp_ThrowsIllegalActionException()
    {
        // Arrange
        GameId id = await this.CreateOpen();
        string token = await Sit(this._service, id, First, this._cancellation);
        ActionDescriptor sixes = new DiceAction(First, [6, 6]).Describe();

        // Act
        Task<GameSnapshot> submitting = this._service.Submit(id, token, sixes, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<IllegalActionException>(() => submitting);
    }

    [Fact]
    public async Task Submit_WhenTheTokenDoesNotHoldTheSeat_ThrowsNotYourTurnException()
    {
        // Arrange
        GameId id = await this.CreateOpen();
        _ = await this._service.Claim(id, First, this._cancellation);

        // Act
        Task<GameSnapshot> submitting = this._service.Submit(id, "not the token", Pass(First), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourTurnException>(() => submitting);
    }

    [Fact]
    public async Task Submit_WhenAnotherSeatMustDecide_ThrowsNotYourTurnException()
    {
        // Arrange
        GameId id = await this.CreateOpen();
        string token = await Sit(this._service, id, Second, this._cancellation);

        // Act
        Task<GameSnapshot> submitting = this._service.Submit(id, token, Pass(Second), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourTurnException>(() => submitting);
    }

    [Fact]
    public async Task Submit_WhenAProposalToEndComesOutOfTurnFromASeatThatMay_TakesIt()
    {
        // Arrange - the first seat decides, but the second may propose ending the game
        GameId id = await this.CreateOpen();
        string token = await Sit(this._service, id, Second, this._cancellation);
        ActionDescriptor proposal = new ProposeEndAction(Second, Resigns: false).Describe();

        // Act
        GameSnapshot snapshot = await this._service.Submit(id, token, proposal, this._cancellation);

        // Assert
        Assert.Null(snapshot.State.DecidingSeat);
    }

    [Fact]
    public async Task Submit_WhenAProposalToEndComesFromASeatThatMayNot_ThrowsNotYourTurnException()
    {
        // Arrange - the first seat has passed, so the second decides; the first may not propose
        GameId id = await this.CreateOpen();
        string token = await Sit(this._service, id, First, this._cancellation);
        _ = await this._service.Submit(id, token, Pass(First), this._cancellation);
        ActionDescriptor proposal = new ProposeEndAction(First, Resigns: true).Describe();

        // Act
        Task<GameSnapshot> submitting = this._service.Submit(id, token, proposal, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourTurnException>(() => submitting);
    }

    [Fact]
    public async Task Submit_WhenAFaceOffComesOutOfTurnFromASeatWithThatChance_TakesIt()
    {
        // Arrange - the first seat has passed, so the second decides; the first's King may call a face-off
        GameService service = this.Service(GameServiceSettings.Default, hasFaceOff: true);
        (GameId id, string token) = await FirstPassed(service, this._cancellation);

        // Act
        GameSnapshot snapshot = await service.Submit(id, token, FaceOff, this._cancellation);

        // Assert
        Assert.Null(snapshot.State.Position.PieceAt(new CellId(1)));
    }

    [Theory]
    [InlineData(true, 30, 30)]
    [InlineData(false, 30, null)]
    [InlineData(true, null, null)]
    public async Task Create_WhenAFaceOffPauseIsSet_KeepsItIfTheRulesHaveFaceOffs(
        bool hasFaceOff,
        int? asked,
        int? expected
    )
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, hasFaceOff: hasFaceOff);

        // Act
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { FaceOffPause = asked },
            this._cancellation
        );

        // Assert
        GameSnapshot snapshot = await service.Get(id, this._cancellation);
        Assert.Equal(expected, ScenarioStart.FaceOffPauseOf(snapshot.Record.Actions)?.TotalSeconds);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(121)]
    public async Task Create_WhenAFaceOffPauseIsOutOfBounds_RefusesIt(int seconds)
    {
        // Arrange
        GameService service = this.Service(GameServiceSettings.Default, hasFaceOff: true);

        // Act
        InvalidGameSetupException refused = await Assert.ThrowsAsync<InvalidGameSetupException>(() =>
            service.Create(
                TinyRules.RulesetId,
                [SeatPlan.Open, SeatPlan.Open],
                null,
                new Dealing { FaceOffPause = seconds },
                this._cancellation
            )
        );

        // Assert
        Assert.Contains("face-off pause", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Submit_WhenAFaceOffOpensForAPerson_PausesTheGameForThem()
    {
        // Arrange - the first seat's King may call its face-off from the second turn on
        (GameService service, GameId id, string first, _) = await this.FaceOffPaused();

        // Act
        GameSnapshot snapshot = await service.Submit(id, first, Pass(First), this._cancellation);

        // Assert
        Assert.Equal(new FaceOffPause(First, TimeSpan.FromSeconds(30)), snapshot.Pause);
    }

    [Fact]
    public async Task Submit_WhileTheGameIsPausedForAnothersFaceOff_ThrowsPausedForFaceOffException()
    {
        // Arrange
        (GameService service, GameId id, string first, string second) = await this.FaceOffPaused();
        _ = await service.Submit(id, first, Pass(First), this._cancellation);
        this._time.Pass(FiveSeconds);

        // Act
        Task<GameSnapshot> submitting = service.Submit(id, second, Pass(Second), this._cancellation);

        // Assert
        PausedForFaceOffException paused = await Assert.ThrowsAsync<PausedForFaceOffException>(() => submitting);
        Assert.Equal(
            (true, GameRequestFailure.Conflict),
            (paused.Message.Contains("25 seconds", StringComparison.Ordinal), paused.Failure)
        );
    }

    [Fact]
    public async Task Submit_WhileTheGameIsPausedForTheirOwnFaceOff_LetsThemCallIt()
    {
        // Arrange
        (GameService service, GameId id, string first, _) = await this.FaceOffPaused();
        _ = await service.Submit(id, first, Pass(First), this._cancellation);

        // Act
        GameSnapshot snapshot = await service.Submit(id, first, FaceOff, this._cancellation);

        // Assert
        Assert.Equal((null, null), (snapshot.State.Position.PieceAt(new CellId(1)), snapshot.Pause));
    }

    [Fact]
    public async Task Submit_OnceTheFaceOffPauseIsOver_LetsTheOthersPlayOnAndPausesNoMoreForTheSameChance()
    {
        // Arrange
        (GameService service, GameId id, string first, string second) = await this.FaceOffPaused();
        _ = await service.Submit(id, first, Pass(First), this._cancellation);
        this._time.Pass(TimeSpan.FromSeconds(30));

        // Act
        GameSnapshot snapshot = await service.Submit(id, second, Pass(Second), this._cancellation);

        // Assert
        Assert.Equal((First, null), (snapshot.State.DecidingSeat, snapshot.Pause));
    }

    [Fact]
    public async Task Advance_WhileTheGameIsPausedForAFaceOff_LetsNoBotDecideTillItIsOver()
    {
        // Arrange - the second seat a bot's, which the face-off's opening keeps from deciding at once
        GameService service = this.Service(GameServiceSettings.Default, hasFaceOff: true, faceOffFrom: 2);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, Bot],
            null,
            new Dealing { FaceOffPause = 30 },
            this._cancellation
        );
        string first = await service.Claim(id, First, this._cancellation);
        GameSnapshot paused = await service.Submit(id, first, Pass(First), this._cancellation);

        // Act
        GameSnapshot held = await service.Advance(id, paused.Record.Version, this._cancellation);
        this._time.Pass(TimeSpan.FromSeconds(30));
        GameSnapshot advanced = await service.Advance(id, paused.Record.Version, this._cancellation);

        // Assert
        Assert.Equal(
            (Second, Second, First),
            (paused.State.DecidingSeat, held.State.DecidingSeat, advanced.State.DecidingSeat)
        );
    }

    [Fact]
    public async Task Submit_WhenABotsMoveOpensAFaceOffForAPerson_PausesTheGameForThem()
    {
        // Arrange - the face-off opens from the third turn, the bot's pass of the second opening it
        GameService service = this.Service(GameServiceSettings.Default, hasFaceOff: true, faceOffFrom: 3);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, Bot],
            null,
            new Dealing { FaceOffPause = 30 },
            this._cancellation
        );
        string first = await service.Claim(id, First, this._cancellation);
        GameSnapshot passed = await service.Submit(id, first, Pass(First), this._cancellation);

        // Act
        GameSnapshot snapshot = await service.Advance(id, passed.Record.Version, this._cancellation);

        // Assert
        Assert.Equal((First, First), (snapshot.State.DecidingSeat, snapshot.Pause?.Seat));
    }

    /// <summary>
    /// A game of two people that pauses 30 seconds for a face-off, which the first seat's King may call from the second
    /// turn on, the first to decide; the tokens of both.
    /// </summary>
    private async Task<(GameService Service, GameId Id, string First, string Second)> FaceOffPaused()
    {
        GameService service = this.Service(GameServiceSettings.Default, hasFaceOff: true, faceOffFrom: 2);
        GameId id = await service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { FaceOffPause = 30 },
            this._cancellation
        );
        string first = await service.Claim(id, First, this._cancellation);
        string second = await service.Claim(id, Second, this._cancellation);
        return (service, id, first, second);
    }

    [Fact]
    public async Task Submit_WhenAFaceOffComesOutOfTurnFromASeatWithoutThatChance_ThrowsNotYourTurnException()
    {
        // Arrange - the first seat has passed, so the second decides; the rules offer no face-off
        (GameId id, string token) = await FirstPassed(this._service, this._cancellation);

        // Act
        Task<GameSnapshot> submitting = this._service.Submit(id, token, FaceOff, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourTurnException>(() => submitting);
    }

    [Fact]
    public async Task Submit_WhenASeatThatMayNotRejoinsOutOfTurn_ThrowsNotYourTurnException()
    {
        // Arrange - the first seat decides; the second never gave up its turns
        GameId id = await this.CreateOpen();
        string token = await Sit(this._service, id, Second, this._cancellation);
        ActionDescriptor rejoin = new RejoinAction(Second).Describe();

        // Act
        Task<GameSnapshot> submitting = this._service.Submit(id, token, rejoin, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourTurnException>(() => submitting);
    }

    [Fact]
    public async Task Submit_WhenTheGameIsOver_ThrowsNotYourTurnException()
    {
        // Arrange
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        string token = await Sit(this._service, id, First, this._cancellation);
        _ = await this._service.Submit(id, token, Pass(First), this._cancellation);
        _ = await this._service.Submit(id, token, Pass(First), this._cancellation);
        _ = await this._service.Submit(id, token, Pass(First), this._cancellation);

        // Act - not the seat's last pass sent again, which is refused as already taken (a retry)
        ActionDescriptor vote = new VoteAwayAction(First, Second, Stops: true).Describe();
        Task<GameSnapshot> submitting = this._service.Submit(id, token, vote, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourTurnException>(() => submitting);
    }

    [Fact]
    public async Task Submit_WhenTheRulesForbidTheAction_ThrowsIllegalActionException()
    {
        // Arrange
        GameId id = await this.CreateOpen();
        string token = await Sit(this._service, id, First, this._cancellation);
        ActionDescriptor move = new MoveAction(First, new CellId(0), new CellId(1)).Describe();

        // Act
        Task<GameSnapshot> submitting = this._service.Submit(id, token, move, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<IllegalActionException>(() => submitting);
    }

    [Fact]
    public async Task Create_WhenBotsArePaced_LeavesTheFirstBotToBeAdvanced()
    {
        // Arrange
        GameId id = await this._paced.Create(TinyRules.RulesetId, [Bot, SeatPlan.Open], this._cancellation);

        // Act
        GameSnapshot snapshot = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Equal((0, First), (snapshot.Record.Actions.Count, snapshot.State.DecidingSeat));
    }

    [Fact]
    public async Task Advance_WhenABotIsDeciding_LetsItMakeOneDecision()
    {
        // Arrange
        GameId id = await this._paced.Create(TinyRules.RulesetId, [Bot, Bot], this._cancellation);

        // Act
        GameSnapshot snapshot = await this._paced.Advance(id, 0, this._cancellation);

        // Assert
        Assert.Equal(
            (1, Second, 1),
            (snapshot.Record.Actions.Count, snapshot.State.DecidingSeat, snapshot.Record.Version)
        );
    }

    [Fact]
    public async Task Advance_WhenTheGameHasMovedOn_ChangesNothing()
    {
        // Arrange
        GameId id = await this._paced.Create(TinyRules.RulesetId, [Bot, Bot], this._cancellation);
        _ = await this._paced.Advance(id, 0, this._cancellation);

        // Act
        GameSnapshot snapshot = await this._paced.Advance(id, 0, this._cancellation);

        // Assert
        Assert.Equal((1, 1), (snapshot.Record.Actions.Count, snapshot.Record.Version));
    }

    [Fact]
    public async Task Advance_WhenAnotherRequestIsChangingTheGame_WaitsForItToBeDone()
    {
        // Arrange
        GameId id = await this._paced.Create(TinyRules.RulesetId, [Bot, Bot], this._cancellation);
        IDisposable other = await this._gate.Enter(id);

        // Act
        Task<GameSnapshot> advancing = this._paced.Advance(id, 0, this._cancellation);
        bool waited = !advancing.IsCompleted;
        other.Dispose();
        GameSnapshot snapshot = await advancing;

        // Assert
        Assert.Equal((true, 1), (waited, snapshot.Record.Version));
    }

    [Fact]
    public async Task Advance_WhenAPersonIsDeciding_ChangesNothing()
    {
        // Arrange
        GameId id = await this._paced.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);

        // Act
        GameSnapshot snapshot = await this._paced.Advance(id, 0, this._cancellation);

        // Assert
        Assert.Equal((0, 0, 0), (snapshot.Record.Actions.Count, snapshot.Record.Version, this._notifier.Changes.Count));
    }

    [Fact]
    public async Task Get_WhenTheDecisionIsTimed_SaysHowLongIsLeft()
    {
        // Arrange
        (GameId id, _) = await this.SecondSeatToPass();
        this._time.Pass(FiveSeconds);

        // Act
        GameSnapshot snapshot = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(25), snapshot.TimeLeft);
    }

    [Fact]
    public async Task Get_WhenTheTimerIsSet_TakesItsLength()
    {
        // Arrange
        GameServiceSettings settings = GameServiceSettings.Default with
        {
            Timers = ImmutableDictionary<string, TimeSpan>.Empty.Add(TinyRules.Timer, FiveSeconds),
        };
        GameService service = this.Service(settings);
        GameId id = await service.Create(TinyRules.RulesetId, [Bot, SeatPlan.Open], this._cancellation);
        _ = await service.Claim(id, Second, this._cancellation);
        GameSnapshot started = await service.Advance(id, 1, this._cancellation);

        // Act
        GameSnapshot snapshot = await service.Get(id, this._cancellation);

        // Assert
        Assert.Equal((Second, FiveSeconds), (started.State.DecidingSeat, snapshot.TimeLeft));
    }

    [Fact]
    public async Task Advance_WhenATimedDecisionHasRunOutOfTime_DecidesWhatItsTimerDecides()
    {
        // Arrange
        (GameId id, GameSnapshot waiting) = await this.SecondSeatToPass();
        this._time.Pass(TimeSpan.FromSeconds(31));

        // Act
        GameSnapshot snapshot = await this._paced.Advance(id, waiting.Record.Version, this._cancellation);

        // Assert
        Assert.Equal(
            (First, "pass", "1", null),
            (
                snapshot.State.DecidingSeat,
                snapshot.Record.Actions[^1].Kind,
                snapshot.Record.Actions[^1].Arguments["actor"],
                snapshot.TimeLeft
            )
        );
    }

    [Fact]
    public async Task Advance_WhenATimedPersonStillHasTime_ChangesNothing()
    {
        // Arrange
        (GameId id, GameSnapshot waiting) = await this.SecondSeatToPass();
        this._time.Pass(FiveSeconds);

        // Act
        GameSnapshot snapshot = await this._paced.Advance(id, waiting.Record.Version, this._cancellation);

        // Assert
        Assert.Equal(waiting.Record.Version, snapshot.Record.Version);
    }

    [Fact]
    public async Task Get_WhenAPersonTakesLongOverWhatNoTimerLimits_OpensTheVoteOnWaitingOnlyAfterTheGrace()
    {
        // Arrange - the first seat, whose player is away, decides; a person plays the second
        (GameId id, _, _) = await this.FirstSeatAway();
        GameSnapshot before = await this._paced.Get(id, this._cancellation);
        this._time.Pass(Grace);

        // Act
        GameSnapshot after = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (First, false, Grace, true, null),
            (before.Away!.Absent, before.Away.IsOpen, before.Away.GraceLeft, after.Away!.IsOpen, after.TimeLeft)
        );
        Assert.Equal([Second], after.Away.Voters);
    }

    [Fact]
    public async Task Get_WhenThePlayersIdleTimeIsSet_GivesThePersonDecidingThatLong()
    {
        // Arrange
        GameSnapshot waiting = await this.FirstToDecide(20);
        this._time.Pass(TimeSpan.FromSeconds(5));

        // Act
        GameSnapshot snapshot = await this._paced.Get(waiting.Record.Id, this._cancellation);

        // Assert
        Assert.Equal(
            (TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(20)),
            (waiting.TimeLeft, snapshot.TimeLeft, ScenarioStart.IdleTimeOf(snapshot.Record.Actions))
        );
    }

    [Fact]
    public async Task Get_WhenEveryoneStopsWaitingBeforeTheIdleTimeIsUp_GivesThePersonDecidingTheVotesShorterTime()
    {
        // Arrange - a long idle time; the second seat stops waiting for the first once its grace is over
        (GameSnapshot waiting, string voter) = await this.FirstToDecideWith(600);
        this._time.Pass(Grace);

        // Act
        GameSnapshot voted =
            await this._paced.Submit(waiting.Record.Id, voter, StopWaitingFor(First), this._cancellation);

        // Assert
        Assert.Equal(TimeSpan.Zero, voted.TimeLeft);
    }

    [Fact]
    public async Task Advance_WhenThePersonDecidingHasBeenIdleAsLongAsTheGameLets_PassesForThem()
    {
        // Arrange
        GameSnapshot waiting = await this.FirstToDecide(20);
        this._time.Pass(TimeSpan.FromSeconds(20));

        // Act
        GameSnapshot snapshot = await this._paced.Advance(
            waiting.Record.Id,
            waiting.Record.Version,
            this._cancellation
        );

        // Assert
        Assert.Equal(
            (Second, PassAwayAction.Kind),
            (snapshot.State.DecidingSeat, snapshot.Record.Actions[^1].Kind)
        );
    }

    [Fact]
    public async Task Get_WhenABotDecidesWhereThePlayersIdleTimeIsSet_TimesNoOne()
    {
        // Arrange
        GameId id = await this._paced.Create(
            TinyRules.RulesetId,
            [Bot, SeatPlan.Open],
            null,
            new Dealing { IdleSeconds = 20 },
            this._cancellation
        );
        _ = await this._paced.Claim(id, Second, this._cancellation);

        // Act
        GameSnapshot snapshot = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Equal((First, null), (snapshot.State.DecidingSeat, snapshot.TimeLeft));
    }

    [Fact]
    public async Task Submit_WhenAGameWhoseIdleTimeIsSetEnds_TimesNoOne()
    {
        // Arrange
        (GameSnapshot waiting, string second) = await this.FirstToDecideWith(20);

        // Act
        GameSnapshot ended = await this._paced.Submit(
            waiting.Record.Id,
            second,
            new ProposeEndAction(Second, false).Describe(),
            this._cancellation
        );

        // Assert
        Assert.Equal((true, null), (ended.State.Outcome is not null, ended.TimeLeft));
    }

    [Fact]
    public async Task Get_WhenNoIdleTimeIsSet_TimesNoOneWhoseDecisionIsNotTimed()
    {
        // Arrange
        GameId id = await this._paced.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            Dealing.Anew,
            this._cancellation
        );
        _ = await this._paced.Claim(id, First, this._cancellation);
        _ = await this._paced.Claim(id, Second, this._cancellation);

        // Act
        GameSnapshot snapshot = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Equal((null, null), (ScenarioStart.IdleTimeOf(snapshot.Record.Actions), snapshot.TimeLeft));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(86401)]
    public async Task Create_WhenThePlayersIdleTimeIsOutOfBounds_RefusesIt(int seconds)
    {
        // Arrange - nothing beyond the service

        // Act
        InvalidGameSetupException refused = await Assert.ThrowsAsync<InvalidGameSetupException>(() =>
            this._paced.Create(
                TinyRules.RulesetId,
                [SeatPlan.Open, SeatPlan.Open],
                null,
                new Dealing { IdleSeconds = seconds },
                this._cancellation
            )
        );

        // Assert
        Assert.Contains("idle", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData(12, 12)]
    public async Task Get_WhenAnAiOverTheApiDecides_GivesItABotsTimeThoughNoIdleTimeIsSet(int? given, int seconds)
    {
        // Arrange - an AI at the first seat, a person at the second, no idle time set; the bots' time set, or not
        GameId id = await this._paced.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { BotSeconds = given },
            this._cancellation
        );
        _ = await this._paced.Claim(id, First, null, "Hal", true, this._cancellation);
        _ = await this._paced.Claim(id, Second, this._cancellation);
        _ = await this._paced.Get(id, this._cancellation);
        this._time.Pass(TimeSpan.FromSeconds(2));

        // Act
        GameSnapshot snapshot = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (TimeSpan.FromSeconds(seconds - 2), TimeSpan.FromSeconds(seconds)),
            (snapshot.TimeLeft, ScenarioStart.BotTimeOf(snapshot.Record.Actions))
        );
    }

    [Fact]
    public void BotTimeOf_WhenAGameMadeBeforeTheLimitGaveItsBotsDays_GivesThemAMinute()
    {
        // Arrange - a game dealt with three days a decision, as the server allowed before (the user, 2026-12-30)
        ImmutableList<ActionDescriptor> actions =
        [
            new(
                ScenarioStart.DealKind,
                ImmutableSortedDictionary<string, string>.Empty.Add("bot-seconds", "259200")
            ),
        ];

        // Act
        TimeSpan time = ScenarioStart.BotTimeOf(actions);

        // Assert
        Assert.Equal(TimeSpan.FromMinutes(1), time);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public async Task Create_WhenTheBotsTimeIsOutOfBounds_RefusesIt(int seconds)
    {
        // Arrange - nothing beyond the service; more than a minute (the user, 2026-12-30: "some reasonable maximum,
        // maybe 1 minutes")

        // Act
        InvalidGameSetupException refused = await Assert.ThrowsAsync<InvalidGameSetupException>(() =>
            this._paced.Create(
                TinyRules.RulesetId,
                [SeatPlan.Open, SeatPlan.Open],
                null,
                new Dealing { BotSeconds = seconds },
                this._cancellation
            )
        );

        // Assert
        Assert.Contains("bot", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Advance_WhenEveryoneHasStoppedWaitingForASeatAway_PassesForIt()
    {
        // Arrange
        (GameId id, string voter, _) = await this.FirstSeatAway();
        this._time.Pass(Grace);
        GameSnapshot voted = await this._paced.Submit(id, voter, StopWaitingFor(First), this._cancellation);

        // Act
        GameSnapshot snapshot = await this._paced.Advance(id, voted.Record.Version, this._cancellation);

        // Assert
        Assert.Equal(
            (TimeSpan.Zero, true, Second, PassAwayAction.Kind),
            (voted.TimeLeft, voted.Away!.IsAgreed, snapshot.State.DecidingSeat, snapshot.Record.Actions[^1].Kind)
        );
    }

    [Fact]
    public async Task Get_WhenTheSeatAwayMissedItsLastTurn_PassesItAtOnceAsTheVotesStand()
    {
        // Arrange - the first seat was passed while away; the second has passed back to it
        (GameId id, string voter, _) = await this.FirstSeatPassedAway();

        // Act
        GameSnapshot snapshot = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (First, true, TimeSpan.Zero),
            (snapshot.State.DecidingSeat, snapshot.Away!.IsOpen, snapshot.TimeLeft)
        );
        Assert.NotNull(voter);
    }

    [Fact]
    public async Task Get_WhenTheSeatAwaySaysItIsBack_GivesItItsGraceAgain()
    {
        // Arrange
        (GameId id, _, string token) = await this.FirstSeatPassedAway();
        ActionDescriptor back = new RejoinAction(First).Describe();

        // Act
        GameSnapshot snapshot = await this._paced.Submit(id, token, back, this._cancellation);

        // Assert
        Assert.Equal((false, Grace), (snapshot.Away!.IsOpen, snapshot.TimeLeft));
    }

    [Fact]
    public async Task Submit_WhenVotingToKeepWaitingBeforeTheVoteIsOpen_TakesIt()
    {
        // Arrange
        (GameId id, string voter, _) = await this.FirstSeatAway();
        ActionDescriptor wait = new VoteAwayAction(Second, First, Stops: false).Describe();

        // Act
        GameSnapshot snapshot = await this._paced.Submit(id, voter, wait, this._cancellation);

        // Assert
        Assert.Equal((1, false), (snapshot.Record.Actions.Count, snapshot.Away!.IsOpen));
    }

    [Theory]
    [InlineData("before the grace")]
    [InlineData("for a seat not deciding")]
    [InlineData("while no one may vote")]
    [InlineData("for oneself")]
    public async Task Submit_WhenAVoteOnWaitingMayNotBeCast_ThrowsNotYourTurnException(string when)
    {
        // Arrange
        (GameId id, string voter, string first) = await this.FirstSeatAway();
        this._time.Pass(when == "before the grace" ? TimeSpan.Zero : Grace);
        _ = when == "while no one may vote"
            ? await this._paced.Submit(id, first, Pass(First), this._cancellation)
            : null;
        (string token, ActionDescriptor vote) = when switch
        {
            "while no one may vote" => (first, StopWaitingFor(Second, First)),
            "for oneself" => (voter, new VoteAwayAction(Second, Second, Stops: false).Describe()),
            "for a seat not deciding" => (voter, StopWaitingFor(Second, Second)),
            _ => (voter, StopWaitingFor(First)),
        };

        // Act
        Task<GameSnapshot> submitting = this._paced.Submit(id, token, vote, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourTurnException>(() => submitting);
    }

    [Fact]
    public async Task Submit_WhenAPlayerPassesAsIfAway_ThrowsIllegalActionException()
    {
        // Arrange
        (GameId id, _, string token) = await this.FirstSeatAway();
        ActionDescriptor pass = new PassAwayAction(First).Describe();

        // Act
        Task<GameSnapshot> submitting = this._paced.Submit(id, token, pass, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<IllegalActionException>(() => submitting);
    }

    [Fact]
    public async Task ReplaceAway_WhenTheFirstToArriveWaitsOnAnotherPastTheGrace_SeatsABotThereAtOnce()
    {
        // Arrange - the second seat arrived first; the first, deciding, is away
        GameId id =
            await this._paced.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string first = await this._paced.Claim(id, Second, this._cancellation);
        _ = await this._paced.Claim(id, First, this._cancellation);
        _ = await this._paced.Get(id, this._cancellation);
        this._time.Pass(Grace);

        // Act
        GameSnapshot replaced = await this._paced.ReplaceAway(id, first, this._cancellation);

        // Assert
        Assert.Equal<(SeatController, AwayVoting?, bool)>(
            (new BotSeat(FirstChoiceBot.BotId), null, true),
            (replaced.Record.Controllers[0], replaced.Away, replaced.Record.HasChangedHands)
        );
    }

    [Fact]
    public async Task ReplaceAway_WhenAnOutsideBotGoesSilentMidGame_SeatsOneOfOursAndTheGameGoesUnrated()
    {
        // Arrange - the user's spec of 2026-12-09, point 7: an outside bot going silent mid-game is swapped for an
        // internal bot as an absent person is, and the game becomes unrated; the bot, deciding first, is silent
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        GameId id = await this._paced.Create(TinyRules.RulesetId, [Outside(bot), SeatPlan.Open], this._cancellation);
        string ada = await this._paced.Claim(id, Second, new PlayerId("ada"), null, this._cancellation);
        _ = await this._paced.Claim(id, First, bot, null, true, this._cancellation);
        _ = await this._paced.Get(id, this._cancellation);
        this._time.Pass(Grace);

        // Act
        GameSnapshot replaced = await this._paced.ReplaceAway(id, ada, this._cancellation);

        // Assert - and struck for going silent (point 9)
        Assert.Equal<(SeatController, bool, string)>(
            (new BotSeat(FirstChoiceBot.BotId), true, "Silent"),
            (
                replaced.Record.Controllers[0],
                replaced.Record.HasChangedHands,
                (await this.ConductOf(bot)).Events[0].Kind
            )
        );
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task ReplaceAway_WhenAnotherThanTheFirstToArriveAsks_SeatsABotOnlyOnceTheyHaveWaitedLonger(
        bool hasWaited,
        bool replaces
    )
    {
        // Arrange - the first seat, away, arrived first, and missed a turn: its vote is open
        (GameId id, string voter, _) = await this.FirstSeatPassedAway();
        this._time.Pass(hasWaited ? GameServiceSettings.DefaultReplaceWait : TimeSpan.Zero);

        // Act
        Exception? refused = await Record.ExceptionAsync(() => this._paced.ReplaceAway(id, voter, this._cancellation));
        GameSnapshot after = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Equal(
            (replaces, !replaces),
            (after.Record.Controllers[0] is BotSeat, refused is TooSoonToReplaceException)
        );
    }

    [Fact]
    public async Task ReplaceAway_WhenTheSeatAwayMissedATurnAndAnotherDecides_SeatsABotThereAfterTheWait()
    {
        // Arrange - the first seat, away, was passed; the second, its voter, decides now
        (GameId id, string voter, _) = await this.FirstSeatAway();
        this._time.Pass(Grace);
        GameSnapshot voted = await this._paced.Submit(id, voter, StopWaitingFor(First), this._cancellation);
        GameSnapshot passed = await this._paced.Advance(id, voted.Record.Version, this._cancellation);
        this._time.Pass(GameServiceSettings.DefaultReplaceWait);

        // Act
        GameSnapshot replaced = await this._paced.ReplaceAway(id, voter, this._cancellation);

        // Assert
        Assert.Equal(
            (Second, First, true, true),
            (
                passed.State.DecidingSeat,
                passed.Away!.Absent,
                passed.Away.IsOpen,
                replaced.Record.Controllers[0] is BotSeat
            )
        );
    }

    [Fact]
    public async Task Advance_WhenASeatIsAway_SavesItAwayUntilABotTakesItsPlace()
    {
        // Arrange - the first seat, away, was passed; the second, its voter, decides now
        (GameId id, string voter, _) = await this.FirstSeatAway();
        this._time.Pass(Grace);
        GameSnapshot voted = await this._paced.Submit(id, voter, StopWaitingFor(First), this._cancellation);

        // Act
        GameSnapshot passed = await this._paced.Advance(id, voted.Record.Version, this._cancellation);
        this._time.Pass(GameServiceSettings.DefaultReplaceWait);
        GameSnapshot replaced = await this._paced.ReplaceAway(id, voter, this._cancellation);

        // Assert
        Assert.Equal(
            ($"{First.Value}", string.Empty),
            (
                string.Join(",", passed.Record.Away.Select(seat => seat.Value)),
                string.Join(",", replaced.Record.Away.Select(seat => seat.Value))
            )
        );
    }

    [Fact]
    public async Task ReplaceAway_WhenTheGraceIsNotOver_Refuses()
    {
        // Arrange - the second seat arrived first, but the first has had no time yet
        GameId id =
            await this._paced.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string first = await this._paced.Claim(id, Second, this._cancellation);
        _ = await this._paced.Claim(id, First, this._cancellation);

        // Act
        Task<GameSnapshot> replacing = this._paced.ReplaceAway(id, first, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<TooSoonToReplaceException>(() => replacing);
    }

    [Fact]
    public async Task ReplaceAway_WhenABotDecides_Refuses()
    {
        // Arrange
        GameId id = await this._paced.Create(TinyRules.RulesetId, [Bot, SeatPlan.Open], this._cancellation);
        string token = await this._paced.Claim(id, Second, this._cancellation);

        // Act
        Task<GameSnapshot> replacing = this._paced.ReplaceAway(id, token, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<TooSoonToReplaceException>(() => replacing);
    }

    [Fact]
    public async Task ReplaceAway_WhenTheTokenHoldsNoSeat_Refuses()
    {
        // Arrange
        (GameId id, _, _) = await this.FirstSeatAway();

        // Act
        Task<GameSnapshot> replacing = this._paced.ReplaceAway(id, "no-ones", this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotAPlayerException>(() => replacing);
    }

    [Fact]
    public async Task FillOpenSeats_WhenTheOnlyBotLeftDoesNotKnowTheGame_LeavesTheSeatOpen()
    {
        // Arrange - the one bot knows only the other ruleset (playtest 2026-11-15, D1)
        GameService service = this.Service(
            GameServiceSettings.Default,
            bots: [new FirstChoiceBot(known: [RollingRules.RulesetId])]
        );
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string token = await service.Claim(id, First, this._cancellation);
        _ = await service.Get(id, this._cancellation);
        this._time.Pass(GameServiceSettings.DefaultFillWait);

        // Act
        GameSnapshot filled = await service.FillOpenSeats(id, token, this._cancellation);

        // Assert
        Assert.True(filled.Record.Controllers[1].IsOpen);
    }

    [Fact]
    public void Bots_WhenOneKnowsOnlySomeRulesets_SayWhichEachKnows()
    {
        // Arrange
        GameService service = this.Service(
            GameServiceSettings.Default,
            bots: [new FirstChoiceBot(), new FirstChoiceBot("rolling", [RollingRules.RulesetId])]
        );

        // Act
        ImmutableList<BotProfile> bots = service.Bots;

        // Assert
        Assert.Equal(
            ($"{RollingRules.RulesetId},{TinyRules.RulesetId}", RollingRules.RulesetId),
            (
                string.Join(',', bots.Single(bot => bot.Id == FirstChoiceBot.BotId).Rulesets!.Order()),
                string.Join(',', bots.Single(bot => bot.Id == "rolling").Rulesets!)
            )
        );
    }

    [Fact]
    public async Task ReplaceAway_WhenNoBotIsLeftToSeat_LeavesTheGameAsItIs()
    {
        // Arrange - the second seat arrived first; the first, deciding, is away
        GameService service = this.Service(GameServiceSettings.Default, bots: []);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string first = await service.Claim(id, Second, this._cancellation);
        _ = await service.Claim(id, First, this._cancellation);
        GameSnapshot before = await service.Get(id, this._cancellation);
        this._time.Pass(Grace);

        // Act
        GameSnapshot after = await service.ReplaceAway(id, first, this._cancellation);

        // Assert
        Assert.Equal(before.Record.Version, after.Record.Version);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Get_WhenABotDecidesOrNoPersonCouldVote_HasNoVoteOnWaiting(bool isBotDeciding)
    {
        // Arrange
        GameId id = await this._paced.Create(
            TinyRules.RulesetId,
            [isBotDeciding ? Bot : SeatPlan.Open, SeatPlan.Open],
            this._cancellation
        );
        _ = isBotDeciding ? await this._paced.Claim(id, Second, this._cancellation) : null;

        // Act
        GameSnapshot snapshot = await this._paced.Get(id, this._cancellation);

        // Assert
        Assert.Null(snapshot.Away);
    }

    [Fact]
    public async Task Get_WhenThePlayerHasRolled_TellsOfTheRoll()
    {
        // Arrange
        GameId id =
            await this._paced.Create(RollingRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string token = await Sit(this._paced, id, First, this._cancellation);
        _ = await this._paced.Submit(id, token, new RollAction(First).Describe(), this._cancellation);

        // Act - read as saved, not replayed: the roll told in the log kept with it
        GameSnapshot snapshot = await this._paced.Get(id, this._cancellation);

        // Assert
        LogLine told = GameTelling.Told(snapshot.Rules, snapshot.Told, snapshot.Events).Lines[^1];
        Assert.Equal((LogLine.Rolled, First.Value), (told.Kind, told.Seat));
    }

    private static ActionDescriptor Pass(SeatId seat) => new PassAction(seat).Describe();

    /// <summary>
    /// Claims <paramref name="seat"/>, then every seat still open, for no one in particular, so that the game
    /// begins; the token holding <paramref name="seat"/>.
    /// </summary>
    private static async Task<string> Sit(
        GameService service,
        GameId id,
        SeatId seat,
        CancellationToken cancellationToken
    )
    {
        string token = await service.Claim(id, seat, cancellationToken);
        GameSnapshot snapshot = await service.Get(id, cancellationToken);
        ImmutableList<SeatId> open =
        [
            .. snapshot.Record.Controllers
                .Select((controller, other) => (controller, other))
                .Where(held => held.controller.IsOpen)
                .Select(held => new SeatId(held.other)),
        ];
        foreach (SeatId other in open)
        {
            _ = await service.Claim(id, other, cancellationToken);
        }

        return token;
    }

    private static ActionDescriptor StopWaitingFor(SeatId absent, SeatId? voter = null) =>
        new VoteAwayAction(voter ?? Second, absent, Stops: true).Describe();

    /// <summary>
    /// A paced game of two people in which the first seat, whose player is away, decides; the second player has
    /// seen the game, so the first seat's grace has begun. The tokens of both: the voter's and the one away.
    /// </summary>
    private async Task<(GameId Id, string Voter, string Away)> FirstSeatAway()
    {
        GameId id =
            await this._paced.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string away = await this._paced.Claim(id, First, this._cancellation);
        string voter = await this._paced.Claim(id, Second, this._cancellation);
        _ = await this._paced.Get(id, this._cancellation);
        return (id, voter, away);
    }

    /// <summary>
    /// A paced game of two people, each of whom may be idle <paramref name="seconds"/> before their turn passes, as the
    /// first is to decide, without a timer.
    /// </summary>
    private async Task<GameSnapshot> FirstToDecide(int seconds) => (await this.FirstToDecideWith(seconds)).Waiting;

    /// <summary>As <see cref="FirstToDecide"/>, with the token of the second seat's player.</summary>
    private async Task<(GameSnapshot Waiting, string Second)> FirstToDecideWith(int seconds)
    {
        GameId id = await this._paced.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, SeatPlan.Open],
            null,
            new Dealing { IdleSeconds = seconds },
            this._cancellation
        );
        _ = await this._paced.Claim(id, First, this._cancellation);
        string second = await this._paced.Claim(id, Second, this._cancellation);
        return (await this._paced.Get(id, this._cancellation), second);
    }

    /// <summary>
    /// As <see cref="FirstSeatAway"/>, once the second seat stopped waiting for the first, which passed, and
    /// the second passed back to it.
    /// </summary>
    private async Task<(GameId Id, string Voter, string Away)> FirstSeatPassedAway()
    {
        (GameId id, string voter, string away) = await this.FirstSeatAway();
        this._time.Pass(Grace);
        GameSnapshot voted = await this._paced.Submit(id, voter, StopWaitingFor(First), this._cancellation);
        _ = await this._paced.Advance(id, voted.Record.Version, this._cancellation);
        _ = await this._paced.Submit(id, voter, Pass(Second), this._cancellation);
        return (id, voter, away);
    }

    /// <summary>A paced game of two people in which the first has passed: the second has 30 seconds to.</summary>
    private async Task<(GameId Id, GameSnapshot Waiting)> SecondSeatToPass()
    {
        GameId id =
            await this._paced.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string token = await Sit(this._paced, id, First, this._cancellation);
        GameSnapshot waiting = await this._paced.Submit(id, token, Pass(First), this._cancellation);
        return (id, waiting);
    }

    /// <summary>A game of Tiny, its second seat open, once the person holding the first has passed.</summary>
    private static async Task<(GameId Id, string Token)> FirstPassed(
        GameService service,
        CancellationToken cancellationToken
    )
    {
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], cancellationToken);
        string token = await Sit(service, id, First, cancellationToken);
        _ = await service.Submit(id, token, Pass(First), cancellationToken);
        return (id, token);
    }

    /// <summary>A game of Tiny, its every seat open.</summary>
    private Task<GameId> CreateOpen() =>
        this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);

    [Fact]
    public async Task PlayIdleBots_WhenGamesWaitLongForABotTheServerPlays_PlaysThoseOnUntilAPersonMustDecide()
    {
        // Arrange - games left long, the first seat to decide: a bot's; a person's; a bot's, saved as the second's,
        // which is a person's; a bot's while a seat is open; unsummarized; of a ruleset retired; one changed just
        // now; and one its rules no longer replay, left as it is (the user's report of 2026-11-20: games days old
        // waiting for bots)
        InMemoryGameStore store = new();
        GameService service = this.Service(GameServiceSettings.Default, store);
        DateTimeOffset longAgo = this._time.Now - TimeSpan.FromMinutes(1);
        HumanSeat ada = new("hash", new PlayerId("ada"));
        BotSeat bot = new(FirstChoiceBot.BotId);
        GameRecord[] games =
        [
            Waiting("due", "ada", longAgo) with { Controllers = [bot, ada], Deciding = First },
            Waiting("person", "ada", longAgo) with { Controllers = [ada, bot], Deciding = First },
            Waiting("stale", "ada", longAgo) with { Controllers = [ada, bot], Deciding = Second },
            Waiting("open", "ada", longAgo) with { Controllers = [bot, new OpenSeat()], Deciding = First },
            Waiting("unsummarized", "ada", longAgo) with { Controllers = [bot, ada], Deciding = null },
            Waiting("retired", "ada", longAgo) with
            {
                Controllers = [bot, ada],
                Deciding = First,
                RulesetId = "retired",
            },
            Waiting("recent", "ada", this._time.Now) with { Controllers = [bot, ada], Deciding = First },
            // bots alone, as "Just watch" seats them: no one waits on them, so they play only at a watcher's pace
            Waiting("watched", "ada", longAgo) with { Controllers = [bot, bot], Deciding = First },
            Waiting("broken", "ada", longAgo) with
            {
                Controllers = [bot, ada],
                Deciding = First,
                Actions = [new PassAction(Second).Describe()],
            },
        ];
        foreach (GameRecord game in games)
        {
            await store.Add(game, this._cancellation);
        }

        // Act
        int moved = await service.PlayIdleBots(TimeSpan.FromSeconds(15), this._cancellation);

        // Assert - the bot passed, and Ada is to decide
        ImmutableList<GameRecord> kept = await store.List(this._cancellation);
        Assert.Equal(
            (1, "broken:1:0,due:1:1,open:0:0,person:0:0,recent:0:0,retired:0:0,stale:0:1,unsummarized:0:0,watched:0:0"),
            (
                moved,
                string.Join(
                    ",",
                    kept.OrderBy(game => game.Id.Value, StringComparer.Ordinal)
                        .Select(game => $"{game.Id.Value}:{game.Actions.Count}:{game.Deciding?.Value ?? 0}")
                )
            )
        );
    }

    /// <summary>A game of <see cref="TinyRules"/> not over, its first seat a signed-in player's.</summary>
    private static GameRecord Waiting(string id, string player, DateTimeOffset changed) =>
        new(
            new GameId(id),
            TinyRules.RulesetId,
            [new HumanSeat("hash", new PlayerId(player)), new OpenSeat()],
            [],
            1
        )
        {
            IsOver = false,
            Deciding = First,
            LastChanged = changed,
        };

    [Fact]
    public async Task Create_WhenAnOutsideBotNamedWaitsForInvitations_KeepsItsSeatAndWaits()
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);

        // Act
        GameId id = await this._service.Create(TinyRules.RulesetId, [Outside(bot), Bot], this._cancellation);

        // Assert
        GameRecord record = (await this._service.Get(id, this._cancellation)).Record;
        Assert.Equal<(SeatController, bool)>(
            (new InvitedSeat(bot) { IsNamed = true }, true),
            (record.Controllers[0], record.IsWaiting)
        );
    }

    [Fact]
    public async Task FillOpenSeats_WhenAnOutsideBotNamedHasNotTakenItsSeat_SeatsOneOfOursAndTheGameBegins()
    {
        // Arrange - the user's spec of 2026-12-09, point 5: a named bot that does not accept, the creator may choose
        // other bots
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Outside(bot)], this._cancellation);
        string token = await this._service.Claim(id, First, this._cancellation);
        _ = await this._service.Get(id, this._cancellation);
        this._time.Pass(GameServiceSettings.DefaultFillWait);

        // Act
        GameSnapshot filled = await this._service.FillOpenSeats(id, token, this._cancellation);

        // Assert
        Assert.Equal<(SeatController, bool)>(
            (new BotSeat(FirstChoiceBot.BotId), false),
            (filled.Record.Controllers[1], filled.Record.IsWaiting)
        );
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Create_WhenAnOutsideBotNamedIsNotWaitingOrNoBot_ThrowsOutsideBotUnavailableException(
        bool isBot,
        bool arrives
    )
    {
        // Arrange
        PlayerId named = isBot ? await this.OutsideBot("Deep") : new PlayerId("ada");
        if (arrives)
        {
            await this.Arrive(named);
        }

        // Act
        Task<GameId> creating = this._service.Create(TinyRules.RulesetId, [Outside(named), Bot], this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<OutsideBotUnavailableException>(() => creating);
    }

    [Fact]
    public async Task Create_WhenAnOutsideBotNamedHasNotAskedForAMinute_ThrowsOutsideBotUnavailableException()
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        this._time.Pass(OutsideBotLobby.AvailableFor + FiveSeconds);

        // Act
        Task<GameId> creating = this._service.Create(TinyRules.RulesetId, [Outside(bot), Bot], this._cancellation);

        // Assert - refused as a conflict, for the creator to choose again
        OutsideBotUnavailableException refused =
            await Assert.ThrowsAsync<OutsideBotUnavailableException>(() => creating);
        Assert.Equal(GameRequestFailure.Conflict, refused.Failure);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Create_WhenAnyOutsideBotIsAsked_InvitesOneWaitingElseSeatsAServerBot(bool isWaiting)
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        if (isWaiting)
        {
            await this.Arrive(bot);
        }

        // Act
        GameId id = await this._service.Create(
            TinyRules.RulesetId,
            [new SeatPlan(SeatPlan.AnyOutsideBot), SeatPlan.Open],
            this._cancellation
        );

        // Assert
        SeatController seated = (await this._service.Get(id, this._cancellation)).Record.Controllers[0];
        Assert.Equal(isWaiting ? new InvitedSeat(bot) : new BotSeat(FirstChoiceBot.BotId), seated);
    }

    [Fact]
    public async Task Create_WhenAnyOutsideBotIsAskedAndNoBotIsLeft_LeavesTheSeatOpen()
    {
        // Arrange - no outside bot waiting, and the server's only bot seated by the first seat asked

        // Act
        GameId id = await this._service.Create(
            TinyRules.RulesetId,
            [new SeatPlan(SeatPlan.AnyOutsideBot), new SeatPlan(SeatPlan.AnyOutsideBot)],
            this._cancellation
        );

        // Assert
        SeatController seated = (await this._service.Get(id, this._cancellation)).Record.Controllers[1];
        Assert.Equal(new OpenSeat(), seated);
    }

    [Fact]
    public async Task Create_WhenOneOutsideBotIsNamedTwice_ThrowsInvalidGameSetupException()
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);

        // Act
        Task<GameId> creating =
            this._service.Create(TinyRules.RulesetId, [Outside(bot), Outside(bot)], this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<InvalidGameSetupException>(() => creating);
    }

    [Fact]
    public async Task Invitations_WhenABotIsInvited_ListsItsSeatsAndKeepsItAvailable()
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        GameId id = await this._service.Create(TinyRules.RulesetId, [Bot, Outside(bot)], this._cancellation);
        this._time.Pass(OutsideBotLobby.AvailableFor);

        // Act
        ImmutableList<Invitation>? invitations =
            await this._service.Invitations(bot, OutsideBotLobby.LongestWait, this._cancellation);

        // Assert
        Assert.Equal([new Invitation(id, Second, TinyRules.RulesetId)], invitations);
        this._time.Pass(FiveSeconds);
        Assert.True(this._lobby.IsAvailable(bot));
    }

    [Fact]
    public async Task WaitingBots_WhenSomeAreWaiting_ListsThemByNameWithTheirOwners()
    {
        // Arrange - Rook and Deep waiting, Idle registered but never come
        await this._players.Add(new Player(new PlayerId("owner"), "Ada", []), this._cancellation);
        PlayerId rook = await this.OutsideBot("Rook");
        PlayerId deep = await this.OutsideBot("Deep");
        _ = await this.OutsideBot("Idle");
        await this.Arrive(rook);
        _ = await this._service.Invitations(deep, TimeSpan.Zero, ["grand-legions"], this._cancellation);

        // Act
        ImmutableList<(Player Bot, string Owner, ImmutableHashSet<string> Games)> waiting =
            await this._service.WaitingBots(this._cancellation);

        // Assert
        Assert.Equal(
            [(deep, "Deep", "Ada", "grand-legions"), (rook, "Rook", "Ada", string.Empty)],
            waiting.Select(one => (one.Bot.Id, one.Bot.Name, one.Owner, string.Join(',', one.Games)))
        );
    }

    [Theory]
    [InlineData("", true)]
    [InlineData(TinyRules.RulesetId, true)]
    [InlineData("grand-legions", false)]
    public async Task Create_WhenAnyOutsideBotIsAsked_InvitesOneOnlyIfItPlaysTheGame(string games, bool isInvited)
    {
        // Arrange - the user, 2026-12-12: "there isn't any way to tell the system which games a bot plays"
        PlayerId bot = await this.OutsideBot("Deep");
        _ = await this._service.Invitations(
            bot,
            TimeSpan.Zero,
            [.. games.Split(',', StringSplitOptions.RemoveEmptyEntries)],
            this._cancellation
        );

        // Act
        GameId id = await this._service.Create(
            TinyRules.RulesetId,
            [new SeatPlan(SeatPlan.AnyOutsideBot), SeatPlan.Open],
            this._cancellation
        );

        // Assert
        SeatController seated = (await this._service.Get(id, this._cancellation)).Record.Controllers[0];
        Assert.Equal(isInvited ? new InvitedSeat(bot) : new BotSeat(FirstChoiceBot.BotId), seated);
    }

    [Fact]
    public async Task Create_WhenAnOutsideBotNamedPlaysOtherGamesOnly_ThrowsOutsideBotUnavailableException()
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        _ = await this._service.Invitations(bot, TimeSpan.Zero, ["grand-legions"], this._cancellation);

        // Act
        Task<GameId> creating = this._service.Create(TinyRules.RulesetId, [Outside(bot), Bot], this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<OutsideBotUnavailableException>(() => creating);
    }

    [Fact]
    public async Task WaitingBots_WhenTheirOwnerIsGone_NamesThemADeletedPlayersBots()
    {
        // Arrange - no player "owner" known
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);

        // Act
        ImmutableList<(Player Bot, string Owner, ImmutableHashSet<string> Games)> waiting =
            await this._service.WaitingBots(this._cancellation);

        // Assert
        Assert.Equal([PlayerService.Deleted], waiting.Select(one => one.Owner));
    }

    [Fact]
    public async Task Invitations_WhenTheBotHasClaimedItsSeat_ListsItNoMore()
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        GameId id = await this._service.Create(TinyRules.RulesetId, [Outside(bot), Bot], this._cancellation);
        _ = await this._service.Claim(id, First, bot, "Deep", true, this._cancellation);
        this._time.Pass(OutsideBotLobby.ShortestGap);

        // Act
        ImmutableList<Invitation>? invitations =
            await this._service.Invitations(bot, TimeSpan.Zero, this._cancellation);

        // Assert
        Assert.Equal(0, invitations?.Count);
    }

    [Fact]
    public async Task Invitations_WhenTheHostHasRestarted_ReadsThemBackFromTheGames()
    {
        // Arrange - a game kept, inviting the bot, and a host started afresh, its lobby empty
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        InMemoryGameStore store = new();
        GameId id = await this.Service(GameServiceSettings.Default, store)
            .Create(TinyRules.RulesetId, [Bot, Outside(bot)], this._cancellation);
        GameService restarted =
            this.Service(GameServiceSettings.Default, store, lobby: new OutsideBotLobby(this._time));

        // Act
        ImmutableList<Invitation>? invitations =
            await restarted.Invitations(bot, TimeSpan.Zero, this._cancellation);

        // Assert
        Assert.Equal([new Invitation(id, Second, TinyRules.RulesetId)], invitations);
    }

    [Fact]
    public async Task Claim_WhenTheBotInvitedClaimsItsSeat_TakesItAsAnAiAndTheGameBegins()
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        GameId id = await this._service.Create(TinyRules.RulesetId, [Outside(bot), Bot], this._cancellation);

        // Act
        _ = await this._service.Claim(id, First, bot, "Deep", true, this._cancellation);

        // Assert
        GameRecord record = (await this._service.Get(id, this._cancellation)).Record;
        HumanSeat seat = (HumanSeat)record.Controllers[0];
        Assert.Equal<(PlayerId?, bool, bool)>((bot, true, false), (seat.Claimant, seat.IsAi, record.IsWaiting));
    }

    [Fact]
    public async Task Claim_WhenAnotherClaimsASeatKeptForABot_ThrowsSeatUnavailableException()
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        GameId id = await this._service.Create(TinyRules.RulesetId, [Outside(bot), Bot], this._cancellation);

        // Act
        Task<string> claiming = this._service.Claim(id, First, new PlayerId("ada"), null, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<SeatUnavailableException>(() => claiming);
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(false, true, 1)]
    [InlineData(true, true, 0)]
    public async Task ReplaceUnanswered_WhenABotPickedAtRandomHasNotClaimedItsSeat_GivesItToAServerBotOnceItHasWaited(
        bool isNamed,
        bool hasWaited,
        int expected
    )
    {
        // Arrange - the user, 2026-12-12: a random bot that does not answer is replaced at once; a named one is left
        // for the creator to choose what to do
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        SeatPlan plan = isNamed ? Outside(bot) : new SeatPlan(SeatPlan.AnyOutsideBot);
        GameId id = await this._service.Create(TinyRules.RulesetId, [plan, SeatPlan.Open], this._cancellation);
        this._time.Pass(hasWaited ? GameService.InvitationWait + FiveSeconds : FiveSeconds);

        // Act
        int replaced = await this._service.ReplaceUnanswered(GameService.InvitationWait, this._cancellation);

        // Assert - the bot replaced struck for leaving its invitation unanswered, in a game it was invited to at random
        SeatController seated = (await this._service.Get(id, this._cancellation)).Record.Controllers[0];
        Assert.Equal<(int, SeatController, int)>(
            (expected, expected == 1 ? new BotSeat(FirstChoiceBot.BotId) : new InvitedSeat(bot) { IsNamed = isNamed },
                expected),
            (replaced, seated, (await this.ConductOf(bot)).ByChance)
        );
    }

    [Fact]
    public async Task Create_WhenAnyOutsideBotIsAsked_NeverInvitesABotBenchedForMisbehaving()
    {
        // Arrange - the user's spec of 2026-12-10, point 9: taken out of random selection, still to be picked by name
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        await this._players.KeepConduct(bot, BotConduct.Clean with { IsBenched = true }, this._cancellation);

        // Act
        GameId id = await this._service.Create(
            TinyRules.RulesetId,
            [new SeatPlan(SeatPlan.AnyOutsideBot), Outside(bot)],
            this._cancellation
        );

        // Assert
        GameRecord record = (await this._service.Get(id, this._cancellation)).Record;
        Assert.Equal(
            (new BotSeat(FirstChoiceBot.BotId), new InvitedSeat(bot) { IsNamed = true }),
            (record.Controllers[0], record.Controllers[1])
        );
    }

    [Fact]
    public async Task FillOpenSeats_WhenAnInvitedBotIsReplaced_WithdrawsItsInvitationAndStrikesIt()
    {
        // Arrange
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Outside(bot)], this._cancellation);
        string token = await this._service.Claim(id, First, this._cancellation);
        _ = await this._service.Get(id, this._cancellation);
        this._time.Pass(GameServiceSettings.DefaultFillWait);

        // Act
        _ = await this._service.FillOpenSeats(id, token, this._cancellation);

        // Assert - struck in a game it was picked for by name
        this._time.Pass(OutsideBotLobby.ShortestGap);
        ImmutableList<Invitation>? invitations =
            await this._service.Invitations(bot, TimeSpan.Zero, this._cancellation);
        BotConduct conduct = await this.ConductOf(bot);
        Assert.Equal(
            (0, 1, 0, "Unanswered"),
            (invitations?.Count, conduct.ByName, conduct.ByChance, conduct.Events[0].Kind)
        );
    }

    [Fact]
    public async Task FillOpenSeats_WhenNoBotIsLeftForAnInvitedSeat_LeavesItsBotInvitedAndUnstruck()
    {
        // Arrange - no server bot at all
        GameService service = this.Service(GameServiceSettings.Default, bots: []);
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        GameId id = await service.Create(TinyRules.RulesetId, [SeatPlan.Open, Outside(bot)], this._cancellation);
        string token = await service.Claim(id, First, this._cancellation);
        _ = await service.Get(id, this._cancellation);
        this._time.Pass(GameServiceSettings.DefaultFillWait);

        // Act
        GameSnapshot filled = await service.FillOpenSeats(id, token, this._cancellation);

        // Assert
        Assert.Equal<(SeatController, int)>(
            (new InvitedSeat(bot) { IsNamed = true }, 0),
            (filled.Record.Controllers[1], (await this.ConductOf(bot)).Strikes)
        );
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Submit_WhenAnOutsideBotTriesIllegalMoves_StrikesItOnceAGame(bool isBot, int strikes)
    {
        // Arrange - a person trying the same is not struck
        PlayerId player = isBot ? await this.OutsideBot("Deep") : new PlayerId("ada");
        if (!isBot)
        {
            await this._players.Add(new Player(player, "Ada", []), this._cancellation);
        }

        await this.Arrive(player);
        GameId id = await this._service.Create(
            TinyRules.RulesetId,
            [isBot ? Outside(player) : SeatPlan.Open, Bot],
            this._cancellation
        );
        string token = await this._service.Claim(id, First, player, null, true, this._cancellation);
        ActionDescriptor illegal = new PassAwayAction(First).Describe();

        // Act - twice
        _ = await Assert.ThrowsAsync<IllegalActionException>(() =>
            this._service.Submit(id, token, illegal, this._cancellation)
        );
        _ = await Assert.ThrowsAsync<IllegalActionException>(() =>
            this._service.Submit(id, token, illegal, this._cancellation)
        );

        // Assert
        Assert.Equal(strikes, (await this.ConductOf(player)).Strikes);
    }

    [Theory]
    [InlineData("outside bot")]
    [InlineData("player")]
    [InlineData("player since gone")]
    [InlineData("guest")]
    public async Task Submit_WhenTheLastMoveIsSentAgain_RefusesItAsAlreadyTakenAndStrikesNoOne(string who)
    {
        // Arrange - the user, 2026-12-12: on a slow host, a move sent again, its answer lost, was refused as "not
        // allowed now"; retries of a move one was allowed to make "shouldn't be punished"; a retry should be refused,
        // but not counted as a strike
        PlayerId? player = who switch
        {
            "outside bot" => await this.OutsideBot("Deep"),
            "guest" => null,
            _ => new PlayerId("ada"),
        };
        if (who == "player")
        {
            await this._players.Add(new Player(player!.Value, "Ada", []), this._cancellation);
        }

        if (who == "outside bot")
        {
            await this.Arrive(player!.Value);
        }

        GameId id = await this._service.Create(
            TinyRules.RulesetId,
            [who == "outside bot" ? Outside(player!.Value) : SeatPlan.Open, SeatPlan.Open],
            this._cancellation
        );
        string token = await this._service.Claim(id, First, player, null, who == "outside bot", this._cancellation);
        _ = await this._service.Claim(id, Second, this._cancellation);
        GameSnapshot played = await this._service.Submit(id, token, Pass(First), this._cancellation);

        // Act - sent again, as often as a bot may, the second seat now to decide
        ImmutableList<GameRequestFailure> refusals = [];
        for (int sent = 0; sent < OutsideBotLobby.MostRetries; sent++)
        {
            ActionAlreadyTakenException refused = await Assert.ThrowsAsync<ActionAlreadyTakenException>(() =>
                this._service.Submit(id, token, Pass(First), this._cancellation)
            );
            refusals = refusals.Add(refused.Failure);
        }

        // Assert - the move taken once, each retry refused as a conflict, and no strike
        GameSnapshot again = await this._service.Get(id, this._cancellation);
        int strikes = who is "outside bot" or "player" ? (await this.ConductOf(player!.Value)).Strikes : 0;
        Assert.Equal(
            (played.Record.Version, played.Record.Actions.Count, OutsideBotLobby.MostRetries, 0),
            (
                again.Record.Version,
                again.Record.Actions.Count,
                refusals.Count(failure => failure == GameRequestFailure.Conflict),
                strikes
            )
        );
    }

    [Fact]
    public async Task Submit_WhenAnOutsideBotSendsItsLastMoveAgainTooOften_RefusesIt()
    {
        // Arrange - not "going completely insane with retries" (the user, 2026-12-12)
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        GameId id = await this._service.Create(TinyRules.RulesetId, [Outside(bot), SeatPlan.Open], this._cancellation);
        string token = await this._service.Claim(id, First, bot, null, true, this._cancellation);
        _ = await this._service.Claim(id, Second, this._cancellation);
        _ = await this._service.Submit(id, token, Pass(First), this._cancellation);
        for (int sent = 0; sent < OutsideBotLobby.MostRetries; sent++)
        {
            _ = await Assert.ThrowsAsync<ActionAlreadyTakenException>(() =>
                this._service.Submit(id, token, Pass(First), this._cancellation)
            );
        }

        // Act
        Task<GameSnapshot> once = this._service.Submit(id, token, Pass(First), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NotYourTurnException>(() => once);
    }

    [Theory]
    [InlineData("another of the seat's actions")]
    [InlineData("a person's seat, by another's token")]
    [InlineData("a server bot's seat")]
    public async Task Submit_WhenWhatIsSentIsNotTheSeatsLastMoveFromItsHolder_RefusesIt(string what)
    {
        // Arrange - only the holder of the seat, sending its last move exactly, is answered as for a retry
        GameId id = await this._service.Create(
            TinyRules.RulesetId,
            [SeatPlan.Open, what == "a server bot's seat" ? Bot : SeatPlan.Open],
            this._cancellation
        );
        string first = await this._service.Claim(id, First, this._cancellation);
        string? second = what == "a server bot's seat"
            ? null
            : await this._service.Claim(id, Second, this._cancellation);
        _ = await this._service.Submit(id, first, Pass(First), this._cancellation);
        if (second is not null && what != "another of the seat's actions")
        {
            _ = await this._service.Submit(id, second, Pass(Second), this._cancellation);
        }

        // Act - the first seat's own other action, while the second decides; or the second's pass, by the first
        Task<GameSnapshot> sending = what == "another of the seat's actions"
            ? this._service.Submit(id, first, new PassAwayAction(First).Describe(), this._cancellation)
            : this._service.Submit(id, first, Pass(Second), this._cancellation);

        // Assert - refused as it would have been before
        Exception refused = await Assert.ThrowsAnyAsync<Exception>(() => sending);
        Assert.Equal(
            what == "another of the seat's actions" ? typeof(IllegalActionException) : typeof(NotYourTurnException),
            refused.GetType()
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReplaceAway_WhenAPersonSignedInGoesSilent_StrikesNoOne(bool isKnown)
    {
        // Arrange - a person known, or one since gone; only outside bots take strikes
        PlayerId bea = new("bea");
        if (isKnown)
        {
            await this._players.Add(new Player(bea, "Bea", []), this._cancellation);
        }

        GameId id =
            await this._paced.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        string ada = await this._paced.Claim(id, Second, new PlayerId("ada"), null, this._cancellation);
        _ = await this._paced.Claim(id, First, bea, null, this._cancellation);
        _ = await this._paced.Get(id, this._cancellation);
        this._time.Pass(Grace);

        // Act
        GameSnapshot replaced = await this._paced.ReplaceAway(id, ada, this._cancellation);

        // Assert
        Assert.Equal<(SeatController, BotConduct?)>(
            (new BotSeat(FirstChoiceBot.BotId), isKnown ? BotConduct.Clean : null),
            (replaced.Record.Controllers[0], (await this._players.ById(bea, this._cancellation))?.Conduct)
        );
    }

    [Fact]
    public async Task Submit_WhenAPlayerSinceGoneTriesAnIllegalMove_StrikesNoOne()
    {
        // Arrange - "ghost" signed in to claim the seat, and is no longer known
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        string token = await this._service.Claim(id, First, new PlayerId("ghost"), null, this._cancellation);

        // Act
        Task<GameSnapshot> submitting =
            this._service.Submit(id, token, new PassAwayAction(First).Describe(), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<IllegalActionException>(() => submitting);
        Assert.Null(await this._players.ById(new PlayerId("ghost"), this._cancellation));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Submit_WhenAGuestOrNoOneTriesAMoveNotAllowed_StrikesNoOne(bool isSeated, bool isMalformed)
    {
        // Arrange - a guest's seat has no player to strike; a token holding no seat, no seat at all
        PlayerId bot = await this.OutsideBot("Deep");
        GameId id = await this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, Bot], this._cancellation);
        string token = isSeated ? await this._service.Claim(id, First, this._cancellation) : "nobody";
        ActionDescriptor move = isMalformed
            ? new ActionDescriptor("nonsense", ImmutableSortedDictionary<string, string>.Empty)
            : new PassAwayAction(First).Describe();

        // Act
        Exception refused =
            await Assert.ThrowsAnyAsync<Exception>(() => this._service.Submit(id, token, move, this._cancellation));

        // Assert
        Assert.Equal(
            (isMalformed ? typeof(MalformedActionException) : typeof(IllegalActionException), 0),
            (refused.GetType(), (await this.ConductOf(bot)).Strikes)
        );
    }

    [Fact]
    public async Task Invitations_WhenRefusedRefusalsPerStrikeTimes_StrikesTheBotForAskingTooEagerly()
    {
        // Arrange - the first ask answered; each after it, without waiting, too soon
        PlayerId bot = await this.OutsideBot("Deep");
        await this.Arrive(bot);
        for (int refusal = 1; refusal < BotConductSettings.Default.RefusalsPerStrike; refusal++)
        {
            _ = await this._service.Invitations(bot, TimeSpan.Zero, this._cancellation);
        }

        int before = (await this.ConductOf(bot)).Strikes;

        // Act
        ImmutableList<Invitation>? refused = await this._service.Invitations(bot, TimeSpan.Zero, this._cancellation);

        // Assert
        Assert.Equal<(ImmutableList<Invitation>?, int, int)>(
            (null, 0, 1),
            (refused, before, (await this.ConductOf(bot)).Strikes)
        );
    }

    /// <summary>How the outside bot <paramref name="bot"/> has behaved, as kept.</summary>
    private async Task<BotConduct> ConductOf(PlayerId bot) =>
        (await this._players.ById(bot, this._cancellation))!.Conduct;

    /// <summary>The outside bot asks for its invitations, without waiting: it is available.</summary>
    private async Task Arrive(PlayerId bot) => _ = await this._lobby.Wait(bot, TimeSpan.Zero, this._cancellation);

    /// <summary>The plan naming the outside bot <paramref name="bot"/>.</summary>
    private static SeatPlan Outside(PlayerId bot) => new(SeatPlan.OutsideBot(bot.Value));

    /// <summary>A new outside bot, registered by the player "owner", by <paramref name="name"/>.</summary>
    private async Task<PlayerId> OutsideBot(string name)
    {
        PlayerId bot = PlayerId.New();
        await this._players.Add(new Player(bot, name, []) { Owner = new PlayerId("owner") }, this._cancellation);
        return bot;
    }

    private GameService Service(
        GameServiceSettings settings,
        InMemoryGameStore? store = null,
        ImmutableList<IBotPlaying>? bots = null,
        bool isDealt = false,
        bool hasFaceOff = false,
        bool isDraftable = true,
        Func<GameState, GameState>? filled = null,
        BoardSize? sizable = null,
        bool mayPromoteAtSide = false,
        bool offersScenarios = true,
        bool hasDice = false,
        int? idleRounds = null,
        int? startRows = null,
        int faceOffFrom = 0,
        int? budgetLimit = null,
        OutsideBotLobby? lobby = null,
        int? recommended = null,
        int? startingPoints = null
    ) =>
        new(
            new RulesetCatalog(
                [
                    new TinyRules(GameLength, isDealt, hasFaceOff: hasFaceOff)
                    {
                        DraftBudgetLimit = budgetLimit,
                        DraftBudget = recommended,
                        RecommendedStartingPoints = startingPoints,
                        FaceOffFrom = faceOffFrom,
                        IsDraftable = isDealt && isDraftable,
                        Filled = filled,
                        SizableBoard = sizable,
                        MayPromoteAtSide = mayPromoteAtSide,
                        HasDice = hasDice,
                        IdleRounds = idleRounds,
                        StartRows = startRows,
                    },
                    new RollingRules(GameLength),
                ]
            ),
            new BotCatalog(bots ?? [new FirstChoiceBot()]),
            offersScenarios ? Scenarios() : ScenarioCatalog.None,
            store ?? new InMemoryGameStore(),
            this._notifier,
            new LoadedDice(4),
            new DecisionClock(this._time),
            settings,
            this._players,
            this._gate,
            lobby ?? this._lobby
        );

    private Task<GameId> CreateSecondFirst() =>
        this._service.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], SecondFirst, this._cancellation);

    private static ScenarioCatalog Scenarios() =>
        new(
            [
                new Scenario(TinyRules.RulesetId, "Second first", "The second seat starts.")
                {
                    Id = SecondFirst,
                    Turn = "Seat 1",
                },
                new Scenario(RollingRules.RulesetId, "Rolling", "Another ruleset's.") { Id = Rolling },
            ]
        );
}
