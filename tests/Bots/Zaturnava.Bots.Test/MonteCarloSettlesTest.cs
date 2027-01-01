using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Pythia's search stops once the action it tried most is so far ahead that the passes left could not change what it
/// plays (the user, 2027-01-02: "speed up Pythia's easy moves"; she took her whole 24 seconds over nearly every move).
/// </summary>
public sealed class MonteCarloSettlesTest
{
    private const int Budget = 1000;

    private static readonly SageWeights Score = new(1, 0, 0, 0, 0, 0, 0);

    [Fact]
    public void Choose_WhenOneMoveIsFarBetter_StopsBeforeItsBudgetAndPlaysIt()
    {
        // Arrange - moving to 1 ends the game 100 up, moving to 2 level
        TreeRules rules = new(
            ImmutableDictionary<int, TreeNode>.Empty
                .Add(0, new TreeNode(TreeRules.Seat, 0, [1, 2]))
                .Add(1, TreeNode.Over(100))
                .Add(2, TreeNode.Over(0))
        );
        Counting valuing = new(new Appraiser(Score));
        MonteCarlo search = new(valuing, Budget, 4, 1);

        // Act
        GameAction action = search.Choose(rules.Request(), new Random(7));

        // Assert - its lead outgrows the passes left about halfway, where it no longer matters what they find
        Assert.Equal((TreeRules.Move(0, 1), true), (action, valuing.Calls < Budget * 6 / 10));
    }

    [Fact]
    public void Choose_WhenTheMovesAreAlike_SearchesItsWholeBudget()
    {
        // Arrange - either move ends the game level
        TreeRules rules = new(
            ImmutableDictionary<int, TreeNode>.Empty
                .Add(0, new TreeNode(TreeRules.Seat, 0, [1, 2]))
                .Add(1, TreeNode.Over(0))
                .Add(2, TreeNode.Over(0))
        );
        Counting valuing = new(new Appraiser(Score));
        MonteCarlo search = new(valuing, Budget, 4, 1);

        // Act
        _ = search.Choose(rules.Request(), new Random(7));

        // Assert - neither pulls ahead by more than the passes left, until the last
        Assert.True(valuing.Calls >= Budget - 1);
    }

    /// <summary>A judge that counts how often it is asked.</summary>
    private sealed class Counting(IPositionValuing inner) : IPositionValuing
    {
        public int Calls { get; private set; }

        public bool WeighsHires => inner.WeighsHires;

        public double ValueOf([Required] DecisionRequest request, [Required] GameState state)
        {
            this.Calls++;
            return inner.ValueOf(request, state);
        }
    }
}
