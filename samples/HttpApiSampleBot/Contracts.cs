using System.Collections.Immutable;

namespace HttpApiSampleBot;

// The parts of the server's JSON this bot reads, and no more: a client need not model what it ignores. Names are
// camelCase on the wire; the serializer maps them (GameApi). The whole of the view is described at
// docs/bots/http-api.md#the-view, and as OpenAPI at {server}/openapi/v1.json, to generate a full client from.

/// <summary>One of the legal actions: sent back as it came, the server takes it.</summary>
internal sealed record GameAction(string Kind, ImmutableSortedDictionary<string, string> Arguments)
{
    /// <summary>What a page would print on its button; the server ignores it.</summary>
    public string? Label { get; init; }
}

internal sealed record Piece(int Id, string Kind, string Name, int Owner, int Cell);

internal sealed record Seat(int Id, string Name, int Team, int Score, string Controller);

internal sealed record Outcome(ImmutableList<int> Winners, string Ending, string Text);

/// <summary>The game as it stands, as <c>GET api/games/{id}</c> gives it.</summary>
internal sealed record GameView(
    string Id,
    int Version,
    int? DecidingSeat,
    ImmutableList<Piece> Pieces,
    ImmutableList<Seat> Seats,
    ImmutableList<GameAction> LegalActions,
    Outcome? Outcome
);

/// <summary>
/// A ruleset: what it calls each seat (Black, Yellow...), and each seat's team, by number: seats of one number are
/// allies.
/// </summary>
internal sealed record Ruleset(
    string Id,
    string Name,
    int SeatCount,
    ImmutableList<string> SeatNames,
    ImmutableList<int> SeatTeams
);

/// <summary>What the server hosts, as <c>GET api/catalog</c> gives it: here, only its rulesets.</summary>
internal sealed record Catalog(ImmutableList<Ruleset> Rulesets);

internal sealed record GameCreated(string GameId);

internal sealed record SeatClaimed(string Token);

/// <summary>A game to create; <see cref="IsDrafted"/>, its players draft their armies, in a game that may.</summary>
internal sealed record CreateGame(string RulesetId, ImmutableList<string?> Bots, bool IsDrafted = false);

internal sealed record ClaimSeat(string? Nickname, bool IsAi);

internal sealed record Advance(int Version);

/// <summary>A seat the bot is invited to take, as <c>GET api/players/me/invitations</c> lists it.</summary>
internal sealed record Invitation(string GameId, int Seat, string RulesetId);

/// <summary>A refusal, as the server words it: which (<see cref="Title"/>), and why.</summary>
internal sealed record Problem(string? Title, string? Detail);
