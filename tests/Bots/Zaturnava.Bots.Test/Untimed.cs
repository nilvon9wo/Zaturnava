using System.Runtime.CompilerServices;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Before any test runs, every bot's search is made to end by its budget alone, never by the clock
/// (<see cref="Deadline.Never"/>), so that a bot decides alike on any machine, however busy; a test of the clock gives
/// its own limit.
/// </summary>
internal static class Untimed
{
    [ModuleInitializer]
    internal static void Initialize() => Deadline.Limit = Deadline.Never;
}
