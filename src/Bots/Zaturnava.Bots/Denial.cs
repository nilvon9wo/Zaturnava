using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Hiring a captured mercenary the bot does not need, so that it cannot escape back to the enemy's service (the user,
/// 2026-11-28: "If they captured a mercenary, even if they don't need it, if they are sufficiently ahead on points,
/// they might want to hire a mercenary even if they don't need it, just so it doesn't escape and return to services
/// of their enemy. Of course, to be weighed against this: What is the current margin of points? And how does hiring a
/// mercenary (which consumes a move) effect their tempo."). The position's own judgement sees only the points a hire
/// costs, never the escape it forestalls, so it would not hire for that alone. Proposed: the enemy mercenary the bot
/// holds that would be the biggest threat back on the board, by how many squares it reaches on an open board, not what
/// it scores (the user, 2026-11-29: "A Pawn(S) isn't really much of a threat, but a Dragon Horse is a big one"), and
/// only one reaching <see cref="LeastThreat"/> squares or more; when its team's lead stays clear after paying
/// (<see cref="Temper.Lead"/> times the ruleset's clear lead), and the move it takes costs no capture: none is to be
/// had this turn. Weighing what a hire gains (<see cref="Hunting.Mercenaries"/>; the user, 2026-12-25: "consider
/// hiring the powerful mercenary pieces whenever possible both to gain resources and starve enemies of resources ...
/// whether they can afford the hires"), it hires the one that gains most (<see cref="Turncoats.GainOf"/>), if any
/// gains, not only clearly ahead but whenever its team is not clearly behind after paying (Proposed): what the hire
/// spends comes back to it as a piece, where points spent clearly behind are hard to win back.
/// </summary>
internal static class Denial
{
    /// <summary>
    /// How many squares a mercenary must reach on an open board to be worth denying: a King's (Proposed).
    /// </summary>
    internal const int LeastThreat = 8;

    public static HireAction? HireOf(DecisionRequest request, Temper temper, bool weighsGain = false)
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
                .Select(hiring => (
                    hiring.Hire,
                    hiring.Prisoner,
                    hiring.After,
                    Gain: Turncoats.GainOf(request.Rules, state, hiring.Prisoner.Piece, SpentOn(request, hiring.After))
                ))
                .Where(hiring => !state.Teams.AreAllied(hiring.Prisoner.Piece.Owner, request.Seat))
                .Where(hiring => ReachOf(request, hiring.Prisoner.Piece) >= LeastThreat)
                .Where(hiring => weighsGain
                    ? hiring.Gain > 0 && LeadOf(request, hiring.After) >= -clear
                    : LeadOf(request, hiring.After) >= clear
                )
                .OrderByDescending(hiring => weighsGain ? hiring.Gain : ReachOf(request, hiring.Prisoner.Piece))
                .Select(hiring => hiring.Hire)
                .FirstOrDefault();
    }

    /// <summary>The points the bot spent to come to <paramref name="after"/>: what a hire cost it.</summary>
    private static int SpentOn(DecisionRequest request, GameState after) =>
        request.State.Scores.GetValueOrDefault(request.Seat) - after.Scores.GetValueOrDefault(request.Seat);

    private static int ReachOf(DecisionRequest request, Piece piece) =>
        request.Rules.GuideOf(piece.Kind).Diagram.Moves.Count;

    /// <summary>The points of the bot's team, less its enemies', in <paramref name="state"/>.</summary>
    private static int LeadOf(DecisionRequest request, GameState state) =>
        state.Scores.Sum(score => (state.Teams.AreAllied(score.Key, request.Seat) ? 1 : -1) * score.Value);
}
