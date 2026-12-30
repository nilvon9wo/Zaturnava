using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Bots;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

public sealed class TrainingTest
{
    private readonly StringWriter _progress = new();
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Tune_WhenANudgeWinsClearly_KeepsIt()
    {
        // Arrange - raising any weight wins 65 to 35, but raising its own leaders' loses; lowering it wins
        Training training = new(
            (candidate, current, _) => Task.FromResult(
                (candidate.Leaders.Own, current.Leaders.Own) switch
                {
                    ( > 2, _) => (3, 7),
                    ( < 2, 2) => (80, 20),
                    _ => (65, 35),
                }
            ),
            this._progress
        );

        // Act
        SageWeights tuned = await training.Tune(SageWeights.Default, 1, this._cancellation);

        // Assert
        Assert.Equal(
            ImmutableList.Create(
                1.3, 1.3, 1.3, 1.3, 1.3, 1.3, 1.4, 2.6, 2.6, 0.65, 0.65, 0.65, 3.9, 3.9, 3.9, 1.3, 0.39, 0.3, 0.3, 0.3
            ),
            [.. tuned.Values.Select(value => Math.Round(value, 6))]
        );
        Assert.Contains(
            "round 1, leaders.own 2 to 1.4: won 80, lost 20, kept",
            this._progress.ToString(),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task Tune_WhenNoNudgeWinsClearly_LeavesTheWeightsAndSaysSo()
    {
        // Arrange - every nudge wins 35 to 25, as chance alone often would; mobility's three, of nothing, can only be
        // raised
        Training training = new((_, _, _) => Task.FromResult((35, 25)), this._progress);

        // Act
        SageWeights tuned = await training.Tune(SageWeights.Default, 2, this._cancellation);

        // Assert
        Assert.Equal(SageWeights.Default, tuned);
        Assert.Equal(
            (2 * ((17 * 2) + 3), "round 1, score.own 1 to 1.3: won 35, lost 25"),
            (this.Lines().Length, this.Lines()[0])
        );
    }

    [Fact]
    public async Task Tune_WhenAWeightIsNothing_TriesItAtSomething()
    {
        // Arrange - a weight of nothing can only be raised from nothing
        SageWeights start = SageWeights.Default with { Chances = 0 };
        Training training = new(
            (candidate, _, _) => Task.FromResult(candidate.Chances > 0 ? (9, 1) : (1, 9)),
            this._progress
        );

        // Act
        SageWeights tuned = await training.Tune(start, 1, this._cancellation);

        // Assert
        Assert.Equal(0.3, tuned.Chances);
    }

    [Fact]
    public async Task Tune_EachWeight_PlaysItsUpAndDownNudgesAtOnce()
    {
        // Arrange - the up nudge's match ends only once the down nudge's has begun: played one after the other, the
        // up nudge would wait for good, so a minute's wait (never reached when they are played at once) fails it
        SageWeights start = SageWeights.Default;
        TaskCompletionSource downBegun = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Training training = new(
            async (candidate, current, cancellation) =>
            {
                if (candidate.Values[0] < current.Values[0])
                {
                    _ = downBegun.TrySetResult();
                }
                else
                {
                    await downBegun.Task.WaitAsync(TimeSpan.FromMinutes(1), cancellation);
                }

                return (1, 9);
            },
            this._progress
        );

        // Act
        SageWeights tuned = await training.Tune(start, 1, this._cancellation);

        // Assert
        Assert.Equal(start.Values[0], tuned.Values[0]);
    }

    [Fact]
    public async Task Tune_WhenPausing_StopsBeforeTheNextWeightAndSaysWhichStepGoesOn()
    {
        // Arrange - from the second round's third step (the 20 weights' 23rd), pausing after two steps; every nudge up
        // wins
        int begun = 0;
        Training training = new(
            (candidate, current, _) => Task.FromResult(
                candidate.Values.Zip(current.Values).Any(pair => pair.First > pair.Second) ? (90, 10) : (10, 90)
            ),
            this._progress
        );

        // Act
        SageWeights tuned = await training.Tune(
            SageWeights.Default,
            2,
            23,
            () => begun++ >= 2,
            this._cancellation
        );

        // Assert - only the third and fourth weights raised, and the 25th step next
        Assert.Equal(
            SageWeights.Default.Values.Select((value, index) => index is 2 or 3 ? value * 1.3 : value),
            tuned.Values
        );
        Assert.Equal($"{Training.NextStep}25", this.Lines()[^1]);
    }

    private string[] Lines() =>
        this._progress.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
}
