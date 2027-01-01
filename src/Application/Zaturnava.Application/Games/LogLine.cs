using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// Something that happened in a game, told for people (<see cref="GameTelling"/>): the <see cref="Number"/>th thing
/// in the game (from 0), of one of the kinds below, done by <see cref="Seat"/>, told as <see cref="Text"/>, with the
/// cells a client may mark, as the host's contracts carry it. Told once, as it happens, and saved with the game, so
/// that showing a game never replays it (the user, 2027-01-01: "we'll want to put some stuff in the logs or chat ...
/// everything else on the page shouldn't care how the score got to be what it is").
/// </summary>
public sealed record LogLine(
    int Number,
    string Kind,
    int Seat,
    string Text,
    int? From,
    int? To,
    int? Owner = null,
    bool IsLeader = false,
    bool IsOver = false
)
{
    public const string RolledOff = "rolled-off";
    public const string Rolled = "rolled";
    public const string Forfeited = "forfeited";
    public const string Moved = "moved";
    public const string Captured = "captured";
    public const string Bonus = "bonus";
    public const string Shared = "shared";
    public const string Promoted = "promoted";
    public const string Escaped = "escaped";
    public const string Ransom = "ransom";
    public const string Declined = "declined";
    public const string Ending = "ending";
    public const string Command = "command";
    public const string Empire = "empire";
    public const string Away = "away";
    public const string Passed = "passed";
    public const string Ended = "ended";

    /// <summary>A step of drafting an army: a palace placed, a throne set, a piece bought, an army done.</summary>
    public const string Drafted = "drafted";

    /// <summary>
    /// The kinds worth keeping in a short log: points scored, pieces brought back, who controls whose army,
    /// and how the game ended.
    /// </summary>
    public static readonly ImmutableHashSet<string> Highlights =
        [Captured, Bonus, Escaped, Promoted, Command, Empire, Ending, Ended];
}
