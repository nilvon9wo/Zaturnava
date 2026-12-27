using System.Collections.Concurrent;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// What a bot's search planned to do at each of its own later decisions it looked at, by position, so that it plays
/// that rather than think again, and in time, once there: its second move as its first was chosen for (the user,
/// 2026-12-27: bots still shuffled a piece back and forth in one turn and paused between their two moves, and one
/// out of time on its second might not see what it had planned; "If it is the same player's turn ... the position
/// should always match the expectation because nobody else will have had a chance to move!"); and any contingency
/// past other seats' turns, should the game come to it. A position not planned for, as after a Face-Off or a
/// capture en passant played out of turn, is decided afresh. Plans of turns gone by are let go.
/// </summary>
internal sealed class TurnPlans
{
    private readonly ConcurrentDictionary<(int Turn, string Position), (GameAction Action, int Depth)> _planned =
        new();

    /// <summary>
    /// Plans that <paramref name="action"/> be played, should the game come to <paramref name="state"/>, as a search
    /// <paramref name="depth"/> decisions deep found it: a plan looked at deeper is kept over a shallower one. None,
    /// if no action was worth more than standing as it is.
    /// </summary>
    public void Plan(GameState state, GameAction? action, int depth)
    {
        if (action is null)
        {
            return;
        }

        _ = this._planned.AddOrUpdate(
            KeyOf(state),
            (action, depth),
            (_, kept) => depth >= kept.Depth ? (action, depth) : kept
        );
    }

    /// <summary>
    /// What was planned for where <paramref name="request"/> stands, if anything was and it may still be played;
    /// plans of earlier turns let go.
    /// </summary>
    public GameAction? PlannedFor(DecisionRequest request)
    {
        int turn = request.State.TurnNumber;
        this._planned.Keys
            .Where(key => key.Turn < turn)
            .ToList()
            .ForEach(gone => this._planned.TryRemove(gone, out _));

        _ = this._planned.TryGetValue(KeyOf(request.State), out (GameAction Action, int Depth) planned);
        return request.LegalActions.FirstOrDefault(action => action.Equals(planned.Action));
    }

    /// <summary>
    /// The position as a plan knows it: the turn, who decides and for whom, the dice, the pieces where they stand
    /// and the prisoners.
    /// </summary>
    private static (int Turn, string Position) KeyOf(GameState state) =>
    (
        state.TurnNumber,
        $"{state.DecidingSeat}|{state.ActingFor}|{string.Join(',', state.Dice)}|"
            + string.Join(
                ',',
                state.Position.Occupants.OrderBy(occupant => occupant.Key.Value)
                    .Select(occupant => $"{occupant.Key.Value}:{occupant.Value}")
            )
            + $"|{string.Join(',', state.Prisoners)}"
    );
}
