using Bunit;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

public sealed class AppTest : IDisposable
{
    private readonly PageContext _page = new();

    public void Dispose() => this._page.Dispose();

    [Fact]
    public void Play_WhenClicked_SitsThePlayerAtTheTable()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        Play(app);

        // Assert
        Assert.Equal((1, 0), (app.FindAll("section.table").Count, app.FindAll("section.lobby").Count));
    }

    [Fact]
    public void Lobby_WhenClickedAtTheTable_ReturnsToTheLobby()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();
        Play(app);

        // Act
        app.Find("button.leave").Click();

        // Assert
        Assert.Equal((0, 1), (app.FindAll("section.table").Count, app.FindAll("section.lobby").Count));
    }

    [Fact]
    public async Task SignedIn_WhenAPlayerSignsIn_ShowsTheLobbyAnewWithTheGamesWaitingForThem()
    {
        // Arrange - the player's token kept, but no game waiting for them until they sign in again
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult("new");
        this._page.Server.Players = this._page.Server.Players.Add("new", new PlayerDto("ada", "Ada"));
        IRenderedComponent<App> app = this._page.Render<App>();
        int before = app.FindAll(".awaited").Count;
        this._page.Server.Awaited = this._page.Server.Awaited.SetItem(
            "new",
            [new AwaitedGameDto(this._page.Server.Games[0], 0)]
        );

        // Act
        IRenderedComponent<PlayerBar> bar = app.FindComponent<PlayerBar>();
        await bar.InvokeAsync(() => bar.Instance.SignedIn("new"));

        // Assert
        Assert.Equal((0, 1), (before, app.FindAll(".awaited").Count));
    }

    [Fact]
    public void HowToPlay_WhenClicked_OpensTheGuideUntilClosed()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        app.Find("button.how-to-play").Click();
        string title = app.Find(".guide h2").TextContent;
        app.Find(".guide button.close").Click();

        // Assert
        Assert.Equal(("How to play", 0), (title, app.FindAll(".guide").Count));
    }

    [Fact]
    public void HowToPlay_WhenGrandLegionsIsChosenInTheLobby_GuidesToGrandLegions()
    {
        // Arrange
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("grand-legions-small", "Grand Legions (small)", 4)
            {
                Game = "grand-legions",
                GameName = "Grand Legions",
                Size = "small",
            },
        ];
        IRenderedComponent<App> app = this._page.Render<App>();
        app.Find("select.game").Change("grand-legions");

        // Act
        app.Find("button.how-to-play").Click();

        // Assert
        Assert.Equal((1, "The idea"), (app.FindAll(".guide .preview-note").Count, app.Find(".guide h3").TextContent));
    }

    [Fact]
    public void Lobby_WhenAGameIsChosenThenAnother_RemembersEachForTheLobbyToComeBackTo()
    {
        // Arrange - back from a Chaturaji 2027 game, the lobby showed Grand Legions (2026-11-25)
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("grand-legions-small", "Grand Legions (small)", 4)
            {
                Game = "grand-legions",
                GameName = "Grand Legions",
                Size = "small",
            },
        ];
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        app.Find("select.game").Change("grand-legions");
        string chosen = this.LastSaved("zaturnava.last-game");
        app.Find("select.game").Change("chaturaji-2027");

        // Assert
        Assert.Equal(("grand-legions", "chaturaji-2027"), (chosen, this.LastSaved("zaturnava.last-game")));
    }

    [Fact]
    public void Play_WhenTheTablesGameIsNoLongerOffered_KeepsTheGameLastChosen()
    {
        // Arrange - the table's ruleset gone from the catalog
        this._page.Server.View = FakeGameServer.SeatZeroToMove with { RulesetId = "gone" };
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        Play(app);

        // Assert
        Assert.Equal(
            (1, "chaturaji-2027"),
            (app.FindAll("section.table").Count, this.LastSaved("zaturnava.last-game"))
        );
    }

    [Fact]
    public void HowToPlay_WhenAtAChaturajiTable_GuidesToChaturaji()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();
        Play(app);

        // Act
        app.Find("button.how-to-play").Click();

        // Assert
        Assert.Equal((0, "The aim"), (app.FindAll(".guide .preview-note").Count, app.Find(".guide h3").TextContent));
    }

    [Fact]
    public void HowToPlay_WhenOpen_LinksToTheFullRulesToBringingYourOwnAiAndToPrivacy()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        app.Find("button.how-to-play").Click();

        // Assert
        Assert.Equal(
            [DocsLinks.Rules, DocsLinks.Bots, DocsLinks.Privacy],
            app.FindAll(".guide .more a").Select(link => link.GetAttribute("href"))
        );
    }

    [Fact]
    public void Leaderboard_WhenInTheLobbyAndThenAtATable_IsAPanelOfTheLobbyAndNotOfTheTable()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();
        string inLobby = app.Find(".lobby .panel.leaderboard h2").TextContent;

        // Act
        Play(app);

        // Assert
        Assert.Equal(("Leaderboard", 0), (inLobby, app.FindAll(".leaderboard").Count));
    }

    [Fact]
    public void Play_WhenSeated_ShowsTheLobbyAndTheGamesNameAboveAndHowToPlayAndTheLooksBeforeTheSoundBelow()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        Play(app);

        // Assert
        Assert.Equal(
            ("leave,brand", "how-to-play", "safety,theme,pieces,cards,sound"),
            (
                string.Join(",", app.FindAll(".table-nav > *").Select(part => part.ClassName)),
                string.Join(",", app.FindAll(".table-bar .where > *").Select(part => part.ClassName)),
                string.Join(
                    ",",
                    app.FindAll(".table-bar .settings button")
                        .Where(button => button.Closest(".hints-tip") is null)
                        .Select(button => button.ClassName)
                )
            )
        );
    }

    [Fact]
    public void Play_WhenThePlayerTakesASeat_RemembersIt()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        Play(app);

        // Assert
        Assert.Equal(
            ["zaturnava.seat." + FakeGameServer.GameId, "0 " + FakeGameServer.Token],
            this.SeatsRemembered().Single().Arguments
        );
    }

    [Fact]
    public void Watch_WhenClicked_RemembersNoSeat()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        app.Find("button.watch").Click();

        // Assert
        Assert.Empty(this.SeatsRemembered());
    }

    [Fact]
    public void ThemeButton_WhenClicked_SwitchesBetweenDarkAndLight()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        app.Find("button.theme").Click();
        string afterOne = app.Find("button.theme").TextContent;
        app.Find("button.theme").Click();

        // Assert
        Assert.Equal(
            ("Theme: light", "Theme: dark", "dark,light,dark"),
            (
                afterOne,
                app.Find("button.theme").TextContent,
                string.Join(",", this._page.JSInterop.Invocations["zaturnava.theme"].Select(call => call.Arguments[0]))
            )
        );
    }

    [Fact]
    public void SafetyButton_WhenClickedAtATable_TurnsTheSafetyOffAndOn()
    {
        // Arrange - at a table, as it means nothing in the lobby (the user, 2026-11-28)
        IRenderedComponent<App> app = this._page.Render<App>();
        Play(app);

        // Act
        app.Find("button.safety").Click();
        string afterOne = $"{app.Find("button.safety").TextContent.Trim()} ({app.Find("button.safety").ClassName})";
        app.Find("button.safety").Click();

        // Assert
        Assert.Equal(
            ("Safety: OFF (safety off)", "Safety: on"),
            (afterOne, app.Find("button.safety").TextContent.Trim())
        );
    }

    [Fact]
    public void Render_WhenInTheLobby_ShowsTheRatingChoiceInItsBarAndNoSafety()
    {
        // Arrange - the user, 2026-11-28: "The rating selector belongs on the footer of the lobby, not in the
        // leaderboard"; "The 'Safety:on' however does not belong in the footer of the lobby"

        // Act
        IRenderedComponent<App> app = this._page.Render<App>();

        // Assert
        Assert.Equal(
            (1, 0, 0),
            (
                app.FindAll("footer.bar .settings button.rating-choice").Count,
                app.FindAll("button.safety").Count,
                app.FindAll(".leaderboard select.rating-choice").Count
            )
        );
    }

    [Fact]
    public void CardsButton_WhenClickedAtATable_StepsThroughHintsThenOffThenOnAgain()
    {
        // Arrange - a piece clicked on, its card open (the user, 2026-12-10: hints a third step of the cards switch,
        // the cards on with them)
        IRenderedComponent<App> app = this._page.Render<App>();
        Play(app);
        app.Find("svg.board rect[data-cell='0']").Click();
        int before = app.FindAll(".piece-card").Count;
        (string Label, int Cards) Shown() =>
            (app.Find("button.cards").TextContent.Trim(), app.FindAll(".piece-card").Count);

        // Act
        app.Find("button.cards").Click();
        (string Label, int Cards) hints = Shown();
        app.Find("button.cards").Click();
        (string Label, int Cards) off = Shown();
        app.Find("button.cards").Click();

        // Assert
        Assert.Equal(
            (1, ("Cards + hints", 1), ("Cards: off", 0), "Cards: on", 1, "hints,off,on"),
            (
                before,
                hints,
                off,
                app.Find("button.cards").TextContent.Trim(),
                app.FindAll(".piece-card").Count,
                string.Join(
                    ",",
                    this._page.JSInterop.Invocations["zaturnava.save"]
                        .Where(call => (string)call.Arguments[0]! == "zaturnava.cards")
                        .Select(call => call.Arguments[1])
                )
            )
        );
    }

    [Fact]
    public void CardsButton_WhenInTheLobby_IsNotOffered()
    {
        // Arrange - nothing beyond the page

        // Act
        IRenderedComponent<App> app = this._page.Render<App>();

        // Assert
        Assert.Empty(app.FindAll("button.cards"));
    }

    [Theory]
    [InlineData(true, "hidden")]
    [InlineData(false, null)]
    public void HintsTip_WhenATableOpens_PointsToTheCardsSwitchTillClosedForGoodIfTicked(
        bool isNeverAgain,
        string? kept
    )
    {
        // Arrange - a Chaturaji 2027 table, hints off (the user, 2026-12-11: a pop-up with an arrow to the toggle,
        // "Click here to turn on hints.", and "Don't show this again", the games tracked separately)
        IRenderedComponent<App> app = this._page.Render<App>();
        Play(app);
        (int Tips, string Text) shown = (
            app.FindAll(".cards-anchor .hints-tip").Count,
            app.Find(".hints-tip .hints-tip-text").TextContent
        );

        // Act
        app.Find(".hints-tip input.never-again").Change(isNeverAgain);
        app.Find(".hints-tip button.close").Click();

        // Assert
        Assert.Equal(
            ((1, "Click here to turn on hints."), 0, kept),
            (
                shown,
                app.FindAll(".hints-tip").Count,
                this._page.JSInterop.Invocations["zaturnava.save"]
                    .Where(call => (string)call.Arguments[0]! == "zaturnava.hints-tip.chaturaji-2027")
                    .Select(call => (string?)call.Arguments[1])
                    .LastOrDefault()
            )
        );
    }

    [Theory]
    [InlineData("zaturnava.hints-tip.chaturaji-2027", "hidden")]
    [InlineData("zaturnava.cards", "hints")]
    public void HintsTip_WhenNeverAgainAtThisGameOrHintsAreOn_IsNotShown(string key, string value)
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", key).SetResult(value);
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        Play(app);

        // Assert
        Assert.Equal((1, 0), (app.FindAll("button.cards").Count, app.FindAll(".hints-tip").Count));
    }

    [Fact]
    public void HintsTip_WhenTheCardsSwitchIsClicked_IsPutAway()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();
        Play(app);

        // Act
        app.Find("button.cards").Click();

        // Assert
        Assert.Equal(
            ("Cards + hints", 0),
            (app.Find("button.cards").TextContent.Trim(), app.FindAll(".hints-tip").Count)
        );
    }

    [Fact]
    public void SoundButton_WhenClicked_TurnsTheSoundOffAndOn()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        app.Find("button.sound").Click();
        string afterOne = app.Find("button.sound").TextContent;
        app.Find("button.sound").Click();

        // Assert
        Assert.Equal(("Sound: off", "Sound: on"), (afterOne, app.Find("button.sound").TextContent));
    }

    [Fact]
    public void PiecesButton_WhenInTheLobby_IsNotOffered()
    {
        // Arrange - nothing beyond the page

        // Act
        IRenderedComponent<App> app = this._page.Render<App>();

        // Assert
        Assert.Empty(app.FindAll("button.pieces"));
    }

    [Fact]
    public void PiecesButton_WhenAtATableOfAGameWithPiecesOfItsOwn_IsNotOfferedAndNamesThemAsTheyAre()
    {
        // Arrange - Grand Legions' Elephant, which the chess set would otherwise call a Rook
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.pieces").SetResult("chess");
        this._page.Server.View = FakeGameServer.SeatZeroToMove with
        {
            Pieces = [new PieceDto(0, "xiangqi-elephant", "Elephant (Xiangqi)", 0, 0)],
            Seats = [.. FakeGameServer.SeatZeroToMove.Seats.Select(seat => seat with { Prisoners = [] })],
        };
        IRenderedComponent<App> app = this._page.Render<App>();

        // Act
        Play(app);

        // Assert
        Assert.Equal(
            (0, "Elephant (Xiangqi)"),
            (app.FindAll("button.pieces").Count, app.Find("svg.board .piece title").TextContent)
        );
    }

    [Fact]
    public void PiecesButton_WhenClickedAtATable_ShowsChessPiecesAndBack()
    {
        // Arrange
        IRenderedComponent<App> app = this._page.Render<App>();
        Play(app);

        // Act
        app.Find("button.pieces").Click();
        string afterOne = app.Find("button.pieces").TextContent.Trim();
        app.Find("button.pieces").Click();

        // Assert
        Assert.Equal(
            ("Pieces: chess", "Pieces: chaturaji"),
            (afterOne, app.Find("button.pieces").TextContent.Trim())
        );
    }

    /// <summary>Plays a custom game, at the first seat, as the lobby offers it.</summary>
    /// <summary>What the page last kept under <paramref name="key"/>.</summary>
    private string LastSaved(string key) =>
        $"{this._page.JSInterop.Invocations["zaturnava.save"]
            .Last(save => $"{save.Arguments[0]}" == key)
            .Arguments[1]}";

    private static void Play(IRenderedComponent<App> app)
    {
        if (app.FindAll(".panel.new-game").Count == 0)
        {
            app.Find("button.new-game-toggle").Click();
        }

        app.Find("button.custom").Click();
        app.Find("button.create").Click();
    }

    private IEnumerable<JSRuntimeInvocation> SeatsRemembered() =>
        this._page.JSInterop.Invocations["zaturnava.save"]
            .Where(call => ((string)call.Arguments[0]!).StartsWith("zaturnava.seat.", StringComparison.Ordinal));
}
