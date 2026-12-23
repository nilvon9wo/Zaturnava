using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Running;

public sealed class ReplayedGamesTest
{
    private static readonly TinyRules Rules = new(5);

    [Fact]
    public void Find_WhenTheGameWasKeptAtItsVersion_GivesTheReplayWithTheRecordRead()
    {
        // Arrange - kept, then summarized as over: the replay stays good, the record is the one read
        ReplayedGames replayed = new();
        GameRecord record = Record("g1", 3);
        replayed.Keep(GameSnapshot.Of(record, Rules), Rules);
        GameRecord read = record with { IsOver = true };

        // Act
        GameSnapshot? found = replayed.Find(read, Rules);

        // Assert
        Assert.Same(read, found?.Record);
    }

    [Fact]
    public void Find_WhenTheGameWasKeptAtAnotherVersionOrByOtherRules_GivesNothing()
    {
        // Arrange
        ReplayedGames replayed = new();
        GameRecord record = Record("g1", 3);
        replayed.Keep(GameSnapshot.Of(record, Rules), Rules);

        // Act
        (GameSnapshot? Saved, GameSnapshot? Rules, GameSnapshot? Other) found = (
            replayed.Find(record.Next(), Rules),
            replayed.Find(record, new TinyRules(5)),
            replayed.Find(Record("g2", 3), Rules)
        );

        // Assert
        Assert.Equal((null, null, null), found);
    }

    [Fact]
    public void Keep_WhenAsManyGamesAsItKeepsAreKept_LetsGoOfThemAllForTheNext()
    {
        // Arrange
        ReplayedGames replayed = new();
        for (int game = 0; game < ReplayedGames.Most; game++)
        {
            replayed.Keep(GameSnapshot.Of(Record($"g{game}", 1), Rules), Rules);
        }

        int full = replayed.Count;

        // Act
        replayed.Keep(GameSnapshot.Of(Record("last", 1), Rules), Rules);
        replayed.Keep(GameSnapshot.Of(Record("last", 2), Rules), Rules);

        // Assert
        Assert.Equal((ReplayedGames.Most, 1), (full, replayed.Count));
    }

    private static GameRecord Record(string id, int version) =>
        new(new GameId(id), TinyRules.RulesetId, [new HumanSeat("HASH"), new OpenSeat()], [], version);
}
