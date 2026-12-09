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
            (true, "Deep", "Deep's token, shown only this once: bot-Deep", string.Empty),
            (
                wasDisabled,
                string.Join(",", bots.FindAll(".outside-bot-list th").Select(name => name.TextContent)),
                bots.Find("p.bot-token").TextContent,
                bots.Find("input.bot-name").GetAttribute("value") ?? string.Empty
            )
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
        Assert.Equal("Deep's token, shown only this once: bot-again-deep", bots.Find("p.bot-token").TextContent);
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
