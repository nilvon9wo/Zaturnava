using Net.NowhereAtAll.Zaturnava.Application.Players;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Players;

public sealed class BotConductTest
{
    private static readonly DateTimeOffset At = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, 1, 0)]
    [InlineData(false, 0, 1)]
    [InlineData(null, 0, 0)]
    public void Struck_Once_CountsTheStrikeByHowTheBotWasInvited(bool? isByChance, int byChance, int byName)
    {
        // Arrange
        BotConduct conduct = BotConduct.Clean;

        // Act
        BotConduct struck = conduct.Struck(Misconduct.Illegal, isByChance, At, "g1");

        // Assert
        Assert.Equal(
            (1, byChance, byName, false, true, new ConductEvent(At, "Illegal", "g1")),
            (
                struck.Strikes,
                struck.ByChance,
                struck.ByName,
                struck.IsBenched,
                struck.IsPickedAtRandom,
                struck.Events[0]
            )
        );
    }

    [Fact]
    public void Struck_AtTheStrikesToBench_BenchesTheBot()
    {
        // Arrange
        BotConduct conduct = Struck(BotConduct.Clean, BotConduct.StrikesToBench - 1, false);

        // Act
        BotConduct benched = conduct.Struck(Misconduct.Silent, false, At, "g9");

        // Assert
        Assert.Equal(
            (true, 1, 0, false, false, ConductEvent.Benched),
            (benched.IsBenched, benched.Benchings, benched.Strikes, benched.IsBarred, benched.IsPickedAtRandom,
                benched.Events[0].Kind)
        );
    }

    [Fact]
    public void Struck_WhenBenchedAlready_CountsTheStrikeAndStartsItsReliableGamesAgain()
    {
        // Arrange
        BotConduct conduct = Struck(BotConduct.Clean, BotConduct.StrikesToBench, false).Finished(At, "g1");

        // Act
        BotConduct struck = conduct.Struck(Misconduct.Unanswered, false, At, "g2");

        // Assert
        Assert.Equal((true, 1, 1, 0), (struck.IsBenched, struck.Benchings, struck.Strikes, struck.Reliable));
    }

    [Theory]
    [InlineData(false, BotConduct.BenchingsToBar - 1, false)]
    [InlineData(false, BotConduct.BenchingsToBar, true)]
    [InlineData(true, BotConduct.BenchingsToBarAtRandom - 1, false)]
    [InlineData(true, BotConduct.BenchingsToBarAtRandom, true)]
    public void Struck_BenchedOftenEnough_BarsTheBotForGood(bool isByChance, int benchings, bool isBarred)
    {
        // Arrange - each benching served, and the bot let back in, before the next
        BotConduct conduct = BotConduct.Clean;
        for (int benching = 0; benching < benchings; benching++)
        {
            conduct = Finish(Struck(conduct, BotConduct.StrikesToBench, isByChance), BotConduct.ReliableToReturn);
        }

        // Act
        bool barred = conduct.IsBarred;

        // Assert
        Assert.Equal((isBarred, benchings, !isBarred), (barred, conduct.Benchings, conduct.IsPickedAtRandom));
    }

    [Fact]
    public void Struck_WhenBarredAlready_IsNotBarredAgain()
    {
        // Arrange
        BotConduct conduct = BotConduct.Clean;
        for (int benching = 0; benching < BotConduct.BenchingsToBar; benching++)
        {
            conduct = Finish(Struck(conduct, BotConduct.StrikesToBench, false), BotConduct.ReliableToReturn);
        }

        // Act
        BotConduct struck = Struck(conduct, BotConduct.StrikesToBench, false);

        // Assert
        Assert.Equal(
            (true, 1, ConductEvent.Benched),
            (struck.IsBarred, struck.Events.Count(happened => happened.Kind == ConductEvent.Barred),
                struck.Events[0].Kind)
        );
    }

    [Theory]
    [InlineData(BotConduct.ReliableToReturn - 1, true, BotConduct.ReliableToReturn - 1)]
    [InlineData(BotConduct.ReliableToReturn, false, 0)]
    public void Finished_WhenBenched_LetsTheBotBackOnceItHasFinishedEnough(int games, bool isBenched, int reliable)
    {
        // Arrange
        BotConduct conduct = Struck(BotConduct.Clean, BotConduct.StrikesToBench, false);

        // Act
        BotConduct finished = Finish(conduct, games);

        // Assert
        Assert.Equal((isBenched, reliable), (finished.IsBenched, finished.Reliable));
    }

    [Fact]
    public void Finished_WhenNotBenched_LeavesTheBotAsItWas()
    {
        // Arrange
        BotConduct conduct = BotConduct.Clean.Struck(Misconduct.TooEager, null, At, null);

        // Act
        BotConduct finished = conduct.Finished(At, "g1");

        // Assert
        Assert.Same(conduct, finished);
    }

    [Fact]
    public void Struck_ManyTimes_KeepsOnlyTheLatestEvents()
    {
        // Arrange - barred, so never let back in, and struck on and on
        BotConduct conduct = BotConduct.Clean;

        // Act
        BotConduct struck = Struck(conduct, BotConduct.MostKept * 2, true);

        // Assert
        Assert.Equal(BotConduct.MostKept, struck.Events.Count);
    }

    private static BotConduct Struck(BotConduct conduct, int strikes, bool? isByChance)
    {
        for (int strike = 0; strike < strikes; strike++)
        {
            conduct = conduct.Struck(Misconduct.Illegal, isByChance, At, $"g{strike}");
        }

        return conduct;
    }

    private static BotConduct Finish(BotConduct conduct, int games)
    {
        for (int game = 0; game < games; game++)
        {
            conduct = conduct.Finished(At, $"f{game}");
        }

        return conduct;
    }
}
