using System.Collections.Immutable;
using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

public sealed class LobbyTest : IDisposable
{
    private static readonly ImmutableList<RulesetDto> GrandSizes =
    [
        Sized("grand-legions", "Grand Legions", "small"),
        Sized("grand-legions", "Grand Legions", "large"),
    ];

    /// <summary>Oberon and Titania, rated medium at Grand Legions' small size only; Puck, at its large only.</summary>
    private static readonly ImmutableList<BotDto> Fairies =
    [
        .. new[]
            {
                (Id: "oberon", Name: "Oberon", Size: "small"),
                (Id: "titania", Name: "Titania", Size: "small"),
                (Id: "puck", Name: "Puck", Size: "large"),
            }
            .Select(fairy => new BotDto(fairy.Id, fairy.Name, "Fairy.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add($"grand-legions-{fairy.Size}", 1500),
                Grades = ImmutableDictionary<string, string>.Empty.Add($"grand-legions-{fairy.Size}", BotGrades.Medium),
            }),
    ];

    private static readonly ImmutableList<RulesetDto> PreviewSizes =
        [.. GrandSizes.Select(ruleset => ruleset with { IsPreview = true })];

    private readonly PageContext _page = new();
    private Seating? _seated;

    public void Dispose() => this._page.Dispose();

    [Fact]
    public void Custom_WhenChosen_OffersANewGameOfOneSizeAndTheGamesToJoin()
    {
        // Arrange - nothing beyond the server's catalog and games
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.custom").Click();

        // Assert
        Assert.Equal(
            ("Chaturaji 2027", 0, 3, "Join as Yellow", FakeGameServer.GameId),
            (
                lobby.Find("p.rules").TextContent,
                lobby.FindAll("select.size, button.seat-by-seat").Count,
                lobby.FindAll("select.strength").Count,
                lobby.Find("button.join").GetAttribute("aria-label"),
                lobby.Find(".games-table tbody tr").GetAttribute("data-game")
            )
        );
    }

    [Fact]
    public void Render_WhenTheGamesChangeWhileTheLobbyIsOpen_ListsThemAgainOfItself()
    {
        // Arrange - the user's report of 2026-12-06 (14a3f0dc): a game long over still listed as Green's move
        _ = this._page.Services.AddSingleton(new LobbySettings(TimeSpan.FromMilliseconds(20)));
        IRenderedComponent<Lobby> lobby = this.Render();
        string before = lobby.Find(".games-table tbody tr").GetAttribute("data-game")!;

        // Act
        this._page.Server.Games = [this._page.Server.Games[0] with { Id = "since" }];

        // Assert
        lobby.WaitForAssertion(() =>
            Assert.Equal(
                (FakeGameServer.GameId, "since"),
                (before, lobby.Find(".games-table tbody tr").GetAttribute("data-game"))
            )
        );
    }

    [Fact]
    public void Render_WhenShown_TellsThatCustomIsTheWayToPlayOtherPeople()
    {
        // Arrange - nothing beyond the server's catalog and games

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal("Click Custom to play other people.", lobby.Find("p.setup-hint").TextContent.Trim());
    }

    [Fact]
    public void SetUp_WhenCustomIsChosen_NoLongerTellsToChooseIt()
    {
        // Arrange - the user's word of 2026-11-20
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.custom").Click();

        // Assert
        Assert.Empty(lobby.FindAll("p.setup-hint"));
    }

    [Fact]
    public void Render_WhenAGameIsAPreview_NeitherOffersNorListsIt()
    {
        // Arrange
        this._page.Server.MoreRulesets = PreviewSizes;

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("Chaturaji 2027", false, "chaturaji-2027", false),
            (
                lobby.Find("p.rules").TextContent,
                lobby.Find("input.show-previews").HasAttribute("checked"),
                this._page.Server.Listed?.Game,
                this._page.Server.Listed?.Preview
            )
        );
    }

    [Fact]
    public void Render_WhenNoGameIsAPreview_OffersNoChoiceToShowThem()
    {
        // Arrange - nothing beyond the server's catalog

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Empty(lobby.FindAll("input.show-previews"));
    }

    [Fact]
    public void ShowPreviews_WhenTicked_OffersAndListsThemNamedSoAndRemembersIt()
    {
        // Arrange
        this._page.Server.MoreRulesets = PreviewSizes;
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("input.show-previews").Change(true);

        // Assert
        Assert.Equal(
            ("Chaturaji 2027|Grand Legions (preview)", "chaturaji-2027", null, "shown"),
            (
                string.Join('|', lobby.FindAll("select.game option").Select(option => option.TextContent)),
                lobby.Find("select.game").GetAttribute("value"),
                this._page.Server.Listed?.Preview,
                $"{this._page.JSInterop.Invocations["zaturnava.save"]
                    .Last(saved => $"{saved.Arguments[0]}" == "zaturnava.previews")
                    .Arguments[1]}"
            )
        );
    }

    [Fact]
    public void ShowPreviews_WhenAPreviewOfSeveralSizesIsChosen_KeepsTheChoiceWithTheGameForTheWholeLobby()
    {
        // Arrange
        this._page.Server.MoreRulesets = PreviewSizes;
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("input.show-previews").Change(true);

        // Act
        lobby.Find("select.game").Change("grand-legions");

        // Assert
        Assert.Equal(
            ("game,show-previews", "size", "grand-legions"),
            (
                ClassesOf(lobby, ".lobby-games select, .lobby-games input"),
                ClassesOf(lobby, ".choices select, .choices input"),
                this._page.Server.Listed?.Game
            )
        );
    }

    [Fact]
    public void ShowPreviews_WhenUntickedWithOneChosenAndListed_GoesBackToTheFirstGameShownAndAnyInTheList()
    {
        // Arrange
        this._page.Server.MoreRulesets = PreviewSizes;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.previews").SetResult("shown");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.last-game").SetResult("grand-legions");
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("select.filter-size").Change("grand-legions-large");
        string chosen = $"{lobby.Find("select.game").GetAttribute("value")}";

        // Act
        lobby.Find("input.show-previews").Change(false);

        // Assert
        Assert.Equal(
            ("grand-legions", "Chaturaji 2027", Waiting()),
            (chosen, lobby.Find("p.rules").TextContent, this._page.Server.Listed)
        );
    }

    [Fact]
    public void ShowPreviews_WhenUntickedWithAnotherChosenAndListed_KeepsBoth()
    {
        // Arrange
        this._page.Server.MoreRulesets = PreviewSizes;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.previews").SetResult("shown");
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("input.show-previews").Change(false);

        // Assert
        Assert.Equal(
            ("Chaturaji 2027", Waiting()),
            (lobby.Find("p.rules").TextContent, this._page.Server.Listed)
        );
    }

    [Fact]
    public void Render_WhenEveryGameIsAPreview_OffersThemAllNamedSo()
    {
        // Arrange
        this._page.Server.ArePreviewsOnly = true;

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal("Chaturaji 2027 (preview)", lobby.Find("p.rules").TextContent);
    }

    [Fact]
    public void Game_WhenOnePlayedAtSeveralSizesIsChosen_OffersItsSizesApart()
    {
        // Arrange
        this._page.Server.MoreRulesets = GrandSizes;
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("select.game").Change("grand-legions");

        // Assert
        Assert.Equal(
            ("Chaturaji 2027|Grand Legions", "small|large", "grand-legions-small"),
            (
                string.Join('|', lobby.FindAll("select.game option").Select(option => option.TextContent)),
                string.Join('|', lobby.FindAll("select.size option").Select(option => option.TextContent)),
                lobby.Find("select.size").GetAttribute("value")
            )
        );
    }

    [Fact]
    public void Game_WhenChosenBackAndForth_KeepsEachGamesSizeChosen()
    {
        // Arrange
        this._page.Server.MoreRulesets =
        [
            .. GrandSizes,
            Sized("other", "Other", "small"),
            Sized("other", "Other", "large"),
        ];
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("select.game").Change("grand-legions");
        lobby.Find("select.size").Change("grand-legions-large");

        // Act
        lobby.Find("select.game").Change("other");
        string? other = lobby.Find("select.size").GetAttribute("value");
        lobby.Find("select.game").Change("grand-legions");

        // Assert
        Assert.Equal(("other-small", "grand-legions-large"), (other, lobby.Find("select.size").GetAttribute("value")));
    }

    [Fact]
    public void Game_WhenPlayedAtThreeSizes_IsSetUpAtTheMiddleOne()
    {
        // Arrange
        this._page.Server.MoreRulesets =
        [
            Sized("grand-legions", "Grand Legions", "small"),
            Sized("grand-legions", "Grand Legions", "medium"),
            Sized("grand-legions", "Grand Legions", "large"),
        ];
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("select.game").Change("grand-legions");

        // Assert
        Assert.Equal("grand-legions-medium", lobby.Find("select.size").GetAttribute("value"));
    }

    [Theory]
    [InlineData("grand-legions", "grand-legions")]
    [InlineData("gone", "chaturaji-2027")]
    [InlineData(null, "chaturaji-2027")]
    public void Render_WhenAGameWasStartedBefore_SetsThatGameUpIfStillOffered(string? last, string expected)
    {
        // Arrange
        this._page.Server.MoreRulesets = GrandSizes;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.last-game").SetResult(last);

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(expected, lobby.Find("select.game").GetAttribute("value"));
    }

    [Fact]
    public void Render_WhenTheGameWasSetUpBefore_SetsItUpAsLastStarted()
    {
        // Arrange - Green played; Black medium (Midas), Yellow the player's own AI, Red hard, Oracle chosen
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;2;1,-2,-1,2;,,,oracle");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("2", "Your ally, Black|Enemy, Red|Enemy, Yellow", "1|2|-2", "oracle"),
            (
                lobby.Find("select.colour").GetAttribute("value"),
                string.Join('|', SeatNames(lobby).Split('|').Skip(1)),
                string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value"))),
                lobby.Find("select.pick").GetAttribute("value")
            )
        );
    }

    [Theory]
    [InlineData("chaturaji-2027;4;1,0,-1,2;,,,")]
    [InlineData("chaturaji-2027;-1;1,0,-1,2;,,,")]
    [InlineData("chaturaji-2027;0;1,0,2;,,,")]
    [InlineData("chaturaji-2027;0;-1,0,1,2;,,")]
    [InlineData("chaturaji-2027;0;-1,4,0,2;,,,")]
    [InlineData("chaturaji-2027;0;-1,-3,0,2;,,,")]
    [InlineData("gone;0;-1,0,1,2;,,,")]
    [InlineData("chaturaji-2027;0")]
    public void Render_WhenTheSetupRememberedNoLongerFits_SetsTheGameUpAfresh(string remembered)
    {
        // Arrange - a colour, a strength or a seat count the game no longer has
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult(remembered);

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("0", "1|0|2"),
            (
                lobby.Find("select.colour").GetAttribute("value"),
                string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value")))
            )
        );
    }

    [Fact]
    public void Render_WhenASeatRememberedIsForAnOutsideBotAndTheyAreIncluded_KeepsIt()
    {
        // Arrange - Yellow set for an outside bot, and outside bots still included
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.outside-bots").SetResult("shown");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,-3,0,2;,,,");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert - the seats listed by their roles: the ally, Yellow, then the enemies
        Assert.Equal(
            "0|-3|2",
            string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value")))
        );
    }

    [Fact]
    public void Render_WhenSeveralOutsideBotsAreWaiting_SaysHowMany()
    {
        // Arrange
        this._page.Server.Waiting =
        [
            new WaitingBotDto("p-rook", "Rook", "Ada"),
            new WaitingBotDto("p-deep", "Deep", "Lev"),
        ];
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.outside-bots").SetResult("shown");
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.FindAll("select.strength")[1].Change("-3");

        // Assert
        Assert.Contains(
            "2 outside bots playing this game are waiting now.",
            lobby.Find("p.hint.outside-bots").TextContent
        );
    }

    [Fact]
    public void Render_WhenOutsideBotsWaitForOtherGames_OffersOnlyThoseThatPlayThisOne()
    {
        // Arrange - the user, 2026-12-12: "there isn't any way to tell the system which games a bot plays"
        this._page.Server.Waiting =
        [
            new WaitingBotDto("p-rook", "Rook", "Ada") { Games = ["chaturaji-2027"] },
            new WaitingBotDto("p-deep", "Deep", "Lev") { Games = ["grand-legions"] },
            new WaitingBotDto("p-any", "Any", "Kim"),
        ];
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.outside-bots").SetResult("shown");
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.FindAll("select.strength")[1].Change("-3");

        // Assert
        Assert.Equal(
            ("Any waiting|🔌 Rook (Ada's bot)|🔌 Any (Kim's bot)", true),
            (
                string.Join('|', lobby.FindAll("select.outside option").Select(option => option.TextContent.Trim())),
                lobby.Find("p.hint.outside-bots").TextContent.Contains(
                    "2 outside bots playing this game are waiting now.",
                    StringComparison.Ordinal
                )
            )
        );
    }

    [Fact]
    public void Render_WhenTheOutsideBotPickedNoLongerPlaysThisGame_KeepsItWarned()
    {
        // Arrange - Rook picked, then found waiting for another game only: kept, warned (warn, don't undo)
        this._page.Server.Waiting = [new WaitingBotDto("p-rook", "Rook", "Ada")];
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.outside-bots").SetResult("shown");
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[1].Change("-3");
        lobby.Find("select.outside").Change("p-rook");
        this._page.Server.Waiting = [new WaitingBotDto("p-rook", "Rook", "Ada") { Games = ["grand-legions"] }];

        // Act
        lobby.Find("p.hint.outside-bots button").Click();

        // Assert
        Assert.Equal(
            "Any waiting|⚠ Rook (Ada's bot) does not play this game",
            string.Join('|', lobby.FindAll("select.outside option").Select(option => option.TextContent.Trim()))
        );
    }

    [Fact]
    public void Render_WhenTheSeatsRememberedNameTheirStrengths_RestoresEachByNameNotByItsPlaceInTheList()
    {
        // Arrange - Black and Yellow hard and Red medium, by name, though their places in the list of strengths, saved
        // when it was laid out otherwise, now say easy, medium and easy (the user, 2026-12-04: "I always keep the bots
        // set at hard and they change to medium without warning!")
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,0,1,0;,,,;strengths=/Hard/Hard/Medium");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("2|2|1", 0),
            (
                string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value"))),
                lobby.FindAll(".strength-error").Count
            )
        );
    }

    [Fact]
    public void Render_WhenTheBotRememberedIsNoLongerOffered_ChoosesAnyOfItsStrength()
    {
        // Arrange - Red hard, with a bot no longer offered
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,0,1,2;,,,gone");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(string.Empty, lobby.Find("select.pick").GetAttribute("value"));
    }

    [Fact]
    public void Render_WhenTheSeatsRememberedNoLongerAllFit_KeepsEachStrengthWithABotLeftAndTheRestAnError()
    {
        // Arrange - every other seat hard, with only two hard bots now (Solomon and Oracle): before, each fell back to
        // medium, unsaid, and a game set up for hard bots seated Midas (the user's report of 2026-12-04, e5e84868)
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,2,2,2;,,,");

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert - Green, then Yellow and Red: Yellow and Green hard, Red at no strength, an error, at the seat and on
        // the tab, marked apart from a warning, and no game started until the player chooses (the user, 2026-12-04:
        // "If it must change, it is not a warning but an error")
        Assert.Equal(
            ("2|2|-3", "Hard", "Hard: none left", 1, true, 0, true),
            (
                string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value"))),
                lobby.Find(".strength-error[role=alert] .asked-strength").TextContent,
                lobby.FindAll("select.strength")[2].Children[0].TextContent,
                lobby.FindAll(".strength-error").Count,
                lobby.FindAll("button.setup-tab .tab-error").Count == 1,
                lobby.FindAll(".tab-warning, .strength-warning").Count,
                lobby.Find("button.create").HasAttribute("disabled")
            )
        );
    }

    [Fact]
    public void ByStrength_WhenTheSeatInErrorIsChosen_ClearsTheErrorAndMayStart()
    {
        // Arrange - Red in error, asked for hard, as above
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,2,2,2;,,,");
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act - Red set to easy by the player
        lobby.FindAll("select.strength")[2].Change("0");

        // Assert
        Assert.Equal(
            (0, 0, false),
            (
                lobby.FindAll(".strength-error").Count,
                lobby.FindAll("button.setup-tab .tab-error").Count,
                lobby.Find("button.create").HasAttribute("disabled")
            )
        );
    }

    [Fact]
    public void ByStrength_WhenAnotherSeatLeavesABotFreeForTheSeatInError_GivesItThatStrengthAndClearsTheError()
    {
        // Arrange - Red in error, asked for hard, as above, both hard bots at Yellow and Green (the user's report
        // 0ca5f34e of 2026-12-05: a warning, once shown, sometimes stayed after the value was fixed)
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,2,2,2;,,,");
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act - Green set to medium, leaving a hard bot free
        lobby.FindAll("select.strength")[0].Change("1");

        // Assert - Red hard, as asked, and no error left
        Assert.Equal(
            ("1|2|2", 0, 0, false),
            (
                string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value"))),
                lobby.FindAll(".strength-error").Count,
                lobby.FindAll("button.setup-tab .tab-error").Count,
                lobby.Find("button.create").HasAttribute("disabled")
            )
        );
    }

    [Fact]
    public void Change_WhenAnotherSizeDoesNotOfferTheBotChosen_SetsItAsideWarnedOfAndChoosesItAgainBack()
    {
        // Arrange - the user's report 0ca5f34e of 2026-12-05: switching sizes back and forth, the bots sometimes
        // changed without warning; Oberon and Titania rated at the small size only, Puck at the large only, bots
        // unrated left out; Oberon chosen for a seat
        this._page.Server.MoreRulesets = [.. GrandSizes.Select(ruleset => ruleset with { IsDealt = true })];
        this._page.Server.MoreBots = Fairies;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.game").Change("grand-legions");
        lobby.Find("select.unconfirmed").Change(nameof(UnconfirmedBots.LeftOut));
        lobby.Find("select.pick").Change("oberon");

        // Act - the large size, where Oberon is not offered, then the small again
        lobby.Find("select.size").Change("grand-legions-large");
        (string? pickThere, string warned, int tabWarnings) = (
            lobby.FindAll("select.pick") is [var first, ..] ? first.GetAttribute("value") : null,
            lobby.Find(".pick-warning .set-aside").TextContent.Trim(),
            lobby.FindAll("button.setup-tab .tab-warning").Count
        );
        lobby.Find("select.size").Change("grand-legions-small");

        // Assert - any bot there, warned of, by the seat and on its tab; Oberon chosen again back, the warning gone
        Assert.Equal(
            (string.Empty, "Oberon not here", 1, "oberon", 0),
            (
                pickThere ?? string.Empty,
                warned,
                tabWarnings,
                lobby.Find("select.pick").GetAttribute("value"),
                lobby.FindAll(".pick-warning").Count
            )
        );
    }

    [Fact]
    public void Change_WhenTheSeatWithABotSetAsideIsGivenAStrength_ForgetsIt()
    {
        // Arrange - Oberon set aside for the first seat at the large size, as above, after going back and forth
        this._page.Server.MoreRulesets = [.. GrandSizes.Select(ruleset => ruleset with { IsDealt = true })];
        this._page.Server.MoreBots = Fairies;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.game").Change("grand-legions");
        lobby.Find("select.unconfirmed").Change(nameof(UnconfirmedBots.LeftOut));
        lobby.Find("select.pick").Change("oberon");
        lobby.Find("select.size").Change("grand-legions-large");
        lobby.Find("select.size").Change("grand-legions-small");
        lobby.Find("select.size").Change("grand-legions-large");

        // Act - the first seat chosen for a person by the player, then the small size again
        lobby.FindAll("select.strength")[0].Change("-1");
        lobby.Find("select.size").Change("grand-legions-small");

        // Assert - nothing set aside any more, nor Oberon chosen again
        Assert.Equal(
            (0, false),
            (
                lobby.FindAll(".pick-warning").Count,
                lobby.FindAll("select.pick").Any(pick => pick.GetAttribute("value") == "oberon")
            )
        );
    }

    [Fact]
    public void ByStrength_WhenTheBotsAreOfferedAgain_StillSaysWhichSeatHasNoBotLeftAtItsStrength()
    {
        // Arrange - Yellow for a person, Green medium, Red in error, asked for medium (Midas alone); armies dealt
        this._page.Server.IsDealt = true;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,-1,1,1;,,,");
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("select.armies").Change("random-one");

        // Assert
        Assert.Equal(
            ("1|-1|-3", "Medium"),
            (
                string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value"))),
                lobby.Find(".strength-error .asked-strength").TextContent
            )
        );
    }

    [Fact]
    public void ByStrength_WhenTheStrengthAskedIsOfferedNoMore_SaysSoAndRemembersTheSeatForAPerson()
    {
        // Arrange - Titan, the one bot rated at Grand Legions, and only at its small size, where it is hard; the first
        // other seat asked for hard there, then the large size, where no bot is rated, so all are medium
        this._page.Server.MoreRulesets = GrandSizes;
        this._page.Server.MoreBots =
        [
            new BotDto("titan", "Titan", "Strong.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("grand-legions-small", 2000),
                Grades = ImmutableDictionary<string, string>.Empty.Add("grand-legions-small", BotGrades.Hard),
            },
        ];
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.game").Change("grand-legions");
        lobby.FindAll("select.strength")[0].Change("1");
        lobby.Find("select.size").Change("grand-legions-large");
        (string error, string level) = (
            lobby.Find(".strength-error .asked-strength").TextContent,
            lobby.FindAll("select.strength")[0].GetAttribute("value")!
        );

        // Act
        lobby.Find("button.quick-game").Click();
        lobby.Find("button.quick.medium").Click();

        // Assert - remembered for a person, as the game offers hard no more
        string saved = $"{this._page.JSInterop.Invocations["zaturnava.save"]
            .Last(save => $"{save.Arguments[0]}" == "zaturnava.setup-of.grand-legions").Arguments[1]}";
        Assert.Equal(("Hard", "-3", false), (error, level, saved.Split(';')[2].Split(',').Contains("1")));
    }

    [Theory]
    [InlineData("LeftOut", false, "rated-only=1")]
    [InlineData("ByRating", true, "by-rating=1")]
    public void ByStrength_WhenBotsWithUnknownRatingsAreOfferedAnotherWay_OffersThemSoAndRemembersIt(
        string unconfirmed,
        bool isOffered,
        string kept
    )
    {
        // Arrange - Pythia, not rated, medium until it is (the user, 2026-12-04: "it should be optional whether they
        // are included as medium (default), included according to speculative ratings, or not included at all")
        this._page.Server.MoreBots = [new BotDto("pythia", "Pythia", "Thinks.", UsesAi: false)];
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        bool isOfferedAtFirst = lobby.Markup.Contains("Pythia (Elo unknown)", StringComparison.Ordinal);

        // Act
        lobby.Find("select.unconfirmed").Change(unconfirmed);
        lobby.Find("button.create").Click();

        // Assert
        string saved = $"{this._page.JSInterop.Invocations["zaturnava.save"]
            .Last(save => $"{save.Arguments[0]}" == "zaturnava.setup-of.chaturaji-2027").Arguments[1]}";
        Assert.Equal(
            (true, isOffered, true),
            (
                isOfferedAtFirst,
                lobby.Markup.Contains("Pythia", StringComparison.Ordinal),
                saved.Contains(kept, StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void Render_WhenUnconfirmedBotsWereSeatedByTheirRating_RemembersItAndKeepsTheLuckyBotAtHard()
    {
        // Arrange - Oberon, rated hard on a few games alone, picked for Red at hard, unconfirmed bots by their rating
        // (the user, 2026-12-04: "the 'lucky bot' with a currently hardly hard rating should be available for thoses
        // games. Also, the UI should remember I chose this")
        this._page.Server.MoreBots =
        [
            new BotDto("oberon", "Oberon", "Fairy.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027", 1500),
                Unconfirmed = ["chaturaji-2027"],
                Grades = ImmutableDictionary<string, string>.Empty.Add("chaturaji-2027", BotGrades.Hard),
            },
        ];
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,2,2,2;,oberon,,;by-rating=1,strengths=/Hard/Hard/Hard");

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        Assert.Equal(
            ("ByRating", "oberon"),
            (
                lobby.Find("select.unconfirmed").GetAttribute("value"),
                string.Join("", lobby.FindAll("select.pick").Select(pick => pick.GetAttribute("value")))
            )
        );
    }

    [Fact]
    public void Unconfirmed_WhenChosen_IsKeptForEveryGameWhateverItsOwnSetupSays()
    {
        // Arrange - the user, 2026-12-04: "I set 'Unconfirmed bots' to 'By their rating' and between creating games,
        // that was somehow reset"; the game's own setup, from before, as medium
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;secret=1");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.unconfirmed").SetResult("ByRating");
        IRenderedComponent<Lobby> remembered = this.ByStrength();
        string before = $"{remembered.Find("select.unconfirmed").GetAttribute("value")}";

        // Act
        remembered.Find("select.unconfirmed").Change(nameof(UnconfirmedBots.LeftOut));

        // Assert
        Assert.Equal(
            ("ByRating", "LeftOut"),
            (
                before,
                $"{this._page.JSInterop.Invocations["zaturnava.save"]
                    .Last(call => $"{call.Arguments[0]}" == "zaturnava.unconfirmed")
                    .Arguments[1]}"
            )
        );
    }

    [Fact]
    public void Render_WhenAStrengthHasOneBotAlone_NamesIt()
    {
        // Arrange - the user, 2026-12-04: "Only one bot is available for hard -- and ... I'm not even informed who
        // that is!"; Random the only easy bot, at one seat
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,0,1,1;,,,;strengths=/Easy/Medium/Medium");

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        Assert.Contains(
            "Random",
            string.Join("|", lobby.FindAll(".only-bot").Select(only => only.TextContent)),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void Resize_WhenUnconfirmedBotsAreByTheirRatingOnABoardNearestTheLarge_OffersTheLargesHardBotsAsHard()
    {
        // Arrange - the user, 2026-12-05: a custom 26 by 18 board, kingdoms 18 by 6, unconfirmed bots "By their
        // rating": Sage alone hard, though Tactician, unconfirmed, is rated hard at the large size
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("chaturaji-2027-large", "Large", 4)
            {
                Game = "chaturaji-2027",
                Size = "large",
                Board = new BoardSizeDto(12, 12, 6, 3),
            },
        ];
        this._page.Server.MoreBots =
        [
            new BotDto("sage", "Sage", "Weighs.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027-large", 2929),
                Grades = ImmutableDictionary<string, string>.Empty.Add("chaturaji-2027-large", BotGrades.Hard),
            },
            new BotDto("tactician", "Tactician", "Calculates.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027-large", 2935),
                Unconfirmed = ["chaturaji-2027-large"],
                Grades = ImmutableDictionary<string, string>.Empty.Add("chaturaji-2027-large", BotGrades.Hard),
            },
        ];
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.unconfirmed").Change(nameof(UnconfirmedBots.ByRating));

        // Act
        lobby.Find("table.board-size input.board-width").Change("26");
        lobby.Find("table.board-size input.board-height").Change("18");
        lobby.Find("table.board-size input.kingdom-width").Change("18");
        lobby.Find("table.board-size input.kingdom-depth").Change("6");
        IElement hard = lobby.FindAll("select.strength")[1].QuerySelectorAll("option")
            .Single(option => option.TextContent.Contains("Hard", StringComparison.Ordinal));
        lobby.FindAll("select.strength")[1].Change(hard.GetAttribute("value"));

        // Assert - both offered as hard
        Assert.Equal(
            "Any of them|Sage|Tactician",
            string.Join(
                "|",
                lobby.FindAll("select.strength")[1]
                    .ParentElement!.QuerySelector("select.pick")!
                    .QuerySelectorAll("option")
                    .Select(option => option.TextContent.Split(" (")[0].Trim())
            )
        );
    }

    [Fact]
    public void Create_WhenUnconfirmedBotsAreByTheirRatingOnACustomBoard_RemembersBothForTheNextGame()
    {
        // Arrange - the user, 2026-12-04: a custom 26 by 26 board, kingdoms 20 by 6, unconfirmed bots "By their
        // rating", "between creating games, that was somehow reset"
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.unconfirmed").Change(nameof(UnconfirmedBots.ByRating));
        lobby.Find("table.board-size input.board-width").Change("26");
        lobby.Find("table.board-size input.board-height").Change("26");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        string saved = $"{this._page.JSInterop.Invocations["zaturnava.save"]
            .Last(call => $"{call.Arguments[0]}" == "zaturnava.setup-of.chaturaji-2027")
            .Arguments[1]}";
        Assert.Equal(
            (true, true),
            (
                saved.Contains("by-rating=1", StringComparison.Ordinal),
                saved.Contains("board=26x26", StringComparison.Ordinal)
            )
        );
    }

    [Fact]
    public void Render_WhenABotChosenAsHardIsRatedMediumSince_WarnsOfItButStillSeatsIt()
    {
        // Arrange - Oberon chosen for a hard seat, since rated medium (the user, 2026-12-04: "the UI should show a
        // warning about this inconsistency -- comparable to playing with a budget that is not recommended, including
        // a visible indicator on the tab -- but the player should be allowed to submit and play with this")
        this._page.Server.MoreBots =
        [
            new BotDto("oberon", "Oberon", "Fairy.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027", 1150),
                Unconfirmed = ["chaturaji-2027"],
                Grades = ImmutableDictionary<string, string>.Empty.Add("chaturaji-2027", BotGrades.Medium),
            },
        ];
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,2,2,-2;,oberon,,;by-rating=1,strengths=/Hard/Hard/");
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        (string warning, bool isOnTab) = (
            lobby.Find(".strength-warning .moved-strength").TextContent.Trim(),
            lobby.FindAll(".setup-tab .tab-warning").Count == 1
        );

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            ("Now medium", true, "oberon"),
            (warning, isOnTab, this._page.Server.Created!.Bots[1])
        );
    }

    [Fact]
    public void ByStrength_WhenABotsRatingIsUnconfirmed_OffersItByThatRatingOnlyIfAsked()
    {
        // Arrange - Oberon, rated hard on a few games alone (the user, 2026-12-04: "When including according to
        // speculative ratings, Oberon and Naresuan (for examples) should show as hard bots")
        this._page.Server.MoreBots =
        [
            new BotDto("oberon", "Oberon", "Fairy.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027", 1500),
                Unconfirmed = ["chaturaji-2027"],
                Grades = ImmutableDictionary<string, string>.Empty.Add("chaturaji-2027", BotGrades.Hard),
            },
        ];
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        string before = HardBots(lobby);

        // Act
        lobby.Find("select.unconfirmed").Change("ByRating");

        // Assert
        Assert.Equal(
            ("solomon,oracle", "solomon,oracle,oberon", true),
            (before, HardBots(lobby), lobby.Markup.Contains("Oberon (Elo 1500, unconfirmed)", StringComparison.Ordinal))
        );

        // the bots the hard strength offers, by id, as a seat at it offers them to pick
        static string HardBots(IRenderedComponent<Lobby> rendered)
        {
            rendered.FindAll("select.strength")[0].Change(
                rendered.FindAll("select.strength")[0].QuerySelectorAll("option")
                    .Last(option => option.TextContent.Contains("Hard", StringComparison.Ordinal))
                    .GetAttribute("value")
            );
            return string.Join(
                ",",
                rendered.FindAll("select.pick")[0].QuerySelectorAll("option")
                    .Select(option => option.GetAttribute("value"))
                    .Where(value => value is { Length: > 0 })
            );
        }
    }

    [Fact]
    public void ByStrength_WhenAQuickGameIsStartedWithASeatInError_RemembersTheStrengthAskedForIt()
    {
        // Arrange - Red in error, asked for hard, as above
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,2,2,2;,,,");
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("button.quick-game").Click();
        lobby.Find("button.quick.medium").Click();

        // Assert
        string saved = $"{this._page.JSInterop.Invocations["zaturnava.save"]
            .Last(save => $"{save.Arguments[0]}" == "zaturnava.setup-of.chaturaji-2027").Arguments[1]}";
        Assert.Equal("2", saved.Split(';')[2].Split(',')[3]);
    }

    [Theory]
    [InlineData("-1,1,1,2", "-3|1|2")]
    [InlineData("-1,-1,1,1", "1|-1|-3")]
    public void Render_WhenTwoSeatsRememberedShareAStrengthWithOneBot_KeepsTheOthersAsTheyWere(
        string levels,
        string expected
    )
    {
        // Arrange - two seats medium, Midas alone; the third hard, or for a person
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult($"chaturaji-2027;0;{levels};,,,");

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert - Green, then Yellow and Red: one of the two medium, the other in error
        Assert.Equal(
            expected,
            string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value")))
        );
    }

    [Theory]
    [InlineData("button.create")]
    [InlineData("button.quick.medium")]
    public void Start_WhenClicked_RemembersTheGameAndHowItWasSetUp(string start)
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.colour").Change("2");
        lobby.Find(start == "button.create" ? "button.custom" : "button.quick-game").Click();

        // Act
        lobby.Find(start).Click();

        // Assert
        ImmutableDictionary<string, string> saved = this._page.JSInterop.Invocations["zaturnava.save"]
            .GroupBy(save => $"{save.Arguments[0]}", StringComparer.Ordinal)
            .ToImmutableDictionary(group => group.Key, group => $"{group.Last().Arguments[1]}", StringComparer.Ordinal);
        Assert.Equal(
            ("chaturaji-2027", true),
            (
                saved["zaturnava.last-game"],
                saved["zaturnava.setup-of.chaturaji-2027"].StartsWith("chaturaji-2027;2;", StringComparison.Ordinal)
            )
        );
    }

    [Theory]
    [InlineData("player-token", "Bea", null, "player-token")]
    [InlineData(null, "Bea", "alias-1", null)]
    [InlineData(null, null, null, null)]
    public void Play_WhenSignedInOrNot_ClaimsTheSeatAsThePlayerIfAnyAndByTheNicknameAndAliasIfAny(
        string? player,
        string? nickname,
        string? alias,
        string? expected
    )
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult(player);
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.nickname").SetResult(nickname);
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.alias").SetResult(alias);
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (expected, nickname, alias),
            (this._page.Server.ClaimedAs, this._page.Server.ClaimedBy, this._page.Server.ClaimedWith)
        );
    }

    [Fact]
    public void Play_WhenAScenarioIsChosen_StartsItWithThePlayerToMoveAndBotsElsewhere()
    {
        // Arrange
        this._page.Server.Scenarios =
        [
            new ScenarioDto("back-to-back", "chaturaji-2027", "Back to back", "Two Pawns face each other.")
            {
                Turn = "green",
            },
            new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles."),
        ];
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.scenarios").Click();
        lobby.Find("select.scenario").Change("back-to-back");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        CreateGameRequest? created = this._page.Server.Created;
        Assert.Equal(
            ("back-to-back", "chaturaji-2027", "bot|bot|person|bot", "Two Pawns face each other."),
            (
                created?.Scenario,
                created?.RulesetId,
                string.Join('|', created?.Bots.Select(bot => bot is null ? "person" : "bot") ?? []),
                lobby.Find("p.scenario-description").TextContent
            )
        );
    }

    [Fact]
    public void Play_WhenAScenarioIsChosen_SeatsNoBotThatPlaysItsOwnFamilysPieces()
    {
        // Arrange - twenty bots of families, rated at the game, beside the four plain ones: in a scenario, whose
        // armies are set, none may have its own (the user's word of 2026-11-20: they "should not be selected at
        // random")
        this._page.Server.Scenarios = [new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles.")];
        this._page.Server.MoreBots =
        [
            .. Enumerable.Range(0, 20).Select(index =>
                new BotDto($"family-{index}", $"Family {index}", "Its own.", UsesAi: false)
                {
                    Family = "Makruk",
                    Ratings = ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027", 1200 + index),
                }
            ),
        ];
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.scenarios").Click();

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (3, false),
            (
                this._page.Server.Created!.Bots.OfType<string>().Count(),
                this._page.Server.Created.Bots.Any(bot => bot?.StartsWith("family-", StringComparison.Ordinal) == true)
            )
        );
    }

    [Fact]
    public void Play_WhenAScenarioIsStarted_RemembersIt()
    {
        // Arrange
        this._page.Server.Scenarios =
        [
            new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles."),
            new ScenarioDto("back-to-back", "chaturaji-2027", "Back to back", "Two Pawns face each other."),
        ];
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.scenarios").Click();
        lobby.Find("select.scenario").Change("back-to-back");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Contains(
            this._page.JSInterop.Invocations["zaturnava.save"],
            saved => $"{saved.Arguments[0]}" == "zaturnava.scenario" && $"{saved.Arguments[1]}" == "back-to-back"
        );
    }

    [Theory]
    [InlineData("back-to-back", "Two Pawns face each other.")]
    [InlineData("gone", "Doubles.")]
    [InlineData("", "Doubles.")]
    public void Render_WhenAScenarioWasStartedBefore_ChoosesItAgainIfStillOffered(string last, string described)
    {
        // Arrange (Stated 2026-11-19: "the scenario field should remember the last scenario I played")
        this._page.Server.Scenarios =
        [
            new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles."),
            new ScenarioDto("back-to-back", "chaturaji-2027", "Back to back", "Two Pawns face each other."),
        ];
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("scenarios");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.scenario").SetResult(last);

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(described, lobby.Find("p.scenario-description").TextContent);
    }

    [Fact]
    public void Play_WhenTheScenarioIsOfAnotherSize_StartsItAtThatSize()
    {
        // Arrange - a game of two sizes, the scenario at the one not chosen
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("chaturaji-big", "Chaturaji 2027 (big)", 4)
            {
                Game = "chaturaji-2027",
                Size = "big",
                SeatNames = ["Black", "Yellow", "Green", "Red"],
            },
        ];
        this._page.Server.Scenarios = [new ScenarioDto("wide", "chaturaji-big", "Wide", "Room.")];
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.scenarios").Click();

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            ("Wide (big)", "chaturaji-big", null),
            (
                lobby.Find("select.scenario option").TextContent,
                this._page.Server.Created?.RulesetId,
                this._page.Server.Created?.Bots[0]
            )
        );
    }

    [Fact]
    public void Play_WhenTheScenarioCannotBeRead_AsksForItAtTheGameChosen()
    {
        // Arrange
        this._page.Server.Scenarios = [new ScenarioDto("broken", string.Empty, "broken", "broken.json is broken.")];
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.scenarios").Click();

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            ("broken", "chaturaji-2027"),
            (this._page.Server.Created?.Scenario, this._page.Server.Created?.RulesetId)
        );
    }

    [Fact]
    public void Lobby_WhenScenariosAreOfSeveralGames_OffersThoseOfTheChosenGameAndThoseUnreadable()
    {
        // Arrange
        this._page.Server.Scenarios =
        [
            new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles."),
            new ScenarioDto("chain", "grand-legions-medium", "Chain", "Jumps."),
            new ScenarioDto("broken", string.Empty, "broken", "broken.json cannot be read."),
        ];
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.scenarios").Click();

        // Assert
        Assert.Equal(
            ("escape,broken", 0, 0),
            (
                string.Join(
                    ",",
                    lobby.FindAll("select.scenario option").Select(option => option.GetAttribute("value"))
                ),
                lobby.FindAll("select.colour").Count,
                lobby.FindAll("button.quick").Count
            )
        );
    }

    [Fact]
    public void Lobby_WhenScenariosWereLastChosenButTheGameHasNone_SetsUpQuickGames()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("scenarios");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal((0, 3), (lobby.FindAll("button.scenarios").Count, lobby.FindAll("button.quick").Count));
    }

    [Theory]
    [InlineData(false, false, 0, false)]
    [InlineData(true, false, 1, false)]
    [InlineData(true, true, 1, true)]
    public void Play_WhenTheGameOffersPromotionAtTheSide_AsksForItCheckedByDefaultUnlessUnchecked(
        bool isOffered,
        bool isChecked,
        int shown,
        bool expected
    )
    {
        // Arrange - on by default where offered (the user's report of 2026-11-29)
        this._page.Server.MayPromoteAtSide = isOffered;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        if (isOffered && !isChecked)
        {
            lobby.Find("input.promotes-at-side").Change(false);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (shown, expected),
            (lobby.FindAll("input.promotes-at-side").Count, this._page.Server.Created?.PromotesAtSide)
        );
    }

    [Theory]
    [InlineData(false, false, 0, false)]
    [InlineData(true, false, 1, false)]
    [InlineData(true, true, 1, true)]
    public void Play_WhenTheGameRollsDice_AsksForItWithoutThemIfChecked(
        bool hasDice,
        bool isChecked,
        int shown,
        bool expected
    )
    {
        // Arrange
        this._page.Server.HasDice = hasDice;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        if (isChecked)
        {
            lobby.Find("input.no-dice").Change(true);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (shown, expected),
            (lobby.FindAll("input.no-dice").Count, this._page.Server.Created?.AreDiceOff)
        );
    }

    [Theory]
    [InlineData(false, "", 0, null)]
    [InlineData(true, "", 1, null)]
    [InlineData(true, "2", 1, 2)]
    public void Play_WhenWithoutDice_AsksForTheOpenerChosenOrNoneForOneAtRandom(
        bool isOff,
        string chosen,
        int shown,
        int? expected
    )
    {
        // Arrange - the user's request of 2026-11-19
        this._page.Server.HasDice = true;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("input.no-dice").Change(isOff);
        if (isOff)
        {
            lobby.Find("select.opener").Change(chosen);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (shown, expected),
            (lobby.FindAll("select.opener").Count, this._page.Server.Created?.Opener)
        );
    }

    [Theory]
    [InlineData(null, "", 0, null)]
    [InlineData(3, "", 1, null)]
    [InlineData(3, "5", 1, 5)]
    [InlineData(3, "0", 1, null)]
    public void Play_WhenTheGameLetsItsCreatorSetIdleRounds_AsksForThoseTyped(
        int? offered,
        string typed,
        int shown,
        int? expected
    )
    {
        // Arrange
        this._page.Server.IdleRounds = offered;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        if (typed.Length > 0)
        {
            lobby.Find("input.idle-rounds").Change(typed);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (shown, expected),
            (lobby.FindAll("input.idle-rounds").Count, this._page.Server.Created?.IdleRounds)
        );
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Play_WhenItsCreatorChoosesThatATeamWithoutLeadersLoses_AsksForItOnlyThen(bool isTicked, bool expected)
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        if (isTicked)
        {
            lobby.Find("input.lost-without-leaders").Change(true);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(expected, this._page.Server.Created?.IsLostWithoutLeaders);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("90", 90)]
    [InlineData("3", 10)]
    [InlineData("999999", 86400)]
    public void Play_WhenItsCreatorTypesAPlayersIdleTime_AsksForItWithinWhatTheServerAllows(
        string typed,
        int? expected
    )
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        if (typed.Length > 0)
        {
            lobby.Find("input.idle-seconds").Change(typed);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(expected, this._page.Server.Created?.IdleSeconds);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("45", 45)]
    [InlineData("0", 1)]
    [InlineData("999999", 86400)]
    public void Play_WhenItsCreatorTypesABotsTime_AsksForItWithinWhatTheServerAllows(string typed, int? expected)
    {
        // Arrange - the bots' own time, apart from a person's (the user, 2026-12-29)
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        if (typed.Length > 0)
        {
            lobby.Find("input.bot-seconds").Change(typed);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(expected, this._page.Server.Created?.BotSeconds);
    }

    [Theory]
    [InlineData(2, "", 1, null)]
    [InlineData(2, "3", 1, 3)]
    [InlineData(2, "0", 1, 1)]
    [InlineData(2, "9", 1, 6)]
    [InlineData(null, "", 0, null)]
    public void Play_WhenItsCreatorTypesTheStartRows_AsksForThemWithinWhatTheServerAllowsWhereArmiesHaveThem(
        int? offered,
        string typed,
        int shown,
        int? expected
    )
    {
        // Arrange
        this._page.Server.StartRows = offered;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        if (typed.Length > 0)
        {
            lobby.Find("input.start-rows").Change(typed);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (shown, expected),
            (lobby.FindAll("input.start-rows").Count, this._page.Server.Created?.StartRows)
        );
    }

    [Theory]
    [InlineData(true, "", 1, null)]
    [InlineData(true, "0", 1, null)]
    [InlineData(true, "30", 1, 30)]
    [InlineData(true, "2", 1, 5)]
    [InlineData(true, "999", 1, 120)]
    [InlineData(false, "", 0, null)]
    public void Play_WhenItsCreatorTypesAFaceOffPause_AsksForItWithinWhatTheServerAllowsWherePiecesFaceOff(
        bool hasFaceOff,
        string typed,
        int shown,
        int? expected
    )
    {
        // Arrange
        this._page.Server.HasFaceOff = hasFaceOff;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        if (typed.Length > 0)
        {
            lobby.Find("input.face-off-pause").Change(typed);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (shown, expected),
            (lobby.FindAll("input.face-off-pause").Count, this._page.Server.Created?.FaceOffPause)
        );
    }

    [Theory]
    [InlineData(true, 45)]
    [InlineData(false, null)]
    public void Render_WhenAFaceOffPauseWasSetBefore_SetsItAgainWherePiecesFaceOff(bool hasFaceOff, int? expected)
    {
        // Arrange
        this._page.Server.HasFaceOff = hasFaceOff;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;face-off-pause=45");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(expected, this._page.Server.Created?.FaceOffPause);
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(null, null)]
    public void Render_WhenTheStartRowsWereSetBefore_SetsThemAgainWhereArmiesHaveThem(int? offered, int? expected)
    {
        // Arrange
        this._page.Server.StartRows = offered;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;start-rows=4");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(expected, this._page.Server.Created?.StartRows);
    }

    [Fact]
    public void Render_WhenAPlayersIdleTimeWasSetBefore_SetsItAgain()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;turn-time=45");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(45, this._page.Server.Created?.IdleSeconds);
    }

    [Fact]
    public void Render_WhenATeamWithoutLeadersWasToLoseBefore_ChoosesItAgain()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;leaders=1");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        Assert.True(this._page.Server.Created?.IsLostWithoutLeaders);
    }

    [Theory]
    [InlineData(3, 4)]
    [InlineData(null, null)]
    public void Render_WhenIdleRoundsWereSetBefore_SetsThemAgainIfTheGameStillLetsThem(int? offered, int? expected)
    {
        // Arrange
        this._page.Server.IdleRounds = offered;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;idle=4");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(expected, this._page.Server.Created?.IdleRounds);
    }

    [Theory]
    [InlineData("2", 2)]
    [InlineData("9", null)]
    public void Render_WhenAnOpenerWasChosenBefore_ChoosesItAgainIfTheGameHasTheSeat(string seat, int? expected)
    {
        // Arrange
        this._page.Server.HasDice = true;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult($"chaturaji-2027;0;-1,1,1,1;,,,;dice-off=1,opener={seat}");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(expected, this._page.Server.Created?.Opener);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Render_WhenDiceWereTurnedOffBefore_TurnsThemOffAgainIfTheGameStillRollsThem(
        bool hasDice,
        bool expected
    )
    {
        // Arrange
        this._page.Server.HasDice = hasDice;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;dice-off=1");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(expected, this._page.Server.Created?.AreDiceOff);
    }

    /// <summary>Rivers parting the board one way or both (bits 1, 2), through the kingdoms or around (bit 4).</summary>
    private static readonly ImmutableList<TerrainAxisDto> Rivers =
    [
        new("Rivers", 0b011, [new("None", 0), new("↕ Bisect", 0b001), new("✚ Quarter", 0b011)]),
        new("Rivers flow", 0b100, [new("Through kingdoms", 0), new("Around kingdoms", 0b100)]) { Within = 0b011 },
    ];

    [Fact]
    public void Play_WhenTheCreatorChoosesNoRivers_LeavesOutHowTheyFlow()
    {
        // Arrange - around the kingdoms first, then no rivers at all (the user's word of 2026-11-20)
        this._page.Server.TerrainAxes = Rivers;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.terrain-axis")[1].Change("4");
        lobby.FindAll("select.terrain-axis")[0].Change("0");

        // Act
        lobby.Find("button.create").Click();

        // Assert - one list, on one line, and only the rivers asked for
        Assert.Equal(
            (1, 1, 0b011, 0),
            (
                lobby.FindAll("select.terrain-axis").Count,
                lobby.FindAll("label.terrain").Count,
                this._page.Server.Created?.TerrainMask,
                this._page.Server.Created?.TerrainValue
            )
        );
    }

    [Theory]
    [InlineData("", "", 0, 0)]
    [InlineData("3", "", 0b011, 0b011)]
    [InlineData("3", "4", 0b111, 0b111)]
    [InlineData("", "0", 0b100, 0)]
    public void Play_WhenTheCreatorChoosesTheRiversOrLeavesThemToChance_AsksForThemSo(
        string rivers,
        string course,
        int mask,
        int value
    )
    {
        // Arrange - asked 2026-11-19
        this._page.Server.TerrainAxes = Rivers;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        IReadOnlyList<IElement> axes = lobby.FindAll("select.terrain-axis");
        axes[0].Change(rivers);
        lobby.FindAll("select.terrain-axis")[1].Change(course);

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (2, mask, value),
            (axes.Count, this._page.Server.Created?.TerrainMask, this._page.Server.Created?.TerrainValue)
        );
    }

    [Fact]
    public void Render_WhenTheRiversWereChosenBefore_ChoosesThemAgain()
    {
        // Arrange - quartered, around the kingdoms, then the game set up afresh
        this._page.Server.IsDealt = true;
        this._page.Server.TerrainAxes = Rivers;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;terrain=7:7");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            ("3", "4", 0b111, 0b111),
            (
                lobby.FindAll("select.terrain-axis")[0].GetAttribute("value"),
                lobby.FindAll("select.terrain-axis")[1].GetAttribute("value"),
                this._page.Server.Created?.TerrainMask,
                this._page.Server.Created?.TerrainValue
            )
        );
    }

    [Fact]
    public void Render_WhenTheGamesOtherChoicesWereMadeBefore_MakesThemAgain()
    {
        // Arrange - drafted in secret, from allies too, for 150; at the side; on a 12 by 10 board
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        this._page.Server.MayPromoteAtSide = true;
        this._page.Server.SizableBoard = new BoardSizeDto(8, 8, 4, 2);
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult(
                "chaturaji-2027;0;-1,1,1,1;,,,;armies=draft-own,budget=150,secret=1,hidden=1,side=1,board=12x10x4x3"
            );

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        CreateGameRequest? created = this._page.Server.Created;
        Assert.Equal(
            (true, 150, true, true, true, new BoardSizeDto(12, 10, 4, 3)),
            (
                created?.IsDrafted,
                created?.DraftBudget,
                created?.IsDraftSecret,
                created?.IsDraftHiddenFromAllies,
                created?.PromotesAtSide,
                created?.Board
            )
        );
    }

    [Theory]
    [InlineData("armies=draft-one,budget=9999,side=1", "random-each", 0)]
    [InlineData("armies=random-one,board=12x10x4x3", "random-one", 0)]
    [InlineData("armies=nonsense,players=1", "random-each", 0)]
    [InlineData("armies=random-each,starting-points=40", "random-each", 0)]
    public void Render_WhenAChoiceRememberedIsNoLongerOffered_LeavesItAsTheGameHasIt(
        string choices,
        string armies,
        int sides
    )
    {
        // Arrange - dealt, but not drafted, nor promoting at the side; a guest, so not for players only
        this._page.Server.IsDealt = true;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;" + choices);

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (armies, sides, false, false),
            (
                lobby.Find("select.armies").GetAttribute("value"),
                lobby.FindAll("input.promotes-at-side").Count,
                this._page.Server.Created?.PromotesAtSide,
                this._page.Server.Created?.IsForPlayers
            )
        );
    }

    [Fact]
    public void Play_WhenNoScenarioIsChosen_StartsFromTheBeginning()
    {
        // Arrange
        this._page.Server.Scenarios = [new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles.")];
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal((null, 0), (this._page.Server.Created?.Scenario, lobby.FindAll("p.scenario-description").Count));
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 1)]
    public void Play_WhenAPlayerIsSignedIn_OffersToBarGuests(bool isSignedIn, bool barsGuests, int offered)
    {
        // Arrange
        if (isSignedIn)
        {
            this.SignInAsAdaAtYellow();
        }

        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[0].Change(GameStarter.PersonLevel.ToString(CultureInfo.InvariantCulture));
        if (barsGuests)
        {
            lobby.Find("input.players-only").Change(true);
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (offered, barsGuests),
            (lobby.FindAll("input.players-only").Count, this._page.Server.Created!.IsForPlayers)
        );
    }

    [Fact]
    public void Play_WhenNoSeatIsLeftOpenForAnotherPerson_NeitherOffersNorBarsGuests()
    {
        // Arrange - signed in, guests barred while a seat was open, then that seat given back to a bot (the user's
        // report 82b9efdc, #777: "we don't need a tab/dialog to customize whether those other players must be signed
        // in")
        this.SignInAsAdaAtYellow();
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[0].Change(GameStarter.PersonLevel.ToString(CultureInfo.InvariantCulture));
        lobby.Find("input.players-only").Change(true);
        lobby.FindAll("select.strength")[0].Change("0");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            (false, false),
            (
                lobby.FindAll("button.setup-tab").Any(tab => tab.TextContent.Trim() == "Players"),
                this._page.Server.Created!.IsForPlayers
            )
        );
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void ReportBug_WhenSignedInOrNot_IsOfferedOnlyToAPlayerSignedIn(bool isSignedIn, int offered)
    {
        // Arrange
        if (isSignedIn)
        {
            this.SignInAsAdaAtYellow();
        }

        // Act
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();

        // Assert
        Assert.Equal(offered, lobby.FindAll("footer button.report-bug").Count);
    }

    [Fact]
    public void ReportBug_WhenSendIsClickedAgainWhileItIsOnItsWay_SendsItOnce()
    {
        // Arrange - the user's reports of 2026-12-05 and 2026-12-09, each kept five and thirteen times over
        this.SignInAsAdaAtYellow();
        TaskCompletionSource arriving = new();
        this._page.Server.ReportArriving = arriving.Task;
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();
        lobby.Find("footer button.report-bug").Click();
        lobby.Find("textarea.bug-description").Change("Midas is still offered.");
        lobby.Find("button.send-report").Click();
        (bool isDisabled, string label) = (
            lobby.Find("button.send-report").HasAttribute("disabled"),
            lobby.Find("button.send-report").TextContent.Trim()
        );

        // Act
        lobby.Find("button.send-report").Click();
        arriving.SetResult();

        // Assert - one kept, the button saying it was on its way meanwhile
        lobby.WaitForAssertion(() =>
            Assert.Equal((true, "Sending…", 1), (isDisabled, label, this._page.Server.Reported.Count))
        );
    }

    [Fact]
    public void ReportBug_WhenSentFromTheLobby_KeepsWhatThePlayerSaysOfNoGame()
    {
        // Arrange - the user's report of 2026-11-29, #441: "there is no report functionality in the lobby"
        this.SignInAsAdaAtYellow();
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();
        lobby.Find("footer button.report-bug").Click();
        lobby.Find("textarea.bug-description").Change("The setup forgot my armies.");

        // Act
        lobby.Find("button.send-report").Click();

        // Assert
        Assert.Equal(
            (ReportBugRequest.Lobby, "player", new ReportBugRequest("The setup forgot my armies."), 1),
            (
                this._page.Server.Reported.Single().GameId,
                this._page.Server.Reported.Single().Token,
                this._page.Server.Reported.Single().Request,
                lobby.FindAll("p.reported").Count
            )
        );
    }

    [Fact]
    public void ReportBug_WhenClosed_ShowsTheLobbyAlone()
    {
        // Arrange
        this.SignInAsAdaAtYellow();
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();
        lobby.Find("footer button.report-bug").Click();

        // Act
        lobby.Find("button.close-report").Click();

        // Assert
        Assert.Empty(lobby.FindAll(".dialog.reporting"));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Render_WhenAGameIsPlayedWithoutDice_SaysSoBesideIt(bool areDiceOff, int shown)
    {
        // Arrange
        this._page.Server.Games =
        [
            this._page.Server.Games[0] with { OpenSeats = [1], AreDiceOff = areDiceOff, PlayerIds = [] },
        ];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(shown, lobby.FindAll(".games-table tbody tr span.no-dice").Count);
    }

    [Theory]
    [InlineData(false, true, "Join")]
    [InlineData(true, false, "Join")]
    [InlineData(true, true, "Sign in to join")]
    public void Render_WhenAGameIsForPlayersOnly_AsksAGuestToSignInToJoin(bool isForPlayers, bool isGuest, string shown)
    {
        // Arrange
        if (!isGuest)
        {
            this.SignInAsAdaAtYellow();
        }

        this._page.Server.Games =
        [
            this._page.Server.Games[0] with { OpenSeats = [1], IsForPlayers = isForPlayers, PlayerIds = [] },
        ];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            shown,
            lobby.Find(".games-table tbody tr :is(button.join, span.for-players)").TextContent.Trim()
        );
    }

    [Theory]
    [InlineData(false, false, null, null, "0 0 0 False False  ")]
    [InlineData(true, false, null, null, "1 2 0 False False  ")]
    [InlineData(true, false, "random-one", null, "1 2 0 True False  ")]
    [InlineData(true, true, null, null, "1 4 1 False True 75 ")]
    [InlineData(true, true, "draft-own", "30", "1 4 1 False True 30 ")]
    [InlineData(true, true, "draft-one", "30", "1 4 1 False True 30 0")]
    [InlineData(true, true, "draft-own", "", "1 4 1 False True  ")]
    [InlineData(true, true, "random-each", null, "1 4 1 False False 75 ")]
    [InlineData(true, true, "random-each", "40", "1 4 1 False False 40 ")]
    [InlineData(true, true, "random-one", "40", "1 4 1 True False 40 ")]
    public void Play_WhenTheArmiesAreDealt_AsksHowTheyComeToBe(
        bool isDealt,
        bool isDraftable,
        string? armies,
        string? budget,
        string expected
    )
    {
        // Arrange - expected: selects, options, budget boxes, alike, drafted, budget, drafter
        this._page.Server.IsDealt = isDealt;
        this._page.Server.IsDraftable = isDraftable;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        if (armies is not null)
        {
            lobby.Find("select.armies").Change(armies);
        }

        if (budget is not null)
        {
            lobby.Find("input.draft-budget").Change(budget);
        }

        int boxes = lobby.FindAll("input.draft-budget").Count;

        // Act
        lobby.Find("button.create").Click();

        // Assert
        CreateGameRequest created = this._page.Server.Created!;
        Assert.Equal(
            (expected, (string?)null),
            (
                $"{lobby.FindAll("select.armies").Count} {lobby.FindAll("select.armies option").Count} {boxes} "
                    + $"{created.AreArmiesAlike} {created.IsDrafted} {created.DraftBudget} {created.Drafter}",
                created.ArmiesOf
            )
        );
    }

    [Theory]
    [InlineData("draft-own", true, "1 True")]
    [InlineData("draft-own", false, "1 False")]
    [InlineData("draft-one", null, "0 False")]
    public void Play_WhenEachDraftsTheirOwnArmy_AsksWhetherInSecret(string armies, bool? isSecret, string expected)
    {
        // Arrange - expected: secret boxes, drafted in secret
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.armies").Change(armies);
        if (isSecret is { } secret)
        {
            lobby.Find("input.draft-secret").Change(secret);
        }

        int boxes = lobby.FindAll("input.draft-secret").Count;

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(expected, $"{boxes} {this._page.Server.Created!.IsDraftSecret}");
    }

    [Theory]
    [InlineData(true, true, "1 True True")]
    [InlineData(true, false, "1 True False")]
    [InlineData(false, null, "0 False False")]
    public void Play_WhenDraftingInSecret_AsksWhetherFromAlliesToo(bool isSecret, bool? fromAllies, string expected)
    {
        // Arrange - expected: allies boxes, drafted in secret, from allies too
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.armies").Change("draft-own");
        lobby.Find("input.draft-secret").Change(isSecret);
        if (fromAllies is { } hidden)
        {
            lobby.Find("input.draft-hidden-from-allies").Change(hidden);
        }

        int boxes = lobby.FindAll("input.draft-hidden-from-allies").Count;

        // Act
        lobby.Find("button.create").Click();

        // Assert
        CreateGameRequest created = this._page.Server.Created!;
        Assert.Equal(expected, $"{boxes} {created.IsDraftSecret} {created.IsDraftHiddenFromAllies}");
    }

    [Theory]
    [InlineData(false, 75)]
    [InlineData(true, 118)]
    public void Play_WhenTheKingdomsGrow_KeepsTheBudgetWarningOfItAndRecommendingTheServersForTheSize(
        bool isRecommendedUsed,
        int expected
    )
    {
        // Arrange - 75 points for kingdoms of 4 x 3, at most 600; for 6 x 3, as the server works them out, 118
        // recommended, at most 900, not the 112 kingdoms half as large again would make it (the user, 2026-12-20: "They
        // should have the exact same results!"): the budget never changed of itself, but warned of, on its tab and
        // beside it, the game started with it all the same (the user, 2026-12-02)
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        string before = lobby.Find("input.board-width").GetAttribute("value") ?? string.Empty;
        lobby.Find("input.board-width").Change("12");
        lobby.Find("input.board-height").Change("14");
        lobby.Find("input.kingdom-width").Change("6");
        lobby.Find("input.kingdom-depth").Change("3");
        string most = lobby.Find("input.draft-budget").GetAttribute("max") ?? string.Empty;
        string recommended = lobby.Find(".budget-warning .recommended-budget").TextContent;
        int marked = lobby.FindAll(".setup-tab .tab-warning").Count;
        if (isRecommendedUsed)
        {
            lobby.Find(".budget-warning button.use-recommended").Click();
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert - once the recommended budget is used, no longer warned of
        CreateGameRequest created = this._page.Server.Created!;
        Assert.Equal(
            ("10", "900", "118", 1, new BoardSizeDto(12, 14, 6, 3), (int?)expected, isRecommendedUsed ? 0 : 1),
            (
                before,
                most,
                recommended,
                marked,
                created.Board,
                created.DraftBudget,
                lobby.FindAll(".budget-warning").Count
            )
        );
    }

    [Theory]
    [InlineData(false, 600, "600 1 1 600")]
    [InlineData(true, 600, "600 0 1 600")]
    [InlineData(false, null, " 0 1 2147483647")]
    public void Play_WhenTheBudgetIsMoreThanAnyArmyCanUse_WarnsOfItAndAsksForTheMost(
        bool isMostUsed,
        int? limit,
        string expected
    )
    {
        // Arrange - the user's report of 2026-12-05: "I can still put numbers like 99999999999 without any warning";
        // past an int's reach, not dropped unseen; a game with no limit, nothing over it to warn of; either way the
        // budget far from the 75 recommended, so its tab still warns it looks unusual
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        this._page.Server.DraftBudgetLimit = limit;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("input.draft-budget").Change("99999999999");
        string most = string.Concat(lobby.FindAll(".budget-over .budget-limit").Select(cell => cell.TextContent));
        if (isMostUsed)
        {
            lobby.Find(".budget-over button.use-limit").Click();
        }

        // Act
        lobby.Find("button.create").Click();

        // Assert - the most, the warnings beside it and on its tab, and the budget asked for
        Assert.Equal(
            expected,
            $"{most} {lobby.FindAll(".budget-over").Count} {lobby.FindAll(".setup-tab .tab-warning").Count} "
                + $"{this._page.Server.Created!.DraftBudget}"
        );
    }

    [Fact]
    public void Play_WhenTheBudgetIsOverTheMost_OffersTheMostAndTheRecommendedTogether()
    {
        // Arrange - the user's report aa6b2eb1 (2026-12-06): "If I put 9999, I get advised use 1404. Then, if I put
        // 1404, I get advised use 211!"; both at once, either used in one step
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        this._page.Server.DraftBudgetLimit = 600;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("input.draft-budget").Change("9999");
        string shown = $"{lobby.Find(".budget-over .budget-limit").TextContent} "
            + $"{lobby.Find(".budget-over .recommended-budget").TextContent}";
        lobby.Find(".budget-over button.use-recommended").Click();

        // Act
        lobby.Find("button.create").Click();

        // Assert - the most and the recommended shown, the recommended asked for, nothing left to warn of
        Assert.Equal(
            "600 75 75 0",
            $"{shown} {this._page.Server.Created!.DraftBudget} {lobby.FindAll(".budget-warning").Count}"
        );
    }

    [Theory]
    [InlineData("75", false)]
    [InlineData("74", true)]
    [InlineData("76", true)]
    public void Render_WhenTheBudgetIsSet_WarnsOfItUnlessTheOneRecommended(string budget, bool isWarned)
    {
        // Arrange - 75 recommended (the user, 2026-12-20: "with a warning and a 'Use' button displayed when these do
        // not match")
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("input.draft-budget").Change(budget);

        // Assert
        Assert.Equal(
            (isWarned, isWarned),
            (lobby.FindAll(".budget-warning").Count == 1, lobby.FindAll(".setup-tab .tab-warning").Count == 1)
        );
    }

    [Theory]
    [InlineData("random-each", null, null, "1 1 0 0 diverse ")]
    [InlineData("random-one", "stronger", null, "1 0 0 0 stronger ")]
    [InlineData("random-each", "surprise", "4", "1 1 0 0 surprise 4")]
    [InlineData("random-each", "surprise", "0", "1 1 0 0 surprise 0")]
    [InlineData("random-each", "diverse", "5", "1 1 1 1 diverse 5")]
    [InlineData("draft-own", "random", "40", "0 0 0 0  ")]
    public void Play_WhenTheArmiesAreDealt_AsksWhatTheirPointsLeftOverDoAndWarnsOfStartingPointsFarOff(
        string armies,
        string? surplus,
        string? most,
        string expected
    )
    {
        // Arrange - the user's issue 675: 4 starting points recommended, any more warned of; expected: the select, the
        // starting points box, the warnings beside it and on its tab, and the surplus and most asked for
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.armies").Change(armies);
        if (surplus is not null && lobby.FindAll("select.surplus").Count == 1)
        {
            lobby.Find("select.surplus").Change(surplus);
        }

        if (most is not null && lobby.FindAll("input.most-starting-points").Count == 1)
        {
            lobby.Find("input.most-starting-points").Change(most);
        }

        string shown = $"{lobby.FindAll("select.surplus").Count} {lobby.FindAll("input.most-starting-points").Count} "
            + $"{lobby.FindAll(".starting-points-warning").Count} {lobby.FindAll(".setup-tab .tab-warning").Count}";

        // Act
        lobby.Find("button.create").Click();

        // Assert
        CreateGameRequest created = this._page.Server.Created!;
        Assert.Equal(expected, $"{shown} {created.Surplus} {created.MostStartingPoints}");
    }

    [Theory]
    [InlineData(4, "4", 1)]
    [InlineData(null, null, 0)]
    public void Render_WhenTheBudgetIsRaised_RecommendsTheRulesetsStartingPointsStill(
        int? told,
        string? recommended,
        int warnings
    )
    {
        // Arrange - report a5338989, 2026-12-18: a budget of 211 had 70 starting points recommended ("That seems
        // insanely high"), a fifth of it; 100 is 25 above the 75 recommended here, the ruleset's 4, or unknown
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        this._page.Server.RecommendedStartingPoints = told;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.armies").Change("random-each");
        lobby.Find("input.draft-budget").Change("100");

        // Act
        lobby.Find("input.most-starting-points").Change("40");

        // Assert - 40 warned of, if anything is recommended
        Assert.Equal(
            (recommended, warnings),
            (
                lobby.Find("input.most-starting-points").GetAttribute("placeholder"),
                lobby.FindAll(".starting-points-warning").Count
            )
        );
    }

    [Fact]
    public void Render_WhenTheKingdomsGrow_RecommendsTheServersStartingPointsForTheSize()
    {
        // Arrange - 4 starting points recommended for kingdoms of 4 x 3; for 6 x 4, as the server works them out, 6,
        // not the 8 twice the squares would make them (the user, 2026-12-20: "They should have the exact same
        // results!")
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.armies").Change("random-each");
        lobby.Find("input.board-width").Change("12");
        lobby.Find("input.board-height").Change("14");
        lobby.Find("input.kingdom-width").Change("6");

        // Act
        lobby.Find("input.kingdom-depth").Change("4");

        // Assert
        Assert.Equal("6", lobby.Find("input.most-starting-points").GetAttribute("placeholder"));
    }

    [Fact]
    public void Resize_WhenTheBoardIsBackAtTheRulesetsOwnOrOneAskedBefore_AsksTheServerNoMore()
    {
        // Arrange - 4 x 3 kingdoms the ruleset's own, 5 x 3 asked once, however often set
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("input.kingdom-width").Change("5");
        lobby.Find("input.kingdom-width").Change("4");
        string own = lobby.Find("input.draft-budget").GetAttribute("placeholder") ?? string.Empty;

        // Act
        lobby.Find("input.kingdom-width").Change("5");

        // Assert - the ruleset's own 75 at its own size, the server's 115 at 5 x 3
        Assert.Equal(
            ("75", "115", "chaturaji-2027 10x10 5x3"),
            (
                own,
                lobby.Find("input.draft-budget").GetAttribute("placeholder"),
                string.Join("|", this._page.Server.Budgeted)
            )
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Play_WhenTheServerHasNotToldOrWillNotTellTheBudgets_RecommendsNothingAndPlaysTheBudgetSet(
        bool isFailed
    )
    {
        // Arrange - 6 x 3 kingdoms asked of, the answer held or failed: nothing recommended, nothing warned of, the
        // game started with the budget set all the same (the user, 2026-12-20: "The budget requested in the form is
        // the budget which should be used!")
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.armies").Change("random-each");
        lobby.Find("input.draft-budget").Change("90");
        if (isFailed)
        {
            this._page.Server.BudgetFailure = new HttpRequestException("The server is away.");
        }
        else
        {
            this._page.Server.HeldBudget = new TaskCompletionSource<BoardBudgetDto>();
        }

        lobby.Find("input.kingdom-width").Change("6");
        IElement box = lobby.Find("input.draft-budget");
        string? points = lobby.Find("input.most-starting-points").GetAttribute("placeholder");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            ((string?)null, (string?)null, (string?)null, 0, "chaturaji-2027 10x10 6x3", (int?)90),
            (
                box.GetAttribute("placeholder"),
                box.GetAttribute("max"),
                points,
                lobby.FindAll(".budget-warning").Count,
                string.Join("|", this._page.Server.Budgeted),
                this._page.Server.Created?.DraftBudget
            )
        );
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Resize_WhenTheBoardCannotBePlayedOrTheGameHasNoBudget_AsksTheServerNothing(
        bool isDraftable,
        bool isPlayable
    )
    {
        // Arrange - kingdoms 8 wide overlap on a 10 x 10 board; 5 wide do not, but a game not drafted has no budget
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = isDraftable;
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("input.kingdom-width").Change(isPlayable ? "5" : "8");

        // Assert
        Assert.Empty(this._page.Server.Budgeted);
    }

    [Fact]
    public async Task Resize_WhenTheServerTellsTheBudgetsLater_ShowsThemThen()
    {
        // Arrange - 5 x 3 kingdoms, the answer held
        TaskCompletionSource<BoardBudgetDto> held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        this._page.Server.HeldBudget = held;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        await lobby.Find("input.kingdom-width").ChangeAsync(new ChangeEventArgs { Value = "5" });

        // Act - on the page's own dispatcher, as the server's answer would come
        await lobby.InvokeAsync(() => held.SetResult(new BoardBudgetDto { DraftBudget = 140, DraftBudgetLimit = 750 }));
        _ = await held.Task;

        // Assert - the 75 set now warned of, beside the 140 recommended
        await lobby.WaitForAssertionAsync(() =>
            Assert.Equal(
                ("140", "750", "140"),
                (
                    lobby.Find("input.draft-budget").GetAttribute("placeholder"),
                    lobby.Find("input.draft-budget").GetAttribute("max"),
                    lobby.Find(".budget-warning .recommended-budget").TextContent
                )
            )
        );
    }

    [Fact]
    public void Play_WhenTheStartingPointsRecommendedAreUsed_AsksForThemAndWarnsNoMore()
    {
        // Arrange - 4 recommended, 40 set
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.armies").Change("random-each");
        lobby.Find("input.most-starting-points").Change("40");
        string recommended = lobby.Find(".starting-points-warning .recommended-starting-points").TextContent.Trim();
        lobby.Find(".starting-points-warning button.use-recommended-starting-points").Click();

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal(
            "4 4 0",
            $"{recommended} {this._page.Server.Created!.MostStartingPoints} "
                + $"{lobby.FindAll(".starting-points-warning").Count}"
        );
    }

    [Theory]
    [InlineData("surplus=random,starting-points=9", "random 9", true)]
    [InlineData("surplus=nonsense", "diverse ", false)]
    public void Render_WhenTheSurplusWasRemembered_RestoresItAndRemembersItOnlyIfNotTheDefault(
        string choices,
        string expected,
        bool isSaved
    )
    {
        // Arrange
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup-of.chaturaji-2027")
            .SetResult("chaturaji-2027;0;-1,1,1,1;,,,;armies=random-each," + choices);
        IRenderedComponent<Lobby> lobby = this.Render();
        string shown = $"{lobby.Find("select.surplus").GetAttribute("value")} "
            + $"{lobby.Find("input.most-starting-points").GetAttribute("value")}";

        // Act
        lobby.Find("button.create").Click();

        // Assert
        string kept = $"{this._page.JSInterop.Invocations["zaturnava.save"]
            .Last(save => $"{save.Arguments[0]}" == "zaturnava.setup-of.chaturaji-2027").Arguments[1]}";
        Assert.Equal(
            (expected, isSaved, isSaved),
            (
                shown,
                kept.Contains("surplus=random", StringComparison.Ordinal),
                kept.Contains("starting-points=9", StringComparison.Ordinal)
            )
        );
    }

    [Theory]
    [InlineData("8", true)]
    [InlineData("7", false)]
    public void Play_WhenTheKingdomsWouldOverlapOrNot_SaysSoAndAsksForNoGameOrPlays(string width, bool isWrong)
    {
        // Arrange - a 10 x 10 board, kingdoms 3 deep (playtest 2026-11-15, H3)
        this._page.Server.IsDealt = true;
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("input.kingdom-width").Change(width);

        // Assert
        Assert.Equal(
            (isWrong, isWrong, isWrong),
            (
                lobby.FindAll(".board-problem").Count == 1,
                lobby.Find("button.create").HasAttribute("disabled"),
                lobby.FindAll(".board-problem")
                    .Any(problem => problem.TextContent.Contains("(11)", StringComparison.Ordinal))
            )
        );
    }

    [Fact]
    public void Play_WhenTheKingdomsAreSetInAGameNotDrafted_AsksForNoBudget()
    {
        // Arrange - armies dealt at random, never drafted
        this._page.Server.IsDealt = true;
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("input.kingdom-width").Change("5");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        CreateGameRequest created = this._page.Server.Created!;
        Assert.Equal((new BoardSizeDto(10, 10, 5, 3), (int?)null), (created.Board, created.DraftBudget));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Quick_WhenTheGameOffersPromotionAtTheSideOrNot_AsksForItWhereOffered(bool isOffered)
    {
        // Arrange - on by default where offered (the user's report of 2026-11-29)
        this._page.Server.MayPromoteAtSide = isOffered;
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.quick.medium").Click();

        // Assert
        Assert.Equal(isOffered, this._page.Server.Created!.PromotesAtSide);
    }

    [Fact]
    public void Quick_WhenACustomBoardWasSet_OffersNoBoardOfOnesOwnAndPlaysTheNearestStandardSize()
    {
        // Arrange - the user's report f448e6b9, 2026-12-23, #776: quick "doesn't need to offer custom board sizes or
        // toggling the use of unconfirmed bots"; a board of one's own set under Custom, the large size nearest it
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("chaturaji-2027-large", "Large", 4)
            {
                Game = "chaturaji-2027",
                Size = "large",
                Board = new BoardSizeDto(12, 12, 6, 3),
            },
        ];
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("table.board-size input.board-width").Change("13");
        lobby.Find("button.quick-game").Click();

        // Act
        lobby.Find("button.quick.medium").Click();

        // Assert
        CreateGameRequest created = this._page.Server.Created!;
        Assert.Equal(
            ("chaturaji-2027-large", null, 0, 0, "12"),
            (
                created.RulesetId,
                created.Board,
                lobby.FindAll("table.board-size input").Count,
                lobby.FindAll("select.unconfirmed").Count,
                lobby.Find("table.board-size.fixed td.board-width").TextContent
            )
        );
    }

    [Fact]
    public void Quick_WhenTheGameHasNoStandardSize_PlaysItsOwnBoard()
    {
        // Arrange - a game whose only size is a board of one's own
        this._page.Server.SizableBoard = new BoardSizeDto(10, 10, 4, 3);
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.quick.medium").Click();

        // Assert
        Assert.Equal(("chaturaji-2027", null), (this._page.Server.Created!.RulesetId, this._page.Server.Created.Board));
    }

    [Fact]
    public void Create_WhenJustWatched_SeatsABotOfTheStrengthChosenAtThePlayersSeatAndSitsThemAtNone()
    {
        // Arrange - the user's report f448e6b9, #776: "add 'Just watch...' to custom so users can watch games with
        // whatever configuration(s) they want"
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("li input.just-watch").Change(true);
        lobby.Find("button.create").Click();

        // Assert - a bot at every seat, the player's too, and the label says which seat they watch from
        Assert.Equal(
            (true, "You watch from"),
            (
                this._page.Server.Created!.Bots.All(bot => bot is not null),
                lobby.Find("ol.plans li .seat-name").TextContent.Trim()
            )
        );
    }

    [Theory]
    [InlineData("a person's", true)]
    [InlineData("no bot left", true)]
    [InlineData("watched, then not", false)]
    public void Create_WhenJustWatchedFromASeatWithNoBotToPlayIt_GivesItOneWithRoom(string seat, bool isPlayedByABot)
    {
        // Arrange - the seats after the player's: the ally Green at medium, Yellow at easy, Red at hard; the player's
        // own seat, Black, kept at hard, Oracle's and Solomon's. Yellow a person's, then the player's own; or Yellow
        // at hard too, leaving none for Black; or the player watching, then playing again
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        switch (seat)
        {
            case "a person's":
                lobby.FindAll("select.strength")[1].Change("-1");
                lobby.Find("select.colour").Change("1");
                break;
            case "no bot left":
                lobby.FindAll("select.strength")[1].Change("2");
                break;
            default:
                lobby.Find("li input.just-watch").Change(true);
                break;
        }

        // Act
        lobby.Find("li input.just-watch").Change(seat != "watched, then not");
        lobby.Find("button.create").Click();

        // Assert - the seat watched from played by a bot with room, every other too; else the player's, no bot's
        CreateGameRequest created = this._page.Server.Created!;
        int watched = int.Parse(lobby.Find("select.colour").GetAttribute("value")!, CultureInfo.InvariantCulture);
        Assert.Equal(
            (isPlayedByABot, true),
            (
                created.Bots[watched] is not null,
                created.Bots.Count(bot => bot is not null) == (isPlayedByABot ? 4 : 3)
            )
        );
    }

    [Fact]
    public void Create_WhenJustWatched_SetsUpEverySeatAsAnyOtherTheOneWatchedFromToo()
    {
        // Arrange - the user's report d6c40662, 2026-12-24: "it is a little weird that the first is supposed to be me
        // ... I can't specify an exact bot for that seat, only it's level -- I should be able to specify all four bots
        // and which seats they are each in"; the seat watched from, the first set up, at hard, Oracle's and Solomon's
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("li input.just-watch").Change(true);

        // Act - Solomon chosen for the seat watched from, then another seat watched from
        lobby.Find("select.pick").Change("solomon");
        lobby.Find("select.colour").Change("2");
        lobby.Find("button.create").Click();

        // Assert - every seat set up by strength, named by its seat alone, with no role, each with a bot; Solomon at
        // the first
        Assert.Equal(
            (4, false, "solomon", true),
            (
                lobby.FindAll("ol.plans select.strength").Count,
                lobby.FindAll("ol.plans li .seat-name")
                    .Skip(1)
                    .Any(name => name.TextContent.Contains(',', StringComparison.Ordinal)),
                this._page.Server.Created!.Bots[0],
                this._page.Server.Created.Bots.All(bot => bot is not null)
            )
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ByStrength_WhenTheBoardIsACustomSize_SaysTheStrengthsAreGuessedWithNoWarningOnTheTab(bool isSizable)
    {
        // Arrange - information only (the user, 2026-12-04: "should not appear as an error or a warning ... This does
        // _not_ need an indicator on the tab")
        this._page.Server.SizableBoard = isSizable ? new BoardSizeDto(10, 10, 4, 3) : null;

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        Assert.Equal(
            (isSizable ? 1 : 0, 0, 0),
            (
                lobby.FindAll(".custom-size-hint").Count,
                lobby.FindAll(".setup-tab .tab-warning").Count,
                lobby.FindAll(".setup-tab .tab-error").Count
            )
        );
    }

    [Fact]
    public void Render_WhenTheArmiesAreDrafted_ShowsTheGamesOwnBudgetToSpendAndTheMostAllowed()
    {
        // Arrange - the fake server's drafted game gives each seat 75 points, and at most 600
        this._page.Server.IsDealt = true;
        this._page.Server.IsDraftable = true;

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        IElement box = lobby.Find("input.draft-budget");
        Assert.Equal(("75", "600"), (box.GetAttribute("value"), box.GetAttribute("max")));
    }

    [Fact]
    public void Render_WhenTheServerOffersNoScenarios_OffersNoChoiceOfStart()
    {
        // Arrange - the fake server offers none

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        Assert.Empty(lobby.FindAll("select.scenario"));
    }

    [Fact]
    public void Change_WhenAnotherSizeIsChosen_KeepsTheChoicesMade()
    {
        // Arrange - the user's reports of 2026-11-29 and 2026-11-30: settings kept reverting, armies dealt one way
        // going back to each their own
        this._page.Server.MoreRulesets = [.. GrandSizes.Select(ruleset => ruleset with { IsDealt = true })];
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.game").Change("grand-legions");
        lobby.Find("select.armies").Change("random-one");

        // Act
        lobby.Find("select.size").Change("grand-legions-large");

        // Assert
        Assert.Equal("random-one", lobby.Find("select.armies").GetAttribute("value"));
    }

    [Fact]
    public void Change_WhenAnotherSizeRatesABotChosenOtherwise_KeepsItAndWarnsOfIt()
    {
        // Arrange - the user's report 6fa7e010 of 2026-12-05: Desdemona chosen for Green, then another size, "green
        // changes to 'Any of them' without warning"; Oberon medium at the medium size, hard at the large
        this._page.Server.MoreRulesets = [.. GrandSizes.Select(ruleset => ruleset with { IsDealt = true })];
        this._page.Server.MoreBots =
        [
            new BotDto("oberon", "Oberon", "Fairy.", UsesAi: false)
            {
                Ratings = ImmutableDictionary<string, int>.Empty
                    .Add("grand-legions-medium", 1500)
                    .Add("grand-legions-large", 3000),
                Grades = ImmutableDictionary<string, string>.Empty
                    .Add("grand-legions-medium", BotGrades.Medium)
                    .Add("grand-legions-large", BotGrades.Hard),
            },
        ];
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.game").Change("grand-legions");
        lobby.Find("select.pick").Change("oberon");

        // Act
        lobby.Find("select.size").Change("grand-legions-large");

        // Assert - still chosen, and now hard said
        Assert.Equal(
            ("oberon", "Now hard"),
            (
                lobby.Find("select.pick").GetAttribute("value"),
                lobby.Find(".strength-warning .moved-strength").TextContent.Trim()
            )
        );
    }

    [Fact]
    public void Quick_WhenAnotherGameAndSizeAreChosen_StartsOneOfThatGameAtThatSize()
    {
        // Arrange
        this._page.Server.MoreRulesets = GrandSizes;
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("select.game").Change("grand-legions");
        lobby.Find("select.size").Change("grand-legions-large");
        lobby.Find("button.quick.medium").Click();

        // Assert
        Assert.Equal("grand-legions-large", this._page.Server.Created?.RulesetId);
    }

    [Fact]
    public void Render_WhenNeverSetUpBefore_OffersAQuickGameAlone()
    {
        // Arrange
        this._page.Server.Scenarios = [new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles.")];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert - no Play, no plans and no scenario: each difficulty starts a game at once
        Assert.Equal(
            ("true", "Easy|Medium|Hard", 0),
            (
                lobby.Find("button.quick-game").GetAttribute("aria-pressed"),
                string.Join('|', lobby.FindAll("button.quick").Select(quick => quick.TextContent)),
                lobby.FindAll("button.create, select.strength, select.plan, select.scenario").Count
            )
        );
    }

    [Fact]
    public void Render_WhenSetUpBefore_SetsUpAsLastChosen()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult("strength");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("true", true, 0),
            (
                lobby.Find("button.custom").GetAttribute("aria-pressed"),
                lobby.FindAll("select.strength").Count > 0,
                lobby.FindAll("button.quick").Count
            )
        );
    }

    [Fact]
    public void SetUp_WhenAModeIsChosen_RemembersIt()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.custom").Click();
        lobby.Find("button.quick-game").Click();

        // Assert
        Assert.Equal(
            "strength|quick",
            string.Join(
                '|',
                this._page.JSInterop.Invocations["zaturnava.save"]
                    .Where(save => save.Arguments[0] is "zaturnava.setup")
                    .Select(save => save.Arguments[1])
            )
        );
    }

    [Fact]
    public void Quick_WhenClicked_SitsAtSomeSeatWithEachBotOnceAmongTheOthers()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.quick.medium").Click();

        // Assert - never Claude, which is paid for
        ImmutableList<string?> bots = this._page.Server.Created!.Bots;
        Assert.Equal(
            (3, 3, true, false),
            (
                bots.OfType<string>().Count(),
                bots.OfType<string>().Distinct(StringComparer.Ordinal).Count(),
                bots[this._seated!.Claim!.Seat] is null,
                bots.Contains("claude")
            )
        );
    }

    [Fact]
    public void Quick_WhenJustWatching_SeatsADifferentBotAtEverySeatAndWatches()
    {
        // Arrange - the user, 2026-12-20: a "just watch" checkbox, a game of four bots for a new user to watch
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("input.just-watch").Change(true);

        // Act
        lobby.Find("button.quick.medium").Click();

        // Assert - never Claude, which is paid for; any seat may be taken over at the table; the buttons' line as it
        // was, the choice under it, the hint saying the player watches (the user, 2026-12-20: confusing when "the text
        // changes and the buttons move")
        ImmutableList<string?> bots = this._page.Server.Created!.Bots;
        Assert.Equal(
            (4, 4, false, (SeatClaim?)null, "Quick game, bots of strength:", 1, true),
            (
                bots.OfType<string>().Count(),
                bots.OfType<string>().Distinct(StringComparer.Ordinal).Count(),
                bots.Contains("claude"),
                this._seated!.Claim,
                lobby.Find("span.quick-label").TextContent.Trim(),
                lobby.FindAll("div.quick-games + label.just-watch").Count,
                lobby.Find("p.quick-hint").TextContent.Trim().StartsWith("You watch", StringComparison.Ordinal)
            )
        );
    }

    [Theory]
    [InlineData("easy", "midas,random", "oracle|solomon")]
    [InlineData("hard", "oracle,solomon", "random")]
    public void Quick_WhenEasyOrHard_SeatsTheEasiestOrHardestEnemiesAndTheAllyTheOtherWayAbout(
        string difficulty,
        string enemies,
        string ally
    )
    {
        // Arrange - Random is easy, Midas medium, Solomon and Oracle hard; Claude, paid for, is never seated; an easy
        // game's enemies are Random and, too few easy, the easiest after, Midas, its ally a hard bot; a hard game's
        // Solomon and Oracle, its ally Random
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find($"button.quick.{difficulty}").Click();

        // Assert - whatever seat the player was given, its ally the seat two on
        ImmutableList<string?> bots = this._page.Server.Created!.Bots;
        int player = bots.IndexOf(null);
        Assert.Equal(
            (enemies, true),
            (
                string.Join(
                    ",",
                    new[] { bots[(player + 1) % 4], bots[(player + 3) % 4] }.Order(StringComparer.Ordinal)
                ),
                ally.Split('|').Contains(bots[(player + 2) % 4])
            )
        );
    }

    [Fact]
    public void Render_WhenLoaded_OffersByStrengthTheColourThenTheAllyAndEnemiesNearestMediumWithABotLeft()
    {
        // Arrange - Easy is Random alone, Medium Midas alone, Hard Solomon and Oracle; the ally gets Medium, an
        // enemy the easier of the two strengths as near, the other the one left

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        Assert.Equal(
            (
                "You play|Your ally, Green|Enemy, Yellow|Enemy, Red",
                "1|0|2",
                "Person|Your own AI|Easy bot (Elo 1000)|Medium bot (Elo 1100)|Hard bot (Elo 1250–1400)"
                    + "|Any bot (Elo 1000–1400)",
                0
            ),
            (
                SeatNames(lobby),
                string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value"))),
                string.Join('|', lobby.Find("select.strength").Children.Select(option => option.TextContent.Trim())),
                lobby.FindAll("select.plan").Count
            )
        );
    }

    [Fact]
    public void ByStrength_WhenTheRatingIsChosenInTheLobbysBar_ShowsTheStrengthsByIt()
    {
        // Arrange - the user's request of 2026-11-20: the rating system holds for the whole page; chosen in the
        // lobby's bar, not on the leaderboard (2026-11-28)
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("footer button.rating-choice").Click();

        // Assert
        Assert.Equal(
            "Person|Your own AI|Easy bot (Glicko-2 1000)|Medium bot (Glicko-2 1100)|Hard bot (Glicko-2 1250–1400)"
                + "|Any bot (Glicko-2 1000–1400)",
            string.Join('|', lobby.Find("select.strength").Children.Select(option => option.TextContent.Trim()))
        );
    }

    [Theory]
    [InlineData(0, "Rating: Elo")]
    [InlineData(1, "Rating: Glicko-2")]
    [InlineData(2, "Rating: TrueSkill")]
    [InlineData(3, "Rating: Elo")]
    public void RatingChoice_WhenClicked_ShowsTheNextSystemInTurn(int clicks, string expected)
    {
        // Arrange - a button among the page's settings, as the theme is (the user's report of 2026-11-29, #441)
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        foreach (int _ in Enumerable.Range(0, clicks))
        {
            lobby.Find("footer button.rating-choice").Click();
        }

        // Assert
        Assert.Equal(expected, lobby.Find("footer button.rating-choice").TextContent.Trim());
    }

    [Fact]
    public void ByStrength_WhenTheLeaderboardWasLastLeftAtARating_ShowsTheStrengthsByIt()
    {
        // Arrange - TrueSkill chosen on an earlier visit
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.leaderboard")
            .SetResult("rating=trueskill");

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        Assert.Equal(
            "Person|Your own AI|Easy bot (TrueSkill 11.6)|Medium bot (TrueSkill 13.7)|Hard bot (TrueSkill 16.8–19.9)"
                + "|Any bot (TrueSkill 11.6–19.9)",
            string.Join('|', lobby.Find("select.strength").Children.Select(option => option.TextContent.Trim()))
        );
    }

    [Theory]
    [InlineData("random-each", true)]
    [InlineData("random-one", false)]
    public void ByStrength_WhenEveryArmyIsAlike_OffersNoBotOfAFamily(string armies, bool expected)
    {
        // Arrange - Naresuan, of Makruk's pieces, rated 1500, the only bot so rated; armies dealt each its own, or one
        // for everyone (the user's word of 2026-11-20: such bots "should not be available for those games")
        this._page.Server.IsDealt = true;
        this._page.Server.MoreBots =
        [
            new BotDto("naresuan", "Naresuan", "Makruk's.", UsesAi: false)
            {
                Family = "Makruk+Western",
                Ratings = ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027", 1500),
            },
        ];
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("select.armies").Change(armies);

        // Assert
        Assert.Equal(
            expected,
            lobby.Find("select.strength")
                .Children.Any(option => option.TextContent.Contains("1500", StringComparison.Ordinal))
        );
    }

    [Fact]
    public void ByStrength_WhenAStrengthsBotsAllHaveSeats_OffersItToNoOtherSeat()
    {
        // Arrange - Green is Medium, Midas alone; Yellow Easy, Random alone; Red Hard, of two
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.FindAll("select.strength")[1].Change("2");

        // Assert - Hard's two bots seat Yellow and Red, Medium's one Green; Easy's is free again
        Assert.Equal(
            ("hard", "medium", "medium"),
            (
                DisabledLevels(lobby, 0),
                DisabledLevels(lobby, 1),
                DisabledLevels(lobby, 2)
            )
        );
    }

    [Fact]
    public void ByStrength_WhenTheColourLeftHasNoBotLeftAtItsStrength_MakesItAnErrorUntilChosen()
    {
        // Arrange - Black, the player's, would be Hard; Yellow and Red take both Hard bots
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[1].Change("2");

        // Act - Green, Medium, becomes the player's, and Black is left
        lobby.Find("select.colour").Change("2");

        // Assert - seats in turn after Green: Black, its ally, then Yellow and Red
        Assert.Equal(
            ("-3|2|2", "Hard"),
            (
                string.Join('|', lobby.FindAll("select.strength").Select(strength => strength.GetAttribute("value"))),
                lobby.Find(".strength-error .asked-strength").TextContent
            )
        );
    }

    [Fact]
    public void ByStrength_WhenThePlayerTakesTheSeatInError_ClearsItsError()
    {
        // Arrange - Black left in error, as above
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[1].Change("2");
        lobby.Find("select.colour").Change("2");

        // Act - Black the player's again
        lobby.Find("select.colour").Change("0");

        // Assert
        Assert.Equal(
            (0, false),
            (lobby.FindAll(".strength-error").Count, lobby.Find("button.create").HasAttribute("disabled"))
        );
    }

    [Fact]
    public void ByStrength_WhenTheColourLeftWasForAPerson_KeepsItForAPerson()
    {
        // Arrange - Yellow is left to a person, then played, then left again
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[1].Change("-1");
        lobby.Find("select.colour").Change("1");

        // Act
        lobby.Find("select.colour").Change("0");

        // Assert
        Assert.Equal("-1", lobby.FindAll("select.strength")[1].GetAttribute("value"));
    }

    [Fact]
    public void Play_WhenASeatIsForTheirOwnAi_LeavesItOpenHavingSaidHowToConnectIt()
    {
        // Arrange - Yellow is left for the player's own AI
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[1].Change("-2");
        string hint = lobby.Find("p.own-ai a").GetAttribute("href")!;

        // Act
        lobby.Find("button.create").Click();

        // Assert - the player's seat and Yellow open; bots in the other two
        Assert.Equal(
            (DocsLinks.Bots, (string?)null, 2),
            (hint, this._page.Server.Created!.Bots[1], this._page.Server.Created.Bots.OfType<string>().Count())
        );
    }

    [Fact]
    public void ByStrength_WhenOutsideBotsWereNeverIncluded_OffersNone()
    {
        // Arrange - the user's spec of 2026-12-09: humans and our own bots, by default

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        Assert.Equal(
            (false, 0),
            (
                lobby.Find("label.outside-bots input").HasAttribute("checked"),
                lobby.FindAll("select.strength")[1].QuerySelectorAll("option[value='-3']").Length
            )
        );
    }

    [Fact]
    public void IncludeOutsideBots_WhenTicked_RemembersItAndOffersThemForEachSeat()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("label.outside-bots input").Change(true);

        // Assert
        Assert.Equal(
            ("shown", 1),
            (
                $"{this._page.JSInterop.Invocations["zaturnava.save"]
                    .Last(call => $"{call.Arguments[0]}" == "zaturnava.outside-bots")
                    .Arguments[1]}",
                lobby.FindAll("select.strength")[1].QuerySelectorAll("option[value='-3']").Length
            )
        );
    }

    [Fact]
    public void Play_WhenAnOutsideBotIsPickedByName_SeatsItByName()
    {
        // Arrange - Yellow is for Ada's bot Rook, waiting now
        this._page.Server.Waiting = [new WaitingBotDto("p-rook", "Rook", "Ada")];
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.outside-bots").SetResult("shown");
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[1].Change("-3");
        lobby.Find("select.pick.outside").Change("p-rook");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal("outside:p-rook", this._page.Server.Created!.Bots[1]);
    }

    [Fact]
    public void Play_WhenASeatIsForAnyOutsideBot_LeavesItToChance()
    {
        // Arrange - Yellow is for whichever outside bot is waiting
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.outside-bots").SetResult("shown");
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[1].Change("-3");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal("outside", this._page.Server.Created!.Bots[1]);
    }

    [Fact]
    public void IncludeOutsideBots_WhenUnticked_SeatsOneOfOursWhereAnOutsideBotWas()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.outside-bots").SetResult("shown");
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[1].Change("-3");

        // Act
        lobby.Find("label.outside-bots input").Change(false);

        // Assert
        Assert.False(
            int.Parse(
                lobby.FindAll("select.strength")[1].GetAttribute("value")!,
                CultureInfo.InvariantCulture
            ) < 0
        );
    }

    [Fact]
    public void ByStrength_WhenNoSeatIsForTheirOwnAi_SaysNothingOfConnectingOne()
    {
        // Arrange - nothing beyond the seats set up by strength

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        Assert.Empty(lobby.FindAll("p.own-ai"));
    }

    [Fact]
    public void Play_WhenABotWasChosenForTheColourTakenSinceAndForAnotherSeat_SeatsItOnce()
    {
        // Arrange - Oracle chosen for Red; Red taken, so Black, left, may choose it; then Green taken instead
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.pick")[0].Change("oracle");
        lobby.Find("select.colour").Change("3");
        lobby.FindAll("select.pick")[0].Change("oracle");
        lobby.Find("select.colour").Change("2");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        ImmutableList<string> bots = [.. this._page.Server.Created!.Bots.OfType<string>()];
        Assert.Equal(bots.Count, bots.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void ByStrength_WhenAnotherColourIsChosen_PutsItsAllyFirstThenItsEnemiesInTurn()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("select.colour").Change("1");

        // Assert
        Assert.Equal("You play|Your ally, Red|Enemy, Green|Enemy, Black", SeatNames(lobby));
    }

    [Fact]
    public void Play_WhenSetUpByStrength_SitsAtTheColourWithBotsAsStrongAsChosen()
    {
        // Arrange - Green's ally is Black, a person; Yellow is easy (Random), Red hard (Solomon or Oracle)
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.Find("select.colour").Change("2");
        lobby.FindAll("select.strength")[0].Change("-1");
        lobby.FindAll("select.strength")[1].Change("2");
        lobby.FindAll("select.strength")[2].Change("0");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        ImmutableList<string?> bots = this._page.Server.Created!.Bots;
        Assert.Equal(
            ("random", true, 2),
            (bots[1], (bots[0], bots[2], bots[3]) is (null, null, "solomon" or "oracle"), this._seated!.Claim!.Seat)
        );
    }

    [Fact]
    public void ByStrength_WhenAStrengthHasSeveralBots_OffersAChoiceOfThemOrAny()
    {
        // Arrange - Black plays; the seats go Green, Yellow, Red; medium is Midas alone, hard Solomon and Oracle
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.FindAll("select.strength")[2].Change("2");

        // Assert
        Assert.Equal(
            (1, "Any of them|Solomon (Elo 1250)|Oracle (Elo 1400)"),
            (
                lobby.FindAll("select.pick").Count,
                string.Join('|', lobby.Find("select.pick").Children.Select(option => option.TextContent.Trim()))
            )
        );
    }

    [Fact]
    public void Play_WhenABotOfTheStrengthIsChosen_SeatsThatOne()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[2].Change("2");
        lobby.Find("select.pick").Change("oracle");

        // Act
        lobby.Find("button.create").Click();

        // Assert
        Assert.Equal("oracle", this._page.Server.Created!.Bots[3]);
    }

    [Fact]
    public void ByStrength_WhenABotIsChosenForOneSeat_CannotBeChosenForAnother()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[1].Change("2");
        lobby.FindAll("select.strength")[2].Change("2");

        // Act
        lobby.FindAll("select.pick")[1].Change("oracle");

        // Assert
        Assert.Equal(
            (true, false),
            (
                lobby.FindAll("select.pick")[0].QuerySelector("option[value=oracle]")!.HasAttribute("disabled"),
                lobby.FindAll("select.pick")[1].QuerySelector("option[value=oracle]")!.HasAttribute("disabled")
            )
        );
    }

    [Fact]
    public void ByStrength_WhenTheStrengthChanges_ForgetsTheBotChosen()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("select.strength")[2].Change("2");
        lobby.Find("select.pick").Change("oracle");

        // Act
        lobby.FindAll("select.strength")[2].Change("-1");
        lobby.FindAll("select.strength")[2].Change("2");

        // Assert
        Assert.Equal(string.Empty, lobby.Find("select.pick").GetAttribute("value"));
    }

    [Fact]
    public void Custom_WhenChosenAfterQuick_OffersEachSeatsStrengthInsteadOfQuickGames()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.custom").Click();

        // Assert
        Assert.Equal((0, 3), (lobby.FindAll("button.quick").Count, lobby.FindAll("select.strength").Count));
    }

    [Fact]
    public void Join_WhenClicked_ClaimsThatSeat()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.join").Click();

        // Assert
        Assert.Equal(new Seating(FakeGameServer.GameId, new SeatClaim(1, "secret")), this._seated);
    }

    [Fact]
    public void Watch_WhenClicked_WatchesTheGame()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.watch").Click();

        // Assert - an icon, the word for a screen reader (the user's word of 2026-11-20)
        Assert.Equal(
            (Seating.Watching(FakeGameServer.GameId), "Watch", "\U0001F440"),
            (
                this._seated,
                lobby.Find("button.watch").GetAttribute("aria-label"),
                lobby.Find("button.watch").TextContent.Trim()
            )
        );
    }

    [Fact]
    public void Render_WhenGamesAreListed_GivesEachSeatAColumnAndEachFactACell()
    {
        // Arrange - Ada away at Black, Yellow and Red open, a bot at Green (playtest 2026-11-15, H4)
        this._page.Server.Games = [this._page.Server.Games[0] with { Moves = 12, AwaySeats = [0] }];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            (
                "Black|Yellow|Green|Red|Next|Last change|Actions",
                "Ada away|Join|random|Join|-|-"
            ),
            (
                string.Join('|', lobby.FindAll(".games-table th").Select(heading => heading.TextContent.Trim())),
                Cells(lobby, ".games-table tbody td:not(.game-actions)")
            )
        );
    }

    [Theory]
    [InlineData(false, 2, "Green")]
    [InlineData(true, 2, "-")]
    [InlineData(false, null, "-")]
    public void Render_WhenAGameIsUnderWay_SaysWhichSeatDecidesNext(bool isOver, int? deciding, string expected)
    {
        // Arrange - every seat taken, Green to decide, or the game over, or who decides not kept
        this._page.Server.Games =
        [
            this._page.Server.Games[0] with { OpenSeats = [], IsOver = isOver, DecidingSeat = deciding },
        ];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(expected, lobby.Find(".games-table td.next").TextContent.Trim());
    }

    [Fact]
    public void Resume_WhenThisBrowserHeldASeat_GoesBackToIt()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.seat." + FakeGameServer.GameId)
            .SetResult("2 kept");
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.resume").Click();

        // Assert
        Assert.Equal(new Seating(FakeGameServer.GameId, new SeatClaim(2, "kept")), this._seated);
    }

    [Fact]
    public void TakeBack_WhenThePlayerSignedInClaimedASeatThisBrowserDoesNotHold_TakesItBackForANewToken()
    {
        // Arrange
        this.SignInAsAdaAtYellow();
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.take-back").Click();

        // Assert
        Assert.Equal(
            ("Back to Yellow", new Seating(FakeGameServer.GameId, new SeatClaim(1, FakeGameServer.Token))),
            (lobby.Find("button.take-back").GetAttribute("aria-label"), this._seated)
        );
        Assert.Contains($"take back {FakeGameServer.GameId} 1 player", this._page.Server.Calls);
    }

    [Theory]
    [InlineData(null, "take back", FakeGameServer.Token)]
    [InlineData("1 kept", "resume", "kept")]
    [InlineData("2 kept", "take back", FakeGameServer.Token)]
    public void BackTo_WhenAGameWaitsForThePlayer_GoesBackToTheSeatHeldHereElseTakesItBack(
        string? held,
        string how,
        string token
    )
    {
        // Arrange
        this.SignInAsAdaAtYellow();
        this._page.Server.Awaited = this._page.Server.Awaited.SetItem(
            "player",
            [new AwaitedGameDto(this._page.Server.Games[0], 1)]
        );
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.seat." + FakeGameServer.GameId)
            .SetResult(held);
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.awaited-resume").Click();

        // Assert
        Assert.Equal(
            ("Back to Yellow", new Seating(FakeGameServer.GameId, new SeatClaim(1, token)), how == "take back"),
            (
                lobby.Find("button.awaited-resume").GetAttribute("aria-label"),
                this._seated,
                this._page.Server.Calls.Contains($"take back {FakeGameServer.GameId} 1 player")
            )
        );
    }

    [Theory]
    [InlineData(false, 1, null, "")]
    [InlineData(true, 0, false, "hidden")]
    public void HideScenarios_WhenTickedOrNot_HidesGamesStartedFromScenariosFromBothListsAndRemembersIt(
        bool hidden,
        int awaited,
        bool? listed,
        string remembered
    )
    {
        // Arrange - a development server's, with a scenario game waiting for the player (the user's request of
        // 2026-11-19)
        this.SignInAsAdaAtYellow();
        this._page.Server.Scenarios = [new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles.")];
        this._page.Server.Awaited = this._page.Server.Awaited.SetItem(
            "player",
            [new AwaitedGameDto(this._page.Server.Games[0] with { IsScenario = true }, 1)]
        );
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("input.hide-scenarios").Change(hidden);

        // Assert
        Assert.Equal(
            (awaited, listed, remembered),
            (
                lobby.FindAll(".awaited").Count,
                this._page.Server.Listed?.Scenario,
                $"{this._page.JSInterop.Invocations["zaturnava.save"]
                    .Last(saved => $"{saved.Arguments[0]}" == "zaturnava.games-list")
                    .Arguments[1]}".Contains("scenarios=hidden", StringComparison.Ordinal)
                    ? "hidden"
                    : string.Empty
            )
        );
    }

    [Fact]
    public void RemoveScenarioGames_WhenConfirmed_LetsGoOfThemAndListsTheGamesAgain()
    {
        // Arrange - a development server's, with a scenario game (the user's requests of 2026-11-19, and of
        // 2026-11-20: asked again before)
        this.SignInAsAdaAtYellow();
        this.WithAScenarioGame();
        IRenderedComponent<Lobby> lobby = this.Render();
        int listings = this._page.Server.Calls.Count(call => call == "list");
        lobby.Find("button.remove-scenario-games").Click();
        string asked = lobby.Find(".confirm-removal").TextContent;

        // Act
        lobby.Find("button.removal-confirmed").Click();

        // Assert
        Assert.Equal(
            (true, 1, listings + 1),
            (
                asked.Contains("Delete all 1 games started from scenarios?", StringComparison.Ordinal),
                this._page.Server.ScenarioGamesRemoved,
                this._page.Server.Calls.Count(call => call == "list")
            )
        );
    }

    [Fact]
    public void RemoveScenarioGames_WhenKept_DeletesNothingAndOffersItAgain()
    {
        // Arrange
        this.WithAScenarioGame();
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.remove-scenario-games").Click();

        // Act
        lobby.Find("button.removal-cancelled").Click();

        // Assert
        Assert.Equal(
            (0, 1, 0),
            (
                this._page.Server.ScenarioGamesRemoved,
                lobby.FindAll("button.remove-scenario-games").Count,
                lobby.FindAll(".confirm-removal").Count
            )
        );
    }

    [Fact]
    public void Render_WhenNoGameStartedFromAScenario_OffersNotToDeleteThem()
    {
        // Arrange - a development server's, its games none from scenarios
        this._page.Server.Scenarios = [new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles.")];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert - hiding them stays offered
        Assert.Equal(
            (1, 0),
            (lobby.FindAll("input.hide-scenarios").Count, lobby.FindAll("button.remove-scenario-games").Count)
        );
    }

    [Fact]
    public void Render_WhenTheServerOffersNoScenarios_OffersNeitherToHideNorToDeleteScenarioGames()
    {
        // Arrange - a live server's

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Empty(lobby.FindAll("input.hide-scenarios, button.remove-scenario-games"));
    }

    /// <summary>A development server's: it offers a scenario, and one of its games started from it.</summary>
    private void WithAScenarioGame()
    {
        this._page.Server.Scenarios = [new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles.")];
        this._page.Server.Games = [.. this._page.Server.Games.Select(game => game with { IsScenario = true })];
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_WhenNoGameWaitsForThePlayer_ShowsNoneWaiting(bool isKnown)
    {
        // Arrange - the player's games told, none; or not told, the token standing for no one by then
        this.SignInAsAdaAtYellow();
        this._page.Server.Awaited = isKnown ? [] : this._page.Server.Awaited.SetItem("player", null);

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Empty(lobby.FindAll(".awaited"));
    }

    [Fact]
    public void Render_WhenThePlayerSignedInPlaysNoSeat_OffersNoneToTakeBack()
    {
        // Arrange
        this.SignInAsAdaAtYellow();
        this._page.Server.Players = this._page.Server.Players.SetItem("player", new PlayerDto("bob", "Bob"));

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Empty(lobby.FindAll("button.take-back"));
    }

    [Fact]
    public void TakeBack_WhenRefused_SaysWhyAndStaysInTheLobby()
    {
        // Arrange
        this.SignInAsAdaAtYellow();
        IRenderedComponent<Lobby> lobby = this.Render();
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.Forbidden, "Not your seat.");

        // Act
        lobby.Find("button.take-back").Click();

        // Assert
        Assert.Equal(
            ((Seating?)null, "Not your seat."),
            (this._seated, lobby.Find("p.problem").TextContent)
        );
    }

    [Fact]
    public void Resume_WhenThePlayerSignedInOrChoseANicknameSince_SaysSoAtTheSeat()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.seat." + FakeGameServer.GameId)
            .SetResult("2 kept");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult("player");
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.nickname").SetResult("Ada");
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.resume").Click();

        // Assert
        Assert.Equal([$"{FakeGameServer.GameId} 2 kept player Ada"], this._page.Server.Identified);
    }

    [Fact]
    public void Resume_WhenTheSeatCannotBeSaidToBeHeldAnew_GoesBackToItAsItWas()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.seat." + FakeGameServer.GameId)
            .SetResult("2 kept");
        IRenderedComponent<Lobby> lobby = this.Render();
        this._page.Server.Failure = new GameRequestRefusedException(Refusal.Forbidden, "Signed out.");

        // Act
        lobby.Find("button.resume").Click();

        // Assert
        Assert.Equal(
            (new Seating(FakeGameServer.GameId, new SeatClaim(2, "kept")), (string?)null),
            (this._seated, lobby.FindAll("p.problem").Count == 0 ? null : "a problem shown")
        );
    }

    [Fact]
    public void Render_WhenThisBrowserHeldASeat_NamesIt()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.seat." + FakeGameServer.GameId)
            .SetResult("2 kept");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("Back to Green", "Back to Green", "↩"),
            (
                lobby.Find("button.resume").GetAttribute("aria-label"),
                lobby.Find("button.resume").GetAttribute("title"),
                lobby.Find("button.resume").TextContent.Trim()
            )
        );
    }

    [Fact]
    public void Render_WhenAGameIsOver_OffersNothingToDoInIt()
    {
        // Arrange
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.seat." + FakeGameServer.GameId)
            .SetResult("2 kept");
        this._page.Server.Games = [this._page.Server.Games[0] with { IsOver = true }];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("Over", 0),
            (
                lobby.Find("span.over").TextContent,
                lobby.FindAll("button.watch, button.join, button.resume").Count
            )
        );
    }

    [Fact]
    public void Render_WhenTheRulesetNamesNoSeats_NumbersThem()
    {
        // Arrange
        this._page.Server.Games = [this._page.Server.Games[0] with { SeatNames = [] }];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("Join as seat 2", "seat 1"),
            (lobby.Find("button.join").GetAttribute("aria-label"), lobby.Find(".games-table th.seat").TextContent)
        );
    }

    [Fact]
    public void Render_WhenThisBrowserHeldNoSeat_OffersNoReturn()
    {
        // Arrange - nothing remembered

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Empty(lobby.FindAll("button.resume"));
    }

    [Fact]
    public void Render_WhenTheServerCannotBeReached_SaysWhy()
    {
        // Arrange
        this._page.Server.Failure = new HttpRequestException("The server is asleep.");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert - none but the page's own, in its bar
        Assert.Equal(
            ("The server is asleep.", 0),
            (lobby.Find("p.problem").TextContent, lobby.FindAll("button").Count - lobby.FindAll("footer button").Count)
        );
    }

    [Fact]
    public void Render_WhenLoaded_ListsTheFirstPageOfTheGamesWaitingForPlayers()
    {
        // Arrange - nothing beyond the server

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            (Waiting(), "waiting", 0),
            (this._page.Server.Listed, lobby.Find("select.filter-state").GetAttribute("value"), Pages(lobby))
        );
    }

    [Theory]
    [InlineData("waiting", true)]
    [InlineData("in-progress", false)]
    [InlineData("not-over", null)]
    public void FilterState_WhenChosen_ListsTheGamesWaitingForPlayersOrUnderWayOrEither(string state, bool? open)
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("select.filter-state").Change(state);

        // Assert
        Assert.Equal(
            (Waiting() with { Open = open }, state),
            (this._page.Server.Listed, lobby.Find("select.filter-state").GetAttribute("value"))
        );
    }

    [Fact]
    public void FilterState_WhenAPlayerSignedInChoosesMine_ListsTheirGamesUntilAnotherIsChosen()
    {
        // Arrange
        this.SignInAsAdaAtYellow();
        IRenderedComponent<Lobby> lobby = this.Render();
        string offered =
            string.Join('|', lobby.FindAll("select.filter-state option").Select(option => option.TextContent));

        // Act
        lobby.Find("select.filter-state").Change("mine");
        (GameListQuery?, string?) mine =
            (this._page.Server.Listed, lobby.Find("select.filter-state").GetAttribute("value"));
        lobby.Find("select.filter-state").Change("waiting");

        // Assert
        Assert.Equal(
            (
                "Any not over|Waiting for players|In progress|Mine",
                (Waiting() with { Open = null, Player = "ada" }, "mine"),
                Waiting()
            ),
            (offered, mine, this._page.Server.Listed)
        );
    }

    [Fact]
    public void FilterState_WhenRendered_OffersNoGamesOver()
    {
        // Arrange - nothing beyond the server

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            "Any not over|Waiting for players|In progress",
            string.Join('|', lobby.FindAll("select.filter-state option").Select(option => option.TextContent))
        );
    }

    [Fact]
    public void Game_WhenRendered_OffersEachGameOnceWhateverItsSizesAndListsTheOneChosenWithoutAChoiceOfSize()
    {
        // Arrange
        this._page.Server.MoreRulesets = GrandSizes;

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("Chaturaji 2027|Grand Legions", 0, 1, Waiting()),
            (
                string.Join('|', lobby.FindAll("select.game option").Select(option => option.TextContent)),
                lobby.FindAll("select.filter-size").Count,
                lobby.FindAll("select.game").Count,
                this._page.Server.Listed
            )
        );
    }

    [Fact]
    public void Game_WhenOnePlayedAtSeveralSizesIsChosen_ListsItAtAnySizeAndShowsItsLeaderboard()
    {
        // Arrange
        this._page.Server.MoreRulesets = GrandSizes;
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("select.game").Change("grand-legions");

        // Assert - the game's leaderboard, and each size's, for the sizes' own columns and filter
        Assert.Equal(
            (
                Waiting() with { Game = "grand-legions" },
                "Any|small|large",
                "leaderboard grand-legions,leaderboard grand-legions-small,leaderboard grand-legions-large"
            ),
            (
                this._page.Server.Listed,
                string.Join('|', lobby.FindAll("select.filter-size option").Select(option => option.TextContent)),
                string.Join(
                    ",",
                    this._page.Server.Calls.Where(called =>
                        called.StartsWith("leaderboard grand", StringComparison.Ordinal)
                    )
                )
            )
        );
    }

    [Theory]
    [InlineData("grand-legions-large", "grand-legions-large")]
    [InlineData("", null)]
    public void FilterSize_WhenChosen_ListsTheGameAtThatSizeOrAny(string chosen, string? expected)
    {
        // Arrange
        this._page.Server.MoreRulesets = GrandSizes;
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("select.game").Change("grand-legions");

        // Act
        lobby.Find("select.filter-size").Change(chosen);

        // Assert
        Assert.Equal(Waiting() with { Ruleset = expected, Game = "grand-legions" }, this._page.Server.Listed);
    }

    [Fact]
    public void Game_WhenOneOfOneSizeIsChosenAfterASize_ListsItAndOffersNoSize()
    {
        // Arrange
        this._page.Server.MoreRulesets = GrandSizes;
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("select.game").Change("grand-legions");
        lobby.Find("select.filter-size").Change("grand-legions-large");

        // Act
        lobby.Find("select.game").Change("chaturaji-2027");

        // Assert
        Assert.Equal((Waiting(), 0), (this._page.Server.Listed, lobby.FindAll("select.filter-size").Count));
    }

    [Theory]
    [InlineData(false, "chaturaji-2027", "")]
    [InlineData(true, "chaturaji-2027", "Chaturaji 2027|Chaturaji 2027")]
    [InlineData(true, "retired", "Chaturaji 2027|retired")]
    [InlineData(true, "chaturaji-2027-large", "Chaturaji 2027|large")]
    public void Render_WhenTheGameHasSizesOrTheGamesListedDiffer_GivesEachItsSizeElseNone(
        bool hasSizes,
        string other,
        string expected
    )
    {
        // Arrange - a game at one size or more; a second game listed of the same ruleset, of one no longer offered, or
        // of a larger size: a list all of one size of a game of several sizes still says it (the user's report of
        // 2026-11-20)
        this._page.Server.MoreRulesets = hasSizes
            ?
            [
                new RulesetDto("chaturaji-2027-large", "Chaturaji 2027 (large)", 4)
                {
                    Game = "chaturaji-2027",
                    GameName = "Chaturaji 2027",
                    Size = "large",
                },
            ]
            : [];
        GameSummaryDto game = this._page.Server.Games[0];
        this._page.Server.Games = [game, game with { Id = "other", RulesetId = other }];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            (expected, expected.Length > 0),
            (
                string.Join('|', lobby.FindAll(".games-table td.size").Select(cell => cell.TextContent)),
                lobby.FindAll(".games-table th.size").Count == 1
            )
        );
    }

    [Fact]
    public void Render_WhenTheGamesListedDifferInSize_TellsEachBoardKingdomsAndBudget()
    {
        // Arrange - a larger game on a 12 by 10 board, its kingdoms 4 by 3, each army spending 150; the other told
        // nothing of them (the user, 2026-11-20)
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("chaturaji-2027-large", "Chaturaji 2027 (large)", 4)
            {
                Game = "chaturaji-2027",
                GameName = "Chaturaji 2027",
                Size = "large",
            },
        ];
        GameSummaryDto game = this._page.Server.Games[0];
        this._page.Server.Games =
        [
            game,
            game with
            {
                Id = "other",
                RulesetId = "chaturaji-2027-large",
                Board = new BoardSizeDto(12, 10, 4, 3),
                Budget = 150,
            },
        ];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert - a game telling no board, nothing there, never its name; no Size column, the board telling it (the
        // user's word of 2026-11-20); and no cell takes the look of the game's own board (the user's report of
        // 2026-11-20)
        Assert.Equal(
            ("|12x10", "|4x3", "|150", 0, 0),
            (
                string.Join('|', lobby.FindAll(".games-table td.listed-board").Select(cell => cell.TextContent)),
                string.Join('|', lobby.FindAll(".games-table td.listed-kingdom").Select(cell => cell.TextContent)),
                string.Join('|', lobby.FindAll(".games-table td.listed-budget").Select(cell => cell.TextContent)),
                lobby.FindAll(".games-table .board").Count,
                lobby.FindAll(".games-table .size").Count
            )
        );
    }

    [Fact]
    public void Render_WhenASizeOfFixedBoardIsChosen_TellsItsBoardAndKingdoms()
    {
        // Arrange - the game at two sizes, the larger on a 12 by 12 board, its kingdoms 4 by 4 (the user, 2026-11-20)
        this._page.Server.MoreRulesets =
        [
            new RulesetDto("chaturaji-2027-large", "Chaturaji 2027 (large)", 4)
            {
                Game = "chaturaji-2027",
                GameName = "Chaturaji 2027",
                Size = "large",
                SeatNames = ["Black", "Yellow", "Green", "Red"],
                SeatTeams = [0, 1, 0, 1],
                Board = new BoardSizeDto(12, 12, 4, 4),
            },
        ];
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Act
        lobby.Find("select.size").Change("chaturaji-2027-large");

        // Assert
        Assert.Equal(
            "12 12 4 4",
            string.Join(' ', lobby.FindAll("table.board-size.fixed tbody td").Select(cell => cell.TextContent.Trim()))
        );
    }

    [Theory]
    [InlineData(false, "Ada away|Yellow away")]
    [InlineData(true, "Ada|Yellow")]
    public void Render_WhenSeatsAtAGameAreAway_MarksThemUnlessItIsOver(bool isOver, string expected)
    {
        // Arrange - Black and Yellow away, Yellow a person too
        this._page.Server.Games =
        [
            this._page.Server.Games[0] with
            {
                OpenSeats = [],
                Players = ["Ada", "Yellow", "random", "Bo"],
                IsOver = isOver,
                AwaySeats = [0, 1],
            },
        ];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(expected, Cells(lobby, ".games-table td.seat-0, .games-table td.seat-1"));
    }

    [Fact]
    public void Render_WhenAGamesTimesWereKept_SaysWhenItWasCreatedAndLastChangedEachInItsColumn()
    {
        // Arrange - well inside the hour and the minute they round down to, however slow the test
        DateTimeOffset now = DateTimeOffset.UtcNow;
        this._page.Server.Games =
        [
            this._page.Server.Games[0] with
            {
                OpenSeats = [],
                Created = now.AddMinutes(-210),
                LastChanged = now.AddSeconds(-330),
            },
        ];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("5 min ago", 0),
            (lobby.Find(".games-table td.changed").TextContent, lobby.FindAll(".games-table td.created").Count)
        );
    }

    [Fact]
    public void Render_WhenGamesAreListed_ShowsThePlayersOwnFirstThenTheLongestWaitingEachInARow()
    {
        // Arrange - Ada's game, signed in, changed last; one held in this browser, ten minutes ago; of the others, one
        // waited an hour, one never told (playtest 2026-11-15, H4)
        DateTimeOffset now = DateTimeOffset.UtcNow;
        GameSummaryDto game = this._page.Server.Games[0];
        this.SignInAsAdaAtYellow();
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.seat.recent").SetResult("2 kept");
        this._page.Server.Games =
        [
            game with { Id = "recent", PlayerIds = [], LastChanged = now.AddMinutes(-10) },
            game with { Id = "untold", PlayerIds = [], LastChanged = null },
            game with { Id = "adas", PlayerIds = [null, "ada", null, null], LastChanged = now },
            game with { Id = "oldest", PlayerIds = [], LastChanged = now.AddHours(-1) },
        ];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("recent|adas|oldest|untold", "1 h ago"),
            (GameIds(lobby), lobby.FindAll(".games-table tbody td.changed")[2].TextContent.Trim())
        );
    }

    [Theory]
    [InlineData(new[] { "next" }, "c|b|a", "ascending")]
    [InlineData(new[] { "changed" }, "b|c|a", "ascending")]
    [InlineData(new[] { "changed", "changed" }, "a|c|b", "descending")]
    [InlineData(new[] { "next", "changed" }, "b|c|a", "ascending")]
    public void Sort_WhenAHeadingIsClicked_SortsByItAndAgainTheOtherWay(
        string[] clicked,
        string expected,
        string sort
    )
    {
        // Arrange - every seat taken at three games: b with Yellow next, changed first; a with Red next, changed
        // last; c with Black next
        DateTimeOffset now = DateTimeOffset.UtcNow;
        GameSummaryDto game = this._page.Server.Games[0] with { OpenSeats = [] };
        this._page.Server.Games =
        [
            game with { Id = "b", DecidingSeat = 1, LastChanged = now.AddHours(-3) },
            game with { Id = "a", DecidingSeat = 3, LastChanged = now },
            game with { Id = "c", DecidingSeat = 0, LastChanged = now.AddHours(-1) },
        ];
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        foreach (string column in clicked)
        {
            lobby.Find($"th button.sort-{column}").Click();
        }

        // Assert
        Assert.Equal(
            (expected, sort),
            (GameIds(lobby), lobby.Find($"th:has(button.sort-{clicked[^1]})").GetAttribute("aria-sort"))
        );
    }

    [Theory]
    [InlineData("seat-0", "c|d|a|b")]
    [InlineData("seat-1", "b|c|d|a")]
    [InlineData("seat-2", "a|b|c|d")]
    [InlineData("size", "a|d|c|b")]
    public void Sort_WhenASizeOrASeatHeadingIsClicked_SortsBySizeOrByWhoHoldsTheSeatOpenSeatsFirst(
        string column,
        string expected
    )
    {
        // Arrange - Black held by Bob at a, Zed at b, Ada at c, Al at d; Yellow open at b, and at d, over, so held by
        // no one, listed as Open; a and d of Chaturaji 2027, c small, b large; d of two seats, so last by the third
        this._page.Server.MoreRulesets = GrandSizes;
        GameSummaryDto game = this._page.Server.Games[0];
        this._page.Server.Games =
        [
            game with { Id = "a", Players = ["Bob", "Yan", "x", "y"], OpenSeats = [] },
            game with
            {
                Id = "b",
                RulesetId = "grand-legions-large",
                Players = ["Zed", GameSummaryDto.Open, "x", "y"],
                OpenSeats = [1],
            },
            game with
            {
                Id = "c",
                RulesetId = "grand-legions-small",
                Players = ["ada", "Kim", "x", "y"],
                OpenSeats = [],
            },
            game with { Id = "d", Players = ["Al", GameSummaryDto.Open], OpenSeats = [1], IsOver = true },
        ];
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find($"th button.sort-{column}").Click();

        // Assert
        Assert.Equal(expected, GameIds(lobby));
    }

    [Fact]
    public void FilterAndSort_WhenChanged_AreRememberedAsTheyAreLeft()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("select.filter-state").Change("in-progress");
        lobby.Find("input.filter-people").Change(true);
        lobby.Find("input.filter-players").Change("Bob, open");
        lobby.Find("th button.sort-changed").Click();
        lobby.Find("th button.sort-changed").Click();

        // Assert
        Assert.Equal(
            "desc=1&people=1&players=Bob%2C%20open&sort=changed&state=in-progress",
            $"{this._page.JSInterop.Invocations["zaturnava.save"]
                .Last(saved => $"{saved.Arguments[0]}" == "zaturnava.games-list")
                .Arguments[1]}"
        );
    }

    [Theory]
    [InlineData("state=in-progress&people=1&players=Bob&size=chaturaji-2027", null, false, true, "Bob", true)]
    [InlineData("state=mine&size=grand-legions-small", null, true, null, null, false)]
    [InlineData("state=mine", "player", null, null, null, false)]
    public void Render_WhenTheListWasLeftFilteredSo_ListsItSoAgain(
        string remembered,
        string? player,
        bool? open,
        bool? peopleOnly,
        string? players,
        bool isSized
    )
    {
        // Arrange - a size of the game chosen, or of another; Mine, signed in or not (then, waiting for players)
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.games-list").SetResult(remembered);
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult(player);
        this._page.Server.Players = this._page.Server.Players.SetItem("player", new PlayerDto("ada", "Ada"));
        this._page.Server.MoreRulesets = GrandSizes;

        // Act
        _ = this.Render();

        // Assert
        Assert.Equal(
            (open, peopleOnly, players, isSized ? "chaturaji-2027" : null, player is null ? null : "ada"),
            (
                this._page.Server.Listed?.Open,
                this._page.Server.Listed?.PeopleOnly,
                this._page.Server.Listed?.Players,
                this._page.Server.Listed?.Ruleset,
                this._page.Server.Listed?.Player
            )
        );
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, null)]
    public void Render_WhenScenarioGamesWereLeftHidden_HidesThemAgainWhereScenariosAreOffered(
        bool offersScenarios,
        bool? expected
    )
    {
        // Arrange - a development server's, or one no longer offering scenarios
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.games-list").SetResult("scenarios=hidden");
        this._page.Server.Scenarios = offersScenarios
            ? [new ScenarioDto("escape", "chaturaji-2027", "Escape", "Doubles.")]
            : [];

        // Act
        _ = this.Render();

        // Assert
        Assert.Equal(expected, this._page.Server.Listed?.Scenario);
    }

    [Theory]
    [InlineData("sort=changed&desc=1", "b|a", "descending")]
    [InlineData("sort=seat-x", "a|b", "none")]
    public void Render_WhenTheListWasLeftSorted_SortsItSoAgain(string remembered, string expected, string sort)
    {
        // Arrange - a changed an hour ago, b just now; by when changed, or by a column there is not
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.games-list").SetResult(remembered);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        GameSummaryDto game = this._page.Server.Games[0];
        this._page.Server.Games =
        [
            game with { Id = "a", LastChanged = now.AddHours(-1) },
            game with { Id = "b", LastChanged = now },
        ];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            (expected, sort),
            (GameIds(lobby), lobby.Find("th:has(button.sort-changed)").GetAttribute("aria-sort"))
        );
    }

    [Fact]
    public void Render_WhenThePageIsInAFrame_HidesNewGameUntilAsked()
    {
        // Arrange - no game to join, which would show New game, but in itch.io's frame (reported 2026-11-19)
        this._page.Server.Games = [];
        _ = this._page.JSInterop.Setup<bool>("zaturnava.isFramed").SetResult(true);
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();
        int before = lobby.FindAll(".panel.new-game").Count;

        // Act
        lobby.Find("button.new-game-toggle").Click();

        // Assert
        Assert.Equal((0, 1), (before, lobby.FindAll(".panel.new-game").Count));
    }

    [Fact]
    public void NewGame_WhenShown_FloatsAsADialogToDragThatItsCrossCloses()
    {
        // Arrange - no game to join, so New game is shown
        this._page.Server.Games = [];
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();
        (string? Role, object? Key) shown = (
            lobby.Find(".panel.new-game").GetAttribute("role"),
            this._page.JSInterop.Invocations["zaturnava.draggable"].Single().Arguments[1]
        );

        // Act
        lobby.Find("button.close-new-game").Click();
        lobby.Find("button.new-game-toggle").Click();

        // Assert
        Assert.Equal(
            ("dialog", "zaturnava.new-game-place", 2),
            (shown.Role, shown.Key, this._page.JSInterop.Invocations["zaturnava.draggable"].Count)
        );
    }

    [Theory]
    [InlineData("open", false, false)]
    [InlineData("for players", false, true)]
    [InlineData("over", false, true)]
    [InlineData("full", false, true)]
    [InlineData("open", true, true)]
    public void Render_WhenReturningWhereThereWereGamesToJoinOrNot_HidesNewGameUntilAskedOrShowsIt(
        string listed,
        bool isToggled,
        bool isShown
    )
    {
        // Arrange - the game listed, with open seats, or for players only, over, or full (playtest 2026-11-15, H1),
        // as the lobby listed it last, coming back to it
        this._page.Server.Games =
        [
            this._page.Server.Games[0] with
            {
                OpenSeats = listed == "full" ? [] : [1, 3],
                IsForPlayers = listed == "for players",
                IsOver = listed == "over",
            },
        ];
        _ = this.RenderAsIs();
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();

        // Act
        if (isToggled)
        {
            lobby.Find("button.new-game-toggle").Click();
        }

        // Assert
        Assert.Equal(
            (isShown, isShown ? "true" : "false"),
            (
                lobby.FindAll(".panel.new-game").Count == 1,
                lobby.Find("button.new-game-toggle").GetAttribute("aria-expanded")
            )
        );
    }

    [Fact]
    public void Render_WhenGamesWaitForThePlayer_ListsThemAboveTheGamesAsTheyAreListedAndTheLeaderboardRightmost()
    {
        // Arrange - Ada signed in, the game waiting on her at Yellow
        this.SignInAsAdaAtYellow();
        this._page.Server.Awaited = this._page.Server.Awaited.SetItem(
            "player",
            [new AwaitedGameDto(this._page.Server.Games[0], 1)]
        );

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        // Assert - no Next column among the waiting, every one the player's to decide (the user's word of 2026-11-20)
        Assert.Equal(
            ("panel awaited|panel games-panel", "Back to Yellow", 1, true, (0, 1)),
            (
                string.Join('|', lobby.FindAll(".games-column > .panel").Select(panel => panel.ClassName)),
                lobby.Find(".awaited .games-table button.awaited-resume").GetAttribute("aria-label"),
                lobby.FindAll(".awaited .games-table th button.sort").Count == 0 ? 1 : 0,
                lobby.Find(".lobby").LastElementChild!.ClassList.Contains("leaderboard"),
                (lobby.FindAll(".awaited td.next").Count, lobby.FindAll(".games-panel td.next").Count)
            )
        );
    }

    [Fact]
    public void Render_WhenGamesOfOtherGamesWaitForThePlayer_ListsOnlyThoseOfTheGameChosen()
    {
        // Arrange - Chaturaji 2027 chosen; waiting, a game of it, one of Grand Legions, and one of a ruleset no longer
        // offered, still to be ended (the user's word of 2026-11-20)
        this.SignInAsAdaAtYellow();
        this._page.Server.MoreRulesets = GrandSizes;
        GameSummaryDto game = this._page.Server.Games[0];
        this._page.Server.Awaited = this._page.Server.Awaited.SetItem(
            "player",
            [
                new AwaitedGameDto(game with { Id = "chaturaji" }, 1),
                new AwaitedGameDto(game with { Id = "grand", RulesetId = "grand-legions-large" }, 1),
                new AwaitedGameDto(game with { Id = "retired", RulesetId = "gone" }, 1),
            ]
        );

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            "chaturaji|retired",
            string.Join('|', lobby.FindAll(".awaited tbody tr").Select(row => row.GetAttribute("data-game")))
        );
    }

    [Fact]
    public void Render_WhenAWaitingGameChangedJustNow_SaysSoAndThatItWaitsOnNoOneToMove()
    {
        // Arrange
        this._page.Server.Games =
        [
            this._page.Server.Games[0] with { LastChanged = DateTimeOffset.UtcNow, DecidingSeat = 0 },
        ];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("just now", "-"),
            (lobby.Find("td.changed").TextContent, lobby.Find("td.next").TextContent.Trim())
        );
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, null)]
    public void FilterPeople_WhenTicked_ListsOnlyGamesWithNoBotsOrAny(bool ticked, bool? expected)
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("input.filter-people").Change(ticked);

        // Assert
        Assert.Equal(Waiting() with { PeopleOnly = expected }, this._page.Server.Listed);
    }

    [Theory]
    [InlineData("Bob, Jo*", "Bob, Jo*")]
    [InlineData("", null)]
    public void FilterPlayers_WhenSomeoneIsNamed_ListsOnlyGamesTheyAreAllAtOrAny(string named, string? expected)
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("input.filter-players").Change(named);

        // Assert
        Assert.Equal(Waiting() with { Players = expected }, this._page.Server.Listed);
    }

    [Fact]
    public void Render_WhileTheServerHasNotAnswered_SaysItIsReachingItAndMayTakeAWhile()
    {
        // Arrange
        this._page.Server.HeldCatalog = new TaskCompletionSource<CatalogDto>();

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            (1, 1, 0),
            (
                lobby.FindAll(".reaching .spinner").Count,
                lobby.FindAll(".reaching[role='status']").Count,
                lobby.FindAll("p.problem").Count
            )
        );
    }

    [Fact]
    public void Render_WhenTheServerCannotBeReached_SaysSoAndNotThatItIsStillReachingIt()
    {
        // Arrange
        this._page.Server.Failure = new HttpRequestException("No server.");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal((1, 0), (lobby.FindAll("p.problem").Count, lobby.FindAll(".reaching").Count));
    }

    [Fact]
    public void FindByCode_WhenACodeIsEntered_ListsOnlyTheGameWhoseIdStartsSoWhateverTheFilters()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("input.filter-code").Change("  3fa2c9d1 ");

        // Assert
        Assert.Equal(new GameListQuery(Code: "3fa2c9d1"), this._page.Server.Listed);
    }

    [Fact]
    public void Render_WhenThePageIsOpenedByAnInvitationsLink_ListsOnlyItsGameAndShowsItsCode()
    {
        // Arrange - the page served by the game server, opened at a game (Stated 2026-11-19, OQ9)
        this._page.Services.GetRequiredService<NavigationManager>().NavigateTo("play/?game=3fa2c9d1");

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            (new GameListQuery(Code: "3fa2c9d1"), "3fa2c9d1"),
            (this._page.Server.Listed, lobby.Find("input.filter-code").GetAttribute("value"))
        );
    }

    [Fact]
    public void FindByCode_WhenTheCodeIsCleared_ListsTheGamesTheFiltersAskForAgain()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("input.filter-code").Change("3fa2c9d1");

        // Act
        lobby.Find("input.filter-code").Change(" ");

        // Assert
        Assert.Equal(Waiting(), this._page.Server.Listed);
    }

    [Fact]
    public void Render_WhenNoGameMatches_SaysSo()
    {
        // Arrange
        this._page.Server.Games = [];

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal("No games like that.", lobby.Find("p.no-games").TextContent);
    }

    [Fact]
    public void Render_WhenMoreGamesMatchThanAPageHolds_OffersOnlyTheNextPage()
    {
        // Arrange
        this._page.Server.Total = 45;

        // Act
        IRenderedComponent<Lobby> lobby = this.Render();

        // Assert
        Assert.Equal(
            ("Page 1 of 3 (45 games)", true, false),
            (
                lobby.Find("span.page-number").TextContent,
                lobby.Find("button.previous").HasAttribute("disabled"),
                lobby.Find("button.next").HasAttribute("disabled")
            )
        );
    }

    [Fact]
    public void Next_WhenClicked_ListsTheNextPage()
    {
        // Arrange
        this._page.Server.Total = 45;
        IRenderedComponent<Lobby> lobby = this.Render();

        // Act
        lobby.Find("button.next").Click();

        // Assert
        Assert.Equal(
            (Waiting() with { Page = 2 }, "Page 2 of 3 (45 games)"),
            (this._page.Server.Listed, lobby.Find("span.page-number").TextContent)
        );
    }

    [Fact]
    public void Previous_WhenClickedOnTheLastPage_ListsThePageBeforeAndAFilterListsTheFirstAgain()
    {
        // Arrange
        this._page.Server.Total = 45;
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.next").Click();
        lobby.Find("button.next").Click();
        bool isLast = lobby.Find("button.next").HasAttribute("disabled");

        // Act
        lobby.Find("button.previous").Click();
        GameListQuery? turned = this._page.Server.Listed;
        lobby.Find("select.filter-state").Change("in-progress");

        // Assert
        Assert.Equal(
            (true, 2, null),
            (isLast, turned?.Page, this._page.Server.Listed?.Page)
        );
    }

    [Fact]
    public void Filter_WhenTheServerCannotBeReached_SaysWhy()
    {
        // Arrange
        IRenderedComponent<Lobby> lobby = this.Render();
        this._page.Server.Failure = new HttpRequestException("The server is asleep.");

        // Act
        lobby.Find("select.filter-state").Change("in-progress");

        // Assert
        Assert.Equal("The server is asleep.", lobby.Find("p.problem").TextContent);
    }

    private static int Pages(IRenderedComponent<Lobby> lobby) => lobby.FindAll("div.pages").Count;

    /// <summary>
    /// What the list asks for until the player filters it otherwise: the games waiting for players, of the game
    /// chosen, Chaturaji 2027 unless another.
    /// </summary>
    private static GameListQuery Waiting() => new(Open: true, Over: false, Game: "chaturaji-2027", Preview: false);

    /// <summary>The classes of the fields <paramref name="selector"/> finds, in order, by commas.</summary>
    private static string ClassesOf(IRenderedComponent<Lobby> lobby, string selector) =>
        string.Join(",", lobby.FindAll(selector).Select(field => field.ClassName));

    /// <summary>A ruleset that is one size of a game played at several: "Grand Legions (small)".</summary>
    private static RulesetDto Sized(string game, string gameName, string size) =>
        new($"{game}-{size}", $"{gameName} ({size})", 4) { Game = game, GameName = gameName, Size = size };

    private static string SeatNames(IRenderedComponent<Lobby> lobby) =>
        string.Join('|', lobby.FindAll("span.seat-name").Select(name => name.TextContent.Trim()));

    /// <summary>"easy,medium": the strengths the seat's choice offers but may not be chosen.</summary>
    private static string DisabledLevels(IRenderedComponent<Lobby> lobby, int seat) =>
        string.Join(
            ',',
            lobby.FindAll("select.strength")[seat].QuerySelectorAll("option[disabled]")
                .Select(option => option.TextContent.Trim().Split(' ')[0].ToLowerInvariant())
        );

    private IRenderedComponent<Lobby> ByStrength()
    {
        IRenderedComponent<Lobby> lobby = this.Render();
        lobby.Find("button.custom").Click();
        return lobby;
    }

    [Fact]
    public void Render_WhenSettingUpAGame_GroupsTheOptionsInTabsTheLeadersAndTheInfantrysEachTogether()
    {
        // Arrange (the user, 2026-11-26: "organize the setup menu a bit better", then "use panels with tabs")
        this._page.Server.HasFaceOff = true;

        // Act
        IRenderedComponent<Lobby> lobby = this.ByStrength();

        // Assert
        Assert.Equal(
            ("Seats|Pieces|Play", "Leaders", "lost-without-leaders|face-off-pause"),
            (
                string.Join('|', lobby.FindAll("button.setup-tab").Select(tab => tab.TextContent)),
                string.Join('|', lobby.FindAll(".piece-options h4.setup-subgroup").Select(sub => sub.TextContent)),
                string.Join('|', lobby.FindAll(".piece-options input").Select(input => input.ClassName))
            )
        );
    }

    [Fact]
    public void SetupTab_WhenChosen_ShowsItsPanelAloneTheSeatsAtFirst()
    {
        // Arrange (the user, 2026-11-26: "the custom setup dialog is getting too long to comfortably fit on the
        // screen. Let's use panels with tabs")
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        string first = ShownSetup(lobby);

        // Act
        lobby.FindAll("button.setup-tab").Single(tab => tab.TextContent == "Play").Click();

        // Assert
        Assert.Equal(("seats", "play"), (first, ShownSetup(lobby)));
    }

    [Fact]
    public void SetupTab_WhenTheGameChosenHasNoneSuch_ShowsTheSeats()
    {
        // Arrange - Chaturaji 2027 dealt, so with an Armies tab; Grand Legions, here, without
        this._page.Server.IsDealt = true;
        this._page.Server.MoreRulesets = GrandSizes;
        IRenderedComponent<Lobby> lobby = this.ByStrength();
        lobby.FindAll("button.setup-tab").Single(tab => tab.TextContent == "Armies").Click();

        // Act
        lobby.Find("select.game").Change("grand-legions");

        // Assert
        Assert.Equal("seats", ShownSetup(lobby));
    }

    private static string ShownSetup(IRenderedComponent<Lobby> lobby) =>
        lobby.FindAll(".setup-panel").Single(panel => !panel.HasAttribute("hidden")) switch
        {
            var panel when panel.QuerySelector("select.colour") is not null => "seats",
            var panel when panel.QuerySelector("input.idle-seconds") is not null => "play",
            _ => "other",
        };

    [Fact]
    public void Render_WhenTheGamesAreStillComing_ShowsTheLobbyWithASpinnerWhereTheyGoAndNewGameOpen()
    {
        // Arrange - a player need not wait on the other panels to start a game (the user, 2026-11-26)
        this._page.Server.HeldList = new TaskCompletionSource<GamePageDto>();

        // Act
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();

        // Assert
        Assert.Equal(
            (1, 0, 1),
            (
                lobby.FindAll(".games-panel .listing").Count,
                lobby.FindAll(".no-games").Count,
                lobby.FindAll(".panel.new-game").Count
            )
        );
    }

    [Fact]
    public async Task Render_WhenTheGamesComeAfterTheLobbyIsShown_ListsThemInPlaceOfTheSpinner()
    {
        // Arrange
        TaskCompletionSource<GamePageDto> held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        this._page.Server.HeldList = held;
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();

        // Act - on the page's own dispatcher, as the server's answer would come
        await lobby.InvokeAsync(() =>
            held.SetResult(new GamePageDto(this._page.Server.Games, this._page.Server.Games.Count, 1, 20))
        );

        // Assert
        await lobby.WaitForAssertionAsync(() =>
            Assert.Equal(
                (0, FakeGameServer.GameId),
                (lobby.FindAll(".listing").Count, GameIds(lobby))
            )
        );
    }

    [Fact]
    public void Render_WhenTheLobbyWasShownBefore_ShowsTheGamesItListedThenWhileAskingAgain()
    {
        // Arrange - the lobby shown once, then the server slow to list them again
        _ = this.RenderAsIs();
        this._page.Server.HeldList = new TaskCompletionSource<GamePageDto>();
        this._page.Server.HeldCatalog = new TaskCompletionSource<CatalogDto>();

        // Act
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();

        // Assert - the catalog as last had, not asked again; the games as last listed
        Assert.Equal((FakeGameServer.GameId, 0), (GameIds(lobby), lobby.FindAll(".reaching").Count));
    }

    private IRenderedComponent<Lobby> Render()
    {
        IRenderedComponent<Lobby> lobby = this.RenderAsIs();
        if (lobby.FindAll(".panel.new-game").Count == 0 && lobby.FindAll("button.new-game-toggle").Count == 1)
        {
            lobby.Find("button.new-game-toggle").Click();
        }

        return lobby;
    }

    /// <summary>The text of each cell <paramref name="selector"/> finds, single-spaced, joined by "|".</summary>
    private static string Cells(IRenderedComponent<Lobby> lobby, string selector) =>
        string.Join(
            '|',
            lobby.FindAll(selector)
                .Select(cell =>
                    string.Join(' ', cell.TextContent.Split(' ', '\n').Where(word => word.Length > 0))
                )
        );

    /// <summary>The games listed, by id, in the order shown.</summary>
    private static string GameIds(IRenderedComponent<Lobby> lobby) =>
        string.Join(
            '|',
            lobby.FindAll(".games-panel .games-table tbody tr").Select(row => row.GetAttribute("data-game"))
        );

    private IRenderedComponent<Lobby> RenderAsIs() =>
        this._page.Render<Lobby>(parameters => parameters.Add(x => x.OnSeated, seating => this._seated = seating));

    /// <summary>Ada signed in, by the token "player", playing Yellow themselves at the game listed.</summary>
    private void SignInAsAdaAtYellow()
    {
        _ = this._page.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult("player");
        this._page.Server.Players = this._page.Server.Players.SetItem("player", new PlayerDto("ada", "Ada"));
        this._page.Server.Games =
        [
            .. this._page.Server.Games.Select(game => game with { PlayerIds = [null, "ada", null, null] }),
        ];
    }
}
