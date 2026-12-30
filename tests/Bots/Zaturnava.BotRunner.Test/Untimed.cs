using Net.NowhereAtAll.Zaturnava.BotRunner.Test;
using Net.NowhereAtAll.Zaturnava.Bots;

[assembly: AssemblyFixture(typeof(Untimed))]

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>
/// Before any test runs, every bot's search is made to end by its budget alone, so that a bot decides alike on any
/// machine, however busy: one that reaches the tests' limit first (<see cref="Deadline.Ceiling"/>) fails, never runs on
/// (<see cref="Deadline.IsStrict"/>). An assembly fixture, made
/// only when the tests run: not when an arena loads this assembly for its challengers (Challengers.cs), whose bots
/// keep the clock, as the server's do (2026-12-20: as a module initializer, it ran on that load, and arena 90 failed).
/// </summary>
public sealed class Untimed
{
    public Untimed()
    {
        Deadline.Limit = Deadline.Ceiling;
        Deadline.IsStrict = true;
    }
}
