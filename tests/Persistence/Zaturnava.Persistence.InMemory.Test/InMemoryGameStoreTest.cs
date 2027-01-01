using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Ports;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Persistence.InMemory.Test;

public sealed class InMemoryGameStoreTest
{
    private readonly InMemoryGameStore _store = new();
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Find_WhenTheGameWasAdded_ReturnsIt()
    {
        // Arrange
        GameRecord record = Record("first");
        await this._store.Add(record, this._cancellation);

        // Act
        GameRecord? found = await this._store.Find(record.Id, this._cancellation);

        // Assert
        Assert.Equal(record, found);
    }

    [Theory]
    [InlineData("kept", 0, 0)]
    [InlineData("kept", 1, null)]
    [InlineData("unknown", 0, null)]
    public async Task KeepSaved_WhenTheGameIsAtItsVersionOrNotOrUnknown_KeepsItOnlyAtItsVersion(
        string id,
        int version,
        int? expected
    )
    {
        // Arrange
        await this._store.Add(Record("kept"), this._cancellation);

        // Act
        await this._store.KeepSaved(new GameId(id), new SavedGame(version, "{}", "{}"), this._cancellation);

        // Assert
        Assert.Equal(expected, (await this._store.Find(new GameId("kept"), this._cancellation))?.Saved?.Version);
    }

    [Fact]
    public async Task Find_WhenTheGameIsUnknown_ReturnsNull()
    {
        // Arrange - nothing beyond the empty store

        // Act
        GameRecord? found = await this._store.Find(new GameId("missing"), this._cancellation);

        // Assert
        Assert.Null(found);
    }

    [Fact]
    public async Task List_WhenGamesWereAdded_ReturnsThemInIdOrder()
    {
        // Arrange
        await this._store.Add(Record("b"), this._cancellation);
        await this._store.Add(Record("a"), this._cancellation);

        // Act
        ImmutableList<GameRecord> games = await this._store.List(this._cancellation);

        // Assert
        Assert.Equal(["a", "b"], games.Select(game => game.Id.Value));
    }

    [Theory]
    [InlineData(null, null, null, "b,c,a")]
    [InlineData(true, null, null, "a")]
    [InlineData(false, null, null, "b,c")]
    [InlineData(null, true, null, "b,a")]
    [InlineData(null, false, null, "c")]
    [InlineData(null, null, false, "b,a")]
    [InlineData(null, null, true, "c")]
    public async Task Page_WhenFiltered_ListsTheOfferedGamesThatMatchNewestFirst(
        bool? open,
        bool? peopleOnly,
        bool? over,
        string expected
    )
    {
        // Arrange
        await this.AddListed();

        // Act
        GamePage page = await this._store.Page(new GameQuery(null, open, peopleOnly, over), Tiny, this._cancellation);

        // Assert
        Assert.Equal(expected, string.Join(",", page.Games.Select(game => game.Id.Value)));
    }

    [Theory]
    [InlineData("b", "b")]
    [InlineData("d", "")]
    public async Task Page_WhenAskedForAGameByItsCode_ListsTheGamesWhoseIdsStartSo(string code, string expected)
    {
        // Arrange
        await this.AddListed();

        // Act
        GamePage page = await this._store.Page(new GameQuery(Code: code), Tiny, this._cancellation);

        // Assert
        Assert.Equal(expected, string.Join(",", page.Games.Select(game => game.Id.Value)));
    }

    [Theory]
    [InlineData(true, "e True")]
    [InlineData(false, "b False,c False,a False")]
    public async Task Page_WhenAskedForScenarioGamesOrNot_ListsOnlyThoseOrOnlyOthersSayingWhich(
        bool scenario,
        string expected
    )
    {
        // Arrange - and a game started from a scenario (the user's request of 2026-11-19: to hide them)
        await this.AddListed();
        await this._store.Add(
            Record("e") with
            {
                Actions = [new ActionDescriptor(ScenarioStart.Kind, Arguments)],
                LastChanged = DateTimeOffset.UnixEpoch.AddHours(4),
            },
            this._cancellation
        );

        // Act
        GamePage page = await this._store.Page(new GameQuery(IsScenario: scenario), Tiny, this._cancellation);

        // Assert
        Assert.Equal(expected, string.Join(",", page.Games.Select(game => $"{game.Id.Value} {game.IsScenario}")));
    }

    [Fact]
    public async Task Page_WhenAskedForALaterPage_ListsItsGamesAndCountsThemAll()
    {
        // Arrange
        await this.AddListed();

        // Act
        GamePage page = await this._store.Page(new GameQuery(Page: 2, PageSize: 2), Tiny, this._cancellation);

        // Assert
        GameListing listed = Assert.Single(page.Games);
        Assert.Equal(("a", 3, 1, false), (listed.Id.Value, page.Total, listed.Moves, listed.IsOver));
        Assert.Equal(
            ((DateTimeOffset?)DateTimeOffset.UnixEpoch.AddHours(-1), (DateTimeOffset?)DateTimeOffset.UnixEpoch),
            (listed.Created, listed.LastChanged)
        );
    }

    [Fact]
    public async Task Unsummarized_WhenSomeGamesAreNotKnownToBeOver_ReturnsThem()
    {
        // Arrange
        await this.AddListed();

        // Act
        ImmutableList<GameRecord> games = await this._store.Unsummarized(this._cancellation);

        // Assert
        Assert.Equal("a", Assert.Single(games).Id.Value);
    }

    [Fact]
    public async Task MarkSummarized_WhenTheGameIsStored_KeepsWhetherItIsOverAndWhoDecidesNext()
    {
        // Arrange
        await this.AddListed();

        // Act
        await this._store.MarkSummarized(new GameId("a"), false, new SeatId(2), this._cancellation);

        // Assert
        GameRecord? found = await this._store.Find(new GameId("a"), this._cancellation);
        Assert.Equal((false, new SeatId(2)), (found?.IsOver, found?.Deciding));
    }

    [Fact]
    public async Task Add_WhenTheIdIsTaken_ThrowsConcurrencyConflictException()
    {
        // Arrange
        await this._store.Add(Record("taken"), this._cancellation);

        // Act
        Task adding = this._store.Add(Record("taken"), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<ConcurrencyConflictException>(() => adding);
    }

    [Fact]
    public async Task Replace_WhenTheVersionIsNext_StoresTheNewRecord()
    {
        // Arrange
        GameRecord record = Record("game");
        await this._store.Add(record, this._cancellation);
        await this._store.Replace(record.Next(), this._cancellation);

        // Act
        GameRecord? found = await this._store.Find(record.Id, this._cancellation);

        // Assert
        Assert.Equal(1, found?.Version);
    }

    [Fact]
    public async Task Replace_WhenTheVersionIsStale_ThrowsConcurrencyConflictException()
    {
        // Arrange
        GameRecord record = Record("game");
        await this._store.Add(record, this._cancellation);

        // Act
        Task replacing = this._store.Replace(record, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<ConcurrencyConflictException>(() => replacing);
    }

    [Fact]
    public async Task Replace_WhenTheGameIsUnknown_ThrowsConcurrencyConflictException()
    {
        // Arrange - nothing beyond the empty store

        // Act
        Task replacing = this._store.Replace(Record("missing").Next(), this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<ConcurrencyConflictException>(() => replacing);
    }

    private static readonly ImmutableHashSet<string> Tiny = ["tiny"];
    private static readonly ImmutableSortedDictionary<string, string> Arguments =
        ImmutableSortedDictionary<string, string>.Empty;

    [Fact]
    public async Task Idle_WhenGamesChangedBeforeAndAfter_ReturnsThoseNotOverUnchangedSince()
    {
        // Arrange - c is over, d changed later, and e from before when it changed was kept
        await this.AddListed();
        await this._store.Add(Record("e"), this._cancellation);

        // Act
        ImmutableList<GameRecord> idle =
            await this._store.Idle(DateTimeOffset.UnixEpoch.AddHours(2.5), this._cancellation);

        // Assert
        Assert.Equal("a,b", string.Join(",", idle.Select(game => game.Id.Value).Order(StringComparer.Ordinal)));
    }

    [Fact]
    public async Task BotsDue_WhenGamesWaitOnBotsAndOthers_ReturnsThoseIdleEverySeatHeldWaitingOnABot()
    {
        // Arrange - each of a person and a bot, the bot's turn but as told: due; the person's turn; a seat open; over;
        // changed late; and not yet summarized
        GameRecord due = Record("due") with
        {
            Controllers = [new HumanSeat("HASH"), new BotSeat("random")],
            Deciding = new SeatId(1),
            IsOver = false,
            LastChanged = DateTimeOffset.UnixEpoch,
        };
        GameRecord[] games =
        [
            due,
            due with { Id = new GameId("person"), Deciding = new SeatId(0) },
            due with { Id = new GameId("open"), Controllers = [new OpenSeat(), new BotSeat("random")] },
            due with
            {
                Id = new GameId("invited"),
                Controllers = [new InvitedSeat(new PlayerId("deep")), new BotSeat("random")],
            },
            due with { Id = new GameId("over"), IsOver = true },
            due with { Id = new GameId("recent"), LastChanged = DateTimeOffset.UnixEpoch.AddHours(3) },
            due with { Id = new GameId("unsummarized"), IsOver = null, Deciding = null },
        ];
        foreach (GameRecord game in games)
        {
            await this._store.Add(game, this._cancellation);
        }

        // Act
        ImmutableList<DueGame> found =
            await this._store.BotsDue(DateTimeOffset.UnixEpoch.AddHours(2.5), this._cancellation);

        // Assert
        Assert.Equal([new DueGame(new GameId("due"), "tiny")], found);
    }

    [Theory]
    [InlineData("deep", false, "deep,marked,recent")]
    [InlineData(null, true, "deep,kai,marked")]
    [InlineData("deep", true, "deep,marked")]
    public async Task Invited_WhenGamesKeepSeatsForBots_FindsThoseForTheBotUnchangedSince(
        string? bot,
        bool isSince,
        string expected
    )
    {
        // Arrange - games keeping a seat for the outside bot "deep": one; one only for players (marked); one changed
        // late; one over; one for "kai"; and one keeping none
        GameRecord deep = Record("deep") with
        {
            Controllers = [new InvitedSeat(new PlayerId("deep")), new BotSeat("random")],
            IsOver = false,
            LastChanged = DateTimeOffset.UnixEpoch,
        };
        GameRecord[] games =
        [
            deep,
            deep with
            {
                Id = new GameId("marked"),
                Controllers =
                [
                    new InvitedSeat(new PlayerId("deep")) { IsForPlayers = true, IsNamed = true },
                    new OpenSeat(),
                ],
            },
            deep with { Id = new GameId("recent"), LastChanged = DateTimeOffset.UnixEpoch.AddHours(3) },
            deep with { Id = new GameId("over"), IsOver = true },
            deep with
            {
                Id = new GameId("kai"),
                Controllers = [new BotSeat("random"), new InvitedSeat(new PlayerId("kai"))],
            },
            deep with { Id = new GameId("none"), Controllers = [new OpenSeat(), new BotSeat("random")] },
        ];
        foreach (GameRecord game in games)
        {
            await this._store.Add(game, this._cancellation);
        }

        // Act
        ImmutableList<GameRecord> invited = await this._store.Invited(
            bot is null ? null : new PlayerId(bot),
            isSince ? DateTimeOffset.UnixEpoch.AddHours(2.5) : null,
            this._cancellation
        );

        // Assert
        Assert.Equal(
            expected,
            string.Join(",", invited.Select(game => game.Id.Value).Order(StringComparer.Ordinal))
        );
    }

    [Fact]
    public async Task UnkeptDrafts_WhenGamesWereDraftedKeptOrNot_FindsThoseDraftedNotKeepingTheirArmies()
    {
        // Arrange - drafted, not keeping its armies; drafted, keeping them; dealt, not drafted; and not dealt
        ActionDescriptor deal = new(ScenarioStart.DealKind, Arguments.Add("seed", "4"));
        ActionDescriptor drafted = deal with { Arguments = deal.Arguments.Add(ScenarioStart.DraftedArgument, "true") };
        ActionDescriptor kept =
            drafted with { Arguments = drafted.Arguments.Add(ScenarioStart.KeptDraftArgument, "{}") };
        await this._store.Add(Record("drafted") with { Actions = [drafted] }, this._cancellation);
        await this._store.Add(Record("kept") with { Actions = [kept] }, this._cancellation);
        await this._store.Add(Record("dealt") with { Actions = [deal] }, this._cancellation);
        await this._store.Add(Record("plain"), this._cancellation);

        // Act
        ImmutableList<GameRecord> found = await this._store.UnkeptDrafts(this._cancellation);

        // Assert
        Assert.Equal("drafted", string.Join(",", found.Select(game => game.Id.Value)));
    }

    [Fact]
    public async Task KeepDeal_WhenGamesWereDealtKeptOrNot_KeepsTheDealOfTheOneNamedLeavingNoneUnkept()
    {
        // Arrange - dealt, not keeping its deal; dealt, keeping it; and not dealt
        ActionDescriptor deal = new(ScenarioStart.DealKind, Arguments.Add("seed", "4"));
        ActionDescriptor kept = deal with { Arguments = deal.Arguments.Add(ScenarioStart.KeptArgument, "{}") };
        await this._store.Add(Record("dealt") with { Actions = [deal] }, this._cancellation);
        await this._store.Add(Record("kept") with { Actions = [kept] }, this._cancellation);
        await this._store.Add(Record("plain"), this._cancellation);
        ImmutableList<GameRecord> before = await this._store.UnkeptDeals(this._cancellation);

        // Act
        await this._store.KeepDeal(new GameId("dealt"), kept, this._cancellation);

        // Assert
        Assert.Equal(
            ("dealt", 0, kept),
            (
                string.Join(",", before.Select(game => game.Id.Value)),
                (await this._store.UnkeptDeals(this._cancellation)).Count,
                (await this._store.Find(new GameId("dealt"), this._cancellation))!.Actions[0]
            )
        );
    }

    [Fact]
    public async Task Remove_WhenGamesAreNamed_LetsGoOfThemAlone()
    {
        // Arrange
        await this.AddListed();

        // Act
        await this._store.Remove([new GameId("a"), new GameId("c"), new GameId("missing")], this._cancellation);

        // Assert
        ImmutableList<GameRecord> kept = await this._store.List(this._cancellation);
        Assert.Equal("b,d", string.Join(",", kept.Select(game => game.Id.Value)));
    }

    [Fact]
    public async Task Reclaim_WhenAPlayerClaimedSeats_GivesThemToTheOtherAndLeavesTheRestAsTheyWere()
    {
        // Arrange
        PlayerId bea = new("bea");
        PlayerId ada = new("ada");
        await this.AddListed();
        await this._store.Add(
            Record("e") with { Controllers = [new HumanSeat("one", bea), new HumanSeat("two"), new OpenSeat()] },
            this._cancellation
        );

        // Act
        await this._store.Reclaim(bea, ada, this._cancellation);

        // Assert
        Assert.Equal(
            [new HumanSeat("one", ada), new HumanSeat("two"), new OpenSeat()],
            (await this._store.Find(new GameId("e"), this._cancellation))?.Controllers ?? []
        );
    }

    [Fact]
    public async Task ClaimedBy_WhenAPlayerClaimedSeats_ListsTheGamesNotOverTheyClaimedOne()
    {
        // Arrange - Bea claimed a seat at e (their AI plays it) and at f, which is over; a guest called bea is at g
        PlayerId bea = new("bea");
        await this.AddListed();
        await this._store.Add(
            Record("e") with { Controllers = [new HumanSeat("one", bea, IsAi: true), new OpenSeat()] },
            this._cancellation
        );
        await this._store.Add(
            Record("f") with { Controllers = [new HumanSeat("two", bea)], IsOver = true },
            this._cancellation
        );
        await this._store.Add(
            Record("g") with { Controllers = [new HumanSeat("three", Nickname: "bea")] },
            this._cancellation
        );

        // Act
        ImmutableList<GameRecord> claimed = await this._store.ClaimedBy(bea, this._cancellation);

        // Assert
        Assert.Equal(["e"], claimed.Select(game => game.Id.Value));
    }

    [Fact]
    public async Task Unrated_WhenGamesAreOver_ListsThoseNotYetRatedEarliestChangedFirstThenById()
    {
        // Arrange - c over an hour in; x, w and v over from the start, but v rated
        await this.AddListed();
        foreach (string id in new[] { "x", "w", "v" })
        {
            await this._store.Add(
                Record(id) with { IsOver = true, LastChanged = DateTimeOffset.UnixEpoch },
                this._cancellation
            );
        }

        await this._store.MarkRated(new GameId("v"), this._cancellation);

        // Act
        ImmutableList<GameRecord> unrated = await this._store.Unrated(3, this._cancellation);

        // Assert
        Assert.Equal("w,x,c", string.Join(",", unrated.Select(game => game.Id.Value)));
    }

    private static GameRecord Record(string id) => new(new GameId(id), "tiny", [new OpenSeat()], [], 0);

    /// <summary>
    /// Stores an open game with a move and not yet known to be over (a), a person's game going on (b), a bot's game
    /// over (c), each changed later than the one before but b last, and a game of a ruleset not offered (d).
    /// </summary>
    private async Task AddListed()
    {
        DateTimeOffset start = DateTimeOffset.UnixEpoch;
        GameRecord[] games =
        [
            Record("a") with
            {
                Actions = [new ActionDescriptor("pass", Arguments)],
                Created = start.AddHours(-1),
                LastChanged = start,
            },
            Record("b") with { Controllers = [new HumanSeat("hash")], IsOver = false, LastChanged = start.AddHours(2) },
            Record("c") with { Controllers = [new BotSeat("random")], IsOver = true, LastChanged = start.AddHours(1) },
            Record("d") with { RulesetId = "retired", IsOver = false, LastChanged = start.AddHours(3) },
        ];
        foreach (GameRecord game in games)
        {
            await this._store.Add(game, this._cancellation);
        }
    }
}
