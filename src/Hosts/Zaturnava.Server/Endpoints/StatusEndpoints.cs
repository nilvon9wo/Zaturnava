using System.Diagnostics;

namespace Net.NowhereAtAll.Zaturnava.Server.Endpoints;

/// <summary>
/// How the server's own process is doing, for the scheduled check that it stays within its host's limits
/// (<c>.github/workflows/server-monitor.yml</c>): the host offers no API to read them (the user, 2026-12-31: "is there
/// any practical way we can set up a GitHub action to monitor this information and create a high priority GitHub
/// Issue if our CPU, memory, etc. gets too high?"). Nothing about players: only the process's own figures.
/// </summary>
internal static class StatusEndpoints
{
    public const string Route = "api/status";

    public static IEndpointRouteBuilder MapStatus(this IEndpointRouteBuilder routes)
    {
        _ = routes.MapGet(Route, Read);
        return routes;
    }

    private static ServerStatus Read(TimeProvider clock)
    {
        using Process process = Process.GetCurrentProcess();
        return new ServerStatus(
            clock.GetUtcNow(),
            new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero),
            process.TotalProcessorTime.TotalSeconds,
            Environment.ProcessorCount,
            process.WorkingSet64,
            process.PeakWorkingSet64,
            process.PrivateMemorySize64,
            GC.GetGCMemoryInfo().HeapSizeBytes
        );
    }
}

/// <summary>
/// The server process's figures when asked (<see cref="At"/>): when it started (a later start than last seen is a
/// restart), the CPU time it has used in all, across <see cref="Processors"/> processors, and its memory now and at
/// its peak, in bytes.
/// </summary>
internal sealed record ServerStatus(
    DateTimeOffset At,
    DateTimeOffset Started,
    double CpuSeconds,
    int Processors,
    long WorkingSet,
    long PeakWorkingSet,
    long PrivateBytes,
    long HeapBytes
);
