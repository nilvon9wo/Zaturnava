namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Naturalization (the user, 2026-12-03): any piece, leaders too, that has ended <paramref name="Turns"/> of its own
/// army's turns in a row in an ally's kingdom may "petition for naturalization"; if its player asks and the ally
/// agrees, it becomes the ally's piece, where it stands. A turn ended anywhere else starts the count again, so the
/// piece may leave the kingdom only on a turn whose later move brings it back.
/// </summary>
public sealed record Naturalization(int Turns);
