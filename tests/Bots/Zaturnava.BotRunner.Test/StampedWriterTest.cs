namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

public sealed class StampedWriterTest
{
    [Fact]
    public async Task WriteLine_WhenWritten_PutsTheTimeOfDayBeforeEachLine()
    {
        // Arrange - the user, 2026-12-29: tuning's progress "doesn't include timestamps, so you can't tell at a glimpse
        // when the last time it made output"
        using StringWriter inner = new();
        using StampedWriter stamped = new(inner, new FixedClock(new DateTimeOffset(2026, 12, 29, 22, 51, 7, default)));

        // Act
        stamped.WriteLine("weighed");
        await stamped.WriteLineAsync("   ... 3 of 120 games");
        stamped.Flush();

        // Assert
        Assert.Equal(
            ["22:51:07 weighed", "22:51:07    ... 3 of 120 games", string.Empty],
            inner.ToString().Split(Environment.NewLine)
        );
    }

    [Fact]
    public void Encoding_WhenAsked_IsTheInnerWritersOwn()
    {
        // Arrange
        using StringWriter inner = new();
        using StampedWriter stamped = new(inner, TimeProvider.System);

        // Act
        System.Text.Encoding encoding = stamped.Encoding;

        // Assert
        Assert.Equal(inner.Encoding, encoding);
    }

    /// <summary>A clock stopped at <paramref name="now"/>, in UTC.</summary>
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }
}
