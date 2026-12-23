using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// What a palace means to the pieces confined to one (specification §5): such a piece in a palace stays in that
/// palace, whosever it is. One outside every palace moves freely until it enters one, which then holds it. Only the
/// Xiangqi General's flying-general capture takes it out (§6.4): onto a leader, wherever that stands. A piece whose
/// confinement was bought off (§7) goes where it likes. An army in Desperation may take its pieces out too
/// (<see cref="IsDesperate"/>).
/// </summary>
public static class PalaceConfinement
{
    /// <summary>
    /// The edition from which an army may be in Desperation (the user's report e1797a9b and comment on #722,
    /// 2026-12-21; open question Q5, answered 2026-12-23). A game played before replays as it was played.
    /// </summary>
    public const int DesperationEdition = 42;

    /// <summary>
    /// How many king's steps from its leader a palace-bound piece of an army in Desperation, near it, must stay
    /// within (the user: "within two king's steps of the leader").
    /// </summary>
    public const int LeaderReach = 2;

    /// <summary>The kinds a palace holds: those with a restriction keeping them in it.</summary>
    public static ImmutableHashSet<PieceKindId> Confined { get; } =
    [
        .. GrandLegionsPieces.Catalogue
            .Where(piece => piece.Restrictions.Any(restriction => restriction.IsConfining))
            .Select(piece => piece.Id),
    ];

    /// <summary>Whether a palace lets <paramref name="move"/> be made, in a game with palaces or without.</summary>
    public static bool MayMove([Required] GameState state, [Required] Move move) =>
        !Confined.Contains(move.Mover.Kind)
        || state.IsLifted(move.Mover, LiftKind.Area)
        || (state.Palaces ?? []).Values.FirstOrDefault(palace => palace.Contains(move.From)) is not { } held
        || held.Contains(move.To)
        || IsFlyingCapture(state, move);

    /// <summary>
    /// Whether a palace lets <paramref name="move"/> be made on <paramref name="grid"/>: as
    /// <see cref="MayMove(GameState, Move)"/>; but a piece a palace holds, of an army in Desperation, goes anywhere,
    /// in or out of a palace, so long as it stays within <see cref="LeaderReach"/> king's steps of each leader of its
    /// army it was within them of (the user: "A palace-bound piece within two king's steps of its surviving leader
    /// must remain within that distance when moving"; "Once the leader is more than two king's steps away, the piece
    /// is free of that restriction").
    /// </summary>
    public static bool MayMove([Required] GameState state, [Required] SquareGridTopology grid, [Required] Move move) =>
        Confined.Contains(move.Mover.Kind)
        && !state.IsLifted(move.Mover, LiftKind.Area)
        && IsDesperate(state, move.Mover.Owner)
            ? StaysNearItsLeaders(state, grid, move)
            : MayMove(state, move);

    /// <summary>
    /// Whether <paramref name="seat"/>'s army is in Desperation: from <see cref="DesperationEdition"/> on, once it was
    /// at a turn's end (<see cref="GameState.Desperate"/>), or now, with pieces a palace holds on the board but none
    /// that may leave it (the user's comment on #722: "It activates automatically when no surviving pieces have normal
    /// permission to leave the palace"; "Palace-bound pieces may subsequently leave the palace").
    /// </summary>
    public static bool IsDesperate([Required] GameState state, SeatId seat)
    {
        if (state.Edition < DesperationEdition)
        {
            return false;
        }

        ImmutableList<Piece> army =
            [.. state.Position.Occupants.Select(occupant => occupant.Value).Where(piece => piece.Owner == seat)];
        return state.Desperate.Contains(seat)
            || (army.Any(IsBound) && army.All(piece => IsBound(piece) && !state.IsLifted(piece, LiftKind.Area)));

        static bool IsBound(Piece piece) => Confined.Contains(piece.Kind);
    }

    /// <summary>
    /// Whether the move keeps its piece within <see cref="LeaderReach"/> king's steps of each leader of its army it
    /// was within them of; any move, if none (the user: "If there is no surviving leader, there is no proximity
    /// restriction").
    /// </summary>
    private static bool StaysNearItsLeaders(GameState state, SquareGridTopology grid, Move move) =>
        state.Position.Occupants
            .Where(occupant => occupant.Value.Owner == move.Mover.Owner
                && GrandLegionsRules.Leaders.Contains(occupant.Value.Kind)
                && occupant.Key != move.From
            )
            .Where(leader => KingSteps(grid, leader.Key, move.From) <= LeaderReach)
            .All(leader => KingSteps(grid, leader.Key, move.To) <= LeaderReach);

    private static int KingSteps(SquareGridTopology grid, CellId from, CellId to) =>
        Math.Max(
            Math.Abs(grid.ColumnOf(from) - grid.ColumnOf(to)),
            Math.Abs(grid.RowOf(from) - grid.RowOf(to))
        );

    /// <summary>The Xiangqi General taking a leader: by its flying-general capture, if not by a step.</summary>
    private static bool IsFlyingCapture(GameState state, Move move) =>
        move.Mover.Kind == GrandLegionsPieces.XiangqiGeneral
        && state.Position.PieceAt(move.To) is { } taken
        && GrandLegionsRules.Leaders.Contains(taken.Kind);
}
