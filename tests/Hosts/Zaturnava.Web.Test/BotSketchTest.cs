namespace Net.NowhereAtAll.Zaturnava.Web.Test;

public sealed class BotSketchTest
{
    [Fact]
    public void Of_WhenTheDescriptionSaysHowItPlaysAsAnAllyAndAnEnemy_SetsEachApartAndDropsThePlainAlgorithm()
    {
        // Arrange - Argus's, as the catalog has it (the user's report of 2026-12-03: hard to read, dense)
        const string description =
            "Watchful. Keeps its pieces guarded. As an ally: careful and generous. As an enemy: hard to catch with a "
            + "simple threat, but blind to a lucky double roll. A plain algorithm: no AI.";

        // Act
        BotSketch sketch = BotSketch.Of(description);

        // Assert
        Assert.Equal(
            new BotSketch(
                "Watchful. Keeps its pieces guarded.",
                "Careful and generous.",
                "Hard to catch with a simple threat, but blind to a lucky double roll.",
                string.Empty
            ),
            sketch
        );
    }

    [Fact]
    public void Of_WhenMoreFollowsHowItPlaysAsAnEnemy_KeepsItApart()
    {
        // Arrange - as Athena's ends
        const string description =
            "Learned. As an ally: plays for the team. As an enemy: among the strongest. Uses AI of its own. Offered "
            + "only for Chaturaji 2027.";

        // Act
        BotSketch sketch = BotSketch.Of(description);

        // Assert
        Assert.Equal(
            ("Among the strongest.", "Uses AI of its own. Offered only for Chaturaji 2027."),
            (sketch.Enemy, sketch.Also)
        );
    }

    [Theory]
    [InlineData("Any move.")]
    [InlineData("As an enemy: first. As an ally: second.")]
    public void Of_WhenTheDescriptionDoesNotSayBothInOrder_IsAllCharacter(string description)
    {
        // Arrange - the description alone

        // Act
        BotSketch sketch = BotSketch.Of(description);

        // Assert
        Assert.Equal(new BotSketch(description, string.Empty, string.Empty, string.Empty), sketch);
    }

    [Fact]
    public void Of_WhenNothingIsSaidAsAnAlly_LeavesItEmpty()
    {
        // Arrange - the two marks sharing the space between them
        const string description = "Odd. As an ally: As an enemy: fierce.";

        // Act
        BotSketch sketch = BotSketch.Of(description);

        // Assert
        Assert.Equal(new BotSketch("Odd.", string.Empty, "Fierce.", string.Empty), sketch);
    }

    [Fact]
    public void Of_WhenNothingFollowsHowItPlaysAsAnEnemy_LeavesNothingElse()
    {
        // Arrange
        const string description = "Odd. As an ally: kind. As an enemy: fierce.";

        // Act
        BotSketch sketch = BotSketch.Of(description);

        // Assert
        Assert.Equal(new BotSketch("Odd.", "Kind.", "Fierce.", string.Empty), sketch);
    }
}
