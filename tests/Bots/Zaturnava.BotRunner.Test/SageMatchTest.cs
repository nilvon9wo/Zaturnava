using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

public sealed class SageMatchTest
{
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);

    [Theory]
    [InlineData("won", 1)]
    [InlineData("lost", -1)]
    [InlineData("drawn", 3)]
    [InlineData("unfinished", 3)]
    public void MarginOf_WhenTheGameEnds_IsOneGameIfWonElseThePoints(string end, int expected)
    {
        // Arrange - Black and Green have 7 points, to Yellow's 4
        GameState final = new(
            Position.Empty,
            [],
            TeamGraph.FromTeams([[Black, Green], [Yellow, new SeatId(3)]]),
            null,
            1,
            new Dictionary<SeatId, int> { [Black] = 5, [Green] = 2, [Yellow] = 4 }.ToImmutableDictionary(),
            []
        );
        GameState ended = end switch
        {
            "won" => final with { Outcome = new GameOutcome([Black, Green], "over", "over") },
            "lost" => final with { Outcome = new GameOutcome([Yellow], "over", "over") },
            "drawn" => final with { Outcome = new GameOutcome([], "over", "over") },
            _ => final,
        };

        // Act
        int margin = SageMatch.MarginOf(ended, Black);

        // Assert
        Assert.Equal(expected, margin);
    }

    [Fact]
    public async Task Play_WhenGivenGames_PlaysAsManyWithEachSideFirst()
    {
        // Arrange - two steps a game, so that whoever leads after them wins
        SageMatch match = new(new Chaturaji2027Rules(), 3, 2, 2);

        // Act
        (int won, int lost) = await match.Play(
            SageWeights.Default,
            SageWeights.Default,
            TestContext.Current.CancellationToken
        );

        // Assert
        Assert.InRange(won + lost, 0, 4);
    }

    [Fact]
    public async Task Play_WhenGivenTheSameSeed_PlaysTheSameGames()
    {
        // Arrange - games run in parallel, which once drew from shared dice and numbers in whatever order they ran
        SageWeights candidate = SageWeights.Default.With(0, 9);
        SageMatch first = new(new Chaturaji2027Rules(), 5, 3, 30);
        SageMatch second = new(new Chaturaji2027Rules(), 5, 3, 30);

        // Act
        (int, int) once = await first.Play(candidate, SageWeights.Default, TestContext.Current.CancellationToken);
        (int, int) again = await second.Play(candidate, SageWeights.Default, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(once, again);
    }

    [Fact]
    public async Task Play_WhenGivenProgress_SaysHowFarItHasGotWhileItPlays()
    {
        // Arrange - games long enough for a heartbeat every millisecond to come while they play
        StringWriter progress = new();
        SageMatch match = new(
            new Chaturaji2027Rules(),
            3,
            1,
            60,
            progress,
            TimeSpan.FromMilliseconds(1)
        );

        // Act
        _ = await match.Play(
            SageWeights.Default.With(0, 9),
            SageWeights.Default,
            TestContext.Current.CancellationToken
        );

        // Assert
        Assert.Contains(" of 2 games, won ", progress.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Heartbeat_WhenAWeightIsTried_SaysWhichAndHowTheGamesGo()
    {
        // Arrange
        SageWeights candidate = SageWeights.Default.With(1, 2.5);

        // Act
        string beat = SageMatch.Heartbeat(candidate, SageWeights.Default, 7, 60, 4, 2, TimeSpan.FromMinutes(10));

        // Assert
        string was = SageWeights.Default.Values[1].ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal($"   ... {SageWeights.Default.Names[1]} {was} to 2.5: 7 of 60 games, won 4, lost 2, 10 min", beat);
    }

    [Fact]
    public void Heartbeat_WhenSeveralWeightsDiffer_SaysTheTunedPlayTheShipped()
    {
        // Arrange - the weighing of a round: every weight tuned against those shipped
        SageWeights candidate = SageWeights.Default.With(1, 2.5).With(2, 3.5);

        // Act
        string beat = SageMatch.Heartbeat(candidate, SageWeights.Default, 7, 400, 4, 2, TimeSpan.FromMinutes(10));

        // Assert
        Assert.Equal("   ... the tuned weights against the shipped: 7 of 400 games, won 4, lost 2, 10 min", beat);
    }
}
