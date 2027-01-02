using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// The endgame, as the stronger bots play it (the user's request of 2026-11-25: "a search to the end of the game when
/// few pieces are left, and learned patterns for common endings such as two Rooks against a lone Raja"). With few
/// pieces left (<see cref="IsEndgame"/>), a position is cheap to look into, so they look much further ahead
/// (<see cref="Budget"/>); and they press the enemy's leaders as a ladder mate does (<see cref="Pressure"/>): each
/// cell a leader could flee to that the team attacks, or that the board's edge or its own pieces take from it, is a
/// cell closer to taking it, and a leader attacked is closer still. So two Rooks against a lone Raja close in on it,
/// rather than sail to nowhere. Proposed, all of it, for playing to tune.
/// </summary>
internal static class Endgame
{
    /// <summary>
    /// How many of a board's cells make room for each piece of an endgame (Proposed): on a board of 64 cells, as
    /// Chaturaji 2027's, eight pieces of every seat still playing, or fewer, make an endgame.
    /// </summary>
    public const int CellsPerPiece = 8;

    /// <summary>How much further the bots look in an endgame than before it, as positions they may judge.</summary>
    public const int Budget = 16_000;

    /// <summary>
    /// How long Sage, which otherwise looks no further than its own turn, may think in an endgame: a sixth of the bots'
    /// common <see cref="Deadline.Limit"/>, 5 seconds, and as unreachable when the tests make that so.
    /// </summary>
    public static TimeSpan SageLimit => Deadline.Limit / 6;

    /// <summary>How many actions Sage follows at each decision past its first, in an endgame.</summary>
    public const int Width = 6;

    /// <summary>What a cell a leader could flee to weighs, by the weight of a point of material (Proposed).</summary>
    public const double PerEscape = 0.25;

    /// <summary>What a leader attacked weighs besides, by the weight of a point of material (Proposed).</summary>
    public const double PerAttack = 0.5;

    /// <summary>
    /// Whether few enough pieces are left on the board, for its size (<see cref="CellsPerPiece"/>), those of seats
    /// retired aside.
    /// </summary>
    public static bool IsEndgame(IRulesApplying rules, GameState state) =>
        rules.Topology.Cells.Count / CellsPerPiece is > 0 and var most
        && state.Position.Occupants.Values.Count(piece => IsPlaying(state, piece)) <= most;

    /// <summary>
    /// How much of what the team has on the board its enemies may have, at most, for the team to finish them off, with
    /// <see cref="Hunting.Finishes"/> (Proposed): a quarter.
    /// </summary>
    public const double Lopsided = 0.25;

    /// <summary>
    /// What each step between an enemy piece and the team's nearest counts against the team, finishing an enemy off,
    /// by the weight of a point of material, if <see cref="Hunting.Approach"/> counts less (Proposed).
    /// </summary>
    public const double FinishApproach = 0.5;

    /// <summary>
    /// Whether the team's enemies have on the board, but retired seats, no more than <see cref="Lopsided"/> of what
    /// the team has, and something; or no more than it has, with no more than <see cref="Lopsided"/> of its moves: an
    /// enemy nearly gone, to be finished off.
    /// </summary>
    public static bool IsLopsided(DecisionRequest request, GameState state)
    {
        (int ours, int theirs) = state.Position.Occupants.Values
            .Where(piece => IsPlaying(state, piece))
            .Aggregate((Ours: 0, Theirs: 0), (sum, piece) => state.Teams.AreAllied(piece.Owner, request.Seat)
                ? (sum.Ours + request.Rules.WorthOf(piece.Kind), sum.Theirs)
                : (sum.Ours, sum.Theirs + request.Rules.WorthOf(piece.Kind))
            );
        return theirs > 0
            && (theirs <= Lopsided * ours
                || IsLeadersAlone(request, state)
                || (theirs <= ours && MovesOf(request, state, isAllied: true) is > 0 and var moves
                    && MovesOf(request, state, isAllied: false) <= Lopsided * moves));
    }

    /// <summary>
    /// Whether the team's enemies have only leaders left on the board, but retired seats, and the team a piece besides
    /// its leaders: a leader's worth is what it costs to lose, not what it does, so however dear, a lone leader is to
    /// be finished off (a King and a Rook, with an ally's King, shuffled for fifty turns against a lone King on Grand
    /// Legions' medium board, 2027-01-01, its King worth 70 of the team's 151, and its eight moves over a quarter of
    /// the team's 29; the user, 2026-12-31: endgames judged "by population count and composition").
    /// </summary>
    private static bool IsLeadersAlone(DecisionRequest request, GameState state)
    {
        ImmutableList<Piece> playing = [.. state.Position.Occupants.Values.Where(piece => IsPlaying(state, piece))];
        return playing.TrueForAll(piece =>
                state.Teams.AreAllied(piece.Owner, request.Seat) || request.Rules.IsLeader(piece.Kind)
            )
            && playing.Exists(piece =>
                state.Teams.AreAllied(piece.Owner, request.Seat) && !request.Rules.IsLeader(piece.Kind)
            );
    }

    /// <summary>
    /// How many moves the armies of the team, or its enemies, still playing could make: what their pieces can do, not
    /// only what they are worth (the user, 2026-12-31, on report 1ed97ceb: "endgame needs to consider population
    /// count and composition, not just piece value"; Green's Guards and General, held near one another in its palace,
    /// worth much and doing little).
    /// </summary>
    private static int MovesOf(DecisionRequest request, GameState state, bool isAllied) =>
        state.Seats
            .Where(seat => state.Teams.AreAllied(seat.Id, request.Seat) == isAllied && !state.Retired.Contains(seat.Id))
            .Sum(seat => request.Rules.MovesOf(state, seat.Id).Count);

    /// <summary>
    /// How hard the team presses the enemy's leaders and heavy pieces, each by its share (<see cref="Hunting"/>): for
    /// each on the board, each cell it could move to that the team does not attack counts against, at
    /// <see cref="PerEscape"/>; and the piece attacked counts for, at <see cref="PerAttack"/>; scaled by
    /// <paramref name="scale"/>, the weight of a point of material.
    /// </summary>
    public static double Pressure(
        DecisionRequest request,
        GameState state,
        ILookup<CellId, Attack> ours,
        double scale,
        Hunting hunting
    )
    {
        bool isFinishing = hunting.Finishes && IsLopsided(request, state);
        ImmutableList<(SeatId Seat, CellId Cell, double Share)> pressed =
        [
            .. state.Position.Occupants
                .Where(occupant => !state.Teams.AreAllied(occupant.Value.Owner, request.Seat)
                    && IsPlaying(state, occupant.Value)
                )
                .Select(occupant => (
                    occupant.Value.Owner,
                    occupant.Key,
                    request.Rules.IsLeader(occupant.Value.Kind) ? hunting.Leaders
                        : request.Rules.IsHeavy(occupant.Value.Kind) ? hunting.Heavies
                        : 0
                ))
                .Select(piece => isFinishing ? piece with { Item3 = Math.Max(1, piece.Item3) } : piece)
                .Where(piece => piece.Item3 > 0),
        ];
        ImmutableList<Chaser> chasers = hunting.Timed ? ChasersOf(request, state) : [];
        ImmutableDictionary<SeatId, int> turns = hunting.Timed
            ? Careful.ArmyTurnsOf(request, state)
            : [];
        double pressure = hunting.Escapes is { } most
            ? pressed.Sum(piece => piece.Share
                * Cornered(request, state, piece.Seat, piece.Cell, ours, most, [
                    .. chasers.Where(chaser => chaser.Turn < turns.GetValueOrDefault(piece.Seat, int.MaxValue)),
                ])
            )
            : pressed
                .GroupBy(piece => (piece.Seat, piece.Share))
                .Sum(same => same.Key.Share
                    * Pressed(request, state, same.Key.Seat, [.. same.Select(piece => piece.Cell)], ours)
                );
        double approach = isFinishing ? Math.Max(hunting.Approach, FinishApproach) : hunting.Approach;
        double distance = approach > 0
            ? approach * pressed.Sum(piece => piece.Share
                * (hunting.ByMoves ? MovesTo(request, state, piece.Cell) : StepsTo(request, state, piece.Cell))
            )
            : 0;
        double room = hunting.Confines <= 0 ? 0 : hunting.Confines * pressed
            .Where(piece => request.Rules.IsLeader(state.Position.PieceAt(piece.Cell)!.Kind))
            .Sum(piece => piece.Share * RoomOf(request, state, piece.Cell, ours));
        double stalled = state.RepeatedTurns + state.IdlePasses > 0 && IsLopsided(request, state)
            ? PerStall * (state.RepeatedTurns + state.IdlePasses)
            : 0;
        return scale * (pressure - distance - room - stalled);
    }

    /// <summary>
    /// What each turn in a row passed, or moved back to a position seen before, counts against a team finishing off
    /// an enemy nearly gone, by the weight of a point of material (Proposed): so that it makes progress rather than
    /// pass and shuffle while the enemy's leader sits boxed in (Sage, two Elephants and a Raja against a lone Raja,
    /// passed and moved back and forth for fifty turns, winning only on points; the user, 2026-12-31: endgames
    /// "drag out" games and are "the highest point of frustration").
    /// </summary>
    public const double PerStall = 0.25;

    /// <summary>
    /// What each cell counts against the team, by a hunted leader's share, that the leader could walk to, a King's step
    /// at a time, over cells the team does not attack, empty or the team's own (Proposed), unless
    /// <see cref="Hunting.Confines"/> says otherwise: the box it is shut in, so that shrinking the
    /// box is progress, where moves that leave its next escapes as they were all seemed as good as passing (Sage, two
    /// Elephants and a Raja against a lone Raja, passed on most turns; the user, 2026-12-31: "Improving endgame should
    /// be a priority").
    /// </summary>
    public const double PerRoom = 0.1;

    /// <summary>
    /// How many cells the leader on <paramref name="cell"/> could walk to, a King's step at a time, over empty cells
    /// the team does not attack (<see cref="PerRoom"/>).
    /// </summary>
    private static int RoomOf(DecisionRequest request, GameState state, CellId cell, ILookup<CellId, Attack> ours)
    {
        ImmutableDictionary<(int X, int Y), CellId> cells = request.Rules.Topology.Cells.ToImmutableDictionary(
            each => ((int)request.Rules.Topology.LayoutOf(each).X, (int)request.Rules.Topology.LayoutOf(each).Y)
        );
        HashSet<CellId> seen = [cell];
        Queue<CellId> next = new([cell]);
        while (next.TryDequeue(out CellId from))
        {
            CellLayout at = request.Rules.Topology.LayoutOf(from);
            Steps.Select(step => ((int)at.X + step.X, (int)at.Y + step.Y))
                .Where(cells.ContainsKey)
                .Select(place => cells[place])
                .Where(to => !ours.Contains(to)
                    && (state.Position.PieceAt(to) is not { } piece
                        || state.Teams.AreAllied(piece.Owner, request.Seat))
                    && seen.Add(to)
                )
                .ToList()
                .ForEach(next.Enqueue);
        }

        return seen.Count - 1;
    }

    /// <summary>
    /// How much more, at most, the team's lead on points counts as the rounds with no piece taken run out, by the
    /// weight of a point (Proposed): half again, when the game is about to end on points. So a team ahead on points
    /// may wait the game out, and one behind on points, however much it has on the board, must take something
    /// before the count ends it (the user, 2027-01-01: a team with much material but few points risks "losing on
    /// points" in a long ending).
    /// </summary>
    public const double PerClock = 0.5;

    /// <summary>
    /// How much of the second half of the rounds that may pass with no piece taken is gone, squared, so that it tells
    /// only near the end, and nothing at all before the half (where it tipped Palamedes' near ties); none, for a
    /// ruleset with no such count.
    /// </summary>
    public static double ClockOf(DecisionRequest request, GameState state) =>
        request.Rules.QuietRounds is { } rounds
            ? Math.Pow(
                Math.Clamp(
                    (2d * state.TurnsSinceCapture
                        / Math.Max(1, state.Seats.Count(seat => !state.Retired.Contains(seat.Id)) * rounds)) - 1,
                    0,
                    1
                ),
                2
            )
            : 0;

    /// <summary>A King's steps.</summary>
    private static readonly ImmutableArray<(int X, int Y)> Steps =
        [(-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1)];

    /// <summary>
    /// How many steps, as a King walks them, the team's nearest piece needs to stand beside <paramref name="cell"/>;
    /// none, if the team has no piece on the board.
    /// </summary>
    private static int StepsTo(DecisionRequest request, GameState state, CellId cell)
    {
        CellLayout target = request.Rules.Topology.LayoutOf(cell);
        return state.Position.Occupants
            .Where(occupant => state.Teams.AreAllied(occupant.Value.Owner, request.Seat)
                && IsPlaying(state, occupant.Value)
            )
            .Select(occupant => request.Rules.Topology.LayoutOf(occupant.Key))
            .Select(layout => (int)Math.Max(Math.Abs(layout.X - target.X), Math.Abs(layout.Y - target.Y)) - 1)
            .DefaultIfEmpty(0)
            .Min();
    }

    /// <summary>
    /// The most moves <see cref="MovesTo"/> looks ahead for a piece: one more counts for any piece that needs more, or
    /// cannot get there at all.
    /// </summary>
    public const int MostMoves = 3;

    /// <summary>
    /// How many of its own moves the team's nearest piece needs, over empty cells and around what stands in its way on
    /// the board as it is, before it attacks <paramref name="cell"/>: none, for one attacking it already; one more than
    /// <see cref="MostMoves"/>, for every piece needing more, or if the team has none on the board (Proposed).
    /// </summary>
    internal static int MovesTo(DecisionRequest request, GameState state, CellId cell) =>
        state.Position.Occupants
            .Where(occupant => state.Teams.AreAllied(occupant.Value.Owner, request.Seat)
                && IsPlaying(state, occupant.Value)
            )
            .Select(occupant => MovesOf(request, state, occupant.Value.Owner, occupant.Key, cell))
            .DefaultIfEmpty(MostMoves + 1)
            .Min();

    /// <summary>
    /// How many moves the piece of <paramref name="seat"/> on <paramref name="from"/> needs to attack
    /// <paramref name="target"/>, the rest of the board left as it is (<see cref="MovesTo"/>).
    /// </summary>
    private static int MovesOf(DecisionRequest request, GameState state, SeatId seat, CellId from, CellId target)
    {
        HashSet<CellId> seen = [from];
        ImmutableList<CellId> frontier = [from];
        for (int moves = 0; moves <= MostMoves && frontier.Count > 0; moves++)
        {
            if (frontier.Any(at => request.Rules.AttacksFrom(Placed(state, from, at), seat, at)
                    .Any(attack => attack.Target == target)
                ))
            {
                return moves;
            }

            frontier =
            [
                .. frontier.SelectMany(at => request.Rules.MovesAt(Placed(state, from, at), seat, at))
                    .Select(move => move.Target)
                    .Where(to => state.Position.PieceAt(to) is null && seen.Add(to)),
            ];
        }

        return MostMoves + 1;
    }

    /// <summary>The position with the piece on <paramref name="from"/> on <paramref name="at"/> instead.</summary>
    private static GameState Placed(GameState state, CellId from, CellId at) =>
        from == at ? state : state with { Position = state.Position.Relocate(from, at) };

    /// <summary>
    /// How cornered one enemy piece is (the user, 2026-11-27: "it only just needs one unguarded square ... or whether
    /// there will be time to escape"): attacked, at <see cref="PerAttack"/>; and each cell it could flee to that the
    /// team does not attack, but no more than <paramref name="most"/> of them, at <see cref="PerEscape"/>, as likely
    /// to count as the dice are to let it move at all (<see cref="IRulesApplying.MovesPerTurn"/>). Each cell counts as
    /// safe as the <paramref name="chasers"/>, the team's pieces that move before the piece does, leave it: a chaser
    /// that could cover it in one move takes from its safety as likely as the dice are to let that chaser move (the
    /// user, 2026-11-27: a cell several steps from a piece "could be as little as one turn away if both the enemy and
    /// the ally are able to move it twice per turn ... the (im)probability should be weighed towards the safety of the
    /// square"); with none, each counts whole.
    /// </summary>
    private static double Cornered(
        DecisionRequest request,
        GameState state,
        SeatId seat,
        CellId cell,
        ILookup<CellId, Attack> ours,
        int most,
        ImmutableList<Chaser> chasers
    )
    {
        double safest = request.Rules.MovesAt(state, seat, cell)
            .Select(move => move.Target)
            .Distinct()
            .Where(target => !ours.Contains(target))
            .Select(target => chasers
                .Where(chaser => chaser.Covers.Contains(target))
                .Aggregate(1d, (safety, chaser) => safety * (1 - chaser.Chance))
            )
            .OrderDescending()
            .Take(most)
            .Sum();
        double chance = Math.Min(1, request.Rules.MovesPerTurn(state.Position.PieceAt(cell)!.Kind));
        return (ours.Contains(cell) ? PerAttack : 0) - (PerEscape * chance * safest);
    }

    /// <summary>
    /// One of the team's pieces as it may chase: when its army moves next (<see cref="Careful.ArmyTurnsOf"/>), how
    /// likely the dice are to let it move, and the cells it would attack after any one move of its.
    /// </summary>
    private sealed record Chaser(int Turn, double Chance, ImmutableHashSet<CellId> Covers);

    /// <summary>The team's pieces, each as it may chase.</summary>
    private static ImmutableList<Chaser> ChasersOf(DecisionRequest request, GameState state)
    {
        ImmutableDictionary<SeatId, int> turns = Careful.ArmyTurnsOf(request, state);
        return
        [
            .. state.Seats
                .Where(army => state.Teams.AreAllied(army.Id, request.Seat) && !state.Retired.Contains(army.Id))
                .SelectMany(army => request.Rules.MovesOf(state, army.Id)
                    .GroupBy(move => move.From)
                    .Select(moves => new Chaser(
                        turns.GetValueOrDefault(army.Id, int.MaxValue),
                        Math.Min(1, request.Rules.MovesPerTurn(moves.First().Attacker.Kind)),
                        [
                            .. moves.Select(move => move.Target).Distinct().SelectMany(target =>
                                CoveredFrom(request, state, army.Id, moves.Key, target)
                            ),
                        ]
                    ))
                ),
        ];
    }

    /// <summary>How hard one enemy's pieces, at <paramref name="cells"/>, are pressed.</summary>
    private static double Pressed(
        DecisionRequest request,
        GameState state,
        SeatId seat,
        ImmutableHashSet<CellId> cells,
        ILookup<CellId, Attack> ours
    )
    {
        ImmutableList<Attack> moves = [.. request.Rules.MovesOf(state, seat).Where(move => cells.Contains(move.From))];
        int free = moves.Select(move => move.Target).Distinct().Count(target => !ours.Contains(target));
        int attacked = cells.Count(ours.Contains);
        return (PerAttack * attacked) - (PerEscape * free);
    }

    /// <summary>What the army's piece on <paramref name="from"/> attacks, moved to <paramref name="to"/>.</summary>
    private static IEnumerable<CellId> CoveredFrom(
        DecisionRequest request,
        GameState state,
        SeatId army,
        CellId from,
        CellId to
    ) =>
        request.Rules.AttacksFrom(state with { Position = state.Position.Relocate(from, to) }, army, to)
            .Select(attack => attack.Target);

    /// <summary>
    /// The weight of a point of material, by <paramref name="weights"/>: none, if they weigh none, so that weights
    /// that leave material out leave the pressure out too.
    /// </summary>
    public static double ScaleOf(SageWeights weights) => Math.Abs(weights.Material.Mean);

    /// <summary>A piece on the board that is not retired.</summary>
    private static bool IsPlaying(GameState state, Piece piece) => !state.Retired.Contains(piece.Owner);
}
