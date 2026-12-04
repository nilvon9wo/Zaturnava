using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// What a bot may choose: anything legal but handing its turn to an ally, as it plays its own; petitioning for a piece
/// to be naturalized, which it decides apart (<see cref="Naturalizing.PetitionOf"/>), not as a play; taking a piece
/// of its own team, as an enemy army it commands may; or, thinking, a field promotion out of its time
/// (<see cref="IsTimely"/>). It retires only to save a draw (<see cref="SavesDraw"/>), and then does nothing else.
/// </summary>
internal static class Playable
{
    /// <summary>
    /// What the bot may choose; a field promotion out of its time too, unless <paramref name="isThoughtful"/>: Midas,
    /// greedy, and Random promote whenever they may.
    /// </summary>
    public static ImmutableList<GameAction> Of(DecisionRequest request, bool isThoughtful = true) =>
        request.LegalActions.OfType<RetireAction>().FirstOrDefault() is { } retiring && SavesDraw(request, retiring)
            ? [retiring]
            : [
                .. request.LegalActions.Where(action =>
                    action is not (HandOverAction or RetireAction or PetitionAction)
                    && !TakesOwnTeam(request, action)
                    && (!isThoughtful || IsTimely(request, action))
                ),
            ];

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
    /// Whether a field promotion is worth making now, for what the piece would do, not what it would be worth: never
    /// if it costs the bot an army it may move now (a leader made for an ally whose army the bot commands while it has
    /// none, rules.md §6.1b); if it wins the bot command of another army, as regency over a leaderless ally; else if,
    /// no enemy attacking it, no dearer target, it then attacks an enemy piece, a weapon, or reaches further, as a
    /// piece that may then leave its palace.
    /// Otherwise the bot waits for the right time, if it ever comes
    /// (the user's report of 2026-12-04: Naresuan, commanding the user's leaderless army, promoted the user's guard
    /// on its exposed throne to Silver General, which "immediately broke N's ability to coordinate our pieces": "A
    /// piece is not worth more just by existing - we don't get points for existence. It's only worth more as a target
    /// or as a weapon"; "there could be valid reasons to promote even when it won't attack right away. The attack
    /// might be several moves in the future. Or, I may want a piece that can leave the palace ... I might have wanted
    /// to promote it so I could have taken regency").
    /// </summary>
    private static bool IsTimely(DecisionRequest request, GameAction action)
    {
        if (action is not PromoteOwnAction promotion)
        {
            return true;
        }

        GameState after = request.Rules.ApplyLegal(request.State, promotion).State;
        ImmutableHashSet<SeatId> before = Commanded(request.State, request.LegalActions);
        ImmutableHashSet<SeatId> then = Commanded(after, request.Rules.LegalActions(after));
        ImmutableList<CellId> reach =
        [
            .. Careful.AttacksBy(request, after, isAllied: true)
                .Where(target => target.Any(attack => attack.From == promotion.Cell))
                .Select(target => target.Key),
        ];
        int reached = Careful.AttacksBy(request, request.State, isAllied: true)
            .Count(target => target.Any(attack => attack.From == promotion.Cell));
        int enemies = reach.Count(cell =>
            after.Position.PieceAt(cell) is { } piece && !after.Teams.AreAllied(piece.Owner, request.Seat)
        );
        int use = enemies + reach.Count - reached;
        return before.IsSubsetOf(then)
            && (then.Count > before.Count
                || (use > 0 && !Careful.AttacksBy(request, after, isAllied: false)[promotion.Cell].Any()));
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
