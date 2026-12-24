using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Events;

/// <summary>
/// <see cref="ConvertedTo"/> converted <see cref="Leader"/>, as it was, on <see cref="Throne"/>'s throne, scoring
/// <see cref="Points"/>: the one case where a conversion scores (the user, 2026-12-24, #759: "a bonus for converting a
/// leader on a throne, with extra if on its own throne").
/// </summary>
public sealed record LeaderConvertedOnThrone(Piece Leader, SeatId ConvertedTo, SeatId Throne, int Points) : GameEvent;
