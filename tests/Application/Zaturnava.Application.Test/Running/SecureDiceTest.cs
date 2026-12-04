using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Running;

public sealed class SecureDiceTest
{
    [Fact]
    public void Roll_WhenAskedForDice_GivesOneValueOnEachDieFromOneToItsSides()
    {
        // Arrange
        SecureDice dice = new();

        // Act
        ImmutableList<int> values = dice.Roll(new DiceRequest(200, 4));

        // Assert
        Assert.Equal((200, 1, 4), (values.Count, values.Min(), values.Max()));
    }

    [Fact]
    public void Roll_WhenTwoSixSidedDiceAreRolledOftenOneAfterAnother_ShowsEachFaceDoublesAndStreaksAsTrueDiceWould()
    {
        // Arrange - the user, 2026-12-04: "I almost never role doubles and the enemy is frequently rolling them";
        // "a lot of the doubles seem to happen around the time, like they are clumping together"; 60,000 rolls, as
        // every seat's are rolled, one after another from the one source
        SecureDice dice = new();
        DiceRequest request = new(2, 6);

        // Act
        ImmutableList<ImmutableList<int>> rolls = [.. Enumerable.Range(0, 60_000).Select(_ => dice.Roll(request))];
        ImmutableList<bool> doubles = [.. rolls.Select(roll => roll[0] == roll[1])];
        int afterDoubles = doubles.Skip(1).Where((_, index) => doubles[index]).Count();
        int doublesAfterDoubles = doubles.Skip(1).Where((isDouble, index) => doubles[index] && isDouble).Count();
        ImmutableList<int> faces =
            [.. Enumerable.Range(1, 6).Select(face => rolls.Sum(roll => roll.Count(value => value == face)))];

        // Assert - each face a sixth of the 120,000 dice; doubles a sixth of all rolls, and a sixth of those just
        // after doubles; each within about five standard deviations
        Assert.Equal(
            (true, true, true),
            (
                faces.All(count => Math.Abs(count - 20_000) < 650),
                Math.Abs(doubles.Count(isDouble => isDouble) - 10_000) < 500,
                Math.Abs((doublesAfterDoubles * 6) - afterDoubles) < 1_200
            )
        );
    }
}
