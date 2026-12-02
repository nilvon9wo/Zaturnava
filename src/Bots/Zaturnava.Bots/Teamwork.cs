using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Keeping out of an ally's way: what the bot's allies could win next on the board - the most any of
/// them could win by starting an exchange on a cell where an enemy piece stands, as <see cref="Careful"/>
/// counts one - so that a bot would rather not step into the line of an ally's attack, and would rather
/// step out of it.
/// </summary>
internal static class Teamwork
{
    /// <summary>
    /// Play on the board as <see cref="Greedy"/> does, but among the actions it would choose between,
    /// only those that leave the bot's allies the most to win.
    /// </summary>
    public static GameAction Choose(DecisionRequest request, Random random)
    {
        ImmutableList<(GameAction Action, int Threat)> threats =
            [.. Greedy.Choices(request).Select(action => (action, ThreatOf(request, After(request, action))))];
        int most = threats.Max(threat => threat.Threat);
        ImmutableList<GameAction> choices =
            [.. threats.Where(threat => threat.Threat == most).Select(threat => threat.Action)];
        return choices[random.Next(choices.Count)];
    }

    /// <summary>
    /// The most any of the bot's allies' armies, not the bot's own, could win next in the state; but an enemy army
    /// that moves before an attacker saves the piece it would lose most, as <see cref="Careful"/> has the team do
    /// (the user's report of 2026-11-29, #452: Argus, commanding Black's Rook, sent it beside Red's Raja, Red to move
    /// before Black, counting the Raja as good as Black's; Red's Raja took the Rook).
    /// </summary>
    public static int ThreatOf(DecisionRequest request, GameState state)
    {
        ImmutableDictionary<SeatId, int> turns = Careful.ArmyTurnsOf(request, state);
        ILookup<CellId, Attack> allies =
            AttacksBy(request, state, seat => seat != request.Seat && state.Teams.AreAllied(seat, request.Seat));
        ILookup<CellId, Attack> enemies =
            AttacksBy(request, state, seat => !state.Teams.AreAllied(seat, request.Seat));
        return state.Position.Occupants
            .Where(occupant => !state.Teams.AreAllied(occupant.Value.Owner, request.Seat))
            .GroupBy(occupant => occupant.Value.Owner)
            .SelectMany(pieces => GainsOn(request, turns, pieces, allies, enemies))
            .Append(0)
            .Max();
    }

    /// <summary>
    /// What the allies could win from each piece of one enemy army (<paramref name="pieces"/>): from the piece it would
    /// lose most, only what armies moving before it could win.
    /// </summary>
    private static IEnumerable<int> GainsOn(
        DecisionRequest request,
        ImmutableDictionary<SeatId, int> turns,
        IGrouping<SeatId, KeyValuePair<CellId, Piece>> pieces,
        ILookup<CellId, Attack> allies,
        ILookup<CellId, Attack> enemies
    )
    {
        int turn = turns.GetValueOrDefault(pieces.Key, int.MaxValue);
        ImmutableList<(int First, int All)> gains =
        [
            .. pieces.Select(occupant =>
            {
                int worth = request.Rules.WorthOf(occupant.Value.Kind);
                ImmutableList<int> defenders = Careful.WorthsOf(request, enemies[occupant.Key]);
                ImmutableList<Attack> attacks = [.. allies[occupant.Key]];
                IEnumerable<Attack> first =
                    attacks.Where(attack => turns.GetValueOrDefault(attack.Attacker.Owner, int.MaxValue) < turn);
                return (
                    Careful.Exchange(worth, Careful.WorthsOf(request, first), defenders),
                    Careful.Exchange(worth, Careful.WorthsOf(request, attacks), defenders)
                );
            }),
        ];
        int worst = gains.Select((gain, index) => (gain.All, Index: index)).MaxBy(gain => gain.All).Index;
        return gains.Select((gain, index) => index == worst ? gain.First : gain.All);
    }

    private static ILookup<CellId, Attack> AttacksBy(
        DecisionRequest request,
        GameState state,
        Func<SeatId, bool> isAttacking
    ) =>
        state.Seats
            .Where(seat => isAttacking(seat.Id))
            .SelectMany(seat => request.Rules.AttacksOf(state, seat.Id))
            .ToLookup(attack => attack.Target);

    private static GameState After(DecisionRequest request, GameAction action) =>
        request.Rules.ApplyLegal(request.State, action).State;
}
