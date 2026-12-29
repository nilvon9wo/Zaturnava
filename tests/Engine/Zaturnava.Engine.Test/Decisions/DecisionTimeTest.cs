using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Engine.Test.Decisions;

public sealed class DecisionTimeTest
{
    [Fact]
    public void Within_WhenScopesNest_GivesTheInnermostLimitAndRestoresEachOnLeaving()
    {
        // Arrange
        TimeSpan? outside = DecisionTime.Limit;
        TimeSpan? inner;
        TimeSpan? between;

        // Act
        using (DecisionTime.Within(TimeSpan.FromSeconds(30)))
        {
            using (DecisionTime.Within(TimeSpan.FromSeconds(5)))
            {
                inner = DecisionTime.Limit;
            }

            between = DecisionTime.Limit;
        }

        // Assert
        Assert.Equal(
            ((TimeSpan?)null, (TimeSpan?)TimeSpan.FromSeconds(5), (TimeSpan?)TimeSpan.FromSeconds(30), (TimeSpan?)null),
            (outside, inner, between, DecisionTime.Limit)
        );
    }
}
