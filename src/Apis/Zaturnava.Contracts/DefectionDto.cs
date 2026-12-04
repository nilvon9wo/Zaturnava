namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A piece that would defect, waiting on the deciding seat's answer: seat <see cref="From"/>'s piece, named
/// <see cref="Piece"/>, on <see cref="Cell"/>, long in the deciding seat's kingdom without taking anything.
/// </summary>
public sealed record DefectionDto(int From, int Cell, string Piece);
