using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// What a position is worth to the bot's team, as Sage sees it: a weighted sum (<see cref="SageWeights"/>)
/// of what any ruleset lets it count - points, pieces, leaders, prisoners and thrones, each the bot's own, its
/// allies' and its enemies', weighed apart (<see cref="Sided"/>) - less the worst an enemy could win next (as
/// <see cref="Careful"/> counts it, weighed at least as such a loss would cost: <see cref="ExposureWeight"/>), plus
/// what the team could still win once its enemies have moved (each saving what it can: <see cref="Threats"/>), and
/// how many cells its pieces attack, and its enemies'; and of the ruleset's own measures
/// (<see cref="IPositionMeasuring"/>), each side's, as far as the weights weigh them; and, in an endgame, how hard
/// the team presses the enemy's leaders (<see cref="Endgame"/>). A game over is worth its result, by far more than
/// any of that.
/// </summary>
internal static class Appraisal
{
    private const double Decided = 1000;

    public static double ValueOf(DecisionRequest request, GameState state, SageWeights weights) =>
        state.Outcome is { } outcome
            ? ResultOf(request, outcome) + Score(request, state).Net
            : Judged(
                request,
                state,
                weights,
                Careful.AttacksBy(request, state, isAllied: true),
                Careful.AttacksBy(request, state, isAllied: false)
            );

    /// <summary>
    /// What Sage counts in a position, unweighted: the points, pieces, leaders, prisoners and thrones, the
    /// worst an enemy could win next (as a loss), the most the team could, its mobility, and then each of
    /// the ruleset's own measures, in its order; each the team's less its enemies' (<see cref="Sided.Net"/>). For a
    /// learner to weigh as it learns to.
    /// </summary>
    public static ImmutableList<double> FeaturesOf(DecisionRequest request, GameState state)
    {
        ILookup<CellId, Attack> ours = Careful.AttacksBy(request, state, isAllied: true);
        ILookup<CellId, Attack> theirs = Careful.AttacksBy(request, state, isAllied: false);
        ImmutableList<double> measures = request.Rules is IPositionMeasuring measuring
            ? [.. Measures(request, state, measuring).Select(measure => measure.Net)]
            : [];
        return
        [
            Score(request, state).Net, Material(request, state).Net, Leaders(request, state).Net,
            Prisoners(request, state).Net, Thrones(request, state).Net, -Careful.Exposure(request, state, theirs, ours),
            Chances(request, state, ours, theirs), Mobility(request, ours, theirs).Net, .. measures,
        ];
    }

    private static double ResultOf(DecisionRequest request, GameOutcome outcome) =>
        (outcome.Winners.IsEmpty, outcome.Winners.Contains(request.Seat)) switch
        {
            (true, _) => 0,
            (_, true) => Decided,
            _ => -Decided,
        };

    /// <summary>Each side's points.</summary>
    private static Sided Score(DecisionRequest request, GameState state) =>
        Tally(request, state, state.Scores.Select(score => (score.Key, (double)score.Value)));

    /// <summary>
    /// What each side's pieces are worth: those on the board, and those hired, still to be placed, which are as much
    /// its own (the user's report 6cca5192, 2026-12-11: Oberon, counting a Gold General it had hired as nothing till
    /// placed, placed it rather than take a Chancellor left free beside its Courtier).
    /// </summary>
    private static Sided Material(DecisionRequest request, GameState state) =>
        Tally(
            request,
            state,
            state.Position.Occupants.Values
                .Concat(state.Hired)
                .Select(piece => (piece.Owner, (double)request.Rules.WorthOf(piece.Kind)))
        );

    /// <summary>How many leaders each side has on the board.</summary>
    private static Sided Leaders(DecisionRequest request, GameState state) =>
        Tally(
            request,
            state,
            state.Position.Occupants.Values
                .Where(piece => request.Rules.IsLeader(piece.Kind))
                .Select(piece => (piece.Owner, 1d))
        );

    /// <summary>What the pieces each side holds of others not its allies are worth.</summary>
    private static Sided Prisoners(DecisionRequest request, GameState state) =>
        Tally(
            request,
            state,
            state.Prisoners
                .Where(prisoner => !state.Teams.AreAllied(prisoner.Piece.Owner, prisoner.Holder))
                .Select(prisoner => (prisoner.Holder, (double)request.Rules.WorthOf(prisoner.Piece.Kind)))
        );

    /// <summary>
    /// How many thrones not their allies' each side's leaders sit on; each by what it controls, if
    /// <paramref name="byStake"/> (<see cref="Hunting.ThronesByStake"/>).
    /// </summary>
    private static Sided Thrones(DecisionRequest request, GameState state, bool byStake = false) =>
        Tally(
            request,
            state,
            request.Rules.ThronesOf(state)
                .Select(throne => (Throne: throne.Key, Occupant: state.Position.PieceAt(throne.Value)))
                .Where(held => held.Occupant is not null
                    && request.Rules.IsLeader(held.Occupant.Kind)
                    && !state.Teams.AreAllied(held.Occupant.Owner, held.Throne)
                )
                .Select(held => (
                    held.Occupant!.Owner,
                    byStake ? 1 + (Careful.StakeOf(request.Rules, state, held.Throne) / (double)Hunting.StakeUnit) : 1d
                ))
        );

    /// <summary>
    /// How many cells each side's pieces attack: the bot's own; those its allies' attack besides; and its enemies'.
    /// </summary>
    private static Sided Mobility(DecisionRequest request, ILookup<CellId, Attack> ours, ILookup<CellId, Attack> theirs)
    {
        int own = ours.Count(cell => cell.Any(attack => attack.Attacker.Owner == request.Seat));
        return new Sided(own, ours.Count - own, theirs.Count);
    }

    /// <summary>
    /// What the bot's development is worth (<see cref="Hunting.Develops"/>), what its pieces developed
    /// (<see cref="Developed"/>) are worth counted as d of its army's n: 2d - d²/n, so that a piece brought out counts
    /// twice its worth to an army none of whose pieces are, once to an army half out, and next to nothing to one all
    /// out; by worth, so that it weighs alike in games whose pieces are dear and cheap (the user,
    /// 2026-12-27: whether a sure developing move beats a long shot depends on "How well developed is the army
    /// already?", and once it is mature, "movement for movement's sake should not be worth anything").
    /// </summary>
    internal static double Development(
        DecisionRequest request,
        GameState state,
        ILookup<CellId, Attack> ours,
        ILookup<CellId, Attack> theirs
    )
    {
        double army = ArmyOf(request, state).Sum(occupant => request.Rules.WorthOf(occupant.Value.Kind));
        double developed = Developed(request, state, ours, theirs)
            .Sum(occupant => request.Rules.WorthOf(occupant.Value.Kind));
        return army == 0 ? 0 : (2 * developed) - (developed * developed / army);
    }

    /// <summary>
    /// How many rows in from its army's own edge count as home (<see cref="Developed"/>), where neither the game
    /// nor its ruleset says how many an army starts in (<see cref="GameState.StartRows"/>).
    /// </summary>
    internal const int HomeRows = 2;

    /// <summary>
    /// How many of the cheapest pieces beside the team's leaders and thrones count as their shields
    /// (<see cref="Developed"/>), attacked yet or not: the dealt infantry starts as a screen, which development must
    /// partly dismantle, letting the heavies out, while it keeps somewhere the leader can hide (the user, 2026-12-28:
    /// "you might want preserve a couple shields and wait until later to figure out where your leader will take
    /// shelter").
    /// </summary>
    internal const int ShieldsKept = 2;

    /// <summary>
    /// How many of the bot's own pieces, its leaders aside (<see cref="ArmyOf"/>), are developed
    /// (<see cref="Hunting.Develops"/>): at work where they stand, attacking an enemy piece, guarding one of the
    /// team's that is attacked, a leader, or out in the field (a home block guarding itself is not at work),
    /// one of the <see cref="ShieldsKept"/> beside a leader of the team or one of its thrones, or the hurdle
    /// the team's artillery jumps to attack (<see cref="HurdlesOf"/>), as a piece may be by staying put (the user,
    /// 2026-12-27); or out of its <see cref="HomeRows"/> and not stranded there, guarded by the team
    /// or where no enemy attacks it (the user, 2026-12-27: "a movement that leaves a piece isolated and helpless
    /// might be development, but that's not good development"). So the count stops growing once the army is out and
    /// working: moving then gains nothing by it.
    /// </summary>
    internal static IEnumerable<KeyValuePair<CellId, Piece>> Developed(
        DecisionRequest request,
        GameState state,
        ILookup<CellId, Attack> ours,
        ILookup<CellId, Attack> theirs
    )
    {
        if (state.Seats.FirstOrDefault(each => each.Id == request.Seat) is not { } seat)
        {
            return [];
        }

        Direction back = new(-seat.Forward.First, -seat.Forward.Second);
        int home = state.StartRows ?? request.Rules.StartRows ?? HomeRows;
        ImmutableHashSet<CellId> working =
        [
            .. ours
                .Where(attacked => state.Position.Occupants.TryGetValue(attacked.Key, out Piece? target)
                    && (!state.Teams.AreAllied(target.Owner, request.Seat)
                        || theirs.Contains(attacked.Key)
                        || request.Rules.IsLeader(target.Kind)
                        || RowsBehind(request, attacked.Key, back) >= home)
                )
                .SelectMany(attacked => attacked)
                .Where(attack => attack.Attacker.Owner == request.Seat && attack.From != attack.Target)
                .Select(attack => attack.From),
        ];
        ImmutableList<CellLayout> leaders =
        [
            .. state.Position.Occupants
                .Where(occupant => state.Teams.AreAllied(occupant.Value.Owner, request.Seat)
                    && request.Rules.IsLeader(occupant.Value.Kind)
                )
                .Select(occupant => request.Rules.Topology.LayoutOf(occupant.Key)),
            .. request.Rules.ThronesOf(state)
                .Where(throne => state.Teams.AreAllied(throne.Key, request.Seat))
                .Select(throne => request.Rules.Topology.LayoutOf(throne.Value)),
        ];
        ImmutableHashSet<CellLayout> hurdles = HurdlesOf(request, state, ours);
        ImmutableHashSet<CellId> shields =
        [
            .. ArmyOf(request, state)
                .Where(occupant => IsBeside(request.Rules.Topology.LayoutOf(occupant.Key), leaders))
                .OrderBy(occupant => request.Rules.WorthOf(occupant.Value.Kind))
                .Take(ShieldsKept)
                .Select(occupant => occupant.Key),
        ];
        return ArmyOf(request, state).Where(occupant => working.Contains(occupant.Key)
                || hurdles.Contains(request.Rules.Topology.LayoutOf(occupant.Key))
                || shields.Contains(occupant.Key)
                || (RowsBehind(request, occupant.Key, back) >= home
                    && (!theirs.Contains(occupant.Key)
                        || ours[occupant.Key].Any(guard => guard.From != occupant.Key)))
        );
    }

    /// <summary>
    /// The bot's own pieces that may be developed: all but its leaders, whose wandering off is no development (the
    /// user: the trouble with a Raja is "suicide runs and vacations while the army idles").
    /// </summary>
    private static IEnumerable<KeyValuePair<CellId, Piece>> ArmyOf(DecisionRequest request, GameState state) =>
        state.Position.Occupants.Where(occupant => occupant.Value.Owner == request.Seat
            && !request.Rules.IsLeader(occupant.Value.Kind)
        );

    /// <summary>
    /// Where the team's artillery finds the pieces it jumps over to attack an enemy piece (the user, 2026-12-27:
    /// "artillary needs pieces to jump over"): each cell, on the line between the gun and its target, that a piece
    /// stands on.
    /// </summary>
    private static ImmutableHashSet<CellLayout> HurdlesOf(
        DecisionRequest request,
        GameState state,
        ILookup<CellId, Attack> ours
    )
    {
        ImmutableHashSet<CellLayout> occupied =
            [.. state.Position.Occupants.Keys.Select(request.Rules.Topology.LayoutOf)];
        return
        [
            .. ours
                .Where(attacked => state.Position.Occupants.TryGetValue(attacked.Key, out Piece? target)
                    && !state.Teams.AreAllied(target.Owner, request.Seat)
                )
                .SelectMany(attacked => attacked)
                .Where(attack => request.Rules.IsArtillery(attack.Attacker.Kind))
                .SelectMany(attack => Between(
                    request.Rules.Topology.LayoutOf(attack.From),
                    request.Rules.Topology.LayoutOf(attack.Target)
                ))
                .Where(occupied.Contains),
        ];
    }

    /// <summary>
    /// The cells strictly between two on one straight line, as laid out, as artillery attacks along one.
    /// </summary>
    private static IEnumerable<CellLayout> Between(CellLayout from, CellLayout to)
    {
        double dx = to.X - from.X;
        double dy = to.Y - from.Y;
        int steps = (int)Math.Max(Math.Abs(dx), Math.Abs(dy));
        return Enumerable.Range(1, Math.Max(0, steps - 1))
                .Select(step => new CellLayout(
                    from.X + (Math.Sign(dx) * step),
                    from.Y + (Math.Sign(dy) * step),
                    from.Shape
                ));
    }

    /// <summary>Whether <paramref name="cell"/> stands next to one of <paramref name="leaders"/>, not on it.</summary>
    private static bool IsBeside(CellLayout cell, ImmutableList<CellLayout> leaders) =>
        leaders.Any(leader => cell != leader
            && Math.Max(Math.Abs(cell.X - leader.X), Math.Abs(cell.Y - leader.Y)) <= 1
        );

    /// <summary>How many cells lie behind <paramref name="cell"/>, stepping <paramref name="back"/>.</summary>
    private static int RowsBehind(DecisionRequest request, CellId cell, Direction back) =>
        request.Rules.Topology.Step(cell, back) is { } behind ? 1 + RowsBehind(request, behind, back) : 0;

    /// <summary>
    /// How many cells each side controls (<see cref="Hunting.Controls"/>): a cell is the team's if it attacks it with
    /// a piece no dearer than the cheapest of its enemies' attacking it, if any do, so that no enemy piece may safely
    /// go there; the bot's own, if one of its own pieces is among the cheapest; its allies', else. A cell is its
    /// enemies' alike. A cell both sides attack with pieces alike in worth is both sides': neither may go there freely.
    /// </summary>
    internal static Sided Control(DecisionRequest request, ILookup<CellId, Attack> ours, ILookup<CellId, Attack> theirs)
    {
        int own = 0;
        int ally = 0;
        foreach (IGrouping<CellId, Attack> cell in ours)
        {
            int cheapest = cell.Min(attack => request.Rules.KeepingWorthOf(attack.Attacker.Kind));
            if (theirs[cell.Key].All(attack => request.Rules.KeepingWorthOf(attack.Attacker.Kind) >= cheapest))
            {
                bool isOwn = cell.Any(attack =>
                    attack.Attacker.Owner == request.Seat
                    && request.Rules.KeepingWorthOf(attack.Attacker.Kind) == cheapest
                );
                own += isOwn ? 1 : 0;
                ally += isOwn ? 0 : 1;
            }
        }

        int enemy = theirs.Count(cell =>
        {
            int cheapest = cell.Min(attack => request.Rules.KeepingWorthOf(attack.Attacker.Kind));
            return ours[cell.Key].All(attack => request.Rules.KeepingWorthOf(attack.Attacker.Kind) >= cheapest);
        });
        return new Sided(own, ally, enemy);
    }

    /// <summary>
    /// The most the team could gain by promoting a piece before its enemies move again: the enemy's
    /// <see cref="Careful.PromotionThreat"/>, seen from an enemy's seat, the enemies' attacks
    /// (<paramref name="theirs"/>) guarding against it; nothing, with no enemy. So taking the enemy piece that blocks
    /// an ally's Pawn from promoting counts (the user, 2026-11-28: take "the one blocking an ally's Pawn from
    /// promoting, before a dearer piece far from anything").
    /// </summary>
    private static double Promotions(DecisionRequest request, GameState state, ILookup<CellId, Attack> theirs) =>
        state.Seats.FirstOrDefault(seat => !state.Teams.AreAllied(seat.Id, request.Seat)) is { } enemy
            ? Careful.PromotionThreat(request with { Seat = enemy.Id }, state, theirs)
            : 0;

    /// <summary>
    /// A game not over, as the weights weigh it, from one count of what each side attacks: the team's
    /// (<paramref name="ours"/>) and its enemies' (<paramref name="theirs"/>), which the exposure, the chances (the
    /// most the team could win next, by starting an exchange where an enemy piece stands) and mobility
    /// (<see cref="Mobility"/>) all count from.
    /// </summary>
    private static double Judged(
        DecisionRequest request,
        GameState state,
        SageWeights weights,
        ILookup<CellId, Attack> ours,
        ILookup<CellId, Attack> theirs
    ) =>
        (weights.Score.Weigh(Score(request, state)) * (1 + (weights.Hunting.Clock * Endgame.ClockOf(request, state))))
            + weights.Material.Weigh(Material(request, state))
            + weights.Leaders.Weigh(Leaders(request, state))
            + weights.Prisoners.Weigh(Prisoners(request, state))
            + weights.Thrones.Weigh(Thrones(request, state, weights.Hunting.ThronesByStake))
            + (weights.Hunting.SeizesThrones
                ? weights.Thrones.Own
                    * Careful.SeizeShare
                    * Careful.ThroneChance(request, state, ours, theirs, weights.Hunting.ThronesByStake)
                : 0)
            - (ExposureWeight(weights)
                * (Careful.Exposure(
                        request,
                        state,
                        theirs,
                        ours,
                        weights.Hunting.Forestalls,
                        weights.Hunting.Mercenaries,
                        weights.Hunting.Lures,
                        weights.Hunting.SavesSurely,
                        weights.Hunting.SavesFromConversion
                    )
                    + Careful.EscapeThreat(request, state)
                    + Careful.PromotionThreat(request, state, ours)
                    + (weights.Hunting.AlliedThrones ? Careful.AlliedThroneThreat(request, state, theirs) : 0)
                    + (weights.Hunting.Forks ? Careful.ForkThreat(request, state, theirs, ours) : 0)
                    + (weights.Hunting.Traps ? Careful.TrapThreat(request, state, theirs, ours) : 0)
                    + (weights.Hunting.Regents ? Careful.RegentThreat(request, state, theirs, ours) : 0)
                    + (weights.Hunting.GuardsThrone ? Careful.ThroneGuard(request, state, ours) : 0)))
            + ThreatsWeighed(Threats(request, state, ours, theirs, weights.Hunting.Batteries), weights)
            + (weights.Chances
                * (Promotions(request, state, theirs)
                    + Careful.ConversionChance(request, state)
                    + Careful.CustodyChance(request, state, ours)
                    + (weights.Hunting.SetsTraps ? TrapShare * Careful.TrapChance(request, state, ours, theirs) : 0)
                    + (weights.Hunting.Batteries ? BatteryPressure(request, state, ours, theirs) : 0)))
            + weights.Mobility.Weigh(Mobility(request, ours, theirs))
            + (weights.Hunting.Controls > 0 ? weights.Hunting.Controls * Control(request, ours, theirs).Net : 0)
            + (weights.Hunting.Develops > 0 ? weights.Hunting.Develops * Development(request, state, ours, theirs) : 0)
            - (weights.Hunting.Converges > 0 ? weights.Hunting.Converges * Careful.ConvergeCost(request, state) : 0)
            + (weights.Hunting.Manpower ? ManpowerShare * WonOver(request, state) : 0)
            + Measured(request, state, weights)
            + (PerMarch * Endgame.ScaleOf(weights) * March(request, state))
            + (Endgame.IsEndgame(request.Rules, state)
                || (weights.Hunting.Finishes && Endgame.IsLopsided(request, state))
                ? Endgame.Pressure(request, state, ours, Endgame.ScaleOf(weights), weights.Hunting)
                : 0);

    /// <summary>
    /// How much more than its worth a piece won over from an enemy counts, with <see cref="Hunting.Manpower"/>: three
    /// quarters, so that converting a piece counts above taking it, its points and its prisoner (at half) besides
    /// (Proposed, on report 13a07656: a Nightrider of 12 taken, 30; converted, 33).
    /// </summary>
    private const double ManpowerShare = 0.75;

    /// <summary>
    /// What each step a piece has come nearer its promotion counts, by the weight of a quarter of a point of material,
    /// a whole way about a quarter of a point (Proposed), low, as the user asks (2027-01-01: "should always be
    /// considered, but it should be relatively low priority... Probably among the last things considered before
    /// trades if no other important moves are found"), so that it decides among moves otherwise about as good,
    /// from however far off: so that a piece with the way open marches on rather than idle (the user, 2027-01-01, on
    /// report 86c113e6: "for an intelligent bot to be idling because promotion seems 'too far away' when
    /// little/nothing is blocking the path is ridiculous"; "If playing on a 1000x1000 board, pieces should still want
    /// promotions"), for a promotion is an option worth having, even if not taken, and a march ties down the enemies
    /// who would stop it. A march that would not survive counts its loss besides, as any move does.
    /// </summary>
    public const double PerMarch = 0.25;

    /// <summary>
    /// How far the team's pieces have come on their way to promotion, less its enemies': for each piece that could
    /// step nearer its promotion, onto an empty cell or taking an enemy there (the user, 2027-01-01: "Many pieces
    /// capture where they land"), side / (side + steps), the side being as many cells as the square root of the
    /// board's: so each step nearer counts, however far off, and a whole march about as much on any board, rather
    /// than a piece far off on a great board counting as many pieces (Proposed); not one blocked where it stands,
    /// whose march is going nowhere till what stands in its way moves; nor one attacked where it stands with no other
    /// piece of its side guarding it, whose march would not survive: so pieces march together, each guarding the next
    /// (the user, 2027-01-01: "Pieces shouldn't race ahead trying to get those promotions, but try to work together to
    /// survive the journey"), yet one with none to guard it still marches where nothing attacks it. An enemy's march
    /// counts whether or not the team attacks it: that it may be taken counts already, as a chance (report c5538e91:
    /// counted twice, it drew Metis to take Red's Raja and leave its own attacked).
    /// </summary>
    internal static double March(DecisionRequest request, GameState state)
    {
        double side = Math.Sqrt(request.Rules.Topology.Cells.Count);
        ILookup<CellId, Attack> ours = Careful.AttacksBy(request, state, isAllied: true);
        ILookup<CellId, Attack> theirs = Careful.AttacksBy(request, state, isAllied: false);
        bool Survives(CellId cell, bool isOurs) =>
            !isOurs || !theirs[cell].Any() || ours[cell].Any(guard => guard.From != cell);
        return state.Position.Occupants
            .Where(occupant => !state.Retired.Contains(occupant.Value.Owner))
            .Sum(occupant => request.Rules.StepsToPromotion(state, occupant.Key) is { } steps
                && Survives(occupant.Key, state.Teams.AreAllied(occupant.Value.Owner, request.Seat))
                && request.Rules.MovesAt(state, occupant.Value.Owner, occupant.Key)
                    .Any(move => (state.Position.PieceAt(move.Target) is not { } there
                            || !state.Teams.AreAllied(there.Owner, occupant.Value.Owner))
                        && request.Rules.StepsToPromotion(
                                state with { Position = state.Position.Relocate(occupant.Key, move.Target) },
                                move.Target
                            ) < steps
                    )
                ? (state.Teams.AreAllied(occupant.Value.Owner, request.Seat) ? 1 : -1) * side / (side + steps)
                : 0
            );
    }

    /// <summary>
    /// What the team's pieces on the board that started in an enemy army are worth: none, in a game whose starting
    /// position is not kept.
    /// </summary>
    private static double WonOver(DecisionRequest request, GameState state)
    {
        ImmutableDictionary<PieceId, SeatId> started =
            state.Start?.Occupants.Values.ToImmutableDictionary(piece => piece.Id, piece => piece.Owner)
            ?? [];
        return state.Position.Occupants.Values
            .Where(piece => state.Teams.AreAllied(piece.Owner, request.Seat)
                && started.TryGetValue(piece.Id, out SeatId first)
                && !state.Teams.AreAllied(first, request.Seat)
            )
            .Sum(piece => (double)request.Rules.WorthOf(piece.Kind));
    }

    /// <summary>
    /// How much the worst an enemy could win next weighs: as the weights say, but never less than such a loss would
    /// cost once made, the enemy's points up and the team's pieces down by as much (Proposed, on the user's game of
    /// 2026-11-27: Sage's learned weights counted a Horse taken at 2.4 a point, the Rook it left to two Pawns at 1.3,
    /// so that it gave its Rook for a Horse; "the bots do not adequately value position above points").
    /// </summary>
    private static double ExposureWeight(SageWeights weights) =>
        Math.Max(weights.Exposure, weights.Score.Enemy + Math.Max(weights.Material.Own, weights.Material.Ally));

    /// <summary>
    /// The threats as the weights weigh them: what the enemies may not save (<see cref="Threats"/>' left, on average
    /// over how their dice may fall) as the gain it is once made, the team's points up and an enemy's pieces down by as
    /// much, but never less than the chances weigh it; their turns spent saving the rest, as chances. So a fork, a
    /// discovered attack or a battery that wins a piece counts as losing one would, not as a hope (the user's report
    /// bbd810c1, 2026-12-29: Red's Horse, 33 to 56, would attack a Black Cannon and Green's Queen, and Yellow, moving
    /// Red's army before Green, would take the Queen; Sun Tzu counted it at 0.3 a point, and rolled; "recognizing and
    /// leveraging/avoiding batteries/discoveries/forks"; and, of a discount guessed: "I'm doubtful whether/how-well a
    /// fixed value can work for a fork given all the nuances of the game").
    /// </summary>
    private static double ThreatsWeighed((double Left, double Tempo) threats, SageWeights weights) =>
        (Math.Max(weights.Chances, weights.Score.Own + weights.Material.Enemy) * threats.Left)
            + (weights.Chances * threats.Tempo);

    /// <summary>
    /// The ruleset's own measures, each side's, as the weights weigh them; not measured at all when the weights
    /// weigh none of them, as some take long to count (a ruleset's pieces' moves, say).
    /// </summary>
    private static double Measured(DecisionRequest request, GameState state, SageWeights weights) =>
        (request.Rules, weights.Measures.Values.Any(weight => weight != default)) switch
        {
            (IPositionMeasuring measuring, true) => measuring.Measures
                .Zip(Measures(request, state, measuring))
                .Sum(measured => weights.Measures.GetValueOrDefault(measured.First).Weigh(measured.Second)),
            _ => 0,
        };

    /// <summary>Each side's measures, in the order the ruleset offers them: each seat's counted once.</summary>
    private static IEnumerable<Sided> Measures(DecisionRequest request, GameState state, IPositionMeasuring measuring)
    {
        ImmutableList<(SeatId Seat, ImmutableList<double> Measures)> measured =
            [.. state.Seats.Select(seat => (seat.Id, measuring.MeasuresOf(state, seat.Id)))];
        return measuring.Measures.Select((_, at) =>
            Tally(request, state, measured.Select(each => (each.Seat, each.Measures[at])))
        );
    }

    /// <summary>
    /// The most the team could win next by starting an exchange where an enemy piece stands, as if no enemy moved
    /// first: what a learner was taught to weigh (<see cref="FeaturesOf"/>), and so kept as it was.
    /// </summary>
    private static int Chances(
        DecisionRequest request,
        GameState state,
        ILookup<CellId, Attack> ours,
        ILookup<CellId, Attack> theirs
    ) =>
        state.Position.Occupants
            .Where(occupant => !state.Teams.AreAllied(occupant.Value.Owner, request.Seat))
            .Select(occupant => Careful.Exchange(
                request.Rules.WorthOf(occupant.Value.Kind),
                Careful.WorthsOf(request, ours[occupant.Key]),
                Careful.WorthsOf(request, theirs[occupant.Key])
            ))
            .Append(0)
            .Max();

    /// <summary>
    /// What fleeing costs an enemy, as a share of what the piece it saves is worth: its turn, spent saving the piece
    /// rather than on its own plans (Proposed).
    /// </summary>
    private const double Tempo = 0.25;

    /// <summary>
    /// How much of what a trap the team could set next would win counts now (<see cref="Hunting.SetsTraps"/>): half,
    /// as the enemy moves first and may see it coming (Proposed).
    /// </summary>
    private const double TrapShare = 0.5;

    /// <summary>
    /// What the team may still win, once its enemies have moved, by starting an exchange where an enemy piece stands
    /// (Proposed; the user's rulings of 2026-11-12, that threatened pieces move before they can be taken, and that a
    /// fork of two enemies' pieces is worth making). Every enemy moves before the bot's next turn, so: a piece
    /// threatened that could itself take one of the team's will take it and be gone, and wins the team nothing; and
    /// each enemy saves the piece it would lose most that has somewhere safe to flee to (<see cref="Threat"/>), unless
    /// an ally attacking it moves first, on its own turn or by commanding another's army
    /// (<see cref="Careful.ArmyTurnsOf"/>), so
    /// its other threats count in full, the most of them over the enemies; but saving it costs the enemy its turn,
    /// so each piece saved counts for <see cref="Tempo"/> of its worth besides. A fork of one enemy's pieces wins
    /// one of them; one of two enemies' wins only their turns, but both.
    /// </summary>
    private static (double Left, double Tempo) Threats(
        DecisionRequest request,
        GameState state,
        ILookup<CellId, Attack> attacks,
        ILookup<CellId, Attack> theirs,
        bool batteries = false
    )
    {
        // an ally whose army moves before the threatened piece's takes it before it can flee (plan step 1, whose move
        // is next, 2026-11-26)
        ImmutableDictionary<SeatId, int> turns = Careful.ArmyTurnsOf(request, state);
        // and a piece of the team that an enemy moving first takes, none of the team guarding it, carries out no
        // threat (the user's game of 2026-12-04, 670d48b8: Naresuan's Knight twice stepped where it was taken at once,
        // for a threat it never made)
        ILookup<CellId, Attack> ours = attacks
            .SelectMany(target => target)
            .Where(attack => !IsTakenFirst(attack, attacks, theirs, turns))
            .ToLookup(attack => attack.Target);
        ImmutableHashSet<PieceId> takers =
        [
            .. state.Position.Occupants
                .Where(occupant => state.Teams.AreAllied(occupant.Value.Owner, request.Seat))
                .SelectMany(occupant => theirs[occupant.Key])
                .Select(attack => attack.Attacker.Id),
        ];
        // unless a piece of the team attacking it moves first, and takes it before it can take (the user's report
        // 8f7b5d77, 2026-12-13, #672: Sage, Green, would not step the user's Pawn up to Yellow's Raja, which could
        // take the Pawn, though the user, moving before Yellow, would take the Raja first)
        bool IsForestalled(CellId cell, Piece piece) =>
            ours[cell].Any(attack => turns.GetValueOrDefault(attack.Attacker.Owner, int.MaxValue)
                < turns.GetValueOrDefault(piece.Owner, int.MaxValue)
            );
        ImmutableList<(CellId Cell, Piece Piece, int Won)> threatened =
        [
            .. state.Position.Occupants
                .Where(occupant => !state.Teams.AreAllied(occupant.Value.Owner, request.Seat)
                    && (!takers.Contains(occupant.Value.Id) || IsForestalled(occupant.Key, occupant.Value))
                )
                .Select(occupant => (occupant.Key, occupant.Value, Careful.Exchange(
                    request.Rules.WorthOf(occupant.Value.Kind),
                    Careful.WorthsOf(request, TakersOf(request, state, occupant.Key, ours, theirs, batteries)),
                    Careful.WorthsOf(request, theirs[occupant.Key])
                )))
                .Where(threat => threat.Item3 > 0),
        ];
        if (threatened.IsEmpty)
        {
            return (0, 0);
        }

        // where each threatened piece may move, not where it attacks (2026-11-20: a Pawn, attacking diagonally but
        // moving straight on, was counted as fleeing when it had nowhere to go); counted only for the enemies with a
        // piece threatened, as moves take longer to count than attacks
        ILookup<PieceId, CellId> reach = threatened
            .Select(threat => threat.Piece.Owner)
            .Distinct()
            .SelectMany(seat => request.Rules.MovesOf(state, seat))
            .ToLookup(move => move.Attacker.Id, move => move.Target);
        ImmutableHashSet<CellId> blocked = [.. attacks.Select(cell => cell.Key), .. state.Position.Occupants.Keys];
        TurnRoll roll = state.AreDiceOff ? TurnRoll.None : request.Rules.TurnRoll;
        // a piece with no move at all is going nowhere: taking it can wait, so threatening it now wins nothing sure,
        // and counts only as a chance (the user, 2026-12-29: "If the pawn is trapped, it is probably harmless and
        // shouldn't be a priority"; report #451: a Boat that blocked an ally's Pawn's way to promotion, to attack
        // such a Pawn)
        ILookup<bool, (CellId Cell, Piece Piece, int Won)> stuck =
            threatened.ToLookup(threat => !reach[threat.Piece.Id].Any());
        ImmutableList<(double Left, int Saved)> enemies =
        [
            .. stuck[false]
                .GroupBy(
                    threat => threat.Piece.Owner,
                    threat => new Threat(
                        threat.Won,
                        !IsForestalled(threat.Cell, threat.Piece)
                            && reach[threat.Piece.Id].Any(cell => !blocked.Contains(cell)),
                        threat.Piece.Kind
                    )
                )
                .Select(threats => Saving(threats, roll)),
        ];
        return (
            enemies.Select(enemy => enemy.Left).Append(0).Max(),
            (Tempo * enemies.Sum(enemy => enemy.Saved)) + stuck[true].Select(threat => threat.Won).Append(0).Max()
        );
    }

    /// <summary>
    /// The team's pieces that could take on <paramref name="cell"/> in turn: those attacking it, and, if
    /// <paramref name="batteries"/> (<see cref="Hunting.Batteries"/>) and an enemy piece defends it, those behind
    /// them on the line the first taker leaves (<c>Careful.Revealed</c>).
    /// </summary>
    private static ImmutableList<Attack> TakersOf(
        DecisionRequest request,
        GameState state,
        CellId cell,
        ILookup<CellId, Attack> ours,
        ILookup<CellId, Attack> theirs,
        bool batteries
    )
    {
        ImmutableList<Attack> direct = [.. ours[cell]];
        return batteries && theirs[cell].Any()
            ? BackersOf(request, state, cell, direct)
            : direct;
    }

    /// <summary>
    /// How much of a defended enemy piece's worth each piece of the team backing an attacker of it on its line counts
    /// (<see cref="BatteryPressure"/>): a tenth (Proposed).
    /// </summary>
    internal const double PressureShare = 0.1;

    /// <summary>
    /// The pressure of the team's batteries (<see cref="Hunting.Batteries"/>): for each enemy piece the team attacks
    /// and an enemy piece defends, <see cref="PressureShare"/> of its worth for each piece of the team behind its
    /// attackers on their line, whether or not the exchange wins it yet, as a battery ties its defenders down and wins
    /// it once one leaves; so that a bot builds one rather than only using one it comes upon (the user, 2027-01-01:
    /// "bots should deliberately create them and not just be able to use them when they stumble on them").
    /// </summary>
    internal static double BatteryPressure(
        DecisionRequest request,
        GameState state,
        ILookup<CellId, Attack> ours,
        ILookup<CellId, Attack> theirs
    ) =>
        state.Position.Occupants
            .Where(occupant => !state.Teams.AreAllied(occupant.Value.Owner, request.Seat)
                && ours[occupant.Key].Any()
                && theirs[occupant.Key].Any()
            )
            .Sum(occupant =>
            {
                ImmutableList<Attack> direct = [.. ours[occupant.Key]];
                int backers = BackersOf(request, state, occupant.Key, direct).Count - direct.Count;
                return PressureShare * backers * request.Rules.WorthOf(occupant.Value.Kind);
            });

    /// <summary>
    /// <paramref name="takers"/>, and after them each piece of the team revealed in turn as the one before it takes on
    /// <paramref name="cell"/> and leaves its line: a battery of three sliders or more counts to its last (the user,
    /// 2027-01-01: "batteries can be made of three or more sliders, not just two"). Each piece revealed is one not
    /// counted before, so the count ends with the pieces on the board.
    /// </summary>
    private static ImmutableList<Attack> BackersOf(
        DecisionRequest request,
        GameState state,
        CellId cell,
        ImmutableList<Attack> takers
    )
    {
        ImmutableList<Attack> all = takers;
        GameState at = state;
        ImmutableList<Attack> layer = takers;
        while (!layer.IsEmpty)
        {
            Attack first = layer.MinBy(attack => request.Rules.KeepingWorthOf(attack.Attacker.Kind))!;
            ImmutableList<Attack> counted = all;
            ImmutableList<Attack> revealed =
            [
                .. Careful.Revealed(request, at, cell, layer, isAllied: true)
                    .Where(attack => counted.TrueForAll(seen => seen.From != attack.From)),
            ];
            at = at with { Position = at.Position.Relocate(first.From, cell) };
            all = all.AddRange(revealed);
            layer = revealed;
        }

        return all;
    }

    /// <summary>
    /// Whether the attacker is taken before its army moves again: an enemy army moving first attacks it, and no other
    /// piece of the team guards it.
    /// </summary>
    private static bool IsTakenFirst(
        Attack attack,
        ILookup<CellId, Attack> ours,
        ILookup<CellId, Attack> theirs,
        ImmutableDictionary<SeatId, int> turns
    ) =>
        theirs[attack.From].Any(taker =>
            turns.GetValueOrDefault(taker.Attacker.Owner, int.MaxValue)
            < turns.GetValueOrDefault(attack.Attacker.Owner, int.MaxValue)
        )
        && ours[attack.From].All(guard => guard.From == attack.From);

    /// <summary>
    /// What one enemy's threatened pieces leave the team once it saves what it can, and what the dearest it could
    /// save by moving is worth. It may move one, the dearest that can flee, for certain, and leave the most it may win
    /// of the others; or roll (<paramref name="roll"/>), each die moving one piece of a kind its face names, and so
    /// save two with a lucky roll, or none with an unlucky one (the user, 2026-12-29: "if there is a two-way fork, a
    /// lucky roll might be enough to save both pieces"). It does whichever leaves less, on average.
    /// </summary>
    internal static (double Left, int Saved) Saving(IEnumerable<Threat> threats, TurnRoll roll)
    {
        ImmutableList<Threat> dearestFirst = [.. threats.OrderByDescending(threat => threat.Won)];
        int saved = dearestFirst.FindIndex(threat => threat.CanFlee);
        int moving = dearestFirst.Where((_, index) => index != saved).Select(threat => threat.Won).Append(0).Max();
        ImmutableList<double> rolled = [.. roll.Falls.Select(fall => (double)LeftAfter(dearestFirst, fall))];
        return (
            rolled.IsEmpty ? moving : Math.Min(moving, rolled.Average()),
            saved < 0 ? 0 : dearestFirst[saved].Won
        );
    }

    /// <summary>
    /// The most the team may still win of <paramref name="threats"/> once the dice (<paramref name="fall"/>) have
    /// moved what they can save: each die a piece that can flee, of a kind its face names, the dice put to whichever
    /// pieces leave the least.
    /// </summary>
    private static int LeftAfter(ImmutableList<Threat> threats, ImmutableList<ImmutableHashSet<PieceKindId>> fall) =>
        fall.Aggregate(
                (IEnumerable<ImmutableHashSet<int>>)[[]],
                (partial, face) => partial.SelectMany(moved => threats
                    .Select((threat, index) => (threat, index))
                    .Where(each => each.threat.CanFlee && face.Contains(each.threat.Kind))
                    .Select(each => moved.Add(each.index))
                    .Append(moved)
                )
            )
            .Min(moved =>
                threats.Where((_, index) => !moved.Contains(index)).Select(threat => threat.Won).Append(0).Max()
            );

    /// <summary>
    /// What the team could win by starting an exchange where an enemy piece stands, whether the piece may flee
    /// (whether it may move to an empty cell the team does not attack; a cell a piece of the team stands on is no
    /// refuge: a piece that could take one is not counted at all), and its kind, which dice may let move.
    /// </summary>
    internal sealed record Threat(int Won, bool CanFlee, PieceKindId Kind);

    /// <summary>How much of something each side has: the bot's own seat, its allies, its enemies.</summary>
    private static Sided Tally(
        DecisionRequest request,
        GameState state,
        IEnumerable<(SeatId Seat, double Value)> counted
    )
    {
        ILookup<int, double> sides = counted.ToLookup(
            each => each.Seat == request.Seat ? 0 : state.Teams.AreAllied(each.Seat, request.Seat) ? 1 : 2,
            each => each.Value
        );
        return new Sided(sides[0].Sum(), sides[1].Sum(), sides[2].Sum());
    }
}
