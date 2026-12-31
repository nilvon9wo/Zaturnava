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
/// What a bot may choose: anything legal but handing its turn to an ally, as it plays its own; petitioning for a piece
/// to be naturalized, which it decides apart (<see cref="Naturalizing.PetitionOf"/>), not as a play; taking a piece
/// of its own team, as an enemy army it commands may; or, thinking, a promotion out of its time or of less use than
/// another (<see cref="Timed"/>). It retires only to save a draw (<see cref="SavesDraw"/>), and then does nothing else.
/// </summary>
internal static class Playable
{
    /// <summary>
    /// The share of the turns a piece may stand in an enemy's kingdom, before it would defect, that a bot's piece
    /// is moved out in: the last quarter, five turns of Grand Legions' twenty.
    /// </summary>
    private const int DefectionWarning = 4;

    /// <summary>
    /// What the bot may choose; a promotion out of its time too, unless <paramref name="isThoughtful"/>: Midas,
    /// greedy, and Random promote whenever they may. <paramref name="isOwn"/>, for the bot's own decision, not one a
    /// search foresees for another seat. <paramref name="isSearched"/>, for a bot whose search plays the exchange out
    /// itself: it keeps the captures that trade down, its search judging the recaptures that follow, the traps, and
    /// whether simplifying is worth it (the user, 2026-12-31: it may make sense to trade down "to simplify the
    /// position", "when the difference in value is marginal", "when the trade is a trap and greater value can be
    /// extracted after recapture", or "if the alternative is remaining trapped into inactivity").
    /// </summary>
    public static ImmutableList<GameAction> Of(
        DecisionRequest request,
        bool isThoughtful = true,
        bool isOwn = false,
        bool isSearched = false
    )
    {
        RetireAction? retiring = request.LegalActions.OfType<RetireAction>().FirstOrDefault();
        if (retiring is not null && SavesDraw(request, retiring))
        {
            return [retiring];
        }

        ImmutableList<GameAction> playable =
        [
            .. request.LegalActions.Where(action =>
                action is not (HandOverAction or RetireAction or PetitionAction)
                && !TakesOwnTeam(request, action)
            ),
        ];
        return isThoughtful ? Timed(request, Placed(request, Kept(request, playable, isOwn, isSearched))) : playable;
    }

    /// <summary>
    /// <paramref name="playable"/>, but no escape of an ally's piece for the enemy on its throne
    /// (<see cref="FreesForTheOccupier"/>), nor one of no use (<see cref="EscapeUseOf"/>),
    /// unless nothing else is left (the user, of the Boat let escape into the corner in cc0c5f71, 2026-12-05:
    /// "escaping the boat was entirely useless and just gave the enemy points"; "there is nothing for it to do except
    /// sit in a corner waiting to be taken"), nor one that gives the team a second leader
    /// (<see cref="SplitsCommand"/>), nor a capture that trades down (<see cref="TradesDown"/>), nor, while a heavy
    /// of the bot's may be saved, an action leaving it lost (<see cref="Rescuing"/>).
    /// </summary>
    private static ImmutableList<GameAction> Kept(
        DecisionRequest request,
        ImmutableList<GameAction> playable,
        bool isOwn,
        bool isSearched
    )
    {
        ImmutableList<GameAction> useful =
        [
            .. Undefected(request, Unrolled(request, Unmasked(request, playable), isOwn)).Where(action =>
                !FreesForTheOccupier(request, action)
                && (action is not EscapeAction escape
                    || (EscapeUseOf(request, escape) > 0 && !EndsRegency(request, escape)))
                && !SplitsCommand(request, action)
            ),
        ];
        ImmutableList<GameAction> traded =
            isSearched ? useful : [.. useful.Where(action => !TradesDown(request, action))];
        // the bot's own decision only: a search foreseeing another seat's leaves it every reply
        ImmutableList<GameAction> kept = isOwn ? Undoubled(request, Rescuing(request, traded)) : traded;
        bool isOnlyPassing = kept.All(action => action is PassAction);
        return (kept.IsEmpty, isOnlyPassing && kept.Count < useful.Count && PassingLoses(request, kept)) switch
        {
            (true, _) => playable,
            (_, true) => useful,
            _ => kept,
        };
    }

    /// <summary>
    /// <paramref name="playable"/>, but, while a heavy of the bot's own stands where an enemy would win it by an
    /// exchange (<see cref="Careful.LosingOf"/>) and some action leaves no such heavy so, only those actions, or a
    /// capture of an enemy leader or of a piece worth as much as the least of those heavies: a heavy is worth far
    /// more on the board than its points, and a pawn taken while it is lost is no bargain (the user's report 44938478,
    /// #886, game 77791167, 2026-12-28: Argus, Green, its Elephant on 60 attacked by Yellow's Boat on 42, would take
    /// a Yellow Pawn with its Boat or its Elephant, leaving the Elephant to be taken, rather than move it away, as the
    /// Pawn's point weighed as much as the Elephant's danger; the user, 2026-12-28, #882: "having an elephant on the
    /// board is more valuable than a king on the board").
    /// </summary>
    private static ImmutableList<GameAction> Rescuing(DecisionRequest request, ImmutableList<GameAction> playable)
    {
        ImmutableHashSet<PieceId> losing = Careful.LosingOf(request, request.State);
        ImmutableHashSet<PieceId> heavies =
        [
            .. request.State.Position.Occupants.Values
                .Where(piece => piece.Owner == request.Seat
                    && !request.Rules.IsLeader(piece.Kind)
                    && request.Rules.IsHeavy(piece.Kind)
                    && losing.Contains(piece.Id)
                )
                .Select(piece => piece.Id),
        ];
        if (heavies.IsEmpty)
        {
            return playable;
        }

        ImmutableHashSet<GameAction> saving =
        [
            .. playable.Where(action => action is not RollAction
                && !Careful.LosingOf(request, request.Rules.ApplyLegal(request.State, action).State).Overlaps(heavies)
            ),
        ];
        int least = request.State.Position.Occupants.Values
            .Where(piece => heavies.Contains(piece.Id))
            .Min(piece => request.Rules.KeepingWorthOf(piece.Kind));
        return saving.IsEmpty
            ? playable
            : [.. playable.Where(action => saving.Contains(action) || TakesAsMuch(request, action, least))];
    }

    /// <summary>
    /// <paramref name="playable"/>, if a piece of the team may stand in reach of an enemy piece two enemy seats move
    /// before the bot's next turn (<see cref="Careful.DoubledStakeOf"/>), the moves leaving least at stake so, and
    /// those taking an enemy leader or a piece worth what they leave at stake beyond that (<see cref="TakesAsMuch"/>):
    /// the bot's own judgement chooses among them, as it sees no such second move itself (report 8444311a's game,
    /// action 298: a move left 7 at stake, Metis's 70, Green's Evangelist, taken twenty moves on). A roll is kept, its
    /// moves not yet known.
    /// </summary>
    private static ImmutableList<GameAction> Undoubled(DecisionRequest request, ImmutableList<GameAction> playable)
    {
        // only once something stands at stake so: none, and the bot's own judgement is left alone
        if (Careful.DoubledStakeOf(request, request.State) == 0)
        {
            return playable;
        }

        ImmutableDictionary<GameAction, int> stakes = playable
            .Where(action => action is not RollAction)
            .ToImmutableDictionary(
                action => action,
                action => Careful.DoubledStakeOf(request, request.Rules.ApplyLegal(request.State, action).State)
            );
        int least = stakes.Values.DefaultIfEmpty(0).Min();
        return
        [
            .. playable.Where(action => !stakes.TryGetValue(action, out int stake)
                || stake == least
                || TakesAsMuch(request, action, stake - least)
            ),
        ];
    }

    /// <summary>Whether the action takes an enemy leader, or a piece worth at least <paramref name="least"/>.</summary>
    private static bool TakesAsMuch(DecisionRequest request, GameAction action, int least)
    {
        if (action is not MoveAction move || request.State.Position.PieceAt(move.To) is not { } taken)
        {
            return false;
        }

        bool isLeader = request.Rules.IsLeader(taken.Kind);
        bool isDear = request.Rules.KeepingWorthOf(taken.Kind) >= least;
        return isLeader | isDear;
    }

    /// <summary>
    /// <paramref name="playable"/>, but no move of a leader of the team to a cell no enemy attacks yet, but one would
    /// once a single enemy piece stepped off its line (<see cref="IsUnmaskable"/>): with dice, an enemy army may move
    /// twice in a turn, the first move opening the line, the second taking (the user's report d93a6be4, #721, game
    /// 57a383ca, 2026-12-21: Red ran its General to 35, behind Green's Courier on 58 in the line of Green's
    /// Knightrider on 127; Green rolled, its Courier took on 47 and its Knightrider took the General: "That was
    /// suicide"). Kept, though, for a leader attacked where it stands with nowhere else to go.
    /// </summary>
    private static ImmutableList<GameAction> Unmasked(DecisionRequest request, ImmutableList<GameAction> playable)
    {
        // where the rules know which pieces could unmask a cell (OpenedBy: in Chaturaji 2027), whether one could is
        // cheaper to know than every enemy attack, and seldom so: asked first; else last, as before. Either way the
        // same moves are kept, as both are asked of each
        bool isUnmaskingCheap = request.Rules.OpenedBy(request.State, default, default) is not null;
        ImmutableHashSet<GameAction> exposed =
        [
            .. playable.Where(action => action is MoveAction move
                && request.State.Position.PieceAt(move.From) is { } piece
                && request.Rules.IsLeader(piece.Kind)
                && request.Rules.ApplyLegal(request.State, move).State is var after
                && after.Position.PieceAt(move.To)?.Id == piece.Id
                && (isUnmaskingCheap
                    ? IsUnmaskable(request, after, move.To)
                        && !Careful.AttacksBy(request, after, isAllied: false)[move.To].Any()
                    : !Careful.AttacksBy(request, after, isAllied: false)[move.To].Any()
                        && IsUnmaskable(request, after, move.To))
            ),
        ];
        if (exposed.IsEmpty)
        {
            return playable;
        }

        ILookup<CellId, Attack> threats = Careful.AttacksBy(request, request.State, isAllied: false);
        return
        [
            .. playable.Where(action => !exposed.Contains(action)
                || (threats[((MoveAction)action).From].Any()
                    && playable.OfType<MoveAction>()
                        .Where(other => other.From == ((MoveAction)action).From)
                        .All(exposed.Contains)
                )
            ),
        ];
    }

    /// <summary>
    /// <paramref name="playable"/>, but no roll while a leader the bot may move stands attacked and a sure move takes
    /// every such leader out of attack: the bird in the hand (the user's report 8632ffcb, #763, game 1ef493d9,
    /// 2026-12-23: Tactician, Green, its Raja on 43 attacked by Yellow's Elephant on 41, rolled rather than step it
    /// away, rolled the Horse alone, took Red's Raja with it, and left its own to be taken "with tempo on my black
    /// king"; the user, 2026-12-03, on #434: "When you have at least one good move, rolling is probably not the best
    /// idea"). So too for a heavy the bot may move that an enemy would win by an exchange
    /// (<see cref="Careful.LosingOf"/>), when a sure move leaves none so: the user's report f371b3d3, 2026-12-26,
    /// game de39618e: "why did green just ignore the horse aimed at its rook? ... it ignored the threat to roll". And
    /// none while a sure capture wins more than it exposes, when the decision <paramref name="isOwn"/> (report
    /// 346ccd70).
    /// </summary>
    private static ImmutableList<GameAction> Unrolled(
        DecisionRequest request,
        ImmutableList<GameAction> playable,
        bool isOwn
    )
    {
        if (!playable.Any(action => action is RollAction))
        {
            return playable;
        }

        ILookup<CellId, Attack> threats = Careful.AttacksBy(request, request.State, isAllied: false);
        // what an enemy would win by an exchange, counted only if a heavy the bot may move is there to be lost
        Lazy<ImmutableHashSet<PieceId>> losing = new(() => Careful.LosingOf(request, request.State));
        ImmutableHashSet<PieceId> leaders =
        [
            .. playable.OfType<MoveAction>()
                .Where(move => threats[move.From].Any())
                .Select(move => request.State.Position.PieceAt(move.From))
                .OfType<Piece>()
                .Where(piece => request.Rules.IsLeader(piece.Kind))
                .Select(piece => piece.Id),
        ];
        ImmutableHashSet<PieceId> heavies =
        [
            .. playable.OfType<MoveAction>()
                .Select(move => request.State.Position.PieceAt(move.From))
                .OfType<Piece>()
                .Where(piece => !request.Rules.IsLeader(piece.Kind) && request.Rules.IsHeavy(piece.Kind))
                .Where(piece => losing.Value.Contains(piece.Id))
                .Select(piece => piece.Id),
        ];
        bool isSaved = !(leaders.IsEmpty && heavies.IsEmpty)
            && playable.OfType<MoveAction>().Any(move =>
            {
                GameState after = request.Rules.ApplyLegal(request.State, move).State;
                ILookup<CellId, Attack> then = Careful.AttacksBy(request, after, isAllied: false);
                ImmutableHashSet<PieceId> lost = heavies.IsEmpty ? [] : Careful.LosingOf(request, after);
                return after.Position.Occupants.All(occupant =>
                    (!leaders.Contains(occupant.Value.Id) || !then[occupant.Key].Any())
                    && !(heavies.Contains(occupant.Value.Id) && lost.Contains(occupant.Value.Id))
                );
            });
        // nor while a sure move takes an enemy piece worth more than the team then stands to lose: a capture in hand
        // beats the dice (the user's report 346ccd70, 2026-12-26, game 2da3a56f: Green, Tactician, rolled with its
        // Janggi Cannon's and its Rook's captures of Black's Knight open, "Green should have taken the Knight with the
        // cheaper Cannon")
        // only for the bot's own decision: the seats a search plays for are left their rolls, which a search judging
        // them by today's weights would else foresee as taking (Tactician then left Green's Rook untaken again in
        // report aff40b96's game); what the team stands to lose now, counted only then
        Lazy<int> exposed = new(() => Careful.Exposure(request, request.State));
        bool isWinning = isOwn && !isSaved && playable.OfType<MoveAction>().Any(move =>
            request.State.Position.PieceAt(move.To) is { } target
            && !request.State.Teams.AreAllied(target.Owner, request.Seat)
            && !TradesDown(request, move)
            && request.Rules.KeepingWorthOf(target.Kind)
                > Careful.Exposure(request, request.Rules.ApplyLegal(request.State, move).State) - exposed.Value
        );
        return isSaved || isWinning ? [.. playable.Where(action => action is not RollAction)] : playable;
    }

    /// <summary>
    /// <paramref name="playable"/>, but only the moves that save a piece of the bot's from defecting, once it has stood
    /// in an enemy's kingdom for all but a <see cref="DefectionWarning"/> of the turns it may: out of that kingdom, or
    /// taking a piece; or, if none does, nearer the kingdom's edge (<see cref="StepsOut"/>), as a piece deep in it may
    /// need several moves to leave (the user's report c41ee099, #738, game 81ff27f3, 2026-12-22: "Why did Yi Sun-sin
    /// let it's horse defect? It had many chances to move the horse but ignored them!"; its Xiangqi Horse, on 96, never
    /// had a move out in one step). Kept too, for the bot to weigh, a capture of a piece worth more than the dearest
    /// due to defect, and a move of a piece of its own, attacked, worth more: a Pawn let defect may cost less than a
    /// Rook lost or left untaken.
    /// </summary>
    private static ImmutableList<GameAction> Undefected(DecisionRequest request, ImmutableList<GameAction> playable)
    {
        if (request.Rules.DefectionTurns is not { } turns)
        {
            return playable;
        }

        GameState state = request.State;
        ImmutableDictionary<PieceId, SeatId> due = state.Position.Occupants
            .Where(occupant => occupant.Value.Owner == request.Seat
                && state.EnemyKingdomStay.GetValueOrDefault(occupant.Value.Id) is { } stay
                && stay.Turns >= turns - (turns / DefectionWarning)
                && request.Rules.DefectionHostOf(state, occupant.Key, occupant.Value) == stay.Host
            )
            .ToImmutableDictionary(
                occupant => occupant.Value.Id,
                occupant => state.EnemyKingdomStay[occupant.Value.Id].Host
            );
        ImmutableList<(MoveAction Move, int Before, int After)> moves =
        [
            .. playable.OfType<MoveAction>()
                .Where(move => state.Position.PieceAt(move.From) is { } piece && due.ContainsKey(piece.Id))
                .Select(move =>
                {
                    Piece piece = state.Position.PieceAt(move.From)!;
                    SeatId host = due[piece.Id];
                    return (
                        move,
                        StepsOut(request, piece, host, move.From),
                        move.Captures ? 0 : StepsOut(request, piece, host, move.To)
                    );
                }),
        ];
        ImmutableList<GameAction> leaving = [.. moves.Where(each => each.After == 0).Select(each => each.Move)];
        ImmutableList<GameAction> nearer = [.. moves.Where(each => each.After < each.Before).Select(each => each.Move)];
        ImmutableList<GameAction> saving = leaving.IsEmpty ? nearer : leaving;
        if (saving.IsEmpty)
        {
            return playable;
        }

        // what is at stake elsewhere: a capture of more than the dearest piece due to defect, or a piece of the bot's,
        // attacked, worth more, moved; either is left to the bot to weigh (the user, 2026-12-24: "it might be better to
        // let a pawn defect than to allow some other piece to capture all your pieces or miss the opportunity to
        // capture a rook")
        int dueWorth = state.Position.Occupants.Values
            .Where(piece => due.ContainsKey(piece.Id))
            .Max(piece => request.Rules.KeepingWorthOf(piece.Kind));
        ILookup<CellId, Attack> threats = Careful.AttacksBy(request, state, isAllied: false);
        bool IsWorthMore(GameAction action) =>
            action is MoveAction move
            && state.Position.PieceAt(move.From) is { } mover
            && !due.ContainsKey(mover.Id)
            && ((state.Position.PieceAt(move.To) is { } taken
                    && !state.Teams.AreAllied(taken.Owner, request.Seat)
                    && request.Rules.KeepingWorthOf(taken.Kind) > dueWorth)
                || (threats[move.From].Any() && request.Rules.KeepingWorthOf(mover.Kind) > dueWorth));
        return [.. playable.Where(action => saving.Contains(action) || IsWorthMore(action))];
    }

    /// <summary>
    /// How many king's steps <paramref name="piece"/> on <paramref name="cell"/> stands from the nearest cell out of
    /// <paramref name="host"/>'s kingdom, as it counts toward defecting; none, if it is out already.
    /// </summary>
    private static int StepsOut(DecisionRequest request, Piece piece, SeatId host, CellId cell)
    {
        ICellNavigating board = request.Rules.Topology;
        CellLayout from = board.LayoutOf(cell);
        return board.Cells
            .Where(other => request.Rules.DefectionHostOf(request.State, other, piece) != host)
            .Select(board.LayoutOf)
            .Min(to => (int)Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y)));
    }

    /// <summary>
    /// Whether an enemy would attack <paramref name="cell"/>, as no enemy does in <paramref name="state"/>, once one
    /// enemy piece stood off the board: a line one of its own pieces blocks, opened by that piece's moving away. Where
    /// the ruleset knows which pieces could come to attack the cell so (<see cref="IRulesApplying.OpenedBy"/>: in
    /// Chaturaji 2027, those on the line beyond the blocker), only their attacks are counted, not every army's.
    /// </summary>
    private static bool IsUnmaskable(DecisionRequest request, GameState state, CellId cell)
    {
        ImmutableList<SeatId> enemies =
            [.. state.Seats.Select(seat => seat.Id).Where(seat => !state.Teams.AreAllied(seat, request.Seat))];
        return state.Position.Occupants
            .Where(occupant => occupant.Key != cell && enemies.Contains(occupant.Value.Owner))
            .Any(blocker =>
            {
                ImmutableList<CellId>? openers = request.Rules.OpenedBy(state, blocker.Key, cell);
                if (openers is { IsEmpty: true })
                {
                    return false;
                }

                GameState opened = state with
                {
                    Position = new Position(state.Position.Occupants.Remove(blocker.Key)),
                };
                return enemies.Any(enemy =>
                    openers?.Any(from =>
                        request.Rules.AttacksFrom(opened, enemy, from).Any(attack => attack.Target == cell)
                    )
                    ?? request.Rules.AttacksOf(opened, enemy).Any(attack => attack.Target == cell)
                );
            });
    }

    /// <summary>
    /// Whether the action, a promotion or an escape, gives an army of the bot's team with no leader on the board a
    /// leader while another army of the team has one there: a leaderless army is its ally's to command (rules.md
    /// §6.1b), so one leader moves the whole team as one, every army's turn its; a leader of its own takes the army
    /// back, and the team plays as two. A leader more in an army led already changes no one's command (the user,
    /// 2026-12-23, reports 291081f4 and 0a86cef7, #787 and #790: Yi Sun-sin, Green, made its Guard a Silver General
    /// while the user's Black had its leader, and, regent of Black, Black's Knight a Gold General: "Green is still
    /// prematuraly promoting guards to silver generals, breaking coordination between pieces"; "Intelligent bots
    /// _really_ need to take advantage of the improved coordination and tempo which comes with having only one
    /// leader on the team"). A team with no leader on the board still makes one (the user of Naresuan's, 2026-12-04:
    /// "This also gave him the ability to use my pieces"). A rule of thumb, not a law (the user, 2026-12-23: "it isn't
    /// ALWAYS bad for a player to have multiple leaders"), so the leader is made after all, Proposed, when every leader
    /// the team has is attacked ("If the other player is just about to lose it's leader, it might be good to have a
    /// replacement ready"); when it then attacks an enemy piece, attacked itself by none ("You might want another
    /// leader because you can attack and hopefully capture"); or when its army has little to share
    /// (<see cref="HasLittleToShare"/>: "If a player doesn't have (m)any pieces to share ... it may not make a
    /// difference whether the player has a leader").
    /// </summary>
    internal static bool SplitsCommand(DecisionRequest request, GameAction action)
    {
        if (action is not (PromotionAction or EscapeAction))
        {
            return false;
        }

        ImmutableHashSet<SeatId> led = LedOf(request, request.State);
        GameState after = request.Rules.ApplyLegal(request.State, action).State;
        if (led.IsEmpty || LedOf(request, after).IsSubsetOf(led))
        {
            return false;
        }

        ILookup<CellId, Attack> theirs = Careful.AttacksBy(request, request.State, isAllied: false);
        bool isEndangered = request.State.Position.Occupants
            .Where(occupant => led.Contains(occupant.Value.Owner) && request.Rules.IsLeader(occupant.Value.Kind))
            .All(occupant => theirs[occupant.Key].Any());
        return !isEndangered && !IsLeaderOfUse(request, after, led);
    }

    /// <summary>
    /// Whether the leader the action puts on the board, in an army <paramref name="led"/> does not hold, then attacks
    /// an enemy piece, attacked itself by none, or leads an army with little to share (<see cref="SplitsCommand"/>).
    /// </summary>
    private static bool IsLeaderOfUse(DecisionRequest request, GameState after, ImmutableHashSet<SeatId> led)
    {
        KeyValuePair<CellId, Piece> leader = after.Position.Occupants.First(occupant =>
            !led.Contains(occupant.Value.Owner)
            && after.Teams.AreAllied(occupant.Value.Owner, request.Seat)
            && request.Rules.IsLeader(occupant.Value.Kind)
        );
        bool isSafe = !Careful.AttacksBy(request, after, isAllied: false)[leader.Key].Any();
        bool attacks = Careful.AttacksBy(request, after, isAllied: true)
            .Any(target => target.Any(attack => attack.From == leader.Key)
                && after.Position.PieceAt(target.Key) is { } piece
                && !after.Teams.AreAllied(piece.Owner, request.Seat)
            );
        return (isSafe && attacks) || HasLittleToShare(request, after, leader.Value);
    }

    /// <summary>
    /// Whether the army of <paramref name="leader"/> has little to share with its ally, besides the leader: by what
    /// its pieces are, not how many (the user, 2026-12-24: "A shared heavy or artillary which can be moved by both
    /// players, to chase or avoid traps is incredibly powerful. Or sharing infantry in a pawn race could make the
    /// difference"; "its a different story when all the pieces left are weak, far from promotion"). So, Proposed: no
    /// heavy, no artillery, and no piece within <see cref="Ending.PromotionInReach"/> steps of its promotion; and, on
    /// a crowded board, at least half its cells taken, no piece at all ("unless the board is crowded, in which case
    /// sharing the infantry or cavalry will often be helpful").
    /// </summary>
    private static bool HasLittleToShare(DecisionRequest request, GameState after, Piece leader)
    {
        IRulesApplying rules = request.Rules;
        ImmutableList<KeyValuePair<CellId, Piece>> others =
        [
            .. after.Position.Occupants.Where(occupant =>
                occupant.Value.Owner == leader.Owner && occupant.Value.Id != leader.Id
            ),
        ];
        bool isCrowded = after.Position.Occupants.Count * Crowded >= rules.Topology.Cells.Count;
        return isCrowded
            ? others.IsEmpty
            : !others.Any(occupant => rules.IsHeavy(occupant.Value.Kind)
                || rules.IsArtillery(occupant.Value.Kind)
                || rules.StepsToPromotion(after, occupant.Key) <= Ending.PromotionInReach
            );
    }

    /// <summary>A board is crowded with as many pieces as one cell in this many, or more: half of them.</summary>
    private const int Crowded = 2;

    /// <summary>
    /// Whether passing, all the bot has left but trading down, ends the game with its team not among the winners (the
    /// user, 2026-12-11: "Passing is always a valid option!", "well, almost always... too much passing can cause the
    /// game to end in a loosing state"): then it may trade down after all.
    /// </summary>
    private static bool PassingLoses(DecisionRequest request, ImmutableList<GameAction> passes) =>
        passes.Any(pass => request.Rules.ApplyLegal(request.State, pass).State.Outcome is { } outcome
            && !outcome.Winners.Any(winner => request.State.Teams.AreAllied(winner, request.Seat))
        );

    /// <summary>
    /// Whether the move takes an enemy piece and loses the exchange that follows on its cell, by what each piece is
    /// worth keeping (<see cref="IRulesApplying.KeepingWorthOf"/>): the piece taken, less what the enemies win taking
    /// the taker back, each side going on with its cheapest piece while it pays (<see cref="Careful.Exchange"/>), so a
    /// dearer piece may go in first where the team has the more attackers and comes out ahead. Not a small loss, a
    /// quarter of the taker's worth at most, a leader's as any other's (the user, 2026-12-11: "Losing a leader does not
    /// lose the game"), while the team is ahead in material, which simplifies; nor
    /// the taking of a piece that is lost anyway (<see cref="IsLostAnyway"/>); nor a taking whose taker moves on in the
    /// same turn (<see cref="MovesOnInTurn"/>). The user's report c09bd335, 2026-12-11:
    /// Metis took a Boat with its Elephant and a Horse with its Raja, each where Yellow could take it back; "even if it
    /// makes sense to go for points, it doesn't make sense to trade down"; but "the rule's not absolute": "it might
    /// make sense to attack the square with a more expensive piece, anticipating that your piece will be captured, but
    /// then anticipating that you'll be able to capture again", and "sometimes it makes sense to make a small tradeoff
    /// to simplify the board, especially when you already have a material advantage".
    /// </summary>
    private static bool TradesDown(DecisionRequest request, GameAction action)
    {
        if (action is not MoveAction move
            || request.State.Position.PieceAt(move.To) is not { } target
            || request.State.Teams.AreAllied(target.Owner, request.Seat))
        {
            return false;
        }

        Piece mover = request.State.Position.PieceAt(move.From)!; // a move starts where its piece stands
        int worth = request.Rules.KeepingWorthOf(mover.Kind);
        (int points, int board) = StandingOf(request);
        // ahead on points, behind on the board: an even trade of a heavy or leader leaves the board the worse for the
        // team (the user, 2026-12-31: "a team ahead on points wants to be able to stay that way, so even an equal
        // trade of heavies or leaders may not be a good idea when it leaves the winning team at a material
        // disadvantage")
        bool isHolding = points > 0 && board < 0
            && (request.Rules.IsHeavy(mover.Kind) || request.Rules.IsLeader(mover.Kind));
        // the enemies win the taker at most (Careful.Exchange): if that would be a marginal loss, or none, nothing
        // need be played out
        if (!isHolding && (worth - request.Rules.KeepingWorthOf(target.Kind)) * 10 <= worth)
        {
            return false;
        }

        GameState after = request.Rules.ApplyLegal(request.State, move).State;
        if (MovesOnInTurn(request, after, mover))
        {
            return false;
        }

        int lost = after.Position.PieceAt(move.To)?.Id == mover.Id ? EnemyWinAt(request, after, move.To, worth) : 0;
        int net = request.Rules.KeepingWorthOf(target.Kind) - lost;
        // marginal, a tenth of the taker at most, wherever the team stands (the user, 2026-12-31: "when the difference
        // in value is marginal"); small, a quarter of it or of the lead, while ahead, the more the further ahead ("to
        // simplify the position, especially once the player has a sufficient lead"; not "when trailing")
        int lead = points < 0 ? points : board;
        bool isSmall = -net * 10 <= worth || (lead > 0 && -net * 4 <= Math.Max(worth, lead));
        bool isLoss = isHolding ? lost > 0 && net <= 0 : net < 0 && !isSmall;
        return isLoss && !IsLostAnyway(request, move, worth);
    }

    /// <summary>
    /// Whether the taker may move again before the turn is over, its next move already the bot's (with dice awaited,
    /// or the game over, no move is legal):
    /// where it stands once the turn is done is what the bot's look ahead judges, not where the taking leaves it (the
    /// user's report 062a2612, 2026-12-26, game f4778b36: Tactician, Green, its Elephant on a7 and two moves to make,
    /// went a7 to a8 and took Yellow's Elephant on c8, rather than a7 to c7, taking the Pawn, and on to c8: "Green
    /// should have gone rook to c7 and then to c8 to take both the pawn and the rook, rather than just the rook"; the
    /// Pawn's cell attacked, the taking was dropped as trading down, though the Elephant would not stay there).
    /// </summary>
    private static bool MovesOnInTurn(DecisionRequest request, GameState after, Piece taker) =>
        after.DecidingSeat == request.Seat
        && request.Rules.LegalActions(after).OfType<MoveAction>()
            .Any(next => after.Position.PieceAt(next.From)?.Id == taker.Id);

    /// <summary>
    /// What the enemies win starting an exchange for the team's piece worth <paramref name="worth"/> on
    /// <paramref name="cell"/>, the team's other pieces attacking the cell taking back.
    /// </summary>
    private static int EnemyWinAt(DecisionRequest request, GameState state, CellId cell, int worth) =>
        Careful.Exchange(
            worth,
            Careful.WorthsOf(request, Careful.AttacksBy(request, state, isAllied: false)[cell]),
            Careful.WorthsOf(
                request,
                Careful.AttacksBy(request, state, isAllied: true)[cell].Where(guard => guard.From != cell)
            )
        );

    /// <summary>
    /// Whether the piece moving is lost where it stands, the enemies winning an exchange for it there, with no move
    /// to a cell they would not win it on: then it is "usually best to take something with" it; but if it may escape,
    /// trading down is weighed as anywhere else (the user, 2026-12-11: "If there is a reasonable escape square that
    /// isn't also attacked or resulting in a boxed in position, it might be worth trying to escape").
    /// </summary>
    private static bool IsLostAnyway(DecisionRequest request, MoveAction taking, int worth) =>
        EnemyWinAt(request, request.State, taking.From, worth) > 0
        && !request.LegalActions.OfType<MoveAction>().Any(escape => escape.From == taking.From
            && request.State.Position.PieceAt(escape.To) is null
            && EnemyWinAt(request, request.Rules.ApplyLegal(request.State, escape).State, escape.To, worth) == 0
        );

    /// <summary>
    /// By how much the team leads its enemies, on the board, by what each piece is worth keeping, and in the points
    /// scored: what the game is won by (the user's report 0af3ba87, 2026-12-31, game b3f81814: Green, Sage, its
    /// Elephant the one piece the dice let move, took Yellow's Horse where a Yellow Pawn took it back, simplifying a
    /// board on which the team stood a little ahead while it trailed Yellow and Red by six points: "after which our
    /// team has no hope"; the user, 2026-12-31: "It probably isn't a good idea to simplify the position when
    /// trailing").
    /// </summary>
    /// <remarks>
    /// Ahead on both or not ahead, the lead is the points if behind on them, else the board: a lead in points does not
    /// excuse what the board would lose (the user's report c09bd335: a Raja for a Horse, "the rule's not absolute",
    /// but only "when you already have a material advantage"), nor one on the board a team behind in points.
    /// </remarks>
    private static (int Points, int Board) StandingOf(DecisionRequest request)
    {
        int Side(SeatId seat) => request.State.Teams.AreAllied(seat, request.Seat) ? 1 : -1;
        int board = request.State.Position.Occupants.Values.Sum(piece =>
            Side(piece.Owner) * request.Rules.KeepingWorthOf(piece.Kind)
        );
        int points = request.State.Scores.Sum(score => Side(score.Key) * score.Value);
        return (points, board);
    }

    /// <summary>
    /// Whether the escape brings a leader back to an army that has none on the board while an ally of its still has
    /// one, commanding it: a dear target made, to be guarded and kept on the run, for what the regent already gave
    /// the army (the user, 2026-12-11: sacrificing a leader helps "if and only if the player has no other leaders on
    /// the board and the ally still has at least one leader", which is why bots bringing leaders back is disliked;
    /// the user's report 3a9df20e, 2026-12-29, game e0b40238: Metis, Green, escaped the user's Fairy General, "worse
    /// than useless, an expensive piece I've had to protect and keep on the run... while breaking coordination of
    /// pieces"). Not, though, a leader of use back at once (the user, 2026-12-29: "a good general rule, but there
    /// should be exceptions"): one that could take an enemy piece no enemy guards, or one whose army's regents are
    /// all about to be lost, the regency ending anyway.
    /// </summary>
    private static bool EndsRegency(DecisionRequest request, EscapeAction escape)
    {
        GameState after = request.Rules.ApplyLegal(request.State, escape).State;
        Piece piece = after.Position.PieceAt(escape.Home)!;
        ImmutableList<Piece> leaders =
            [.. request.State.Position.Occupants.Values.Where(other => request.Rules.IsLeader(other.Kind))];
        int own = leaders.Count(other => other.Owner == piece.Owner);
        ImmutableList<Piece> regents =
        [
            .. leaders.Where(other => other.Owner != piece.Owner
                && request.State.Teams.AreAllied(other.Owner, piece.Owner)
            ),
        ];
        bool isRegency = request.Rules.IsLeader(piece.Kind) & (own == 0) & !regents.IsEmpty;
        return isRegency && !IsOfUseBack(request, after, piece, regents);
    }

    /// <summary>
    /// Whether a leader escaped to <paramref name="after"/> could take an enemy piece no enemy guards, or every
    /// regent commanding its army is one the enemies win by exchange.
    /// </summary>
    private static bool IsOfUseBack(
        DecisionRequest request,
        GameState after,
        Piece piece,
        ImmutableList<Piece> regents
    )
    {
        ImmutableHashSet<PieceId> losing = Careful.LosingOf(request, after);
        ILookup<CellId, Attack> theirs = Careful.AttacksBy(request, after, isAllied: false);
        bool strikes = request.Rules.AttacksOf(after, piece.Owner)
            .Where(attack => attack.Attacker.Id == piece.Id)
            .Any(attack => after.Position.PieceAt(attack.Target) is { } target
                && !after.Teams.AreAllied(target.Owner, piece.Owner)
                && !theirs[attack.Target].Any()
            );
        bool isFalling = regents.All(regent => losing.Contains(regent.Id));
        return strikes | isFalling;
    }

    /// <summary>
    /// What a piece escaping does back on the board: the enemy pieces it could take and the cells it could move to
    /// that no enemy attacks; none if an enemy whose army moves before the piece's takes it first.
    /// </summary>
    private static int EscapeUseOf(DecisionRequest request, EscapeAction escape)
    {
        GameState after = request.Rules.ApplyLegal(request.State, escape).State;
        Piece piece = after.Position.PieceAt(escape.Home)!;
        ImmutableDictionary<SeatId, int> turns = Careful.ArmyTurnsOf(request, after);
        int moves = turns.GetValueOrDefault(piece.Owner, int.MaxValue);
        ILookup<CellId, Attack> theirs = Careful.AttacksBy(request, after, isAllied: false);
        return theirs[escape.Home].Any(attack => turns.GetValueOrDefault(attack.Attacker.Owner, int.MaxValue) < moves)
            ? 0
            : request.Rules.MovesOf(after, piece.Owner)
                .Where(move => move.Attacker.Id == piece.Id)
                .Count(move => after.Position.PieceAt(move.Target) is { } target
                    ? !after.Teams.AreAllied(target.Owner, piece.Owner)
                    : !theirs[move.Target].Any()
                );
    }

    /// <summary>
    /// <paramref name="playable"/>, each promotion, of whatever kind (a field promotion, one for reaching a zone or the
    /// far edge, a Pawn into a piece taken), only in its time (<see cref="Use.IsTimely"/>), and of those of one piece
    /// only the ones of most use (<see cref="Use.Rank"/>), not the dearest (the user, 2026-12-04: "don't promote
    /// because you can as soon as you can, but because you should when you should"; "don't always go for the most
    /// expensive promotion! Consider mobility, whether there is a piece that can be attacked immediately"). A promotion
    /// the bot must make, nothing else left it, it still makes, the one of most use.
    /// </summary>
    private static ImmutableList<GameAction> Timed(DecisionRequest request, ImmutableList<GameAction> playable)
    {
        ImmutableDictionary<PromotionAction, Use> uses = playable.OfType<PromotionAction>()
            .ToImmutableDictionary(promotion => promotion, promotion => UseOf(request, promotion));
        ImmutableList<PromotionAction> promotions = [.. playable.OfType<PromotionAction>()];
        ImmutableList<PromotionAction> timely = [.. promotions.Where(promotion => uses[promotion].IsTimely)];
        bool isForced = timely.IsEmpty && promotions.Count == playable.Count;
        ImmutableHashSet<PromotionAction> kept = [.. Best(isForced ? promotions : timely, uses)];
        return [.. playable.Where(action => action is not PromotionAction promotion || kept.Contains(promotion))];
    }

    /// <summary>
    /// <paramref name="playable"/>, each placing of a hired mercenary only when it is of use now: the piece placed
    /// attacks an enemy no enemy guards, or the team stands less exposed for it, as by blocking an attack (the user's
    /// report 989ad5fa, #858, game e23c0037: "Just because green hired the general, doesn't mean he needed to place it
    /// yet. The general is now a target but is useless as a weapon"). One the bot must make, nothing else left it, it
    /// still makes.
    /// </summary>
    private static ImmutableList<GameAction> Placed(DecisionRequest request, ImmutableList<GameAction> playable)
    {
        ImmutableList<DeployAction> deploys = [.. playable.OfType<DeployAction>()];
        if (deploys.IsEmpty || deploys.Count == playable.Count)
        {
            return playable;
        }

        int exposed = Careful.Exposure(request, request.State);
        ImmutableHashSet<DeployAction> idle = [.. deploys.Where(deploy => !IsOfUse(request, deploy, exposed))];
        return [.. playable.Where(action => action is not DeployAction deploy || !idle.Contains(deploy))];
    }

    /// <summary>
    /// Whether the placing attacks an unguarded enemy; or leaves the team less exposed than now; or, no more exposed,
    /// holds ground, covering at least <see cref="HeldGround"/> cells enemy pieces could move to (the user,
    /// 2026-12-27: "Be sure this also includes area control, not just attack and defense"); or the seat has no
    /// leader on the board, so that its ally moves its army, and only its own seat may place a hire (rules.md §6.1,
    /// §6.2: "placing it makes it available to the regent").
    /// </summary>
    private static bool IsOfUse(DecisionRequest request, DeployAction deploy, int exposed)
    {
        GameState after = request.Rules.ApplyLegal(request.State, deploy).State;
        ILookup<CellId, Attack> guarding = Careful.AttacksBy(request, after, isAllied: false);
        ImmutableList<CellId> covered =
        [
            .. Careful.AttacksBy(request, after, isAllied: true)
                .Where(target => target.Any(attack => attack.From == deploy.Home))
                .Select(target => target.Key),
        ];
        int exposure = Careful.Exposure(request, after);
        ImmutableHashSet<CellId> open =
        [
            .. after.Seats
                .Where(seat => !after.Teams.AreAllied(seat.Id, request.Seat))
                .SelectMany(seat => request.Rules.MovesOf(after, seat.Id))
                .Select(move => move.Target),
        ];
        return covered.Any(cell =>
                after.Position.PieceAt(cell) is { } piece
                && !after.Teams.AreAllied(piece.Owner, request.Seat)
                && !guarding[cell].Any()
            )
            || exposure < exposed
            || (exposure == exposed && covered.Count(open.Contains) >= HeldGround)
            || !request.State.Position.Occupants.Values.Any(piece =>
                piece.Owner == request.Seat && request.Rules.IsLeader(piece.Kind)
            );
    }

    /// <summary>How many cells open to the enemy a piece placed must cover, to be placed for its ground.</summary>
    private const int HeldGround = 2;

    /// <summary>Of each piece's promotions, those of most use.</summary>
    private static IEnumerable<PromotionAction> Best(
        ImmutableList<PromotionAction> promotions,
        ImmutableDictionary<PromotionAction, Use> uses
    ) =>
        promotions.Where(promotion => promotions
            .Where(other => other.Cell == promotion.Cell)
            .All(other => uses[other].Rank.CompareTo(uses[promotion].Rank) <= 0)
        );

    /// <summary>
    /// Whether retiring ends the game at once in a draw (its team left only retired Rajas, and not behind on points:
    /// rules.md §10) while the enemies have more pieces on the board than the team: a lone Raja that plays on can then
    /// only lose the draw, its Raja taken or the points slipping (the user's report of 2026-11-27: Tactician, its ally
    /// retired with the scores level, played on alone for six turns until the enemy pulled ahead, and lost).
    /// </summary>
    private static bool SavesDraw(DecisionRequest request, RetireAction retiring)
    {
        GameState state = request.State;
        int ours = state.Position.Occupants.Values.Count(piece =>
            state.Teams.AreAllied(piece.Owner, request.Seat) && !state.Retired.Contains(piece.Owner)
        );
        int theirs = state.Position.Occupants.Values.Count(piece =>
            !state.Teams.AreAllied(piece.Owner, request.Seat) && !state.Retired.Contains(piece.Owner)
        );
        return theirs > ours && request.Rules.ApplyLegal(state, retiring).State.Outcome is { IsDraw: true };
    }

    /// <summary>
    /// What a promotion would do (<see cref="Use.IsTimely"/>): whether it costs the bot an army it may move now; how
    /// many it wins it command of; how many enemy pieces the piece then attacks; how much further it reaches; and
    /// whether an enemy then attacks it.
    /// </summary>
    internal static Use UseOf(DecisionRequest request, PromotionAction promotion)
    {
        GameState after = request.Rules.ApplyLegal(request.State, promotion).State;
        ImmutableHashSet<SeatId> before = Commanded(request.State, request.LegalActions);
        ImmutableHashSet<SeatId> then = Commanded(after, request.Rules.LegalActions(after));
        ImmutableList<CellId> reach =
        [
            .. Careful.AttacksBy(request, after, isAllied: true)
                .Where(target => target.Any(attack => attack.From == promotion.Cell))
                .Select(target => target.Key),
        ];
        // an enemy counts only if taking it would not lose the exchange: unguarded, or worth as much as the piece
        // that takes it (the user's report fa689c74, #710: a Rook made a Dragon King to attack a guarded General,
        // "the dragon king is worth more than the general")
        ILookup<CellId, Attack> guarding = Careful.AttacksBy(request, after, isAllied: false);
        int worth = request.Rules.KeepingWorthOf(after.Position.PieceAt(promotion.Cell)!.Kind);
        bool IsEnemy(CellId cell) =>
            after.Position.PieceAt(cell) is { } piece && !after.Teams.AreAllied(piece.Owner, request.Seat);
        bool IsLosing(CellId cell) =>
            IsEnemy(cell)
            && guarding[cell].Any(guard => guard.From != cell)
            && request.Rules.KeepingWorthOf(after.Position.PieceAt(cell)!.Kind) < worth;
        int enemies = reach.Count(IsEnemy);
        // and only if the piece may take it this turn: a promotion made at the start of a turn can wait for the next,
        // one more turn of the team coordinated and the enemy less rewarded for taking it (the user, 2026-12-27: "if
        // the leader will be more useful on the next turn, better to wait for the next turn"); dice rolled, the
        // moves left show what it may do with them ("if you rolled the dice before you moved it ... you can use it
        // again on your second movement"); before the roll, its sure moves (a promotion never ends the turn)
        ImmutableHashSet<CellId> takable =
        [
            .. request.Rules.LegalActions(after).OfType<MoveAction>()
                .Where(move => move.From == promotion.Cell)
                .Select(move => move.To),
        ];
        // an enemy throne it may take this turn counts too ("It might be worth taking on the same turn if you can take
        // control of a throne when you do it")
        int thrones = request.Rules.ThronesOf(after)
            .Count(throne => !after.Teams.AreAllied(throne.Key, request.Seat) && takable.Contains(throne.Value));
        int threats = thrones
            + reach.Count(cell => IsEnemy(cell) && !IsLosing(cell) && takable.Contains(cell));
        // reach counts only as attacked allies newly guarded: empty cells are no reason to promote now (the user,
        // 2026-12-27: a Rook made a Dragon King "unnecessary, in danger, and didn't really have many choices about
        // where to go"; "Unless there are pieces I might want to attack or defend immediately surrounding the Dragon
        // King it is better to wait until it is needed rather than put an expensive target on the board and break
        // team coordination and tempo")
        ImmutableHashSet<CellId> guardedBefore =
        [
            .. Careful.AttacksBy(request, request.State, isAllied: true)
                .Where(target => target.Any(attack => attack.From == promotion.Cell))
                .Select(target => target.Key),
        ];
        // a piece that reached nothing before, stuck as a Draughts man on the last row, is freed by its promotion: its
        // reach counts where no enemy covers it, an enemy counting only as above (the user's report ceaf381a, #771:
        // "Why hasn't yellow moved its draught man into the promotion zone and promoted to a heavy?")
        bool isFreed = guardedBefore.IsEmpty;
        int further = reach.Count(cell =>
            cell != promotion.Cell
            && (isFreed
                ? !IsEnemy(cell) && (after.Position.PieceAt(cell) is not null || !guarding[cell].Any())
                : after.Position.PieceAt(cell) is { } ally
                    && after.Teams.AreAllied(ally.Owner, request.Seat)
                    && !guardedBefore.Contains(cell)
                    && guarding[cell].Any())
        );
        // attacked only by an enemy army moving before the piece's own does: a piece of an ally moving first gets away
        // (the designer's plan of 2026-11-26: promoting into a Green piece, which moves before Red attacking it)
        ImmutableDictionary<SeatId, int> turns = Careful.ArmyTurnsOf(request, after);
        Piece promoted = after.Position.PieceAt(promotion.Cell)!;
        int moves = turns.GetValueOrDefault(promoted.Owner, int.MaxValue);
        // but a leader by any enemy at all, a leader lost costing its army (the designer's case of 2026-11-25: a Pawn
        // promoted into an ally's Raja under attack, taken at once); or as the bot counts what an enemy could win, if
        // that is as much as the promotion gains: a heavy forked with a cheap piece, the cheap one lost, is no
        // promotion won (the user's report ceaf381a, 2026-12-23, #771: Yellow's man would not become Red's Manchu
        // Chariot, 24, forked by Black's Grasshopper with Red's Giraffe, 4, which Red moves before Black)
        int risen = Careful.Exposure(request, after) - Careful.Exposure(request, request.State);
        Piece pawn = request.State.Position.PieceAt(promotion.Cell)!;
        bool isAttacked = Careful.AttacksBy(request, after, isAllied: false)[promotion.Cell]
                .Any(attack => request.Rules.IsLeader(promoted.Kind)
                    || turns.GetValueOrDefault(attack.Attacker.Owner, int.MaxValue) < moves
                )
            || (risen > 0
                && risen >= request.Rules.KeepingWorthOf(promoted.Kind) - request.Rules.KeepingWorthOf(pawn.Kind));
        return new(!before.IsSubsetOf(then), then.Count - before.Count, enemies, further, isAttacked)
        {
            Threats = threats,
            Leaders = LedOf(request, after).Count - LedOf(request, request.State).Count,
            Risked = RiskedOn(request, after, promotion.Cell),
            CommandWon = after.Position.Occupants.Values
                .Where(piece => then.Except(before).Contains(piece.Owner))
                .Sum(piece => request.Rules.KeepingWorthOf(piece.Kind)),
            IsTrailing = after.Scores.Sum(score =>
                    (after.Teams.AreAllied(score.Key, request.Seat) ? 1 : -1) * score.Value
                ) <= -request.Rules.ClearLead,
        };
    }

    /// <summary>
    /// What the team would lose, at worst, were the piece on <paramref name="cell"/> taken: its worth, less that of
    /// the cheapest enemy attacking it, should a piece of the team take that one back. Whether the taking would pay
    /// the enemy does not count, as an enemy may take though it should not (the user, 2026-12-24: "It's a different
    /// thing for a player to consider whether the other player ... will come to the same conclusion about the value
    /// of making the attack. A player might still attack even if he/she shouldn't"); but its taker's worth does, a
    /// leader lost to cheap infantry dearer than one lost to a heavy taken back ("If a leader can be taken by cheap
    /// infantry, that's a different consideration then if the leader will be taken by an expensive heavy"). On an
    /// enemy's throne no guard counts, as taking back does not give the throne back (the user, 2026-12-18: "just
    /// being able to take back is not an effective guard").
    /// </summary>
    internal static int RiskedOn(DecisionRequest request, GameState after, CellId cell)
    {
        bool isOnEnemyThrone = request.Rules.ThronesOf(after)
            .Any(throne => throne.Value == cell && !after.Teams.AreAllied(throne.Key, request.Seat));
        bool isGuarded = !isOnEnemyThrone
            && Careful.AttacksBy(request, after, isAllied: true)[cell].Any(guard => guard.From != cell);
        int cheapest = Careful.WorthsOf(request, Careful.AttacksBy(request, after, isAllied: false)[cell])
            .DefaultIfEmpty(0)
            .First();
        return Math.Max(
            0,
            request.Rules.KeepingWorthOf(after.Position.PieceAt(cell)!.Kind) - (isGuarded ? cheapest : 0)
        );
    }

    /// <summary>
    /// Whether the action lets an ally's piece, not a leader, escape while an enemy holds that ally's throne: back on
    /// the board, it is the occupier's to move (rules.md §6.3), to lose or turn on the team (the user's report of
    /// 2026-12-04: Sage, Green, let the user's Boat escape into a corner where it had nowhere to go but to be taken,
    /// and Yellow, on the user's throne, moved it where it was; "Generally speaking it is probably stupid to help an
    /// ally's piece other than a raja escape while the allied throne is occupied"; Green's own Boat, which Yellow
    /// could not move, could have escaped instead). The piece may be a prisoner, or one that fled the board, held by no
    /// one, which comes back as a prisoner escapes (the arena of 2026-12-05 and 2026-12-10, crashed mid-game with
    /// "Sequence contains no matching element": only prisoners were looked among).
    /// </summary>
    private static bool FreesForTheOccupier(DecisionRequest request, GameAction action)
    {
        GameState state = request.State;
        return action is EscapeAction escape
            && state.Prisoners.Select(held => held.Piece).Concat(state.Fled).First(held => held.Id == escape.Piece)
                is var piece
            && piece.Owner != request.Seat
            && state.Teams.AreAllied(piece.Owner, request.Seat)
            && !request.Rules.IsLeader(piece.Kind)
            && request.Rules.Thrones.TryGetValue(piece.Owner, out CellId throne)
            && state.Position.PieceAt(throne) is { } occupier
            && !state.Teams.AreAllied(occupier.Owner, piece.Owner);
    }

    /// <summary>The armies of the bot's team with a leader on the board.</summary>
    private static ImmutableHashSet<SeatId> LedOf(DecisionRequest request, GameState state) =>
    [
        .. state.Position.Occupants.Values
            .Where(piece => state.Teams.AreAllied(piece.Owner, request.Seat) && request.Rules.IsLeader(piece.Kind))
            .Select(piece => piece.Owner),
    ];

    /// <summary>What a promotion would do, from <see cref="UseOf"/>.</summary>
    internal sealed record Use(bool LosesCommand, int Won, int Enemies, int Further, bool IsAttacked)
    {
        /// <summary>
        /// How many of the team's armies the promotion gives back a leader (the designer's case of 2026-11-25: an
        /// ally's Raja promoted into, when safe, "an ally's leader back on the board").
        /// </summary>
        public int Leaders { get; init; }

        /// <summary>
        /// Whether the promotion is worth making now, for what the piece would do, not what it would be worth: never
        /// if it costs the bot an army it may move now (a leader made for an ally whose army the bot commands while
        /// it has none, rules.md §6.1b), nor while an enemy would attack it, no dearer target, unless, winning
        /// command, it is worth the risk (<see cref="IsWorthTheRisk"/>): a leader made only to be taken gives the
        /// enemy its points (the user, 2026-12-24: a team with no leader making one "really also needs to depend on
        /// whether the piece is likely to survive capture, otherwise you are just giving the other team points"); then
        /// if it wins the bot command of another army, as regency over a leaderless ally; or if it then attacks an
        /// enemy piece, a weapon, or reaches further, as a piece that may then leave its palace. An army's leader given
        /// back is no reason by itself: it splits a team led already (<see cref="SplitsCommand"/>, dropped before),
        /// and a team's first wins command. Otherwise the bot waits for the right time, if it ever comes (the user's
        /// report of 2026-12-04: Naresuan, commanding the user's leaderless army, promoted the user's guard on its
        /// exposed throne to Silver General, which "immediately broke N's ability to coordinate our pieces": "A piece
        /// is not worth more just by existing - we don't get points for existence. It's only worth more as a target or
        /// as a weapon"; "there could be valid reasons to promote even when it won't attack right away. The attack
        /// might be several moves in the future. Or, I may want a piece that can leave the palace ... I might have
        /// wanted to promote it so I could have taken regency").
        /// </summary>
        public bool IsTimely =>
            !this.LosesCommand
            && ((this.Won > 0 && (!this.IsAttacked || this.IsWorthTheRisk))
                || (!this.IsAttacked && this.Threats + this.Further > 0));

        /// <summary>
        /// The enemy pieces the promoted piece would attack that it could take without losing the exchange: unguarded,
        /// or worth as much as it is; neither these nor its further reach count an enemy it would lose to take (the
        /// user's report fa689c74, #710, Proposed: Yellow's Rook made a Dragon King "too soon", to attack a guarded
        /// General, "the dragon king is worth more than the general"). <see cref="Enemies"/> still ranks a piece's
        /// promotions.
        /// </summary>
        public int Threats { get; init; }

        /// <summary>
        /// Whether a piece made to win command, though attacked, is worth the risk, risk weighed against reward (the
        /// user, 2026-12-24: "If a leader can be taken by cheap infantry, that's a different consideration then if
        /// the leader will be taken by an expensive heavy"; "How large is the point spread and how urgent is it to
        /// close that gap?"), Proposed: the team would lose nothing, at worst, were it taken (<see cref="Risked"/>), as
        /// when each enemy that could take it is as dear and would be taken back; or, the team trailing by a clear
        /// lead, it risks less than the armies it wins command of are worth (<see cref="CommandWon"/>).
        /// </summary>
        private bool IsWorthTheRisk =>
            this.Risked == 0 || (this.IsTrailing && this.Risked < this.CommandWon);

        /// <summary>What the team would lose at worst were the promoted piece taken (<see cref="RiskedOn"/>).</summary>
        public int Risked { get; init; }

        /// <summary>What the pieces of the armies the promotion wins the bot command of are worth to keep.</summary>
        public int CommandWon { get; init; }

        /// <summary>Whether the bot's team trails on points by the ruleset's clear lead or more.</summary>
        public bool IsTrailing { get; init; }

        /// <summary>
        /// How the promotion ranks among a piece's others, most use first: keeping command, then winning it, then not
        /// attacked, then the enemies attacked, then the further reach, then the leaders given back; never the worth. A
        /// weapon before a leader (the user's report 09f8c389, 2026-12-11, #634: Green, regent of the user's army,
        /// promoted the user's Pawn into the user's Raja, not their Elephant, which would have attacked two enemy
        /// pieces; "Why ... is green still giving me a king instead of a rook!").
        /// </summary>
        public (bool, int, bool, int, int, int) Rank =>
            (!this.LosesCommand, this.Won, !this.IsAttacked, this.Enemies, this.Further, this.Leaders);
    }

    /// <summary>The armies whose pieces the seat deciding may move, as <paramref name="legal"/> lets it.</summary>
    private static ImmutableHashSet<SeatId> Commanded(GameState state, ImmutableList<GameAction> legal) =>
    [
        .. legal.OfType<MoveAction>()
            .Select(move => state.Position.PieceAt(move.From)?.Owner)
            .OfType<SeatId>(),
    ];

    /// <summary>
    /// Whether the action takes a piece of the bot's own team: moves onto it, and it is gone from the board after. Not
    /// a swap back to back (rules.md §3), which moves onto an ally's piece but leaves it on the board, behind (the
    /// bots never swapped, every such move counted a taking, till 2026-11-25).
    /// </summary>
    private static bool TakesOwnTeam(DecisionRequest request, GameAction action) =>
        action is MoveAction move
        && request.State.Position.PieceAt(move.To) is { } taken
        && request.State.Teams.AreAllied(taken.Owner, request.Seat)
        && request.Rules.ApplyLegal(request.State, action).State.Position.Occupants.Values
            .All(piece => piece.Id != taken.Id);
}
