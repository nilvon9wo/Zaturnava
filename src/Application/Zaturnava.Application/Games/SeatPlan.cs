using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Bots;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// How a new game's seat should start: open for a person, or played by the named bot; only for a player signed in to
/// claim or take over, if <see cref="IsForPlayers"/>.
/// </summary>
public sealed record SeatPlan(string? BotId)
{
    public static readonly SeatPlan Open = new((string?)null);

    /// <summary>
    /// The bot id that asks for any outside bot waiting for invitations, at random; one of the server's bots, if none
    /// is (the user's spec of 2026-12-09, point 6).
    /// </summary>
    public const string AnyOutsideBot = "outside";

    /// <summary>What begins the bot id that names one outside bot: then its player id.</summary>
    public const string OutsideBotPrefix = "outside:";

    /// <summary>The bot id naming the outside bot <paramref name="bot"/>.</summary>
    public static string OutsideBot(string bot) => OutsideBotPrefix + bot;

    /// <summary>Whether the plan asks for an outside bot, named or any.</summary>
    public bool IsOutside =>
        this.BotId is AnyOutsideBot || this.BotId?.StartsWith(OutsideBotPrefix, StringComparison.Ordinal) == true;

    /// <summary>The outside bot the plan names, if it names one.</summary>
    public string? NamedOutsideBot =>
        this.BotId?.StartsWith(OutsideBotPrefix, StringComparison.Ordinal) == true
            ? this.BotId[OutsideBotPrefix.Length..]
            : null;

    /// <summary>Whether the seat is only for a player signed in: no guest may claim it or take it over.</summary>
    public bool IsForPlayers { get; init; }

    /// <exception cref="UnknownBotException">There is no such bot.</exception>
    public SeatController ToController([Required] IBotLocating bots) =>
        this.BotId is { } botId
            ? BotSeatFor(bots, botId) with { IsForPlayers = this.IsForPlayers }
            : new OpenSeat { IsForPlayers = this.IsForPlayers };

    private static BotSeat BotSeatFor(IBotLocating bots, string botId)
    {
        _ = bots.Find(botId);
        return new BotSeat(botId);
    }
}
