using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Bots.Learning;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class BotRatingsTest
{
    [Fact]
    public void Rated_WhenAsked_RatesEveryBotExpectedAtChaturaji2027WithRandomAt1000()
    {
        // Arrange - the bots expected to be rated; others newly rated (by the rating job) may be too (the user,
        // 2026-12-19: tests need only know "bots we expect to be rated are rated"; a wrong rating is a backlog item,
        // not a blocker)
        ImmutableList<string> expected =
        [
            "argus", "athena", "croesus", "echo", "epimetheus", "icarus", "midas", "morpheus", "narcissus", "phaethon",
            "pythia", "random", "sage", "solomon", "tactician", "tantalus",
        ];

        // Act
        ImmutableDictionary<string, int> rated = BotRatings.Rated["chaturaji-2027"];

        // Assert
        Assert.Equal(
            (string.Empty, 1000),
            (string.Join(",", expected.Where(bot => !rated.ContainsKey(bot))), rated[RandomBot.BotId])
        );
    }

    [Fact]
    public void Rated_WhenAsked_RatesAthenaOnlyWhereSheHasANetwork()
    {
        // Arrange - her medium and large ratings, shipped 2026-11-05 before she had networks, were Sage's play under
        // her name (the user, 2026-12-06: "why is she rated for all sizes if she only plays the small size?")
        // (a network shipped by the background run is rated only once its tournament has played it)
        ImmutableHashSet<string> networks = [.. ValueNetworks.Learned.Keys];

        // Act
        string elsewhere = string.Join(
            ",",
            BotRatings.Rated.Where(ruleset => ruleset.Value.ContainsKey("athena") && !networks.Contains(ruleset.Key))
                .Select(ruleset => ruleset.Key)
                .Order(StringComparer.Ordinal)
        );

        // Assert
        Assert.Equal(string.Empty, elsewhere);
    }
}
