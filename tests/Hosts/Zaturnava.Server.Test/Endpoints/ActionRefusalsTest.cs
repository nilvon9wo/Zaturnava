using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Server.Endpoints;

namespace Net.NowhereAtAll.Zaturnava.Server.Test.Endpoints;

/// <summary>Why an action sent was refused, as a client is told (issue 769).</summary>
public sealed class ActionRefusalsTest
{
    private static readonly GameId Game = new("g");

    [Theory]
    [InlineData(null, ActionRefusalReasons.Paused)]
    [InlineData(4, ActionRefusalReasons.Paused)]
    [InlineData(3, ActionRefusalReasons.Stale)]
    public void ReasonOf_WhenTheGameIsPausedForAFaceOff_SaysSoUnlessChosenInAnotherVersion(
        int? chosenIn,
        string expected
    )
    {
        // Arrange
        PausedForFaceOffException paused = new(Game, new FaceOffPause(new SeatId(1), TimeSpan.FromSeconds(5)));

        // Act
        string? reason = ActionRefusals.ReasonOf(paused, chosenIn, 4);

        // Assert
        Assert.Equal(expected, reason);
    }

    [Fact]
    public void ReasonOf_WhenNotTheSeatsTurnInAnotherVersion_SaysItIsStale()
    {
        // Arrange - the turn moved on since the client chose
        NotYourTurnException moved = new(Game, new SeatId(0));

        // Act
        string? reason = ActionRefusals.ReasonOf(moved, 2, 4);

        // Assert
        Assert.Equal(ActionRefusalReasons.Stale, reason);
    }

    [Fact]
    public void IsOfAction_WhenTheGameIsNotFound_IsNot()
    {
        // Arrange - the request is refused, not the action
        GameNotFoundException missing = new(Game);

        // Act
        bool isOfAction = ActionRefusals.IsOfAction(missing);

        // Assert
        Assert.False(isOfAction);
    }
}
