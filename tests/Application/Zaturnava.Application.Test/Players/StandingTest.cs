using Net.NowhereAtAll.Zaturnava.Application.Players;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Players;

public sealed class StandingTest
{
    private static readonly PlayerId Ada = PlayerId.New();
    private static readonly PlayerId Bea = PlayerId.New();

    [Theory]
    [InlineData(19, 0, false)]
    [InlineData(20, 0, true)]
    [InlineData(20, 30, true)]
    [InlineData(20, 31, false)]
    public void IsConfirmed_WhenTrustedGamesAreFollowedByOthers_CountsOnlyTheLastFifty(
        int trusted,
        int others,
        bool isConfirmed
    )
    {
        // Arrange - at least 20 of the last 50 rated games against trusted players alone (Stated, 2026-12-09)
        Standing standing = new(Ada, "chess");

        // Act
        Standing after = Enumerable.Repeat(true, trusted)
            .Concat(Enumerable.Repeat(false, others))
            .Aggregate(standing, (so, isTrusted) => so.RatedAgainst(isTrusted));

        // Assert
        Assert.Equal(
            (isConfirmed, Math.Min(Standing.RecentGames, trusted + others)),
            (after.IsConfirmed, after.Recent)
        );
    }

    [Fact]
    public void Merged_WhenBothHavePlayed_WeighsEachRatingByItsGamesAndAddsTheRestUp()
    {
        // Arrange
        Standing ada = new(Ada, "chess") { Elo = 1600, Won = 3, Experience = 40, Points = 30 };
        Standing bea = new(Bea, "chess") { Elo = 1200, Lost = 1, Drawn = 0, Experience = 2, Points = 5 };

        // Act
        Standing merged = ada.Merged(bea);

        // Assert
        Assert.Equal((Ada, 1500.0, 3, 1, 0, 42, 35), (merged.Player, merged.Elo, merged.Won, merged.Lost, merged.Drawn,
            merged.Experience, merged.Points));
    }

    [Fact]
    public void Merged_WhenEachIsOnStreaks_KeepsTheLongerOfEachTheFirstIfNeitherIs()
    {
        // Arrange
        Standing ada = new(Ada, "chess")
        {
            Won = 4,
            WinningStreak = new Streak(3, 4500),
            RatedStreak = new Streak(1, 1600),
            PeopleStreak = new Streak(2, 3000),
        };
        Standing bea = new(Bea, "chess")
        {
            Won = 5,
            WinningStreak = new Streak(2, 3200),
            RatedStreak = new Streak(2, 2800),
            PeopleStreak = new Streak(2, 3400),
        };

        // Act
        Standing merged = ada.Merged(bea);

        // Assert
        Assert.Equal(
            (new Streak(3, 4500), new Streak(2, 2800), new Streak(2, 3000), (double?)1500, (double?)null),
            (
                merged.WinningStreak,
                merged.RatedStreak,
                merged.PeopleStreak,
                merged.WinningStreak.MeanOpponentElo,
                Streak.None.MeanOpponentElo
            )
        );
    }

    [Fact]
    public void Merged_WhenNeitherHasPlayed_KeepsTheirOwnRating()
    {
        // Arrange
        Standing ada = new(Ada, "chess") { Elo = 1600 };

        // Act
        Standing merged = ada.Merged(new Standing(Bea, "chess") { Elo = 1200 });

        // Assert
        Assert.Equal((1600.0, 0), (merged.Elo, merged.Played));
    }
}
