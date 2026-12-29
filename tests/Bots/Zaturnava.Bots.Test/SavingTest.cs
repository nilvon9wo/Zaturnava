using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// What an enemy whose pieces the team threatens leaves it, moving one to safety or rolling to move more
/// (<see cref="Appraisal.Saving"/>; the user, 2026-12-29: "if there is a two-way fork, a lucky roll might be enough to
/// save both pieces").
/// </summary>
public sealed class SavingTest
{
    private static readonly PieceKindId Queen = new("queen");
    private static readonly PieceKindId Cannon = new("cannon");
    private static readonly PieceKindId Boat = new("boat");

    [Fact]
    public void Saving_WhenTheEnemyCannotRoll_SavesTheDearestAndLeavesTheNext()
    {
        // Arrange - a fork of a Queen worth 20 and a Cannon worth 10, both able to flee
        ImmutableList<Appraisal.Threat> threats = [new(20, true, Queen), new(10, true, Cannon)];

        // Act
        (double left, int saved) = Appraisal.Saving(threats, TurnRoll.None);

        // Assert
        Assert.Equal((10d, 20), (left, saved));
    }

    [Fact]
    public void Saving_WhenEveryRollMovesBothForkedPieces_LeavesNothing()
    {
        // Arrange - each face of two dice lets a Queen or a Cannon move: a roll always saves both
        ImmutableList<Appraisal.Threat> threats = [new(20, true, Queen), new(10, true, Cannon)];
        TurnRoll roll = new(2, [[Queen, Cannon], [Queen, Cannon]]);

        // Act
        (double left, _) = Appraisal.Saving(threats, roll);

        // Assert
        Assert.Equal(0, left);
    }

    [Fact]
    public void Saving_WhenNoRollMovesTheForkedPieces_MovesOneRatherThanRoll()
    {
        // Arrange - the dice name only a Boat: a roll saves nothing, so the enemy moves the Queen, for certain
        ImmutableList<Appraisal.Threat> threats = [new(20, true, Queen), new(10, true, Cannon)];
        TurnRoll roll = new(2, [[Boat], [Boat]]);

        // Act
        (double left, _) = Appraisal.Saving(threats, roll);

        // Assert
        Assert.Equal(10, left);
    }

    [Fact]
    public void Saving_WhenARollMayMoveBothOrOne_LeavesWhatItLeavesOnAverage()
    {
        // Arrange - one face of two names the Queen, the other the Cannon: a roll moves both half the time (one die
        // each), the Queen alone a quarter (both on its face), the Cannon alone a quarter, leaving the Queen
        ImmutableList<Appraisal.Threat> threats = [new(20, true, Queen), new(10, true, Cannon)];
        TurnRoll roll = new(2, [[Queen], [Cannon]]);

        // Act
        (double left, _) = Appraisal.Saving(threats, roll);

        // Assert - rolling leaves (0 + 0 + 10 + 20) / 4 = 7.5, less than moving the Queen's 10
        Assert.Equal(7.5, left);
    }

    [Fact]
    public void Saving_WhenTheDearestCannotFlee_SavesTheNextAndLeavesIt()
    {
        // Arrange - the Queen has nowhere safe to go
        ImmutableList<Appraisal.Threat> threats = [new(20, false, Queen), new(10, true, Cannon)];

        // Act
        (double left, int saved) = Appraisal.Saving(threats, TurnRoll.None);

        // Assert
        Assert.Equal((20d, 10), (left, saved));
    }

    [Fact]
    public void Saving_WhenNothingCanFlee_SavesNothing()
    {
        // Arrange
        ImmutableList<Appraisal.Threat> threats = [new(20, false, Queen)];

        // Act
        (double left, int saved) = Appraisal.Saving(threats, TurnRoll.None);

        // Assert
        Assert.Equal((20d, 0), (left, saved));
    }
}
