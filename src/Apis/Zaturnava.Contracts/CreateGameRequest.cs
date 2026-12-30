using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A new game: its ruleset, and for each seat in order, the bot that plays it, or null to leave it
/// open for a person to claim. Both are required: a request without them is refused as it is read.
/// </summary>
public sealed record CreateGameRequest([Required] string RulesetId, [Required] ImmutableList<string?> Bots)
{
    /// <summary>The scenario to start from (<see cref="CatalogDto.Scenarios"/>); null to start a new game.</summary>
    public string? Scenario { get; init; }

    /// <summary>
    /// The game this one is played again after, if any: the new game is at the same table, so what was said there
    /// goes on.
    /// </summary>
    public string? Continuing { get; init; }

    /// <summary>
    /// For a game whose armies are dealt (<see cref="RulesetDto.IsDealt"/>): every seat the same army, laid out alike
    /// in its own kingdom; each its own, unless asked.
    /// </summary>
    public bool AreArmiesAlike { get; init; }

    /// <summary>
    /// For a game whose armies are dealt: the game whose armies, as they were dealt, this one is dealt again (played
    /// again with the same armies); null to deal anew.
    /// </summary>
    public string? ArmiesOf { get; init; }

    /// <summary>
    /// For a game whose players may draft their own armies (<see cref="RulesetDto.IsDraftable"/>): whether they do, in
    /// turn, before play begins, rather than be dealt them. Dealt, unless asked.
    /// </summary>
    public bool IsDrafted { get; init; }

    /// <summary>
    /// What each seat's army has to spend, one value for everyone, drafted or dealt at random; the ruleset's own
    /// (<see cref="RulesetDto.DraftBudget"/>), if null.
    /// </summary>
    [Range(1, 100_000)]
    public int? DraftBudget { get; init; }

    /// <summary>
    /// For armies dealt, not drafted, whose game has a budget (<see cref="RulesetDto.DraftBudget"/>): how each uses
    /// what its pieces leave once its kingdom is full: dealt for more powerful pieces or for more diverse armies.
    /// <c>stronger</c>: all of it on dearer pieces and lifts, any piece traded up; <c>diverse</c>: up to
    /// <see cref="MostStartingPoints"/> starts as its score, and only the rest buys dearer pieces and lifts, never the
    /// last piece of a kind traded up, so that cheaper pieces and every kind stay; <c>random</c>: one of those two at
    /// random, the same for every army;
    /// <c>random-each</c>: one at random for each army; <c>surprise</c>: any of the four at random. Null, for
    /// <c>diverse</c>.
    /// </summary>
    [RegularExpression("^(stronger|diverse|random|random-each|surprise)$")]
    public string? Surplus { get; init; }

    /// <summary>
    /// For armies dealt diverse (<see cref="Surplus"/>): the most points each starts with as its score, before the
    /// rest buys dearer pieces and lifts. Null, for the ruleset's recommended
    /// (<see cref="RulesetDto.RecommendedStartingPoints"/>).
    /// </summary>
    [Range(0, 100_000)]
    public int? MostStartingPoints { get; init; }

    /// <summary>
    /// For armies drafted: the seat that alone drafts, one army that every seat then has alike (the game's creator's,
    /// as the lobby asks it); null, for each seat to draft its own.
    /// </summary>
    [Range(0, 25)]
    public int? Drafter { get; init; }

    /// <summary>
    /// For armies each seat drafts its own: whether in secret, no one shown another team's palace, throne, pieces or
    /// points left until every army is drafted (<see cref="GameViewDto.IsDraftSecret"/>).
    /// </summary>
    public bool IsDraftSecret { get; init; }

    /// <summary>
    /// For armies drafted in secret: whether from allies too, each seat shown no army but its own until every army is
    /// drafted (<see cref="GameViewDto.IsDraftHiddenFromAllies"/>); else allies see each other's.
    /// </summary>
    public bool IsDraftHiddenFromAllies { get; init; }

    /// <summary>
    /// For a game whose creator may set its board's size (<see cref="RulesetDto.SizableBoard"/>), and whose armies are
    /// dealt: the size they set; null, for the ruleset's own.
    /// </summary>
    public BoardSizeDto? Board { get; init; }

    /// <summary>
    /// For a game whose creator may say so (<see cref="RulesetDto.MayPromoteAtSide"/>), and whose armies are dealt:
    /// whether pieces promoted at the far edge are promoted at the edge to their right too, as their army faces
    /// (<see cref="GameViewDto.PromotesAtSide"/>). Not, unless asked.
    /// </summary>
    public bool PromotesAtSide { get; init; }

    /// <summary>
    /// Whether the seats left open are only for players signed in: a guest may not take one
    /// (<see cref="GameSummaryDto.IsForPlayers"/>). Open to anyone, unless asked.
    /// </summary>
    public bool IsForPlayers { get; init; }

    /// <summary>
    /// For a game that rolls dice (<see cref="RulesetDto.HasDice"/>), not from a scenario: whether it is played without
    /// them, a pure abstract strategy game (<see cref="GameViewDto.AreDiceOff"/>). With dice, unless asked.
    /// </summary>
    public bool AreDiceOff { get; init; }

    /// <summary>
    /// For a game whose creator may set it (<see cref="RulesetDto.IdleRounds"/>), not from a scenario: how many rounds
    /// in a row no one may move before the game ends on points, at least 1 (<see cref="GameViewDto.IdleRounds"/>).
    /// Null, for the server's own.
    /// </summary>
    public int? IdleRounds { get; init; }

    /// <summary>
    /// For a game played without dice (<see cref="AreDiceOff"/>): the seat, from 0, that opens it. Null, for one the
    /// server draws at random.
    /// </summary>
    public int? Opener { get; init; }

    /// <summary>
    /// Not from a scenario: whether a team with no leader left on the board has lost, at once
    /// (<see cref="GameViewDto.IsLostWithoutLeaders"/>). Not, unless asked.
    /// </summary>
    public bool IsLostWithoutLeaders { get; init; }

    /// <summary>
    /// Not from a scenario: how many seconds each player, anonymous or signed in, may be idle deciding before their
    /// turn passes, from <see cref="LeastIdleSeconds"/> to <see cref="MostIdleSeconds"/>
    /// (<see cref="GameViewDto.IdleSeconds"/>). Null, to wait on them as every game does.
    /// </summary>
    public int? IdleSeconds { get; init; }

    /// <summary>The fewest seconds a player may be let idle (<see cref="IdleSeconds"/>).</summary>
    public const int LeastIdleSeconds = 10;

    /// <summary>The most seconds a player may be let idle (<see cref="IdleSeconds"/>): a day.</summary>
    public const int MostIdleSeconds = 24 * 60 * 60;

    /// <summary>
    /// Not from a scenario: how many seconds each bot, the server's or an AI over the API, has for each decision, from
    /// <see cref="LeastBotSeconds"/> to <see cref="MostBotSeconds"/> (<see cref="GameViewDto.BotSeconds"/>). Null, for
    /// <see cref="DefaultBotSeconds"/>. A server bot out of time passes, if it may; an AI's turn passes.
    /// </summary>
    public int? BotSeconds { get; init; }

    /// <summary>The seconds a bot has for each decision unless the game's creator says otherwise.</summary>
    public const int DefaultBotSeconds = 30;

    /// <summary>The fewest seconds a bot may be given for each decision (<see cref="BotSeconds"/>).</summary>
    public const int LeastBotSeconds = 1;

    /// <summary>
    /// The most seconds a bot may be given for each decision (<see cref="BotSeconds"/>): a minute (the user,
    /// 2026-12-30: "some reasonable maximum, maybe 1 minutes, so nobody sets that to something crazy like 3 days").
    /// </summary>
    public const int MostBotSeconds = 60;

    /// <summary>
    /// For a game whose armies have start rows (<see cref="RulesetDto.StartRows"/>), not from a scenario: how many of
    /// each army's rows, from its back rank, are its start rows, from <see cref="LeastStartRows"/> to
    /// <see cref="MostStartRows"/> (<see cref="GameViewDto.StartRows"/>). Null, for the ruleset's own.
    /// </summary>
    public int? StartRows { get; init; }

    /// <summary>The fewest of an army's rows that may be its start rows (<see cref="StartRows"/>).</summary>
    public const int LeastStartRows = 1;

    /// <summary>The most of an army's rows that may be its start rows (<see cref="StartRows"/>).</summary>
    public const int MostStartRows = 6;

    /// <summary>
    /// For a game with leader face-offs (<see cref="RulesetDto.HasFaceOff"/>), not from a scenario: how many seconds it
    /// pauses when a person first may call one, from <see cref="LeastFaceOffPause"/> to <see cref="MostFaceOffPause"/>
    /// (<see cref="GameViewDto.FaceOffPause"/>), so that they see it before anything else happens. Null, for no pause.
    /// </summary>
    public int? FaceOffPause { get; init; }

    /// <summary>The fewest seconds a game may pause for a face-off (<see cref="FaceOffPause"/>).</summary>
    public const int LeastFaceOffPause = 5;

    /// <summary>The most seconds a game may pause for a face-off (<see cref="FaceOffPause"/>).</summary>
    public const int MostFaceOffPause = 120;

    /// <summary>
    /// For a game whose creator may choose some of its terrain (<see cref="RulesetDto.TerrainAxes"/>), and whose armies
    /// are dealt: the bits of the terrain's number they chose, each axis's <see cref="TerrainAxisDto.Mask"/> they set;
    /// 0, for all of it dealt at random.
    /// </summary>
    public int TerrainMask { get; init; }

    /// <summary>How they set the bits of <see cref="TerrainMask"/>: the options' values, together.</summary>
    public int TerrainValue { get; init; }
}
