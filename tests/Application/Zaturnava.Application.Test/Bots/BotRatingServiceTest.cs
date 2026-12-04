using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Bots;
using Net.NowhereAtAll.Zaturnava.Application.Rulesets;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;
using Net.NowhereAtAll.Zaturnava.Application.Test.Players;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Persistence.InMemory;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Bots;

public sealed class BotRatingServiceTest
{
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);

    private readonly InMemoryBotMatchupStore _matchups = new();
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Black won", 0, 1, 0, 0)]
    [InlineData("Black won", 1, 0, 1, 0)]
    [InlineData("drawn", 0, 0, 0, 1)]
    [InlineData("Black ahead on points", 0, 1, 0, 0)]
    [InlineData("Yellow ahead on points", 0, 0, 1, 0)]
    [InlineData("level on points", 0, 0, 0, 1)]
    public async Task PlayNext_WhenThePairingHasPlayedSoMany_SeatsTheFirstBotByTurnsAndKeepsHowItWent(
        string how,
        int played,
        int won,
        int lost,
        int drawn
    )
    {
        // Arrange - a and b, the first at Black's side in the first game and Yellow's in the second
        if (played > 0)
        {
            await this.Keep(new BotMatchup(EndedRules.RulesetId, "a", "b") { Drawn = played });
        }

        GameState ended = how switch
        {
            "Black won" => EndedRules.State([Black]),
            "drawn" => EndedRules.State([]),
            _ => EndedRules.State([]) with
            {
                Outcome = null,
                Scores = how switch
                {
                    "Black ahead on points" => ImmutableDictionary<SeatId, int>.Empty.Add(Black, 5).Add(Yellow, 3),
                    "Yellow ahead on points" => ImmutableDictionary<SeatId, int>.Empty.Add(Yellow, 2),
                    _ => [],
                },
            },
        };
        BotRatingService service = this.Service([new EndedRules(ended)], []);

        // Act
        BotMatchup game = await service.PlayNext(this._cancellation);

        // Assert
        Assert.Equal(
            (
                new BotMatchup(EndedRules.RulesetId, "a", "b") { Won = won, Lost = lost, Drawn = drawn },
                played + 1
            ),
            (game, Assert.Single(await this._matchups.Matchups(this._cancellation)).Played)
        );
    }

    [Fact]
    public async Task PlayNextAndApply_WhenABotDoesNotPlayARuleset_NeverPairOrRateItThere()
    {
        // Arrange - c plays only other (as Musashi, who plays only Grand Legions, was rated at Chaturaji 2027); a and b
        // have played enough at the ended ruleset, c not at all; a, the anchor, alone shipped
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "a", "b") { Won = 1, Lost = 1 });
        BotCatalog bots = new(
            [
                new FirstChoiceBot("a"),
                new FirstChoiceBot("b"),
                new FirstChoiceBot("c", ["other"]),
            ],
            []
        );
        BotRatingService service = this.Service(
            [new EndedRules(EndedRules.State([])), new EndedRules(EndedRules.State([]), "other")],
            bots
        );

        // Act
        ImmutableList<BotMatchup> played =
        [
            await service.PlayNext(this._cancellation),
            await service.PlayNext(this._cancellation),
            await service.PlayNext(this._cancellation),
            await service.PlayNext(this._cancellation),
        ];
        _ = await service.Apply(this._cancellation);

        // Assert - the ended ruleset's pairing of a and b, and other's three, but none of c at the ended ruleset
        Assert.Equal(
            (false, false),
            (
                played.Any(game => game.Ruleset == EndedRules.RulesetId && (game.First == "c" || game.Second == "c")),
                bots.Bots.Single(bot => bot.Id == "c").Ratings.ContainsKey(EndedRules.RulesetId)
            )
        );
    }

    [Fact]
    public async Task PlayNextAndApply_WhenARulesetsBoardIsSetByItsCreator_NeitherPlaysNorRatesAtIt()
    {
        // Arrange - "custom", its board set by its creator, rated as the fixed size nearest it (Random was rated at
        // Grand Legions' custom size, 2026-12-04)
        BotCatalog bots = new([new FirstChoiceBot("a"), new FirstChoiceBot("b")], []);
        BotRatingService service = this.Service(
            [
                new EndedRules(EndedRules.State([])),
                new EndedRules(EndedRules.State([]), "custom") { SizableBoard = new BoardSize(8, 8, 2, 2) },
            ],
            bots
        );

        // Act
        ImmutableList<BotMatchup> played =
        [
            await service.PlayNext(this._cancellation),
            await service.PlayNext(this._cancellation),
        ];
        ImmutableList<string> rated = await service.Apply(this._cancellation);

        // Assert
        Assert.Equal(
            ("ended,ended", "ended"),
            (string.Join(",", played.Select(game => game.Ruleset)), string.Join(",", rated))
        );
    }

    [Fact]
    public async Task PlayNext_WhenOneRulesetsPairingHasPlayedMore_PlaysTheOtherRulesetsNext()
    {
        // Arrange
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "a", "b") { Won = 1 });
        BotRatingService service = this.Service(
            [new EndedRules(EndedRules.State([Black])), new EndedRules(EndedRules.State([Black]), "other")],
            []
        );

        // Act
        BotMatchup game = await service.PlayNext(this._cancellation);

        // Assert
        Assert.Equal("other", game.Ruleset);
    }

    [Fact]
    public async Task Apply_WhenANewBotHasPlayedEachShippedBotEnough_RatesItAnewAgainstTheirRatingsAndKeepsTheirs()
    {
        // Arrange - c, not shipped rated, though rated by fewer games before, won 3 of 3 against a (1000) and 1 of 2
        // against b (1400); at other, 1 game only; a bot no longer offered played too
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "a", "c") { Lost = 3 });
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "b", "c") { Won = 1, Lost = 1 });
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "c", "gone") { Won = 9 });
        await this.Keep(new BotMatchup("other", "a", "c") { Won = 1 });
        ImmutableDictionary<string, int> shipped = ImmutableDictionary<string, int>.Empty.Add("a", 1000).Add("b", 1400);
        BotCatalog bots = Catalog(
            ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty
                .Add(EndedRules.RulesetId, shipped)
                .Add("other", shipped)
        );
        bots.Rate(EndedRules.RulesetId, ImmutableDictionary<string, int>.Empty.Add("c", 2000));
        BotRatingService service = this.Service(
            [new EndedRules(EndedRules.State([])), new EndedRules(EndedRules.State([]), "other")],
            bots
        );

        // Act
        ImmutableList<string> rated = await service.Apply(this._cancellation);

        // Assert
        Assert.Equal(
            (EndedRules.RulesetId, "a ended 1000, other 1000; b ended 1400, other 1400; c ended 1425"),
            (string.Join(",", rated), Listed(bots))
        );
    }

    [Theory]
    [InlineData(2, "a ended 1000; b ended 1207; c ended 1103")]
    [InlineData(0, "a ended 1000; b ; c ")]
    public async Task Apply_WhenOnlyTheAnchorIsShipped_RatesItAtTheAnchorsRatingAndFitsTheOthersTogetherOnceReady(
        int drawnByBAndC,
        string expected
    )
    {
        // Arrange - b won 3 of 3 against a, the anchor; c won 1 of 2 against a; b and c drew so many; none shipped
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "a", "b") { Lost = 3 });
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "a", "c") { Won = 1, Lost = 1 });
        if (drawnByBAndC > 0)
        {
            await this.Keep(new BotMatchup(EndedRules.RulesetId, "b", "c") { Drawn = drawnByBAndC });
        }

        BotCatalog bots = Catalog([]);
        BotRatingService service = this.Service([new EndedRules(EndedRules.State([]))], bots);

        // Act
        ImmutableList<string> rated = await service.Apply(this._cancellation);

        // Assert
        Assert.Equal((EndedRules.RulesetId, expected), (string.Join(",", rated), Listed(bots)));
    }

    [Fact]
    public async Task PlayNext_WhenANewBotHasARatedBotToPlay_PlaysThatBeforeAnyOtherPairing()
    {
        // Arrange - at the first ruleset, c is not rated and has played a once; b and c, both new at other, have not
        // played at all, nor have a and b, both rated
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "a", "c") { Won = 1 });
        BotRatingService service = this.Service(
            [new EndedRules(EndedRules.State([Black]), "other"), new EndedRules(EndedRules.State([Black]))],
            Catalog(
                ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty
                    .Add(EndedRules.RulesetId, ImmutableDictionary<string, int>.Empty.Add("b", 1200))
                    .Add("other", [])
            )
        );

        // Act
        BotMatchup game = await service.PlayNext(this._cancellation);

        // Assert - other's a and b, a new bot against the anchor, played fewer
        Assert.Equal(new BotMatchup("other", "a", "b"), game with { Won = 0, Lost = 0, Drawn = 0 });
    }

    [Fact]
    public async Task PlayNext_WhenTwoNewBotsHaveEachPlayedTheRatedButNotEachOther_PlaysThemNext()
    {
        // Arrange - b rated, a the anchor; c and d, new, have each played both once, but not each other (2026-11-25:
        // their games together order them, where beating the one and losing to the other rate them alike)
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "a", "c") { Lost = 1 });
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "b", "c") { Won = 1 });
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "a", "d") { Lost = 1 });
        await this.Keep(new BotMatchup(EndedRules.RulesetId, "b", "d") { Won = 1 });
        BotRatingService service = this.Service(
            [new EndedRules(EndedRules.State([Black]))],
            new BotCatalog(
                [new FirstChoiceBot("a"), new FirstChoiceBot("b"), new FirstChoiceBot("c"), new FirstChoiceBot("d")],
                ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty
                    .Add(EndedRules.RulesetId, ImmutableDictionary<string, int>.Empty.Add("b", 1200))
            )
        );

        // Act
        BotMatchup game = await service.PlayNext(this._cancellation);

        // Assert
        Assert.Equal(new BotMatchup(EndedRules.RulesetId, "c", "d"), game with { Won = 0, Lost = 0, Drawn = 0 });
    }

    private static string Listed(BotCatalog bots) =>
        string.Join(
            "; ",
            bots.Bots.Select(bot =>
                $"{bot.Id} " + string.Join(
                    ", ",
                    bot.Ratings.OrderBy(rating => rating.Key, StringComparer.Ordinal)
                        .Select(rating => $"{rating.Key} {rating.Value}")
                )
            )
        );

    private static BotCatalog Catalog(ImmutableDictionary<string, ImmutableDictionary<string, int>> ratings) =>
        new([new FirstChoiceBot("a"), new FirstChoiceBot("b"), new FirstChoiceBot("c")], ratings);

    private Task Keep(BotMatchup games) => this._matchups.Add(games, this._cancellation);

    private BotRatingService Service(
        ImmutableList<IRulesApplying> rules,
        ImmutableDictionary<string, ImmutableDictionary<string, int>> ratings
    ) =>
        this.Service(rules, new BotCatalog([new FirstChoiceBot("a"), new FirstChoiceBot("b")], ratings));

    private BotRatingService Service(ImmutableList<IRulesApplying> rules, BotCatalog bots) =>
        new(new RulesetCatalog(rules), bots, this._matchups, new LoadedDice(1), new BotRatingSettings("a"));
}
