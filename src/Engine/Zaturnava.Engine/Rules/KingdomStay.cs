using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Rules;

/// <summary>How many of its own army's turns a piece has ended in <see cref="Host"/>'s kingdom, in a row.</summary>
public sealed record KingdomStay(SeatId Host, int Turns);
