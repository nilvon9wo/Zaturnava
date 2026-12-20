using Net.NowhereAtAll.Zaturnava.Bots.Test;

[assembly: AssemblyFixture(typeof(Untimed))]

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Before any test runs, every bot's search is made to end by its budget alone, never by the clock
/// (<see cref="Deadline.Never"/>), so that a bot decides alike on any machine, however busy; a test of the clock gives
/// its own limit. An assembly fixture, as BotRunner.Test's is, made only when the tests run.
/// </summary>
public sealed class Untimed
{
    public Untimed() => Deadline.Limit = Deadline.Never;
}
