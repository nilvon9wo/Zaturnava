using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Ports;

namespace Net.NowhereAtAll.Zaturnava.Server.Endpoints;

/// <summary>
/// Every pairing of bots the server had play each other to rate them, and how each went: so that the ratings fitted
/// locally count the games the server played too (<c>scripts/rate-bots.py --server-matchups</c>), not only those
/// played locally (the user, 2026-12-31: "we shouldn't clobber the calculations we've already made towards ratings
/// but somehow integrate our local calculations in -- if that's possible without causing another abusive load on
/// their servers"). One read of what was kept; nothing is played.
/// </summary>
internal static class BotMatchupEndpoints
{
    public const string Route = "api/bot-matchups";

    public static IEndpointRouteBuilder MapBotMatchups(this IEndpointRouteBuilder routes)
    {
        _ = routes.MapGet(Route, Read);
        return routes;
    }

    private static async Task<ImmutableList<BotMatchupDto>> Read(
        IBotMatchupPersisting matchups,
        CancellationToken cancellationToken
    ) =>
    [
        .. (await matchups.Matchups(cancellationToken))
            .Select(each => new BotMatchupDto(each.Ruleset, each.First, each.Second, each.Won, each.Lost, each.Drawn)),
    ];
}

/// <summary>
/// Two bots at a ruleset, the first the lesser id (ordinal), and the games the first won, lost and drew against the
/// second.
/// </summary>
internal sealed record BotMatchupDto(string Ruleset, string First, string Second, int Won, int Lost, int Drawn);
