using System.Collections.Immutable;
using System.Globalization;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web;

/// <summary>
/// How the bots of a game were chosen, for it to be played again with bots chosen anew the same way (the user's report
/// of 2026-12-01, #450: "Play again should shuffle the bots if the game was not configured to have specific bots in
/// specific seats"): a quick game's, as hard as <see cref="Quick"/>; else each seat's by the name of the strength it
/// was played at (<see cref="Strengths"/>), or none, for a bot picked by name, or a person.
/// </summary>
internal sealed record BotPicks(Difficulty? Quick, ImmutableList<string?> Strengths)
{
    private const string QuickPrefix = "quick:";
    private const string SeatsPrefix = "seats:";
    private const string RatedOnly = ";rated";
    private const string ByRating = ";by-rating";

    /// <summary>How bots whose ratings are unknown or unconfirmed are seated: as medium, unless chosen.</summary>
    public UnconfirmedBots Unconfirmed { get; init; }

    /// <summary>A quick game's, as hard as <paramref name="difficulty"/>.</summary>
    public static BotPicks OfQuick(Difficulty difficulty) => new(difficulty, []);

    /// <summary>A game set up seat by seat: the strength of each seat whose bot was left to chance.</summary>
    public static BotPicks OfSeats(IEnumerable<SeatChoice> seats) =>
        new(null, [.. seats.Select(seat => seat.Bot is null ? seat.Strength?.Name : null)]);

    /// <summary>Whether any seat's bot was left to chance.</summary>
    public bool IsAny => this.Quick is not null || this.Strengths.Any(strength => strength is not null);

    /// <summary>
    /// As the browser keeps it: "quick:2", or "seats:,Hard,,Easy"; ";rated" after it, if bots whose ratings are
    /// unknown or unconfirmed are left out, or ";by-rating", if they are seated by their unconfirmed ratings.
    /// </summary>
    public string Text =>
        (this.Quick is { } difficulty
            ? QuickPrefix + ((int)difficulty).ToString(CultureInfo.InvariantCulture)
            : SeatsPrefix + string.Join(',', this.Strengths.Select(strength => strength ?? string.Empty)))
        + this.Unconfirmed switch
        {
            UnconfirmedBots.LeftOut => RatedOnly,
            UnconfirmedBots.ByRating => ByRating,
            _ => string.Empty,
        };

    /// <summary>The picks <paramref name="text"/> keeps; none, if it keeps none, or none that can be read.</summary>
    public static BotPicks? Parse(string? text)
    {
        string kept = text ?? string.Empty;
        UnconfirmedBots unconfirmed = kept.EndsWith(RatedOnly, StringComparison.Ordinal) ? UnconfirmedBots.LeftOut
            : kept.EndsWith(ByRating, StringComparison.Ordinal) ? UnconfirmedBots.ByRating
            : UnconfirmedBots.AsMedium;
        string picked = unconfirmed switch
        {
            UnconfirmedBots.LeftOut => kept[..^RatedOnly.Length],
            UnconfirmedBots.ByRating => kept[..^ByRating.Length],
            _ => kept,
        };
        BotPicks? picks = picked switch
        {
            var quick when quick.StartsWith(QuickPrefix, StringComparison.Ordinal)
                && int.TryParse(quick[QuickPrefix.Length..], CultureInfo.InvariantCulture, out int number)
                && Enum.IsDefined((Difficulty)number) => OfQuick((Difficulty)number),
            var seats when seats.StartsWith(SeatsPrefix, StringComparison.Ordinal) => new BotPicks(
                null,
                [.. seats[SeatsPrefix.Length..].Split(',').Select(strength => strength.Length == 0 ? null : strength)]
            ),
            _ => null,
        };
        return picks is null ? null : picks with { Unconfirmed = unconfirmed };
    }

    /// <summary>
    /// The bots to play <paramref name="ruleset"/> again: a quick game's chosen anew as hard as before, the player at
    /// <paramref name="person"/>; each seat's left to chance chosen anew from its strength, as it stands now on
    /// <paramref name="board"/>; and those picked by name, or whose strength is offered no more, as they were
    /// (<paramref name="before"/>).
    /// </summary>
    public ImmutableList<string?> Bots(
        CatalogDto catalog,
        RulesetDto ruleset,
        BoardSizeDto? board,
        bool areArmiesAlike,
        ImmutableList<string?> before,
        int person
    )
    {
        if (this.Quick is { } difficulty)
        {
            return person >= 0
                ? GameStarter.QuickSeats(catalog, ruleset, difficulty, person, this.Unconfirmed)
                : before;
        }

        ImmutableList<Strength> strengths = GameStarter.Offered(
            GameStarter.Strengths(
                catalog,
                GameStarter.RatedAs(catalog, ruleset.Id, board),
                areArmiesAlike,
                unconfirmed: this.Unconfirmed
            )
        );
        return GameStarter.ByStrength(
            before.Select((bot, seat) =>
                this.Strengths.ElementAtOrDefault(seat) is { } name
                && strengths.Find(offered => offered.Name == name) is { } strength
                    ? new SeatChoice(strength)
                    : new SeatChoice(null, bot)
            )
        );
    }
}
