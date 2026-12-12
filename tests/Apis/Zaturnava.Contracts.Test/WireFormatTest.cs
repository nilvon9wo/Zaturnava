using System.Collections.Immutable;
using System.Text.Json;

namespace Net.NowhereAtAll.Zaturnava.Contracts.Test;

/// <summary>Every contract survives the trip as JSON, in the web defaults the server and clients use.</summary>
public sealed class WireFormatTest
{
    private static readonly JsonSerializerOptions Wire = JsonSerializerOptions.Web;

    [Fact]
    public void GameView_WhenSentAsJson_ArrivesUnchanged()
    {
        // Arrange
        GameViewDto view = new(
            "g",
            "chaturaji-2027",
            "Chaturaji 2027",
            3,
            2,
            1,
            3,
            [new CellDto(0, 0.5, 7.5, "square", 0, "a8")],
            [new PieceDto(0, "raja", "Raja", 0, 0)],
            [
                new SeatDto(0, "Black", 0, 5, "bot", "Random", [new PrisonerDto(9, "pawn", "Pawn", 1)]),
                new SeatDto(1, "Yellow", 1, 0, "open", null, []) { Forward = new DirectionDto(1, 0) },
            ],
            [new ActionDto("pass", ImmutableSortedDictionary.CreateRange([KeyValuePair.Create("actor", "1")]))],
            [new DieDto(5, "Pawn or Raja"), new DieDto(3, "Elephant")],
            [new EventDto(7, EventDto.Escaped, 0, "Black's Pawn escaped, to a2.", null, 8, 0)],
            new OutcomeDto([0, 2], "one-team-left", "Black and Green won: only one team has pieces left."),
            true,
            new OfferDto(0, 1, [new PrisonerDto(9, "pawn", "Pawn", 1)], []),
            12.5,
            58,
            true
        );

        // Act
        GameViewDto? arrived = RoundTrip(view);

        // Assert
        Assert.Equivalent(view, arrived, strict: true);
    }

    [Fact]
    public void PieceKind_WhenSentAsJson_ArrivesUnchanged()
    {
        // Arrange
        PieceKindDto kind = new("xiangqi-cannon", "Cannon (Xiangqi)", 45)
        {
            Class = "Artillery",
            Moves = ["Any distance orthogonally, up to the first piece in the way"],
            Captures = ["Hops over one piece orthogonally, to any cell beyond it up to the next piece"],
            Powers = ["Sings."],
            SpecialPowers = ["Dances."],
            PromotesTo = ["Queen (Western)"],
            IsPromotionPlayed = true,
            PromotesWhere = "on the last row",
            Restrictions = ["Never on Sundays."],
            Weaknesses = ["One colour"],
            Mark = new PieceMarkDto("cannon", "X") { Class = "artillery" },
            Diagram = new MoveDiagramDto(9, [49], [67, 76], [58]),
        };

        // Act
        PieceKindDto? arrived = RoundTrip(kind);

        // Assert
        Assert.Equivalent(kind, arrived, strict: true);
    }

    [Fact]
    public void GameView_WhenTheGameIsOver_SendsNoDecidingSeat()
    {
        // Arrange
        GameViewDto view = new(
            "g",
            "chaturaji-2027",
            "Chaturaji 2027",
            3,
            2,
            null,
            null,
            [],
            [],
            [],
            [],
            [],
            [],
            null,
            false,
            null,
            null,
            null,
            false
        );

        // Act
        string json = JsonSerializer.Serialize(view, Wire);

        // Assert
        Assert.Contains("\"decidingSeat\":null", json, StringComparison.Ordinal);
    }

    [Fact]
    public void GameHistory_WhenSentAsJson_ArrivesUnchanged()
    {
        // Arrange
        GameHistoryDto history = new(
            1,
            "g",
            "chaturaji-2027",
            [new HistorySeatDto(0, "Black", 0, "sage", 12), new HistorySeatDto(1, "Yellow", 1, "person", 4)],
            [new ActionDto("pass", ImmutableSortedDictionary.CreateRange([KeyValuePair.Create("actor", "1")]))],
            new HistoryOutcomeDto([0, 2], "agreement", "every player agreed to end it, so points decide")
        );

        // Act
        GameHistoryDto? arrived = RoundTrip(history);

        // Assert
        Assert.Equivalent(history, arrived, strict: true);
    }

    [Fact]
    public void OutsideBot_WhenSentAsJsonWithItsConduct_ArrivesUnchanged()
    {
        // Arrange - the user's spec of 2026-12-10, point 9: the owner told of every penalty
        OutsideBotDto bot = new("deep", "Deep")
        {
            Conduct = new ConductDto(
                1,
                2,
                true,
                1,
                false,
                [new ConductEventDto(DateTimeOffset.UnixEpoch, "Silent", "g")]
            ),
        };

        // Act
        OutsideBotDto? arrived = RoundTrip(bot);

        // Assert
        ConductDto? conduct = arrived?.Conduct;
        Assert.Equal(
            ("deep", "Deep", 1, 2, true, 1, false, new ConductEventDto(DateTimeOffset.UnixEpoch, "Silent", "g")),
            (
                arrived?.Id,
                arrived?.Name,
                conduct?.Strikes,
                conduct?.Benchings,
                conduct?.IsBenched,
                conduct?.Reliable,
                conduct?.IsBarred,
                conduct?.Events.Single()
            )
        );
    }

    [Fact]
    public void BugReport_WhenSentAsJson_ArrivesUnchanged()
    {
        // Arrange
        BugReportDto report = new("r", "g", "chaturaji-2027", 12, 30, "Tactician played on.", DateTimeOffset.UnixEpoch)
        {
            Deciding = 2,
            IsOver = true,
            Seat = 0,
            ViewVersion = 11,
            SelectedCell = 60,
            InspectedPiece = 4,
        };

        // Act
        BugReportDto? arrived = RoundTrip(report);

        // Assert
        Assert.Equal(report, arrived);
    }

    [Fact]
    public void Catalog_WhenSentAsJson_ArrivesUnchanged()
    {
        // Arrange
        CatalogDto catalog = new(
            [new RulesetDto("chaturaji-2027", "Chaturaji 2027", 4)],
            [
                new BotDto("random", "Random", "Any move.", UsesAi: false)
                {
                    Ratings = ImmutableDictionary<string, int>.Empty.Add("chaturaji-2027", 1000),
                    Rulesets = ["chaturaji-2027"],
                },
            ]
        )
        {
            Scenarios = [new ScenarioDto("back-to-back", "chaturaji-2027", "Back to back", "Two Pawns.")],
        };

        // Act
        CatalogDto? arrived = RoundTrip(catalog);

        // Assert
        Assert.Equivalent(catalog, arrived, strict: true);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("chaturaji-2027", true)]
    [InlineData("grand-legions-small", false)]
    public void Plays_WhenTheBotKnowsSomeRulesetsOrIsNotSaid_SaysWhetherItIsOfferedForOne(
        string? known,
        bool expected
    )
    {
        // Arrange - the bot knows only the ruleset given, or, none given, every one
        BotDto bot = new("athena", "Athena", "Learned.", UsesAi: true)
        {
            Rulesets = known is null ? null : ["chaturaji-2027"],
        };

        // Act
        bool plays = bot.Plays(known ?? "grand-legions-small");

        // Assert
        Assert.Equal(expected, plays);
    }

    [Fact]
    public void GradeAt_WhenRatedThereOrNot_IsAsRatedElseMedium()
    {
        // Arrange - built hard, rated medium at one ruleset (the user, 2026-12-04: a bot not rated is medium "until we
        // have enough data ... to prove otherwise")
        BotDto bot = new("athena", "Athena", "Learned.", UsesAi: true)
        {
            Grade = BotGrades.Hard,
            Grades = ImmutableDictionary<string, string>.Empty.Add("chaturaji-2027", BotGrades.Medium),
        };

        // Act
        (string rated, string unrated) = (bot.GradeAt("chaturaji-2027"), bot.GradeAt("grand-legions-small"));

        // Assert
        Assert.Equal((BotGrades.Medium, BotGrades.Medium), (rated, unrated));
    }

    [Theory]
    [InlineData("chaturaji-2027", true)]
    [InlineData("grand-legions-small", false)]
    [InlineData("grand-legions-large", false)]
    public void IsConfirmedAt_WhenRatedThereAndSureOrNot_IsWhetherItIsBoth(string rulesetId, bool expected)
    {
        // Arrange - rated surely at one ruleset, on a few games alone at another, not at all at a third (the user,
        // 2026-12-04: ratings "speculative, subject to confirmation")
        BotDto bot = new("oberon", "Oberon", "Fairy.", UsesAi: false)
        {
            Ratings = ImmutableDictionary<string, int>.Empty
                .Add("chaturaji-2027", 1500)
                .Add("grand-legions-small", 2058),
            Unconfirmed = ["grand-legions-small"],
        };

        // Act
        bool isConfirmed = bot.IsConfirmedAt(rulesetId);

        // Assert
        Assert.Equal(expected, isConfirmed);
    }

    [Fact]
    public void Standing_WhenSentAsJson_ArrivesUnchanged()
    {
        // Arrange
        StandingDto standing = new(1, "Ada", 1516, 14, 1, 2, 3);

        // Act
        StandingDto? arrived = RoundTrip(standing);

        // Assert
        Assert.Equal(standing, arrived);
    }

    [Fact]
    public void CreateGameRequest_WhenSentAsJson_KeepsItsOpenSeats()
    {
        // Arrange
        CreateGameRequest request = new("chaturaji-2027", [null, "random", null, "random"])
        {
            Scenario = "s",
            Board = new BoardSizeDto(12, 10, 4, 3),
        };

        // Act
        CreateGameRequest? arrived = RoundTrip(request);

        // Assert
        Assert.Equivalent(request, arrived, strict: true);
    }

    [Fact]
    public void GameSummary_WhenSentAsJson_ArrivesUnchanged()
    {
        // Arrange
        ImmutableList<string> players = [GameSummaryDto.Guest, GameSummaryDto.Open, "midas"];
        GameSummaryDto summary = new("g", "chaturaji-2027", 4, [1, 3], players, 9) { DecidingSeat = 2 };

        // Act
        GameSummaryDto? arrived = RoundTrip(summary);

        // Assert
        Assert.Equivalent(summary, arrived, strict: true);
    }

    [Fact]
    public void Replies_WhenSentAsJson_ArriveUnchanged()
    {
        // Arrange
        GameCreatedDto created = new("g");
        SeatClaimedDto claimed = new("token");

        // Act
        (GameCreatedDto?, SeatClaimedDto?) arrived = (RoundTrip(created), RoundTrip(claimed));

        // Assert
        Assert.Equal((created, claimed), arrived);
    }

    [Fact]
    public void Players_WhenSentAsJson_ArriveUnchanged()
    {
        // Arrange
        SignedInDto signedIn = new("token", "Ada");
        PlayerDto player = new("p", "Ada", ["GitHub"])
        {
            Preferences = ImmutableSortedDictionary<string, string>.Empty.Add("zaturnava.theme", "light"),
        };
        PreferRequest preferring = new("zaturnava.theme", "light");

        // Act
        (SignedInDto?, PlayerDto?, PreferRequest?) arrived =
            (RoundTrip(signedIn), RoundTrip(player), RoundTrip(preferring));

        // Assert
        Assert.Equal((signedIn, player, preferring), arrived);
    }

    [Theory]
    [InlineData(null, "Ada", null, "light", false)]
    [InlineData("q", "Ada", null, "light", false)]
    [InlineData("p", "Bea", null, "light", false)]
    [InlineData("p", "Ada", "GitHub", "light", false)]
    [InlineData("p", "Ada", null, "dark", false)]
    [InlineData("p", "Ada", null, null, false)]
    [InlineData("p", "Ada", null, "light", true)]
    [InlineData("p", "Ada", "", "light", true)]
    public void Equals_WhenComparedWithAnotherPlayer_IsWhetherTheyAreTheSameInEveryWay(
        string? id,
        string name,
        string? service,
        string? theme,
        bool expected
    )
    {
        // Arrange
        PlayerDto player = new("p", "Ada", service == "" ? [] : null) { Preferences = Kept("light") };
        PlayerDto? other = id is null
            ? null
            : new(id, name, service is { Length: > 0 } ? [service] : null) { Preferences = Kept(theme) };

        // Act
        bool isEqual = player.Equals(other);

        // Assert
        Assert.Equal((expected, true), (isEqual, player.GetHashCode() == new PlayerDto("p", "Ada").GetHashCode()));
    }

    private static ImmutableSortedDictionary<string, string> Kept(string? theme) =>
        theme is null
            ? ImmutableSortedDictionary<string, string>.Empty
            : ImmutableSortedDictionary<string, string>.Empty.Add("theme", theme);

    private static T? RoundTrip<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, Wire), Wire);
}
