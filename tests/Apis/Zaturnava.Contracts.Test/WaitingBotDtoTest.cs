namespace Net.NowhereAtAll.Zaturnava.Contracts.Test;

/// <summary>
/// Which games an outside bot waiting plays (the user, 2026-12-12: "there isn't any way to tell the system which games
/// a bot plays").
/// </summary>
public sealed class WaitingBotDtoTest
{
    [Theory]
    [InlineData("", true)] // said none: every game
    [InlineData("gl", true)] // the game: every size of it
    [InlineData("gl-small", true)] // the ruleset itself
    [InlineData("gl-large", false)] // another size alone
    [InlineData("chaturaji-2027", false)] // another game
    public void Plays_WhenTheBotSaysWhichGamesItPlays_MatchesTheGameOrTheRuleset(string games, bool expected)
    {
        // Arrange
        WaitingBotDto bot = new("b", "Deep", "Ada")
        {
            Games = [.. games.Split(',', StringSplitOptions.RemoveEmptyEntries)],
        };
        RulesetDto ruleset = new("gl-small", "Grand Legions, small", 4) { Game = "gl" };

        // Act
        bool plays = bot.Plays(ruleset);

        // Assert
        Assert.Equal(expected, plays);
    }
}
