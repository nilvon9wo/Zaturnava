using Bunit;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

/// <summary>A signed-in player's outside bots, in their profile (the user's request of 2026-12-09).</summary>
public sealed class OutsideBotsTest : IDisposable
{
    private const string Token = "known";

    private readonly PageContext _page = new();

    public OutsideBotsTest() =>
        this._page.Server.Players = this._page.Server.Players.Add(Token, new PlayerDto("p", "Ada"));

    public void Dispose() => this._page.Dispose();

    [Fact]
    public void Register_WhenNamed_ListsTheBotAndShowsItsTokenOnce()
    {
        // Arrange
        IRenderedComponent<OutsideBots> bots = this.Render();
        bool wasDisabled = bots.Find("button.register-bot").HasAttribute("disabled");
        bots.Find("input.bot-name").Input("Deep");

        // Act
        bots.Find("button.register-bot").Click();

        // Assert
        Assert.Equal(
            (true, "Deep", "bot-Deep", string.Empty),
            (
                wasDisabled,
                string.Join(",", bots.FindAll(".outside-bot-list th").Select(name => name.TextContent)),
                bots.Find("p.bot-token code").TextContent,
                bots.Find("input.bot-name").GetAttribute("value") ?? string.Empty
            )
        );
    }

    public static TheoryData<ConductDto?, string> Standings => new()
    {
        { null, "✓ Good standing" },
        { new ConductDto(0, 0, false, 0, false, []), "✓ Good standing" },
        { new ConductDto(2, 0, false, 0, false, []), "⚠ 2/3 strikes" },
        { new ConductDto(0, 1, true, 1, false, []), "⚠ Benched: 1/3 games finished" },
        { new ConductDto(0, 3, true, 0, true, []), "⛔ Barred from random games" },
    };

    [Theory]
    [MemberData(nameof(Standings), DisableDiscoveryEnumeration = true)]
    public void Render_WhenListingTheBots_ShowsEachOnesStanding(ConductDto? conduct, string expected)
    {
        // Arrange - the user's spec of 2026-12-10, point 9: the owner told of every penalty
        this._page.Server.OutsideBots = [new OutsideBotDto("deep", "Deep") { Conduct = conduct }];

        // Act
        IRenderedComponent<OutsideBots> bots = this.Render();

        // Assert
        Assert.Equal((expected, 0), (bots.Find("td.conduct").TextContent.Trim(), bots.FindAll("details").Count));
    }

    [Fact]
    public void Render_WhenABotHasBeenStruck_ListsWhatHappenedNewestFirst()
    {
        // Arrange
        DateTimeOffset at = new(2026, 12, 12, 10, 5, 0, TimeSpan.Zero);
        string[] kinds = ["Returned", "Barred", "Benched", "TooEager", "Illegal", "Silent", "Unanswered", "Other"];
        this._page.Server.OutsideBots =
        [
            new OutsideBotDto("deep", "Deep")
            {
                Conduct = new ConductDto(
                    0,
                    1,
                    false,
                    0,
                    true,
                    [.. kinds.Select(kind => new ConductEventDto(at, kind, kind == "Other" ? null : "g1"))]
                ),
            },
        ];

        // Act
        IRenderedComponent<OutsideBots> bots = this.Render();

        // Assert
        Assert.Equal(
            [
                "2026-12-12 10:05|✓ Back in random games|g1",
                "2026-12-12 10:05|⛔ Barred|g1",
                "2026-12-12 10:05|⚠ Benched|g1",
                "2026-12-12 10:05|Strike: asked too often|g1",
                "2026-12-12 10:05|Strike: illegal moves|g1",
                "2026-12-12 10:05|Strike: went silent, seat given away|g1",
                "2026-12-12 10:05|Strike: invitation unanswered|g1",
                "2026-12-12 10:05|Other|",
            ],
            bots.FindAll("details.conduct-events tr")
                .Select(row => string.Join("|", row.QuerySelectorAll("td").Select(cell => cell.TextContent)))
        );
    }

    [Fact]
    public void IssueToken_WhenAsked_ShowsTheBotsNewToken()
    {
        // Arrange
        this._page.Server.OutsideBots = [new OutsideBotDto("deep", "Deep")];
        IRenderedComponent<OutsideBots> bots = this.Render();

        // Act
        bots.Find("button.bot-token").Click();

        // Assert
        Assert.Equal("bot-again-deep", bots.Find("p.bot-token code").TextContent);
    }

    [Theory]
    [InlineData(true, "Copied, all of it.")]
    [InlineData(false, "The page may not copy here: select the token and copy it.")]
    public void CopyToken_WhenAsked_PutsTheWholeTokenOnTheClipboardOrSaysToCopyItByHand(bool isAllowed, string said)
    {
        // Arrange - the user, 2026-12-12: a token copied by a double click lost its "bot-", and the bot was refused
        this._page.Server.OutsideBots = [new OutsideBotDto("deep", "Deep")];
        _ = this._page.JSInterop.Setup<bool>("zaturnava.copy", _ => true).SetResult(isAllowed);
        IRenderedComponent<OutsideBots> bots = this.Render();
        bots.Find("button.bot-token").Click();

        // Act
        bots.Find("button.copy-bot-token").Click();

        // Assert
        Assert.Equal(
            (said, "bot-again-deep"),
            (
                bots.Find("p.bot-token .copied").TextContent.Trim(),
                (string)this._page.JSInterop.Invocations["zaturnava.copy"].Single().Arguments[0]!
            )
        );
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "Deep")]
    public void Remove_WhenConfirmedOrNot_ForgetsTheBotOrKeepsIt(bool isConfirmed, string left)
    {
        // Arrange
        this._page.Server.OutsideBots = [new OutsideBotDto("deep", "Deep")];
        IRenderedComponent<OutsideBots> bots = this.Render();
        bots.Find("button.remove-bot").Click();
        string asked = bots.Find("p.confirm-removal").TextContent;

        // Act
        bots.Find(isConfirmed ? "button.remove-confirmed" : "button.remove-cancelled").Click();

        // Assert
        Assert.Equal(
            (true, left, 0),
            (
                asked.Contains("Remove Deep?", StringComparison.Ordinal),
                string.Join(",", bots.FindAll(".outside-bot-list th").Select(name => name.TextContent)),
                bots.FindAll("p.confirm-removal").Count
            )
        );
    }

    [Fact]
    public void Render_WhenTheTokenStandsForNoOne_ListsNoneAndRegistersNoneNorIssuesATokenForAny()
    {
        // Arrange - a bot listed, as if registered before the player signed out elsewhere
        IRenderedComponent<OutsideBots> bots = this._page.Render<OutsideBots>(parameters =>
            parameters.Add(component => component.Token, "nobody")
        );
        bots.Find("input.bot-name").Input("Deep");

        // Act
        bots.Find("button.register-bot").Click();

        // Assert
        Assert.Equal((0, 0), (bots.FindAll(".outside-bot-list").Count, bots.FindAll("p.bot-token").Count));
    }

    [Fact]
    public void IssueToken_WhenTheBotIsNoLongerTheirs_ShowsNone()
    {
        // Arrange - the bot forgotten since the list was read
        this._page.Server.OutsideBots = [new OutsideBotDto("deep", "Deep")];
        IRenderedComponent<OutsideBots> bots = this.Render();
        this._page.Server.OutsideBots = [];

        // Act
        bots.Find("button.bot-token").Click();

        // Assert
        Assert.Empty(bots.FindAll("p.bot-token"));
    }

    [Fact]
    public void Register_WhenTheServerRefuses_SaysWhy()
    {
        // Arrange
        IRenderedComponent<OutsideBots> bots = this.Render();
        bots.Find("input.bot-name").Input("Ada");
        this._page.Server.SignInFailure = new GameRequestRefusedException(Refusal.Conflict, "That name is taken.");

        // Act
        bots.Find("button.register-bot").Click();

        // Assert
        Assert.Equal("That name is taken.", bots.Find("p.notice").TextContent);
    }

    private IRenderedComponent<OutsideBots> Render() =>
        this._page.Render<OutsideBots>(parameters => parameters.Add(component => component.Token, Token));
}
