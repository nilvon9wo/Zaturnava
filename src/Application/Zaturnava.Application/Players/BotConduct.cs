using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>
/// How an outside bot has behaved (the user's spec of 2026-12-10, point 9; wanted from the start, the user, 2026-12-12:
/// bots will misbehave "accidentally or even maliciously almost as soon as it goes live"). Each time it disrupts play
/// it takes a strike (<see cref="Struck"/>): an invitation it left unanswered, its seat given to another for its going
/// silent, illegal moves, asking for invitations too eagerly. At <see cref="StrikesToBench"/> it is benched: left out
/// of random selection, still to be picked by name; after <see cref="ReliableToReturn"/> games finished reliably,
/// every one of them picked by name, as a benched bot is only picked so (<see cref="Finished"/>), it is let back in.
/// Benched <see cref="BenchingsToBar"/> times, or twice with every strike taken in games it was invited to at random,
/// as a bot that misbehaves only when no one chose it might, it is barred from random selection for good. What
/// happened is kept, newest first, the last <see cref="MostKept"/>, so that its owner is told (Proposed, all numbers).
/// </summary>
public sealed record BotConduct
{
    /// <summary>The strikes that bench a bot.</summary>
    public const int StrikesToBench = 3;

    /// <summary>The games a benched bot must finish reliably to be let back into random selection.</summary>
    public const int ReliableToReturn = 3;

    /// <summary>The benchings that bar a bot from random selection for good.</summary>
    public const int BenchingsToBar = 3;

    /// <summary>The benchings that bar a bot whose every strike came at random (<see cref="ByName"/> none).</summary>
    public const int BenchingsToBarAtRandom = 2;

    /// <summary>How many of the bot's latest strikes and penalties are kept.</summary>
    public const int MostKept = 20;

    /// <summary>A bot that has done nothing wrong.</summary>
    public static readonly BotConduct Clean = new();

    /// <summary>Its strikes since it was last benched or let back in.</summary>
    public int Strikes { get; init; }

    /// <summary>Its strikes in games it was invited to at random, ever.</summary>
    public int ByChance { get; init; }

    /// <summary>Its strikes in games it was picked for by name, ever.</summary>
    public int ByName { get; init; }

    /// <summary>How many times it has been benched.</summary>
    public int Benchings { get; init; }

    /// <summary>Whether it is left out of random selection until it has finished enough games reliably.</summary>
    public bool IsBenched { get; init; }

    /// <summary>The games it has finished reliably since it was benched.</summary>
    public int Reliable { get; init; }

    /// <summary>Whether it is left out of random selection for good.</summary>
    public bool IsBarred { get; init; }

    /// <summary>Its latest strikes and penalties, newest first.</summary>
    public ImmutableList<ConductEvent> Events { get; init; } = [];

    /// <summary>Whether it may be invited at random: neither benched nor barred.</summary>
    public bool IsPickedAtRandom => !this.IsBenched && !this.IsBarred;

    /// <summary>
    /// The bot struck for <paramref name="misconduct"/> at <paramref name="at"/>, in a game it was invited to at random
    /// (<paramref name="isByChance"/> true), picked for by name (false), or either (null); benched or barred, if it is
    /// now due to be.
    /// </summary>
    public BotConduct Struck(Misconduct misconduct, bool? isByChance, DateTimeOffset at, string? game)
    {
        BotConduct struck = this with
        {
            Strikes = this.Strikes + 1,
            ByChance = this.ByChance + (isByChance == true ? 1 : 0),
            ByName = this.ByName + (isByChance == false ? 1 : 0),
            Reliable = 0,
        };
        struck = struck.With(new ConductEvent(at, misconduct.ToString(), game));
        if (struck.IsBenched || struck.Strikes < StrikesToBench)
        {
            return struck;
        }

        BotConduct benched = struck with { IsBenched = true, Benchings = struck.Benchings + 1, Strikes = 0 };
        benched = benched.With(new ConductEvent(at, ConductEvent.Benched, game));
        return !benched.IsBarred
            && (benched.Benchings >= BenchingsToBar
                || (benched.Benchings >= BenchingsToBarAtRandom && benched.ByName == 0))
                ? benched.With(new ConductEvent(at, ConductEvent.Barred, game)) with { IsBarred = true }
                : benched;
    }

    /// <summary>
    /// The bot having finished <paramref name="game"/> reliably at <paramref name="at"/>, holding its seat to the end:
    /// let back into random selection, if benched and it has now finished enough so; else as it was.
    /// </summary>
    public BotConduct Finished(DateTimeOffset at, string game)
    {
        if (!this.IsBenched)
        {
            return this;
        }

        BotConduct finished = this with { Reliable = this.Reliable + 1 };
        return finished.Reliable < ReliableToReturn
            ? finished
            : (finished with { IsBenched = false, Reliable = 0, Strikes = 0 }).With(
                new ConductEvent(at, ConductEvent.Returned, game)
            );
    }

    private BotConduct With(ConductEvent happened) =>
        this with { Events = [.. this.Events.Insert(0, happened).Take(MostKept)] };
}
