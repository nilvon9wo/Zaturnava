using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// The action sent is the last one the seat took, sent again, its answer lost on a slow host: refused, as it no longer
/// makes sense, but never held against the sender (the user, 2026-12-12: a retry "should be refused", but not
/// "counted as a strike against an external bot").
/// </summary>
public sealed class ActionAlreadyTakenException(GameId id, SeatId seat)
    : GameRequestException(
        $"Seat {seat.Value} of game '{id.Value}' already did that: it was taken, though its answer was lost. Read the "
            + "game again."
    )
{
    public override GameRequestFailure Failure => GameRequestFailure.Conflict;
}
