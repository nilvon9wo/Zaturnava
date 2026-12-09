using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Bots.Learning;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class BotRatingsTest
{
    [Fact]
    public void Rated_WhenAsked_RatesEveryBotAtChaturaji2027WithRandomAt1000()
    {
        // Arrange - nothing beyond the ratings kept

        // Act
        ImmutableDictionary<string, int> rated = BotRatings.Rated["chaturaji-2027"];

        // Assert
        Assert.Equal(
            ("argus,athena,echo,icarus,midas,morpheus,phaethon,random,sage,solomon,tactician,tantalus", 1000),
            (string.Join(",", rated.Keys.Order(StringComparer.Ordinal)), rated[RandomBot.BotId])
        );
    }

    [Fact]
    public void Rated_WhenAsked_RatesAthenaOnlyWhereSheHasANetwork()
    {
        // Arrange - her medium and large ratings, shipped 2026-11-05 before she had networks, were Sage's play under
        // her name (the user, 2026-12-06: "why is she rated for all sizes if she only plays the small size?")
        string networks = string.Join(",", ValueNetworks.Learned.Keys.Order(StringComparer.Ordinal));

        // Act
        string rated = string.Join(
            ",",
            BotRatings.Rated.Where(ruleset => ruleset.Value.ContainsKey("athena"))
                .Select(ruleset => ruleset.Key)
                .Order(StringComparer.Ordinal)
        );

        // Assert
        Assert.Equal(networks, rated);
    }
}
