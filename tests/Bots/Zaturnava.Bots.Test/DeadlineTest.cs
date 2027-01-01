using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Each search, out of time before it begins (playtest 2026-11-15, D3), still plays: what it had found so far, which,
/// with nothing looked at past the first step, is the move that looks best at once - moving to 2, worth 5 at once,
/// though the enemy's best reply to it leaves the bot 1, against 4 after moving to 1.
/// </summary>
public sealed class DeadlineTest
{
    private static readonly SageWeights Score = new(1, 0, 0, 0, 0, 0, 0);

    private static readonly TreeRules Rules = new(
        ImmutableDictionary<int, TreeNode>.Empty
            .Add(0, new TreeNode(TreeRules.Seat, 0, [1, 2]))
            .Add(1, new TreeNode(TreeRules.Enemy, 0, [3, 4]))
            .Add(2, new TreeNode(TreeRules.Enemy, 5, [5, 6]))
            .Add(3, new TreeNode(TreeRules.Seat, 0, [7, 8]))
            .Add(4, new TreeNode(TreeRules.Seat, 0, [9, 10]))
            .Add(5, new TreeNode(TreeRules.Seat, 0, [11, 12]))
            .Add(6, new TreeNode(TreeRules.Seat, 0, [13, 14]))
            .Add(7, TreeNode.Over(4))
            .Add(8, TreeNode.Over(2))
            .Add(9, TreeNode.Over(3))
            .Add(10, TreeNode.Over(9))
            .Add(11, TreeNode.Over(1))
            .Add(12, TreeNode.Over(0))
            .Add(13, TreeNode.Over(6))
            .Add(14, TreeNode.Over(7))
    );

    [Fact]
    public void IsPast_WhenItsTimeHasOrHasNotRunOut_SaysSo()
    {
        // Arrange
        Deadline now = new(TimeSpan.Zero);
        Deadline later = new(Deadline.Limit);

        // Act
        (bool IsNowPast, bool IsLaterPast) past = (now.IsPast, later.IsPast);

        // Assert
        Assert.Equal((true, false), past);
    }

    [Fact]
    public void IsPast_WhenTheWholeDecisionsTimeHasRunOut_IsPastThoughItsOwnHasNot()
    {
        // Arrange - a search given all the tests' time, within a decision whose time is up (report 86c113e6)
        Deadline within = new(Deadline.Limit, new Deadline(TimeSpan.Zero));

        // Act
        bool isPast = within.IsPast;

        // Assert
        Assert.True(isPast);
    }

    [Fact]
    public async Task IsPast_WhenTheBotIsAskedToStop_IsPastThoughItsTimeHasNot()
    {
        // Arrange - a whole decision with all the tests' time, the host asking the bot to stop, as it does one past
        // the game's time, which else thought on beside the next bot
        using CancellationTokenSource stopping = new();
        Deadline whole = Deadline.ForDecision(stopping.Token);
        await stopping.CancelAsync();

        // Act
        bool isPast = whole.IsPast;

        // Assert
        Assert.True(isPast);
    }

    [Theory]
    [InlineData("tactics")]
    [InlineData("foresight")]
    [InlineData("monte-carlo")]
    public void Choose_WhenTheWholeDecisionsTimeIsUp_PlaysTheFirstItWeighsAtOnceThoughItsOwnTimeIsNot(string search)
    {
        // Arrange - each search given all the tests' time, but the decision it is part of none left (report
        // 86c113e6: Oberon weighed its trades 8 seconds, then searched its own whole time besides)
        Deadline whole = new(TimeSpan.Zero);
        Appraiser valuing = new(Score);
        Func<DecisionRequest, Random, GameAction> choose = search switch
        {
            "tactics" => new Tactics(valuing, TacticianBot.Budget, TacticianBot.Width, Deadline.Limit)
            {
                Within = whole,
            }.Choose,
            "foresight" => new Foresight(valuing, 3, 3, Deadline.Limit) { Within = whole }.Choose,
            _ => new MonteCarlo(valuing, 1_000_000, 4, 1, Deadline.Limit) { Within = whole }.Choose,
        };

        // Act
        GameAction action = choose(Rules.Request(), new Random(7));

        // Assert - Monte Carlo, after its one pass, either move; the others the first, no other weighed past the time
        // (the user, 2027-01-01: "a deadline should be a deadline")
        ImmutableList<GameAction> expected = search == "monte-carlo"
            ? [TreeRules.Move(0, 1), TreeRules.Move(0, 2)]
            : [TreeRules.Move(0, 1)];
        Assert.Contains(action, expected);
    }

    [Fact]
    public void Limit_WhenTheTestsRun_IsTheirCeilingAndStrict()
    {
        // Arrange - the tests' fixture (Untimed), so that every search ends by its budget alone, and none runs on

        // Act
        (TimeSpan Limit, bool IsStrict) set = (Deadline.Limit, Deadline.IsStrict);

        // Assert
        Assert.Equal((Deadline.Ceiling, true), set);
    }

    [Fact]
    public async Task IsPast_WhenAStrictLimitOfASecondOrMoreRunsOut_Fails()
    {
        // Arrange - a search given a second, in the tests
        Deadline deadline = new(TimeSpan.FromSeconds(1));
        await Task.Delay(TimeSpan.FromSeconds(1.2), TestContext.Current.CancellationToken);

        // Act
        TimeoutException? failed = Record.Exception(() => deadline.IsPast) as TimeoutException;

        // Assert
        Assert.NotNull(failed);
    }

    [Theory]
    [InlineData(null, 5)]
    [InlineData(60, 8)]
    [InlineData(15, 2)]
    public void Given_WhenTheGameGivesABotItsTime_ScalesTheSearchesShareOfIt(int? seconds, double expected)
    {
        // Arrange - a search allowed 5 seconds of the usual 30; the game giving its bots so long a decision, or not
        using IDisposable? scope = seconds is { } given ? DecisionTime.Within(TimeSpan.FromSeconds(given)) : null;

        // Act
        TimeSpan limit = Deadline.Given(TimeSpan.FromSeconds(5));

        // Assert - four fifths of the time given are the searches', and so a sixth of that this one's
        Assert.Equal(expected, limit.TotalSeconds, 6);
    }

    [Theory]
    [InlineData(0.5, false)]
    [InlineData(1, true)]
    public void Sooner_WhenAShareOfTheTimeIsKeptBack_EndsThatMuchEarlierWithinTheWhole(double share, bool isPast)
    {
        // Arrange - a minute in all (the user, 2027-01-01: time needed after a deadline is taken out of it)
        Deadline whole = new(TimeSpan.FromMinutes(1));

        // Act
        Deadline sooner = whole.Sooner(share);

        // Assert - half kept back, still half a minute left; all, none left, though the whole is not past
        Assert.Equal((isPast, false), (sooner.IsPast, whole.IsPast));
    }

    [Theory]
    [InlineData(0, 1)]
    public void Choose_WhenTacticsHasLittleOrNoTime_PlaysTheBestItWeighedWithinIt(int milliseconds, int expected)
    {
        // Arrange - the user, 2027-01-01: "a deadline should be a deadline": with no time, the first action only
        Tactics tactics = new(
            new Appraiser(Score),
            TacticianBot.Budget,
            TacticianBot.Width,
            TimeSpan.FromMilliseconds(milliseconds)
        );

        // Act
        GameAction action = tactics.Choose(Rules.Request(), new Random(7));

        // Assert
        Assert.Equal(TreeRules.Move(0, expected), action);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(500, 2)]
    public void Choose_WhenForesightHasLittleOrNoTime_PlaysTheBestItWeighedWithinIt(int milliseconds, int expected)
    {
        // Arrange - as Tactics
        Foresight foresight = new(new Appraiser(Score), 3, 3, TimeSpan.FromMilliseconds(milliseconds));

        // Act
        GameAction action = foresight.Choose(Rules.Request(), new Random(7));

        // Assert
        Assert.Equal(TreeRules.Move(0, expected), action);
    }

    [Fact]
    public void Choose_WhenMonteCarloHasNoTime_StopsAfterItsFirstPass()
    {
        // Arrange - a million passes asked, which would take far longer than the test may
        MonteCarlo search = new(new Appraiser(Score), 1_000_000, 4, 1, TimeSpan.Zero);

        // Act
        GameAction action = search.Choose(Rules.Request(), new Random(7));

        // Assert
        Assert.Contains(action, (IEnumerable<GameAction>)[TreeRules.Move(0, 1), TreeRules.Move(0, 2)]);
    }
}
