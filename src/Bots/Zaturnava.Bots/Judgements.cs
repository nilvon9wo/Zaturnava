using System.Collections.Concurrent;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// What a bot has judged positions worth, remembered from one decision to the next, and from turn to turn (the user,
/// 2026-12-02: "Can the Tactician reuse what it worked out earlier in previous turns, assuming the board has not
/// deviated from expectations?"): a position met again, in a deeper look, a later decision of the same turn, a turn
/// played as it expected, or one it plays for an army it commands, is judged at once. A judgement holds for the
/// ruleset, the seat it was made for and the state (<see cref="Structural"/>), as the bot's valuing depends on
/// nothing else. Once <paramref name="most"/> are remembered, all are forgotten, to keep within the server's memory.
/// </summary>
internal sealed class Judgements(int most)
{
    /// <summary>
    /// How many judgements a bot remembers: a decision's worth at Tactician's budget (2026-12-30: 20,000, five
    /// decisions' worth, of positions on boards of up to 144 squares, kept by the server's one Tactician for every
    /// game, where a free site has 256 MB).
    /// </summary>
    public const int Most = 4000;

    private readonly int _most = most;
    private readonly ConcurrentDictionary<Judged, double> _remembered = new(new JudgedComparer());

    public Judgements()
        : this(Most)
    {
    }

    /// <summary>How many are remembered now.</summary>
    public int Count => this._remembered.Count;

    /// <summary>What <paramref name="judge"/> makes of the state for the seat deciding, judged once.</summary>
    public double Of(DecisionRequest deciding, GameState state, Func<double> judge)
    {
        if (this._remembered.Count >= this._most)
        {
            this._remembered.Clear();
        }

        return this._remembered.GetOrAdd(new Judged(deciding.Rules.Id, deciding.Seat, state), _ => judge());
    }

    private sealed record Judged(string RulesId, SeatId Seat, GameState State);

    private sealed class JudgedComparer : IEqualityComparer<Judged>
    {
        public bool Equals(Judged? x, Judged? y) => Structural.Instance.Equals(x, y);

        /// <summary>
        /// The seat, the seat to play and the pieces where they stand: quick to work out, as a hash must be to cost
        /// less than the judging it saves; states alike in these alone are told apart by <see cref="Equals"/>.
        /// </summary>
        public int GetHashCode(Judged obj) =>
            obj.State.Position.Occupants.Aggregate(
                HashCode.Combine(obj.RulesId, obj.Seat, obj.State.DecidingSeat),
                (hash, occupant) => hash + HashCode.Combine(occupant.Key, occupant.Value)
            );
    }
}
