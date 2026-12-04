namespace Net.NowhereAtAll.Zaturnava.Web;

/// <summary>
/// How bots whose rating at a game is unknown or unconfirmed are offered (the user, 2026-12-04: "it should be optional
/// whether they are included as medium (default), included according to speculative ratings, or not included at
/// all"). A bot not rated there at all is medium unless left out, there being no rating to go by.
/// </summary>
internal enum UnconfirmedBots
{
    /// <summary>As medium, whatever their unconfirmed ratings: the default.</summary>
    AsMedium,

    /// <summary>At the grade their unconfirmed ratings bear out, as if confirmed.</summary>
    ByRating,

    /// <summary>Not at all: only bots whose ratings are confirmed are offered.</summary>
    LeftOut,
}
