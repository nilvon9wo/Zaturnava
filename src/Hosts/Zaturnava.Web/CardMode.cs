namespace Net.NowhereAtAll.Zaturnava.Web;

/// <summary>
/// What clicking a piece at a table shows, the cards switch stepping through each in turn (the user, 2026-12-10: a
/// third step of the cards switch, rather than a switch of its own, "training wheels"): nothing; its card; or its card
/// with hints on the board as well, where it can go, where it cannot and what blocks it.
/// </summary>
internal enum CardMode
{
    /// <summary>No card, no hints.</summary>
    Off,

    /// <summary>The piece's card.</summary>
    On,

    /// <summary>The piece's card, and on the board where it can go, where it cannot, and what blocks it.</summary>
    Hints,
}
