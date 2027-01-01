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
/// Play on the board that looks at the reply as well as the action: each legal action is worth what it
/// gains (as <see cref="Greedy"/> counts it), less what its opponents could do to the bot's team
/// once it is done. That is what an enemy could win by starting an exchange on each cell where one of
/// the team's pieces stands, if both sides go on taking while it pays: each enemy army, in the order they move, taking
/// the most it could, and half of its next (<see cref="SecondShare"/>); and, if the bot's throne is
/// empty, what the enemy leader who could step onto it is worth. A piece on the bot's throne does not
/// keep an enemy leader off it, but only makes it take that piece to get there: such a taking wins the
/// piece and the throne both. The dice are left aside, but not whose turn comes next: an army of the team
/// that moves before an enemy, on its own seat's turn or on that of an ally commanding it, saves the piece
/// it would lose most to it (<see cref="LossesOfSeat"/>); but the team's taking back is only as sure as its dice. Half
/// of what the action leaves its allies to win next, or takes from them (<see cref="Teamwork"/>), counts
/// too. Among actions worth the same, it would rather do something than pass, but pass than only move
/// (<see cref="StandingIfAsGood"/>).
/// </summary>
internal static class Careful
{
    public static GameAction Choose(DecisionRequest request, Random random)
    {
        int allied = Teamwork.ThreatOf(request, request.State);
        ImmutableList<(GameAction Action, int Worth)> worths =
            [.. Playable.Of(request, isOwn: true).Select(action => (action, WorthOf(request, action, allied)))];
        int best = worths.Max(worth => worth.Worth);
        ImmutableList<GameAction> top = [.. worths.Where(worth => worth.Worth == best).Select(worth => worth.Action)];
        return StandingIfAsGood(request, top, random);
    }

    /// <summary>
    /// Of the actions worth the most, one at random that does something, unless passing is among them and none of
    /// the rest does more than move (<see cref="IsQuiet"/>): then standing still, as a move that gains nothing over
    /// passing only wanders (the user, 2026-12-04: bots move Rooks to the far edge when "many of the times they did
    /// this, they didn't need to move at all and may have even been better in their original space"). A restless bot
    /// (<paramref name="isRestless"/>, as a challenger may be) moves rather than pass on any tie, to test whether
    /// standing still helps (the user, 2026-12-05: "It is probably worth testing whether/when being static is helping
    /// verse movement for movement's sake").
    /// </summary>
    internal static GameAction StandingIfAsGood(
        DecisionRequest request,
        ImmutableList<GameAction> top,
        Random random,
        bool isRestless = false
    )
    {
        ImmutableList<GameAction> passes = [.. top.Where(action => action is PassAction)];
        ImmutableList<GameAction> active = [.. top.Where(action => action is not PassAction)];
        ImmutableList<GameAction> choices =
            active.IsEmpty
            || (!isRestless && !passes.IsEmpty && active.All(action => IsQuiet(request, action)))
                ? passes
                : active;
        return choices[random.Next(choices.Count)];
    }

    /// <summary>
    /// Whether the action only moves a piece: to an empty cell, attacking no enemy piece the team did not already.
    /// </summary>
    private static bool IsQuiet(DecisionRequest request, GameAction action) =>
        action is MoveAction move
        && request.State.Position.PieceAt(move.To) is null
        && TargetsOf(request, request.Rules.ApplyLegal(request.State, move).State)
            .IsSubsetOf(TargetsOf(request, request.State));

    /// <summary>The cells of enemy pieces the team attacks.</summary>
    private static ImmutableHashSet<CellId> TargetsOf(DecisionRequest request, GameState state) =>
        [
            .. AttacksBy(request, state, isAllied: true)
                .Select(target => target.Key)
                .Where(cell => state.Position.PieceAt(cell) is { } piece
                    && !state.Teams.AreAllied(piece.Owner, request.Seat)
                ),
        ];

    /// <summary>
    /// Twice what the action gains less what it exposes, and what it leaves the bot's allies to win
    /// beyond the <paramref name="allied"/> they could before: half as much as the bot's own, being
    /// theirs to take, if no enemy gets in first.
    /// </summary>
    private static int WorthOf(DecisionRequest request, GameAction action, int allied)
    {
        GameState after = request.Rules.ApplyLegal(request.State, action).State;
        return (2 * (Greedy.Gain(request, action, after) - Exposure(request, after)))
            + Teamwork.ThreatOf(request, after)
            - allied;
    }

    /// <summary>The worst an enemy could do to the bot's team in reply: one exchange, or a throne taken.</summary>
    internal static int Exposure(DecisionRequest request, GameState after) =>
        Exposure(
            request,
            after,
            AttacksBy(request, after, isAllied: false),
            AttacksBy(request, after, isAllied: true)
        );

    /// <summary>
    /// The worst an enemy could do to the bot's team in reply, the enemies' attacks (<paramref name="threats"/>) and
    /// the team's (<paramref name="guards"/>) counted already; a piece the team may strike first for, as likely as
    /// the strike is to fail, if <paramref name="forestalls"/> (<see cref="Hunting.Forestalls"/>); a mercenary of the
    /// team as lost beyond its worth by what hiring it would gain its taker, if <paramref name="turncoats"/>
    /// (<see cref="Hunting.Mercenaries"/>); and a piece a converter of the team could win back by converting its
    /// taker as guarded by that converter too, if <paramref name="lures"/> (<see cref="Hunting.Lures"/>); and the piece
    /// a seat moves first to save as saved for certain, if <paramref name="savesSurely"/>
    /// (<see cref="Hunting.SavesSurely"/>); and a piece an enemy could convert as lost in turn, as to a capture, if
    /// <paramref name="savesFromConversion"/> (<see cref="Hunting.SavesFromConversion"/>), else at the worst.
    /// </summary>
    internal static int Exposure(
        DecisionRequest request,
        GameState after,
        ILookup<CellId, Attack> threats,
        ILookup<CellId, Attack> guards,
        bool forestalls = false,
        bool turncoats = false,
        bool lures = false,
        bool savesSurely = false,
        bool savesFromConversion = false
    )
    {
        bool baits = lures && after.Position.Occupants.Any(occupant =>
            after.Teams.AreAllied(occupant.Value.Owner, request.Seat) && request.Rules.IsConverter(occupant.Value.Kind)
        );
        ILookup<CellId, SeatId>? converters = savesFromConversion ? ConvertersOf(request, after) : null;
        ImmutableDictionary<SeatId, int> seatTurns = TurnsOf(request, after);
        ImmutableDictionary<SeatId, int> turns = ArmyTurnsFrom(request, after, seatTurns);
        ImmutableList<Loss> losses =
        [
            .. after.Position.Occupants
                .Where(occupant => after.Teams.AreAllied(occupant.Value.Owner, request.Seat))
                .GroupBy(occupant => occupant.Value.Owner)
                .SelectMany(pieces =>
                    LossesOfSeat(
                            request,
                            after,
                            turns,
                            pieces,
                            (threats, guards),
                            new LossWays(forestalls, turncoats, baits, savesSurely, converters)
                        )
                        .Select(loss => (Saver: SaverOf(request, after, pieces.Key, seatTurns), Loss: loss))
                )
                .GroupBy(loss => loss.Saver, loss => loss.Loss)
                .SelectMany(Saving)
                .Where(loss => loss.Worth > 0),
        ];
        double total = losses
            .SelectMany(loss => loss.Takers)
            .Distinct()
            .OrderBy(army => turns.GetValueOrDefault(army, int.MaxValue))
            .Aggregate(
                (Total: 0d, Left: losses),
                (sofar, army) =>
                {
                    ImmutableList<Loss> taken =
                    [
                        .. sofar.Left
                            .Where(loss => loss.Takers.Contains(army))
                            .OrderByDescending(loss => loss.Worth)
                            .Take(2),
                    ];
                    return (
                        sofar.Total + taken.Select((loss, at) => at == 0 ? loss.Worth : SecondShare * loss.Worth).Sum(),
                        sofar.Left.RemoveRange(taken)
                    );
                }
            )
            .Total;
        return (int)Math.Round(total, MidpointRounding.AwayFromZero)
            + ThroneThreat(request, after, threats)
            + (converters is null ? ConversionThreat(request, after) : 0)
            + CustodyThreat(request, after, threats);
    }

    /// <summary>
    /// The enemy armies that could convert each piece of the bot's team on their next turn
    /// (<see cref="IRulesApplying.ConvertingOf"/>), by the cell it stands on: for
    /// <see cref="Hunting.SavesFromConversion"/>. Empty, unless an enemy has Othello pieces.
    /// </summary>
    private static ILookup<CellId, SeatId> ConvertersOf(DecisionRequest request, GameState after) =>
        after.Seats
            .Where(seat => !after.Teams.AreAllied(seat.Id, request.Seat) && !after.Retired.Contains(seat.Id))
            .SelectMany(seat => request.Rules.ConvertingOf(after, seat.Id)
                .SelectMany(converting => converting.Converted)
                .Where(cell => after.Teams.AreAllied(after.Position.PieceAt(cell)!.Owner, request.Seat))
                .Distinct()
                .Select(cell => (Cell: cell, Army: seat.Id))
            )
            .ToLookup(each => each.Cell, each => each.Army);

    /// <summary>
    /// How much of what the team could convert next counts now (<see cref="ConversionChance"/>): half, as the enemy
    /// moves first and may move the piece away or block the line (Proposed, as a trap the team could set counts).
    /// </summary>
    internal const double ConversionShare = 0.5;

    /// <summary>
    /// The most each army of the bot's team could convert of its enemies on its next turn
    /// (<see cref="IRulesApplying.ConvertingOf"/>), one conversion an army, each piece at <see cref="ConversionCost"/>
    /// times its worth, as <see cref="ConversionThreat"/> counts an enemy's, at <see cref="ConversionShare"/>: so that
    /// a converter's move that sets up a conversion counts above one that sets up none. Without it every move of a
    /// Witness, which attacks nothing, was worth the same as any other, and Desdemona's Witnesses wandered off alone
    /// (the user's report aa43889f, 2026-12-25, game 499eaacf: "there is nobody near it to help with any conversion
    /// (which is another bug since it allowed itself to move so far away!)"). Nothing, unless the team has Othello
    /// pieces.
    /// </summary>
    internal static double ConversionChance(DecisionRequest request, GameState after) =>
        ConversionShare
        * ConversionCost
        * after.Seats
            .Where(seat => after.Teams.AreAllied(seat.Id, request.Seat))
            .Sum(seat => request.Rules.ConvertingOf(after, seat.Id)
                .Select(converting => converting.Converted
                    .Select(cell => after.Position.PieceAt(cell)!) // a piece is converted where it stands
                    .Where(piece => !after.Teams.AreAllied(piece.Owner, request.Seat))
                    .Sum(piece => request.Rules.KeepingWorthOf(piece.Kind))
                )
                .DefaultIfEmpty(0)
                .Max()
            );

    /// <summary>
    /// How many steps, as a King walks them, the converters of the bot's own army
    /// (<see cref="IRulesApplying.IsConverter"/>) and their partners need, all told, to hold an enemy piece between
    /// them: for each converter, the fewest over the enemy pieces of its own steps to stand beside one and those of
    /// the nearest other piece of its army to stand beside it too, as a conversion needs both (the user, 2026-12-26:
    /// "If there isn't another piece to help with the conversion, it will just get captured"); each converter counting
    /// <see cref="MostConverterSteps"/> at most, so that one far off does not outweigh the rest: for
    /// <see cref="Hunting.Converges"/>. None, with no converter, no partner or no enemy piece.
    /// </summary>
    internal static int ConverterSteps(DecisionRequest request, GameState state)
    {
        ImmutableList<CellLayout> enemies =
        [
            .. state.Position.Occupants
                .Where(occupant => !state.Teams.AreAllied(occupant.Value.Owner, request.Seat))
                .Select(occupant => request.Rules.Topology.LayoutOf(occupant.Key)),
        ];
        ImmutableList<(CellLayout At, bool IsConverter)> own =
        [
            .. state.Position.Occupants
                .Where(occupant => occupant.Value.Owner == request.Seat)
                .Select(occupant => (
                    request.Rules.Topology.LayoutOf(occupant.Key),
                    request.Rules.IsConverter(occupant.Value.Kind)
                )),
        ];
        if (enemies.IsEmpty || own.Count < 2)
        {
            return 0;
        }

        // for each enemy, its own steps from every piece of the army, and the two nearest, so that a converter's
        // partner is the nearest other than itself
        ImmutableList<(int[] Steps, int Nearest, int Next)> held =
        [
            .. enemies.Select(enemy =>
            {
                int[] steps = [.. own.Select(piece => StepsBeside(piece.At, enemy))];
                int nearest = Array.IndexOf(steps, steps.Min());
                int next = Enumerable.Range(0, steps.Length)
                    .Where(index => index != nearest)
                    .MinBy(index => steps[index]);
                return (steps, nearest, next);
            }),
        ];
        return Enumerable.Range(0, own.Count)
            .Where(index => own[index].IsConverter)
            .Sum(index => Math.Min(
                MostConverterSteps,
                held.Min(enemy => enemy.Steps[index] + enemy.Steps[enemy.Nearest == index ? enemy.Next : enemy.Nearest])
            ));

        static int StepsBeside(CellLayout from, CellLayout to) =>
            (int)Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y)) - 1;
    }

    /// <summary>
    /// What the steps of the army's converters count against a position (<see cref="ConverterSteps"/>), from those of
    /// the position decided on: as many as there are, unless the army has more pieces than then, having converted,
    /// when only as they fall. A conversion takes the nearest enemy from between its converters, so that each counts
    /// its steps to one farther off, as many as twelve: so counted, converting a Cannon cost Desdemona more than
    /// seventy steps, and she moved a Pawn instead, again and again (the user's report 0deea495, 2027-01-01, game
    /// 68cc959b: "black took too long and missed the obvious conversion"). Moves that convert nothing rank as before.
    /// </summary>
    internal static int ConvergeCost(DecisionRequest request, GameState state)
    {
        int steps = ConverterSteps(request, state);
        int before = ConverterSteps(request, request.State);
        return ArmyOf(request, state) > ArmyOf(request, request.State) ? Math.Min(steps, before) : steps;

        static int ArmyOf(DecisionRequest request, GameState state) =>
            state.Position.Occupants.Count(occupant => occupant.Value.Owner == request.Seat);
    }

    /// <summary>The most steps a converter and its partner count in <see cref="ConverterSteps"/> (Proposed).</summary>
    private const int MostConverterSteps = 12;

    /// <summary>
    /// The most each army of the bot's team could take of its enemies on its next turn beyond where its move goes
    /// (<see cref="IRulesApplying.EffectsAt"/>: in custody, by a jump), one move an army, each piece at its worth, at
    /// <see cref="ConversionShare"/>, as the enemy moves first: the mirror of <see cref="CustodyThreat"/>, as
    /// <see cref="ConversionChance"/> mirrors <see cref="ConversionThreat"/>. Without it a Swede's move that sets up a
    /// custody counted no more than any other, as the attacks (<paramref name="attacks"/>) never show it, so Ragnar
    /// never set one up (the backlog row "Ragnar: set up custody", after report de10137f). Only moves to a cell beside
    /// an enemy piece, or from one, are tried, and a piece the attacks threaten already is not counted twice. Nothing,
    /// unless a piece on the board takes from afar (<see cref="IRulesApplying.TakesFromAfar"/>).
    /// </summary>
    internal static double CustodyChance(DecisionRequest request, GameState after, ILookup<CellId, Attack> attacks)
    {
        if (!request.Rules.TakesFromAfar(after))
        {
            return 0;
        }

        ImmutableHashSet<CellId> theirs =
        [
            .. after.Position.Occupants
                .Where(occupant => !after.Teams.AreAllied(occupant.Value.Owner, request.Seat))
                .Select(occupant => occupant.Key),
        ];
        ImmutableHashSet<CellId> beside = Hope.BesideOf(request.Rules.Topology, theirs);
        return ConversionShare
            * after.Seats
                .Where(seat => after.Teams.AreAllied(seat.Id, request.Seat) && !after.Retired.Contains(seat.Id))
                .Sum(seat => request.Rules.MovesOf(after, seat.Id)
                    .Where(move => beside.Contains(move.Target) || beside.Contains(move.From))
                    .Select(move => request.Rules.TakenAt(after, move.From, move.Target)
                        .Where(cell => !attacks[cell].Any()) // what the team takes is its enemies'
                        .Sum(cell => request.Rules.KeepingWorthOf(after.Position.PieceAt(cell)!.Kind))
                    )
                    .DefaultIfEmpty(0)
                    .Max()
                );
    }

    /// <summary>
    /// The worst each enemy army could take of the bot's team in reply beyond where its move goes
    /// (<see cref="IRulesApplying.EffectsAt"/>: held in custody, jumped), one move an army, each piece at its
    /// worth: the attacks (<paramref name="threats"/>) never show it, so a piece among Swedes looked unattacked (the
    /// user's report de10137f, 2026-12-25, game 499eaacf: Black's Amazon, having taken Ragnar's Tafl King, held in
    /// custody at once). Only moves to a cell beside a piece of the team, or from one, are tried, and a piece the
    /// attacks threaten already is not counted twice. Nothing, unless a piece on the board takes from afar
    /// (<see cref="IRulesApplying.TakesFromAfar"/>).
    /// </summary>
    internal static int CustodyThreat(DecisionRequest request, GameState after, ILookup<CellId, Attack> threats)
    {
        if (!request.Rules.TakesFromAfar(after))
        {
            return 0;
        }

        ImmutableHashSet<CellId> ours =
        [
            .. after.Position.Occupants
                .Where(occupant => after.Teams.AreAllied(occupant.Value.Owner, request.Seat))
                .Select(occupant => occupant.Key),
        ];
        ImmutableHashSet<CellId> beside = Hope.BesideOf(request.Rules.Topology, ours);
        return after.Seats
            .Where(seat => !after.Teams.AreAllied(seat.Id, request.Seat) && !after.Retired.Contains(seat.Id))
            .Sum(seat => request.Rules.MovesOf(after, seat.Id)
                .Where(move => beside.Contains(move.Target) || beside.Contains(move.From))
                .Select(move => request.Rules.TakenAt(after, move.From, move.Target)
                    .Where(cell => ours.Contains(cell) && !threats[cell].Any())
                    .Sum(cell => request.Rules.KeepingWorthOf(after.Position.PieceAt(cell)!.Kind))
                )
                .DefaultIfEmpty(0)
                .Max()
            );
    }

    /// <summary>
    /// How much more a piece converted costs than its worth (<see cref="IRulesApplying.KeepingWorthOf"/>): the team
    /// loses it, as to a capture, and the enemy gains it, to fight on with; and a convert never escapes, nor is
    /// ransomed (the user, 2026-12-24: "they should fear this more than capture because converts can't escape";
    /// Proposed, twice).
    /// </summary>
    internal const int ConversionCost = 2;

    /// <summary>
    /// The worst each enemy army could convert of the bot's team in reply (<see cref="IRulesApplying.ConvertingOf"/>),
    /// one conversion an army, each piece at <see cref="ConversionCost"/> times its worth: nothing, unless an enemy
    /// has Othello pieces (the user, 2026-12-24: "we should have bots which are aware of and try to avoid
    /// conversions").
    /// </summary>
    internal static int ConversionThreat(DecisionRequest request, GameState after) =>
        ConversionCost * after.Seats
            .Where(seat => !after.Teams.AreAllied(seat.Id, request.Seat))
            .Sum(seat => request.Rules.ConvertingOf(after, seat.Id)
                .Select(converting => converting.Converted
                    .Select(cell => after.Position.PieceAt(cell)!) // a piece is converted where it stands
                    .Where(piece => after.Teams.AreAllied(piece.Owner, request.Seat))
                    .Sum(piece => request.Rules.KeepingWorthOf(piece.Kind))
                )
                .DefaultIfEmpty(0)
                .Max()
            );

    /// <summary>
    /// The most the bot's team could win by starting an exchange on one enemy piece with a piece of an army that moves
    /// before the enemy piece's (<see cref="ArmyTurnsOf"/>), each side taking with its cheapest while it pays: a taking
    /// the enemy cannot forestall, as <see cref="Exposure(DecisionRequest, GameState)"/> counts what the team could
    /// lose (the user's report fe7bb866, 2026-12-15, #677: Pythia, Green, would not line its Rook up with Yellow's, "so
    /// I could take it on my turn before yellow could move it").
    /// </summary>
    internal static int Initiative(DecisionRequest request, GameState after)
    {
        ILookup<CellId, Attack> ours = AttacksBy(request, after, isAllied: true);
        ILookup<CellId, Attack> theirs = AttacksBy(request, after, isAllied: false);
        ImmutableDictionary<SeatId, int> turns = ArmyTurnsOf(request, after);
        return after.Position.Occupants
            .Where(occupant => !after.Teams.AreAllied(occupant.Value.Owner, request.Seat))
            .Select(occupant =>
            {
                int theirTurn = turns.GetValueOrDefault(occupant.Value.Owner, int.MaxValue);
                ImmutableList<Attack> first =
                [
                    .. ours[occupant.Key]
                        .Where(attack => turns.GetValueOrDefault(attack.Attacker.Owner, int.MaxValue) < theirTurn),
                ];
                return first.IsEmpty
                    ? 0
                    : Exchange(
                        request.Rules.KeepingWorthOf(occupant.Value.Kind),
                        WorthsOf(request, first),
                        WorthsOf(request, theirs[occupant.Key].Where(guard => guard.From != occupant.Key))
                    );
            })
            .Append(0)
            .Max();
    }

    /// <summary>What an enemy could win from one piece of the team, and the enemy armies that could start it.</summary>
    private sealed record Loss(double Worth, ImmutableHashSet<SeatId> Takers);

    /// <summary>
    /// What an enemy could win from each of the pieces of one seat of the bot's team (<paramref name="pieces"/>), and
    /// which enemy armies could start it, each army's turn coming as <paramref name="turns"/> has it
    /// (<see cref="ArmyTurnsOf"/>; Proposed; the user's play of 2026-11-12, a Rook sent home beside an enemy Raja whose
    /// seat plays after its own): an enemy whose turn comes first may start any exchange; but against one whose turn
    /// comes later, the seat that moves it first may save it (by moving it, or by taking its attacker), so that only
    /// what an earlier enemy could win from that piece counts, if it is the one saved (<see cref="Saving"/>), as likely
    /// as its dice let it move, or for certain (<see cref="LossWays"/>). The enemies' attacks and the team's are
    /// <paramref name="attacks"/>.
    /// </summary>
    private static IEnumerable<SavableLoss> LossesOfSeat(
        DecisionRequest request,
        GameState after,
        ImmutableDictionary<SeatId, int> turns,
        IGrouping<SeatId, KeyValuePair<CellId, Piece>> pieces,
        (ILookup<CellId, Attack> Threats, ILookup<CellId, Attack> Guards) attacks,
        LossWays ways
    )
    {
        (ILookup<CellId, Attack> threats, ILookup<CellId, Attack> guards) = attacks;
        (bool forestalls, bool turncoats, bool baits, bool savesSurely, ILookup<CellId, SeatId>? converters) = ways;
        int turn = turns.GetValueOrDefault(pieces.Key, int.MaxValue);
        return pieces.Select(occupant =>
            {
                ImmutableList<Attack> seen = [.. threats[occupant.Key]];
                ImmutableList<Retaker> retakers = IsSeatedOnAnEnemysThrone(request, after, occupant)
                    ? []
                    : [
                        .. baits && !seen.IsEmpty ? ConvertingRetakers(request, after, occupant.Key, seen) : [],
                        .. RetakersOf(request, guards[occupant.Key]),
                    ];
                double unforestalled = forestalls
                    ? 1 - ForestallingOf(
                        seen,
                        guards,
                        turns,
                        guard => guard.Attacker.Owner == pieces.Key ? 0 : ChanceOf(request, guard.Attacker.Kind)
                    )
                    : 1;
                ImmutableList<Attack> all = seen.IsEmpty || retakers.IsEmpty
                    ? seen
                    : seen.AddRange(Revealed(request, after, occupant.Key, seen));
                int worth = request.Rules.KeepingWorthOf(occupant.Value.Kind)
                    + (turncoats && !all.IsEmpty ? Turncoats.RiskOf(request, after, occupant.Value, all) : 0)
                    + (!all.IsEmpty && IsRegent(request, after, occupant.Value)
                        && IsAttackedNow(request, occupant.Value)
                        ? request.Rules.KeepingWorthOf(occupant.Value.Kind)
                        : 0);
                bool isOnThrone = IsThroneOf(request, after, occupant.Key);
                ImmutableList<Attack> first =
                    [.. all.Where(attack => turns.GetValueOrDefault(attack.Attacker.Owner) < turn)];
                ImmutableList<(SeatId Army, double Chance)> lucky = IsSeatedOnAnEnemysThrone(request, after, occupant)
                    ? LuckyStrikes(request, after, occupant)
                    : [];
                ImmutableList<(SeatId Army, double Chance)> luckyFirst =
                    [.. lucky.Where(strike => turns.GetValueOrDefault(strike.Army) < turn)];
                ImmutableList<SeatId> converting = converters is null ? [] : [.. converters[occupant.Key]];
                ImmutableList<SeatId> convertingFirst =
                    [.. converting.Where(army => turns.GetValueOrDefault(army) < turn)];
                int converted = ConversionCost * request.Rules.KeepingWorthOf(occupant.Value.Kind);
                return new SavableLoss(
                    new Loss(
                        Math.Max(
                            unforestalled * Math.Max(
                                LossOf(request, worth, first, retakers, isOnThrone),
                                worth * luckyFirst.Select(strike => strike.Chance).Append(0).Max()
                            ),
                            convertingFirst.IsEmpty ? 0 : converted
                        ),
                        ArmiesOf(first).Union(luckyFirst.Select(strike => strike.Army)).Union(convertingFirst)
                    ),
                    new Loss(
                        Math.Max(
                            unforestalled * Math.Max(
                                LossOf(request, worth, all, retakers, isOnThrone),
                                worth * lucky.Select(strike => strike.Chance).Append(0).Max()
                            ),
                            converting.IsEmpty ? 0 : converted
                        ),
                        ArmiesOf(all).Union(lucky.Select(strike => strike.Army)).Union(converting)
                    ),
                    savesSurely ? 1 : ChanceOf(request, occupant.Value.Kind)
                );
            });
    }

    /// <summary>
    /// How <see cref="LossesOfSeat"/> counts what a seat's pieces may lose. If <see cref="Forestalls"/>, a piece
    /// another army of the team may strike first for counts only as likely as the strike is to fail, its dice not
    /// letting it (<see cref="ForestallingOf"/>; the user's report b253f67c, 2026-12-13, #674: Yellow's Cannon, moved
    /// on Red's turn to attack Green's King, the user, moving before Yellow, able to take it). If
    /// <see cref="Turncoats"/>, a mercenary counts its worth and what hiring it would gain an enemy that took it
    /// (<see cref="Bots.Turncoats.RiskOf"/>). If <see cref="Baits"/>, a converter of the team that could convert the
    /// taker where it lands takes back first, for nothing (<see cref="ConvertingRetakers"/>). If
    /// <see cref="SavesSurely"/>, the piece the seat saves is saved for certain (<see cref="Hunting.SavesSurely"/>).
    /// If <see cref="Converters"/> are given, a piece an enemy army could convert may be lost to it, at
    /// <see cref="ConversionCost"/> times its worth, as to a capture: in turn, so that its seat may save it from an
    /// army moving later (<see cref="Hunting.SavesFromConversion"/>). A conversion is never taken back.
    /// </summary>
    private readonly record struct LossWays(
        bool Forestalls,
        bool Turncoats,
        bool Baits,
        bool SavesSurely,
        ILookup<CellId, SeatId>? Converters
    );

    /// <summary>
    /// What one piece of the team may lose: <see cref="First"/>, if its saver moves first and saves it, to the enemies
    /// moving before that; else <see cref="All"/>; saved as likely as <see cref="Chance"/> says.
    /// </summary>
    private sealed record SavableLoss(Loss First, Loss All, double Chance);

    /// <summary>
    /// The losses of the pieces one seat moves first to save, on its one turn, whichever armies they are of: the piece
    /// it would lose most saved (<see cref="Saved"/>), the others not (the user's report bbfcaa5f, 2026-12-13, #670:
    /// Sage, Green, its Raja gone and its army moved by the user, left its Elephant to be taken while the user's Raja
    /// was threatened too, "too many threats to deal with", counting on the user to save both).
    /// </summary>
    private static IEnumerable<Loss> Saving(IEnumerable<SavableLoss> losses)
    {
        ImmutableList<SavableLoss> listed = [.. losses];
        int worstOfAll = listed
            .Select((loss, index) => (loss.All.Worth, Index: index))
            .MaxBy(loss => loss.Worth)
            .Index;
        return listed.Select((loss, index) =>
            index == worstOfAll ? Saved(loss.First, loss.All, loss.Chance) : loss.All
        );
    }

    /// <summary>
    /// The seat of the team that moves the army's pieces first (<paramref name="turns"/>, <see cref="TurnsOf"/>): the
    /// army's own, or another of its side commanding it (<see cref="IRulesApplying.MoversOf"/>).
    /// </summary>
    private static SeatId SaverOf(
        DecisionRequest request,
        GameState after,
        SeatId army,
        ImmutableDictionary<SeatId, int> turns
    ) =>
        request.Rules.MoversOf(after, army)
            .Where(seat => after.Teams.AreAllied(seat, army))
            .Append(army)
            .MinBy(seat => turns.GetValueOrDefault(seat, int.MaxValue));

    /// <summary>
    /// What a piece the seat moves first to save may still lose: only as sure to be saved as its dice let it move
    /// (<see cref="ChanceOf"/>), as the team's taking back is (Proposed, on the user's report of 2026-11-29, #431:
    /// Argus left a Horse beside Green's Raja, its army to move first, so that the user, who moved it, had to spend
    /// a turn saving it, if the dice let them).
    /// </summary>
    private static Loss Saved(Loss first, Loss all, double chance) =>
        new(first.Worth + ((1 - chance) * (all.Worth - first.Worth)), chance < 1 ? all.Takers : first.Takers);

    /// <summary>
    /// The enemy's attacks on <paramref name="cell"/> that its cheapest attacker's taking there would open, as of a
    /// piece behind it on the line it leaves (Proposed, on the games played of 2026-11-27: Sage's Yellow Horse went
    /// beside Green's Raja, guarded by Yellow's Rook, but Green's Rook stood behind the Raja, and so its Raja took).
    /// </summary>
    private static IEnumerable<Attack> Revealed(
        DecisionRequest request,
        GameState after,
        CellId cell,
        ImmutableList<Attack> attacks
    ) =>
        Revealed(request, after, cell, attacks, isAllied: false);

    /// <summary>
    /// The attacks on <paramref name="cell"/> of the team's side (<paramref name="isAllied"/>) or its enemies' that the
    /// cheapest of <paramref name="attacks"/> taking there would open, as of a piece behind it on the line it leaves:
    /// the second of a battery, or a piece x-raying through the first.
    /// </summary>
    internal static IEnumerable<Attack> Revealed(
        DecisionRequest request,
        GameState after,
        CellId cell,
        ImmutableList<Attack> attacks,
        bool isAllied
    )
    {
        Attack cheapest = attacks.MinBy(attack => request.Rules.KeepingWorthOf(attack.Attacker.Kind))!;
        GameState taken = after with { Position = after.Position.Relocate(cheapest.From, cell) };
        return after.Seats
            .Where(seat => after.Teams.AreAllied(seat.Id, request.Seat) == isAllied)
            .SelectMany(seat => request.Rules.AttacksOf(taken, seat.Id))
            .Where(attack => attack.Target == cell
                && attack.From != cell
                && attacks.TrueForAll(other => other.From != attack.From)
            );
    }

    /// <summary>
    /// The worth of the dearest piece of the team that, in <paramref name="after"/>, an enemy piece two enemy seats
    /// move before the bot's next turn could step on the first's turn to take on the second's, as one worth more than
    /// it, or one no piece of the team guards (none, 0): a piece commanded by another seat, as by an ally's regency or
    /// a throne held, as well as its own (the user's report 8444311a, 2026-12-29, game e0b40238: "Why did green keep
    /// leaving valuable pieces with high mobility where yellow could take them without even rolling?" Red moved
    /// Yellow's Dragon Horse, Yellow took with it, four times). The seats moving a piece are the rules'
    /// (<see cref="IRulesApplying.MoversOf"/>), so a command taken or lost by the bot's own move counts (the user,
    /// 2026-12-29: "check who is in control").
    /// </summary>
    internal static int DoubledStakeOf(DecisionRequest request, GameState after)
    {
        ImmutableDictionary<SeatId, int> turns = TurnsOf(request, after);
        int ours = turns.GetValueOrDefault(request.Seat, int.MaxValue);
        // the team's guards only once an enemy army is found moved twice: rarely so, and dear to find, with chains
        ImmutableDictionary<SeatId, ImmutableList<int>> twice = after.Seats
            .Where(seat => !after.Teams.AreAllied(seat.Id, request.Seat))
            .Select(seat => (seat.Id, Turns: MovingTurns(request, after, seat.Id, turns, ours)))
            .Where(army => army.Turns.Count > 1)
            .ToImmutableDictionary(army => army.Id, army => army.Turns);
        if (twice.IsEmpty)
        {
            return 0;
        }

        ILookup<CellId, Attack> guards = AttacksBy(request, after, isAllied: true);
        return after.Position.Occupants
            .Where(occupant => twice.ContainsKey(occupant.Value.Owner))
            .SelectMany(occupant => FirstSteps(
                request,
                after,
                occupant.Value,
                occupant.Key,
                (turns, twice[occupant.Value.Owner]),
                guards
            ))
            .DefaultIfEmpty(0)
            .Max();
    }

    /// <summary>
    /// When the enemy seats moving the army's pieces move, of those before the bot's next turn
    /// (<paramref name="ours"/>), in order.
    /// </summary>
    private static ImmutableList<int> MovingTurns(
        DecisionRequest request,
        GameState after,
        SeatId army,
        ImmutableDictionary<SeatId, int> turns,
        int ours
    ) =>
    [
        .. request.Rules.MoversOf(after, army)
            .Append(army)
            .Distinct()
            .Where(seat => !after.Teams.AreAllied(seat, request.Seat))
            .Select(seat => turns.GetValueOrDefault(seat, int.MaxValue))
            .Where(turn => turn < ours)
            .Order(),
    ];

    /// <summary>
    /// What each first step of <paramref name="piece"/>, on <paramref name="from"/>, puts at stake, two enemy seats
    /// moving it before the bot's next turn (the turns of <paramref name="moving"/>): what it takes there, as a piece
    /// of the team blocking its line (report 8444311a's position: Green's Courier on 126, which the user's Evangelist,
    /// converting rather than taking, could not take back for), and the dearest it then attacks
    /// (<see cref="StakeFrom"/>). Not a step to a cell the team guards while an ally of the bot moves between the two
    /// seats, to take it there.
    /// </summary>
    private static IEnumerable<int> FirstSteps(
        DecisionRequest request,
        GameState after,
        Piece piece,
        CellId from,
        (ImmutableDictionary<SeatId, int> Turns, ImmutableList<int> Moving) moving,
        ILookup<CellId, Attack> guards
    )
    {
        bool isAnswered = moving.Turns.Any(turn => after.Teams.AreAllied(turn.Key, request.Seat)
            && turn.Value > moving.Moving[0]
            && turn.Value < moving.Moving[1]
        );
        return request.Rules.MovesAt(after, piece.Owner, from)
            .Where(move => (after.Position.PieceAt(move.Target) is not { } there
                    || after.Teams.AreAllied(there.Owner, request.Seat))
                && !(isAnswered && guards[move.Target].Any(guard => guard.From != move.Target))
            )
            .Select(move =>
            {
                int taken = after.Position.PieceAt(move.Target) is { } blocker
                    ? request.Rules.KeepingWorthOf(blocker.Kind)
                    : 0;
                GameState cleared = after with
                {
                    Position = new Position(after.Position.Occupants.Remove(move.Target)),
                };
                return Math.Max(taken, StakeFrom(request, cleared, piece, from, move.Target, guards));
            });
    }

    /// <summary>
    /// The worth of the dearest piece of the team that <paramref name="piece"/>, stepped from <paramref name="from"/>
    /// to <paramref name="to"/>, attacks there, worth more than it, or left unguarded by <paramref name="guards"/>.
    /// </summary>
    private static int StakeFrom(
        DecisionRequest request,
        GameState after,
        Piece piece,
        CellId from,
        CellId to,
        ILookup<CellId, Attack> guards
    )
    {
        GameState stepped = after with { Position = after.Position.Relocate(from, to) };
        int worth = request.Rules.KeepingWorthOf(piece.Kind);
        return request.Rules.AttacksFrom(stepped, piece.Owner, to)
            .Select(attack => stepped.Position.PieceAt(attack.Target) is { } target
                && stepped.Teams.AreAllied(target.Owner, request.Seat)
                && IsTakeable(request.Rules.KeepingWorthOf(target.Kind) > worth, guards[attack.Target], attack.Target)
                    ? request.Rules.KeepingWorthOf(target.Kind)
                    : 0
            )
            .DefaultIfEmpty(0)
            .Max();
    }

    /// <summary>
    /// Whether a piece on <paramref name="cell"/> is worth taking: dearer than its taker, or no guard of the team's
    /// standing elsewhere (<paramref name="guards"/>) takes back.
    /// </summary>
    private static bool IsTakeable(bool isDearer, IEnumerable<Attack> guards, CellId cell)
    {
        bool isUnguarded = guards.All(guard => guard.From == cell);
        return isDearer | isUnguarded;
    }

    private static ImmutableHashSet<SeatId> ArmiesOf(IEnumerable<Attack> attacks) =>
        [.. attacks.Select(attack => attack.Attacker.Owner)];

    /// <summary>
    /// How much of a second piece an enemy army could take counts besides its first (Proposed, on the user's game of
    /// 2026-11-27: Sage's Rook left a Pawn unguarded while another hung already, and Red's Rook, on a double, took
    /// both): a turn's dice may let it take twice, if they fall right. Each enemy army moving before the team again
    /// takes its own best (the games played of 2026-11-27: with one piece hanging already, a second left to be taken,
    /// or an ally's, cost nothing, though two enemies move in between, and Yellow's Boat and then its Raja went).
    /// </summary>
    private const double SecondShare = 0.5;

    /// <summary>
    /// When each seat moves next, from the state's: first, the seat whose turn it is (or whose decision the game
    /// waits on), unless the bot itself is playing it, a turn of its team that has been had, so that it moves last;
    /// then each after it, in the order they sit (Proposed: the turn goes round the seats in their order, as every
    /// ruleset so far has it). An ally about to play its own turn moves first (the user's report 970541ce, 2026-12-05:
    /// Tactician, looking ahead to a position with the user to move, counted a Rook of Red's next to the user's
    /// Minister as free to take it, as though the user had moved already, and gave its Dragon Horse away to block
    /// that Rook; the user would have taken the Rook). So does any seat whose turn is over, only its ransoms left to
    /// offer before it passes (<see cref="GameState.IsRansomWindow"/>; the user's report b253f67c, 2026-12-13, #674:
    /// Tactician, Green, looking ahead to Red having moved Yellow's Cannon to attack its King, counted the Cannon as
    /// free to take it before the user, who moves next, could take the Cannon, and so would not take Yellow's
    /// Chancellor with the user's).
    /// </summary>
    private static ImmutableDictionary<SeatId, int> TurnsOf(DecisionRequest request, GameState state)
    {
        SeatId? now = state.ActingFor ?? state.DecidingSeat;
        int count = state.Seats.Count;
        int at = state.Seats.FindIndex(seat => seat.Id == now);
        bool isHad = state.IsRansomWindow
            || (state.DecidingSeat == request.Seat && state.Teams.AreAllied(now!.Value, request.Seat));
        return state.Seats
            .Select((seat, index) => (seat.Id, Turn: seat.Id == now && isHad
                ? count
                : (index - at + count) % count
            ))
            .ToImmutableDictionary(seat => seat.Id, seat => seat.Turn);
    }

    /// <summary>
    /// When each army's pieces move next, from when each seat moves next (<see cref="TurnsOf"/>): at the first turn
    /// of a seat that moves them (<see cref="IRulesApplying.MoversOf"/>), of the army's own side, as the other side's
    /// seats do not move them for it (the designer's case of 2026-11-25: a Yellow Rook, moved on Red's turn by Red's
    /// Raja, taken by Black, who moved before Yellow, but after Red).
    /// </summary>
    internal static ImmutableDictionary<SeatId, int> ArmyTurnsOf(DecisionRequest request, GameState after) =>
        ArmyTurnsFrom(request, after, TurnsOf(request, after));

    private static ImmutableDictionary<SeatId, int> ArmyTurnsFrom(
        DecisionRequest request,
        GameState after,
        ImmutableDictionary<SeatId, int> turns
    ) =>
        after.Seats.ToImmutableDictionary(
            army => army.Id,
            army => request.Rules.MoversOf(after, army.Id)
                .Where(seat => after.Teams.AreAllied(seat, army.Id))
                .Select(seat => turns.GetValueOrDefault(seat, int.MaxValue))
                .Append(turns.GetValueOrDefault(army.Id, int.MaxValue))
                .Min()
        );

    /// <summary>
    /// What an enemy could win by starting an exchange for a piece worth keeping <paramref name="target"/>; on the
    /// bot's throne, an enemy leader taking it first also wins the throne, worth as much as that leader (as
    /// an empty throne's threat counts it). The team's retakes are counted as likely as the dice let each retaker
    /// move (<see cref="Lost"/>).
    /// </summary>
    private static int LossOf(
        DecisionRequest request,
        int target,
        ImmutableList<Attack> threats,
        ImmutableList<Retaker> retakers,
        bool isOnThrone
    )
    {
        ImmutableList<int> takers = WorthsOf(request, threats);
        IEnumerable<double> entries = isOnThrone
            ? threats
                .Where(attack => request.Rules.IsLeader(attack.Attacker.Kind))
                .Select(attack => request.Rules.KeepingWorthOf(attack.Attacker.Kind))
                .Select(leader => Math.Max(0, target + leader - Retaken(leader, retakers, takers.Remove(leader))))
            : [];
        return (int)Math.Round(entries.Append(Lost(target, takers, retakers)).Max(), MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// A piece of the bot's team that could take back on a cell: what it is worth keeping, and how likely it is to be
    /// let move when it must (<see cref="ChanceOf"/>).
    /// </summary>
    internal sealed record Retaker(int Worth, double Chance);

    /// <summary>
    /// The team's pieces that could take back, by their <paramref name="attacks"/>: the cheapest first.
    /// </summary>
    private static ImmutableList<Retaker> RetakersOf(DecisionRequest request, IEnumerable<Attack> attacks) =>
    [
        .. attacks
            .Select(attack => new Retaker(
                request.Rules.KeepingWorthOf(attack.Attacker.Kind),
                ChanceOf(request, attack.Attacker.Kind)
            ))
            .OrderBy(retaker => retaker.Worth),
    ];

    /// <summary>
    /// The team's converter that could win back the piece on <paramref name="cell"/> by converting its taker, once the
    /// cheapest of the enemy's <paramref name="threats"/> has taken there (<see cref="Hunting.Lures"/>): a retaker
    /// risking nothing, as the converter does not step onto the cell, as likely as its dice let it convert; the
    /// likeliest of them, or none. The conversion, as any, follows the rules: it must be of a converter's own colour,
    /// never with an ally's pieces (the user, 2026-12-26: "conversion should not work between 2 color-mismatched
    /// pieces even if they are allies").
    /// </summary>
    internal static IEnumerable<Retaker> ConvertingRetakers(
        DecisionRequest request,
        GameState after,
        CellId cell,
        ImmutableList<Attack> threats
    )
    {
        Attack cheapest = threats.MinBy(attack => request.Rules.KeepingWorthOf(attack.Attacker.Kind))!;
        GameState taken = after with { Position = after.Position.Relocate(cheapest.From, cell) };
        return after.Seats
            .Where(seat => after.Teams.AreAllied(seat.Id, request.Seat))
            .SelectMany(seat => request.Rules.ConvertingOf(taken, seat.Id))
            .Where(converting => converting.Converted.Contains(cell))
            .Select(converting => ChanceOf(request, converting.Mover.Kind))
            .OrderDescending()
            .Take(1)
            .Select(chance => new Retaker(0, chance));
    }

    /// <summary>
    /// How likely a piece of <paramref name="kind"/> is to be let move in its seat's turn: the moves it may expect
    /// (<see cref="IRulesApplying.MovesPerTurn"/>), but no more than certain (Proposed, on the user's games of
    /// 2026-11-27: Argus sent the user's Rook among Red's Horses, counting on a Pawn to take back, which needed a
    /// Pawn's die).
    /// </summary>
    private static double ChanceOf(DecisionRequest request, PieceKindId kind) =>
        Math.Min(1, request.Rules.MovesPerTurn(kind));

    /// <summary>
    /// What the enemy wins, as <see cref="Exchange"/> counts it, taking <paramref name="target"/> with the cheapest of
    /// its <paramref name="takers"/>, sure to take whenever it pays, while each of the team's retakes comes only as
    /// likely as its retaker's dice.
    /// </summary>
    private static double Lost(int target, ImmutableList<int> takers, ImmutableList<Retaker> retakers) =>
        takers.IsEmpty
            ? 0
            : Math.Max(0, target - Retaken(takers[0], retakers, takers.RemoveAt(0)));

    /// <summary>
    /// What the team wins taking back <paramref name="target"/>, as likely as its cheapest retaker's dice.
    /// </summary>
    private static double Retaken(int target, ImmutableList<Retaker> retakers, ImmutableList<int> takers) =>
        retakers.IsEmpty
            ? 0
            : retakers[0].Chance * Math.Max(0, target - Lost(retakers[0].Worth, takers, retakers.RemoveAt(0)));

    /// <summary>
    /// Whether the piece is a leader sitting on the throne of a seat not its ally's: guarded there by nothing that can
    /// only take back, as the throne's own seat gives a piece gladly to unseat it (the user, 2026-12-18: "protecting a
    /// raja on the throne really means being able to prevent pieces from attacking the throne to begin with. An
    /// intelligent bot should generally sacrafice pieces to get an enemy king off its throne, so just being able to
    /// take back is not an effective guard").
    /// </summary>
    private static bool IsSeatedOnAnEnemysThrone(
        DecisionRequest request,
        GameState after,
        KeyValuePair<CellId, Piece> occupant
    ) =>
        request.Rules.IsLeader(occupant.Value.Kind)
        && request.Rules.ThronesOf(after).Any(throne => throne.Value == occupant.Key
            && !after.Teams.AreAllied(throne.Key, occupant.Value.Owner)
        );

    /// <summary>
    /// The armies that could strike the leader seated on an enemy's throne with the second move of a lucky turn, each
    /// with how likely its dice are to let it: the first move anything its pieces may make, taking whatever stands
    /// there or stepping aside to open a lane, and then a piece attacking the throne (the user, 2026-12-18: "A rook may
    /// not need a completely open lane since with a lucky roll it can turn once... and with a very lucky roll there
    /// could be a piece for it to take exactly where it needs to turn (or similarly it might take a piece and continue
    /// in the same direction)"; "Even a boat can be just two rolls - one lucky turn - away"). One piece moving twice
    /// needs a second move as well (<see cref="AtLeast"/>); two pieces, each its own die. None in a game without dice,
    /// whose turns are one move each.
    /// </summary>
    private static ImmutableList<(SeatId Army, double Chance)> LuckyStrikes(
        DecisionRequest request,
        GameState after,
        KeyValuePair<CellId, Piece> seated
    ) =>
    [
        .. after.Seats
            .Where(_ => !after.AreDiceOff)
            .Where(seat => !after.Teams.AreAllied(seat.Id, seated.Value.Owner))
            .SelectMany(seat => request.Rules.MovesOf(after, seat.Id)
                .Where(move => move.Target != seated.Key)
                .SelectMany(move => request.Rules
                    .AttacksOf(Moved(after, move.From, move.Target), seat.Id)
                    .Where(attack => attack.Target == seated.Key)
                    .Select(attack => (
                        Army: seat.Id,
                        Chance: attack.Attacker.Id == move.Attacker.Id
                            ? AtLeast(2, 1, request.Rules.MovesPerTurn(attack.Attacker.Kind))
                            : ChanceOf(request, move.Attacker.Kind) * ChanceOf(request, attack.Attacker.Kind)
                    ))
                )
            ),
    ];

    private static bool IsThroneOf(DecisionRequest request, GameState after, CellId cell) =>
        request.Rules.ThronesOf(after).Contains(new KeyValuePair<SeatId, CellId>(request.Seat, cell));

    /// <summary>
    /// What the side about to take wins, if it takes <paramref name="target"/> with the cheapest of its
    /// <paramref name="takers"/>, the other side retakes with its cheapest, and so on, each side stopping
    /// when going on would lose it more than it wins.
    /// </summary>
    internal static int Exchange(int target, ImmutableList<int> takers, ImmutableList<int> retakers) =>
        takers.IsEmpty
            ? 0
            : Math.Max(0, target - Exchange(takers[0], retakers, takers.RemoveAt(0)));

    /// <summary>
    /// What the enemy leader worth the most, among those that could step onto the bot's throne, is
    /// worth, if the throne is empty or held by the bot's team; nothing if an enemy holds it already. A piece of the
    /// team sitting there does not guard it: the enemy leader takes it there, and the throne with it (the user,
    /// 2026-12-11: "sitting on a throne does not guard a throne! A piece can be captured on a throne. And if a leader
    /// is captured on a throne, the player who does the capture gets a bonus").
    /// </summary>
    private static int ThroneThreat(DecisionRequest request, GameState after, ILookup<CellId, Attack> threats)
    {
        if (!request.Rules.ThronesOf(after).TryGetValue(request.Seat, out CellId throne)
            || !IsOpenTo(request.Rules, after, throne, request.Seat)
            || threats[throne].Where(attack => request.Rules.IsLeader(attack.Attacker.Kind))
                .MaxBy(attack => request.Rules.WorthOf(attack.Attacker.Kind)) is not { } worst)
        {
            return 0;
        }

        int worth = request.Rules.WorthOf(worst.Attacker.Kind);
        return AllyCouldStrike(request, after, worst.From) ? worth / 2 : worth;
    }

    /// <summary>
    /// Whether an ally's piece, not the bot's own, attacks <paramref name="leader"/>'s cell, or could with one move
    /// (the user's report f678d385, 2026-11-29, #433: Argus moved its Boat into the column the user's Elephant needed
    /// to come down and attack Yellow's Raja, waiting beside Argus's throne): the ally might take the leader before it
    /// steps on, as likely as not, so half the threat (Proposed).
    /// </summary>
    private static bool AllyCouldStrike(DecisionRequest request, GameState after, CellId leader) =>
        after.Seats
            .Where(seat => seat.Id != request.Seat && after.Teams.AreAllied(seat.Id, request.Seat))
            .Any(seat => request.Rules.AttacksOf(after, seat.Id).Any(attack => attack.Target == leader)
                || request.Rules.MovesOf(after, seat.Id)
                    .Where(move => after.Position.PieceAt(move.From)?.Owner == seat.Id)
                    .Any(move => request.Rules.AttacksFrom(
                            after with { Position = after.Position.Relocate(move.From, move.Target) },
                            seat.Id,
                            move.Target
                        )
                        .Any(attack => attack.Target == leader)
                    )
            );

    /// <summary>
    /// Whether an enemy leader could still seize the throne: it is empty, or a piece sits there that holds nothing, of
    /// <paramref name="seat"/>'s team, to be taken with it, or of the enemy's but no leader, to step off for one
    /// (rules.md §6.4: only a leader holds a throne; report f678d385, #433); not if an enemy leader holds it already.
    /// </summary>
    private static bool IsOpenTo(IRulesApplying rules, GameState state, CellId throne, SeatId seat) =>
        state.Position.PieceAt(throne) is not { } held
        || state.Teams.AreAllied(held.Owner, seat)
        || !rules.IsLeader(held.Kind);

    /// <summary>
    /// What is at stake on the thrones of the bot's allies that an enemy leader could step onto, empty or held by the
    /// team (<see cref="IsOpenTo"/>): the most,
    /// among them, that its owner's pieces on the board are worth, as the enemy would take control of them; nothing,
    /// if none could (the user, 2026-11-27: "the most dangerous thing about the enemy leaders ... is their ability to
    /// take the throne and take control of opposing pieces"; and, of seizing one, "when it counts, it really can
    /// count", as when the enemy takes control of an ally's last Rook). The bot's own throne is
    /// <see cref="ThroneThreat"/>'s.
    /// </summary>
    internal static int AlliedThroneThreat(DecisionRequest request, GameState after, ILookup<CellId, Attack> threats) =>
        request.Rules.ThronesOf(after)
            .Where(throne => throne.Key != request.Seat
                && after.Teams.AreAllied(throne.Key, request.Seat)
                && IsOpenTo(request.Rules, after, throne.Value, request.Seat)
                && threats[throne.Value].Any(attack => request.Rules.IsLeader(attack.Attacker.Kind))
            )
            .Select(throne => StakeOf(request.Rules, after, throne.Key))
            .Append(0)
            .Max();

    /// <summary>
    /// How many steps, as a King walks, an enemy leader may come from a throne within a turn of its army's, with the
    /// dice: two (the user, 2026-12-10: "With dice, a throne is at grave risk of being captured when the raja is just
    /// two steps away -- four steps away if the opponent's ally is on the opponent's throne"), so many again for each
    /// other seat that moves its army (<see cref="IRulesApplying.MoversOf"/>).
    /// </summary>
    internal const int ThroneReach = 2;

    /// <summary>
    /// What the bot stands to lose to an enemy leader that could reach its own throne, not held by an enemy leader
    /// (an enemy piece not a leader on it holds nothing, rules.md §6.4, and may step off for its leader: report
    /// f678d385, #433, a Red Pawn on Black's throne, Yellow's Raja beside it), before it is stopped: sitting there, it
    /// would take control of the bot's army (<see cref="StakeOf"/>), so that much, for the worst such leader within
    /// <see cref="ThroneReach"/> steps for each seat moving its army; half as much if the team attacks that leader,
    /// as it may be taken first; half as much again if an ally's piece attacks the throne, as the ally might clear it;
    /// nothing, with no enemy leader so near. The bot's own pieces attacking the throne do not count: once the enemy
    /// holds it, they are the enemy's to move. The leader must be taken before it gets
    /// there (the user, 2026-12-10: "The raja needs to be taken _before_ it takes the throne or the pieces with the
    /// matching color may never get the chance to clear the throne except by luck"; the ally "may have problems getting
    /// to it", faces risks "from how his own teammate can be moved", and loses tempo against an enemy "now moving on
    /// three of the four player's turns per round"). A leader is no guard, neither attacking that leader nor the
    /// throne: too dear to risk, it guards only as a last resort, which the count leaves to the bot's search, not its
    /// credit; nor does the bot's own leader sitting on the throne guard it (the user, 2026-12-11: "Leaders are too
    /// expensive to use as guards since they could be captured in the attempt! Guarding is a team effort, not the
    /// leader's effort!"). <see cref="ThroneThreat"/> counts only an enemy leader one move
    /// from it, by the leader's own worth (report 07acb743, 2026-12-05: Pythia's Raja wandered into Black's kingdom,
    /// and Red took Green's throne, and Green's army with it).
    /// </summary>
    internal static double ThroneGuard(DecisionRequest request, GameState state, ILookup<CellId, Attack> ours)
    {
        if (!request.Rules.ThronesOf(state).TryGetValue(request.Seat, out CellId throne)
            || (state.Position.PieceAt(throne) is { } held
                && !state.Teams.AreAllied(held.Owner, request.Seat)
                && request.Rules.IsLeader(held.Kind)))
        {
            return 0;
        }

        CellLayout at = request.Rules.Topology.LayoutOf(throne);
        bool IsGuard(Attack guard) => !request.Rules.IsLeader(guard.Attacker.Kind);
        double allied = ours[throne].Any(guard => IsGuard(guard)
                && guard.Attacker.Owner != request.Seat
                && guard.From != throne
            )
            ? 0.5
            : 1;
        double share = state.Position.Occupants
            .Where(occupant => request.Rules.IsLeader(occupant.Value.Kind)
                && !state.Teams.AreAllied(occupant.Value.Owner, request.Seat)
            )
            .Where(occupant => request.Rules.Topology.LayoutOf(occupant.Key) is var layout
                && Math.Max(Math.Abs(layout.X - at.X), Math.Abs(layout.Y - at.Y))
                <= ThroneReach * request.Rules.MoversOf(state, occupant.Value.Owner).Count
            )
            .Select(occupant => ours[occupant.Key].Any(IsGuard) ? 0.5 : 1)
            .Append(0)
            .Max();
        return share * allied * StakeOf(request.Rules, state, request.Seat);
    }

    /// <summary>
    /// How much of a throne held a leader one move from it counts (<see cref="ThroneChance"/>): half, as the enemy may
    /// answer before it steps on (Proposed); less than a whole, so that the leader steps on rather than wait beside it.
    /// </summary>
    internal const double SeizeShare = 0.5;

    /// <summary>
    /// What a leader of the team one move from an enemy throne could gain by stepping on: the most, among the thrones
    /// not an ally's that are empty or held by an enemy piece not a leader, that a team leader attacks, and that no
    /// enemy piece but the one on it attacks, of what sitting there counts (one, or as much again as the owner's
    /// pieces on the board are worth in <see cref="Hunting.StakeUnit"/>s, if <paramref name="byStake"/>, as
    /// <see cref="Hunting.ThronesByStake"/>); nothing, with none. A throne an enemy piece attacks counts nothing: the
    /// leader taken back off it, the throne is lost, so that is no throne held (the user, 2026-12-18: recapture is no
    /// guard on a throne, enemies sacrifice to unseat a leader); a march alone into pieces that strike the throne is
    /// "suicide", but with the way cleared and the enemy's pieces far off or unable to come, "the throne could have
    /// been taken ... and held" (the user's report daa39fd7, 2026-12-23, #772).
    /// </summary>
    internal static double ThroneChance(
        DecisionRequest request,
        GameState state,
        ILookup<CellId, Attack> ours,
        ILookup<CellId, Attack> theirs,
        bool byStake
    ) =>
        request.Rules.ThronesOf(state)
            .Where(throne => !state.Teams.AreAllied(throne.Key, request.Seat)
                && (state.Position.PieceAt(throne.Value) is not { } held
                    || (!state.Teams.AreAllied(held.Owner, request.Seat) && !request.Rules.IsLeader(held.Kind)))
                && ours[throne.Value].Any(attack => request.Rules.IsLeader(attack.Attacker.Kind))
                && theirs[throne.Value].All(attack => attack.From == throne.Value)
            )
            .Select(throne => byStake ? 1 + (StakeOf(request.Rules, state, throne.Key) / (double)Hunting.StakeUnit) : 1)
            .Append(0)
            .Max();

    /// <summary>
    /// How many rounds <see cref="EscapeThreat"/> counts the chance of an escape onto a held throne over: as long as
    /// a throne is held, often most of a game. Twelve, at a Raja's one in eighteen, is the half chance six were at the
    /// one in nine counted before 2026-12-19, which kept an ally from taking the throne's owner's Raja (the user's game
    /// 078a448e, <c>StrategicPositionsTest</c>, played with dice).
    /// </summary>
    internal const int EscapeRounds = 12;

    /// <summary>
    /// What the team's leaders on enemy thrones stand to lose to an escape. A piece on the board never escapes; but
    /// where the throne's owner's own leader is a prisoner, its starting square being its throne (rules.md §7), it may
    /// escape onto the throne, taking the team's leader there: lost then are that leader, the prisoner, back on the
    /// board, and the throne, with command of its owner's pieces. Each as likely as such doubles
    /// (<see cref="IRulesApplying.DoublesChance"/>: both dice one value, a Raja's 5-5 or 6-6, not 5-6) over
    /// <see cref="EscapeRounds"/> rounds, as the danger comes back every round the throne is held (the user,
    /// 2026-12-19: "if the corresponding Raja is captured, there is a ... chance ... the raja will escape resulting in
    /// the sitting raja being lost"); none in a game without dice. So an ally of the team does not take that enemy
    /// leader, either: it is better kept on the board, where it is no danger and the throne's holder commands it (the
    /// user, 2026-11-28, of game 078a448e: "I didn't want green to capture the yellow raja because I didn't want the
    /// yellow raja to potentially escape back to the throne", taking the user's Raja there; "It was much better to keep
    /// it on the board as a weapon"; again 2026-12-19: "the raja sitting on the throne may use his partial control
    /// over the raja to keep that raja where it is harmless but on the board"). Likewise any other piece of the team
    /// standing where an enemy's prisoner would escape to, its starting square (<see cref="IRulesApplying.HomeOf"/>),
    /// is lost to the escape (the user, 2026-12-04: bots move Rooks to the far edge, where "they park themselves where
    /// pieces can escape to and get lost"); but as likely only as such doubles in one round, as it may step off on its
    /// next turn (counted over six, the charge drove Sage from taking a Pawn on its starting square to giving its Rook
    /// for a guarded Horse).
    /// </summary>
    internal static double EscapeThreat(DecisionRequest request, GameState after) =>
        request.Rules.ThronesOf(after)
            .Where(_ => !after.AreDiceOff)
            .Where(throne => !after.Teams.AreAllied(throne.Key, request.Seat))
            .Select(throne => (Held: after.Position.PieceAt(throne.Value), Owner: throne.Key))
            .Where(held => held.Held is { } occupant
                && request.Rules.IsLeader(occupant.Kind)
                && after.Teams.AreAllied(occupant.Owner, request.Seat)
            )
            .SelectMany(held => after.Prisoners
                .Where(prisoner => prisoner.Piece.Owner == held.Owner && request.Rules.IsLeader(prisoner.Piece.Kind))
                .Take(1)
                .Select(prisoner => (
                    Lost: request.Rules.WorthOf(held.Held!.Kind)
                        + request.Rules.WorthOf(prisoner.Piece.Kind)
                        + StakeOf(request.Rules, after, held.Owner),
                    Doubles: request.Rules.DoublesChance(prisoner.Piece.Kind),
                    Rounds: EscapeRounds
                ))
            )
            .Concat(after.Prisoners
                .Where(_ => !after.AreDiceOff)
                .Where(prisoner => !after.Teams.AreAllied(prisoner.Piece.Owner, request.Seat))
                .Select(prisoner => (
                    Prisoner: prisoner.Piece,
                    There: request.Rules.HomeOf(after, prisoner.Piece.Id) is { } home
                        ? after.Position.PieceAt(home)
                        : null
                ))
                .Where(each => each.There is { } there
                    && after.Teams.AreAllied(there.Owner, request.Seat)
                    && !(request.Rules.IsLeader(there.Kind) && request.Rules.IsLeader(each.Prisoner.Kind))
                )
                .Select(each => (
                    Lost: request.Rules.WorthOf(each.There!.Kind),
                    Doubles: request.Rules.DoublesChance(each.Prisoner.Kind),
                    Rounds: 1
                ))
            )
            .Sum(escape => escape.Lost * (1 - Math.Pow(1 - escape.Doubles, escape.Rounds)));

    /// <summary>
    /// The most an enemy could win by a fork it could make before the team moves again (the assessment of 2026-11-27:
    /// "Nothing models an enemy move that creates attacks"): a move of an enemy army whose turn comes before the
    /// team's next, to an empty cell the team does not attack, from which the piece would attack two or more of the
    /// team's pieces not attacked already, each unguarded or worth keeping more than it. The team saves the dearest, so
    /// the enemy wins the second dearest; as likely as the dice are to let the piece move.
    /// </summary>
    internal static double ForkThreat(
        DecisionRequest request,
        GameState after,
        ILookup<CellId, Attack> threats,
        ILookup<CellId, Attack> guards
    )
    {
        ImmutableDictionary<SeatId, int> turns = ArmyTurnsOf(request, after);
        int next = after.Seats
            .Where(seat => after.Teams.AreAllied(seat.Id, request.Seat))
            .Min(seat => turns.GetValueOrDefault(seat.Id, int.MaxValue));
        return after.Seats
            .Where(seat => !after.Teams.AreAllied(seat.Id, request.Seat)
                && turns.GetValueOrDefault(seat.Id, int.MaxValue) < next
            )
            .SelectMany(seat => request.Rules.MovesOf(after, seat.Id))
            .Where(move => after.Position.PieceAt(move.Target) is null && !guards.Contains(move.Target))
            .Select(move => Forked(request, after, move, threats, guards))
            .Append(0)
            .Max();
    }

    /// <summary>
    /// The most an enemy could win, before the team can answer, with a piece of an army that two enemy seats move one
    /// after the other (a regency): moved on the first's turn to an empty cell, it takes from there on the second's
    /// (the user's report e88fcaa5, 2026-12-11: Yellow, commanding Red's army, stepped Red's Bishop to k8, Red stepped
    /// it to j9, attacking Green's Evangelist on its throne, and Yellow took it; Green, guarding j9, counted it safe).
    /// The team's pieces guarding the cell stop it only if their army moves in between, and a piece attacked flees
    /// only if its own army does: the piece wins the dearest left, less itself if that is guarded, as likely as the
    /// dice let it move both times. What the piece attacks already counts elsewhere
    /// (<see cref="Exposure(DecisionRequest, GameState)"/>), so only what it newly attacks counts here.
    /// </summary>
    internal static double RegentThreat(
        DecisionRequest request,
        GameState after,
        ILookup<CellId, Attack> threats,
        ILookup<CellId, Attack> guards
    )
    {
        ImmutableDictionary<SeatId, int> turns = TurnsOf(request, after);
        ImmutableDictionary<SeatId, ImmutableList<int>> moving = after.Seats.ToImmutableDictionary(
            army => army.Id,
            army => MovingTurnsOf(request, after, turns, army.Id)
        );
        bool MovesBetween(SeatId army, int first, int second) =>
            moving.GetValueOrDefault(army, []).Exists(turn => turn > first && turn < second);
        return after.Seats
            .Where(army => !after.Teams.AreAllied(army.Id, request.Seat))
            .SelectMany(army => moving[army.Id]
                .Zip(moving[army.Id].Skip(1))
                .SelectMany(window => request.Rules.MovesOf(after, army.Id)
                    .Where(move => move.Attacker.Owner == army.Id
                        && after.Position.PieceAt(move.Target) is null
                        && !guards[move.Target].Any(guard =>
                            MovesBetween(guard.Attacker.Owner, window.First, window.Second)
                        )
                    )
                    .Select(move => Regented(request, after, move, threats, guards, target =>
                        MovesBetween(target, window.First, window.Second)
                    ))
                )
            )
            .Append(0)
            .Max();
    }

    /// <summary>
    /// The turns, of those to come before the bot's next (<see cref="TurnsOf"/>), on which the army's pieces move:
    /// its own seat's, and those of the seats of its side commanding it (<see cref="IRulesApplying.MoversOf"/>), in
    /// order.
    /// </summary>
    private static ImmutableList<int> MovingTurnsOf(
        DecisionRequest request,
        GameState after,
        ImmutableDictionary<SeatId, int> turns,
        SeatId army
    ) =>
    [
        .. request.Rules.MoversOf(after, army)
            .Where(seat => after.Teams.AreAllied(seat, army))
            .Append(army)
            .Distinct()
            .Select(seat => turns.GetValueOrDefault(seat, int.MaxValue))
            .Where(turn => turn != int.MaxValue)
            .Order(),
    ];

    /// <summary>
    /// What the piece the move makes would win on its next move, no piece it newly attacks fleeing but those of an
    /// army <paramref name="flees"/> says moves first: the dearest, less the piece if that is guarded.
    /// </summary>
    private static double Regented(
        DecisionRequest request,
        GameState after,
        Attack move,
        ILookup<CellId, Attack> threats,
        ILookup<CellId, Attack> guards,
        Func<SeatId, bool> flees
    )
    {
        int taker = request.Rules.KeepingWorthOf(move.Attacker.Kind);
        double pace = Math.Min(1, request.Rules.MovesPerTurn(move.Attacker.Kind));
        GameState moved = after with { Position = after.Position.Relocate(move.From, move.Target) };
        return request.Rules.AttacksFrom(moved, move.Attacker.Owner, move.Target)
            .Where(attack => !threats.Contains(attack.Target))
            .Select(attack => after.Position.PieceAt(attack.Target) is { } target
                && after.Teams.AreAllied(target.Owner, request.Seat)
                && !flees(target.Owner)
                    ? request.Rules.KeepingWorthOf(target.Kind) - (guards.Contains(attack.Target) ? taker : 0)
                    : 0
            )
            .Append(0)
            .Max() * pace * pace;
    }

    /// <summary>
    /// How likely a lucky roll is to give a piece a second move in the same turn (the user, 2026-11-29: "With a lucky
    /// roll (which I think will happen 1 in 3?), two steps away shares the threat").
    /// </summary>
    internal const double SecondMoveChance = 1d / 3;

    /// <summary>How many moves a piece may have in a turn, at most: one, and a second on a lucky roll.</summary>
    private const int MostMovesPerTurn = 2;

    /// <summary>
    /// How far from promotion, at most, a piece counts (<see cref="PromotionThreat"/>): two turns' lucky rolls, as a
    /// regency gives.
    /// </summary>
    private const int FarthestSteps = 4;

    /// <summary>
    /// The most an enemy could gain by promoting a piece before the bot moves again (the user, 2026-11-28: Green's
    /// Rook took a lone Horse rather than the enemy Pawn about to promote). The piece's army moves on the turns, before
    /// the bot's next, of its own seat and of each ally commanding it (a regency); each turn a move, as likely as its
    /// dice let it, and a second one besides, as likely as a lucky roll (<see cref="SecondMoveChance"/>), so a Pawn two
    /// steps away shares the threat, and one four away, with a regency (the user, 2026-11-29). What promotion gains it
    /// is what the piece it becomes does, not what it scores taken (the same day: "the point value is its value as a
    /// target, not its value as a weapon"): what it would leave the team to lose, and what it would save its own side
    /// from losing, beyond the Pawn standing there (<see cref="WeaponOf"/>). One promoting where the team attacks
    /// counts only if it has a move left to get away (the user, 2026-11-28: let it promote and take what it becomes;
    /// but, 2026-11-29, a regent may move it away before the team can take it). A piece already where it may promote,
    /// none of its steps left, threatens most of all (the user's report 47d87e9a, 2026-12-26, game 863ad971: Athena,
    /// Yellow, left its Elephant where Black's Pawn, waiting on its last row, promoted into a Boat and took it:
    /// "yellow should have realized I had an unpromoted pawn that I could promote to a boat on my next move to capture
    /// its rook"; such a Pawn was left out, as if it had already promoted).
    /// </summary>
    internal static double PromotionThreat(DecisionRequest request, GameState after, ILookup<CellId, Attack> guards)
    {
        ImmutableList<(CellId Cell, Piece Piece, int Steps)> near =
        [
            .. after.Position.Occupants
                .Where(occupant => !after.Teams.AreAllied(occupant.Value.Owner, request.Seat))
                .Select(occupant => (
                    Cell: occupant.Key,
                    Piece: occupant.Value,
                    Steps: request.Rules.StepsToPromotion(after, occupant.Key) ?? int.MaxValue
                ))
                .Where(pawn => pawn.Steps <= FarthestSteps),
        ];
        if (near.IsEmpty)
        {
            return 0;
        }

        // before the bot's own next turn: an ally moving first cannot move the bot's pieces out of the way (report
        // 47d87e9a: Red, Yellow's ally, passed before Black promoted and took Yellow's Elephant)
        ImmutableDictionary<SeatId, int> turns = TurnsOf(request, after);
        int next = turns.GetValueOrDefault(request.Seat, int.MaxValue);
        return near
            .SelectMany(pawn =>
            {
                ImmutableList<int> moves =
                [
                    .. request.Rules.MoversOf(after, pawn.Piece.Owner)
                        .Where(seat => after.Teams.AreAllied(seat, pawn.Piece.Owner))
                        .Append(pawn.Piece.Owner)
                        .Distinct()
                        .Select(seat => turns.GetValueOrDefault(seat, int.MaxValue))
                        .Where(turn => turn < next),
                ];
                int moving = moves.Count;
                double pace = Math.Min(1, request.Rules.MovesPerTurn(pawn.Piece.Kind));
                double spared = 1 - TakenFirst(request, after, turns, pawn.Cell, moves.Append(next).Min());
                // its army must move before the team does, to promote it: a Pawn waiting on its last row too
                return moving == 0 || pawn.Steps > MostMovesPerTurn * moving
                    ? []
                    : LandingsOf(request, after, pawn.Cell, pawn.Piece, pawn.Steps)
                        .Select(landing => (
                            Landing: landing,
                            Chance: spared * AtLeast(pawn.Steps + (guards.Contains(landing) ? 1 : 0), moving, pace)
                        ))
                        .Where(landing => landing.Chance > 0)
                        .Select(landing =>
                            landing.Chance * WeaponOf(request, after, pawn.Cell, pawn.Piece, landing.Landing)
                        );
            })
            .Append(0)
            .Max();
    }

    /// <summary>
    /// How likely the enemy piece on <paramref name="cell"/> is to be taken by an ally of the bot before its own army
    /// moves (on turn <paramref name="before"/>): by a piece of the team attacking it, moved by an ally of the bot,
    /// not the bot itself, whose turn comes first, as likely as its dice let it move (the user, 2026-12-28, of a
    /// promotion threat counted nothing once an ally moved first: "Will our ally have an chance to move before the
    /// pawn? ... Is any piece ready to recapture"); the likeliest such taker, or none.
    /// </summary>
    private static double TakenFirst(
        DecisionRequest request,
        GameState after,
        ImmutableDictionary<SeatId, int> turns,
        CellId cell,
        int before
    ) =>
        AttacksBy(request, after, isAllied: true)[cell]
            .Where(attack => request.Rules.MoversOf(after, attack.Attacker.Owner)
                .Append(attack.Attacker.Owner)
                .Any(seat => IsAllyFirst(request, after, turns, seat, before))
            )
            .Select(attack => Math.Min(1, request.Rules.MovesPerTurn(attack.Attacker.Kind)))
            .Append(0)
            .Max();

    /// <summary>
    /// Whether the seat is an ally of the bot, not the bot itself, moving before turn <paramref name="before"/>.
    /// </summary>
    private static bool IsAllyFirst(
        DecisionRequest request,
        GameState after,
        ImmutableDictionary<SeatId, int> turns,
        SeatId seat,
        int before
    ) =>
        seat != request.Seat
        && after.Teams.AreAllied(seat, request.Seat)
        && turns.GetValueOrDefault(seat, int.MaxValue) < before;

    /// <summary>
    /// Where the piece on <paramref name="cell"/>, <paramref name="steps"/> from promotion, could be promoted: by its
    /// own moves, each a step nearer, onto empty cells but the last, which it may take.
    /// </summary>
    private static ImmutableHashSet<CellId> LandingsOf(
        DecisionRequest request,
        GameState after,
        CellId cell,
        Piece piece,
        int steps
    ) =>
    [
        .. Enumerable.Range(1, steps)
            .Aggregate(
                ImmutableHashSet.Create(cell),
                (frontier, step) =>
                [
                    .. frontier.SelectMany(from =>
                    {
                        GameState there = Moved(after, cell, from);
                        return request.Rules.MovesAt(there, piece.Owner, from)
                            .Where(move => (step == steps || there.Position.PieceAt(move.Target) is null)
                                && request.Rules.StepsToPromotion(Moved(there, from, move.Target), move.Target)
                                == steps - step
                            )
                            .Select(move => move.Target);
                    }),
                ]
            )
            .Where(landing => !request.Rules.PromotionsOf(Moved(after, cell, landing), landing).IsEmpty),
    ];

    private static GameState Moved(GameState after, CellId from, CellId to) =>
        after with { Position = after.Position.Relocate(from, to) };

    /// <summary>
    /// How likely a piece is to have at least <paramref name="needed"/> moves over <paramref name="turns"/> turns: each
    /// turn one, as likely as <paramref name="pace"/>, and then a second, as likely as <see cref="SecondMoveChance"/>.
    /// </summary>
    internal static double AtLeast(int needed, int turns, double pace)
    {
        ImmutableList<double> moves = Enumerable.Range(0, turns).Aggregate(
            ImmutableList.Create(1d),
            (sofar, _) =>
            [
                .. Enumerable.Range(0, sofar.Count + MostMovesPerTurn).Select(count =>
                    (sofar.ElementAtOrDefault(count) * (1 - pace))
                    + (count >= 1 ? sofar.ElementAtOrDefault(count - 1) * pace * (1 - SecondMoveChance) : 0)
                    + (count >= 2 ? sofar.ElementAtOrDefault(count - 2) * pace * SecondMoveChance : 0)
                ),
            ]
        );
        return moves.Skip(needed).Sum();
    }

    /// <summary>
    /// What the piece on <paramref name="cell"/> would gain its side as a weapon, promoted on
    /// <paramref name="landing"/> into the kind it may become that gains it the most: what the team could lose there
    /// more than to the Pawn standing there, and what the team could win there less (Proposed: the attacks and
    /// defences it makes at once, not those of the moves after). The most, not the kind that reaches farthest (the
    /// user's report 47d87e9a, 2026-12-26: Black's Pawn became a Boat, a short mover, to take Yellow's Elephant).
    /// Only a kind that would attack a piece of the team from the landing that the piece unpromoted there would not is
    /// judged so, the whole board weighed again: one that attacks nothing new is no new weapon against it. Judging
    /// every landing and kind took a second a position on a crowded board (the live game e5a85184, 2027-01-01: a
    /// Draughts Man two steps off, Tactician deciding for five minutes, so that the host passed for it, time after
    /// time). Remembered (<see cref="Weapons"/>): judged again only if what it depends on changed.
    /// </summary>
    private static double WeaponOf(DecisionRequest request, GameState after, CellId cell, Piece piece, CellId landing)
    {
        GameState pawn = Moved(after, cell, landing);
        ulong depends = WeaponDependsOn(request, after, pawn, piece, landing);
        WeaponKey key = new(
            request.Rules.Id,
            request.Seat,
            piece.Id,
            piece.Kind,
            cell,
            landing,
            after.DecidingSeat,
            after.AwaitedDice is null,
            after.Position.Occupants.Count,
            after.Prisoners.Count
        );
        if (Weapons.TryGetValue(key, out (ulong Depends, double Worth) known) && known.Depends == depends)
        {
            return known.Worth;
        }

        if (Weapons.Count >= MostWeaponsRemembered)
        {
            Weapons.Clear();
        }

        double worth = WeaponJudged(request, pawn, piece, landing);
        Weapons[key] = (depends, worth);
        return worth;
    }

    /// <summary>
    /// The promotion weapons judged (<see cref="WeaponOf"/>), each with what it depends on, so that a position met
    /// after a move elsewhere reuses it, as the board changes little between moves (the user, 2027-01-01: "bots should
    /// be able to remember threats, traps, opportunities and check whether they are still valid rather than
    /// reevaluating entire positions"): the same piece, on the same cell, to promote on the same landing, with the
    /// same seat to decide, and every cell the judgement depends on as it was: those cells kept only as a fingerprint
    /// of sixty-four bits, so that each weapon remembered costs some hundred bytes (the user, 2027-01-01, the host's
    /// memory near its limit: "I'm concerned that caching to reduce CPU could cause problems there").
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<
        WeaponKey,
        (ulong Depends, double Worth)
    > Weapons = new();

    /// <summary>
    /// How many promotion weapons are remembered at most: all forgotten once so many are; 4096, under a megabyte,
    /// unless the tests set it lower. A decision meets some hundreds.
    /// </summary>
    internal static int MostWeaponsRemembered { get; set; } = 4096;

    /// <summary>
    /// What a remembered promotion weapon is of (<see cref="Weapons"/>): with how many pieces stand on the board and
    /// are held, so that any capture, which may leave an army leaderless and commanded by an ally, forgets it.
    /// </summary>
    private readonly record struct WeaponKey(
        string Rules,
        SeatId Seat,
        PieceId Piece,
        PieceKindId Kind,
        CellId From,
        CellId Landing,
        SeatId? Deciding,
        bool IsUnrolled,
        int Standing,
        int Held
    );

    /// <summary>
    /// The cells a promotion weapon depends on, as they are: where the piece stands and lands, and every cell the
    /// piece attacks from the landing, as it is or promoted into any kind, with what stands there and attacks it, as a
    /// fingerprint (FNV-1a, sixty-four bits, of each cell so described, in the order of the cells).
    /// </summary>
    private static ulong WeaponDependsOn(
        DecisionRequest request,
        GameState after,
        GameState pawn,
        Piece piece,
        CellId landing
    )
    {
        ILookup<CellId, Attack> ours = AttacksBy(request, after, isAllied: true);
        ILookup<CellId, Attack> theirs = AttacksBy(request, after, isAllied: false);
        return request.Rules.PromotionsOf(pawn, landing)
            .Select(kind => pawn with { Position = pawn.Position.Place(landing, piece with { Kind = kind }) })
            .Prepend(pawn)
            .SelectMany(state => request.Rules.AttacksFrom(state, piece.Owner, landing).Select(attack => attack.Target))
            .Append(landing)
            .Distinct()
            .OrderBy(cell => cell.Value)
            // what the cell is as a judgement depends on it: the piece on it, if any, and every piece attacking it,
            // from where, of either side, so that a piece come near, or gone, or a line opened or closed through it
            // changes it
            .Select(cell => string.Join(
                ' ',
                ours[cell].Concat(theirs[cell])
                    .Select(attack => $"{attack.Attacker.Id.Value}@{attack.From.Value}")
                    .Order(StringComparer.Ordinal)
                    .Prepend($"{cell.Value}:{after.Position.PieceAt(cell)}")
            ))
            .Aggregate(
                14695981039346656037UL,
                (hash, described) => described.Append('\n').Aggregate(hash, (each, c) => (each ^ c) * 1099511628211UL)
            );
    }

    /// <summary>What the piece would gain its side promoted on the landing (<see cref="WeaponOf"/>), judged.</summary>
    private static double WeaponJudged(DecisionRequest request, GameState pawn, Piece piece, CellId landing)
    {
        ImmutableHashSet<CellId> attacked = TeamAttackedFrom(request, pawn, landing);
        DecisionRequest enemy = request with { Seat = piece.Owner };
        // judged as it stands only if some kind is judged promoted
        Lazy<double> before = new(() => Exposure(enemy, pawn) - Exposure(request, pawn));
        return request.Rules.PromotionsOf(pawn, landing) // a landing has some promotion
            .Select(kind => pawn with { Position = pawn.Position.Place(landing, piece with { Kind = kind }) })
            .Select(promoted => (
                Promoted: promoted,
                Newly: TeamAttackedFrom(request, promoted, landing).Except(attacked)
                    .Select(target => request.Rules.KeepingWorthOf(promoted.Position.PieceAt(target)!.Kind))
                    .Append(0)
                    .Max()
            ))
            .Where(each => each.Newly > 0)
            .OrderByDescending(each => each.Newly)
            .Take(MostPromotionsJudged)
            .Select(each => Exposure(request, each.Promoted) - Exposure(enemy, each.Promoted) + before.Value)
            .Append(0)
            .Max();
    }

    /// <summary>
    /// How many of the kinds a piece may promote into on a landing are judged on the whole board
    /// (<see cref="WeaponOf"/>): those newly attacking the dearest of the team's pieces, two. A Draughts Man may
    /// become any of some twenty kinds, each judged twice over the board: 37 such judgements, a quarter of a second,
    /// a position (the live game e5a85184, 2027-01-01).
    /// </summary>
    private const int MostPromotionsJudged = 2;

    /// <summary>The cells of the team's pieces that the piece on <paramref name="cell"/> attacks.</summary>
    private static ImmutableHashSet<CellId> TeamAttackedFrom(DecisionRequest request, GameState state, CellId cell) =>
    [
        .. request.Rules.AttacksOf(state, state.Position.PieceAt(cell)!.Owner) // the piece moved or promoted there
            .Where(attack => attack.From == cell
                && state.Position.PieceAt(attack.Target) is { } target
                && state.Teams.AreAllied(target.Owner, request.Seat)
            )
            .Select(attack => attack.Target),
    ];

    /// <summary>
    /// The most an enemy could win, before the piece's own army moves again, from a leader or heavy of the team that a
    /// move of its newly attacks (the user, 2026-12-03, on small games: bots "need to think more about downstream
    /// movements to keep their leaders and heavies safe"). A move of an enemy army whose turn comes before that of the
    /// piece's army (as <see cref="Exposure(DecisionRequest, GameState)"/> counts a loss: an ally moving in between
    /// does not move the piece away; report 8d8fc4f7, 2026-12-05: Red's King fled to two steps from Green's Dragon
    /// Horse, Green moving before Red, but Yellow, Red's ally, moving before Green, so that the move to attack it did
    /// not count), to an empty cell, from which the piece attacks such a piece it did not: what taking it would win,
    /// the piece less the attacker if guarded; in full, as likely as the dice let the attacker move, if the piece then
    /// has nowhere to flee (no move to a cell no enemy attacks) and the team does not attack the cell moved to,
    /// trapped; else only as likely as the dice let the attacker move twice (<see cref="IRulesApplying.TwiceChance"/>),
    /// the enemy taking on the same turn, before the team can take the attacker wherever it stepped (the same report:
    /// the Horse's every step to attack the King was beside it, and a double of the Horse's took the King).
    /// </summary>
    internal static double TrapThreat(
        DecisionRequest request,
        GameState after,
        ILookup<CellId, Attack> threats,
        ILookup<CellId, Attack> guards
    )
    {
        ImmutableDictionary<SeatId, int> turns = ArmyTurnsOf(request, after);
        return Traps(
            request,
            after,
            threats,
            guards,
            (army, target) => !after.Teams.AreAllied(army, request.Seat)
                && turns.GetValueOrDefault(army, int.MaxValue) < turns.GetValueOrDefault(target, int.MaxValue),
            trappedOnly: false
        );
    }

    /// <summary>
    /// The flip side of <see cref="TrapThreat"/>: the most the team could win by a trap it sets (the user, 2026-12-03:
    /// "bots that deliberately set traps rather than just luck into them"). A move of any army of the team, to a cell
    /// no enemy attacks, from which the piece newly attacks an enemy leader or heavy that would have nowhere to flee:
    /// what taking it would win, as likely as the dice let the piece move. Only a trap counts, as the enemy moves
    /// before the team can take, and saves a piece that can flee.
    /// </summary>
    internal static double TrapChance(
        DecisionRequest request,
        GameState after,
        ILookup<CellId, Attack> ours,
        ILookup<CellId, Attack> theirs
    ) =>
        after.Seats
            .Where(seat => !after.Teams.AreAllied(seat.Id, request.Seat))
            .Take(1)
            .Select(enemy => Traps(
                request with { Seat = enemy.Id },
                after,
                ours,
                theirs,
                (army, _) => after.Teams.AreAllied(army, request.Seat),
                trappedOnly: true
            ))
            .Append(0)
            .Max();

    /// <summary>
    /// The most a move of an army could win from a leader or heavy of the team of <paramref name="request"/>'s seat, as
    /// <see cref="TrapThreat"/> counts it, if <paramref name="isBefore"/> the army moves before the piece's army does;
    /// but for a piece trapped, nothing, if <paramref name="trappedOnly"/>.
    /// </summary>
    private static double Traps(
        DecisionRequest request,
        GameState after,
        ILookup<CellId, Attack> threats,
        ILookup<CellId, Attack> guards,
        Func<SeatId, SeatId, bool> isBefore,
        bool trappedOnly
    )
    {
        ImmutableDictionary<CellId, SeatId> prized = after.Position.Occupants
            .Where(occupant => after.Teams.AreAllied(occupant.Value.Owner, request.Seat)
                && (request.Rules.IsLeader(occupant.Value.Kind) || request.Rules.IsHeavy(occupant.Value.Kind))
            )
            .ToImmutableDictionary(occupant => occupant.Key, occupant => occupant.Value.Owner);
        return after.Seats
            .Where(seat => prized.Values.Any(owner => isBefore(seat.Id, owner)))
            .SelectMany(seat => request.Rules.MovesOf(after, seat.Id))
            .Where(move => after.Position.PieceAt(move.Target) is null)
            .Select(move => Trapped(
                request,
                after,
                move,
                [.. prized.Where(piece => isBefore(move.Attacker.Owner, piece.Value)).Select(piece => piece.Key)],
                threats,
                guards,
                trappedOnly
            ))
            .Append(0)
            .Max();
    }

    /// <summary>What the enemy would win by the attack the move makes on a piece <paramref name="prized"/>.</summary>
    private static double Trapped(
        DecisionRequest request,
        GameState after,
        Attack move,
        ImmutableHashSet<CellId> prized,
        ILookup<CellId, Attack> threats,
        ILookup<CellId, Attack> guards,
        bool trappedOnly
    )
    {
        int attacker = request.Rules.KeepingWorthOf(move.Attacker.Kind);
        double twice = trappedOnly ? 0 : request.Rules.TwiceChance(move.Attacker.Kind);
        double pace = Math.Min(1, request.Rules.MovesPerTurn(move.Attacker.Kind));
        GameState moved = after with { Position = after.Position.Relocate(move.From, move.Target) };
        ImmutableList<Attack> reach =
            request.Rules.AttacksFrom(moved, move.Attacker.Owner, move.Target);
        ImmutableList<Attack> made =
        [
            .. reach.Where(attack => prized.Contains(attack.Target)
                && threats[attack.Target].All(other => other.Attacker.Id != move.Attacker.Id)
            ),
        ];
        return made
            .Select(attack =>
            {
                Piece target = after.Position.PieceAt(attack.Target)!;
                int won = request.Rules.KeepingWorthOf(target.Kind) - (guards.Contains(attack.Target) ? attacker : 0);
                bool isTrapped = won > 0
                    && !guards.Contains(move.Target)
                    && !request.Rules.MovesAt(moved, target.Owner, attack.Target).Any(flight =>
                        flight.Target != move.Target
                        && !(moved.Position.PieceAt(flight.Target) is { } there
                            && after.Teams.AreAllied(there.Owner, target.Owner))
                        && !threats.Contains(flight.Target)
                        && reach.TrueForAll(other => other.Target != flight.Target)
                    );
                return Math.Max(0, won) * (isTrapped ? pace : twice);
            })
            .Append(0)
            .Max();
    }

    /// <summary>What the enemy would win by the fork the move makes, if it makes one; else nothing.</summary>
    private static double Forked(
        DecisionRequest request,
        GameState after,
        Attack move,
        ILookup<CellId, Attack> threats,
        ILookup<CellId, Attack> guards
    )
    {
        int forker = request.Rules.KeepingWorthOf(move.Attacker.Kind);
        GameState moved = after with { Position = after.Position.Relocate(move.From, move.Target) };
        ImmutableList<int> gains =
        [
            .. request.Rules.AttacksFrom(moved, move.Attacker.Owner, move.Target)
                .Where(attack => !threats.Contains(attack.Target))
                .Select(attack => (Cell: attack.Target, Piece: after.Position.PieceAt(attack.Target)))
                .Where(target => target.Piece is not null && after.Teams.AreAllied(target.Piece.Owner, request.Seat))
                .Select(target => request.Rules.KeepingWorthOf(target.Piece!.Kind) - (guards.Contains(target.Cell)
                    ? forker
                    : 0
                ))
                .Where(gain => gain > 0)
                .OrderDescending(),
        ];
        return gains.Count < 2 ? 0 : gains[1] * Math.Min(1, request.Rules.MovesPerTurn(move.Attacker.Kind));
    }

    /// <summary>What the <paramref name="owner"/>'s pieces on the board are worth: what its throne controls.</summary>
    internal static int StakeOf(IRulesApplying rules, GameState state, SeatId owner) =>
        state.Position.Occupants.Values.Where(piece => piece.Owner == owner).Sum(piece => rules.WorthOf(piece.Kind));

    /// <summary>
    /// Whether the action moves a piece of the bot's, taking nothing, from where it was safe to where an enemy
    /// attacks it and no piece of its team guards it: a piece given away (the user's report of 2026-11-28, #430:
    /// Pythia's Elephant stepped beside Red's Raja, which moved next and took it, nothing guarding it).
    /// </summary>
    internal static bool Hangs(DecisionRequest request, GameAction action) =>
        action is MoveAction move
        && request.State.Position.PieceAt(move.To) is null
        && IsHung(request, request.Rules.ApplyLegal(request.State, action).State, move.To)
        && !IsHung(request, request.State, move.From);

    /// <summary>
    /// The request, without the moves that leave a piece of the team to be lost (<see cref="Exposes"/>) or step out of
    /// the way of an enemy Pawn near promoting (<see cref="Unblocks"/>), for a bot whose network may judge one well,
    /// all but won or lost (the user's reports of 2026-11-28, #430, 2026-12-01, #434 and #448); as it is, if every
    /// move would. Or, if <paramref name="onlyTheMoved"/>, as before 2026-12-04: without the moves that leave the piece
    /// moved unguarded (<see cref="Hangs"/>) instead. If <paramref name="keepsFree"/>, without the moves that shut a
    /// heavy of the team in (<see cref="Boxes"/>) too.
    /// </summary>
    internal static DecisionRequest Guarded(
        DecisionRequest request,
        bool onlyTheMoved = false,
        bool isTimed = true,
        bool keepsFree = false
    )
    {
        ImmutableHashSet<PieceId> losing = onlyTheMoved ? [] : LosingOf(request, request.State, isTimed);
        ImmutableDictionary<PieceId, int> freedom = keepsFree ? FreedomOf(request, request.State) : [];
        ILookup<CellId, Attack> threats = AttacksBy(request, request.State, isAllied: false);
        double trapped = TrapThreat(
            request,
            request.State,
            threats,
            AttacksBy(request, request.State, isAllied: true)
        );
        ImmutableList<GameAction> kept =
        [
            .. request.LegalActions.Where(action =>
                !(onlyTheMoved ? Hangs(request, action) : Exposes(request, action, losing, isTimed))
                && !Unblocks(request, action)
                && !(keepsFree && Boxes(request, action, freedom))
                && !Doubles(request, action, trapped, threats)
            ),
        ];
        ImmutableList<GameAction> unfled = onlyTheMoved ? kept : Unfled(request, kept, losing, isTimed);
        return unfled.IsEmpty
            ? request
            : request with { LegalActions = unfled };
    }

    /// <summary>
    /// The <paramref name="kept"/> actions, but those moving a piece the team is losing where it stands
    /// (<paramref name="losing"/>) to where it is lost all the same, while another of them saves it: a piece in danger
    /// moved from one cell it is lost on to another is no flight (the user's report 3fec1fe8, #883, 2026-12-28, game
    /// 8185258f: Pythia, Green, moving Black's army, put Black's Boat, attacked on 36, on 18, where Yellow's Elephant
    /// took it "for free", when stepping a Pawn 53 to 45 saved it). A piece the team chooses to give up for
    /// something else is not moved, and stays a choice.
    /// </summary>
    private static ImmutableList<GameAction> Unfled(
        DecisionRequest request,
        ImmutableList<GameAction> kept,
        ImmutableHashSet<PieceId> losing,
        bool isTimed
    )
    {
        ImmutableList<(GameAction Action, GameState After, ImmutableHashSet<PieceId> Lost)> judged =
        [
            .. kept
                .Select(action => (Action: action, After: request.Rules.ApplyLegal(request.State, action).State))
                .Select(each => (each.Action, each.After, LosingOf(request, each.After, isTimed))),
        ];
        return
        [
            .. judged
                .Where(each => !(each.Action is MoveAction move
                    && request.State.Position.PieceAt(move.From) is { } moved
                    && losing.Contains(moved.Id)
                    && each.Lost.Contains(moved.Id)
                    && IsForNothing(request, each.After, move)
                    && judged.Any(other => !other.Lost.Contains(moved.Id))))
                .Where(each => !(each.Action is MoveAction move
                    && request.State.Position.PieceAt(move.From) is { } taker
                    && IsSpent(request, each.After, move, taker)
                    && each.Lost.Contains(taker.Id)
                    && judged.Any(other => !other.Lost.Contains(taker.Id))))
                .Select(each => each.Action),
        ];
    }

    /// <summary>
    /// Whether the move spends a heavy of the team on a lighter piece, a leader too, the game going on: a heavy lost
    /// for it (the caller sees to that) is worth more on the board than the points it scores (the user's report #882,
    /// game 8185258f: Pythia, Green, took Yellow's Raja with Black's Elephant, and Red, Yellow's regent then, took the
    /// Elephant back; "having an elephant on the board is more valuable than a king on the board", 2026-12-29).
    /// </summary>
    private static bool IsSpent(DecisionRequest request, GameState after, MoveAction move, Piece taker) =>
        after.Outcome is null
        && request.Rules.IsHeavy(taker.Kind)
        && request.State.Position.PieceAt(move.To) is { } taken
        && !request.Rules.IsHeavy(taken.Kind);

    /// <summary>
    /// Whether the move gains nothing by where it puts a piece that is lost there all the same: it takes nothing, and
    /// no piece of the team guards the cell, to take back what takes it (the user, 2026-12-29: a piece "will still be
    /// lost, but because of the square it is lost there is a piece ready to recapture").
    /// </summary>
    private static bool IsForNothing(DecisionRequest request, GameState after, MoveAction move) =>
        request.State.Position.PieceAt(move.To) is null && IsHung(request, after, move.To);

    /// <summary>
    /// Whether the move, taking nothing, leaves the team more to lose to an enemy's two moves in one turn than it had
    /// (<see cref="TrapThreat"/>, which was <paramref name="trapped"/>): a leader or heavy stepped, or left, where an
    /// enemy army moving before it may come and take it on a lucky roll (the user's report 3788f725, 2026-12-06, game
    /// ffd8fbd2: Pythia, Green, moved the user's Elephant from beside her Raja to 32, "where Red's Elephant, on 23,
    /// took it with its next turn's two moves": "from where her king was defending it to somewhere it was defenseless
    /// and useless"). Not a piece fleeing, attacked where it stands (<paramref name="threats"/>): a chance of being
    /// caught is better than being taken where it is.
    /// </summary>
    private static bool Doubles(
        DecisionRequest request,
        GameAction action,
        double trapped,
        ILookup<CellId, Attack> threats
    ) =>
        action is MoveAction move
        && request.State.Position.PieceAt(move.To) is null
        && !threats.Contains(move.From)
        && request.Rules.ApplyLegal(request.State, action).State is var after
        && TrapThreat(
            request,
            after,
            AttacksBy(request, after, isAllied: false),
            AttacksBy(request, after, isAllied: true)
        ) > trapped;

    /// <summary>
    /// The most cells a heavy of the team may have to move to and count as shut in (<see cref="Boxes"/>): three, the
    /// user's Elephant in report a2db4bd8 left two empty cells and a capture. Not leaders, whose palaces often hold
    /// them to as few.
    /// </summary>
    internal const int Boxed = 3;

    /// <summary>
    /// Whether the move leaves a heavy of the team, the bot's own or an ally's, with no more than
    /// <see cref="Boxed"/> cells to move to, where it had more before (<paramref name="freedom"/>,
    /// <see cref="FreedomOf"/>): a weapon shut in, lost without a capture (the user's report a2db4bd8, 2026-12-08,
    /// #564, game 42373bb6: Athena, Green, moved her Horse from 25 to 40, leaving the user's Elephant in its corner
    /// on 56 three cells of nine, "now trapping my own rook!").
    /// </summary>
    internal static bool Boxes(DecisionRequest request, GameAction action, ImmutableDictionary<PieceId, int> freedom) =>
        action is MoveAction
        && FreedomOf(request, request.Rules.ApplyLegal(request.State, action).State)
            .Any(after => after.Value <= Boxed && freedom.GetValueOrDefault(after.Key) > Boxed);

    /// <summary>How many cells each heavy of the team could move to, as the rules let it.</summary>
    internal static ImmutableDictionary<PieceId, int> FreedomOf(DecisionRequest request, GameState state)
    {
        ILookup<PieceId, CellId> targets = state.Seats
            .Where(seat => state.Teams.AreAllied(seat.Id, request.Seat))
            .SelectMany(seat => request.Rules.MovesOf(state, seat.Id))
            .ToLookup(move => move.Attacker.Id, move => move.Target);
        return state.Position.Occupants.Values
            .Where(piece => state.Teams.AreAllied(piece.Owner, request.Seat) && request.Rules.IsHeavy(piece.Kind))
            .ToImmutableDictionary(piece => piece.Id, piece => targets[piece.Id].Distinct().Count());
    }

    /// <summary>
    /// Whether the action, a move taking nothing, leaves a piece of the team - the one moved, or another it uncovers;
    /// the bot's own, or an ally's - where an enemy would win by starting an exchange on it (<see cref="Exchange"/>),
    /// though it would not before (<paramref name="losing"/>, <see cref="LosingOf"/>): a piece given away, even
    /// guarded, or one left to its owner to rescue (the user, 2026-12-03: bots forcing their human ally into something
    /// terrible, "that's happened many times"). More than <see cref="Hangs"/>, which sees only the piece moved, and
    /// only unguarded.
    /// </summary>
    internal static bool Exposes(
        DecisionRequest request,
        GameAction action,
        ImmutableHashSet<PieceId> losing,
        bool isTimed = true
    ) =>
        action is MoveAction move
        && request.State.Position.PieceAt(move.To) is null
        && !LosingOf(request, request.Rules.ApplyLegal(request.State, action).State, isTimed).IsSubsetOf(losing);

    /// <summary>
    /// The team's pieces, the bot's and its allies', that an enemy would win by starting an exchange on, each side
    /// taking with its cheapest while it pays, the piece itself not guarding its own cell; if
    /// <paramref name="isTimed"/>, not one the team strikes for first (<see cref="IsForestalled"/>).
    /// </summary>
    internal static ImmutableHashSet<PieceId> LosingOf(DecisionRequest request, GameState state, bool isTimed = true)
    {
        ILookup<CellId, Attack> enemies = AttacksBy(request, state, isAllied: false);
        ILookup<CellId, Attack> guards = AttacksBy(request, state, isAllied: true);
        ImmutableDictionary<SeatId, int> turns = isTimed ? ArmyTurnsOf(request, state) : [];
        return
        [
            .. state.Position.Occupants
                .Where(occupant =>
                    state.Teams.AreAllied(occupant.Value.Owner, request.Seat)
                    && enemies.Contains(occupant.Key)
                    && Exchange(
                        request.Rules.WorthOf(occupant.Value.Kind),
                        WorthsOf(request, enemies[occupant.Key]),
                        WorthsOf(request, guards[occupant.Key].Where(guard => guard.From != occupant.Key))
                    ) > 0
                    && !(isTimed && IsForestalled(enemies[occupant.Key], guards, turns))
                )
                .Select(occupant => occupant.Value.Id),
        ];
    }

    /// <summary>
    /// Whether the team strikes first for a piece its <paramref name="threats"/> attack: one enemy piece attacks it,
    /// and an army of the team that moves before that piece's (<paramref name="turns"/>, <see cref="ArmyTurnsOf"/>)
    /// attacks that piece, to take it before it can take, or else to move the piece away (the user's report
    /// fe7bb866, 2026-12-15, #677: Pythia, Green, its Raja gone, so that the user moved its army on their turn before
    /// Yellow's, would not line its Rook up with Yellow's, "so I could take it on my turn before yellow could move
    /// it", as Yellow's Rook would then attack its own).
    /// </summary>
    private static bool IsForestalled(
        IEnumerable<Attack> threats,
        ILookup<CellId, Attack> guards,
        ImmutableDictionary<SeatId, int> turns
    ) =>
        ForestallingOf(threats, guards, turns, _ => 1) > 0;

    /// <summary>
    /// How likely the team is to strike first for a piece its <paramref name="threats"/> attack, as
    /// <see cref="IsForestalled"/> has it: as likely as the surest of the team's pieces that could, each as its
    /// <paramref name="chance"/> says; none, if none could.
    /// </summary>
    internal static double ForestallingOf(
        IEnumerable<Attack> threats,
        ILookup<CellId, Attack> guards,
        ImmutableDictionary<SeatId, int> turns,
        Func<Attack, double> chance
    ) =>
        threats.Select(attack => (attack.From, attack.Attacker.Owner)).Distinct().ToImmutableList() is [var threat]
            ? guards[threat.From]
                .Where(guard => turns.GetValueOrDefault(guard.Attacker.Owner, int.MaxValue)
                    < turns.GetValueOrDefault(threat.Owner, int.MaxValue)
                )
                .Select(chance)
                .Append(0)
                .Max()
            : 0;

    /// <summary>
    /// Whether the action moves a piece of the bot's, safe where it stood and taking nothing, out of the way of an
    /// enemy piece near promotion, letting it step nearer (the user's report of 2026-12-01, #448: Pythia's Elephant,
    /// "perfectly blocking my black pawn", went "to Mars", and the Pawn went on).
    /// </summary>
    internal static bool Unblocks(DecisionRequest request, GameAction action) =>
        action is MoveAction move
        && request.State.Position.PieceAt(move.To) is null
        && !IsHung(request, request.State, move.From)
        && Freed(request, request.Rules.ApplyLegal(request.State, action).State, move.From);

    /// <summary>
    /// Whether an enemy piece within <see cref="FarthestSteps"/> of promotion could now step onto the cell, nearer
    /// promotion.
    /// </summary>
    private static bool Freed(DecisionRequest request, GameState after, CellId cell) =>
        after.Position.Occupants.Any(occupant =>
            !after.Teams.AreAllied(occupant.Value.Owner, request.Seat)
            && request.Rules.MovesAt(after, occupant.Value.Owner, occupant.Key).Any(step =>
                step.Target == cell
                && request.Rules.StepsToPromotion(Moved(after, occupant.Key, cell), cell)
                    .GetValueOrDefault(int.MaxValue)
                < Math.Min(FarthestSteps, request.Rules.StepsToPromotion(after, occupant.Key).GetValueOrDefault())
            )
        );

    /// <summary>
    /// Whether the team's piece on the cell, if any, is attacked by an enemy and guarded by none: the bot's own, or an
    /// ally's it moves, commanding its army (the user's report of 2026-12-01, #434: Athena, commanding the user's army,
    /// stepped the user's Elephant where Black's attacked it).
    /// </summary>
    private static bool IsHung(DecisionRequest request, GameState state, CellId cell) =>
        state.Position.PieceAt(cell) is { } piece
        && state.Teams.AreAllied(piece.Owner, request.Seat)
        && AttacksBy(request, state, isAllied: false).Contains(cell)
        && AttacksBy(request, state, isAllied: true)[cell].All(guard => guard.From == cell);

    /// <summary>How many jumps on from the first a chain of jumps is followed (<see cref="Chained"/>).</summary>
    private const int ChainJumps = 4;

    /// <summary>
    /// The attacks of the bot's team (<paramref name="isAllied"/>) or of its enemies, by target, a chain of jumps's
    /// too (<see cref="Chained"/>).
    /// </summary>
    internal static ILookup<CellId, Attack> AttacksBy(DecisionRequest request, GameState after, bool isAllied) =>
        CountedAttacks.GetOrCreateValue(after).GetOrAdd(
            (request.Rules, request.Seat, isAllied),
            key => after.Seats
                .Where(seat => after.Teams.AreAllied(seat.Id, key.Seat) == key.IsAllied)
                .SelectMany(seat => Chained(request, after, seat.Id, key.Rules.AttacksOf(after, seat.Id), ChainJumps))
                .ToLookup(attack => attack.Target)
        );

    /// <summary>
    /// Whether <paramref name="piece"/> is its army's last leader while an ally of its has none on the board: a regent,
    /// commanding that ally's army too, so that losing it loses the regency as well, worth as much again (the user's
    /// report c5538e91, 2026-12-31, game b3f81814: Green, Sage, regent of the user's Black, took Red's Raja with its
    /// Horse, leaving its own attacked: "This is not an equal trade because taking red's king gives yellow a regency,
    /// whereas loosing the green king loses its regency").
    /// </summary>
    internal static bool IsRegent(DecisionRequest request, GameState state, Piece piece)
    {
        if (!request.Rules.IsLeader(piece.Kind))
        {
            return false;
        }

        ImmutableList<Piece> leaders =
            [.. state.Position.Occupants.Values.Where(other => request.Rules.IsLeader(other.Kind))];
        return leaders.Count(other => other.Owner == piece.Owner) == 1
            && state.Seats.Any(seat => seat.Id != piece.Owner
                && state.Teams.AreAllied(seat.Id, piece.Owner)
                && !state.Retired.Contains(seat.Id)
                && leaders.All(other => other.Owner != seat.Id)
            );
    }

    /// <summary>
    /// Whether an enemy attacks <paramref name="piece"/> where it stands in the position the bot decides in: the
    /// danger the bot must answer now, not one its search foresees further on (in report aff40b96's game, Red's
    /// General, the last leader on the board, unattacked, was guarded in foreseen lines, Green's Rook left untaken).
    /// </summary>
    private static bool IsAttackedNow(DecisionRequest request, Piece piece) =>
        request.State.Position.Occupants.Any(occupant => occupant.Value.Id == piece.Id
            && AttacksBy(request, request.State, isAllied: !request.State.Teams.AreAllied(piece.Owner, request.Seat))
                [occupant.Key].Any()
        );

    /// <summary>
    /// The attacks counted for each state, by the rules, the seat whose team they are told for and which side: a state
    /// never changes, so neither do they, and one decision asks for the same state's many times over (2026-12-31: a
    /// Pythia decision's filtering counted its position's every attack again for each capture it weighed). Kept only
    /// while the state is.
    /// </summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<
        GameState,
        System.Collections.Concurrent.ConcurrentDictionary<
            (IRulesApplying Rules, SeatId Seat, bool IsAllied),
            ILookup<CellId, Attack>
        >
    > CountedAttacks = [];

    /// <summary>
    /// The attacks, and, for each that jumps a piece of another side's, landing beyond it, the attacks its piece
    /// would have from where it lands, the piece jumped gone, on up to <paramref name="jumps"/> jumps more: a piece
    /// that has jumped and taken may jump again in the same turn (the user's report f90a0fc8, 2026-12-29, game
    /// e0b40238: Metis, Green, moved its Camel from 101 to 66, before Red's checker on 79, which jumped it, then the
    /// user's King on 40 and Chariot on 14 behind it, 79 to 53 to 27 to 1: "Green's camel movement was a
    /// disaster!!!! It allowed a red checker to take the camel, my king, and my chariot!"; only the Camel was seen
    /// attacked). A jump is an attack whose piece may move to the cell beyond its target in line, empty, but not onto
    /// the target itself: a Chancellor taking on 21 from 15 that could move to 27 too takes by landing on 21.
    /// </summary>
    private static IEnumerable<Attack> Chained(
        DecisionRequest request,
        GameState state,
        SeatId seat,
        ImmutableList<Attack> attacks,
        int jumps
    )
    {
        ImmutableHashSet<(CellId From, CellId To)> moves =
            [.. request.Rules.MovesOf(state, seat).Select(move => (move.From, move.Target))];
        foreach (Attack attack in attacks)
        {
            yield return attack;
            CellId landing = new((2 * attack.Target.Value) - attack.From.Value);
            if (jumps == 0
                || !moves.Contains((attack.From, landing))
                || moves.Contains((attack.From, attack.Target))
                || state.Position.PieceAt(landing) is not null
                || state.Position.PieceAt(attack.Target) is not { } jumped
                || state.Teams.AreAllied(jumped.Owner, seat))
            {
                continue;
            }

            GameState landed = state with
            {
                Position = new Position(state.Position.Occupants.Remove(attack.Target)).Relocate(attack.From, landing),
            };
            ImmutableList<Attack> next =
            [
                .. request.Rules.AttacksFrom(landed, seat, landing).Where(then =>
                    landed.Position.PieceAt(then.Target) is { } taken
                    && !landed.Teams.AreAllied(taken.Owner, seat)
                ),
            ];
            // from where its piece stands now, as every attack is: the rest of the chain is its own to make
            foreach (Attack chained in Chained(request, landed, seat, next, jumps - 1))
            {
                yield return chained with { From = attack.From };
            }
        }
    }

    /// <summary>
    /// What the attackers are worth keeping (<see cref="IRulesApplying.KeepingWorthOf"/>), as each may be lost
    /// taking: the cheapest first.
    /// </summary>
    internal static ImmutableList<int> WorthsOf(DecisionRequest request, IEnumerable<Attack> attacks) =>
        [.. attacks.Select(attack => request.Rules.KeepingWorthOf(attack.Attacker.Kind)).Order()];
}
