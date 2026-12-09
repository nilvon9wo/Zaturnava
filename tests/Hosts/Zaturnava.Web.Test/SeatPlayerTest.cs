using System.Collections.Immutable;
using Bunit;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

public sealed class SeatPlayerTest : IDisposable
{
    private static readonly ProfileDto Ada = new("p", "Ada");

    private readonly PageContext _page = new();

    public void Dispose() => this._page.Dispose();

    [Fact]
    public void Render_WhenNoPlayerSignedInHoldsTheSeat_IsJustTheText()
    {
        // Arrange - nothing beyond the page

        // Act
        IRenderedComponent<SeatPlayer> player = this.Rendered(null);

        // Assert
        Assert.Equal(("Ada", 0), (player.Find("span.player").TextContent, player.FindAll("button").Count));
    }

    [Fact]
    public void Open_WhenThePlayerIsKnown_ShowsTheirName()
    {
        // Arrange
        this._page.Server.Profiles = this._page.Server.Profiles.Add("p", Ada);
        IRenderedComponent<SeatPlayer> player = this.Rendered("p");

        // Act
        player.Find("button.player").Click();

        // Assert
        Assert.Equal(
            ("Ada", 0),
            (player.Find("[role=dialog] h2").TextContent, player.FindAll("[role=dialog] [role=alert]").Count)
        );
    }

    [Fact]
    public void Open_WhenThePlayerDescribesThemselvesAndShowsServices_ShowsBoth()
    {
        // Arrange
        ProfileDto described = Ada with { Description = "Counts.", Services = ["GitHub", "Google"] };
        this._page.Server.Profiles = this._page.Server.Profiles.Add("p", described);
        IRenderedComponent<SeatPlayer> player = this.Rendered("p");

        // Act
        player.Find("button.player").Click();

        // Assert
        Assert.Equal(
            "Ada|Counts.|Signs in with GitHub, Google.|Not yet on its leaderboard.",
            string.Join('|', player.FindAll("[role=dialog] h2, [role=dialog] p").Select(line => line.TextContent))
        );
    }

    [Fact]
    public void Open_WhenThePlayerStandsAtTheTablesGame_ShowsTheirEloExperienceAndRecordThere()
    {
        // Arrange - Ada stands on Chaturaji 2027's leaderboard, the game of the table's ruleset
        this._page.Server.Profiles = this._page.Server.Profiles.Add("p", Ada);
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [new StandingDto(1, "Ada", 1516, 450, 3, 2, 1) { PlayerId = "p" }]
        );
        IRenderedComponent<SeatPlayer> player = this._page.Render<SeatPlayer>(parameters =>
            parameters.Add(x => x.Text, "Ada").Add(x => x.PlayerId, "p").Add(x => x.RulesetId, "chaturaji-2027")
        );

        // Act
        player.Find("button.player").Click();

        // Assert - under the game's name (the user's report of 2026-12-03: "it's not clear what 'this game'
        // means"), laid out as a table, each figure under its heading; the Elo once, among the ratings
        Assert.Equal(
            ("Chaturaji 2027", "Won|Lost|Drawn|Experience", "3|2|1|450", "1516"),
            (
                player.Find("h3.profile-game").TextContent,
                string.Join('|', player.FindAll("table.player-standing th").Select(cell => cell.TextContent)),
                string.Join('|', player.FindAll("table.player-standing td").Select(cell => cell.TextContent)),
                player.Find("table.player-ratings td.elo").TextContent
            )
        );
    }

    [Fact]
    public void Open_WhenThePlayerStandsAtTheTablesGame_ShowsTheirStreaksEachWithTheMeanEloBeaten()
    {
        // Arrange - Ada on a streak of 4, 3 of them rated, against teams of a mean 1612; none against people
        this._page.Server.Profiles = this._page.Server.Profiles.Add("p", Ada);
        this._page.Server.Leaderboards = this._page.Server.Leaderboards.Add(
            "chaturaji-2027",
            [
                new StandingDto(1, "Ada", 1516, 450, 6, 2, 1)
                {
                    PlayerId = "p",
                    Streak = new StreakDto(4, 1580),
                    RatedStreak = new StreakDto(3, 1612),
                },
            ]
        );
        IRenderedComponent<SeatPlayer> player = this._page.Render<SeatPlayer>(parameters =>
            parameters.Add(x => x.Text, "Ada").Add(x => x.PlayerId, "p").Add(x => x.RulesetId, "chaturaji-2027")
        );

        // Act
        player.Find("button.player").Click();

        // Assert - a row for each streak, the figures under their headings
        Assert.Equal(
            (
                "Counting|Won in a row|Mean Elo beaten",
                "Every game|4|1580;Rated games|3|1612;Games against people|0|—"
            ),
            (
                string.Join('|', player.FindAll("table.player-streaks thead th").Select(cell => cell.TextContent)),
                string.Join(
                    ';',
                    player.FindAll("table.player-streaks tbody tr")
                        .Select(row => string.Join('|', row.Children.Select(cell => cell.TextContent)))
                )
            )
        );
    }

    [Fact]
    public void Open_WhenThePlayerStandsAtOtherGames_ShowsEachOnceByName()
    {
        // Arrange - Ada on Grand Legions' leaderboard, offered at two sizes, but not on Tafl's; a ruleset of no game
        this._page.Server.Profiles = this._page.Server.Profiles.Add("p", Ada);
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("grand-legions-small", "Grand Legions, small", 4)
            {
                Game = "grand-legions",
                GameName = "Grand Legions",
            },
            new RulesetDto("grand-legions-large", "Grand Legions, large", 4)
            {
                Game = "grand-legions",
                GameName = "Grand Legions",
            },
            new RulesetDto("tafl", "Tafl", 2) { Game = "tafl", GameName = "Tafl" },
            new RulesetDto("old", "Old", 4),
        ];
        this._page.Server.Leaderboards = this._page.Server.Leaderboards
            .Add("chaturaji-2027", [new StandingDto(1, "Ada", 1516, 450, 3, 2, 1) { PlayerId = "p" }])
            .Add("grand-legions", [new StandingDto(1, "Ada", 1580, 900, 5, 1, 0) { PlayerId = "p" }]);
        IRenderedComponent<SeatPlayer> player = this._page.Render<SeatPlayer>(parameters =>
            parameters.Add(x => x.Text, "Ada").Add(x => x.PlayerId, "p").Add(x => x.RulesetId, "chaturaji-2027")
        );

        // Act
        player.Find("button.player").Click();

        // Assert
        Assert.Equal(
            "Grand Legions|1580|5|1|0|900",
            string.Join(
                ';',
                player.FindAll("table.player-elsewhere tbody tr")
                    .Select(row => string.Join('|', row.Children.Select(cell => cell.TextContent)))
            )
        );
    }

    [Fact]
    public void Open_WhenThePlayerIsGone_SaysSo()
    {
        // Arrange
        IRenderedComponent<SeatPlayer> player = this.Rendered("p");

        // Act
        player.Find("button.player").Click();

        // Assert
        Assert.Equal(SeatPlayer.GonePlayer, player.Find("[role=dialog] [role=alert]").TextContent);
    }

    [Theory]
    [InlineData("random", "Random|Any move.", "Plain algorithm", "Chaturaji 2027|1000|Easy")]
    [InlineData("oracle", "Oracle|Asks a model.", "AI", "Chaturaji 2027|1400|Hard")]
    [InlineData("claude", "Claude|Asks Claude.", "AI, paid per use", "Chaturaji 2027|Not yet rated|Medium")]
    public void OpenBot_WhenTheBotIsOffered_ShowsWhatItDoesAndItsRatingAndGradeAtTheGame(
        string botId,
        string about,
        string kind,
        string rated
    )
    {
        // Arrange
        IRenderedComponent<SeatPlayer> bot = this.RenderedBot(botId);

        // Act
        bot.Find("button.bot-profile").Click();

        // Assert - each fact by its label; the game's one size by the game's name
        Assert.Equal(
            (about, $"As an ally|Not said|As an enemy|Not said|Plays by|{kind}", rated),
            (
                string.Join(
                    '|',
                    bot.FindAll("[role=dialog] h2, [role=dialog] p:not(.bot-standing)").Select(line => line.TextContent)
                ),
                string.Join('|', bot.FindAll("dl.bot-facts dt, dl.bot-facts dd").Select(line => line.TextContent)),
                string.Join('|', bot.FindAll("table.bot-elo tbody tr > *").Select(cell => cell.TextContent))
            )
        );
    }

    [Fact]
    public void OpenBot_FromTheLeaderboardOrASeat_ShowsTheSameProfileWithEverySizeOfTheGame()
    {
        // Arrange - a game of two sizes and one its creator sizes, Random rated at the small alone (the user,
        // 2026-12-04: "Opening from the leaderboard or the seat in the game should be showing the same profiles");
        // its leaderboard's way, by the game, and a seat's, by the table's ruleset
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("grand-small", "Grand small", 4) { Game = "grand", GameName = "Grand", Size = "small" },
            new RulesetDto("grand-large", "Grand large", 4) { Game = "grand", GameName = "Grand", Size = "large" },
            new RulesetDto("grand-custom", "Grand custom", 4)
            {
                Game = "grand",
                GameName = "Grand",
                Size = "custom",
                SizableBoard = new BoardSizeDto(10, 10, 4, 3),
            },
        ];
        this._page.Server.MoreBots =
        [
            new BotDto("argus", "Argus", "Watchful.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("grand-small", 1966),
                Grades = ImmutableDictionary<string, string>.Empty.Add("grand-small", BotGrades.Hard),
            },
        ];
        IRenderedComponent<SeatPlayer> board = this._page.Render<SeatPlayer>(parameters =>
            parameters.Add(x => x.Text, "Argus").Add(x => x.BotId, "argus").Add(x => x.Game, "grand")
        );
        IRenderedComponent<SeatPlayer> seat = this._page.Render<SeatPlayer>(parameters =>
            parameters.Add(x => x.Text, "Argus").Add(x => x.BotId, "argus").Add(x => x.RulesetId, "grand-custom")
        );

        // Act
        board.Find("button.bot-profile").Click();
        seat.Find("button.bot-profile").Click();

        // Assert
        Assert.Equal(
            ("Small|1966|Hard|Large|Not yet rated|Medium", true),
            (
                string.Join('|', board.FindAll("table.bot-elo tbody tr > *").Select(cell => cell.TextContent)),
                board.Find("[role=dialog]").TextContent == seat.Find("[role=dialog]").TextContent
            )
        );
    }

    [Fact]
    public void OpenBot_WhenTheBotSaysHowItPlaysAsAnAllyAndAnEnemy_ShowsEachFieldAsSent()
    {
        // Arrange - each a field of the bot's own, as the server sends it (the user's report of 2026-12-03: "the As an
        // ally and As an Enemy could each be their own separate field"; and 2026-12-04: "Is it really a field or are
        // you just using markup to make it look like one sometimes!?!")
        this._page.Server.MoreBots =
        [
            new BotDto("musashi", "Musashi", "A Shogi purist.", UsesAi: false)
            {
                AsAlly = "Steady.",
                AsEnemy = "Punishes loose pieces.",
            },
        ];
        IRenderedComponent<SeatPlayer> bot = this.RenderedBot("musashi");

        // Act
        bot.Find("button.bot-profile").Click();

        // Assert
        Assert.Equal(
            (
                "A Shogi purist.",
                "As an ally|Steady.|As an enemy|Punishes loose pieces.|Plays by|Plain algorithm"
            ),
            (
                bot.Find("p.bot-description").TextContent,
                string.Join('|', bot.FindAll("dl.bot-facts dt, dl.bot-facts dd").Select(line => line.TextContent))
            )
        );
    }

    [Fact]
    public void Open_WhenTheCatalogNoLongerOffersTheTablesGame_CallsItThisTablesGame()
    {
        // Arrange
        this._page.Server.Profiles = this._page.Server.Profiles.Add("p", Ada);
        IRenderedComponent<SeatPlayer> player = this._page.Render<SeatPlayer>(parameters =>
            parameters.Add(x => x.Text, "Ada").Add(x => x.PlayerId, "p").Add(x => x.RulesetId, "gone")
        );

        // Act
        player.Find("button.player").Click();

        // Assert
        Assert.Equal("This table's game", player.Find("h3.profile-game").TextContent);
    }

    [Fact]
    public void OpenBot_WhenTheBotStandsAtTheGame_ShowsItsRatingByEachSystem()
    {
        // Arrange - Random on the game's bot leaderboard (the user's report of 2026-11-20: no room for them)
        this._page.Server.BotLeaderboards = this._page.Server.BotLeaderboards.Add(
            "chaturaji-2027",
            [
                new BotStandingDto(1, "Random", 5, 0, 1, 0)
                {
                    BotId = "random",
                    Elo = 1000,
                    Glicko = 1000,
                    GlickoDeviation = 50,
                    TrueSkill = 11.5,
                    TrueSkillMean = 14.6,
                    TrueSkillDeviation = 1,
                },
            ]
        );
        IRenderedComponent<SeatPlayer> bot = this.RenderedBot("random");

        // Act
        bot.Find("button.bot-profile").Click();

        // Assert
        Assert.Equal(
            "Elo1000—|Glicko-2 1000 ± 50|TrueSkill 11.5 14.6 ± 1.0",
            string.Join('|', bot.FindAll("table.bot-ratings tbody tr").Select(row => Squeezed(row.TextContent)))
        );
    }

    /// <summary>The words of a text, one space apart.</summary>
    private static string Squeezed(string text) =>
        string.Join(' ', text.Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void OpenBot_WhileTheCatalogIsOnItsWay_SaysItIsLoadingNeverThatTheBotIsGone()
    {
        // Arrange - the user's report of 2026-12-09: Midas, playing at the table, "no longer offered" while the
        // server was slow to answer
        IRenderedComponent<SeatPlayer> bot = this.RenderedBot("gone");
        this._page.Server.HeldCatalog = new TaskCompletionSource<CatalogDto>();

        // Act
        bot.Find("button.bot-profile").Click();

        // Assert
        Assert.Equal(
            ("Loading…", 0),
            (bot.Find("[role=dialog] .loading").TextContent, bot.FindAll("[role=dialog] [role=alert]").Count)
        );
    }

    [Fact]
    public void OpenBot_WhenTheBotIsNoLongerOffered_SaysSo()
    {
        // Arrange
        IRenderedComponent<SeatPlayer> bot = this.RenderedBot("gone");

        // Act
        bot.Find("button.bot-profile").Click();

        // Assert
        Assert.Equal(SeatPlayer.GoneBot, bot.Find("[role=dialog] [role=alert]").TextContent);
    }

    [Fact]
    public void OpenBot_WhenTheServerCannotBeAsked_SaysWhy()
    {
        // Arrange
        this._page.Server.Failure = new HttpRequestException("asleep");
        IRenderedComponent<SeatPlayer> bot = this.RenderedBot("random");

        // Act
        bot.Find("button.bot-profile").Click();

        // Assert
        Assert.Equal("asleep", bot.Find("[role=dialog] [role=alert]").TextContent);
    }

    [Fact]
    public void Open_WhenTheServerCannotBeAsked_SaysWhy()
    {
        // Arrange
        this._page.Server.SignInFailure = new HttpRequestException("asleep");
        IRenderedComponent<SeatPlayer> player = this.Rendered("p");

        // Act
        player.Find("button.player").Click();

        // Assert
        Assert.Equal("asleep", player.Find("[role=dialog] [role=alert]").TextContent);
    }

    [Fact]
    public void Close_WhenClicked_ClosesTheProfile()
    {
        // Arrange
        this._page.Server.Profiles = this._page.Server.Profiles.Add("p", Ada);
        IRenderedComponent<SeatPlayer> player = this.Rendered("p");
        player.Find("button.player").Click();

        // Act
        player.Find("button.close-public-profile").Click();

        // Assert
        Assert.Empty(player.FindAll("[role=dialog]"));
    }

    private IRenderedComponent<SeatPlayer> Rendered(string? playerId) =>
        this._page.Render<SeatPlayer>(parameters =>
            parameters.Add(x => x.Text, "Ada").Add(x => x.PlayerId, playerId)
        );

    private IRenderedComponent<SeatPlayer> RenderedBot(string botId) =>
        this._page.Render<SeatPlayer>(parameters =>
            parameters.Add(x => x.Text, "Random").Add(x => x.BotId, botId).Add(x => x.RulesetId, "chaturaji-2027")
        );
}
