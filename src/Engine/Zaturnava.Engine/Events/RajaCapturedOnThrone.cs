using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary>
/// <see cref="CapturedBy"/> took <see cref="Raja"/> on a throne, scoring <see cref="Points"/> on top of the capture
/// itself: its own, unless <see cref="Throne"/> names whose it was (the user, 2026-12-24: "Is there no bonus for
/// capture on a foreign throne? That seems like a gap we should fill").
/// </summary>
public sealed record RajaCapturedOnThrone(Piece Raja, SeatId CapturedBy, int Points) : GameEvent
{
    /// <summary>The seat whose throne it was, if not the leader's own; none, for its own.</summary>
    public SeatId? Throne { get; init; }
}
