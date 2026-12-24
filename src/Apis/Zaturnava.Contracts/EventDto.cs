using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// Something that happened, for people: the <see cref="Number"/>th thing in the game (from 0), of one of
/// the kinds below, done by <see cref="Seat"/> (for a turn passing, the seat it passes to), told as
/// <see cref="Text"/>. A move also names the cells it went <see cref="From"/> and <see cref="To"/>, so a client can
/// mark them; a promotion, a piece going home or one escaping, a capture in place (no <see cref="From"/>: nothing
/// moves) or a conversion, its cell as <see cref="To"/>; a face-off, the caller's cell as <see cref="From"/> and the
/// faced leader's as <see cref="To"/>, though neither moves. A piece escaping, captured or going home also names its
/// <see cref="Owner"/>, the seat whose army it is, and whether it <see cref="IsLeader"/>. A command or an empire ending
/// <see cref="IsOver"/>; its <see cref="Seat"/> is the commander, or the first of the rulers.
/// </summary>
public sealed record EventDto(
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
