using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Rules;

/// <summary>
/// Everything a ruleset needs to decide what may happen next. <see cref="DecidingSeat"/> is the seat
/// whose decision the game is waiting for; null once the game is over. While the game waits on
/// <see cref="AwaitedDice"/>, chance decides before that seat does.
/// </summary>
public sealed record GameState(
    Position Position,
    ImmutableList<Seat> Seats,
    TeamGraph Teams,
    SeatId? DecidingSeat,
    int TurnNumber,
    ImmutableDictionary<SeatId, int> Scores,
    ImmutableList<Prisoner> Prisoners
)
{
    /// <summary>
    /// Each seat's throne in this game, if it was dealt its own (<see cref="IRulesApplying.Deal"/>); null, if the
    /// thrones are where the rules have them (<see cref="IRulesApplying.Thrones"/>).
    /// </summary>
    public ImmutableDictionary<SeatId, CellId>? Thrones { get; init; }

    /// <summary>
    /// Each seat's palace in this game, its cells, if the game has palaces (<see cref="IRulesApplying.Deal"/>); null,
    /// if it has none. While the armies are drafted, a seat that has not yet placed its palace has none here.
    /// </summary>
    public ImmutableDictionary<SeatId, ImmutableList<CellId>>? Palaces { get; init; }

    /// <summary>
    /// Whether the armies the program deals this game, or fills at random, may hold the pieces a palace holds, in their
    /// palace (<see cref="IRulesApplying.Deal"/>): never, in a game without palaces, nor one dealt before they could.
    /// </summary>
    public bool HasPalacePieces { get; init; }

    /// <summary>
    /// Whether a kingdom too small for a palace has one standing partly outside it, along the board's edge
    /// (<see cref="IRulesApplying.Deal"/>): never, in a game without palaces, nor one dealt before it could.
    /// </summary>
    public bool HasEdgePalaces { get; init; }

    /// <summary>
    /// Whether a piece promoted at the far edge may be promoted at the edge to its right too, as its army faces
    /// (<see cref="IRulesApplying.MayPromoteAtSide"/>): only if the game's creator chose so.
    /// </summary>
    public bool PromotesAtSide { get; init; }

    /// <summary>
    /// Whether the game is played without dice, a pure abstract strategy game (<see cref="IRulesApplying.HasDice"/>):
    /// nothing is rolled for, not who goes first, nor more moves, nor an escape; only if the game's creator chose so
    /// (the user's request of 2026-11-19).
    /// </summary>
    public bool AreDiceOff { get; init; }

    /// <summary>
    /// In a game without dice, the seat that opens it, as its creator chose or as the program drew at random when the
    /// game was made (the user's request of 2026-11-19: never always the first seat, which would favour a creator
    /// sitting there); the first seat, if none.
    /// </summary>
    public SeatId? Opener { get; init; }

    /// <summary>
    /// How many rounds in a row no one may move before the game ends on points, as the game's creator set it, for a
    /// ruleset that lets them (<see cref="IRulesApplying.IdleRounds"/>; the playtest's 21, 22 and 26); none,
    /// for the server's own.
    /// </summary>
    public int? IdleRounds { get; init; }

    /// <summary>
    /// Whether a team with no leader left on the board has lost, at once: only if the game's creator chose so (asked
    /// 2026-11-25).
    /// </summary>
    public bool IsLostWithoutLeaders { get; init; }

    /// <summary>
    /// How many of an army's rows are its start rows, if the game's creator set it (Grand Legions specification §3:
    /// "how many rows count as start rows (2) may be a setting of the game"); else the ruleset's own
    /// (<see cref="IRulesApplying.StartRows"/>).
    /// </summary>
    public int? StartRows { get; init; }

    /// <summary>
    /// The edition of the ruleset's pieces the armies the program deals this game, fills at random, or offers in a
    /// draft, are drawn from (<see cref="IRulesApplying.Deal"/>), and of the rules it is played by, a ruleset's later
    /// rules applying from the edition that brought them: 0, in a game dealt before there was another, so that it
    /// replays as it was dealt and played.
    /// </summary>
    public int Edition { get; init; }

    /// <summary>
    /// Where every piece started in this game, if it was dealt its own armies; null, if as the rules start them.
    /// </summary>
    public Position? Start { get; init; }

    /// <summary>
    /// The terrain this game was dealt (<see cref="IRulesApplying.Deal"/>): its rivers, say, numbered as its ruleset
    /// numbers them; 0, the ruleset's own.
    /// </summary>
    public int Terrain { get; init; }

    /// <summary>
    /// The armies being drafted, if the game began so (<see cref="IRulesApplying.Deal"/>) and play has not yet begun;
    /// null otherwise.
    /// </summary>
    public ArmyDraft? Draft { get; init; }

    /// <summary>
    /// What each seat kept of its draft's budget unspent, which began its score (Stated, 2026-11-12): part of its score
    /// in the game, but not earned in play, so counted in no one's points or experience. None, for a game not drafted.
    /// </summary>
    public ImmutableDictionary<SeatId, int> Unspent { get; init; } = [];

    /// <summary>What <paramref name="seat"/> scored in play: its score, less what it kept of its draft.</summary>
    public int EarnedBy(SeatId seat) => this.Scores.GetValueOrDefault(seat) - this.Unspent.GetValueOrDefault(seat);

    /// <summary>The dice the game waits on, rolled for <see cref="DecidingSeat"/>; null if none.</summary>
    public DiceRequest? AwaitedDice { get; init; }

    /// <summary>The dice rolled this turn and not used yet, in the order they were rolled.</summary>
    public ImmutableList<int> Dice { get; init; } = [];

    /// <summary>
    /// The seats still rolling to see who goes first, in the order they roll, with what they have
    /// rolled so far in <see cref="Dice"/>; empty once someone has won.
    /// </summary>
    public ImmutableList<SeatId> RollOff { get; init; } = [];

    /// <summary>The seat whose turn <see cref="DecidingSeat"/> is playing for it; null if its own.</summary>
    public SeatId? ActingFor { get; init; }

    /// <summary>How many turns in a row have been passed without moving, whether the dice were rolled or not.</summary>
    public int IdlePasses { get; init; }

    /// <summary>
    /// How the turn under way began, so that one ending as it began counts as a pass (the user's word of 2026-11-20:
    /// moving a piece there and back is "effectively a pass"); none, before any action.
    /// </summary>
    public TurnStart? TurnStart { get; init; }

    /// <summary>How many turns have passed since a piece was last taken.</summary>
    public int TurnsSinceCapture { get; init; }

    /// <summary>
    /// Each position a turn has ended in since a piece was last taken, with the prisoners and the seat to play
    /// then, kept as a key: equal positions have equal keys.
    /// </summary>
    public ImmutableHashSet<long> Seen { get; init; } = [];

    /// <summary>How many turns in a row, each moving, have ended in a position seen before.</summary>
    public int RepeatedTurns { get; init; }

    /// <summary>
    /// Whether the occupier of the throne of the seat whose turn it is has left that seat the dice it did not
    /// use, so that it moves for that seat no more this turn.
    /// </summary>
    public bool IsHandedBack { get; init; }

    /// <summary>The ransom waiting on its receiver, who decides meanwhile; null if none is.</summary>
    public RansomOffer? Offer { get; init; }

    /// <summary>
    /// Whether the turn is over and its seat, deciding, may still offer ransoms before it passes; the
    /// turn passes with <see cref="IdlePasses"/> as they stand.
    /// </summary>
    public bool IsRansomWindow { get; init; }

    /// <summary>
    /// The turn on which each prisoner taken by its own team was taken: it may go home only once every seat has
    /// had a turn since.
    /// </summary>
    public ImmutableDictionary<PieceId, int> TakenByOwnTeam { get; init; } = [];

    /// <summary>The ransoms offered this turn, which may not be offered again until it passes.</summary>
    public ImmutableList<RansomOffer> OffersMade { get; init; } = [];

    /// <summary>
    /// The ransoms declined so far this game, each with when it was, and the board then, so that a player (a bot,
    /// say) need not ask the same again until something has changed; forgotten between two seats once the one
    /// that declined makes the other an offer.
    /// </summary>
    public ImmutableList<DeclinedOffer> OffersDeclined { get; init; } = [];

    /// <summary>
    /// The cell of a Pawn just come to the far edge, which the deciding seat may promote at once, before
    /// the turn goes on, or leave for later; null if none.
    /// </summary>
    public CellId? PromotionDue { get; init; }

    /// <summary>
    /// The pieces that have stood where their own promotion may be taken, and so keep it wherever they go (the user,
    /// 2026-12-19: no piece "looses the option to promote once it gets it"); none, in a game whose rules forget it.
    /// </summary>
    public ImmutableHashSet<PieceId> PromotionsKept { get; init; } = [];

    /// <summary>
    /// The pieces that have stood on the far edge, where they may become a captured piece, and so keep that wherever
    /// they go, taken and back too (the user, 2026-12-23: "The opportunity for promotion should still be kept if a
    /// piece reaches the far end but steps away"; it "reflects the piece's experience"); none, in a game whose rules
    /// forget it.
    /// </summary>
    public ImmutableHashSet<PieceId> FarEdgesReached { get; init; } = [];

    /// <summary>
    /// The seats in Desperation, for good once they are (the user's comment on #722, 2026-12-21: "Once a player has
    /// reached Desperation, even if other pieces escape, are ransomed, are hired, are converted, defect or are
    /// promoted, he/she remains in Desparation"); none, in a game whose rules know none.
    /// </summary>
    public ImmutableHashSet<SeatId> Desperate { get; init; } = [];

    /// <summary>
    /// The cell of a piece part-way through a chain of jumps, jump by jump, which the deciding seat may jump on with,
    /// using no die, or stop; null if none.
    /// </summary>
    public CellId? Jumping { get; init; }

    /// <summary>
    /// The cell of a piece just come to where it may leave the board (the Tafl King on its far corner), which the
    /// deciding seat may make leave at once, using no die, or let stay; null if none.
    /// </summary>
    public CellId? Fleeing { get; init; }

    /// <summary>
    /// The pieces that have executed an enemy this turn (<see cref="Actions.ExecuteAction"/>): each may execute once a
    /// turn; none at a turn's start.
    /// </summary>
    public ImmutableHashSet<PieceId> Executioners { get; init; } = [];

    /// <summary>
    /// The moves straight ahead of two cells or more that may still be taken <i>en passant</i>: each by a seat until
    /// its own turn ends (<see cref="Passage.Closed"/>), or the piece moves on.
    /// </summary>
    public ImmutableList<Passage> Passages { get; init; } = [];

    /// <summary>
    /// Prisoners going home that wait on where the first is to go, chosen by its owner, the deciding
    /// seat; null if none.
    /// </summary>
    public ReturnsDue? Returning { get; init; }

    /// <summary>
    /// The pieces that fled the board of their own accord, as the King of Tafl escapes at a corner
    /// (<see cref="Actions.FleeAction"/>): no one holds them, nor may take them, until they come back as a prisoner
    /// escapes.
    /// </summary>
    public ImmutableList<Piece> Fled { get; init; } = [];

    /// <summary>
    /// The mercenaries hired (<see cref="Actions.HireAction"/>), their hirer's own now, waiting to be placed on the
    /// board (<see cref="Actions.DeployAction"/>): no one may take them meanwhile.
    /// </summary>
    public ImmutableList<Piece> Hired { get; init; } = [];

    /// <summary>
    /// What each mercenary cost last, where that is not its starting kind's value: once hired, or promoted into a
    /// dearer piece. Its next hire costs 110% of it.
    /// </summary>
    public ImmutableDictionary<PieceId, int> MercenaryCosts { get; init; } = [];

    /// <summary>
    /// Where each mercenary hired was placed (<see cref="Actions.DeployAction"/>): its home from then on, to escape or
    /// be sent back to, in place of where it started, as its hirer's own.
    /// </summary>
    public ImmutableDictionary<PieceId, CellId> Billets { get; init; } = [];

    /// <summary>
    /// How many of its own army's turns each piece, not a leader, has ended standing on a throne, where the rules
    /// promote in the field; a piece not on one is not here.
    /// </summary>
    public ImmutableDictionary<PieceId, int> ThroneTenure { get; init; } = [];

    /// <summary>
    /// How many of its own army's turns in a row each piece, not a leader, has ended in an ally's kingdom, where the
    /// rules naturalize; a piece not in one is not here.
    /// </summary>
    public ImmutableDictionary<PieceId, int> KingdomTenure { get; init; } = [];

    /// <summary>A petition to be naturalized, waiting on the deciding seat's answer; null if none is.</summary>
    public Petition? Petition { get; init; }

    /// <summary>The turn each piece's last petition was refused on: it may ask again only on a later one.</summary>
    public ImmutableDictionary<PieceId, int> PetitionRefusedOn { get; init; } = [];

    /// <summary>
    /// How long each piece has stood in an enemy's kingdom, its own army's turns ending there in a row, taking nothing.
    /// </summary>
    public ImmutableDictionary<PieceId, KingdomStay> EnemyKingdomStay { get; init; } = [];

    /// <summary>A piece that would defect, waiting on the deciding seat's answer; null if none is.</summary>
    public Defection? Defection { get; init; }

    /// <summary>
    /// The pieces that its owner's allies may move too, as their own, until each is taken: the Boats that made a Boat
    /// triumph.
    /// </summary>
    public ImmutableHashSet<PieceId> Shared { get; init; } = [];

    /// <summary>
    /// The restrictions bought off (specification §7): each for one piece, while it is still the kind it was bought
    /// for; a piece promoted into another kind has the new kind's restrictions, each lifted that was lifted before and
    /// that the new kind may also have lifted.
    /// </summary>
    public ImmutableHashSet<Lift> Lifts { get; init; } = [];

    /// <summary>Whether <paramref name="piece"/>, as its kind, has <paramref name="restriction"/> lifted.</summary>
    public bool IsLifted(Piece piece, LiftKind restriction) =>
        this.Lifts.Contains(new Lift(piece.Id, piece.Kind, restriction));

    /// <summary>A proposal to end the game, waiting on the deciding seat's answer; null if none is.</summary>
    public EndProposal? Proposal { get; init; }

    /// <summary>
    /// The turn on which each seat's last proposal to end the game was refused; a seat never refused is not here. A
    /// bot waits a while before proposing again.
    /// </summary>
    public ImmutableDictionary<SeatId, int> RefusedOn { get; init; } = [];

    /// <summary>The seats that have given up their turns, having proposed ending the game.</summary>
    public ImmutableHashSet<SeatId> Resigned { get; init; } = [];

    /// <summary>The seats that ended their part in the game, left with only their leader.</summary>
    public ImmutableHashSet<SeatId> Retired { get; init; } = [];

    /// <summary>
    /// Whether a seat has scored for commanding every piece on the board since every seat last had a piece on
    /// it, so that no one may score for it again until every seat does.
    /// </summary>
    public bool IsEveryPieceScored { get; init; }

    /// <summary>
    /// The points each seat has farmed by stepping its leader on and off a throne, which it loses should the
    /// leader be taken before it does anything else; a seat that farmed none is not here.
    /// </summary>
    public ImmutableDictionary<SeatId, int> Farmed { get; init; } = [];

    /// <summary>The seats whose leader last stepped off a throne idly, so that stepping back on farms.</summary>
    public ImmutableHashSet<SeatId> SteppedOff { get; init; } = [];

    /// <summary>Who is away from the game, and who would stop waiting for them.</summary>
    public Absence Absence { get; init; } = Absence.None;

    /// <summary>How the game ended; null while it goes on.</summary>
    public GameOutcome? Outcome { get; init; }

    public Seat SeatOf(SeatId id) => this.Seats.Single(seat => seat.Id == id);
}
