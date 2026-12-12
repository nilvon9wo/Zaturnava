using Net.NowhereAtAll.Zaturnava.Application.Players;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Players;

public sealed class BotConductTest
{
    private static readonly DateTimeOffset At = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static readonly BotConductSettings Proposed = BotConductSettings.Default;

    [Fact]
    public void Default_AsProposed_HoldsTheNumbersTheUserAccepted()
    {
        // Arrange - the user, 2026-12-12: "The numbers seem fine"
        BotConductSettings proposed = BotConductSettings.Default;

        // Act
        (int, int, int, int, int, int) numbers = (
            proposed.StrikesToBench,
            proposed.ReliableToReturn,
            proposed.BenchingsToBar,
            proposed.BenchingsToBarAtRandom,
            proposed.MostKept,
            proposed.RefusalsPerStrike
        );

        // Assert
        Assert.Equal((3, 3, 3, 2, 20, 10), numbers);
    }

    [Theory]
    [InlineData(true, 1, 0)]
    [InlineData(false, 0, 1)]
    [InlineData(null, 0, 0)]
    public void Struck_Once_CountsTheStrikeByHowTheBotWasInvited(bool? isByChance, int byChance, int byName)
    {
        // Arrange
        BotConduct conduct = BotConduct.Clean;

        // Act
        BotConduct struck = conduct.Struck(Proposed, Misconduct.Illegal, isByChance, At, "g1");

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
        BotConduct conduct = Struck(BotConduct.Clean, Proposed.StrikesToBench - 1, false);

        // Act
        BotConduct benched = conduct.Struck(Proposed, Misconduct.Silent, false, At, "g9");

        // Assert
        Assert.Equal(
            (true, 1, 0, false, false, ConductEvent.Benched),
            (benched.IsBenched, benched.Benchings, benched.Strikes, benched.IsBarred, benched.IsPickedAtRandom,
                benched.Events[0].Kind)
        );
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, false)]
    public void Struck_WhenConfigured_BenchesAtTheConfiguredStrikes(int strikesToBench, bool isBenched)
    {
        // Arrange - the user, 2026-12-12: changed by configuration, not in the code
        BotConductSettings configured = Proposed with { StrikesToBench = strikesToBench };

        // Act
        BotConduct struck = BotConduct.Clean;
        for (int strike = 0; strike < Proposed.StrikesToBench; strike++)
        {
            struck = struck.Struck(configured, Misconduct.Illegal, false, At, $"g{strike}");
        }

        // Assert
        Assert.Equal(isBenched, struck.IsBenched);
    }

    [Fact]
    public void Struck_WhenBenchedAlready_CountsTheStrikeAndStartsItsReliableGamesAgain()
    {
        // Arrange
        BotConduct conduct = Struck(BotConduct.Clean, Proposed.StrikesToBench, false).Finished(Proposed, At, "g1");

        // Act
        BotConduct struck = conduct.Struck(Proposed, Misconduct.Unanswered, false, At, "g2");

        // Assert
        Assert.Equal((true, 1, 1, 0), (struck.IsBenched, struck.Benchings, struck.Strikes, struck.Reliable));
    }

    [Theory]
    [InlineData(false, 2, false)]
    [InlineData(false, 3, true)]
    [InlineData(true, 1, false)]
    [InlineData(true, 2, true)]
    public void Struck_BenchedOftenEnough_BarsTheBotForGood(bool isByChance, int benchings, bool isBarred)
    {
        // Arrange - each benching served, and the bot let back in, before the next
        BotConduct conduct = BotConduct.Clean;
        for (int benching = 0; benching < benchings; benching++)
        {
            conduct = Finish(Struck(conduct, Proposed.StrikesToBench, isByChance), Proposed.ReliableToReturn);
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
        for (int benching = 0; benching < Proposed.BenchingsToBar; benching++)
        {
            conduct = Finish(Struck(conduct, Proposed.StrikesToBench, false), Proposed.ReliableToReturn);
        }

        // Act
        BotConduct struck = Struck(conduct, Proposed.StrikesToBench, false);

        // Assert
        Assert.Equal(
            (true, 1, ConductEvent.Benched),
            (struck.IsBarred, struck.Events.Count(happened => happened.Kind == ConductEvent.Barred),
                struck.Events[0].Kind)
        );
    }

    [Theory]
    [InlineData(2, true, 2)]
    [InlineData(3, false, 0)]
    public void Finished_WhenBenched_LetsTheBotBackOnceItHasFinishedEnough(int games, bool isBenched, int reliable)
    {
        // Arrange
        BotConduct conduct = Struck(BotConduct.Clean, Proposed.StrikesToBench, false);

        // Act
        BotConduct finished = Finish(conduct, games);

        // Assert
        Assert.Equal((isBenched, reliable), (finished.IsBenched, finished.Reliable));
    }

    [Fact]
    public void Finished_WhenNotBenched_LeavesTheBotAsItWas()
    {
        // Arrange
        BotConduct conduct = BotConduct.Clean.Struck(Proposed, Misconduct.TooEager, null, At, null);

        // Act
        BotConduct finished = conduct.Finished(Proposed, At, "g1");

        // Assert
        Assert.Same(conduct, finished);
    }

    [Fact]
    public void Struck_ManyTimes_KeepsOnlyTheLatestEvents()
    {
        // Arrange - barred, so never let back in, and struck on and on
        BotConduct conduct = BotConduct.Clean;

        // Act
        BotConduct struck = Struck(conduct, Proposed.MostKept * 2, true);

        // Assert
        Assert.Equal(Proposed.MostKept, struck.Events.Count);
    }

    private static BotConduct Struck(BotConduct conduct, int strikes, bool? isByChance)
    {
        for (int strike = 0; strike < strikes; strike++)
        {
            conduct = conduct.Struck(Proposed, Misconduct.Illegal, isByChance, At, $"g{strike}");
        }

        return conduct;
    }

    private static BotConduct Finish(BotConduct conduct, int games)
    {
        for (int game = 0; game < games; game++)
        {
            conduct = conduct.Finished(Proposed, At, $"f{game}");
        }

        return conduct;
    }
}
