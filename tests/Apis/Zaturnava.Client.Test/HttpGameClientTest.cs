using System.Collections.Immutable;
using System.Net;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Client.Test;

public sealed class HttpGameClientTest
{
    private const string HistoryJson =
        """
        {"format":1,"gameId":"g","rulesetId":"chaturaji-2027","seats":[],"actions":[],
         "outcome":{"winners":[0,2],"ending":"agreement","reason":"every player agreed to end it"}}
        """;

    private const string PageJson =
        """
        {"games":[{"id":"g","rulesetId":"chaturaji-2027","version":2,"openSeats":[1]}],"total":1,"page":1,
         "pageSize":20}
        """;

    private const string ViewJson =
        """
        {"id":"g","rulesetId":"chaturaji-2027","rulesetName":"Chaturaji 2027","version":1,"turnNumber":1,
         "decidingSeat":0,"cells":[],"pieces":[],"seats":[],"legalActions":[]}
        """;

    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Catalog_WhenAsked_GetsTheCatalog()
    {
        // Arrange
        StubServer server = new(
            HttpStatusCode.OK,
            """
            {"rulesets":[{"id":"chaturaji-2027","name":"Chaturaji 2027","seatCount":4}],
            "bots":[{"id":"random","name":"Random","description":"Any move.","usesAi":false}]}
            """
        );

        // Act
        CatalogDto catalog = await Client(server).Catalog(this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/catalog", "chaturaji-2027", "random"),
            (server.Method, server.Path, catalog.Rulesets.Single().Id, catalog.Bots.Single().Id)
        );
    }

    [Fact]
    public async Task BoardBudget_WhenAsked_GetsWhatTheRulesetRecommendsAtTheSize()
    {
        // Arrange
        StubServer server = new(
            HttpStatusCode.OK,
            """{"draftBudget":195,"draftBudgetLimit":1104,"recommendedStartingPoints":31}"""
        );

        // Act
        BoardBudgetDto budget = await Client(server).BoardBudget(
            "grand legions",
            new BoardSizeDto(12, 14, 4, 4),
            this._cancellation
        );

        // Assert
        Assert.Equal(
            (
                "GET",
                "/api/rulesets/grand%20legions/budget",
                "?width=12&height=14&kingdomWidth=4&kingdomDepth=4",
                new BoardBudgetDto { DraftBudget = 195, DraftBudgetLimit = 1104, RecommendedStartingPoints = 31 }
            ),
            (server.Method, server.Path, server.Query, budget)
        );
    }

    [Fact]
    public async Task List_WhenAsked_GetsTheGames()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, PageJson);

        // Act
        GamePageDto page = await Client(server).List(null, this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/games", string.Empty, "g", 1),
            (server.Method, server.Path, server.Query, page.Games.Single().Id, page.Total)
        );
    }

    [Fact]
    public async Task List_WhenGivenAQuery_AsksByIt()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, PageJson);

        // Act
        _ = await Client(server).List(new GameListQuery("grand legions", Open: true, Page: 2), this._cancellation);

        // Assert
        Assert.Equal("?ruleset=grand%20legions&open=true&page=2", server.Query);
    }

    [Fact]
    public async Task RemoveScenarioGames_WhenAsked_DeletesThemAndSaysHowMany()
    {
        // Arrange - the user's request of 2026-11-19
        StubServer server = new(HttpStatusCode.OK, """{"removed":3}""");

        // Act
        ScenarioGamesRemovedDto removed = await Client(server).RemoveScenarioGames(this._cancellation);

        // Assert
        Assert.Equal(("DELETE", "/api/scenario-games", 3), (server.Method, server.Path, removed.Removed));
    }

    [Fact]
    public async Task Create_WhenGivenARequest_PostsItAsJson()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.Created, """{"gameId":"g"}""");

        // Act
        GameCreatedDto created =
            await Client(server).Create(new CreateGameRequest("chaturaji-2027", [null, "random"]), this._cancellation);

        // Assert
        Assert.Equal(
            (
                "POST",
                "/api/games",
                """{"rulesetId":"chaturaji-2027","bots":[null,"random"],"scenario":null,"continuing":null,"""
                    + "\"areArmiesAlike\":false,\"armiesOf\":null,\"isDrafted\":false,"
                    + "\"draftBudget\":null,\"surplus\":null,\"mostStartingPoints\":null,\"drafter\":null,"
                    + "\"isDraftSecret\":false,"
                    + "\"isDraftHiddenFromAllies\":false,\"board\":null,\"promotesAtSide\":false,"
                    + "\"isForPlayers\":false,\"areDiceOff\":false,\"idleRounds\":null,\"opener\":null,"
                    + "\"isLostWithoutLeaders\":false,\"idleSeconds\":null,\"botSeconds\":null,"
                    + "\"startRows\":null,\"faceOffPause\":null,"
                    + "\"terrainMask\":0,"
                    + "\"terrainValue\":0}",
                "g"
            ),
            (server.Method, server.Path, server.Body, created.GameId)
        );
    }

    [Fact]
    public async Task Get_WhenGivenAGame_GetsItsView()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, ViewJson);

        // Act
        GameViewDto view = await Client(server).Get("g", this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/games/g", "Chaturaji 2027", null),
            (server.Method, server.Path, view.RulesetName, server.Authorization)
        );
    }

    [Fact]
    public async Task History_WhenGivenAGame_GetsItsHistory()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, HistoryJson);

        // Act
        GameHistoryDto history = await Client(server).History("g", this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/games/g/history", "agreement"),
            (server.Method, server.Path, history.Outcome?.Ending)
        );
    }

    [Fact]
    public async Task Leaderboard_WhenGivenAGame_GetsWhoStandsHighestAtIt()
    {
        // Arrange
        StubServer server = new(
            HttpStatusCode.OK,
            """[{"place":1,"name":"Ada","elo":1516,"experience":14,"won":1,"lost":0,"drawn":0}]"""
        );

        // Act
        ImmutableList<StandingDto> leaders = await Client(server).Leaderboard("chaturaji 2027", this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/leaderboards/chaturaji%202027", new StandingDto(1, "Ada", 1516, 14, 1, 0, 0)),
            (server.Method, server.Path, Assert.Single(leaders))
        );
    }

    [Fact]
    public async Task BotLeaderboard_WhenGivenAGame_GetsTheBotsStandingHighestAtIt()
    {
        // Arrange
        StubServer server = new(
            HttpStatusCode.OK,
            """[{"place":1,"name":"Sage","points":9,"won":3,"lost":1,"drawn":0,"lostAgainstPeople":1}]"""
        );

        // Act
        ImmutableList<BotStandingDto> leaders = await Client(server).BotLeaderboard("chess", this._cancellation);

        // Assert
        Assert.Equal(
            (
                "GET",
                "/api/leaderboards/chess/bots",
                new BotStandingDto(1, "Sage", 9, 3, 1, 0) { LostAgainstPeople = 1 }
            ),
            (server.Method, server.Path, Assert.Single(leaders))
        );
    }

    [Fact]
    public async Task Histories_WhenAskedForAPage_GetsThatPageOfFinishedGamesHistories()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, $"[{HistoryJson}]");

        // Act
        ImmutableList<GameHistoryDto> histories = await Client(server).Histories(3, 50, this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/history", "?page=3&pageSize=50", "g"),
            (server.Method, server.Path, server.Query, histories.Single().GameId)
        );
    }

    [Fact]
    public async Task FillOpenSeats_WhenAsked_PostsWithTheSeatsToken()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, ViewJson);

        // Act
        _ = await Client(server).FillOpenSeats("g", "secret", this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/games/g/fill", "Bearer secret"),
            (server.Method, server.Path, server.Authorization)
        );
    }

    [Fact]
    public async Task ReplaceAway_WhenAsked_PostsWithTheSeatsToken()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, ViewJson);

        // Act
        _ = await Client(server).ReplaceAway("g", "secret", this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/games/g/replace", "Bearer secret"),
            (server.Method, server.Path, server.Authorization)
        );
    }

    [Fact]
    public async Task Advance_WhenGivenAVersion_PostsIt()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, ViewJson);

        // Act
        _ = await Client(server).Advance("g", 7, this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/games/g/advance", null, """{"version":7}"""),
            (server.Method, server.Path, server.Authorization, server.Body)
        );
    }

    [Fact]
    public async Task Get_WhenGivenASeatsToken_GetsTheViewWithIt()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, ViewJson);

        // Act
        _ = await Client(server).Get("g", "secret", this._cancellation);

        // Assert
        Assert.Equal(("GET", "/api/games/g", "Bearer secret"), (server.Method, server.Path, server.Authorization));
    }

    [Fact]
    public async Task Advance_WhenGivenASeatsToken_PostsWithIt()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, ViewJson);

        // Act
        _ = await Client(server).Advance("g", 7, "secret", this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/games/g/advance", "Bearer secret"),
            (server.Method, server.Path, server.Authorization)
        );
    }

    [Fact]
    public async Task Claim_WhenGivenASeat_PostsToTheSeat()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"token":"secret"}""");

        // Act
        SeatClaimedDto claimed = await Client(server).Claim("g", 2, null, null, this._cancellation);

        // Assert
        Assert.Equal(("POST", "/api/games/g/seats/2", "secret"), (server.Method, server.Path, claimed.Token));
    }

    [Fact]
    public async Task Claim_WhenAPlayerOrANicknameIsGiven_SendsThePlayersTokenAndTheNickname()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"token":"secret"}""");

        // Act
        _ = await Client(server).Claim("g", 2, "player", new ClaimSeatRequest("Ada", true), this._cancellation);

        // Assert
        Assert.Equal(
            ("Bearer player", """{"nickname":"Ada","isAi":true,"aliasToken":null}"""),
            (server.Authorization, server.Body)
        );
    }

    [Fact]
    public async Task Awaiting_WhenTheTokenStandsForAPlayer_GetsTheGamesWaitingForThem()
    {
        // Arrange
        StubServer server = new(
            HttpStatusCode.OK,
            """[{"game":{"id":"g","rulesetId":"r","version":3,"openSeats":[],"players":["Ada"],"moves":2},"seat":0}]"""
        );

        // Act
        ImmutableList<AwaitedGameDto>? awaited = await Client(server).Awaiting("player", this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/players/me/awaiting", "Bearer player", "g", 0),
            (server.Method, server.Path, server.Authorization, awaited?[0].Game.Id, awaited?[0].Seat)
        );
    }

    [Fact]
    public async Task TakeBack_WhenGivenASeat_PostsThePlayersTokenToTakeItBack()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"token":"secret"}""");

        // Act
        SeatClaimedDto taken = await Client(server).TakeBack("g", 2, "player", this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/games/g/seats/2/take-back", "Bearer player", "secret"),
            (server.Method, server.Path, server.Authorization, taken.Token)
        );
    }

    [Fact]
    public async Task TakeOver_WhenGivenASeat_PostsThePlayersTokenToTakeItOver()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"token":"secret"}""");

        // Act
        SeatClaimedDto taken =
            await Client(server).TakeOver("g", 2, "player", new ClaimSeatRequest("Ada"), this._cancellation);

        // Assert
        Assert.Equal(
            (
                "POST",
                "/api/games/g/seats/2/take-over",
                "Bearer player",
                """{"nickname":"Ada","isAi":false,"aliasToken":null}""",
                "secret"
            ),
            (server.Method, server.Path, server.Authorization, server.Body, taken.Token)
        );
    }

    [Fact]
    public async Task Identify_WhenGivenASeatHeld_PutsWhoHoldsItToTheSeat()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.NoContent, string.Empty);

        // Act
        await Client(server).Identify("g", 2, "player", new IdentifySeatRequest("secret", "Ada"), this._cancellation);

        // Assert
        Assert.Equal(
            (
                "PUT",
                "/api/games/g/seats/2",
                "Bearer player",
                """{"token":"secret","nickname":"Ada","aliasToken":null}"""
            ),
            (server.Method, server.Path, server.Authorization, server.Body)
        );
    }

    [Fact]
    public async Task Identify_WhenRefused_ThrowsWithTheReason()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.Forbidden, """{"detail":"Not your seat."}""");

        // Act
        GameRequestRefusedException refused = await Assert.ThrowsAsync<GameRequestRefusedException>(() =>
            Client(server).Identify("g", 2, null, new IdentifySeatRequest("secret"), this._cancellation)
        );

        // Assert
        Assert.Equal((Refusal.Forbidden, "Not your seat."), (refused.Refusal, refused.Message));
    }

    [Fact]
    public async Task Submit_WhenGivenAnAction_PostsItWithTheSeatsToken()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, ViewJson);
        ActionDto pass = new("pass", ImmutableSortedDictionary.CreateRange([KeyValuePair.Create("actor", "0")]));

        // Act
        _ = await Client(server).Submit("g", "secret", pass, this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/games/g/actions", "Bearer secret", """{"kind":"pass","arguments":{"actor":"0"}}"""),
            (server.Method, server.Path, server.Authorization, server.Body)
        );
    }

    [Fact]
    public async Task Chat_WhenGivenAToken_GetsWhatCameLaterWithIt()
    {
        // Arrange
        StubServer server = new(
            HttpStatusCode.OK,
            """[{"number":4,"seat":1,"channel":"team","text":"Hold","at":"2026-10-31T12:00:00+00:00"}]"""
        );

        // Act
        ImmutableList<ChatMessageDto> said = await Client(server).Chat("g", "secret", 3, this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/games/g/chat", "?after=3", "Bearer secret", "Hold"),
            (server.Method, server.Path, server.Query, server.Authorization, said.Single().Text)
        );
    }

    [Fact]
    public async Task Chat_WhenWatching_GetsWithoutAToken()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, "[]");

        // Act
        _ = await Client(server).Chat("g", null, 0, this._cancellation);

        // Assert
        Assert.Null(server.Authorization);
    }

    [Fact]
    public async Task Say_WhenGivenWords_PostsThemWithTheSeatsToken()
    {
        // Arrange
        StubServer server = new(
            HttpStatusCode.OK,
            """{"number":1,"seat":0,"channel":"table","text":"Hi","at":"2026-10-31T12:00:00+00:00"}"""
        );

        // Act
        ChatMessageDto said =
            await Client(server).Say("g", "secret", new SayRequest(ChatChannels.Table, "Hi"), this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/games/g/chat", "Bearer secret", """{"channel":"table","text":"Hi"}""", 1),
            (server.Method, server.Path, server.Authorization, server.Body, said.Number)
        );
    }

    [Fact]
    public async Task SignInProviders_WhenAsked_GetsTheirNames()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """["GitHub"]""");

        // Act
        ImmutableList<string> providers = await Client(server).SignInProviders(this._cancellation);

        // Assert
        Assert.Equal(("GET", "/api/signin", "GitHub"), (server.Method, server.Path, providers.Single()));
    }

    [Fact]
    public async Task Me_WhenTheTokenStandsForAPlayer_GetsThemWithIt()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"id":"p","name":"Ada"}""");

        // Act
        PlayerDto? player = await Client(server).Me("secret", this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/players/me", "Bearer secret", new PlayerDto("p", "Ada")),
            (server.Method, server.Path, server.Authorization, player)
        );
    }

    [Fact]
    public async Task Me_WhenTheTokenStandsForNoOne_IsNoOne()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.Unauthorized, string.Empty);

        // Act
        PlayerDto? player = await Client(server).Me("forgotten", this._cancellation);

        // Assert
        Assert.Null(player);
    }

    [Fact]
    public async Task Rename_WhenGivenAName_PutsItWithTheToken()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"id":"p","name":"Countess","services":["GitHub"]}""");

        // Act
        PlayerDto? player = await Client(server).Rename("secret", "Countess", this._cancellation);

        // Assert
        Assert.Equal(
            ("PUT", "/api/players/me", "Bearer secret", """{"name":"Countess"}""", "Countess", "GitHub"),
            (server.Method, server.Path, server.Authorization, server.Body, player?.Name, player?.Services?.Single())
        );
    }

    [Fact]
    public async Task Prefer_WhenGivenASetting_PutsItWithTheToken()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"id":"p","name":"Ada","preferences":{"theme":"light"}}""");

        // Act
        PlayerDto? player = await Client(server).Prefer("secret", new("theme", "light"), this._cancellation);

        // Assert
        Assert.Equal(
            ("PUT", "/api/players/me/preferences", "Bearer secret", """{"name":"theme","value":"light"}""", "light"),
            (server.Method, server.Path, server.Authorization, server.Body, player?.Preferences["theme"])
        );
    }

    [Fact]
    public async Task Describe_WhenGivenAProfile_PutsItWithTheToken()
    {
        // Arrange
        StubServer server = new(
            HttpStatusCode.OK,
            """{"id":"p","name":"Ada","description":"Counts.","shown":["GitHub"]}"""
        );

        // Act
        PlayerDto? player = await Client(server).Describe("secret", new("Counts.", ["GitHub"]), this._cancellation);

        // Assert
        Assert.Equal(
            (
                "PUT",
                "/api/players/me/profile",
                "Bearer secret",
                """{"description":"Counts.","shown":["GitHub"]}""",
                "Counts.",
                "GitHub"
            ),
            (server.Method, server.Path, server.Authorization, server.Body, player?.Description, player?.Shown.Single())
        );
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"id":"r1"}""", "r1")]
    [InlineData(HttpStatusCode.Unauthorized, "", null)]
    public async Task ReportBug_WhenAnswered_PostsTheReportWithTheTokenAndIsItsIdIfTheTokenStandsForSomeone(
        HttpStatusCode status,
        string body,
        string? expected
    )
    {
        // Arrange
        StubServer server = new(status, body);
        ReportBugRequest request = new("Odd.") { ViewVersion = 3 };

        // Act
        BugReportedDto? reported = await Client(server).ReportBug("g1", "secret", request, this._cancellation);

        // Assert
        Assert.Equal(
            (
                "POST",
                "/api/games/g1/bug-reports",
                "Bearer secret",
                """{"description":"Odd.","viewVersion":3,"selectedCell":null,"inspectedPiece":null}""",
                expected
            ),
            (server.Method, server.Path, server.Authorization, server.Body, reported?.Id)
        );
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"code":"c0de"}""", "c0de")]
    [InlineData(HttpStatusCode.Unauthorized, "", null)]
    public async Task LinkCode_WhenAnswered_IsTheCodeIfTheTokenStandsForSomeone(
        HttpStatusCode status,
        string body,
        string? expected
    )
    {
        // Arrange
        StubServer server = new(status, body);

        // Act
        string? code = await Client(server).LinkCode("secret", this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/players/me/link-code", "Bearer secret", expected),
            (server.Method, server.Path, server.Authorization, code)
        );
    }

    [Fact]
    public async Task Unlink_WhenGivenAService_DeletesItsLogin()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"id":"p","name":"Ada","services":["Google"]}""");

        // Act
        PlayerDto? player = await Client(server).Unlink("secret", "Git Hub", this._cancellation);

        // Assert
        Assert.Equal(
            ("DELETE", "/api/players/me/logins/Git%20Hub", "Bearer secret", "Google"),
            (server.Method, server.Path, server.Authorization, player?.Services?.Single())
        );
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"token":"ai-1"}""", "ai-1")]
    [InlineData(HttpStatusCode.Unauthorized, "", null)]
    public async Task AiToken_WhenAnswered_IsTheTokenIfTheTokenStandsForSomeone(
        HttpStatusCode status,
        string body,
        string? expected
    )
    {
        // Arrange
        StubServer server = new(status, body);

        // Act
        string? token = await Client(server).AiToken("secret", this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/players/me/ai-token", "Bearer secret", expected),
            (server.Method, server.Path, server.Authorization, token)
        );
    }

    [Fact]
    public async Task MyBots_WhenAnswered_AreTheBots()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """[{"id":"b","name":"Deep"}]""");

        // Act
        ImmutableList<OutsideBotDto>? bots = await Client(server).MyBots("secret", this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/players/me/bots", "Bearer secret", "Deep"),
            (server.Method, server.Path, server.Authorization, bots?.Single().Name)
        );
    }

    [Fact]
    public async Task Invitations_WhenAnswered_AreTheSeatsAskedForWithTheWait()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """[{"gameId":"g","seat":1,"rulesetId":"tiny"}]""");

        // Act
        ImmutableList<InvitationDto>? invitations = await Client(server).Invitations("bot-1", 50, this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/players/me/invitations", "?wait=50", "Bearer bot-1", new InvitationDto("g", 1, "tiny")),
            (server.Method, server.Path, server.Query, server.Authorization, invitations?.Single())
        );
    }

    [Fact]
    public async Task Invitations_WhenTheBotSaysWhichGamesItPlays_AsksForThoseAlone()
    {
        // Arrange - the user, 2026-12-12: "there isn't any way to tell the system which games a bot plays"
        StubServer server = new(HttpStatusCode.OK, "[]");

        // Act
        _ = await Client(server).Invitations("bot-1", 50, ["chaturaji-2027", "grand-legions"], this._cancellation);

        // Assert
        Assert.Equal("?wait=50&games=chaturaji-2027%2Cgrand-legions", server.Query);
    }

    [Fact]
    public async Task WaitingBots_WhenAnswered_AreTheBotsWithTheirOwners()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """[{"id":"b","name":"Deep","owner":"Ada"}]""");

        // Act
        ImmutableList<WaitingBotDto> waiting = await Client(server).WaitingBots(this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/outside-bots", new WaitingBotDto("b", "Deep", "Ada")),
            (server.Method, server.Path, waiting.Single())
        );
    }

    [Fact]
    public async Task RegisterBot_WhenAnswered_IsTheBotWithItsToken()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"id":"b","name":"Deep","token":"bot-1"}""");

        // Act
        OutsideBotDto? bot = await Client(server).RegisterBot("secret", "Deep", this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/players/me/bots", "Bearer secret", "bot-1"),
            (server.Method, server.Path, server.Authorization, bot?.Token)
        );
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"id":"b 1","name":"","token":"bot-2"}""", "bot-2")]
    [InlineData(HttpStatusCode.Unauthorized, "", null)]
    public async Task BotToken_WhenAnswered_IsTheTokenIfTheBotIsTheirs(
        HttpStatusCode status,
        string body,
        string? expected
    )
    {
        // Arrange
        StubServer server = new(status, body);

        // Act
        string? token = await Client(server).BotToken("secret", "b 1", this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/players/me/bots/b%201/token", expected),
            (server.Method, server.Path, token)
        );
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, true)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    public async Task RemoveBot_WhenAnswered_IsWhetherItWasTheirs(HttpStatusCode status, bool expected)
    {
        // Arrange
        StubServer server = new(status, string.Empty);

        // Act
        bool removed = await Client(server).RemoveBot("secret", "b", this._cancellation);

        // Assert
        Assert.Equal(("DELETE", "/api/players/me/bots/b", expected), (server.Method, server.Path, removed));
    }

    [Theory]
    [InlineData(
        HttpStatusCode.OK,
        """{"id":"p 1","name":"Ada","description":"Counts.","services":["GitHub"]}""",
        "Ada: Counts. GitHub"
    )]
    [InlineData(HttpStatusCode.NotFound, "", null)]
    public async Task Profile_WhenAnswered_IsThePlayerIfKnown(HttpStatusCode status, string body, string? expected)
    {
        // Arrange
        StubServer server = new(status, body);

        // Act
        ProfileDto? profile = await Client(server).Profile("p 1", this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/players/p%201", null, expected),
            (
                server.Method,
                server.Path,
                server.Authorization,
                profile is null ? null : $"{profile.Name}: {profile.Description} {string.Join(",", profile.Services)}"
            )
        );
    }

    [Fact]
    public async Task SignOut_WhenGivenAToken_DeletesItsSession()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.NoContent, string.Empty);

        // Act
        await Client(server).SignOut("secret", this._cancellation);

        // Assert
        Assert.Equal(
            ("DELETE", "/api/players/me/session", "Bearer secret"),
            (server.Method, server.Path, server.Authorization)
        );
    }

    [Fact]
    public async Task TakeAlias_WhenGivenTheTokenHeld_PostsTheAliasWithIt()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, """{"alias":"Ada 2","token":"held"}""");

        // Act
        GuestAliasDto taken = await Client(server).TakeAlias("Ada", "held", this._cancellation);

        // Assert
        Assert.Equal(
            ("POST", "/api/aliases", "Bearer held", """{"alias":"Ada"}""", new GuestAliasDto("Ada 2", "held")),
            (server.Method, server.Path, server.Authorization, server.Body, taken)
        );
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"alias":"Ada","token":"held"}""", "Ada")]
    [InlineData(HttpStatusCode.Unauthorized, "", null)]
    public async Task MyAlias_WhenAnswered_IsTheAliasIfStillHeld(HttpStatusCode status, string body, string? expected)
    {
        // Arrange
        StubServer server = new(status, body);

        // Act
        GuestAliasDto? held = await Client(server).MyAlias("held", this._cancellation);

        // Assert
        Assert.Equal(
            ("GET", "/api/aliases/mine", "Bearer held", expected),
            (server.Method, server.Path, server.Authorization, held?.Alias)
        );
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, true)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    public async Task DeleteMe_WhenAnswered_SaysWhetherThereWasAnAccountToDelete(HttpStatusCode status, bool expected)
    {
        // Arrange
        StubServer server = new(status, string.Empty);

        // Act
        bool isDeleted = await Client(server).DeleteMe("secret", this._cancellation);

        // Assert
        Assert.Equal(
            ("DELETE", "/api/players/me", "Bearer secret", expected),
            (server.Method, server.Path, server.Authorization, isDeleted)
        );
    }

    [Fact]
    public async Task DeleteMe_WhenTheServerFails_ThrowsHttpRequestException()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.BadGateway, "<html>down</html>");

        // Act
        Task<bool> deleting = Client(server).DeleteMe("secret", this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<HttpRequestException>(() => deleting);
    }

    [Fact]
    public async Task Send_WhenTheServerRefusesWithAProblem_ThrowsItsRefusalAndDetail()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.Conflict, """{"title":"Conflict","detail":"Seat 2 is taken."}""");

        // Act
        Task<SeatClaimedDto> claiming = Client(server).Claim("g", 2, null, null, this._cancellation);
        GameRequestRefusedException refused = await Assert.ThrowsAsync<GameRequestRefusedException>(() => claiming);

        // Assert
        Assert.Equal((Refusal.Conflict, "Seat 2 is taken."), (refused.Refusal, refused.Message));
    }

    [Fact]
    public async Task Submit_WhenTheActionIsRefused_ThrowsWhyTheVersionNowAndTheActionsTheSeatMayTakeNow()
    {
        // Arrange - issue 769: the refusal says why, the game's version now, and what the seat may do now
        StubServer server = new(
            (HttpStatusCode)RefusalStatus.Illegal,
            """
            {"title":"Illegal","detail":"That move is not allowed now.","reason":"stale","version":9,
             "legalActions":[{"kind":"pass","arguments":{"actor":"0"}}]}
            """
        );
        ActionDto move = new("move", ImmutableSortedDictionary.CreateRange([KeyValuePair.Create("actor", "0")]));

        // Act
        Task<GameViewDto> submitting = Client(server).Submit("g", "secret", move, this._cancellation);
        GameRequestRefusedException refused = await Assert.ThrowsAsync<GameRequestRefusedException>(() => submitting);

        // Assert
        Assert.Equal(
            (Refusal.Illegal, ActionRefusalReasons.Stale, 9, "pass"),
            (refused.Refusal, refused.Reason, refused.Version, refused.LegalActions.Single().Kind)
        );
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    public async Task Send_WhenTheRefusalExplainsNothing_SaysItWasRefused(string body)
    {
        // Arrange
        StubServer server = new(HttpStatusCode.NotFound, body);

        // Act
        Task<GameViewDto> getting = Client(server).Get("g", this._cancellation);
        GameRequestRefusedException refused = await Assert.ThrowsAsync<GameRequestRefusedException>(() => getting);

        // Assert - and nothing of an action refused
        Assert.Equal(
            (Refusal.NotFound, "The game server refused the request (404).", null, null, 0),
            (refused.Refusal, refused.Message, refused.Reason, refused.Version, refused.LegalActions.Count)
        );
    }

    [Fact]
    public async Task Send_WhenTheServerFailsOtherwise_ThrowsHttpRequestException()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.BadGateway, "<html>down</html>");

        // Act
        Task<GameViewDto> getting = Client(server).Get("g", this._cancellation);
        HttpRequestException failed = await Assert.ThrowsAsync<HttpRequestException>(() => getting);

        // Assert
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
    }

    [Fact]
    public async Task Send_WhenASuccessHasNoBody_ThrowsHttpRequestException()
    {
        // Arrange
        StubServer server = new(HttpStatusCode.OK, "null");

        // Act
        Task<GameViewDto> getting = Client(server).Get("g", this._cancellation);

        // Assert
        _ = await Assert.ThrowsAsync<HttpRequestException>(() => getting);
    }

    private static HttpGameClient Client(StubServer server) => new(server.Client());
}
