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

    [Fact]
    public void Keep_WhenAGameWentUnreadForLongerThanItKeepsOne_LetsGoOfIt()
    {
        // Arrange - the user, 2027-01-01: an unwatched game should leave memory. Two kept; one read again 9 minutes
        // on; another kept 11 minutes from the start
        DateTimeOffset[] clock = [DateTimeOffset.UnixEpoch];
        ReplayedGames replayed = new(() => clock[0]);
        GameRecord left = Record("left", 1);
        GameRecord watched = Record("watched", 1);
        replayed.Keep(GameSnapshot.Of(left, Rules), Rules);
        replayed.Keep(GameSnapshot.Of(watched, Rules), Rules);
        clock[0] += TimeSpan.FromMinutes(9);
        _ = replayed.Find(watched, Rules);
        clock[0] += TimeSpan.FromMinutes(2);

        // Act
        replayed.Keep(GameSnapshot.Of(Record("new", 1), Rules), Rules);

        // Assert - the game left unread is gone, the one read kept
        bool isLeftKept = replayed.Find(left, Rules) is not null;
        bool isWatchedKept = replayed.Find(watched, Rules) is not null;
        Assert.Equal((false, true, 2), (isLeftKept, isWatchedKept, replayed.Count));
    }

    private static GameRecord Record(string id, int version) =>
        new(new GameId(id), TinyRules.RulesetId, [new HumanSeat("HASH"), new OpenSeat()], [], version);
}
