namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

public sealed class SelfPlayOptionsTest
{
    [Fact]
    public void Parse_WhenGivenNothing_PlaysAHundredGamesOfRandomBotsToStandardOutput()
    {
        // Arrange - nothing beyond the empty command line

        // Act
        SelfPlayOptions options = SelfPlayOptions.Parse([]);

        // Assert
        Assert.Equal(new SelfPlayOptions("chaturaji-2027", null, 100, 1000, null), options);
    }

    [Fact]
    public void Parse_WhenGivenEveryOption_TakesEach()
    {
        // Arrange
        string[] args =
        [
            "--ruleset", "tiny", "--bots", "random, first", "--games", "7", "--max-steps", "50", "--out", "games.jsonl",
            "--train", "3", "--bot-assembly", "MyBots.dll", "--learn", "a.jsonl, b.jsonl", "--epochs", "2",
            "--hidden", "16", "--network", "athena.json", "--from", "start.json", "--lambda", "0.7", "--rate", "1",
            "--seed", "42", "--weigh", "tuned.json", "--tune-from", "tuning.json", "--first-step", "5",
            "--steps", "2",
        ];

        // Act
        SelfPlayOptions options = SelfPlayOptions.Parse(args);

        // Assert
        SelfPlayOptions expected = new(
            "tiny",
            ["random", "first"],
            7,
            50,
            "games.jsonl",
            3,
            "MyBots.dll",
            ["a.jsonl", "b.jsonl"],
            2,
            16,
            "athena.json",
            "start.json",
            0.7,
            1,
            Seed: 42,
            WeighingPath: "tuned.json",
            TuningPath: "tuning.json",
            FirstStep: 5,
            Steps: 2
        );
        Assert.Equivalent(expected, options, strict: true);
        Assert.Equal(new LearningPace(2, 0.7, 1), options.Pace);
    }

    [Theory]
    [InlineData("--colour", "red", "There is no --colour option.")]
    [InlineData("--games", "0", "--games must be a whole number above 0, not '0'.")]
    [InlineData("--max-steps", "many", "--max-steps must be a whole number above 0, not 'many'.")]
    [InlineData("--epochs", "0", "--epochs must be a whole number above 0, not '0'.")]
    [InlineData("--hidden", "-1", "--hidden must be a whole number above 0, not '-1'.")]
    [InlineData("--lambda", "1.5", "--lambda must be a number from 0 to 1, not '1.5'.")]
    [InlineData("--rate", "fast", "--rate must be a number from 0 to 1, not 'fast'.")]
    [InlineData("--view", "squares", "--view is board or summed, not 'squares'.")]
    public void Parse_WhenAnOptionIsWrong_SaysWhatIsWrongAndHowToUseIt(string name, string value, string expected)
    {
        // Arrange - nothing beyond the arguments

        // Act
        ArgumentException exception = Assert.Throws<ArgumentException>(() => SelfPlayOptions.Parse([name, value]));

        // Assert
        Assert.Equal($"{expected} {SelfPlayOptions.Usage}", exception.Message);
    }

    [Theory]
    [InlineData("board", true)]
    [InlineData("summed", false)]
    public void Parse_WhenAViewIsGiven_SeesTheBoardSquareBySquareOrNot(string view, bool expected)
    {
        // Arrange - nothing beyond the arguments

        // Act
        SelfPlayOptions options = SelfPlayOptions.Parse(["--view", view]);

        // Assert
        Assert.Equal(expected, options.SeesBoard);
    }

    [Fact]
    public void Parse_WhenTheLastOptionHasNoValue_SaysItNeedsOne()
    {
        // Arrange - nothing beyond the arguments

        // Act
        ArgumentException exception = Assert.Throws<ArgumentException>(() => SelfPlayOptions.Parse(["--games"]));

        // Assert
        Assert.StartsWith("--games needs a value.", exception.Message, StringComparison.Ordinal);
    }
}
