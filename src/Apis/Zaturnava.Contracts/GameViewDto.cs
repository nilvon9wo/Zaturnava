using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A game as any client shows it: the board, the pieces, the seats, whose decision it is (null once
/// the game is over) and the seat it decides for if not its own, the actions it may take, the dice
/// rolled this turn and not used yet, the latest of what has happened, oldest first, and how the
/// game ended, once it has. While a ransom waits on its answer, <see cref="Offer"/> is it;
/// <see cref="MayOffer"/> says whether the deciding seat may offer one (an <c>offer</c> action, not
/// among the legal actions); and <see cref="SecondsLeft"/>, if its decision is timed, how long it
/// has left, after which anyone may advance the game to decide for it. <see cref="PromotionDue"/> is
/// the cell of a Pawn just come to the far edge, which the deciding seat promotes now or passes to
/// leave for later. <see cref="IsTurnOver"/> says that the deciding seat's turn is over, and it may
/// only offer ransoms, or be done. <see cref="Returning"/> is a piece going home from a ransom, which
/// waits on the deciding seat, its owner, to choose where it goes (a <c>place</c> action, drawn on the
/// board as a cell to drop it on). <see cref="ThroneHeldBy"/> is the enemy seat whose leader sits on the
/// throne of the seat whose turn the deciding seat plays (its own, or an ally's it acts for), which may
/// change what it may do, and who moves.
/// <see cref="Proposal"/> is a proposal to end the game, waiting on the deciding seat's answer;
/// <see cref="Away"/>, the vote on whether to stop waiting for the deciding seat, if there is one.
/// <see cref="Vacancy"/> says, while the game waits for its open seats to be taken, who may fill them with bots, and
/// when.
/// <see cref="Kinds"/> tells of each kind of piece on the board or held prisoner, for a player looking at one.
/// </summary>
public sealed record GameViewDto(
    string Id,
    string RulesetId,
    string RulesetName,
    int Version,
    int TurnNumber,
    int? DecidingSeat,
    int? ActingFor,
    ImmutableList<CellDto> Cells,
    ImmutableList<PieceDto> Pieces,
    ImmutableList<SeatDto> Seats,
    ImmutableList<ActionDto> LegalActions,
    ImmutableList<DieDto> Dice,
    ImmutableList<EventDto> Log,
    OutcomeDto? Outcome,
    bool MayOffer,
    OfferDto? Offer,
    double? SecondsLeft,
    int? PromotionDue,
    bool IsTurnOver,
    PrisonerDto? Returning = null,
    int? ThroneHeldBy = null,
    EndProposalDto? Proposal = null,
    AwayDto? Away = null,
    VacancyDto? Vacancy = null
)
{
    public ImmutableList<PieceKindDto> Kinds { get; init; } = [];

    /// <summary>A petition for naturalization waiting on the deciding seat's answer; null if none is.</summary>
    public PetitionDto? Petition { get; init; }

    /// <summary>A piece that would defect, waiting on the deciding seat's answer; null if none is.</summary>
    public DefectionDto? Defection { get; init; }

    /// <summary>The lines drawn on the board, such as its rivers; none, for most games.</summary>
    public ImmutableList<LineDto> Lines { get; init; } = [];

    /// <summary>What a player should know of the board beyond its cells, as its rivers; null if nothing.</summary>
    public string? Terrain { get; init; }

    /// <summary>
    /// Whether the game was dealt its armies at random as it began, so that it may be played again with the same
    /// armies or new ones (<see cref="CreateGameRequest.ArmiesOf"/>).
    /// </summary>
    public bool IsDealt { get; init; }

    /// <summary>Whether every seat was dealt the same army (<see cref="CreateGameRequest.AreArmiesAlike"/>).</summary>
    public bool AreArmiesAlike { get; init; }

    /// <summary>Whether its players drafted their own armies (<see cref="CreateGameRequest.IsDrafted"/>).</summary>
    public bool IsDrafted { get; init; }

    /// <summary>
    /// For a game whose players drafted: the budget its creator set (<see cref="CreateGameRequest.DraftBudget"/>);
    /// null, for the ruleset's own.
    /// </summary>
    public int? DraftBudget { get; init; }

    /// <summary>
    /// For a game whose players drafted: the seat that alone drafted one army for everyone
    /// (<see cref="CreateGameRequest.Drafter"/>); null, if each drafted their own.
    /// </summary>
    public int? Drafter { get; init; }

    /// <summary>
    /// For a game whose players drafted: whether in secret (<see cref="CreateGameRequest.IsDraftSecret"/>). While the
    /// armies are drafted, the game is shown to the holder of a seat's token as that seat's team sees it: no other
    /// team's pieces, throne, palace or points left (null in <see cref="DraftLeft"/>), nor what it drafted in the log,
    /// nor its choices while it drafts. Asked for without a token, no seat's.
    /// </summary>
    public bool IsDraftSecret { get; init; }

    /// <summary>
    /// For a game whose players drafted in secret: whether from allies too
    /// (<see cref="CreateGameRequest.IsDraftHiddenFromAllies"/>), each seat shown, while the armies are drafted, as
    /// it alone sees the game, not as its team does.
    /// </summary>
    public bool IsDraftHiddenFromAllies { get; init; }

    /// <summary>
    /// The board's size its creator set (<see cref="CreateGameRequest.Board"/>); null, for the ruleset's own.
    /// </summary>
    public BoardSizeDto? Board { get; init; }

    /// <summary>
    /// Whether pieces promoted at the far edge are promoted at the edge to their right too, as their army faces, as
    /// its creator asked (<see cref="CreateGameRequest.PromotesAtSide"/>).
    /// </summary>
    public bool PromotesAtSide { get; init; }

    /// <summary>
    /// Whether the game is played without dice, as its creator asked (<see cref="CreateGameRequest.AreDiceOff"/>):
    /// nothing is rolled for.
    /// </summary>
    public bool AreDiceOff { get; init; }

    /// <summary>
    /// How many rounds in a row no one may move before the game ends on points, as its creator set it
    /// (<see cref="CreateGameRequest.IdleRounds"/>); null, for the server's own.
    /// </summary>
    public int? IdleRounds { get; init; }

    /// <summary>
    /// Whether a team with no leader left on the board has lost, as its creator asked
    /// (<see cref="CreateGameRequest.IsLostWithoutLeaders"/>).
    /// </summary>
    public bool IsLostWithoutLeaders { get; init; }

    /// <summary>
    /// How many seconds each player may be idle deciding before their turn passes, as its creator set it
    /// (<see cref="CreateGameRequest.IdleSeconds"/>); null, if they did not. The time left is in the deciding seat's
    /// timer, as any timed decision's is.
    /// </summary>
    public int? IdleSeconds { get; init; }

    /// <summary>
    /// How many seconds each bot, the server's or an AI over the API, has for each decision
    /// (<see cref="CreateGameRequest.BotSeconds"/>): as its creator set it, or the default.
    /// </summary>
    public int BotSeconds { get; init; } = CreateGameRequest.DefaultBotSeconds;

    /// <summary>
    /// How many of each army's rows are its start rows, as its creator set it
    /// (<see cref="CreateGameRequest.StartRows"/>); null, for the ruleset's own.
    /// </summary>
    public int? StartRows { get; init; }

    /// <summary>
    /// How many seconds the game pauses when a person first may call a leader face-off, as its creator set it
    /// (<see cref="CreateGameRequest.FaceOffPause"/>); null, for no pause.
    /// </summary>
    public int? FaceOffPause { get; init; }

    /// <summary>
    /// The seat the game is paused for now, to see the leader face-off it may call (<see cref="FaceOffPause"/>):
    /// meanwhile only it may act, and no bot decides. Null, if the game is not paused.
    /// </summary>
    public int? PausedFor { get; init; }

    /// <summary>How many seconds the pause (<see cref="PausedFor"/>) has left; null, if not paused.</summary>
    public double? PauseLeft { get; init; }

    /// <summary>
    /// The cell of a piece just come to where it may leave the board (the Tafl King on its far corner) as its turn
    /// would end, the game waiting on whether it leaves or stays; null if none.
    /// </summary>
    public int? Fleeing { get; init; }

    /// <summary>
    /// While the armies are drafted, what each seat has left to spend, seat by seat (null for a seat drafting in
    /// secret from the one asking, <see cref="IsDraftSecret"/>); null once play has begun, or in a game never drafted.
    /// </summary>
    public ImmutableList<int?>? DraftLeft { get; init; }

    /// <summary>
    /// While the armies are drafted, every kind a player may draft, at its price, whether or not they can pay for it
    /// yet: the catalogue they choose from. Empty at any other time.
    /// </summary>
    public ImmutableList<PieceKindDto> DraftKinds { get; init; } = [];

    /// <summary>
    /// Whether its seats for people were only for players signed in (<see cref="CreateGameRequest.IsForPlayers"/>),
    /// whether still open or since taken; so the game played again is too.
    /// </summary>
    public bool IsForPlayers { get; init; }

    /// <summary>
    /// The scenario it started from (<see cref="CatalogDto.Scenarios"/>), so that playing it again starts there
    /// again; null for a game started anew.
    /// </summary>
    public string? Scenario { get; init; }
}
