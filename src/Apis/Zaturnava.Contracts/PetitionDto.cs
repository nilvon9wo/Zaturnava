namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A petition for naturalization waiting on the deciding seat's answer: seat <see cref="From"/>'s piece, named
/// <see cref="Piece"/>, on <see cref="Cell"/>, long in the deciding seat's kingdom, asks to become its.
/// </summary>
public sealed record PetitionDto(int From, int Cell, string Piece);
