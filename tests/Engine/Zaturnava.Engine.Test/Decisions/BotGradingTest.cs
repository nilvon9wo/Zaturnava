using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Engine.Test.Decisions;

public sealed class BotGradingTest
{
    [Fact]
    public void Graded_WhenRated_GradesEachByRandomsMarkAndTheStrongestNeverByAnotherBotsGrade()
    {
        // Arrange - Random's own mark; 600 above it; 601 above it; 201 below the strongest; 200 below it; the strongest
        // (the user, 2026-12-04: "It's not enough that a hard bot is built for hard, but also it must be tested as hard
        // and rated as hard")
        ImmutableDictionary<string, int> ratings = ImmutableDictionary<string, int>.Empty
            .Add("random", 1000)
            .Add("near-random", 1600)
            .Add("past-random", 1601)
            .Add("short-of-hard", 2399)
            .Add("hard-enough", 2400)
            .Add("strongest", 2600);

        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded(ratings);

        // Assert
        Assert.Equal(
            "hard-enough Hard, near-random Easy, past-random Medium, random Easy, short-of-hard Medium, strongest Hard",
            string.Join(
                ", ",
                graded.OrderBy(each => each.Key, StringComparer.Ordinal).Select(each => $"{each.Key} {each.Value}")
            )
        );
    }

    [Fact]
    public void Graded_WhenTheStrongestIsNearRandom_GradesItEasyAsRandomsMarkComesFirst()
    {
        // Arrange - a ruleset where no bot plays much better than Random

        // Act
        ImmutableDictionary<string, BotGrade> graded =
            BotGrading.Graded(ImmutableDictionary<string, int>.Empty.Add("random", 1000).Add("weak", 1300));

        // Assert
        Assert.Equal((BotGrade.Easy, BotGrade.Easy), (graded["random"], graded["weak"]));
    }

    [Fact]
    public void Graded_WhenNoneIsRated_GradesNone()
    {
        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded([]);

        // Assert
        Assert.Empty(graded);
    }

    [Theory]
    [InlineData(BotGrade.Hard, BotGrade.Hard, false)]
    [InlineData(BotGrade.Hard, BotGrade.Medium, true)]
    [InlineData(BotGrade.Easy, BotGrade.Easy, false)]
    [InlineData(BotGrade.Easy, BotGrade.Medium, true)]
    [InlineData(BotGrade.Medium, BotGrade.Hard, false)]
    [InlineData(BotGrade.Medium, BotGrade.Easy, false)]
    public void Unproven_WhenBuiltForAGrade_IsWhetherItIsRatedOtherwise(BotGrade built, BotGrade rated, bool expected)
    {
        // Act
        bool isUnproven = BotGrading.Unproven(built, rated);

        // Assert
        Assert.Equal(expected, isUnproven);
    }

    [Fact]
    public void GradeAt_WhenRatedThereOrNot_IsAsRatedElseMedium()
    {
        // Arrange - built hard, rated medium at one ruleset
        BotProfile bot = new("b", "B", "B", UsesAi: false)
        {
            Grade = BotGrade.Hard,
            Graded = ImmutableDictionary<string, BotGrade>.Empty.Add("rated", BotGrade.Medium),
        };

        // Act
        (BotGrade rated, BotGrade unrated) = (bot.GradeAt("rated"), bot.GradeAt("unrated"));

        // Assert
        Assert.Equal((BotGrade.Medium, BotGrade.Medium), (rated, unrated));
    }
}
