using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Mercenaries as the bots that weigh them see them, with <see cref="Hunting.Mercenaries"/> (the user, 2026-12-25:
/// "Intelligent bots should take extra care when using powerful mercenary pieces as those pieces, if caught might be
/// hired before they can escape, in which case they probably won't get them back (or it will be more expensive)...
/// conversely, intelligent bots should be consider hiring the powerful mercenary pieces whenever possible both to gain
/// resources and starve enemies of resources. Of course, bots need to consider the risks and rewards and whether they
/// can afford the hires."). One measure serves both: what a hire gains its hirer (<see cref="GainOf"/>).
/// </summary>
internal static class Turncoats
{
    /// <summary>
    /// What hiring <paramref name="piece"/>, a prisoner, for <paramref name="cost"/> points gains whoever hires it, in
    /// points: the piece, to fight for them; and the piece kept from its own side, which would otherwise have it back
    /// as likely as it is to escape (on doubles naming its kind, <see cref="IRulesApplying.DoublesChance"/>) over
    /// <see cref="Careful.EscapeRounds"/> rounds, as long as a prisoner is commonly held; less the cost. *Proposed*: a
    /// Dragon Horse of 17, freed by doubles of one face (one roll in 36), first hired for 19, gains 3; hired again, for
    /// 21, 1; a third time, for 23, nothing. In a game without dice, where nothing escapes, no hire at 110% gains.
    /// </summary>
    internal static double GainOf(IRulesApplying rules, GameState state, Piece piece, int cost)
    {
        double back = state.AreDiceOff
            ? 0
            : 1 - Math.Pow(1 - rules.DoublesChance(piece.Kind), Careful.EscapeRounds);
        return (rules.WorthOf(piece.Kind) * (1 + back)) - cost;
    }

    /// <summary>
    /// What the team's mercenary <paramref name="piece"/> may cost it beyond its worth, if taken: what hiring it would
    /// gain the enemy (<see cref="GainOf"/>), if an army among its takers (<paramref name="threats"/>) would have the
    /// points to, the taking scored; nothing, if none would, or it is no mercenary.
    /// </summary>
    internal static int RiskOf(DecisionRequest request, GameState after, Piece piece, IEnumerable<Attack> threats)
    {
        if (request.Rules.HireCostOf(after, piece) is not { } cost)
        {
            return 0;
        }

        int scored = request.Rules.WorthOf(piece.Kind);
        return threats.Any(attack => after.Scores.GetValueOrDefault(attack.Attacker.Owner) + scored >= cost)
            ? (int)Math.Round(Math.Max(0, GainOf(request.Rules, after, piece, cost)), MidpointRounding.AwayFromZero)
            : 0;
    }
}
