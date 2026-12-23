using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// An action as plain data: a kind and named arguments. Clients echo back one of a game's legal
/// actions; they never need to know what its kind means. Both are required (no arguments is an
/// empty dictionary). A legal action the server can say more about than its kind carries a
/// <see cref="Label"/> for its button; one chosen in two steps, as an escape is, also a <see cref="Choice"/>.
/// The server ignores both on the way back, and an action without one is sent without it.
/// </summary>
public sealed record ActionDto(
    [Required] string Kind,
    [Required] ImmutableSortedDictionary<string, string> Arguments
)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Label { get; init; }

    /// <summary>
    /// What the actions alike but for their <see cref="ActionArguments.Home"/> are chosen by first, once for them
    /// all ("Escape Black's Boat, held by Yellow"); the cell then chooses among them.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Choice { get; init; }

    /// <summary>
    /// The piece the action brings onto the board, an escaping prisoner or a piece hired, for a client to show it
    /// as a piece rather than in words; none, for any other action.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PrisonerDto? Coming { get; init; }

    /// <summary>
    /// Another piece the move takes along, as castling takes the Rook, for a client to show where it goes too; none,
    /// for any other action.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PartnerMoveDto? Partner { get; init; }

    /// <summary>
    /// Sent with a roll, in a game started from a scenario on a development server only: the faces its dice are to
    /// come up as, each null to be rolled (<see cref="GameViewDto.Scenario"/>). The server refuses them anywhere
    /// else.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableList<int?>? Faked { get; init; }

    /// <summary>
    /// Sent with an action, optionally: the game's version (<see cref="GameViewDto.Version"/>) the action was chosen
    /// in. It changes nothing about whether the action is taken, which is always judged against the game as it is now;
    /// if the action is refused and the game has moved on since, the refusal says so (<see
    /// cref="ActionRefusalReasons.Stale"/>), so that a client knows its view is out of date (issue 769).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Version { get; init; }
}
