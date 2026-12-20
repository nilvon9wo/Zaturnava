using System.Runtime.CompilerServices;
using Net.NowhereAtAll.Zaturnava.Bots;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>
/// Before any test runs, every bot's search is made to end by its budget alone, never by the clock
/// (<see cref="Deadline.Never"/>), so that a bot decides alike on any machine, however busy.
/// </summary>
internal static class Untimed
{
    [ModuleInitializer]
    internal static void Initialize() => Deadline.Limit = Deadline.Never;
}
