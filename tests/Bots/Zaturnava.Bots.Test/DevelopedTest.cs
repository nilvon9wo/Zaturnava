using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class DevelopedTest
{
    [Fact]
    public void Developed_WhenTheGameSaysItsArmiesStartInOneRow_CountsTheSecondRowOut()
    {
        // Arrange - the game's own start rows come before the ruleset's: at the start, Pawns stand a row in, home in
        // two rows, out of one
        Chaturaji2027Rules rules = new();
        GameState start = rules.CreateInitialState();
        SeatId seat = start.Seats[0].Id;
        int Counted(GameState state)
        {
            DecisionRequest request = new(rules, state, seat, rules.LegalActions(state));
            return Appraisal.Developed(
                request,
                state,
                Careful.AttacksBy(request, state, isAllied: true),
                Careful.AttacksBy(request, state, isAllied: false)
            ).Count();
        }

        // Act
        (int home, int one) = (Counted(start), Counted(start with { StartRows = 1 }));

        // Assert
        Assert.True(one > home, $"{one} out of one row, {home} of two");
    }
}
