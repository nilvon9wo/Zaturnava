using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class MetisBotTest
{
    private const int Seed = 7;

    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public void Profile_IsMetisPlayingForPositionWithoutAi()
    {
        // Act
        BotProfile profile = new MetisBot(new Random(Seed)).Profile;

        // Assert
        Assert.Equal(
            (MetisBot.BotId, "Metis", false, BotGrade.Medium),
            (profile.Id, profile.Name, profile.UsesAi, profile.Grade)
        );
    }

    [Fact]
    public void Positional_WeighsNoSidesPointsButAllElseAsGiven()
    {
        // Arrange
        SageWeights weights = SageWeights.Default;

        // Act
        SageWeights positional = MetisBot.Positional(weights);

        // Assert
        Assert.Equal(
            (Sided.Alike(0), weights.Material, weights.Thrones, weights.Exposure),
            (positional.Score, positional.Material, positional.Thrones, positional.Exposure)
        );
    }

    [Fact]
    public async Task Decide_WhenEveryMoveWouldLeaveAPieceToBeTaken_StandsStill()
    {
        // Arrange - as Sage: stepping to 4 would leave its Horse beside an enemy Pawn
        PassAction pass = new(LineRules.Seat);
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(2, 4), pass],
            (2, LineRules.Horse, LineRules.Seat),
            (5, LineRules.Pawn, LineRules.Enemy)
        );

        // Act
        GameAction action = await new MetisBot(new Random(Seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(pass, action);
    }

    [Fact]
    public async Task Seize_WhenNothingIsOffered_SeizesNothing()
    {
        // Arrange
        DecisionRequest request =
            LineRules.Request([new PassAction(LineRules.Seat)], (2, LineRules.Horse, LineRules.Seat));

        // Act
        GameAction? action = await new MetisBot(new Random(Seed)).Seize(request, this._cancellation);

        // Assert
        Assert.Null(action);
    }

    [Fact]
    public async Task Decide_WhenCancelled_IsCancelled()
    {
        // Arrange
        DecisionRequest request =
            LineRules.Request([new PassAction(LineRules.Seat)], (2, LineRules.Horse, LineRules.Seat));
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();

        // Act
        Task<GameAction> decided = new MetisBot(new Random(Seed)).Decide(request, cancelled.Token);

        // Assert
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => decided);
    }
}
