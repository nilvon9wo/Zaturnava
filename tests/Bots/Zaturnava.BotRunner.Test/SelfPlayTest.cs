using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

public sealed class SelfPlayTest
{
    [Fact]
    public async Task Run_WhenABotFails_NamesTheGameAndTellsTheFaultWhole()
    {
        // Arrange - a bot failing as two arenas did on 2026-12-05, with only "Sequence contains no matching element"
        ImmutableList<IDeciding> players = [.. Enumerable.Repeat<IDeciding>(new Failing(), 4)];
        SelfPlay play = new(
            new Chaturaji2027Rules(),
            ["failing", "failing", "failing", "failing"],
            players,
            new RandomDice(new Random(1))
        );

        // Act
        InvalidOperationException fault = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            play.Run(1, 5, TextWriter.Null, TestContext.Current.CancellationToken)
        );

        // Assert - the game, and the frame the fault came from
        Assert.Equal(
            (true, true),
            (
                fault.Message.StartsWith("Game 0 failed:", StringComparison.Ordinal),
                fault.Message.Contains(nameof(Failing.Decide), StringComparison.Ordinal)
            )
        );
    }

    /// <summary>A bot that fails at its every decision.</summary>
    private sealed class Failing : IDeciding
    {
        public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Sequence contains no matching element");
    }
}
