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
            (
                "argus,athena,croesus,echo,epimetheus,icarus,midas,morpheus,narcissus,phaethon,pythia,random,sage,"
                    + "solomon,tactician,tantalus",
                1000
            ),
            (string.Join(",", rated.Keys.Order(StringComparer.Ordinal)), rated[RandomBot.BotId])
        );
    }

    [Fact]
    public void Rated_WhenAsked_RatesAthenaOnlyWhereSheHasANetwork()
    {
        // Arrange - her medium and large ratings, shipped 2026-11-05 before she had networks, were Sage's play under
        // her name (the user, 2026-12-06: "why is she rated for all sizes if she only plays the small size?")
        // (a network shipped by the overnight run is rated only once its tournament has played it)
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
