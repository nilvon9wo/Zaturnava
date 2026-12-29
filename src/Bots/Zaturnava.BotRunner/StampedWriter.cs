using System.Globalization;
using System.Text;

namespace Net.NowhereAtAll.Zaturnava.BotRunner;

/// <summary>
/// Writes each line to <paramref name="inner"/> after the time of day it is written, "22:51:07 ", so that a glance at
/// tuning's progress tells when it last said anything (the user, 2026-12-29: "the Sage's weights tuning doesn't include
/// timestamps, so you can't tell at a glimpse when the last time it made output").
/// </summary>
internal sealed class StampedWriter(TextWriter inner, TimeProvider clock) : TextWriter
{
    public override Encoding Encoding => inner.Encoding;

    public override void WriteLine(string? value) => inner.WriteLine(this.Stamped(value));

    public override Task WriteLineAsync(string? value) => inner.WriteLineAsync(this.Stamped(value));

    public override void Flush() => inner.Flush();

    private string Stamped(string? value) =>
        $"{clock.GetLocalNow().ToString("HH:mm:ss", CultureInfo.InvariantCulture)} {value}";
}
