using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Engine.Test.Decisions;

public sealed class BotGradingTest
{
    [Fact]
    public void Graded_WhenRated_GradesEachByRandomsTwoMarksNeverByAnotherBot()
    {
        // Arrange - in performance deviations above Random's skill: Random's own; 3; a little more; a little short of 5;
        // 5; far stronger (the user, 2026-12-04: "It's not enough that a hard bot is built for hard, but also it must
        // be tested as hard and rated as hard")
        ImmutableDictionary<string, double> skills = ImmutableDictionary<string, double>.Empty
            .Add("random", 2)
            .Add("near-random", 5)
            .Add("past-random", 5.01)
            .Add("short-of-hard", 6.99)
            .Add("hard-enough", 7)
            .Add("strongest", 10);

        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded(skills, random: 2);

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
            BotGrading.Graded(ImmutableDictionary<string, double>.Empty.Add("random", 0).Add("weak", 1.5), random: 0);

        // Assert
        Assert.Equal((BotGrade.Easy, BotGrade.Easy), (graded["random"], graded["weak"]));
    }

    [Fact]
    public void Graded_WhenOneBotIsRatedFarAboveTheRest_LeavesTheOthersHard()
    {
        // Arrange - the medium board's ratings of 2026-12-25 in part, in performance deviations above Random's: Sage at
        // the top (2614 Elo), then strong bots more than 200 Elo below it, Oberon, Metis and Argus (the user,
        // 2026-12-25: "Having Sage as an absolute bar for [hard] disqualifies multiple other very strong bots")
        ImmutableDictionary<string, double> skills = ImmutableDictionary<string, double>.Empty
            .Add("sage", 8.07)
            .Add("oberon", 7.05)
            .Add("metis", 6.435)
            .Add("argus", 6.06);

        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded(skills, random: 0);

        // Assert
        Assert.All(graded.Values, grade => Assert.Equal(BotGrade.Hard, grade));
    }

    [Theory]
    [InlineData("sure", true)]
    [InlineData("unsure", false)]
    [InlineData("unrated", false)]
    public void IsConfirmedAt_WhenRatedThereAndSureOrNot_IsWhetherItIsBoth(string rulesetId, bool expected)
    {
        // Arrange - rated surely at one ruleset, on a few games alone at another, not at all at a third
        BotProfile bot = new("b", "B", "B", UsesAi: false)
        {
            Ratings = ImmutableDictionary<string, int>.Empty.Add("sure", 1500).Add("unsure", 2000),
            Unconfirmed = ["unsure"],
        };

        // Act
        bool isConfirmed = bot.IsConfirmedAt(rulesetId);

        // Assert
        Assert.Equal(expected, isConfirmed);
    }

    [Fact]
    public void Graded_WhenNoneIsRated_GradesNone()
    {
        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded([], random: 0);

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
