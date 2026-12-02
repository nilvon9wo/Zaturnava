using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class JudgementsTest
{
    [Theory]
    [InlineData("same", 1)]
    [InlineData("other seat", 2)]
    [InlineData("other state", 2)]
    public void Of_WhenAStateIsMetAgain_JudgesItOnceForTheSameSeat(string again, int judged)
    {
        // Arrange - the same state reached anew, as a later decision or turn would reach it
        Judgements judgements = new();
        DecisionRequest request = Request();
        DecisionRequest second = again switch
        {
            "same" => Request(),
            "other seat" => Request() with { Seat = LineRules.Enemy },
            _ => Request() with { State = request.State with { Dice = [4] } },
        };
        int count = 0;
        _ = judgements.Of(request, request.State, () => ++count);

        // Act
        double worth = judgements.Of(second, second.State, () => ++count);

        // Assert
        Assert.Equal((judged, (double)judged), (count, worth));
    }

    [Fact]
    public void Of_WhenAsManyAreRememberedAsItMay_ForgetsThemAll()
    {
        // Arrange - room for two
        Judgements judgements = new(2);
        DecisionRequest request = Request();
        _ = judgements.Of(request, request.State, () => 1);
        _ = judgements.Of(request, request.State with { Dice = [1] }, () => 2);

        // Act
        _ = judgements.Of(request, request.State with { Dice = [2] }, () => 3);

        // Assert
        Assert.Equal(1, judgements.Count);
    }

    [Fact]
    public async Task Decide_WhenAskedTheSameTwice_ChoosesAlikeFromWhatItRemembers()
    {
        // Arrange - one Tactician deciding twice, as the server's one Tactician does
        TacticianBot tactician = new(new Random(1));
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(3, 4), LineRules.Move(3, 2)],
            (3, LineRules.Pawn, LineRules.Seat),
            (4, LineRules.Horse, LineRules.Enemy)
        );
        GameAction first = await tactician.Decide(request, TestContext.Current.CancellationToken);

        // Act
        GameAction second = await tactician.Decide(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal((LineRules.Move(3, 4), LineRules.Move(3, 4)), (first, second));
    }

    private static DecisionRequest Request() =>
        LineRules.Request([new PassAction(LineRules.Seat)], (2, LineRules.Horse, LineRules.Seat));
}
