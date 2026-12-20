namespace Net.NowhereAtAll.Zaturnava.Contracts.Test;

public sealed class GameRoutesTest
{
    [Fact]
    public void Game_WhenTheIdNeedsEscaping_EscapesIt()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.Game("a/b c");

        // Assert
        Assert.Equal("api/games/a%2Fb%20c", route);
    }

    [Fact]
    public void BoardBudget_WhenTheRulesetNeedsEscaping_EscapesItAndAsksTheSize()
    {
        // Arrange - a 20 x 18 board, kingdoms 8 x 5
        BoardSizeDto board = new(20, 18, 8, 5);

        // Act
        string route = GameRoutes.BoardBudget("a/b c", board);

        // Assert
        Assert.Equal("api/rulesets/a%2Fb%20c/budget?width=20&height=18&kingdomWidth=8&kingdomDepth=5", route);
    }

    [Fact]
    public void InvitationsWaiting_WhenGivenAWait_AsksToBeHeldThatLong()
    {
        // Arrange - nothing beyond the wait

        // Act
        string route = GameRoutes.InvitationsWaiting(50);

        // Assert
        Assert.Equal("api/players/me/invitations?wait=50", route);
    }

    [Theory]
    [InlineData("", "api/players/me/invitations?wait=5")]
    [InlineData("gl,chaturaji-2027", "api/players/me/invitations?wait=5&games=gl%2Cchaturaji-2027")]
    public void InvitationsWaiting_WhenGivenTheGamesTheBotPlays_AsksForThoseAlone(string games, string expected)
    {
        // Arrange - the user, 2026-12-12: "there isn't any way to tell the system which games a bot plays"

        // Act
        string route = GameRoutes.InvitationsWaiting(5, games.Split(',', StringSplitOptions.RemoveEmptyEntries));

        // Assert
        Assert.Equal(expected, route);
    }

    [Fact]
    public void Leaderboard_WhenTheGameNeedsEscaping_EscapesIt()
    {
        // Arrange - nothing beyond the game

        // Act
        string route = GameRoutes.Leaderboard("a/b c");

        // Assert
        Assert.Equal("api/leaderboards/a%2Fb%20c", route);
    }

    [Fact]
    public void BotLeaderboard_WhenTheGameNeedsEscaping_EscapesItBeforeItsLastSegment()
    {
        // Arrange - nothing beyond the game

        // Act
        string route = GameRoutes.BotLeaderboard("a/b c");

        // Assert
        Assert.Equal("api/leaderboards/a%2Fb%20c/bots", route);
    }

    [Fact]
    public void Seat_WhenGivenASeat_RoutesUnderItsGame()
    {
        // Arrange - nothing beyond the arguments

        // Act
        string route = GameRoutes.Seat("g", 3);

        // Assert
        Assert.Equal("api/games/g/seats/3", route);
    }

    [Fact]
    public void Actions_WhenGivenAGame_RoutesUnderIt()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.Actions("g");

        // Assert
        Assert.Equal("api/games/g/actions", route);
    }

    [Fact]
    public void History_WhenGivenAGame_RoutesUnderIt()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.History("g");

        // Assert
        Assert.Equal("api/games/g/history", route);
    }

    [Fact]
    public void Advance_WhenGivenAGame_RoutesUnderIt()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.Advance("g");

        // Assert
        Assert.Equal("api/games/g/advance", route);
    }

    [Fact]
    public void Fill_WhenGivenAGame_RoutesUnderIt()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.Fill("g");

        // Assert
        Assert.Equal("api/games/g/fill", route);
    }

    [Fact]
    public void TakeBack_WhenGivenAGameAndSeat_RoutesUnderTheSeat()
    {
        // Arrange - nothing beyond the id and seat

        // Act
        string route = GameRoutes.TakeBack("g", 2);

        // Assert
        Assert.Equal("api/games/g/seats/2/take-back", route);
    }

    [Fact]
    public void TakeOver_WhenGivenAGameAndSeat_RoutesUnderTheSeat()
    {
        // Arrange - nothing beyond the id and seat

        // Act
        string route = GameRoutes.TakeOver("g", 2);

        // Assert
        Assert.Equal("api/games/g/seats/2/take-over", route);
    }

    [Fact]
    public void Replace_WhenGivenAGame_RoutesUnderIt()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.Replace("g");

        // Assert
        Assert.Equal("api/games/g/replace", route);
    }

    [Fact]
    public void Chat_WhenGivenAGame_RoutesUnderIt()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.Chat("g");

        // Assert
        Assert.Equal("api/games/g/chat", route);
    }

    [Fact]
    public void BugReports_WhenGivenAGame_RoutesUnderIt()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.BugReports("g");

        // Assert
        Assert.Equal("api/games/g/bug-reports", route);
    }

    [Fact]
    public void BugReport_WhenGivenAnId_RoutesToItAloneApartFromTheGames()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.BugReport("r1");

        // Assert
        Assert.Equal("api/bug-reports/r1", route);
    }

    [Fact]
    public void AllBugReports_Always_RoutesBesideEachReport()
    {
        // Arrange - nothing

        // Act
        string route = GameRoutes.AllBugReports;

        // Assert
        Assert.Equal("api/bug-reports", route);
    }

    [Fact]
    public void HistoryPage_WhenGivenAPageAndItsSize_AsksForThatPageOfHistories()
    {
        // Arrange - nothing beyond the arguments

        // Act
        string route = GameRoutes.HistoryPage(3, 50);

        // Assert
        Assert.Equal("api/history?page=3&pageSize=50", route);
    }

    [Fact]
    public void Chat_WhenGivenAMessageToReadAfter_AsksForWhatCameLater()
    {
        // Arrange - nothing beyond the arguments

        // Act
        string route = GameRoutes.Chat("g", 12);

        // Assert
        Assert.Equal("api/games/g/chat?after=12", route);
    }

    [Fact]
    public void SignIn_WhenGivenAServiceAndThePagesOrigin_EscapesBoth()
    {
        // Arrange - nothing beyond the arguments

        // Act
        string route = GameRoutes.SignIn("Git Hub", "https://html.itch.zone");

        // Assert
        Assert.Equal("signin/Git%20Hub?origin=https%3A%2F%2Fhtml.itch.zone", route);
    }

    [Fact]
    public void SignIn_WhenGivenACodeToLinkWith_AddsIt()
    {
        // Arrange - nothing beyond the arguments

        // Act
        string route = GameRoutes.SignIn("GitHub", "https://a.b", "c 0");

        // Assert
        Assert.Equal("signin/GitHub?origin=https%3A%2F%2Fa.b&link=c%200", route);
    }

    [Fact]
    public void Login_WhenGivenAService_RoutesUnderThePlayersLogins()
    {
        // Arrange - nothing beyond the service

        // Act
        string route = GameRoutes.Login("Git Hub");

        // Assert
        Assert.Equal("api/players/me/logins/Git%20Hub", route);
    }

    [Fact]
    public void MyBotToken_WhenGivenABotsId_RoutesUnderThePlayersBot()
    {
        // Arrange - nothing beyond the id

        // Act
        (string bot, string token) = (GameRoutes.MyBot("b 1"), GameRoutes.MyBotToken("b 1"));

        // Assert
        Assert.Equal(("api/players/me/bots/b%201", "api/players/me/bots/b%201/token"), (bot, token));
    }

    [Fact]
    public void Profile_WhenGivenAPlayersId_RoutesUnderThePlayers()
    {
        // Arrange - nothing beyond the id

        // Act
        string route = GameRoutes.Profile("p/1");

        // Assert
        Assert.Equal("api/players/p%2F1", route);
    }
}
