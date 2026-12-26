using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Engine.Test.Decisions;

public sealed class BotGradingTest
{
    [Fact]
    public void Graded_WhenRated_GradesEachByTheReferencesTwoMarksNeverByTheStrongest()
    {
        // Arrange - in performance deviations: the reference at 10; one below it; a little less than one below; a
        // little less than one above; one above; far stronger (the user, 2026-12-04: "It's not enough that a hard bot
        // is built for hard, but also it must be tested as hard and rated as hard")
        ImmutableDictionary<string, double> skills = ImmutableDictionary<string, double>.Empty
            .Add(BotGrading.ReferenceBot, 10)
            .Add("easy-enough", 9)
            .Add("short-of-easy", 9.01)
            .Add("short-of-hard", 10.99)
            .Add("hard-enough", 11)
            .Add("strongest", 20);

        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded(skills);

        // Assert
        Assert.Equal(
            "easy-enough Easy, hard-enough Hard, short-of-easy Medium, short-of-hard Medium, solomon Medium, "
                + "strongest Hard",
            string.Join(
                ", ",
                graded.OrderBy(each => each.Key, StringComparer.Ordinal).Select(each => $"{each.Key} {each.Value}")
            )
        );
    }

    [Fact]
    public void Graded_WhenGivenTheRulesetsHardMark_GradesHardByItAndEasyStillByTheReference()
    {
        // Arrange - the user, 2026-12-26: "Maybe we need a different interpretation of hard depending on game and
        // board size"; the reference at 10, the ruleset's mark for hard at 12
        ImmutableDictionary<string, double> skills = ImmutableDictionary<string, double>.Empty
            .Add(BotGrading.ReferenceBot, 10)
            .Add("easy-enough", 9)
            .Add("once-hard", 11)
            .Add("hard-enough", 12);

        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded(skills, hard: 12);

        // Assert
        Assert.Equal(
            "easy-enough Easy, hard-enough Hard, once-hard Medium, solomon Medium",
            string.Join(
                ", ",
                graded.OrderBy(each => each.Key, StringComparer.Ordinal).Select(each => $"{each.Key} {each.Value}")
            )
        );
    }

    [Fact]
    public void Graded_WhenNearlyEveryBotBeatsRandom_StillTellsWeakFromStrong()
    {
        // Arrange - Chaturaji 2027 refitted from the overnight run's games of 2026-12-18, in Elo over 200 (a
        // performance deviation, sure): Echo beat Random 198 to 2 and Icarus 200 to 0, so that marks fixed from
        // Random's made Icarus and Epimetheus, built easy, hard (2026-12-25)
        ImmutableDictionary<string, double> skills = ImmutableDictionary<string, double>.Empty
            .Add("random", 1000 / 200.0)
            .Add("icarus", 2031 / 200.0)
            .Add("epimetheus", 2203 / 200.0)
            .Add("midas", 2349 / 200.0)
            .Add(BotGrading.ReferenceBot, 2405 / 200.0)
            .Add("croesus", 2496 / 200.0)
            .Add("argus", 2996 / 200.0)
            .Add("tactician", 3421 / 200.0);

        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded(skills);

        // Assert
        Assert.Equal(
            "argus Hard, croesus Medium, epimetheus Easy, icarus Easy, midas Medium, random Easy, solomon Medium, "
                + "tactician Hard",
            string.Join(
                ", ",
                graded.OrderBy(each => each.Key, StringComparer.Ordinal).Select(each => $"{each.Key} {each.Value}")
            )
        );
    }

    [Fact]
    public void Graded_WhenOneBotIsRatedFarAboveTheRest_LeavesTheOthersHard()
    {
        // Arrange - the medium board's ratings of 2026-12-25 in part, in Elo over 200: Sage at the top, then strong
        // bots more than 200 Elo below it, Oberon, Metis and Argus (the user, 2026-12-25: "Having Sage as an absolute
        // bar for [hard] disqualifies multiple other very strong bots")
        ImmutableDictionary<string, double> skills = ImmutableDictionary<string, double>.Empty
            .Add(BotGrading.ReferenceBot, 1825 / 200.0)
            .Add("sage", 2614 / 200.0)
            .Add("oberon", 2410 / 200.0)
            .Add("metis", 2287 / 200.0)
            .Add("argus", 2212 / 200.0);

        // Act
        ImmutableDictionary<string, BotGrade> graded = BotGrading.Graded(skills);

        // Assert
        Assert.All(graded.Remove(BotGrading.ReferenceBot).Values, grade => Assert.Equal(BotGrade.Hard, grade));
    }

    [Fact]
    public void Graded_WhenTheReferenceIsNotRated_GradesEveryOneMedium()
    {
        // Arrange - no mark to measure by, as for a bot not rated

        // Act
        ImmutableDictionary<string, BotGrade> graded =
            BotGrading.Graded(ImmutableDictionary<string, double>.Empty.Add("random", 0).Add("strong", 20));

        // Assert
        Assert.Equal((BotGrade.Medium, BotGrade.Medium), (graded["random"], graded["strong"]));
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
