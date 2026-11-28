using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Hiring a captured mercenary the bot does not need, so that it cannot escape back to the enemy's service (the user,
/// 2026-11-28: "If they captured a mercenary, even if they don't need it, if they are sufficiently ahead on points,
/// they might want to hire a mercenary even if they don't need it, just so it doesn't escape and return to services
/// of their enemy. Of course, to be weighed against this: What is the current margin of points? And how does hiring a
/// mercenary (which consumes a move) effect their tempo."). The position's own judgement sees only the points a hire
/// costs, never the escape it forestalls, so it would not hire for that alone. Proposed: the dearest enemy mercenary
/// the bot holds, when its team's lead stays clear after paying (<see cref="Temper.Lead"/> times the ruleset's clear
/// lead), and the move it takes costs no capture: none is to be had this turn.
/// </summary>
internal static class Denial
{
    public static HireAction? HireOf(DecisionRequest request, Temper temper)
    {
        GameState state = request.State;
        bool mayTake = request.LegalActions.OfType<MoveAction>().Any(move =>
            state.Position.PieceAt(move.To) is { } there && !state.Teams.AreAllied(there.Owner, request.Seat)
        );
        double clear = temper.Lead * request.Rules.ClearLead;
        return mayTake
            ? null
            : request.LegalActions.OfType<HireAction>()
                .Select(hire => (
                    Hire: hire,
                    Prisoner: state.Prisoners.First(prisoner => prisoner.Piece.Id == hire.Piece),
                    After: request.Rules.ApplyLegal(state, hire).State
                ))
                .Where(hiring => !state.Teams.AreAllied(hiring.Prisoner.Piece.Owner, request.Seat))
                .Where(hiring => LeadOf(request, hiring.After) >= clear)
                .OrderByDescending(hiring => request.Rules.WorthOf(hiring.Prisoner.Piece.Kind))
                .Select(hiring => hiring.Hire)
                .FirstOrDefault();
    }

    /// <summary>The points of the bot's team, less its enemies', in <paramref name="state"/>.</summary>
    private static int LeadOf(DecisionRequest request, GameState state) =>
        state.Scores.Sum(score => (state.Teams.AreAllied(score.Key, request.Seat) ? 1 : -1) * score.Value);
}
