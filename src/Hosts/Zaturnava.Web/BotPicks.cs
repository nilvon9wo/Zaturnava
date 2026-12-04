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

    /// <summary>
    /// Whether bots not rated at the game are seated as medium (the user, 2026-12-04: "Include unrated bots as
    /// medium", by default).
    /// </summary>
    public bool AreUnratedMedium { get; init; } = true;

    /// <summary>A quick game's, as hard as <paramref name="difficulty"/>.</summary>
    public static BotPicks OfQuick(Difficulty difficulty) => new(difficulty, []);

    /// <summary>A game set up seat by seat: the strength of each seat whose bot was left to chance.</summary>
    public static BotPicks OfSeats(IEnumerable<SeatChoice> seats) =>
        new(null, [.. seats.Select(seat => seat.Bot is null ? seat.Strength?.Name : null)]);

    /// <summary>Whether any seat's bot was left to chance.</summary>
    public bool IsAny => this.Quick is not null || this.Strengths.Any(strength => strength is not null);

    /// <summary>
    /// As the browser keeps it: "quick:2", or "seats:,Hard,,Easy"; ";rated" after it, if bots not rated are left out.
    /// </summary>
    public string Text =>
        (this.Quick is { } difficulty
            ? QuickPrefix + ((int)difficulty).ToString(CultureInfo.InvariantCulture)
            : SeatsPrefix + string.Join(',', this.Strengths.Select(strength => strength ?? string.Empty)))
        + (this.AreUnratedMedium ? string.Empty : RatedOnly);

    /// <summary>The picks <paramref name="text"/> keeps; none, if it keeps none, or none that can be read.</summary>
    public static BotPicks? Parse(string? text)
    {
        string kept = text ?? string.Empty;
        bool isRatedOnly = kept.EndsWith(RatedOnly, StringComparison.Ordinal);
        BotPicks? picks = (isRatedOnly ? kept[..^RatedOnly.Length] : kept) switch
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
        return picks is null ? null : picks with { AreUnratedMedium = !isRatedOnly };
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
                ? GameStarter.QuickSeats(catalog, ruleset, difficulty, person, this.AreUnratedMedium)
                : before;
        }

        ImmutableList<Strength> strengths = GameStarter.Strengths(
            catalog,
            GameStarter.RatedAs(catalog, ruleset.Id, board),
            areArmiesAlike,
            areUnratedMedium: this.AreUnratedMedium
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
