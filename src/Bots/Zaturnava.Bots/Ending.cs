using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// How a bot ends a game, a lead clear by the ruleset's <see cref="IRulesApplying.ClearLead"/>. Asked to end it, it
/// agrees if its team leads on points, if its game is hopeless - behind by more than it could hope to take back
/// (<see cref="IsHopeless"/>) - or if an ally has given up its turns while the team trails by a clear lead on points
/// (Proposed); but never to a defeat while its own army is mostly whole (<see cref="IsArmyWhole"/>). Otherwise, when an
/// ally has given up its
/// turns and no one else in the game is a person, it gives up its own as well, ending the game, if its team leads
/// clearly, or trails clearly (Proposed): an ally that gave up concedes a game it trails, so playing on alone only
/// keeps everyone waiting for a game already lost. Failing that, it proposes to end a game already decided, won or
/// lost, playing on if anyone refuses (Asked 2026-11-25; its thresholds Proposed).
/// </summary>
internal static class Ending
{
    /// <summary>How a team's hope is counted against its face: erring to hope, but not by much (Proposed).</summary>
    public const double Optimism = 1.25;

    /// <summary>
    /// The answer to the defection, petition or proposal waiting, if one is; else giving up its turns beside a resting
    /// ally, if it would; else proposing ending a game decided; else petitioning for a piece of its own to become an
    /// ally's; else null; each by the bot's own <paramref name="temper"/>, else <see cref="Temper.Even"/>. Petitions,
    /// its ally's and its own, it weighs as <see cref="Naturalizing"/> does; defectors, as <see cref="Defecting"/>.
    /// </summary>
    public static GameAction? AnswerTo(DecisionRequest request, Temper? temper = null)
    {
        Temper own = temper ?? Temper.Even;
        return (request.State.Petition, request.State.Proposal) switch
        {
            _ when request.State.Defection is not null =>
                new AnswerDefectionAction(request.Seat, Defecting.TakesIn(request)),
            ({ }, _) => new AnswerPetitionAction(request.Seat, Naturalizing.Grants(request)),
            (_, null) => RestingWith(request, own)
                ?? (GameAction?)Decided(request, own)
                ?? Naturalizing.PetitionOf(request),
            _ => new AnswerEndAction(request.Seat, Agrees(request, own)),
        };
    }

    /// <summary>
    /// Whether the bot agrees to the proposal waiting, by its <paramref name="temper"/>, else
    /// <see cref="Temper.Even"/>: its team ahead; or its army no longer whole, its team with no hope left
    /// (<see cref="HasHope"/>: no leader or heavy that could still take something), and the game hopeless on points or
    /// conceded, as it must be before it proposes a defeat itself (the user, 2027-01-02, game 16a13066: Yellow, with
    /// most of its army and a few heavies, gave up: "they should not be giving up just because they have no
    /// leaders"); or its ally's word taken, it having nothing left of its own that could act. A bot that judges by a
    /// network agrees whenever this does too (the user's report of 2026-11-29, #437: Athena, with one Guard left
    /// about to be taken, would rather play on, as a game ended behind is always lost to the network, while one played
    /// on is lost only nearly).
    /// </summary>
    public static bool Agrees(DecisionRequest request, Temper? temper = null)
    {
        Temper own = temper ?? Temper.Even;
        return IsAhead(request)
            || (!IsArmyWhole(request)
                && !HasHope(request, Ours)
                && (IsHopeless(request, own) || IsConceded(request))
            )
            || DefersToAlly(request);
    }

    /// <summary>
    /// Whether an ally proposed the end, and the bot has nothing of its own on the board with any real mobility
    /// (<see cref="IsStranded"/>), so that nothing it could do would change the game: it then takes its ally's word for
    /// it, whatever its temper (the user's report of 2026-11-28, game c36ebe90: Athena, Green, down 100 points with two
    /// Guards left, proposed to end it, and Black, Random, its ally, with nothing left, refused: "Why doesn't she
    /// surrender?").
    /// </summary>
    private static bool DefersToAlly(DecisionRequest request)
    {
        GameState state = request.State;
        return state.Proposal is { } proposal
            && proposal.Proposer != request.Seat
            && state.Teams.AreAllied(proposal.Proposer, request.Seat)
            && IsStranded(request);
    }

    /// <summary>
    /// Whether none of the bot's own pieces could take an enemy piece within <see cref="Hope.Rounds"/> of its own
    /// moves, the board as it stands, by the moves the rules allow it, so a palace or a river holding it back: such
    /// pieces will not turn the game around (the user, 2026-11-28: "that should be extended to include nothing left
    /// with real mobility on the board. Pieces trapped in palaces or behind rivers aren't going to turn the game
    /// around").
    /// </summary>
    private static bool IsStranded(DecisionRequest request) =>
        request.State.Position.Occupants
            .Where(occupant => occupant.Value.Owner == request.Seat)
            .All(occupant => !MayTake(request, occupant.Key, occupant.Value));

    /// <summary>
    /// Whether <paramref name="piece"/>, on <paramref name="from"/>, could come to take a piece of its owner's enemies,
    /// move by move, within <see cref="Hope.Rounds"/> of its own moves: moving to empty cells, and from one of them
    /// attacking an enemy piece, however it takes it - a Checkers Man by jumping it, landing beyond (the user's report
    /// f7c8f376 of 2026-12-12, game 346a6d20: Palamedes, Yellow, its Checkers army whole, agreed to end a game it
    /// trailed, as if its Men could take nothing, a jump not counted as taking the piece jumped).
    /// </summary>
    private static bool MayTake(DecisionRequest request, CellId from, Piece piece)
    {
        GameState state = request.State;
        Position without = new(state.Position.Occupants.Remove(from));
        // the team's own pieces make way over the rounds looked ahead: a Rook boxed in at home still comes out (the
        // user's report 16a13066, 2027-01-02, game 3bd92976: Metis, Yellow, proposed ending the game, both its Rooks
        // counted as never taking anything, walled in by its own army)
        Position open = new(without.Occupants.RemoveRange(without.Occupants
            .Where(occupant => state.Teams.AreAllied(occupant.Value.Owner, piece.Owner))
            .Select(occupant => occupant.Key)
        ));
        ImmutableHashSet<CellId> seen = [from];
        ImmutableList<CellId> frontier = [from];
        for (int step = 0; step < Hope.Rounds && !frontier.IsEmpty; step++)
        {
            if (frontier.Any(cell => Attacks(request, without, cell, piece))
                || frontier.Any(cell => TakesBeyond(request, without, cell, piece)))
            {
                return true;
            }

            ImmutableList<CellId> reached =
            [
                .. frontier.SelectMany(cell => request.Rules
                    .MovesAt(state with { Position = open.Place(cell, piece) }, piece.Owner, cell)
                    .Select(move => move.Target)
                ),
            ];
            ImmutableHashSet<CellId> known = seen;
            frontier = [.. reached.Where(cell => !known.Contains(cell) && open.PieceAt(cell) is null).Distinct()];
            seen = seen.Union(frontier);
        }

        return false;
    }

    /// <summary>Whether <paramref name="piece"/>, were it on <paramref name="cell"/>, would attack an enemy.</summary>
    private static bool Attacks(DecisionRequest request, Position without, CellId cell, Piece piece) =>
        request.Rules.AttacksFrom(request.State with { Position = without.Place(cell, piece) }, piece.Owner, cell)
            .Any(attack => IsEnemyOn(request.State, attack.Target, piece.Owner));

    /// <summary>
    /// Whether <paramref name="piece"/>, were it on <paramref name="cell"/>, would take an enemy elsewhere than where
    /// it goes, by a move of its own (<see cref="IRulesApplying.EffectsAt"/>): a Tafl King or Swede closing custody on
    /// one beside a piece of its team (the user's report fdd33720 of 2026-12-06, game 001c0f4e: Palamedes, Red, its
    /// ally Ragnar's King and eight Swedes free to move, proposed ending the game as hopeless, Tafl pieces attacking no
    /// cell as other pieces do).
    /// </summary>
    private static bool TakesBeyond(DecisionRequest request, Position without, CellId cell, Piece piece)
    {
        GameState there = request.State with { Position = without.Place(cell, piece) };
        ImmutableList<CellId> targets =
            [.. request.Rules.MovesAt(there, piece.Owner, cell).Select(move => move.Target)];
        return Won(request.Rules.EffectsAt(there, cell, targets)).Any(won => IsEnemyOn(request.State, won, piece.Owner))
            || targets.Any(target => TakesWithPartner(request, without, cell, piece, target));
    }

    /// <summary>
    /// The pieces a move would win beyond where it goes: taken, or converted, as an Othello piece converts (the user's
    /// report e6ec69fa of 2026-12-25, game 499eaacf: Tactician, Black, proposed ending a game its team trailed by 19,
    /// its ally Desdemona's Missionary and Witnesses, which convert and never capture, counted as winning nothing).
    /// </summary>
    private static IEnumerable<CellId> Won(MoveEffects effects) => effects.Taken.Concat(effects.Converted);

    /// <summary>
    /// Whether <paramref name="piece"/>, were it on <paramref name="cell"/>, would take an enemy beside
    /// <paramref name="target"/> by moving there, were another piece of its team on the empty cell beyond that enemy,
    /// one that could come there within <see cref="Hope.Rounds"/> of its own moves: custody closed by two pieces
    /// together, neither standing beside the enemy yet (the user's report 3ec50558 of 2026-12-25, game f4d14b27:
    /// Palamedes, Red, its King taken, proposed ending a game its ally Ragnar's Tafl King and fourteen Swedes, free to
    /// move, could still turn: "both of them have the rare ability to take multiple pieces at once").
    /// </summary>
    private static bool TakesWithPartner(
        DecisionRequest request,
        Position without,
        CellId cell,
        Piece piece,
        CellId target
    )
    {
        ICellNavigating board = request.Rules.Topology;
        // every way round, whichever way is forward
        return board.Resolve(DirectionSets.Any, new Direction(1, 0)).Any(direction =>
            board.Step(target, direction) is { } enemy
            && IsEnemyOn(request.State, enemy, piece.Owner)
            && board.Step(enemy, direction) is { } beyond
            && beyond != cell
            && without.PieceAt(beyond) is null
            && PartnerFor(request, piece, beyond) is (var from, { } partner)
            && Won(
                request.Rules.EffectsAt(
                    request.State with
                    {
                        Position = new Position(without.Occupants.Remove(from))
                            .Place(cell, piece)
                            .Place(beyond, partner),
                    },
                    cell,
                    [target]
                )
            ).Contains(enemy)
        );
    }

    /// <summary>
    /// Another piece of <paramref name="piece"/>'s team, and where it stands, that could come to
    /// <paramref name="cell"/> within <see cref="Hope.Rounds"/> of its own moves; none, if no piece could.
    /// </summary>
    private static (CellId From, Piece? Partner) PartnerFor(DecisionRequest request, Piece piece, CellId cell) =>
        request.State.Position.Occupants
            .Where(occupant => occupant.Value.Id != piece.Id
                && request.State.Teams.AreAllied(occupant.Value.Owner, piece.Owner)
                && !request.State.Retired.Contains(occupant.Value.Owner)
                && Reaches(request, occupant.Key, occupant.Value, cell)
            )
            .Select(occupant => (occupant.Key, (Piece?)occupant.Value))
            .FirstOrDefault();

    /// <summary>
    /// Whether <paramref name="piece"/>, on <paramref name="from"/>, could come to the empty <paramref name="cell"/>
    /// within <see cref="Hope.Rounds"/> of its own moves, by empty cells, the board as it stands.
    /// </summary>
    private static bool Reaches(DecisionRequest request, CellId from, Piece piece, CellId cell)
    {
        GameState state = request.State;
        Position without = new(state.Position.Occupants.Remove(from));
        ImmutableHashSet<CellId> seen = [from];
        ImmutableList<CellId> frontier = [from];
        // a frontier emptied reaches nothing more
        for (int step = 0; step < Hope.Rounds; step++)
        {
            ImmutableList<CellId> reached =
            [
                .. frontier.SelectMany(at => request.Rules
                    .MovesAt(state with { Position = without.Place(at, piece) }, piece.Owner, at)
                    .Select(move => move.Target)
                ),
            ];
            if (reached.Contains(cell))
            {
                return true;
            }

            ImmutableHashSet<CellId> known = seen;
            frontier = [.. reached.Where(at => !known.Contains(at) && without.PieceAt(at) is null).Distinct()];
            seen = seen.Union(frontier);
        }

        return false;
    }

    private static bool IsEnemyOn(GameState state, CellId cell, SeatId seat) =>
        state.Position.PieceAt(cell) is { } there && !state.Teams.AreAllied(there.Owner, seat);

    /// <summary>
    /// How much of what its army was worth a bot must keep for it to call its army mostly whole, and refuse defeat
    /// (Proposed).
    /// </summary>
    public const double Whole = 0.75;

    /// <summary>
    /// Whether the bot's own army is mostly whole: what it has on the board is more than <see cref="Whole"/> of that
    /// and what enemies hold prisoner of it. Such a bot neither accepts defeat nor proposes it, however its team trails
    /// (the user, 2026-11-27, of a Grand Legions game: "the red army still has literally all their pieces ... red
    /// really shouldn't be so willing to concede while it still has its entire army!").
    /// </summary>
    private static bool IsArmyWhole(DecisionRequest request)
    {
        GameState state = request.State;
        int left = state.Position.Occupants.Values
            .Where(piece => piece.Owner == request.Seat)
            .Sum(piece => request.Rules.WorthOf(piece.Kind));
        int lost = state.Prisoners
            .Where(prisoner => prisoner.Piece.Owner == request.Seat
                && !state.Teams.AreAllied(prisoner.Holder, request.Seat)
            )
            .Sum(prisoner => request.Rules.WorthOf(prisoner.Piece.Kind));
        // strictly more: an army with nothing left, and nothing lost, is not whole
        return left > Whole * (left + lost);
    }

    /// <summary>
    /// How many turns a bot waits, once its proposal was refused, before it proposes again (Proposed): three rounds
    /// of a four-seat game.
    /// </summary>
    public const int Patience = 12;

    private static ProposeEndAction? RestingWith(DecisionRequest request, Temper temper)
    {
        GameState state = request.State;
        SeatId seat = request.Seat;
        bool isAmongBots = request.People.All(person =>
            state.Resigned.Contains(person) && state.Teams.AreAllied(person, seat)
        );
        return HasRestingAlly(request) && isAmongBots
            && (IsClearlyAhead(request, temper) || (IsConceded(request) && !IsArmyWhole(request)))
            && request.Rules.MayProposeEnd(state, seat)
            ? new ProposeEndAction(seat, Resigns: true)
            : null;
    }

    /// <summary>
    /// A proposal to end a game already decided - the team clearly ahead, on points and on the board, while the enemy
    /// has no hope left (<see cref="HasHope"/>), or hopeless itself, with no such hope of its own - playing on
    /// meanwhile, so that a refusal
    /// costs nothing; but not until <see cref="Patience"/> turns after the last of its team's was refused (the user's
    /// word of 2026-11-26: bots "on the same team will wait when proposals made by their teammate have recently been
    /// rejected").
    /// </summary>
    private static ProposeEndAction? Decided(DecisionRequest request, Temper temper)
    {
        GameState state = request.State;
        SeatId seat = request.Seat;
        bool isPatient = state.RefusedOn
            .Where(refusal => refusal.Key == seat || state.Teams.AreAllied(refusal.Key, seat))
            .All(refusal => state.TurnNumber - refusal.Value >= Patience);
        bool isWon = IsClearlyAhead(request, temper) && !HasHope(request, Enemies);
        bool isRefused = state.RefusedOn.Keys.Any(refused => state.Teams.AreAllied(refused, seat));
        return isPatient && request.Rules.MayProposeEnd(state, seat)
            && (isWon || (!IsArmyWhole(request) && IsHopeless(request, temper) && !HasHope(request, Ours)))
            ? new ProposeEndAction(seat, Resigns: isWon && isRefused && !HasPersonAlly(request))
            : null;
    }

    /// <summary>
    /// Whether a person plays for the bot's team, whom giving up its turns would leave playing alone: a game won is
    /// then only proposed. Otherwise, once a proposal of its team's has been refused, the bot gives up its turns as
    /// well, which, the team clearly ahead on points and on the board, ends the game once its allies follow
    /// (<see cref="RestingWith"/>), whether the enemy agrees or not (rules.md §10: "a team ahead that gives up ends
    /// the game only with a substantial lead"; the user, 2027-01-01: a rule so that players "don't get bored by
    /// obstinate opponents who refuse to concede defeat", which the bots should "know and leverage").
    /// </summary>
    private static bool HasPersonAlly(DecisionRequest request) =>
        request.People.Any(person => request.State.Teams.AreAllied(person, request.Seat));

    private const int Ours = 1;
    private const int Enemies = -1;

    /// <summary>How near its promotion an enemy Pawn still gives its team hope, in steps (Stated 2026-11-26).</summary>
    public const int PromotionInReach = 2;

    /// <summary>
    /// Whether a team - the bot's own (<see cref="Ours"/>) or the enemy (<see cref="Enemies"/>) - but its retired
    /// seats, still has hope, whatever the lead: while it has a leader, or a heavy piece (as a Rook is), or a Pawn
    /// within <see cref="PromotionInReach"/> steps of its promotion, or other pieces together worth as much as a heavy
    /// (<see cref="HeavyWorth"/>) that could still come to take something (the user's word of 2026-11-26: "a team
    /// still has hope while it has at least one raja or one rook between them or a pawn just a step or two from
    /// promotion"). The
    /// bot's own team, so counted, proposes no defeat either (the user's games of 2026-11-27: Argus and Sage gave up
    /// with a Raja and a Rook left). A leader or heavy piece gives hope only if it could still come to take something
    /// (<see cref="MayTake"/>): one shut in its palace or behind a river will not turn the game around (the user,
    /// 2026-11-28: "Pieces trapped in palaces or behind rivers aren't going to turn the game around"; the
    /// specification's F6: a side "reduced to slow-moving infantry ... Most cannot leave their palace" might
    /// reasonably throw in the towel).
    /// </summary>
    private static bool HasHope(DecisionRequest request, int side)
    {
        GameState state = request.State;
        IRulesApplying rules = request.Rules;
        ImmutableList<KeyValuePair<CellId, Piece>> team =
        [
            .. state.Position.Occupants.Where(occupant =>
                Side(request, occupant.Value.Owner) == side && !state.Retired.Contains(occupant.Value.Owner)
            ),
        ];
        bool IsMain(Piece piece) => rules.IsLeader(piece.Kind) || rules.IsHeavy(piece.Kind);
        if (team.Any(occupant => rules.StepsToPromotion(state, occupant.Key) <= PromotionInReach
                || (IsMain(occupant.Value) && MayTake(request, occupant.Key, occupant.Value))
            ))
        {
            return true;
        }

        // the rest together, strong or numerous enough: as much as a heavy, that could still come to take something
        // (the user, 2027-01-02: "other pieces if they are strong enough or numerous or even well coordinated enough
        // might provide hope"; game 3bd92976: Red's eleven Cannons, most free to take, counted for nothing)
        int enough = HeavyWorth(request);
        int worth = 0;
        foreach (KeyValuePair<CellId, Piece> occupant in team.Where(occupant => !IsMain(occupant.Value)))
        {
            worth += MayTake(request, occupant.Key, occupant.Value) ? rules.WorthOf(occupant.Value.Kind) : 0;
            if (worth >= enough)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// What the rest of a team's pieces must be worth together to give it hope: the cheapest heavy piece's on the
    /// board, whoever's; a Rook's, about (<see cref="Hunting.StakeUnit"/>), with none on it (Proposed).
    /// </summary>
    private static int HeavyWorth(DecisionRequest request) =>
        request.State.Position.Occupants.Values
            .Where(piece => request.Rules.IsHeavy(piece.Kind))
            .Select(piece => request.Rules.WorthOf(piece.Kind))
            .DefaultIfEmpty(Hunting.StakeUnit)
            .Min();

    /// <summary>
    /// Whether the team leads both on points and on the board by a clear lead, as the bot's
    /// <paramref name="temper"/> counts one.
    /// </summary>
    private static bool IsClearlyAhead(DecisionRequest request, Temper temper)
    {
        double clear = temper.Lead * request.Rules.ClearLead;
        return PointsLead(request) >= clear && BoardLead(request) >= clear;
    }

    private static bool IsAhead(DecisionRequest request) => PointsLead(request) > 0;

    /// <summary>Whether an ally has given up its turns while the team trails by a clear lead on points.</summary>
    private static bool IsConceded(DecisionRequest request) =>
        HasRestingAlly(request) && PointsLead(request) <= -request.Rules.ClearLead;

    private static bool HasRestingAlly(DecisionRequest request) =>
        request.State.Resigned.Any(other =>
            other != request.Seat && request.State.Teams.AreAllied(other, request.Seat)
        );

    /// <summary>
    /// Whether the team trails by more than it could hope to take back (<see cref="Hope"/>), that hope counted at the
    /// bot's <see cref="Temper.Optimism"/> times its face, to err on the side of hope (rules.md §10, Stated
    /// 2026-11-06).
    /// </summary>
    private static bool IsHopeless(DecisionRequest request, Temper temper) =>
        PointsLead(request) < 0 && -PointsLead(request) > temper.Optimism * Hope.Of(request);

    /// <summary>The points of the bot's team, less its enemies'.</summary>
    private static int PointsLead(DecisionRequest request) =>
        request.State.Scores.Sum(score => Side(request, score.Key) * score.Value);

    /// <summary>What the pieces of the bot's team on the board would score if taken, less its enemies'.</summary>
    private static int BoardLead(DecisionRequest request) =>
        OnBoard(request).Sum(piece => Side(request, piece.Owner) * request.Rules.WorthOf(piece.Kind));

    /// <summary>The pieces on the board, but a retired seat's.</summary>
    private static ImmutableList<Piece> OnBoard(DecisionRequest request) =>
        [.. request.State.Position.Occupants.Values.Where(piece => !request.State.Retired.Contains(piece.Owner))];

    private static int Side(DecisionRequest request, SeatId seat) =>
        request.State.Teams.AreAllied(seat, request.Seat) ? 1 : -1;
}
