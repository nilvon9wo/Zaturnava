using System.Collections.Immutable;
using AngleSharp.Dom;
using Bunit;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

public sealed class LeaderboardTest : IDisposable
{
    private readonly PageContext _page = new();

    public void Dispose() => this._page.Dispose();

    [Fact]
    public void Render_WhenPlayersStandAtTheGame_ListsThemBestFirstWithTheirPointsWithoutAChoiceOfGame()
    {
        // Arrange
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [
                new StandingDto(1, "Ada", 1516, 14, 1, 0, 0, 2) { Points = 9 },
                new StandingDto(2, "Bea", 1484, 0, 0, 1, 0) { Points = 3 },
            ]
        );

        IRenderedComponent<Leaderboard> board = this.Render();

        // Act
        People(board);

        // Assert
        Assert.Equal(
            ("1 Ada 1516 14 9 1 0 0 2 0 0 0|2 Bea 1484 0 3 0 1 0 0 0 0 0", 0),
            (Rows(board), board.FindAll(".leaderboard select:not(.leaderboard-board)").Count)
        );
    }

    [Fact]
    public void Render_WhenTheGamesAbandonedAreNotCountedYet_ShowsAQuestionMarkNotAZero()
    {
        // Arrange (the user, 2026-11-26: "show a ? instead of a 0 if we don't know the value")
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [new StandingDto(1, "Ada", 1516, 14, 1, 0, 0, null)]
        );
        IRenderedComponent<Leaderboard> board = this.Render();

        // Act
        People(board);

        // Assert
        Assert.Equal("?", board.Find("td.abandoned").TextContent.Trim());
    }

    [Fact]
    public void Render_WhenAPlayerIsOnAStreak_ShowsEachStreakWithTheMeanEloItBeat()
    {
        // Arrange
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [
                new StandingDto(1, "Ada", 1600, 30, 3, 0, 0)
                {
                    Streak = new StreakDto(3, 1580),
                    RatedStreak = new StreakDto(2, 1610),
                    PeopleStreak = new StreakDto(0),
                },
            ]
        );
        IRenderedComponent<Leaderboard> board = this.Render();

        // Act
        People(board);

        // Assert
        Assert.Equal(
            ("3", "vs 1580", "2", "vs 1610", "0", 2),
            (
                board.Find("td.streak").FirstChild!.TextContent.Trim(),
                board.Find("td.streak .against").TextContent,
                board.Find("td.rated-streak").FirstChild!.TextContent.Trim(),
                board.Find("td.rated-streak .against").TextContent,
                board.Find("td.people-streak").TextContent.Trim(),
                board.FindAll(".leaders .against").Count
            )
        );
    }

    [Fact]
    public void Render_WhenTheStandingsAreStillComing_ShowsASpinner()
    {
        // Arrange
        this._page.Server.HeldLeaderboard = new TaskCompletionSource<ImmutableList<StandingDto>>();

        // Act
        IRenderedComponent<Leaderboard> board = this.Render();

        // Assert
        Assert.Equal((1, 0), (board.FindAll(".standings-coming").Count, board.FindAll(".no-leaders").Count));
    }

    [Fact]
    public void Render_WhenShownBefore_ShowsTheStandingsHadThenWhileAskingAgain()
    {
        // Arrange - shown once, Ada standing; then the server slow to count again
        this._page.Server.Leaderboards =
            this._page.Server.Leaderboards.Add("chaturaji-2027", [new StandingDto(1, "Ada", 1516, 14, 1, 0, 0)]);
        _ = this.Render();
        this._page.Server.HeldLeaderboard = new TaskCompletionSource<ImmutableList<StandingDto>>();

        // Act
        IRenderedComponent<Leaderboard> board = this.Render();

        // Assert
        Assert.Equal(
            ("Ada", 0),
            (board.Find(".leaders td.name").TextContent.Trim(), board.FindAll(".standings-coming").Count)
        );
    }

    [Fact]
    public async Task Game_WhenAnotherIsChosenBeforeTheFirstsStandingsCome_ShowsOnlyTheOtherGames()
    {
        // Arrange - the first game's standings slow; the other's, at once
        TaskCompletionSource<ImmutableList<StandingDto>> held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        this._page.Server.HeldLeaderboard = held;
        IRenderedComponent<Leaderboard> board = this.Render();
        this._page.Server.HeldLeaderboard = null;
        this._page.Server.Leaderboards =
            this._page.Server.Leaderboards.Add("grand-legions", [new StandingDto(1, "Cy", 1530, 40, 2, 0, 0)]);
        board.Render(parameters => parameters.Add(leaderboard => leaderboard.Game, "grand-legions"));

        // Act - on the page's own dispatcher, as the server's answer would come
        await board.InvokeAsync(() => held.SetResult([new StandingDto(1, "Ada", 1516, 14, 1, 0, 0)]));
        _ = await held.Task;

        // Assert
        await board.WaitForAssertionAsync(() =>
            Assert.Equal("Cy", board.Find(".leaders td.name").TextContent.Trim())
        );
    }

    [Fact]
    public void Game_WhenTheLobbyChoosesAnother_ShowsWhoStandsAtItOnceForEachOfItsSizes()
    {
        // Arrange
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "grand-legions",
            [new StandingDto(1, "Cy", 1530, 40, 2, 0, 0)]
        );
        IRenderedComponent<Leaderboard> board = this.Render();
        string before = board.Find(".no-leaders").TextContent;

        // Act
        board.Render(parameters => parameters.Add(leaderboard => leaderboard.Game, "grand-legions"));
        board.Render(parameters => parameters.Add(leaderboard => leaderboard.Game, "grand-legions"));

        // Assert
        Assert.Equal(
            (
                "No one has finished a game of it yet.",
                "Cy",
                "leaderboard chaturaji-2027,leaderboard grand-legions"
            ),
            (
                before,
                board.Find(".leaders td.name").TextContent.Trim(),
                string.Join(
                    ",",
                    this._page.Server.Calls.Where(call => call.StartsWith("leaderboard", StringComparison.Ordinal))
                )
            )
        );
    }

    [Fact]
    public void Game_WhenTheServerCannotBeReached_SaysWhyAndListsNoOne()
    {
        // Arrange
        IRenderedComponent<Leaderboard> board = this.Render();
        this._page.Server.Failure = new HttpRequestException("unreachable");

        // Act
        board.Render(parameters => parameters.Add(leaderboard => leaderboard.Game, "grand-legions"));

        // Assert
        Assert.Equal(
            (1, 0, 0),
            (board.FindAll("p.problem").Count, board.FindAll(".leaders").Count, board.FindAll(".no-leaders").Count)
        );
    }

    [Fact]
    public void ChooseBoard_WhenTheBotsAreChosen_ListsThemByRatingWithPointsAndHowTheyDidAgainstPeople()
    {
        // Arrange
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [
                new BotStandingDto(1, "Sage", 9, 3, 1, 0)
                {
                    WonAgainstPeople = 2,
                    LostAgainstPeople = 1,
                    DrawnAgainstPeople = 0,
                    Elo = 2600,
                },
            ]
        );
        IRenderedComponent<Leaderboard> board = this.Render();

        // Act
        board.Find("select.leaderboard-board").Change("bots");

        // Assert
        Assert.Equal(
            ("1 Sage 2600 9 3 1 0 2 1 0", "bots chaturaji-2027"),
            (
                string.Join(
                    " ",
                    board.FindAll(".bot-leaders tbody td").Select(cell => cell.TextContent.Trim())
                ),
                Assert.Single(this._page.Server.Calls, call => call.StartsWith("bots", StringComparison.Ordinal))
            )
        );
    }

    [Fact]
    public void ChooseBoard_WhenTheBotsOfAGameOfSeveralSizesAreChosen_ShowsEachSizesEloMarkedHowSureItIsWithAKey()
    {
        // Arrange - Grand at three sizes and one set by its creator; Sage confirmed at the small and the large, not
        // rated at the medium; Oberon rated at each on a few games alone (the user, 2026-12-04: "if/as we are keeping
        // different ratings for small, medium, and large games, the leaderboard needs to reflect this")
        this._page.Server.MoreRulesets =
        [
            Size("grand-small", "small"),
            Size("grand-medium", null) with { Name = "Medium" },
            Size("grand-large", "large"),
            Size("grand-custom", "custom") with { SizableBoard = new BoardSizeDto(10, 10, 4, 3) },
        ];
        this._page.Server.MoreBots =
        [
            new BotDto("sage", "Sage", "Weighs.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("grand-small", 2027).Add("grand-large", 2929),
            },
            new BotDto("oberon", "Oberon", "Fairy.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty
                    .Add("grand-small", 2058)
                    .Add("grand-medium", 2657)
                    .Add("grand-large", 3013),
                Unconfirmed = ["grand-large", "grand-medium", "grand-small"],
            },
        ];
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "grand",
            [
                new BotStandingDto(1, "Sage", 9, 3, 1, 0) { BotId = "sage", Elo = 2478 },
                new BotStandingDto(2, "Oberon", 2, 2, 0, 0) { BotId = "oberon", Elo = 2576 },
                new BotStandingDto(3, "Old", 0, 0, 1, 0) { Elo = 1500 },
            ]
        );
        IRenderedComponent<Leaderboard> board = this._page.Render<Leaderboard>(parameters => parameters
            .Add(leaderboard => leaderboard.Game, "grand")
        );

        // Act
        board.Find("select.leaderboard-board").Change("bots");
        board.Find("button.how-rated").Click();

        // Assert - by rating, most first; no column for the custom size, rated as the nearest; a bot no longer offered,
        // its rating unmarked, at no size
        Assert.Equal(
            (
                "Rating|Small|Medium|Large|Points",
                "Oberon 2576 2058 2657 3013|Sage 2478 2027 ? 2929|Old 1500 ? ? ?",
                "rating-unconfirmed rating-unconfirmed rating-unconfirmed rating-unconfirmed"
                    + "|rating-unconfirmed rating-confirmed rating-unknown rating-confirmed"
                    + "|rating rating-unknown rating-unknown rating-unknown",
                3,
                true
            ),
            (
                string.Join("|", board.FindAll(".bot-leaders th button.sort").Take(5).Select(Header)),
                string.Join("|", board.FindAll(".bot-leaders tbody tr").Select(NameAndRatings)),
                string.Join(
                    "|",
                    board.FindAll(".bot-leaders tbody tr").Select(row =>
                        string.Join(
                            " ",
                            row.QuerySelectorAll("td").Skip(2).Take(4).Select(LastClass)
                        )
                    )
                ),
                board.FindAll(".rating-key dt").Count,
                board.Find(".how-rated-dialog p.about-board").TextContent.Contains("nearest", StringComparison.Ordinal)
            )
        );

        static RulesetDto Size(string id, string? size) => new(id, id, 4) { Game = "grand", Size = size };

        static string Header(IElement sort) =>
            sort.TextContent.Replace("▼", string.Empty, StringComparison.Ordinal).Trim();

        // the bot's name, its rating, and its Elo at each size
        static string NameAndRatings(IElement row) =>
            string.Join(" ", row.QuerySelectorAll("td").Skip(1).Take(5).Select(cell => cell.TextContent.Trim()));
    }

    [Fact]
    public void ChooseBoard_WhenTheBotsAreShownByTrueSkill_ShowsEachSizesTrueSkillToo()
    {
        // Arrange - the user's report of 2026-12-05: by TrueSkill, "the small, medium, and large columns are all
        // displaying elo or glicko-2"; Sage rated at the small and the large alone
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("grand-small", "grand-small", 4) { Game = "grand", Size = "small" },
            new RulesetDto("grand-medium", "grand-medium", 4) { Game = "grand", Size = "medium" },
            new RulesetDto("grand-large", "grand-large", 4) { Game = "grand", Size = "large" },
        ];
        this._page.Server.MoreBots =
        [
            new BotDto("sage", "Sage", "Weighs.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("grand-small", 2027).Add("grand-large", 2929),
                TrueSkills = ImmutableDictionary<string, double>.Empty
                    .Add("grand-small", 31.5)
                    .Add("grand-large", 44.5),
            },
        ];
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "grand",
            [new BotStandingDto(1, "Sage", 9, 3, 1, 0) { BotId = "sage", Elo = 2478, TrueSkill = 40.5 }]
        );
        IRenderedComponent<Leaderboard> board = this._page.Render<Leaderboard>(parameters => parameters
            .Add(leaderboard => leaderboard.Game, "grand")
            .Add(leaderboard => leaderboard.Rating, RatingSystem.TrueSkill)
        );

        // Act
        board.Find("select.leaderboard-board").Change("bots");

        // Assert - its rating and each size's, all by TrueSkill; none at the medium, where it is not rated
        Assert.Equal(
            "Sage 40.5 31.5 ? 44.5",
            string.Join(
                "|",
                board.FindAll(".bot-leaders tbody tr").Select(row =>
                    string.Join(" ", row.QuerySelectorAll("td").Skip(1).Take(5).Select(cell => cell.TextContent.Trim()))
                )
            )
        );
    }

    [Fact]
    public void ChooseSize_WhenTheGameHasSeveral_ShowsEachSizesEloForEveryoneThenOneSizesGamesAloneAndRemembersIt()
    {
        // Arrange - the user, 2026-12-04: "selectable filters on the everyone leaderboard which can allow me only to
        // display humans/bots, or only to display large/medium/small games ... When a filter is selected, redundant
        // and irrelevant columns should be hidden"; Ada has played at the small size alone
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("grand-small", "grand-small", 4) { Game = "grand", Size = "small" },
            new RulesetDto("grand-large", "grand-large", 4) { Game = "grand", Size = "large" },
        ];
        this._page.Server.MoreBots =
        [
            new BotDto("sage", "Sage", "Weighs.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("grand-small", 2027).Add("grand-large", 2929),
            },
        ];
        this._page.Server.Leaderboards = this._page.Server.Leaderboards
            .Add("grand", [new StandingDto(1, "Ada", 1530, 9, 3, 1, 0) { PlayerId = "ada", Points = 20 }])
            .Add("grand-small", [new StandingDto(1, "Ada", 1545, 9, 3, 1, 0) { PlayerId = "ada", Points = 20 }]);
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards
            .Add("grand", [new BotStandingDto(1, "Sage", 40, 5, 0, 1) { BotId = "sage", Elo = 2478 }])
            .Add("grand-small", [new BotStandingDto(1, "Sage", 12, 2, 0, 0) { BotId = "sage", Elo = 2027 }]);
        IRenderedComponent<Leaderboard> board = this._page.Render<Leaderboard>(parameters => parameters
            .Add(leaderboard => leaderboard.Game, "grand")
        );
        string sizes = string.Join("|", board.FindAll("select.leaderboard-size option").Select(o => o.TextContent));
        string all = $"{Headers(board)} / {Rows(board)}";

        // Act
        board.Find("select.leaderboard-size").Change("grand-small");

        // Assert - at all sizes, each size's Elo, Ada's unknown where she has not played; at the small size, its games
        // alone, no column for a size
        Assert.Equal(
            (
                "All sizes|Small|Large",
                "Rating|Small|Large|Points|Won|Lost|Drawn / 1 🤖 Sage 2478 2027 2929 40 5 0 1"
                    + "|2 🧑 Ada 1530 1545 ? 20 3 1 0",
                "Rating|Points|Won|Lost|Drawn / 1 🤖 Sage 2027 12 2 0 0|2 🧑 Ada 1545 20 3 1 0",
                "board=everyone&desc=1&rating=elo&size=grand-small&sort=rating"
            ),
            (
                sizes,
                all,
                $"{Headers(board)} / {Rows(board)}",
                $"{this._page.JSInterop.Invocations["zaturnava.save"]
                    .Last(saved => $"{saved.Arguments[0]}" == "zaturnava.leaderboard")
                    .Arguments[1]}"
            )
        );

        static string Headers(IRenderedComponent<Leaderboard> shown) =>
            string.Join(
                "|",
                shown.FindAll("th button.sort").Select(sort =>
                    sort.TextContent.Replace("▼", string.Empty, StringComparison.Ordinal).Trim()
                )
            );
    }

    [Fact]
    public void Render_WhenASizeWasChosenBefore_ShowsThatSizesGamesAgainSortedAsLeft()
    {
        // Arrange - the small size, by its Elo column at all sizes, remembered; and a size no longer offered
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.leaderboard")
            .SetResult("board=bots&size=grand-small&sort=won&desc=1");
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("grand-small", "grand-small", 4) { Game = "grand", Size = "small" },
            new RulesetDto("grand-large", "grand-large", 4) { Game = "grand", Size = "large" },
        ];
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards
            .Add("grand-small", [new BotStandingDto(1, "Sage", 12, 2, 0, 0) { BotId = "sage", Elo = 2027 }]);

        // Act
        IRenderedComponent<Leaderboard> board = this._page.Render<Leaderboard>(parameters => parameters
            .Add(leaderboard => leaderboard.Game, "grand")
        );

        // Assert
        Assert.Equal(
            ("grand-small", "Won ▼", "Sage"),
            (
                board.Find("select.leaderboard-size").GetAttribute("value"),
                board.Find("th[aria-sort=descending]").TextContent.Trim(),
                Names(board)
            )
        );
    }

    [Fact]
    public void ChooseBoard_WhenTheBotsOfAGameOfOneSizeAreChosen_MarksEachRatingAsSureAsItIsThere()
    {
        // Arrange - Midas confirmed at Chaturaji 2027; Pythia rated there on a few games alone; Echo not at all
        this._page.Server.MoreBots =
        [
            new BotDto("pythia", "Pythia", "Thinks.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027", 1900),
                Unconfirmed = ["chaturaji-2027"],
            },
            new BotDto("echo", "Echo", "Echoes.", UsesAi: false),
        ];
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [
                new BotStandingDto(1, "Pythia", 9, 3, 1, 0) { BotId = "pythia", Elo = 1900 },
                new BotStandingDto(2, "Echo", 2, 2, 0, 0) { BotId = "echo", Elo = 1500 },
                new BotStandingDto(3, "Midas", 2, 2, 0, 0) { BotId = "midas", Elo = 1100 },
                new BotStandingDto(4, "Gone", 2, 2, 0, 0) { BotId = "gone", Elo = 1000 },
            ]
        );
        IRenderedComponent<Leaderboard> board = this.Render();

        // Act
        board.Find("select.leaderboard-board").Change("everyone");

        // Assert - no column for a size, the game having one; a bot no longer offered unmarked
        Assert.Equal(
            "Pythia rating-unconfirmed|Echo rating-unknown|Midas rating-confirmed|Gone rating",
            string.Join(
                "|",
                board.FindAll(".everyone tbody tr").Select(row =>
                    $"{row.QuerySelector("td.name")!.TextContent.Trim()} "
                    + LastClass(row.QuerySelector("td.rating")!)
                )
            )
        );
    }

    [Fact]
    public void ChooseBoard_WhenEveryoneIsChosen_ListsPlayersAndBotsTogetherByEloEachMarkedPersonOrBot()
    {
        // Arrange - Sage rated above Ada, Random below her
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [new StandingDto(1, "Ada", 1700, 30, 4, 1, 0) { Points = 25, PlayerId = "ada" }]
        );
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [
                new BotStandingDto(1, "Random", 2, 0, 6, 1) { BotId = "random", Elo = 1000 },
                new BotStandingDto(2, "Sage", 40, 5, 0, 1) { BotId = "sage", Elo = 2600 },
                new BotStandingDto(3, "Athena", 38, 6, 0, 1) { BotId = "athena", Elo = 2650, UsesAi = true },
            ]
        );
        IRenderedComponent<Leaderboard> board = this.Render();

        // Act
        board.Find("select.leaderboard-board").Change("everyone");

        // Assert - a bot by an AI marked apart from one by a plain algorithm (the user's request of 2026-11-19)
        Assert.Equal(
            (
                "1 🤖 Athena 2650 38 6 0 1|2 🤖 Sage 2600 40 5 0 1|3 🧑 Ada 1700 25 4 1 0|4 🤖 Random 1000 2 0 6 1",
                "Bot, an AI,Bot, a plain algorithm,Person,Bot, a plain algorithm",
                "Kind|🤖,🤖*,🧑,🤖*"
            ),
            (
                Rows(board),
                string.Join(
                    ",",
                    board.FindAll(".everyone td.kind span").Select(kind => kind.GetAttribute("aria-label"))
                ),
                board.Find(".everyone th.kind").TextContent
                    + $"|{string.Join(",", board.FindAll(".everyone td.kind span").Select(KindShown))}"
            )
        );
    }

    [Fact]
    public void ChooseBoard_WhenOutsideBotsAreChosen_ShowsOnlyTheConfirmedUntilAskedForEveryOne()
    {
        // Arrange - Deep, Ada's bot, confirmed; Blue, Bea's, not yet (the user, 2026-12-09: outside bots
        // "distinguished from humans and from our own bots", with "a confirmed/unconfirmed filter, on by default")
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [
                new StandingDto(1, "Ada", 1700, 30, 4, 1, 0) { PlayerId = "ada" },
                new StandingDto(1, "Deep", 1650, 9, 3, 1, 0) { PlayerId = "deep", Owner = "Ada" },
                new StandingDto(2, "Blue", 1600, 9, 3, 1, 0) { PlayerId = "blue", Owner = "Bea", IsConfirmed = false },
            ]
        );
        // a bot of ours too, never on outside bots' board (the user, 2026-12-12: choosing outside bots, "the view does
        // not change display to show only the outside bots")
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [new BotStandingDto(1, "Sage", 40, 5, 0, 1) { BotId = "sage", Elo = 1400 }]
        );
        IRenderedComponent<Leaderboard> board = this.Render();

        // Act
        board.Find("select.leaderboard-board").Change("everyone");
        string everyone = Names(board);
        string kinds = string.Join(",", board.FindAll(".everyone td.kind span").Select(KindShown));
        board.Find("select.leaderboard-board").Change("outside");
        string confirmed = Names(board);
        board.Find("input.confirmed-only").Change(false);
        string all = Names(board);
        int unconfirmed = board.FindAll("td.rating-unconfirmed").Count;
        board.Find("select.leaderboard-board").Change("everyone");
        // Ada, Deep, Blue, then Sage
        string blue = board.FindAll(".everyone td.kind span")[2].GetAttribute("aria-label") ?? string.Empty;
        board.Find("select.leaderboard-board").Change("players");

        // Assert
        Assert.Equal(
            ("Ada,Deep,Sage", "🧑,🤖°,🤖*", "Deep", "Deep,Blue", 1, "Outside bot, Bea's", "Ada"),
            (everyone, kinds, confirmed, all, unconfirmed, blue, Names(board))
        );
    }

    [Fact]
    public void ChooseConfirmedOnly_WhenTickedOff_RemembersItAndKeysAmberOnceForBothKinds()
    {
        // Arrange - the user's report 2b4ade3b (issue 667): the box was not remembered, and with it off the key gave
        // amber two definitions; Blue, Bea's outside bot, unconfirmed
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [
                new StandingDto(1, "Ada", 1700, 30, 4, 1, 0) { PlayerId = "ada" },
                new StandingDto(2, "Blue", 1600, 9, 3, 1, 0) { PlayerId = "blue", Owner = "Bea", IsConfirmed = false },
            ]
        );
        IRenderedComponent<Leaderboard> board = this.Render();
        board.Find("select.leaderboard-board").Change("everyone");

        // Act
        board.Find("input.confirmed-only").Change(false);
        string saved = $"{this._page.JSInterop.Invocations["zaturnava.save"]
            .Last(each => $"{each.Arguments[0]}" == "zaturnava.leaderboard")
            .Arguments[1]}";
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.leaderboard").SetResult(saved);
        IRenderedComponent<Leaderboard> again = this.Render();

        // Assert - remembered: Blue shown again, the box off; one amber entry, saying both on hovering
        ImmutableList<IElement> amber = [.. again.FindAll(".rating-key dt.rating-unconfirmed + dd")];
        Assert.Equal(
            ("Ada,Blue", false, 1, true),
            (
                Names(again),
                again.Find("input.confirmed-only").HasAttribute("checked"),
                amber.Count,
                amber[0].GetAttribute("title")?.Contains("outside bot's", StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void ChooseConfirmedOnly_WhenTickedOnOrOff_KeepsTheKeysAmberLineShortAndTheSame()
    {
        // Arrange - the user's report c899d8ba (issue 761): "the overly verbose text for unconfirmed scores changes
        // when 'Confirmed only' is checked"
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [
                new StandingDto(1, "Ada", 1700, 30, 4, 1, 0) { PlayerId = "ada" },
                new StandingDto(2, "Blue", 1600, 9, 3, 1, 0) { PlayerId = "blue", Owner = "Bea", IsConfirmed = false },
            ]
        );
        IRenderedComponent<Leaderboard> board = this.Render();
        board.Find("select.leaderboard-board").Change("everyone");
        string ticked = board.Find(".rating-key dt.rating-unconfirmed + dd").TextContent.Trim();

        // Act
        board.Find("input.confirmed-only").Change(false);

        // Assert
        string unticked = board.Find(".rating-key dt.rating-unconfirmed + dd").TextContent.Trim();
        Assert.Equal(("Unconfirmed: it may change", ticked), (ticked, unticked));
    }

    /// <summary>
    /// An icon as it is drawn: a plain algorithm's robot tinted, by its class (*); the AI's as drawn (the user,
    /// 2026-11-20); an outside bot's tinted a colour of its own (°, 2026-12-12).
    /// </summary>
    private static string KindShown(IElement kind) =>
        kind.TextContent
        + (kind.ClassList.Contains("mechanical") ? "*" : "")
        + (kind.ClassList.Contains("outside") ? "°" : "");

    [Fact]
    public void SortBy_WhenAHeaderIsClickedOnceThenTwice_SortsByItMostFirstThenFewestFirst()
    {
        // Arrange - by Elo, Ada first; Bea has lost the most, Cy the fewest
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [
                new StandingDto(1, "Ada", 1600, 0, 0, 2, 0),
                new StandingDto(2, "Bea", 1500, 0, 0, 5, 0),
                new StandingDto(3, "Cy", 1400, 0, 0, 1, 0),
            ]
        );
        IRenderedComponent<Leaderboard> board = this.Render();
        string before = Names(board);

        // Act
        board.Find("button.sort.lost").Click();
        string once = $"{Names(board)} {board.Find("th[aria-sort=descending]").TextContent.Trim()}";
        board.Find("button.sort.lost").Click();
        string twice = $"{Names(board)} {board.Find("th[aria-sort=ascending]").TextContent.Trim()}";

        // Assert
        Assert.Equal(
            ("Ada,Bea,Cy", "Bea,Ada,Cy Lost ▼", "Cy,Ada,Bea Lost ▲", "1,2,3"),
            (before, once, twice, string.Join(",", board.FindAll("td.place").Select(cell => cell.TextContent)))
        );
    }

    [Fact]
    public void SortByAndChooseBoard_WhenChosen_AreRememberedAsTheyAreLeft()
    {
        // Arrange
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [new BotStandingDto(1, "Sage", 40, 5, 0, 1) { BotId = "sage", Elo = 2600 }]
        );
        IRenderedComponent<Leaderboard> board = this.Render();
        board.Find("select.leaderboard-board").Change("bots");

        // Act
        board.Find("button.sort.points").Click();
        board.Find("button.sort.points").Click();

        // Assert
        Assert.Equal(
            "board=bots&rating=elo&sort=points",
            $"{this._page.JSInterop.Invocations["zaturnava.save"]
                .Last(saved => $"{saved.Arguments[0]}" == "zaturnava.leaderboard")
                .Arguments[1]}"
        );
    }

    [Theory]
    [InlineData("elo", "1516|1484")]
    [InlineData("glicko", "1700|1300")]
    [InlineData("trueskill", "12.5|3.2")]
    public void Rating_WhenAnotherIsGiven_ShowsThePeopleByThatSystemAndRemembersIt(string rating, string expected)
    {
        // Arrange - Ada and Bea, rated by all three (the user's word of 2026-11-20); the system chosen in the lobby's
        // bar (2026-11-28), another before it
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [
                new StandingDto(1, "Ada", 1516, 0, 1, 0, 0) { Glicko = 1700, TrueSkill = 12.5 },
                new StandingDto(2, "Bea", 1484, 0, 0, 1, 0) { Glicko = 1300, TrueSkill = 3.2 },
            ]
        );
        IRenderedComponent<Leaderboard> board = this.Render(rating == "elo" ? RatingSystem.Glicko : RatingSystem.Elo);
        People(board);

        // Act
        board.Render(parameters => parameters.Add(leaderboard => leaderboard.Rating, SystemOf(rating)));

        // Assert
        Assert.Equal(
            (expected, $"board=players&desc=1&rating={rating}&sort=rating"),
            (
                string.Join(
                    '|',
                    board.FindAll(".leaders tbody td:nth-child(3)").Select(cell => cell.TextContent.Trim())
                ),
                $"{this._page.JSInterop.Invocations["zaturnava.save"]
                    .Last(saved => $"{saved.Arguments[0]}" == "zaturnava.leaderboard")
                    .Arguments[1]}"
            )
        );
    }

    [Theory]
    [InlineData("bots", "glicko", "Rating ▼", "2600|1000")]
    [InlineData("everyone", "trueskill", "Rating ▼", "44.5|11.5")]
    public void Render_WhenARatingSystemWasChosen_RanksTheBotsByItOnEveryBoard(
        string shown,
        string rating,
        string sorted,
        string expected
    )
    {
        // Arrange - the choice on every board, a bot's from its Elo (the user's report of 2026-11-20: no way to switch)
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.leaderboard")
            .SetResult($"board={shown}&rating={rating}&sort=rating&desc=1");
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [
                new BotStandingDto(1, "Sage", 40, 5, 0, 1) { BotId = "sage", Glicko = 2600, TrueSkill = 44.5 },
                new BotStandingDto(2, "Random", 0, 0, 5, 0) { BotId = "random", Glicko = 1000, TrueSkill = 11.5 },
            ]
        );

        // Act
        IRenderedComponent<Leaderboard> board = this.Render(SystemOf(rating));

        // Assert
        Assert.Equal(
            (sorted, expected),
            (
                board.Find(".leaders th[aria-sort=descending]").TextContent.Trim(),
                string.Join(
                    '|',
                    board.FindAll($".leaders tbody td:nth-child({(shown == "bots" ? 3 : 4)})")
                        .Select(cell => cell.TextContent.Trim())
                )
            )
        );
    }

    [Theory]
    [InlineData("board=players&rating=glicko&sort=rating", "players", "Rating ▲")]
    [InlineData("board=bots&sort=points", "bots", "Points ▲")]
    [InlineData("board=everyone&sort=won&desc=1", "everyone", "Won ▼")]
    [InlineData("board=nonsense&sort=gone&desc=1", "everyone", "Rating ▼")]
    public void Render_WhenABoardWasLeftSortedSo_ShowsItSoAgain(string remembered, string shown, string sorted)
    {
        // Arrange - a board and a column it has, or neither
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.leaderboard").SetResult(remembered);
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [new StandingDto(1, "Ada", 1516, 0, 1, 0, 0) { PlayerId = "ada" }]
        );
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [new BotStandingDto(1, "Sage", 40, 5, 0, 1) { BotId = "sage", Elo = 2600 }]
        );

        // Act
        IRenderedComponent<Leaderboard> board = this.Render();

        // Assert
        Assert.Equal(
            (shown, sorted),
            (
                board.Find("select.leaderboard-board").GetAttribute("value"),
                board.Find("th[aria-sort=ascending], th[aria-sort=descending]").TextContent.Trim()
            )
        );
    }

    [Fact]
    public void Render_WhenShown_ExplainsWhatPointsAre()
    {
        // Arrange
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [new StandingDto(1, "Ada", 1516, 0, 1, 0, 0)]
        );

        // Act
        IRenderedComponent<Leaderboard> board = this.Render();
        board.Find("button.how-rated").Click();

        // Assert
        Assert.Equal(
            ("The points scored at the board, in every game finished, won or lost", true),
            (
                board.Find("th:has(button.sort.points)").GetAttribute("title"),
                board.Find(".how-rated-dialog .about-board")
                    .TextContent.Contains("Points are", StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void HowRated_WhenTrueSkillIsChosen_SaysSoInALineAndComparesTheSystemsOnAsking()
    {
        // Arrange
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [new StandingDto(1, "Ada", 1516, 0, 1, 0, 0)]
        );
        IRenderedComponent<Leaderboard> board = this.Render(RatingSystem.TrueSkill);

        // Act
        board.Find("button.how-rated").Click();

        // Assert
        Assert.Equal(
            (true, "Elo|Glicko-2|TrueSkill", "TrueSkill"),
            (
                board.Find("p.about-standings").TextContent.Contains("by TrueSkill", StringComparison.Ordinal),
                string.Join("|", board.FindAll(".rating-systems tbody th").Select(system => system.TextContent)),
                board.Find(".rating-systems tr.chosen th").TextContent
            )
        );
    }

    [Fact]
    public void HowRated_WhenClosed_IsGone()
    {
        // Arrange
        IRenderedComponent<Leaderboard> board = this.Render();
        board.Find("button.how-rated").Click();

        // Act
        board.Find(".how-rated-dialog button").Click();

        // Assert
        Assert.Empty(board.FindAll(".how-rated-dialog"));
    }

    [Fact]
    public void Name_WhenAPlayersIsClicked_OpensTheirProfile()
    {
        // Arrange
        this._page.Server.Profiles = this._page.Server.Profiles.Add("ada", new ProfileDto("ada", "Ada Lovelace"));
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [new StandingDto(1, "Ada", 1516, 0, 1, 0, 0) { PlayerId = "ada" }]
        );
        IRenderedComponent<Leaderboard> board = this.Render();

        // Act
        board.Find(".leaders td.name button.profile").Click();

        // Assert
        Assert.Equal(
            ("Ada Lovelace", "1|0|0|0"),
            (
                board.Find(".public-profile h2").TextContent,
                string.Join(
                    '|',
                    board.FindAll(".public-profile table.player-standing td").Select(cell => cell.TextContent)
                )
            )
        );
    }

    [Fact]
    public void Name_WhenAPlayersIsClickedAtAGameOfSeveralSizes_ShowsHowTheyStandAtEach()
    {
        // Arrange - Ada has played at the small size alone (the user, 2026-12-04: "I can see the separate small,
        // medium, and large ratings on bot profiles, but not human profiles")
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("grand-small", "grand-small", 4) { Game = "grand", Size = "small" },
            new RulesetDto("grand-large", "grand-large", 4) { Game = "grand", Size = "large" },
        ];
        this._page.Server.Profiles = this._page.Server.Profiles.Add("ada", new ProfileDto("ada", "Ada"));
        StandingDto ada = new(1, "Ada", 1545, 9, 3, 1, 0) { PlayerId = "ada" };
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add("grand", [ada]).Add("grand-small", [ada]);
        IRenderedComponent<Leaderboard> board = this._page.Render<Leaderboard>(parameters => parameters
            .Add(leaderboard => leaderboard.Game, "grand")
        );

        // Act
        board.Find(".leaders td.name button.profile").Click();

        // Assert
        Assert.Equal(
            "Small 1545 3 1 0|Large Not played yet",
            string.Join(
                "|",
                board.FindAll(".public-profile table.player-sizes tbody tr").Select(row =>
                    string.Join(" ", row.Children.Select(cell => cell.TextContent.Trim()))
                )
            )
        );
    }

    [Fact]
    public void Name_WhenABotsIsClicked_OpensItsProfile()
    {
        // Arrange
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [new BotStandingDto(1, "Random", 0, 3, 1, 0) { BotId = "random" }]
        );
        IRenderedComponent<Leaderboard> board = this.Render();
        board.Find("select.leaderboard-board").Change("bots");

        // Act
        board.Find(".leaders td.name button.bot-profile").Click();

        // Assert
        Assert.Equal("Random", board.Find(".public-profile h2").TextContent);
    }

    [Fact]
    public void Paging_WhenMoreThanTenStand_ShowsTenAPageAndTurnsThePagesBothWays()
    {
        // Arrange - fifteen players, by Elo
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [.. Enumerable.Range(1, 15).Select(place => new StandingDto(place, $"P{place}", 2000 - place, 0, 0, 0, 0))]
        );
        IRenderedComponent<Leaderboard> board = this.Render();
        string first = $"{board.FindAll(".leaders tbody tr").Count} {board.Find(".pager .page").TextContent}";

        // Act
        board.Find(".pager button.next").Click();
        bool isLast = board.Find(".pager .next").HasAttribute("disabled");
        string second = $"{Names(board)} {board.Find(".pager .page").TextContent} {isLast}";
        board.Find(".pager button.previous").Click();

        // Assert
        Assert.Equal(
            ("10 Page 1 of 2", "P11,P12,P13,P14,P15 Page 2 of 2 True", "P1", true),
            (
                first,
                second,
                board.Find(".leaders td.name").TextContent.Trim(),
                board.Find(".pager .previous").HasAttribute("disabled")
            )
        );
    }

    [Fact]
    public void SortBy_WhenOnALaterPage_ShowsTheFirstPageAgain()
    {
        // Arrange - eleven players, on the second page
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [.. Enumerable.Range(1, 11).Select(at => new StandingDto(at, $"P{at}", 2000 - at, at, 0, 0, 0))]
        );
        IRenderedComponent<Leaderboard> board = this.Render();
        People(board);
        board.Find(".pager button.next").Click();

        // Act
        board.Find("button.sort.experience").Click();

        // Assert
        Assert.Equal(
            ("P11", "Page 1 of 2"),
            (board.Find(".leaders td.name").TextContent.Trim(), board.Find(".pager .page").TextContent)
        );
    }

    [Theory]
    [InlineData("bots", "No bot has finished a game of it yet.")]
    [InlineData("everyone", "No one has finished a game of it yet.")]
    [InlineData("players", "No one signed in has finished a game of it yet.")]
    public void ChooseBoard_WhenTheBoardIsEmpty_SaysNoOneIsOnIt(string chosen, string expected)
    {
        // Arrange
        IRenderedComponent<Leaderboard> board = this.Render();

        // Act
        board.Find("select.leaderboard-board").Change(chosen);

        // Assert
        Assert.Equal(expected, board.Find(".no-leaders").TextContent);
    }

    [Theory]
    [InlineData("bots", "Sage")]
    [InlineData("everyone", "Ada|Sage")]
    public void ChooseBoard_WhenTheServerCannotBeReachedSince_ShowsTheBoardFromWhatItGaveWithoutAskingAgain(
        string chosen,
        string expected
    )
    {
        // Arrange - the game's people and bots given at once; a board chosen asks nothing more, so nothing jumps (the
        // user's report of 2026-11-20)
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [new StandingDto(1, "Ada", 1516, 0, 1, 0, 0)]
        );
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [new BotStandingDto(1, "Sage", 40, 5, 0, 1) { BotId = "sage", Elo = 1400 }]
        );
        IRenderedComponent<Leaderboard> board = this.Render();
        this._page.Server.Failure = new HttpRequestException("unreachable");

        // Act
        board.Find("select.leaderboard-board").Change(chosen);

        // Assert
        Assert.Equal(
            (0, expected),
            (
                board.FindAll("p.problem").Count,
                string.Join('|', board.FindAll(".leaders tbody td.name").Select(cell => cell.TextContent.Trim()))
            )
        );
    }

    /// <summary>People alone shown, with the figures only people have.</summary>
    private static void People(IRenderedComponent<Leaderboard> board) =>
        board.Find("select.leaderboard-board").Change("players");

    /// <summary>A cell's last class: how sure the rating in it is, if it is a bot's.</summary>
    private static string LastClass(IElement cell) => cell.ClassList[^1];

    private IRenderedComponent<Leaderboard> Render(RatingSystem rating = RatingSystem.Elo) =>
        this._page.Render<Leaderboard>(parameters => parameters
            .Add(leaderboard => leaderboard.Game, "chaturaji-2027")
            .Add(leaderboard => leaderboard.Rating, rating)
        );

    /// <summary>The rating system a key names, as the page keeps it.</summary>
    private static RatingSystem SystemOf(string key) =>
        key switch
        {
            "glicko" => RatingSystem.Glicko,
            "trueskill" => RatingSystem.TrueSkill,
            _ => RatingSystem.Elo,
        };

    /// <summary>Each row shown, its cells by spaces, the rows by bars.</summary>
    private static string Rows(IRenderedComponent<Leaderboard> board) =>
        string.Join(
            "|",
            board.FindAll(".leaders tbody tr").Select(row =>
                string.Join(" ", row.QuerySelectorAll("td").Select(cell => cell.TextContent.Trim()))
            )
        );

    /// <summary>The names on the page shown, in order.</summary>
    private static string Names(IRenderedComponent<Leaderboard> board) =>
        string.Join(",", board.FindAll(".leaders td.name").Select(cell => cell.TextContent.Trim()));
}
