namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// The trait of a test too slow for CI, a whole bot's decision on a replayed reported game, of five seconds or more:
/// the nightly job runs these, filing an issue when one fails (the user, 2027-01-01: "consider including them as
/// scheduled jobs which create high priority tickets instead of as part of the CI job"). Most tests should be unit
/// tests of the part at fault; such a test only guards a critical failure, whole.
/// </summary>
internal static class Slow
{
    public const string Name = "Category";

    public const string Value = "Slow";
}
