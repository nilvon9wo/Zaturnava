using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;
using Net.NowhereAtAll.Zaturnava.Persistence.InMemory;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Players;

public sealed class PlayerServiceTest
{
    private static readonly Login Login = new("GitHub", "1234");
    private static readonly Login Other = new("Google", "abcd");

    private readonly SteppedTime _time = new();
    private readonly InMemoryPlayerStore _store = new();
    private readonly InMemoryGameStore _games = new();
    private readonly GuestAliases _aliases;
    private readonly PlayerService _service;
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    public PlayerServiceTest()
    {
        this._aliases = new GuestAliases(this._time);
        this._service = new(this._store, this._games, new LinkCodes(this._time), this._time, this._aliases);
    }

    [Fact]
    public async Task SignIn_WhenAgainLater_KeepsWhenTheyLastSignedIn()
    {
        // Arrange
        SignedIn first = await this._service.SignIn(Login, "Ada", this._cancellation);
        this._time.Pass(TimeSpan.FromDays(1));

        // Act
        _ = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Assert
        ImmutableDictionary<PlayerId, DateTimeOffset> signedIn =
            await this._store.LastSignedIn([first.Player.Id], this._cancellation);
        Assert.Equal(this._time.Now, signedIn[first.Player.Id]);
    }

    [Fact]
    public async Task SignIn_WhenTheLoginIsNew_MakesAPlayerNamedAsTheProviderNamesThem()
    {
        // Arrange - nothing beyond the empty store

        // Act
        SignedIn signedIn = await this._service.SignIn(Login, "  Ada  ", this._cancellation);

        // Assert
        Assert.Equal(("Ada", Login), (signedIn.Player.Name, signedIn.Player.Logins.Single()));
    }

    [Fact]
    public async Task SignIn_WhenTheLoginIsKnown_SignsInTheSamePlayerWithANewToken()
    {
        // Arrange
        SignedIn first = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        SignedIn again = await this._service.SignIn(Login, "Ada Lovelace", this._cancellation);

        // Assert
        Assert.Equal(
            (first.Player.Id, "Ada", false),
            (again.Player.Id, again.Player.Name, again.Token == first.Token)
        );
    }

    [Theory]
    [InlineData(null, PlayerService.Unnamed)]
    [InlineData("   ", PlayerService.Unnamed)]
    [InlineData("An extraordinarily long name that runs on  and on", "An extraordinarily long name that runs o")]
    public async Task SignIn_WhenTheProvidersNameIsMissingOrLong_NamesThePlayerWithinBounds(
        string? name,
        string expected
    )
    {
        // Arrange - nothing beyond the empty store

        // Act
        SignedIn signedIn = await this._service.SignIn(Login, name, this._cancellation);

        // Assert
        Assert.Equal(expected, signedIn.Player.Name);
    }

    [Fact]
    public async Task Find_WhenTheTokenWasIssued_IsItsPlayer()
    {
        // Arrange
        SignedIn signedIn = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        Player? found = await this._service.Find(signedIn.Token, this._cancellation);

        // Assert
        Assert.Equal(signedIn.Player.Id, found?.Id);
    }

    [Fact]
    public async Task Find_WhenTheTokenWasNeverIssued_IsNoOne()
    {
        // Arrange
        _ = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        Player? found = await this._service.Find("not a token", this._cancellation);

        // Assert
        Assert.Null(found);
    }

    [Fact]
    public async Task SignOut_WhenTheTokenWasIssued_LetsItGoAloneLeavingThePlayersOtherSessions()
    {
        // Arrange
        SignedIn here = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn elsewhere = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        await this._service.SignOut(here.Token, this._cancellation);

        // Assert
        Assert.Equal(
            (null, here.Player.Id),
            (
                await this._service.Find(here.Token, this._cancellation),
                (await this._service.Find(elsewhere.Token, this._cancellation))?.Id
            )
        );
    }

    [Fact]
    public async Task Delete_WhenTheTokenStandsForAPlayer_ForgetsThemAndEverySessionAndLogin()
    {
        // Arrange
        SignedIn here = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn elsewhere = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        bool isDeleted = await this._service.Delete(here.Token, this._cancellation);

        // Assert
        SignedIn again = await this._service.SignIn(Login, "Ada", this._cancellation);
        Assert.Equal(
            (true, null, false),
            (
                isDeleted,
                await this._service.Find(elsewhere.Token, this._cancellation),
                again.Player.Id == here.Player.Id
            )
        );
    }

    [Fact]
    public async Task Delete_WhenTheTokenStandsForNoOne_DeletesNothing()
    {
        // Arrange
        SignedIn signedIn = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        bool isDeleted = await this._service.Delete("not a token", this._cancellation);

        // Assert
        Assert.Equal(
            (false, signedIn.Player.Id),
            (isDeleted, (await this._service.Find(signedIn.Token, this._cancellation))?.Id)
        );
    }

    [Fact]
    public async Task NamesOf_WhenSeatsAreHeld_NamesEachPersonsByWhoClaimedIt()
    {
        // Arrange - Ada signed in; a guest; a player since deleted; a bot's seat and an open one, named by none
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn gone = await this._service.SignIn(new Login("GitHub", "5678"), "Gone", this._cancellation);
        _ = await this._service.Delete(gone.Token, this._cancellation);
        HumanSeat adas = new("A", ada.Player.Id);
        HumanSeat guests = new("B");
        HumanSeat deleted = new("C", gone.Player.Id);
        HumanSeat nicknamed = new("D", Nickname: "Bea");
        HumanSeat adasAi = new("E", ada.Player.Id, IsAi: true);
        HumanSeat aiGuest = new("F", IsAi: true);
        HumanSeat namedAi = new("G", Nickname: "Hal", IsAi: true);
        HumanSeat adasSage = new("H", ada.Player.Id, "Sage", IsAi: true);
        SeatController[] seats =
        [
            adas,
            guests,
            deleted,
            nicknamed,
            adasAi,
            aiGuest,
            namedAi,
            adasSage,
            new BotSeat("first"),
            new OpenSeat(),
            adas,
        ];

        // Act
        ImmutableDictionary<HumanSeat, string> names = await this._service.NamesOf(seats, this._cancellation);

        // Assert
        Assert.Equal(
            "A Ada|B guest|C deleted player|D Bea (guest)|E Ada (AI)|F AI guest|G Hal (AI guest)|H Sage (Ada's AI)",
            string.Join(
                '|',
                names.OrderBy(name => name.Key.TokenHash).Select(name => $"{name.Key.TokenHash} {name.Value}")
            )
        );
    }

    [Fact]
    public async Task Rename_WhenGivenAName_NamesThePlayerSoFromNowOn()
    {
        // Arrange
        SignedIn signedIn = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        Player? renamed = await this._service.Rename(signedIn.Token, " Countess\u0007 Lovelace ", this._cancellation);

        // Assert
        Assert.Equal(
            ("Countess Lovelace", "Countess Lovelace"),
            (renamed?.Name, (await this._service.Find(signedIn.Token, this._cancellation))?.Name)
        );
    }

    [Fact]
    public async Task Rename_WhenAnotherPlayerGoesByTheName_ThrowsNameTakenExceptionAndLeavesTheirs()
    {
        // Arrange
        _ = await this._service.SignIn(Other, "Bea", this._cancellation);
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        Task<Player?> renaming = this._service.Rename(ada.Token, "BEA", this._cancellation);

        // Assert
        NameTakenException refused = await Assert.ThrowsAsync<NameTakenException>(() => renaming);
        Assert.Equal(
            (GameRequestFailure.Conflict, "Ada"),
            (refused.Failure, (await this._service.Find(ada.Token, this._cancellation))?.Name)
        );
    }

    [Fact]
    public async Task Rename_WhenOnlyTheirCapitalsChange_RenamesThem()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "ada", this._cancellation);

        // Act
        Player? renamed = await this._service.Rename(ada.Token, "Ada", this._cancellation);

        // Assert
        Assert.Equal("Ada", renamed?.Name);
    }

    [Fact]
    public async Task SignIn_WhenOthersGoByTheProvidersName_NamesTheNewPlayerByTheFirstNumberFree()
    {
        // Arrange - "Ada" and "ada 2" are taken
        _ = await this._service.SignIn(Login, "Ada", this._cancellation);
        _ = await this._service.SignIn(Other, "ada 2", this._cancellation);

        // Act
        SignedIn third = await this._service.SignIn(new Login("Discord", "9"), "Ada", this._cancellation);

        // Assert
        Assert.Equal("Ada 3", third.Player.Name);
    }

    [Fact]
    public async Task SignIn_WhenALongNameIsTaken_CutsItToFitItsNumber()
    {
        // Arrange
        string longest = new('x', PlayerService.MaximumNameLength);
        _ = await this._service.SignIn(Login, longest, this._cancellation);

        // Act
        SignedIn second = await this._service.SignIn(Other, longest, this._cancellation);

        // Assert
        Assert.Equal(new string('x', PlayerService.MaximumNameLength - 2) + " 2", second.Player.Name);
    }

    [Fact]
    public async Task SignIn_WhenAGuestHoldsTheNameAsTheirAlias_NamesTheNewPlayerTheNextFree()
    {
        // Arrange
        _ = await this._service.TakeAlias("Ada", null, this._cancellation);

        // Act
        SignedIn signedIn = await this._service.SignIn(Login, "ada", this._cancellation);

        // Assert
        Assert.Equal("ada 2", signedIn.Player.Name);
    }

    [Fact]
    public async Task Rename_WhenAGuestHoldsTheNameAsTheirAlias_IsRefused()
    {
        // Arrange
        SignedIn signedIn = await this._service.SignIn(Login, "Ada", this._cancellation);
        _ = await this._service.TakeAlias("Grace", null, this._cancellation);

        // Act
        Task renaming = this._service.Rename(signedIn.Token, "Grace", this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NameTakenException>(() => renaming);
    }

    [Fact]
    public async Task CheckGuestName_WhenAPlayerGoesByTheNickname_ThrowsNameTakenException()
    {
        // Arrange
        _ = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        Task checking = this._service.CheckGuestName(" ada ", null, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NameTakenException>(() => checking);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("another token")]
    public async Task CheckGuestName_WhenAnotherGuestHoldsTheNickname_ThrowsNameTakenException(string? aliasToken)
    {
        // Arrange
        _ = await this._service.TakeAlias("Grace", null, this._cancellation);

        // Act
        Task checking = this._service.CheckGuestName("Grace", aliasToken, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<NameTakenException>(() => checking);
    }

    [Fact]
    public async Task CheckGuestName_WhenTheGuestHoldsTheNicknameByTheTokenGiven_LetsThemGoByIt()
    {
        // Arrange
        GuestAlias held = await this._service.TakeAlias("Grace", null, this._cancellation);

        // Act
        Exception? refused = await Record.ExceptionAsync(() =>
            this._service.CheckGuestName("Grace", held.Token, this._cancellation)
        );

        // Assert
        Assert.Null(refused);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("Hopper")]
    public async Task CheckGuestName_WhenNoOneElseGoesByTheNickname_LetsTheGuestGoByIt(string? nickname)
    {
        // Arrange
        _ = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        Exception? refused = await Record.ExceptionAsync(() =>
            this._service.CheckGuestName(nickname, null, this._cancellation)
        );

        // Assert
        Assert.Null(refused);
    }

    [Fact]
    public async Task TakeAlias_WhenNoOneHasIt_GivesItHeldByANewToken()
    {
        // Arrange - nothing beyond the empty store

        // Act
        GuestAlias taken = await this._service.TakeAlias("  Ada  ", null, this._cancellation);

        // Assert
        Assert.Equal(("Ada", true, true), (taken.Alias, taken.Token.Length > 0, this._aliases.IsHeld("ADA")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  \t ")]
    public async Task TakeAlias_WhenNothingIsLeftOfIt_TakesGuest(string? wanted)
    {
        // Act
        GuestAlias taken = await this._service.TakeAlias(wanted, null, this._cancellation);

        // Assert
        Assert.Equal(Nicknames.Unnamed, taken.Alias);
    }

    [Fact]
    public async Task TakeAlias_WhenAPlayerGoesByIt_GivesTheNextFree()
    {
        // Arrange
        _ = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        GuestAlias taken = await this._service.TakeAlias("ADA", null, this._cancellation);

        // Assert
        Assert.Equal("ADA 2", taken.Alias);
    }

    [Fact]
    public async Task TakeAlias_WhenOtherGuestsHoldIt_GivesTheNextFree()
    {
        // Arrange
        _ = await this._service.TakeAlias("Ada", null, this._cancellation);
        _ = await this._service.TakeAlias("Ada", null, this._cancellation);

        // Act
        GuestAlias taken = await this._service.TakeAlias("ada", null, this._cancellation);

        // Assert
        Assert.Equal("ada 3", taken.Alias);
    }

    [Fact]
    public async Task TakeAlias_WhenALongAliasIsTaken_CutsItToFitItsNumber()
    {
        // Arrange
        string longest = new('x', Nicknames.MaximumLength);
        _ = await this._service.TakeAlias(longest, null, this._cancellation);

        // Act
        GuestAlias taken = await this._service.TakeAlias(longest, null, this._cancellation);

        // Assert
        Assert.Equal(new string('x', Nicknames.MaximumLength - 2) + " 2", taken.Alias);
    }

    [Fact]
    public async Task TakeAlias_WhenTheGuestHoldsOneAlready_LetsThatGoForOthers()
    {
        // Arrange
        GuestAlias first = await this._service.TakeAlias("Ada", null, this._cancellation);

        // Act
        GuestAlias second = await this._service.TakeAlias("Grace", first.Token, this._cancellation);

        // Assert
        GuestAlias other = await this._service.TakeAlias("Ada", null, this._cancellation);
        Assert.Equal(("Grace", first.Token, "Ada"), (second.Alias, second.Token, other.Alias));
    }

    [Fact]
    public async Task TakeAlias_WhenTheGuestTakesTheOneTheyHold_KeepsIt()
    {
        // Arrange
        GuestAlias first = await this._service.TakeAlias("Ada", null, this._cancellation);

        // Act
        GuestAlias again = await this._service.TakeAlias("ada", first.Token, this._cancellation);

        // Assert
        Assert.Equal("ada", again.Alias);
    }

    [Fact]
    public async Task TakeAlias_WhenAnotherHeldItButLetItLapse_GivesIt()
    {
        // Arrange
        _ = await this._service.TakeAlias("Ada", null, this._cancellation);
        this._time.Pass(GuestAliases.Kept);

        // Act
        GuestAlias taken = await this._service.TakeAlias("Ada", null, this._cancellation);

        // Assert
        Assert.Equal("Ada", taken.Alias);
    }

    [Fact]
    public async Task RenewAlias_WhenTheTokenHoldsOne_HoldsItAnewForAsLong()
    {
        // Arrange
        GuestAlias taken = await this._service.TakeAlias("Ada", null, this._cancellation);
        this._time.Pass(GuestAliases.Kept / 2);

        // Act
        GuestAlias? renewed = this._service.RenewAlias(taken.Token);

        // Assert
        this._time.Pass(GuestAliases.Kept * 3 / 4);
        Assert.Equal((taken, true), (renewed, this._aliases.IsHeld("Ada")));
    }

    [Fact]
    public async Task RenewAlias_WhenItLapsed_IsNone()
    {
        // Arrange
        GuestAlias taken = await this._service.TakeAlias("Ada", null, this._cancellation);
        this._time.Pass(GuestAliases.Kept);

        // Act
        GuestAlias? renewed = this._service.RenewAlias(taken.Token);

        // Assert
        Assert.Null(renewed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  \t ")]
    public async Task Rename_WhenNothingIsLeftOfTheName_LeavesTheirs(string? name)
    {
        // Arrange
        SignedIn signedIn = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        Player? renamed = await this._service.Rename(signedIn.Token, name, this._cancellation);

        // Assert
        Assert.Equal(
            ("Ada", "Ada"),
            (renamed?.Name, (await this._service.Find(signedIn.Token, this._cancellation))?.Name)
        );
    }

    [Fact]
    public async Task Rename_WhenTheTokenStandsForNoOne_IsNoOne()
    {
        // Arrange - nothing beyond the empty store

        // Act
        Player? renamed = await this._service.Rename("not a token", "Ada", this._cancellation);

        // Assert
        Assert.Null(renamed);
    }

    [Fact]
    public async Task Prefer_WhenGivenSettings_KeepsThemAndForgetsOneGivenNoValue()
    {
        // Arrange
        SignedIn signedIn = await this._service.SignIn(Login, "Ada", this._cancellation);
        _ = await this._service.Prefer(signedIn.Token, "theme", "light", this._cancellation);
        _ = await this._service.Prefer(signedIn.Token, "sound", "off", this._cancellation);

        // Act
        Player? preferred = await this._service.Prefer(signedIn.Token, "sound", string.Empty, this._cancellation);

        // Assert
        Assert.Equal(
            ("theme=light", "theme=light"),
            (
                string.Join(",", preferred!.Preferences.Select(setting => $"{setting.Key}={setting.Value}")),
                string.Join(
                    ",",
                    (await this._service.Find(signedIn.Token, this._cancellation))!.Preferences
                        .Select(setting => $"{setting.Key}={setting.Value}")
                )
            )
        );
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(65, 1, 0)]
    [InlineData(1, 65, 0)]
    [InlineData(1, 1, 32)]
    public async Task Prefer_WhenUnnamedTooLongOrOneTooMany_ThrowsPreferenceRefusedException(
        int nameLength,
        int valueLength,
        int keptAlready
    )
    {
        // Arrange
        SignedIn signedIn = await this._service.SignIn(Login, "Ada", this._cancellation);
        foreach (int kept in Enumerable.Range(0, keptAlready))
        {
            _ = await this._service.Prefer(signedIn.Token, $"kept{kept}", "on", this._cancellation);
        }

        // Act
        Task<Player?> preferring = this._service.Prefer(
            signedIn.Token,
            new string('n', nameLength),
            new string('v', valueLength),
            this._cancellation
        );

        // Assert
        PreferenceRefusedException refused = await Assert.ThrowsAsync<PreferenceRefusedException>(() => preferring);
        Assert.Equal(GameRequestFailure.Invalid, refused.Failure);
    }

    [Fact]
    public async Task Prefer_WhenTheTokenStandsForNoOne_IsNoOne()
    {
        // Arrange - nothing beyond the empty store

        // Act
        Player? preferred = await this._service.Prefer("not a token", "theme", "light", this._cancellation);

        // Assert
        Assert.Null(preferred);
    }

    [Fact]
    public async Task Describe_WhenGivenAProfile_KeepsItCleanedAndShowsOnlyServicesTheyUse()
    {
        // Arrange - Ada signs in with GitHub alone
        SignedIn signedIn = await this._service.SignIn(Login, "Ada", this._cancellation);
        string description = $"  I count.\r\nOften.\u0007{new string('x', PlayerService.MaximumDescriptionLength)}";

        // Act
        Player? described =
            await this._service.Describe(signedIn.Token, description, ["Google", Login.Provider], this._cancellation);

        // Assert
        Player kept = (await this._service.Find(signedIn.Token, this._cancellation))!;
        Assert.Equal(
            (
                PlayerService.MaximumDescriptionLength,
                "I count.\nOften.x",
                Login.Provider,
                described!.Description,
                Login.Provider
            ),
            (
                described.Description.Length,
                described.Description[..16],
                string.Join(",", described.ShownServices),
                kept.Description,
                string.Join(",", kept.Shown)
            )
        );
    }

    [Fact]
    public async Task Describe_WhenGivenNothing_ShowsNothing()
    {
        // Arrange
        SignedIn signedIn = await this._service.SignIn(Login, "Ada", this._cancellation);
        _ = await this._service.Describe(signedIn.Token, "Hello.", [Login.Provider], this._cancellation);

        // Act
        Player? described = await this._service.Describe(signedIn.Token, null, null, this._cancellation);

        // Assert
        Assert.Equal((string.Empty, 0), (described!.Description, described.ShownServices.Count));
    }

    [Fact]
    public async Task Describe_WhenTheTokenStandsForNoOne_IsNoOne()
    {
        // Arrange - nothing beyond the empty store

        // Act
        Player? described = await this._service.Describe("not a token", "Hello.", [], this._cancellation);

        // Assert
        Assert.Null(described);
    }

    [Fact]
    public void ShownServices_WhenAServiceShownIsUnlinked_LeavesItOut()
    {
        // Arrange
        Player player = new(new PlayerId("p"), "Ada", [Login])
        {
            Shown = Player.NoneShown.Add(Login.Provider).Add("Google"),
        };

        // Act
        ImmutableList<string> shown = player.ShownServices;

        // Assert
        Assert.Equal([Login.Provider], shown);
    }

    [Fact]
    public async Task LinkCode_WhenTheTokenStandsForNoOne_IsNone()
    {
        // Arrange - nothing beyond the empty store

        // Act
        string? code = await this._service.LinkCode("not a token", this._cancellation);

        // Assert
        Assert.Null(code);
    }

    [Fact]
    public async Task Link_WhenTheLoginIsNoOnes_MakesItThePlayersSoEitherSignsThemIn()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        string code = await this.CodeFor(ada);

        // Act
        SignedIn linked = await this._service.Link(code, Other, this._cancellation);

        // Assert
        SignedIn again = await this._service.SignIn(Other, "Someone else", this._cancellation);
        Assert.Equal(
            (ada.Player.Id, ada.Player.Id, 2, false),
            (linked.Player.Id, again.Player.Id, again.Player.Logins.Count, linked.Token == ada.Token)
        );
    }

    [Fact]
    public async Task Link_WhenTheLoginIsTheirsAlready_SignsThemIn()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        string code = await this.CodeFor(ada);

        // Act
        SignedIn linked = await this._service.Link(code, Login, this._cancellation);

        // Assert
        Assert.Equal((ada.Player.Id, 1), (linked.Player.Id, linked.Player.Logins.Count));
    }

    [Fact]
    public async Task Link_WhenTheLoginIsAnotherPlayers_MergesThatPlayerIntoThem()
    {
        // Arrange - Bea, signed in with Google, has an AI's token, a seat beside Ada's and a guest's, and standings
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn bea = await this._service.SignIn(Other, "Bea", this._cancellation);
        string ai = await this._service.AiToken(bea.Token, this._cancellation) ?? throw new InvalidOperationException();
        GameRecord game = new(
            GameId.New(),
            "ruleset",
            [
                new HumanSeat("a", ada.Player.Id),
                new HumanSeat("b", bea.Player.Id),
                new HumanSeat("c"),
                new BotSeat("random"),
            ],
            [],
            0
        );
        await this._games.Add(game, this._cancellation);
        await this._store.Keep(
            [
                new Standing(ada.Player.Id, "chess") { Elo = 1600, Won = 1 },
                new Standing(bea.Player.Id, "chess") { Elo = 1300, Lost = 2, Experience = 5 },
                new Standing(bea.Player.Id, "go") { Elo = 1550, Won = 1 },
            ],
            this._cancellation
        );
        string code = await this.CodeFor(ada);

        // Act
        SignedIn linked = await this._service.Link(code, Other, this._cancellation);

        // Assert
        Assert.Equal(
            (ada.Player.Id, "Ada", 2, (PlayerId?)ada.Player.Id, (PlayerId?)ada.Player.Id, (Player?)null),
            (linked.Player.Id, linked.Player.Name, linked.Player.Logins.Count,
                (await this._service.Find(bea.Token, this._cancellation))?.Id,
                (await this._service.Find(ai, this._cancellation))?.Id,
                await this._service.Profile(bea.Player.Id, this._cancellation))
        );
        GameRecord? reclaimed = await this._games.Find(game.Id, this._cancellation);
        Assert.Equal(
            [new HumanSeat("a", ada.Player.Id), new HumanSeat("b", ada.Player.Id), new HumanSeat("c"),
                new BotSeat("random")],
            reclaimed?.Controllers ?? []
        );
        ImmutableDictionary<PlayerId, Standing> chess =
            await this._store.Standings("chess", [ada.Player.Id, bea.Player.Id], this._cancellation);
        ImmutableDictionary<PlayerId, Standing> go =
            await this._store.Standings("go", [ada.Player.Id], this._cancellation);
        Assert.Equal(
            (1, 1400.0, 1, 2, 5, 1550.0),
            (chess.Count, chess[ada.Player.Id].Elo, chess[ada.Player.Id].Won, chess[ada.Player.Id].Lost,
                chess[ada.Player.Id].Experience, go[ada.Player.Id].Elo)
        );
    }

    [Fact]
    public async Task Link_WhenTheCodeWasUsedAlready_IsRefused()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        string code = await this.CodeFor(ada);
        _ = await this._service.Link(code, Login, this._cancellation);

        // Act
        Task linking = this._service.Link(code, Other, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<LinkExpiredException>(() => linking);
    }

    [Fact]
    public async Task Link_WhenTheCodesTimeIsUp_IsRefused()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        string code = await this.CodeFor(ada);
        this._time.Pass(LinkCodes.Lifetime);

        // Act
        Task linking = this._service.Link(code, Other, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<LinkExpiredException>(() => linking);
    }

    [Fact]
    public async Task Link_WhenAnEarlierCodeRanOutBeforeThisWasIssued_Links()
    {
        // Arrange - the code run out is let go as the new one is issued; that one is kept as a third is
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        _ = await this.CodeFor(ada);
        this._time.Pass(LinkCodes.Lifetime);
        string code = await this.CodeFor(ada);
        _ = await this.CodeFor(ada);

        // Act
        SignedIn linked = await this._service.Link(code, Other, this._cancellation);

        // Assert
        Assert.Equal(ada.Player.Id, linked.Player.Id);
    }

    [Fact]
    public async Task Link_WhenThePlayerIsGone_IsRefused()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        string code = await this.CodeFor(ada);
        _ = await this._service.Delete(ada.Token, this._cancellation);

        // Act
        Task linking = this._service.Link(code, Other, this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<LinkExpiredException>(() => linking);
    }

    [Fact]
    public async Task Unlink_WhenThePlayerHasAnotherLogin_LetsThatServicesGo()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        _ = await this._service.Link(await this.CodeFor(ada), Other, this._cancellation);

        // Act
        Player? unlinked = await this._service.Unlink(ada.Token, Other.Provider, this._cancellation);

        // Assert
        SignedIn again = await this._service.SignIn(Other, "Bea", this._cancellation);
        Assert.Equal(
            (Login, false),
            (unlinked?.Logins.Single(), again.Player.Id == ada.Player.Id)
        );
    }

    [Fact]
    public async Task Unlink_WhenItIsTheirLastLogin_IsRefused()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        LastLoginException refused = await Assert.ThrowsAsync<LastLoginException>(() =>
            this._service.Unlink(ada.Token, Login.Provider, this._cancellation)
        );

        // Assert
        Assert.Equal("GitHub is the only way left to sign in as this player: link another first.", refused.Message);
    }

    [Fact]
    public async Task Unlink_WhenTheTokenStandsForNoOne_IsNoOne()
    {
        // Arrange - nothing beyond the empty store

        // Act
        Player? unlinked = await this._service.Unlink("not a token", Login.Provider, this._cancellation);

        // Assert
        Assert.Null(unlinked);
    }

    [Fact]
    public async Task Profile_WhenThePlayerIsKnown_IsThem()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        Player? profile = await this._service.Profile(ada.Player.Id, this._cancellation);

        // Assert
        Assert.Equal("Ada", profile?.Name);
    }

    [Fact]
    public async Task Profile_WhenThePlayerIsUnknown_IsNoOne()
    {
        // Arrange - nothing beyond the empty store

        // Act
        Player? profile = await this._service.Profile(PlayerId.New(), this._cancellation);

        // Assert
        Assert.Null(profile);
    }

    [Fact]
    public async Task AiToken_WhenTheTokenStandsForAPlayer_IsAnAisTokenStandingForThem()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        string? issued = await this._service.AiToken(ada.Token, this._cancellation);

        // Assert
        Assert.Equal(
            (true, ada.Player.Id),
            (PlayerService.IsAiToken(issued), (await this._service.Find($"{issued}", this._cancellation))?.Id)
        );
    }

    [Fact]
    public async Task AiToken_WhenTheTokenStandsForNoOne_IsNone()
    {
        // Arrange - nothing beyond the empty store

        // Act
        string? issued = await this._service.AiToken("not a token", this._cancellation);

        // Assert
        Assert.Null(issued);
    }

    [Theory]
    [InlineData("ai token")]
    [InlineData("link code")]
    [InlineData("unlink")]
    [InlineData("rename")]
    [InlineData("delete")]
    public async Task Changing_WhenTheTokenIsAnAis_IsForbidden(string change)
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        string ai = await this._service.AiToken(ada.Token, this._cancellation) ?? throw new InvalidOperationException();

        // Act
        AiTokenRefusedException refused = await Assert.ThrowsAsync<AiTokenRefusedException>(() =>
            change switch
            {
                "ai token" => this._service.AiToken(ai, this._cancellation),
                "link code" => this._service.LinkCode(ai, this._cancellation),
                "unlink" => this._service.Unlink(ai, Login.Provider, this._cancellation),
                "rename" => this._service.Rename(ai, "Bot", this._cancellation),
                _ => this._service.Delete(ai, this._cancellation),
            }
        );

        // Assert
        Assert.Equal(GameRequestFailure.Forbidden, refused.Failure);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("seat-token", false)]
    [InlineData("ai-anything", true)]
    public void IsAiToken_WhenGivenAToken_SaysWhetherItBeginsAsAnAisDoes(string? token, bool expected)
    {
        // Arrange - nothing

        // Act
        bool isAi = PlayerService.IsAiToken(token);

        // Assert
        Assert.Equal(expected, isAi);
    }

    [Fact]
    public async Task RegisterBot_WhenAPlayerNamesOne_GivesItAnIdentityOfItsOwnAndAToken()
    {
        // Arrange - the user, 2026-12-09: outside bots "independent identities ... persistently registered"
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        SignedIn? bot = await this._service.RegisterBot(ada.Token, "  Deep  ", this._cancellation);

        // Assert - its token stands for it, and it is listed as Ada's
        Assert.Equal(
            ("Deep", ada.Player.Id, true, bot?.Player.Id, "Deep"),
            (
                bot?.Player.Name,
                bot?.Player.Owner,
                PlayerService.IsBotToken(bot?.Token),
                (await this._service.Find(bot!.Token, this._cancellation))?.Id,
                (await this._service.Bots(ada.Token, this._cancellation)).Single().Name
            )
        );
    }

    [Fact]
    public async Task RegisterBot_WhenTheTokenStandsForNoOne_RegistersNone()
    {
        // Arrange - nothing beyond the empty store

        // Act
        SignedIn? bot = await this._service.RegisterBot("not a token", "Deep", this._cancellation);

        // Assert
        Assert.Equal((null, 0), (bot, (await this._service.Bots("not a token", this._cancellation)).Count));
    }

    [Theory]
    [InlineData("Ada", "taken")]
    [InlineData(" ", "missing")]
    [InlineData("Deep", "too many")]
    public async Task RegisterBot_WhenTheNameIsTakenOrMissingOrThePlayerHasTheMost_IsRefused(
        string name,
        string refusal
    )
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        for (int bot = 0; refusal == "too many" && bot < PlayerService.MostBots; bot++)
        {
            _ = await this._service.RegisterBot(ada.Token, $"Bot {bot}", this._cancellation);
        }

        // Act
        GameRequestException refused = await Assert.ThrowsAnyAsync<GameRequestException>(() =>
            this._service.RegisterBot(ada.Token, name, this._cancellation)
        );

        // Assert
        Assert.Equal(
            refusal switch
            {
                "taken" => (typeof(NameTakenException), GameRequestFailure.Conflict),
                "missing" => (typeof(BotNameMissingException), GameRequestFailure.Invalid),
                _ => (typeof(TooManyBotsException), GameRequestFailure.Conflict),
            },
            (refused.GetType(), refused.Failure)
        );
    }

    [Fact]
    public async Task BotToken_WhenTheOwnerAsks_GivesTheirBotAnotherTokenButNoOneElsesBot()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn bea = await this._service.SignIn(Other, "Bea", this._cancellation);
        SignedIn deep = await this._service.RegisterBot(ada.Token, "Deep", this._cancellation)
            ?? throw new InvalidOperationException();

        // Act
        string? issued = await this._service.BotToken(ada.Token, deep.Player.Id, this._cancellation);
        string? stolen = await this._service.BotToken(bea.Token, deep.Player.Id, this._cancellation);

        // Assert
        Assert.Equal(
            (deep.Player.Id, null),
            ((await this._service.Find(issued!, this._cancellation))?.Id, stolen)
        );
    }

    [Fact]
    public async Task RemoveBot_WhenTheOwnerAsks_ForgetsTheirBotButNoOneElsesBot()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn bea = await this._service.SignIn(Other, "Bea", this._cancellation);
        SignedIn deep = await this._service.RegisterBot(ada.Token, "Deep", this._cancellation)
            ?? throw new InvalidOperationException();

        // Act
        bool byBea = await this._service.RemoveBot(bea.Token, deep.Player.Id, this._cancellation);
        bool byAda = await this._service.RemoveBot(ada.Token, deep.Player.Id, this._cancellation);
        bool again = await this._service.RemoveBot(ada.Token, deep.Player.Id, this._cancellation);

        // Assert
        Assert.Equal(
            (false, true, false, 0),
            (byBea, byAda, again, (await this._service.Bots(ada.Token, this._cancellation)).Count)
        );
    }

    [Theory]
    [InlineData("no one")]
    [InlineData("no bot")]
    [InlineData("a person")]
    public async Task BotTokenOrRemoveBot_WhenTheTokenStandsForNoOneOrTheBotIsUnknown_DoesNothing(string unknown)
    {
        // Arrange - a person is no bot, even to their own token
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn deep = await this._service.RegisterBot(ada.Token, "Deep", this._cancellation)
            ?? throw new InvalidOperationException();
        (string token, PlayerId bot) = unknown switch
        {
            "no one" => ("not a token", deep.Player.Id),
            "no bot" => (ada.Token, new PlayerId("unknown")),
            _ => (ada.Token, ada.Player.Id),
        };

        // Act
        string? issued = await this._service.BotToken(token, bot, this._cancellation);
        bool removed = await this._service.RemoveBot(token, bot, this._cancellation);

        // Assert
        Assert.Equal((null, false), (issued, removed));
    }

    [Fact]
    public async Task Delete_WhenThePlayerHasBots_ForgetsThemToo()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn deep = await this._service.RegisterBot(ada.Token, "Deep", this._cancellation)
            ?? throw new InvalidOperationException();

        // Act
        _ = await this._service.Delete(ada.Token, this._cancellation);

        // Assert
        Assert.Null(await this._store.ById(deep.Player.Id, this._cancellation));
    }

    [Theory]
    [InlineData("register")]
    [InlineData("bots")]
    [InlineData("bot token")]
    [InlineData("remove bot")]
    [InlineData("rename")]
    public async Task Changing_WhenTheTokenIsABots_IsForbidden(string change)
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn deep = await this._service.RegisterBot(ada.Token, "Deep", this._cancellation)
            ?? throw new InvalidOperationException();

        // Act
        AiTokenRefusedException refused = await Assert.ThrowsAsync<AiTokenRefusedException>(() =>
            change switch
            {
                "register" => this._service.RegisterBot(deep.Token, "Blue", this._cancellation),
                "bots" => this._service.Bots(deep.Token, this._cancellation),
                "bot token" => this._service.BotToken(deep.Token, deep.Player.Id, this._cancellation),
                "remove bot" => this._service.RemoveBot(deep.Token, deep.Player.Id, this._cancellation),
                _ => this._service.Rename(deep.Token, "Blue", this._cancellation),
            }
        );

        // Assert
        Assert.Equal(GameRequestFailure.Forbidden, refused.Failure);
    }

    [Fact]
    public async Task NamesOf_WhenAnOutsideBotHoldsASeat_NamesItByItsOwnNameAndItsOwners()
    {
        // Arrange
        SignedIn ada = await this._service.SignIn(Login, "Ada", this._cancellation);
        SignedIn deep = await this._service.RegisterBot(ada.Token, "Deep", this._cancellation)
            ?? throw new InvalidOperationException();
        HumanSeat seat = new("A", deep.Player.Id, IsAi: true);

        // Act
        ImmutableDictionary<HumanSeat, string> names = await this._service.NamesOf([seat], this._cancellation);

        // Assert
        Assert.Equal("Deep (Ada's bot)", names[seat]);
    }

    [Fact]
    public async Task SignIn_WhenAgain_CountsEachTime()
    {
        // Arrange
        _ = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Act
        SignedIn again = await this._service.SignIn(Login, "Ada", this._cancellation);

        // Assert
        Assert.Equal(2, (await this._store.ById(again.Player.Id, this._cancellation))?.SignIns);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("ai-anything", false)]
    [InlineData("bot-anything", true)]
    public void IsBotToken_WhenGivenAToken_SaysWhetherItBeginsAsABotsDoes(string? token, bool expected)
    {
        // Arrange - nothing

        // Act
        bool isBot = PlayerService.IsBotToken(token);

        // Assert
        Assert.Equal(expected, isBot);
    }

    [Fact]
    public void New_WhenTwoAreMade_AreDifferent()
    {
        // Arrange - nothing

        // Act
        (PlayerId first, PlayerId second) = (PlayerId.New(), PlayerId.New());

        // Assert
        Assert.NotEqual(first, second);
    }

    private async Task<string> CodeFor(SignedIn signedIn) =>
        await this._service.LinkCode(signedIn.Token, this._cancellation) ?? throw new InvalidOperationException();
}
