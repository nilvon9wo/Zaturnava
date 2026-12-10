using Bunit;
using Microsoft.AspNetCore.Components;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Presentation;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

public sealed class BrowserTest : IDisposable
{
    private const string SeatKey = "zaturnava.seat.g";

    private readonly BunitContext _context = new();
    private readonly FakeGameServer _server = new();
    private readonly Browser _browser;

    public BrowserTest()
    {
        this._context.JSInterop.Mode = JSRuntimeMode.Loose;
        this._browser = new Browser(this._context.JSInterop.JSRuntime, this._server);
    }

    public void Dispose() => this._context.Dispose();

    [Theory]
    [InlineData(true, "off")]
    [InlineData(false, null)]
    public async Task SetSound_WhenAPlayerIsSignedInOrNot_KeepsItWithTheServerOnlyIfOneIs(bool isSignedIn, string? kept)
    {
        // Arrange
        this.SignInAda(isSignedIn ? "player" : null);

        // Act
        await this._browser.SetSound(false);

        // Assert
        Assert.Equal(kept, this._server.Players["player"].Preferences.GetValueOrDefault("zaturnava.sound"));
    }

    [Fact]
    public async Task Remember_WhenAPlayerIsSignedIn_KeepsTheSeatInThisBrowserAlone()
    {
        // Arrange
        this.SignInAda("player");

        // Act
        await this._browser.Remember("g", new SeatClaim(3, "secret"));

        // Assert
        Assert.Empty(this._server.Players["player"].Preferences);
    }

    [Fact]
    public async Task SetTheme_WhenChosen_ShowsAndKeepsIt()
    {
        // Arrange - nothing beyond the browser

        // Act
        await this._browser.SetTheme(Browser.Light);

        // Assert
        Assert.Equal(
            (Browser.Light, "zaturnava.theme"),
            (
                this._context.JSInterop.Invocations["zaturnava.theme"].Single().Arguments[0] as string,
                this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments[0] as string
            )
        );
    }

    [Theory]
    [InlineData("player", false, "zaturnava.theme=light")]
    [InlineData("player", true, "")]
    [InlineData(null, false, "")]
    public async Task Adopt_WhenAPlayerIsSignedIn_TakesUpTheSettingsTheyKeepWithTheServer(
        string? token,
        bool isServerDown,
        string expected
    )
    {
        // Arrange - a setting kept so, and one that is not
        this.SignInAda(token);
        this._server.Players = this._server.Players.SetItem(
            "player",
            this._server.Players["player"] with
            {
                Preferences = this._server.Players["player"].Preferences
                    .Add("zaturnava.theme", "light")
                    .Add("zaturnava.seat.g", "0 stolen"),
            }
        );
        this._server.SignInFailure = isServerDown ? new HttpRequestException("down") : null;

        // Act
        await this._browser.Adopt();

        // Assert
        Assert.Equal(
            expected,
            string.Join(
                ",",
                this._context.JSInterop.Invocations
                    .Where(call => call.Identifier == "zaturnava.save")
                    .Select(call => $"{call.Arguments[0]}={call.Arguments[1]}")
            )
        );
    }

    /// <summary>Ada, known to the server by the token "player", and signed in on this browser by it if given.</summary>
    private void SignInAda(string? token)
    {
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult(token);
        this._server.Players = this._server.Players.SetItem("player", new PlayerDto("ada", "Ada"));
    }

    [Fact]
    public async Task Remember_WhenGivenASeat_SavesItForTheGame()
    {
        // Arrange - nothing beyond the browser

        // Act
        await this._browser.Remember("g", new SeatClaim(3, "secret"));

        // Assert
        Assert.Equal([SeatKey, "3 secret"], this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments);
    }

    [Theory]
    [InlineData("3 secret", 3)]
    [InlineData("three secret", null)]
    [InlineData("secret", null)]
    [InlineData(null, null)]
    public async Task Recall_WhenSomethingIsRemembered_ReadsTheSeatIfItCan(string? remembered, int? expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", SeatKey).SetResult(remembered);

        // Act
        SeatClaim? claim = await this._browser.Recall("g");

        // Assert
        Assert.Equal(expected, claim?.Seat);
    }

    [Theory]
    [InlineData("light", Browser.Light)]
    [InlineData("dark", Browser.Dark)]
    [InlineData(null, Browser.Dark)]
    public async Task Theme_WhenRead_IsTheOneChosenElseDark(string? remembered, string expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.theme").SetResult(remembered);

        // Act
        string theme = await this._browser.Theme();

        // Assert
        Assert.Equal(expected, theme);
    }

    [Theory]
    [InlineData("off", false)]
    [InlineData(null, true)]
    public async Task IsSoundOn_WhenRead_IsOnUnlessTurnedOff(string? remembered, bool expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.sound").SetResult(remembered);

        // Act
        bool isOn = await this._browser.IsSoundOn();

        // Assert
        Assert.Equal(expected, isOn);
    }

    [Theory]
    [InlineData("chess", PieceSet.Chess)]
    [InlineData(null, PieceSet.Chaturaji)]
    public async Task Pieces_WhenRead_AreChaturajiUnlessChessWasChosen(string? remembered, PieceSet expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.pieces").SetResult(remembered);

        // Act
        PieceSet pieces = await this._browser.Pieces();

        // Assert
        Assert.Equal(expected, pieces);
    }

    [Theory]
    [InlineData(PieceSet.Chess, "chess")]
    [InlineData(PieceSet.Chaturaji, "chaturaji")]
    public async Task SetPieces_WhenSet_RemembersThem(PieceSet pieces, string expected)
    {
        // Arrange - nothing beyond the browser

        // Act
        await this._browser.SetPieces(pieces);

        // Assert
        Assert.Equal(
            ["zaturnava.pieces", expected],
            this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments
        );
    }

    [Theory]
    [InlineData("strength", nameof(SetupMode.Custom))]
    [InlineData("seats", nameof(SetupMode.Custom))]
    [InlineData("quick", nameof(SetupMode.Quick))]
    [InlineData("scenarios", nameof(SetupMode.Scenarios))]
    [InlineData(null, nameof(SetupMode.Quick))]
    public async Task Setup_WhenRead_IsTheOneLastChosenElseQuick(string? remembered, string expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.setup").SetResult(remembered);

        // Act
        SetupMode mode = await this._browser.Setup();

        // Assert
        Assert.Equal(expected, mode.ToString());
    }

    [Theory]
    [InlineData(nameof(SetupMode.Custom), "strength")]
    [InlineData(nameof(SetupMode.Quick), "quick")]
    [InlineData(nameof(SetupMode.Scenarios), "scenarios")]
    public async Task SetSetup_WhenSet_RemembersIt(string mode, string expected)
    {
        // Arrange - nothing beyond the browser

        // Act
        await this._browser.SetSetup(Enum.Parse<SetupMode>(mode));

        // Assert
        Assert.Equal(
            ["zaturnava.setup", expected],
            this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments
        );
    }

    [Theory]
    [InlineData("everything", false)]
    [InlineData(null, true)]
    public async Task IsLogHighlightsOnly_WhenRead_IsUnlessEverythingWasChosen(string? remembered, bool expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.log").SetResult(remembered);

        // Act
        bool isHighlightsOnly = await this._browser.IsLogHighlightsOnly();

        // Assert
        Assert.Equal(expected, isHighlightsOnly);
    }

    [Theory]
    [InlineData(true, "highlights")]
    [InlineData(false, "everything")]
    public async Task SetLogHighlightsOnly_WhenSet_RemembersIt(bool isHighlightsOnly, string expected)
    {
        // Arrange - nothing beyond the browser

        // Act
        await this._browser.SetLogHighlightsOnly(isHighlightsOnly);

        // Assert
        Assert.Equal(
            ["zaturnava.log", expected],
            this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments
        );
    }

    [Theory]
    [InlineData("oldest", false)]
    [InlineData(null, true)]
    public async Task IsChatNewestFirst_WhenRead_IsUnlessOldestFirstWasChosen(string? remembered, bool expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.chat-order").SetResult(remembered);

        // Act
        bool isNewestFirst = await this._browser.IsChatNewestFirst();

        // Assert
        Assert.Equal(expected, isNewestFirst);
    }

    [Theory]
    [InlineData(true, "newest")]
    [InlineData(false, "oldest")]
    public async Task SetChatNewestFirst_WhenSet_RemembersIt(bool isNewestFirst, string expected)
    {
        // Arrange - nothing beyond the browser

        // Act
        await this._browser.SetChatNewestFirst(isNewestFirst);

        // Assert
        Assert.Equal(
            ["zaturnava.chat-order", expected],
            this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments
        );
    }

    [Theory]
    [InlineData("off", false)]
    [InlineData(null, true)]
    public async Task IsSafetyOn_WhenRead_IsOnUnlessTurnedOff(string? remembered, bool expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.safety").SetResult(remembered);

        // Act
        bool isOn = await this._browser.IsSafetyOn();

        // Assert
        Assert.Equal(expected, isOn);
    }

    [Theory]
    [InlineData(true, "on")]
    [InlineData(false, "off")]
    public async Task SetSafety_WhenSet_RemembersIt(bool isOn, string expected)
    {
        // Arrange - nothing beyond the browser

        // Act
        await this._browser.SetSafety(isOn);

        // Assert
        Assert.Equal(
            ["zaturnava.safety", expected],
            this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments
        );
    }

    [Theory]
    [InlineData("off", "Off")]
    [InlineData("hints", "Hints")]
    [InlineData("on", "On")]
    [InlineData(null, "On")]
    public async Task Cards_WhenRead_AreOnUnlessTurnedOffOrHintsAreOn(string? remembered, string expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.cards").SetResult(remembered);

        // Act
        CardMode cards = await this._browser.Cards();

        // Assert
        Assert.Equal(expected, $"{cards}");
    }

    [Theory]
    [InlineData("On", "on")]
    [InlineData("Off", "off")]
    [InlineData("Hints", "hints")]
    public async Task SetCards_WhenSet_RemembersIt(string mode, string expected)
    {
        // Arrange - nothing beyond the browser

        // Act
        await this._browser.SetCards(Enum.Parse<CardMode>(mode));

        // Assert
        Assert.Equal(
            ["zaturnava.cards", expected],
            this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments
        );
    }

    [Fact]
    public async Task MakeDraggable_WhenAsked_HasTheBrowserRememberWhereTheCardIsPut()
    {
        // Arrange
        ElementReference card = new("card");

        // Act
        await this._browser.MakeDraggable(card);

        // Assert
        Assert.Equal(
            "zaturnava.card-place",
            this._context.JSInterop.Invocations["zaturnava.draggable"].Single().Arguments[1]
        );
    }

    [Theory]
    [InlineData("secret", "secret")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public async Task PlayerToken_WhenRead_IsTheOneRememberedIfAny(string? remembered, string? expected)
    {
        // Arrange
        _ = this._context.JSInterop.Setup<string?>("zaturnava.load", "zaturnava.player").SetResult(remembered);

        // Act
        string? token = await this._browser.PlayerToken();

        // Assert
        Assert.Equal(expected, token);
    }

    [Theory]
    [InlineData(true, "token")]
    [InlineData(false, "")]
    public async Task RememberPlayer_WhenSignedInOrOut_SavesTheTokenOrNothing(bool isSignedIn, string expected)
    {
        // Arrange - nothing beyond the browser

        // Act
        await (isSignedIn ? this._browser.RememberPlayer("token") : this._browser.ForgetPlayer());

        // Assert
        Assert.Equal(
            ["zaturnava.player", expected],
            this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments
        );
    }

    [Theory]
    [InlineData(true, "on")]
    [InlineData(false, "off")]
    public async Task SetSound_WhenSet_RemembersIt(bool isOn, string expected)
    {
        // Arrange - nothing beyond the browser

        // Act
        await this._browser.SetSound(isOn);

        // Assert
        Assert.Equal(
            ["zaturnava.sound", expected],
            this._context.JSInterop.Invocations["zaturnava.save"].Single().Arguments
        );
    }
}
