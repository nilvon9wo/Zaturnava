using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

public sealed class BotAssemblyTest
{
    [Fact]
    public void BotsIn_WhenTheAssemblyHasBots_MakesEachThatCanBeMade()
    {
        // Arrange - this assembly, with its own bots
        string path = typeof(SeededOwnBot).Assembly.Location;

        // Act
        ImmutableList<IBotPlaying> bots = BotAssembly.BotsIn(path, new Random(1));

        // Assert
        Assert.Equal(
            [
                "athena-board", "athena-freeing", "athena-lenient", "athena-steady", "athena-striking",
                "athena-untimed", "desdemona-converging", "desdemona-luring", "metis-armed", "metis-controlling",
                PlainOwnBot.BotId,
                "pythia-escape-wary", "pythia-freeing", "pythia-striking", "pythia-throne-guard",
                "pythia-untimed",
                "sage-closing", "sage-commanding", "sage-controlling", "sage-double-points", "sage-forestalling",
                "sage-gambling",
                "sage-guarding",
                "sage-half-points", "sage-hunting", "sage-manpower", "sage-mercenaries", "sage-promoting",
                "sage-prudent",
                "sage-regent-wary",
                "sage-restless", "sage-saving-surely", "sage-seizing",
                "sage-throne-guard",
                "sage-trap-wary", "sage-trap-wise", "sage-trapping", "sage-usurping", "sage-wary",
                SeededOwnBot.BotId, "tactician-closing", "tactician-controlling",
                "tactician-cornering", "tactician-forestalling", "tactician-gambling", "tactician-guarding",
                "tactician-hunting", "tactician-planning",
                "tactician-promoting", "tactician-saving-from-conversion",
                "tactician-throne-guard", "tactician-timing", "tactician-trap-wary", "tactician-turns",
            ],
            bots.Select(bot => bot.Profile.Id).Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public void BotsIn_WhenThereIsNoFile_ThrowsArgumentException()
    {
        // Arrange
        string path = Path.Combine(Path.GetTempPath(), $"zaturnava-{Guid.NewGuid():N}.dll");

        // Act
        ArgumentException exception = Assert.Throws<ArgumentException>(() => BotAssembly.BotsIn(path, new Random(1)));

        // Assert
        Assert.StartsWith($"No bots could be loaded from '{path}'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BotsIn_WhenTheFileIsNoAssembly_ThrowsArgumentException()
    {
        // Arrange
        string path = Path.Combine(Path.GetTempPath(), $"zaturnava-{Guid.NewGuid():N}.dll");
        File.WriteAllText(path, "not an assembly");

        // Act
        ArgumentException exception = Assert.Throws<ArgumentException>(() => BotAssembly.BotsIn(path, new Random(1)));

        // Assert
        File.Delete(path);
        Assert.StartsWith($"No bots could be loaded from '{path}'", exception.Message, StringComparison.Ordinal);
    }
}
