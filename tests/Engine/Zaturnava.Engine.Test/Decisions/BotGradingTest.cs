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

    [Theory]
    [InlineData("oberon", "sage Hard|oberon Hard|tactician Hard")]
    [InlineData("oberon,sage,tactician", "sage Medium|oberon Hard|tactician Medium")]
    public void Graded_WhenARatingIsUnconfirmed_SetsTheHardMarkByTheConfirmedAloneIfAnyAre(
        string unconfirmed,
        string expected
    )
    {
        // Arrange - Oberon, above Sage on a few games alone, moves no other bot's grade (the user, 2026-12-04, of
        // ratings "speculative, subject to confirmation"); where none is confirmed, the strongest of all sets it
        ImmutableDictionary<string, int> ratings = ImmutableDictionary<string, int>.Empty
            .Add("sage", 2614)
            .Add("oberon", 2900)
            .Add("tactician", 2450);

        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded(ratings, [.. unconfirmed.Split(',')]);

        // Assert
        Assert.Equal(
            expected,
            $"sage {graded["sage"]}|oberon {graded["oberon"]}|tactician {graded["tactician"]}"
        );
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
