namespace Net.NowhereAtAll.Zaturnava.Web;

/// <summary>
/// A bot's description, as its profile lays it out, each part its own field (the user's report of 2026-12-03: "bot
/// profiles are hard to read with this long dense text ... the As an ally and As an Enemy could each be their own
/// separate field"): what it does; how it plays <see cref="Ally"/> and <see cref="Enemy"/>, from the sentences the
/// description opens with "As an ally:" and "As an enemy:"; and what else it says after (<see cref="Also"/>), but
/// "A plain algorithm: no AI.", which the profile's "Plays by" already says. A description without both is all
/// <see cref="Character"/>.
/// </summary>
internal sealed record BotSketch(string Character, string Ally, string Enemy, string Also)
{
    private const string AllyMark = " As an ally: ";
    private const string EnemyMark = " As an enemy: ";
    private const string Plain = "A plain algorithm: no AI.";

    public static BotSketch Of(string description)
    {
        int ally = description.IndexOf(AllyMark, StringComparison.Ordinal);
        int enemy = description.IndexOf(EnemyMark, StringComparison.Ordinal);
        if (ally < 0 || enemy < ally + AllyMark.Length - 1)
        {
            return new(description, string.Empty, string.Empty, string.Empty);
        }

        string after = description[(enemy + EnemyMark.Length)..];
        int end = after.IndexOf(". ", StringComparison.Ordinal);
        (string against, string also) = end < 0 ? (after, string.Empty) : (after[..(end + 1)], after[(end + 2)..]);
        // the two marks may share the space between them, when nothing is said as an ally
        return new(
            description[..ally],
            Capitalised(description[Math.Min(enemy, ally + AllyMark.Length)..enemy]),
            Capitalised(against),
            also.Replace(Plain, string.Empty, StringComparison.Ordinal).Trim()
        );
    }

    private static string Capitalised(string text) =>
        text.Length == 0 ? text : string.Concat(char.ToUpperInvariant(text[0]).ToString(), text[1..]);
}
