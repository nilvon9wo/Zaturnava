using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Bots;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Reports;
using Net.NowhereAtAll.Zaturnava.Application.Rulesets;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Persistence.InMemory;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Reports;

/// <summary>Bug reports about a game of <see cref="TinyRules"/>: two seats, Ada's and Bea's.</summary>
public sealed class BugReportServiceTest
{
    private static readonly SeatId First = new(0);
    private static readonly SeatId Second = new(1);
    private static readonly BugReportSeen Seen = new(3, 4, 5);

    private readonly SteppedTime _time = new();
    private readonly InMemoryBugReportStore _store = new();
    private readonly InMemoryGameStore _gameStore = new();
    private readonly GameService _games;
    private readonly BugReportService _reports;
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    public BugReportServiceTest()
    {
        DecisionClock clock = new(this._time);
        this._games = new GameService(
            new RulesetCatalog([new TinyRules(6)]),
            new BotCatalog([new FirstChoiceBot()]),
            ScenarioCatalog.None,
            this._gameStore,
            new RecordingNotifier(),
            new LoadedDice(4),
            clock,
            GameServiceSettings.Default,
            new InMemoryPlayerStore(),
            new GameGate(),
            new OutsideBotLobby(this._time)
        );
        this._reports = new BugReportService(this._games, this._store, clock);
    }

    [Fact]
    public async Task ReportShortages_WhenAGradeHasFewerThanThreeBots_ReportsItOnceFromTheLobby()
    {
        // Arrange - three easy bots, two hard, of which one only paid for, and one medium that plays another game
        // (the user, 2026-12-04: a bug report "if it ever happens that we have less than 3 hard bots, 3 medium bots,
        // and/or 3 easy bots")
        ImmutableList<BotProfile> bots =
        [
            Rated("a", BotGrade.Easy, BotGrade.Easy),
            Rated("b", BotGrade.Easy, BotGrade.Easy),
            Rated("c", BotGrade.Easy, BotGrade.Easy),
            Rated("d", BotGrade.Hard, BotGrade.Hard),
            Rated("e", BotGrade.Hard, BotGrade.Hard) with { IsPaid = true },
            Rated("f", BotGrade.Medium, BotGrade.Medium) with { Rulesets = ["other"] },
        ];
        _ = await this._reports.Report(BugReportService.Lobby, new PlayerId("ada"), "Hello", Seen, this._cancellation);

        // Act
        BugReport? first = await this._reports.ReportShortages(["tiny"], bots, this._cancellation);
        BugReport? again = await this._reports.ReportShortages(["tiny"], bots, this._cancellation);

        // Assert
        Assert.Equal(
            (
                "Bots not offered as they should be (fewer than 3 of a grade, so a game cannot seat that many of "
                    + "it; or built for a grade they are not rated at): tiny: 0 Medium; tiny: 1 Hard",
                BugReportService.Server,
                BugReportService.Lobby,
                true,
                2
            ),
            (
                first?.Description,
                first?.Reporter,
                first?.Game,
                again is null,
                (await this._reports.All(this._cancellation)).Count
            )
        );
    }

    [Fact]
    public async Task ReportShortages_WhenEveryGradeHasThreeBots_ReportsNothing()
    {
        // Arrange
        ImmutableList<BotProfile> bots =
        [
            .. new[] { BotGrade.Easy, BotGrade.Medium, BotGrade.Hard }.SelectMany(grade =>
                Enumerable.Range(0, 3).Select(each => Rated($"{grade}-{each}", grade, grade))
            ),
        ];

        // Act
        BugReport? report = await this._reports.ReportShortages(["tiny"], bots, this._cancellation);

        // Assert
        Assert.Null(report);
    }

    [Fact]
    public void Shortages_WhenBotsAreRatedThere_CountsThemAsRatedAndNamesEachBuiltForAGradeItIsNotRatedAt()
    {
        // Arrange - rated at tiny: a built hard and rated hard, b built hard but rated medium, c built medium but rated
        // hard, d built easy and rated easy; e built hard, not rated there, so medium until it is (the user,
        // 2026-12-04: "It's not enough that a hard bot is built for hard, but also it must be tested as hard and rated
        // as hard"; "Bots not 'built for' a particular grade can be any grade")
        ImmutableList<BotProfile> bots =
        [
            Rated("a", BotGrade.Hard, BotGrade.Hard),
            Rated("b", BotGrade.Hard, BotGrade.Medium),
            Rated("c", BotGrade.Medium, BotGrade.Hard),
            Rated("d", BotGrade.Easy, BotGrade.Easy),
            Bot("e", BotGrade.Hard),
        ];

        // Act
        ImmutableList<string> shortages = BugReportService.Shortages(["tiny"], bots);

        // Assert
        Assert.Equal(
            "tiny: 1 Easy; tiny: 2 Medium; tiny: 2 Hard; tiny: b built Hard, rated Medium",
            string.Join("; ", shortages)
        );
    }

    private static BotProfile Bot(string id, BotGrade grade) => new(id, id, id, UsesAi: false) { Grade = grade };

    private static BotProfile Rated(string id, BotGrade built, BotGrade rated) =>
        Bot(id, built) with
        {
            Ratings = ImmutableDictionary<string, int>.Empty.Add("tiny", 1500),
            Graded = ImmutableDictionary<string, BotGrade>.Empty.Add("tiny", rated),
        };

    [Theory]
    [InlineData("bea", 1)]
    [InlineData("cy", null)]
    public async Task Report_WhenAPlayerReports_KeepsWhatTheySayWithTheGameAsItStandsAndTheirSeatIfAny(
        string reporter,
        int? seat
    )
    {
        // Arrange - Ada at the first seat, Bea at the second; Cy only watching
        GameId id = await this.Seated();
        GameRecord record = (await this._games.Get(id, this._cancellation)).Record;

        // Act
        BugReport report = await this._reports.Report(
            id,
            new PlayerId(reporter),
            "  The Guard is outside!  ",
            Seen,
            this._cancellation
        );

        // Assert
        Assert.Equal(
            (
                "The Guard is outside!",
                record.Version,
                record.Actions.Count,
                First,
                false,
                seat is { } held ? new SeatId(held) : null,
                Seen,
                this._time.GetUtcNow(),
                1
            ),
            (
                report.Description,
                report.Version,
                report.Actions,
                report.Deciding,
                report.IsOver,
                report.Seat,
                report.Seen,
                report.At,
                (await this._store.All(this._cancellation)).Count(kept => kept == report)
            )
        );
    }

    [Fact]
    public async Task Report_WhenItSaysTooMuch_ThrowsInvalidBugReportExceptionAndKeepsNothing()
    {
        // Arrange
        GameId id = await this.Seated();
        string words = new('x', BugReportService.MaximumLength + 1);

        // Act
        Task reporting = this._reports.Report(id, new PlayerId("ada"), words, Seen, this._cancellation);

        // Assert
        InvalidBugReportException exception = await Assert.ThrowsAsync<InvalidBugReportException>(() => reporting);
        Assert.Equal(
            (GameRequestFailure.Invalid, 0),
            (exception.Failure, (await this._store.All(this._cancellation)).Count)
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Find_WhenAskedByIdOrByOneNeverGiven_IsThatReportOrNone(bool isKnown)
    {
        // Arrange
        GameId id = await this.Seated();
        BugReport report = await this._reports.Report(id, new PlayerId("ada"), "Odd.", Seen, this._cancellation);

        // Act
        BugReport? found = await this._reports.Find(isKnown ? report.Id : "never", this._cancellation);

        // Assert
        Assert.Equal(isKnown ? report : null, found);
    }

    [Fact]
    public async Task Report_WhenSentFromTheLobby_KeepsWhatTheySayOfNoGame()
    {
        // Arrange - no game at all (the user's report of 2026-11-29, #441)
        PlayerId ada = new("ada");

        // Act
        BugReport report =
            await this._reports.Report(BugReportService.Lobby, ada, " The setup forgot me. ", Seen, this._cancellation);

        // Assert
        Assert.Equal(
            (
                new BugReport(report.Id, ada, BugReportService.Lobby, "", 0, 0, "The setup forgot me.", report.At),
                this._time.GetUtcNow(),
                1
            ),
            (report, report.At, (await this._store.All(this._cancellation)).Count)
        );
    }

    [Fact]
    public async Task Report_WhenTheGameIsUnknown_ThrowsGameNotFoundException()
    {
        // Arrange - nothing beyond the service

        // Act
        Task reporting =
            this._reports.Report(new GameId("missing"), new PlayerId("ada"), "Gone?", Seen, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<GameNotFoundException>(() => reporting);
    }

    [Theory]
    [InlineData(10, false, 0)]
    [InlineData(61, false, 1)]
    [InlineData(0, true, 1)]
    public async Task ReportLateness_WhenABotWasLate_ReportsItOnceTheGameIsOverOrHasGoneOnAnHour(
        int minutes,
        bool isOver,
        int expected
    )
    {
        // Arrange - the user, 2027-01-01: a high priority report of bots late to move "at the end of the game ...
        // In case the game doesn't end, the bug report might be made earlier (perhaps after ... an hour"). A game
        // going on, or ended, a bot in it late once of twice, so many minutes ago
        GameId id = isOver ? await this.Ended() : await this.Seated();
        Lateness lateness = new();
        Decided quick = new(
            id,
            "slow",
            TimeSpan.FromSeconds(3),
            TimeSpan.FromSeconds(30),
            true,
            TimeSpan.Zero,
            0,
            this._time.Now
        );
        lateness.Record(quick with { Took = TimeSpan.FromSeconds(41), IsStopped = true });
        lateness.Record(quick);
        lateness.Record(quick with { Game = new GameId("gone"), IsAnswered = false }); // let go, the rest reported
        this._time.Pass(TimeSpan.FromMinutes(minutes));

        // Act
        ImmutableList<BugReport> made = await this._reports.ReportLateness(lateness, this._cancellation);

        // Assert - by the server, saying which bot, how often, how long; then no longer kept
        Assert.Equal(expected, made.Count);
        if (expected == 1)
        {
            Assert.Equal(
                (BugReportService.Server, id, true, false),
                (made[0].Reporter, made[0].Game, made[0].Description.Contains(
                    "slow: 1 of 2 late, longest 41.0 s",
                    StringComparison.Ordinal
                ), !lateness.Late().IsEmpty)
            );
        }
    }

    /// <summary>A game ended at once, by agreement.</summary>
    private async Task<GameId> Ended()
    {
        GameId open = await this._games.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        GameRecord kept = (await this._gameStore.Find(open, this._cancellation))!;
        GameRecord ended = kept with
        {
            Id = new GameId("ended"),
            Actions = kept.Actions.Add(new ProposeEndAction(First, false).Describe()),
            IsOver = true,
            // its actions changed here, not played: kept as a game saved before each was saved as it stood
            Saved = null,
        };
        await this._gameStore.Add(ended, this._cancellation);
        return ended.Id;
    }

    private async Task<GameId> Seated()
    {
        GameId id = await this._games.Create(TinyRules.RulesetId, [SeatPlan.Open, SeatPlan.Open], this._cancellation);
        _ = await this._games.Claim(id, First, new PlayerId("ada"), null, this._cancellation);
        _ = await this._games.Claim(id, Second, new PlayerId("bea"), null, this._cancellation);
        return id;
    }
}
