using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web.Test;

public sealed class GameStarterTest
{
    private const string Ruleset = "chaturaji-2027";

    private static readonly BotDto Random = Bot("random", 1000, BotGrades.Easy);
    private static readonly BotDto Midas = Bot("midas", 1100, BotGrades.Medium);
    private static readonly BotDto Solomon = Bot("solomon", 1250, BotGrades.Medium);
    private static readonly BotDto Oracle = Bot("oracle", 1400, BotGrades.Hard);
    private static readonly BotDto Claude = new("claude", "Claude", "Asks Claude.", UsesAi: true, IsPaid: true);
    private static readonly BotDto Pythia = Unrated("pythia");
    private static readonly BotDto Tactician = Unrated("tactician");

    [Fact]
    public void Strengths_WhenThereAreEnoughBots_GradesThemEasiestFirstLeavingOutThosePaidFor()
    {
        // Arrange
        CatalogDto catalog = Catalog(Oracle, Claude, Random, Solomon, Midas);

        // Act
        ImmutableList<Strength> strengths = GameStarter.Strengths(catalog, Ruleset);

        // Assert
        Assert.Equal(
            "Easy bot (Elo 1000)|Medium bot (Elo 1100–1250)|Hard bot (Elo 1400)",
            string.Join("|", strengths.Select(strength => strength.Label))
        );
    }

    [Theory]
    [InlineData(BotGrades.Hard, 1250, "Hard")]
    [InlineData(BotGrades.Hard, 1200, "Hard")]
    [InlineData(BotGrades.Hard, 900, "Hard")]
    [InlineData(BotGrades.Easy, 1100, "Easy")]
    [InlineData(BotGrades.Easy, 1300, "Easy")]
    [InlineData(BotGrades.Medium, 1300, "Medium")]
    [InlineData(BotGrades.Medium, 900, "Medium")]
    public void Strengths_WhenABotIsRated_GradesItAsBuiltWhateverTheMediumBotsAreRated(
        string built,
        int rating,
        string expected
    )
    {
        // Arrange - Midas (1100) and Solomon (1250) built for the middle, who set no bar for any other (the user's
        // report of 2026-12-04, e5e84868: "medium bots should be by implication and not implying anything - EVER!")
        BotDto bot = Bot("bot", rating, built);
        CatalogDto catalog = Catalog(Random, Midas, Solomon, Oracle, bot);

        // Act
        ImmutableList<Strength> strengths = GameStarter.Strengths(catalog, Ruleset);

        // Assert
        Assert.Equal(expected, strengths.Single(strength => strength.Bots.Contains(bot)).Name);
    }

    [Theory]
    [InlineData(BotGrades.Hard, BotGrades.Medium, "Medium")]
    [InlineData(BotGrades.Medium, BotGrades.Hard, "Hard")]
    [InlineData(BotGrades.Easy, BotGrades.Medium, "Medium")]
    [InlineData(BotGrades.Medium, BotGrades.Easy, "Easy")]
    [InlineData(BotGrades.Hard, BotGrades.Hard, "Hard")]
    public void Strengths_WhenTheServerGradesABotByItsRating_OffersItAtThatGradeWhateverItIsBuiltFor(
        string built,
        string rated,
        string expected
    )
    {
        // Arrange - the user, 2026-12-04: "It's not enough that a hard bot is built for hard, but also it must be
        // tested as hard and rated as hard"; "Bots not 'built for' a particular grade can be any grade"
        BotDto bot = Bot("bot", 1300, built) with
        {
            Grades = ImmutableDictionary<string, string>.Empty.Add(Ruleset, rated),
        };
        CatalogDto catalog = Catalog(Random, Midas, Solomon, Oracle, bot);

        // Act
        ImmutableList<Strength> strengths = GameStarter.Strengths(catalog, Ruleset);

        // Assert
        Assert.Equal(expected, strengths.Single(strength => strength.Bots.Contains(bot)).Name);
    }

    [Theory]
    [InlineData("elo", "Elo 1000|Elo 1100–1250|Elo 1400", "midas (Elo 1100)")]
    [InlineData("glicko", "Glicko-2 1000|Glicko-2 1100–1250|Glicko-2 1400", "midas (Glicko-2 1100)")]
    [InlineData("trueskill", "TrueSkill 22.0|TrueSkill 24.1–27.2|TrueSkill 30.5", "midas (TrueSkill 24.1)")]
    public void Strengths_WhenARatingSystemIsChosen_ShowEachRatingByIt(string system, string shown, string midas)
    {
        // Arrange - the TrueSkill ratings as the server counts them from the bots' Elo
        BotDto skilledMidas = Midas with { TrueSkills = Skilled(24.1) };
        CatalogDto catalog = Catalog(
            Random with { TrueSkills = Skilled(22.0) },
            skilledMidas,
            Solomon with { TrueSkills = Skilled(27.2) },
            Oracle with { TrueSkills = Skilled(30.5) }
        );

        // Act
        ImmutableList<Strength> strengths = GameStarter.Strengths(catalog, Ruleset, system: RatingSystems.Of(system));

        // Assert
        Assert.Equal(
            (shown, midas),
            (
                string.Join("|", strengths.Select(strength => strength.Label[(strength.Label.IndexOf('(') + 1)..^1])),
                strengths[1].LabelOf(skilledMidas)
            )
        );
    }

    [Fact]
    public void Strengths_WhenNoBotBuiltForTheMiddleIsRated_GradesEachAsBuiltOfferingOnlyThoseWithBots()
    {
        // Arrange
        CatalogDto catalog = Catalog(Random, Oracle);

        // Act
        ImmutableList<Strength> strengths = GameStarter.Strengths(catalog, Ruleset);

        // Assert
        Assert.Equal("Easy|Hard", string.Join("|", strengths.Select(strength => strength.Name)));
    }

    [Fact]
    public void Strengths_WhenSomeBotsAreNotRated_OffersThemAsMediumAfterTheRatedWhateverTheyAreBuiltFor()
    {
        // Arrange - Pythia and Tactician built hard, not rated (the user, 2026-12-04: no separate category for
        // unrated bots; "they should be considered medium until we have enough data ... to prove otherwise")
        CatalogDto catalog = Catalog(Pythia, Random, Solomon, Midas, Tactician);

        // Act
        ImmutableList<Strength> strengths = GameStarter.Strengths(catalog, Ruleset);

        // Assert
        Assert.Equal(
            (
                "Easy bot (Elo 1000)|Medium bot (Elo 1100–1250)",
                "midas,solomon,pythia,tactician",
                "midas (Elo 1100)|pythia (Elo unknown)"
            ),
            (
                string.Join("|", strengths.Select(strength => strength.Label)),
                string.Join(",", strengths[1].Bots.Select(bot => bot.Id)),
                $"{strengths[1].LabelOf(Midas)}|{strengths[1].LabelOf(Pythia)}"
            )
        );
    }

    [Fact]
    public void Strengths_WhenUnratedBotsAreLeftOut_OffersOnlyTheRated()
    {
        // Arrange - the user, 2026-12-04: "a seperate configuration option for 'Include unrated bots as medium'"
        CatalogDto catalog = Catalog(Pythia, Random, Solomon, Midas, Tactician);

        // Act
        ImmutableList<Strength> strengths =
            GameStarter.Strengths(catalog, Ruleset, unconfirmed: UnconfirmedBots.LeftOut);

        // Assert
        Assert.Equal("midas,solomon", string.Join(",", strengths[1].Bots.Select(bot => bot.Id)));
    }

    [Theory]
    [InlineData("AsMedium", "Easy:random|Medium:midas,oberon|Hard:oracle", "Hard bot (Elo 1400)")]
    [InlineData("ByRating", "Easy:random|Medium:midas|Hard:oracle,oberon", "Hard bot (Elo 1400–1500)")]
    [InlineData("LeftOut", "Easy:random|Medium:midas|Hard:oracle", "Hard bot (Elo 1400)")]
    public void Strengths_WhenABotsRatingIsUnconfirmed_OffersItAsMediumByItsRatingOrNotAsChosen(
        string unconfirmed,
        string expected,
        string hard
    )
    {
        // Arrange - Oberon, rated above every other on a few games alone, its grade hard as unconfirmed (the user,
        // 2026-12-04: "When including according to speculative ratings, Oberon and Naresuan (for examples) should
        // show as hard bots"); its rating in no strength's range, as not confirmed
        BotDto oberon = Bot("oberon", 1500, BotGrades.Hard) with { Unconfirmed = [Ruleset] };
        CatalogDto catalog = Catalog(Random, Midas, Oracle, oberon);

        // Act
        ImmutableList<Strength> strengths =
            GameStarter.Strengths(catalog, Ruleset, unconfirmed: Enum.Parse<UnconfirmedBots>(unconfirmed));

        // Assert
        Assert.Equal(
            (expected, hard),
            (
                string.Join(
                    "|",
                    strengths.Select(strength =>
                        $"{strength.Name}:{string.Join(",", strength.Bots.Select(bot => bot.Id))}"
                    )
                ),
                strengths[^1].Label
            )
        );
    }

    [Fact]
    public void Strengths_WhenNoBotIsRated_OffersThemAllAsMediumWithoutRatings()
    {
        // Arrange
        CatalogDto catalog = Catalog(Pythia, Tactician, Unrated("echo") with { Grade = BotGrades.Easy });

        // Act
        ImmutableList<Strength> strengths = GameStarter.Strengths(catalog, Ruleset);

        // Assert
        Assert.Equal("Medium bot", string.Join("|", strengths.Select(strength => strength.Label)));
    }

    [Theory]
    [InlineData("AsMedium", "midas,pythia,random,solomon")]
    [InlineData("ByRating", "midas,pythia,random,solomon")]
    [InlineData("LeftOut", "midas,random,solomon")]
    public void QuickBots_WhenTooFewAreRated_SeatsUnratedBotsUnlessLeftOut(string unconfirmed, string expected)
    {
        // Arrange
        CatalogDto catalog = Catalog(Pythia, Random, Solomon, Midas);

        // Act
        IEnumerable<string> bots = GameStarter.QuickBots(
            catalog,
            Ruleset,
            Difficulty.Hard,
            4,
            unconfirmed: Enum.Parse<UnconfirmedBots>(unconfirmed)
        );

        // Assert
        Assert.Equal(expected, string.Join(",", bots.Order(StringComparer.Ordinal)));
    }

    [Theory]
    [InlineData("Hard")]
    [InlineData("Easy")]
    public void QuickBots_WhenTooFewAreOfTheStrengthAsked_FillsTheRestWithAnyMediumOneNotAlwaysTheSame(
        string difficulty
    )
    {
        // Arrange - one hard bot, one easy, two medium, for two seats (the user's report of 2026-12-21, 81b4666a: "it
        // is always the same 4 hard bots")
        CatalogDto catalog = Catalog(Random, Midas, Solomon, Oracle);

        // Act
        ImmutableHashSet<string> seated =
        [
            .. Enumerable.Range(0, 100)
                .SelectMany(_ => GameStarter.QuickBots(catalog, Ruleset, Enum.Parse<Difficulty>(difficulty), 2)),
        ];

        // Assert - the bot of that strength always, and either medium one beside it, never the other extreme
        string asked = difficulty == "Hard" ? "oracle" : "random";
        Assert.Equal(
            string.Join(",", new[] { asked, "midas", "solomon" }.Order(StringComparer.Ordinal)),
            string.Join(",", seated.Order(StringComparer.Ordinal))
        );
    }

    [Theory]
    [InlineData("Easy", 1, "random")]
    [InlineData("Hard", 2, "midas,solomon")]
    [InlineData("Medium", 3, "midas,pythia,solomon")]
    [InlineData("Hard", 4, "midas,pythia,random,solomon")]
    public void QuickBots_WhenSomeBotsAreNotRated_SeatsThemOnlyIfTooFewAreRated(
        string difficulty,
        int count,
        string expected
    )
    {
        // Arrange
        CatalogDto catalog = Catalog(Pythia, Random, Solomon, Midas);

        // Act
        IEnumerable<string> bots =
            GameStarter.QuickBots(catalog, Ruleset, Enum.Parse<Difficulty>(difficulty), count);

        // Assert
        Assert.Equal(expected, string.Join(",", bots.Order(StringComparer.Ordinal)));
    }

    [Theory]
    [InlineData("Easy", "medium,random", "oracle")]
    [InlineData("Medium", null, null)]
    [InlineData("Hard", "medium,oracle", "random")]
    public void QuickSeats_WhenThePlayerHasAnAlly_SeatsTheEnemiesAsHardAsAskedAndTheAllyTheOtherWayAbout(
        string difficulty,
        string? enemies,
        string? ally
    )
    {
        // Arrange - the player at Black, whose ally is Green (the user's word of 2026-11-26: "on an easy game, my ally
        // should be a strong bot; on a hard game, my ally might be a weak bot")
        CatalogDto catalog = Catalog(Random, Midas, Solomon, Oracle);
        RulesetDto ruleset = new(Ruleset, "Chaturaji 2027", 4) { SeatTeams = [0, 1, 0, 1] };

        // Act
        ImmutableList<string?> bots = GameStarter.QuickSeats(catalog, ruleset, Enum.Parse<Difficulty>(difficulty), 0);

        // Assert - medium: any three bots, each at one seat; easy or hard, the one bot of that strength and either
        // medium one, at random (the user's report of 2026-12-21, 81b4666a)
        Assert.Equal(
            (null, enemies ?? "*", ally ?? "*", 3),
            (
                bots[0],
                enemies is null
                    ? "*"
                    : string.Join(
                        ",",
                        new[] { bots[1], bots[3] }
                            .Select(bot => bot is "midas" or "solomon" ? "medium" : bot)
                            .Order(StringComparer.Ordinal)
                    ),
                ally is null ? "*" : bots[2],
                bots.Skip(1).Distinct().Count()
            )
        );
    }

    [Fact]
    public void QuickSeats_WhenTooFewBotsForEverySeat_SeatsOneTwiceRatherThanLeaveTheAllysOpen()
    {
        // Arrange - two bots for three seats
        CatalogDto catalog = Catalog(Random, Oracle);
        RulesetDto ruleset = new(Ruleset, "Chaturaji 2027", 4) { SeatTeams = [0, 1, 0, 1] };

        // Act
        ImmutableList<string?> bots = GameStarter.QuickSeats(catalog, ruleset, Difficulty.Easy, 0);

        // Assert
        Assert.Equal(3, bots.Count(bot => bot is not null));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 3)]
    public void QuickSeats_WhenTheRulesetHasNoTeamsOrThereAreNoBots_SeatsEveryOtherSeatAsAnEnemyOrLeavesItOpen(
        bool isBotless,
        int seated
    )
    {
        // Arrange - a ruleset that names no teams: every other seat an enemy
        CatalogDto catalog = isBotless ? Catalog() : Catalog(Random, Midas, Solomon, Oracle);
        RulesetDto ruleset = new(Ruleset, "Chaturaji 2027", 4);

        // Act
        ImmutableList<string?> bots = GameStarter.QuickSeats(catalog, ruleset, Difficulty.Hard, 1);

        // Assert
        Assert.Equal(
            (seated, false),
            (bots.Count(bot => bot is not null), !isBotless && bots.Contains(Random.Id))
        );
    }

    [Fact]
    public void ByStrength_WhenEachSeatHasItsOwn_SeatsABotOfThatStrengthAndNoneForAPerson()
    {
        // Arrange
        ImmutableList<Strength> strengths = GameStarter.Strengths(Catalog(Random, Midas, Solomon, Oracle), Ruleset);

        // Act
        ImmutableList<string?> bots =
            GameStarter.ByStrength([new(null), new(strengths[0]), new(strengths[1]), new(strengths[1])]);

        // Assert
        Assert.Equal(
            (null, "random", "midas,solomon"),
            (bots[0], bots[1], string.Join(",", bots.Skip(2).Order(StringComparer.Ordinal)))
        );
    }

    [Fact]
    public void ByStrength_WhenAStrengthRunsOutOfBots_SeatsNeitherOneTwiceNorAnotherStrengths()
    {
        // Arrange - the user's word of 2026-12-02: one asking for a hard bot never gets a medium one, nor one bot at
        // two seats; the lobby offers no such seat
        ImmutableList<Strength> strengths = GameStarter.Strengths(Catalog(Random, Midas, Solomon, Oracle), Ruleset);

        // Act
        ImmutableList<string?> bots = GameStarter.ByStrength([new(strengths[2]), new(strengths[2])]);

        // Assert
        Assert.Equal(["oracle", null], bots);
    }

    [Fact]
    public void ByStrength_WhenABotIsChosenForALaterSeat_SeatsItThereAndNoneOfItsLikeEarlier()
    {
        // Arrange
        ImmutableList<Strength> strengths = GameStarter.Strengths(Catalog(Random, Midas, Solomon, Oracle), Ruleset);

        // Act
        ImmutableList<string?> bots = GameStarter.ByStrength([new(strengths[1]), new(strengths[1], "solomon")]);

        // Assert
        Assert.Equal(["midas", "solomon"], bots);
    }

    [Theory]
    [InlineData("confirmed", "solomon (Elo 1250)")]
    [InlineData("unconfirmed", "solomon (Elo 1250, unconfirmed)")]
    [InlineData("unknown", "solomon (Elo unknown)")]
    public void LabelOf_WhenABotOfAStrengthIsOffered_NamesItWithItsRatingAndHowSureItIs(string rated, string expected)
    {
        // Arrange - the user, 2026-12-04: not "unrated", "but perhaps as having unknown or unconfirmed ratings"
        Strength strength = GameStarter.Strengths(Catalog(Random, Midas, Solomon), Ruleset)[1];
        BotDto bot = rated switch
        {
            "confirmed" => Solomon,
            "unconfirmed" => Solomon with { Unconfirmed = [Ruleset] },
            _ => Solomon with { Ratings = [] },
        };

        // Act
        string label = strength.LabelOf(bot);

        // Assert
        Assert.Equal(expected, label);
    }

    [Theory]
    [InlineData(new[] { 1 }, 1, 0)]
    [InlineData(new[] { 0, 1 }, 1, 2)]
    [InlineData(new[] { 0, 1, 2 }, 1, GameStarter.PersonLevel)]
    public void LevelWithRoom_WhenOtherSeatsHaveBots_IsTheNearestWithOneLeftTheEasierOnATie(
        int[] taken,
        int wanted,
        int expected
    )
    {
        // Arrange - a bot of each strength: Random easy, Midas medium, Oracle hard
        ImmutableList<Strength> strengths = GameStarter.Strengths(Catalog(Random, Midas, Oracle), Ruleset);

        // Act
        int level = GameStarter.LevelWithRoom(strengths, taken, wanted);

        // Assert
        Assert.Equal(expected, level);
    }

    [Fact]
    public void Offered_WhenThereAreSeveralGrades_AddsAnyBotWhateverItsRatingLast()
    {
        // Arrange - the user, 2026-12-29: "it should be possible to just randomly select any bot without limiting the
        // choice"
        ImmutableList<Strength> graded = GameStarter.Strengths(Catalog(Random, Midas, Solomon, Oracle), Ruleset);

        // Act
        ImmutableList<Strength> offered = GameStarter.Offered(graded);

        // Assert
        Assert.Equal(
            ("Any bot (Elo 1000–1400)", "random,midas,solomon,oracle"),
            (offered[^1].Label, string.Join(",", offered[^1].Bots.Select(bot => bot.Id)))
        );
    }

    [Fact]
    public void Offered_WhenThereIsOneGradeAlone_AddsNothing()
    {
        // Arrange - no bot is rated: all are medium, and "any" would offer the same bots
        ImmutableList<Strength> graded = GameStarter.Strengths(Catalog(Pythia, Tactician), Ruleset);

        // Act
        ImmutableList<Strength> offered = GameStarter.Offered(graded);

        // Assert
        Assert.Equal("Medium", string.Join("|", offered.Select(strength => strength.Name)));
    }

    [Theory]
    [InlineData("random,midas,oracle", 1)]
    [InlineData("random,oracle", 1)]
    public void DefaultLevel_WhenAsked_IsMediumByNameElseTheMiddleOfTheGraded(string bots, int expected)
    {
        // Arrange - the user, 2026-12-29: "we want to stick with 'Medium' as the default"; Easy|Medium|Hard|Any, or,
        // with no medium bot, Easy|Hard|Any
        ImmutableDictionary<string, BotDto> all = new[] { Random, Midas, Oracle }.ToImmutableDictionary(bot => bot.Id);
        ImmutableList<Strength> offered = GameStarter.Offered(
            GameStarter.Strengths(Catalog([.. bots.Split(',').Select(id => all[id])]), Ruleset)
        );

        // Act
        int level = GameStarter.DefaultLevel(offered);

        // Assert
        Assert.Equal(expected, level);
    }

    [Fact]
    public void ByStrength_WhenAnAnySeatComesBeforeAGradedOne_LeavesTheGradedItsBot()
    {
        // Arrange - one hard bot alone: the seat asked to be hard has it, whatever the seat of any bot before it takes
        ImmutableList<Strength> offered = GameStarter.Offered(GameStarter.Strengths(Catalog(Random, Oracle), Ruleset));
        Strength hard = offered.Single(strength => strength.Name == "Hard");
        Strength any = offered[^1];

        // Act
        ImmutableList<string?> bots =
            GameStarter.ByStrength([new SeatChoice(any), new SeatChoice(null), new SeatChoice(hard)]);

        // Assert - the seat between for a person
        Assert.Equal(["random", null, "oracle"], bots);
    }

    [Theory]
    [InlineData(new[] { 0 }, true)]
    [InlineData(new[] { 0, 1 }, false)]
    [InlineData(new[] { GameStarter.PersonLevel, 0 }, true)]
    public void HasRoom_WhenAsForAnyBot_CountsEverySeatOfABot(int[] taken, bool expected)
    {
        // Arrange - Easy|Hard|Any, two bots in all
        ImmutableList<Strength> offered = GameStarter.Offered(GameStarter.Strengths(Catalog(Random, Oracle), Ruleset));

        // Act
        bool hasRoom = GameStarter.HasRoom(offered, taken, offered.Count - 1);

        // Assert
        Assert.Equal(expected, hasRoom);
    }

    private static BotDto Bot(string id, int rating, string grade) =>
        new(id, id, "Plays.", UsesAi: false)
        {
            Ratings = Rated(rating),
            Grade = grade,
            Grades = ImmutableDictionary<string, string>.Empty.Add(Ruleset, grade),
        };

    /// <summary>A bot not yet rated, built to be hard, as the bots with AI are.</summary>
    private static BotDto Unrated(string id) => new(id, id, "Plays.", UsesAi: true) { Grade = BotGrades.Hard };

    private static ImmutableDictionary<string, int> Rated(int rating) =>
        ImmutableDictionary<string, int>.Empty.Add(Ruleset, rating);

    private static ImmutableDictionary<string, double> Skilled(double skill) =>
        ImmutableDictionary<string, double>.Empty.Add(Ruleset, skill);

    [Theory]
    [InlineData("chaturaji-2027", 0, "chaturaji-2027")]
    [InlineData("gone", 0, "gone")]
    [InlineData("grand-custom", 0, "grand-medium")]
    [InlineData("grand-custom", 20, "grand-large")]
    [InlineData("grand-custom", 6, "grand-small")]
    [InlineData("lone-custom", 9, "lone-custom")]
    public void RatedAs_WhenTheBoardIsSetOrNot_RatesAsTheSameGamesNearestSizeIfAny(
        string rulesetId,
        int side,
        string expected
    )
    {
        // Arrange - the custom board 10 × 10, kingdoms 4 × 3, as near the medium (8, 4 × 2) as the large (12, 6 × 3)
        // by side, but nearer it by kingdom; one of Grand's own sizes tells no board; another game has no other size
        BoardSizeDto own = new(10, 10, 4, 3);
        CatalogDto catalog = new(
            [
                new RulesetDto(Ruleset, "Chaturaji 2027", 4) { Game = Ruleset },
                SizeOf("grand-small", new BoardSizeDto(6, 6, 3, 3)),
                SizeOf("grand-medium", new BoardSizeDto(8, 8, 4, 2)),
                SizeOf("grand-large", new BoardSizeDto(12, 12, 6, 3)),
                SizeOf("grand-odd", null),
                SizeOf("grand-custom", own) with { SizableBoard = own },
                new RulesetDto("lone-custom", "Lone", 4) { Game = "lone", SizableBoard = own, Board = own },
            ],
            []
        );

        // Act
        string rated = GameStarter.RatedAs(catalog, rulesetId, side == 0 ? null : new BoardSizeDto(side, side, 3, 3));

        // Assert
        Assert.Equal(expected, rated);

        static RulesetDto SizeOf(string id, BoardSizeDto? board) =>
            new(id, id, 4) { Game = "grand", Board = board };
    }

    private static CatalogDto Catalog(params BotDto[] bots) =>
        new([new RulesetDto(Ruleset, "Chaturaji 2027", 4)], [.. bots]);
}
