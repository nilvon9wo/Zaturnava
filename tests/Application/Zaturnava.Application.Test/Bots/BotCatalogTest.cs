using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Bots;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Bots;

public sealed class BotCatalogTest
{
    private readonly BotCatalog _catalog = new([new NamedBot("zebra"), new NamedBot("aardvark")]);

    [Fact]
    public void Bots_WhenListed_AreInOrderOfId()
    {
        // Arrange - nothing beyond the catalog

        // Act
        ImmutableList<BotProfile> bots = this._catalog.Bots;

        // Assert
        Assert.Equal(["aardvark", "zebra"], bots.Select(bot => bot.Id));
    }

    [Fact]
    public void Find_WhenTheBotIsKnown_FindsIt()
    {
        // Arrange - nothing beyond the catalog

        // Act
        IDeciding bot = this._catalog.Find("zebra");

        // Assert
        Assert.Equal("zebra", ((NamedBot)bot).Profile.Id);
    }

    [Fact]
    public void Find_WhenTheBotIsUnknown_ThrowsUnknownBotException()
    {
        // Arrange - nothing beyond the catalog

        // Act
        UnknownBotException exception = Assert.Throws<UnknownBotException>(() => this._catalog.Find("genius"));

        // Assert
        Assert.Equal("There is no 'genius' bot.", exception.Message);
    }

    [Fact]
    public void Bots_WhenRated_SayTheGradeEachIsOfferedAtByItsRatingThere()
    {
        // Arrange - the reference bot at 1800 at each; at chess, the zebra far above the hard mark, the aardvark 300
        // below the reference; at go, the zebra on the hard mark, 200 Elo above, one performance deviation in TrueSkill
        BotCatalog catalog = new(
            [new NamedBot("zebra"), new NamedBot("aardvark")],
            ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty
                .Add(
                    "chess",
                    ImmutableDictionary<string, int>.Empty
                        .Add(BotGrading.ReferenceBot, 1800)
                        .Add("zebra", 3000)
                        .Add("aardvark", 1500)
                )
                .Add("go", ImmutableDictionary<string, int>.Empty.Add(BotGrading.ReferenceBot, 1800).Add("zebra", 2000))
        );

        // Act
        ImmutableList<BotProfile> bots = catalog.Bots;

        // Assert
        Assert.Equal(
            "aardvark chess Easy; zebra chess Hard, go Hard",
            string.Join(
                "; ",
                bots.Select(bot =>
                    $"{bot.Id} "
                    + string.Join(
                        ", ",
                        bot.Graded.OrderBy(graded => graded.Key, StringComparer.Ordinal)
                            .Select(graded => $"{graded.Key} {graded.Value}")
                    )
                )
            )
        );
    }

    [Fact]
    public void Bots_WhenOneIsRatedOnTheServerAlone_SayItsRatingIsUnconfirmedAndItMovesNoOthersGrade()
    {
        // Arrange - at chess, the zebra shipped at 2600; the aardvark rated on the server alone, far above it (the
        // user, 2026-12-04: "indicate ... when a rating is speculative, subject to confirmation")
        BotCatalog catalog = new(
            [new NamedBot("zebra"), new NamedBot("aardvark")],
            ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty
                .Add(
                    "chess",
                    ImmutableDictionary<string, int>.Empty.Add(BotGrading.ReferenceBot, 1800).Add("zebra", 2600)
                )
        );

        // Act
        catalog.Rate("chess", ImmutableDictionary<string, int>.Empty.Add("aardvark", 3000));

        // Assert - the zebra still hard, as its own rating alone says
        BotProfile aardvark = catalog.Bots[0];
        BotProfile zebra = catalog.Bots[1];
        Assert.Equal(
            ("chess", "", BotGrade.Hard, BotGrade.Hard),
            (
                string.Join(",", aardvark.Unconfirmed),
                string.Join(",", zebra.Unconfirmed),
                aardvark.GradeAt("chess"),
                zebra.GradeAt("chess")
            )
        );
    }

    [Fact]
    public void Bots_WhenAShippedBotsPlayHasDrifted_SayItsRatingThereIsUnconfirmedAndKeepIt()
    {
        // Arrange - the zebra shipped at chess and go, its play at chess drifted from its rating there (the user,
        // 2026-12-10: "we need to handle the drift between rating we've confirmed locally verse how the bots are
        // actually performing in play"); the aardvark shipped at chess
        BotCatalog catalog = new(
            [new NamedBot("zebra"), new NamedBot("aardvark")],
            ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty
                .Add(
                    "chess",
                    ImmutableDictionary<string, int>.Empty
                        .Add(BotGrading.ReferenceBot, 1800)
                        .Add("zebra", 2600)
                        .Add("aardvark", 2500)
                )
                .Add("go", ImmutableDictionary<string, int>.Empty.Add("zebra", 1500))
        );

        // Act
        catalog.Drifted(ImmutableDictionary<string, ImmutableHashSet<string>>.Empty.Add("chess", ["zebra"]));

        // Assert - the aardvark hard by its own rating
        BotProfile aardvark = catalog.Bots[0];
        BotProfile zebra = catalog.Bots[1];
        Assert.Equal(
            ("", "chess", 2600, BotGrade.Hard),
            (
                string.Join(",", aardvark.Unconfirmed),
                string.Join(",", zebra.Unconfirmed),
                zebra.Ratings["chess"],
                aardvark.GradeAt("chess")
            )
        );
    }

    [Fact]
    public void Bots_WhenRated_SayHowStronglyEachPlaysEachRuleset()
    {
        // Arrange - the zebra rated at two rulesets, the aardvark at one
        BotCatalog catalog = new(
            [new NamedBot("zebra"), new NamedBot("aardvark")],
            ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty
                .Add("chess", ImmutableDictionary<string, int>.Empty.Add("zebra", 1200).Add("aardvark", 900))
                .Add("go", ImmutableDictionary<string, int>.Empty.Add("zebra", 1500))
        );

        // Act
        ImmutableList<BotProfile> bots = catalog.Bots;

        // Assert
        Assert.Equal(
            ("chess=900", "chess=1200,go=1500"),
            (Ratings(bots[0]), Ratings(bots[1]))
        );
    }

    [Theory]
    [InlineData("zebra", true)]
    [InlineData("genius", false)]
    public void Knows_WhenAskedOfABotOrNone_SaysWhatTheBotSays(string botId, bool expected)
    {
        // Arrange - the catalog's bots know every game

        // Act
        bool knows = this._catalog.Knows(botId, new RollingRules(4));

        // Assert
        Assert.Equal(expected, knows);
    }

    [Fact]
    public void Knows_WhenTheLocatorSaysNoOther_IsTrueOfEveryBot()
    {
        // Arrange
        SilentLocator locator = new();

        // Act
        bool knows = KnowsOf(locator, "anyone");

        // Assert
        Assert.True(knows);
    }

    private static bool KnowsOf<TLocating>(TLocating locator, string botId)
        where TLocating : IBotLocating =>
        locator.Knows(botId, new RollingRules(4));

    private static string Ratings(BotProfile bot) =>
        string.Join(
            ",",
            bot.Ratings
                .OrderBy(rating => rating.Key, StringComparer.Ordinal)
                .Select(rating => $"{rating.Key}={rating.Value}")
        );
}

/// <summary>A locator of no bots, that says nothing of what they know.</summary>
file sealed class SilentLocator : IBotLocating
{
    public ImmutableList<BotProfile> Bots => [];

    public IDeciding Find([Required] string botId) => throw new UnknownBotException(botId);
}

/// <summary>A bot known only by its id; it never decides.</summary>
file sealed class NamedBot(string id) : IBotPlaying
{
    public BotProfile Profile { get; } = new(id, id, id, UsesAi: false);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
