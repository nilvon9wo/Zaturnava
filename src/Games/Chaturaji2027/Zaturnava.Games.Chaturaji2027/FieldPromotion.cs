using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Promotion in the field (asked 2026-11-25): a piece, not a leader, that has stood on a throne, any seat's (the
/// user, 2026-12-03; an enemy's alone before), at the end of <paramref name="Turns"/> of its own army's turns may, if
/// its player chooses, become <paramref name="Into"/>, a leader, for its own army, free; and its player then scores
/// as for a leader entering that throne: the bonus on an enemy's, nothing on its own army's or an ally's.
/// </summary>
public sealed record FieldPromotion(PieceKindId Into, int Turns)
{
    /// <summary>
    /// The leader an Othello piece (<see cref="Chaturaji2027Variant.Converters"/>) becomes instead, if any (the user,
    /// 2026-12-25: "The field promotion for an othello-piece who spends long enough on the throne should be to an
    /// Evangelist instead of a General").
    /// </summary>
    public PieceKindId? ConvertersInto { get; init; }
}
