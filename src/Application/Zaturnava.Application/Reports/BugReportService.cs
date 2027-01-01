using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Ports;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Reports;

/// <summary>
/// Bug reports (playtest 2026-11-19, T4): a player signed in says something may be going wrong at a game, and the
/// game as it stands is kept beside what they say, for whoever looks into it.
/// </summary>
public sealed class BugReportService(GameService games, IBugReportPersisting store, DecisionClock clock)
{
    /// <summary>The most a report may say, in characters (as <c>ReportBugRequest.MaximumLength</c> says).</summary>
    public const int MaximumLength = 2000;

    private readonly GameService _games = games;
    private readonly IBugReportPersisting _store = store;
    private readonly DecisionClock _clock = clock;

    /// <summary>
    /// The game a report from the lobby is kept under, of no game at all (the user's report of 2026-11-29, #441:
    /// "there is no report functionality in the lobby"): no game is ever given that id, as each is a GUID's 32 digits.
    /// </summary>
    public static readonly GameId Lobby = new("lobby");

    /// <summary>
    /// The report, kept: what the player says, trimmed of spaces, and the game as it stands; or, sent from the lobby
    /// (<see cref="Lobby"/>), what they say alone, of no ruleset, at no version, after no action.
    /// </summary>
    /// <exception cref="GameNotFoundException">There is no such game.</exception>
    /// <exception cref="InvalidBugReportException">The report says too much.</exception>
    public async Task<BugReport> Report(
        [Required] GameId id,
        PlayerId reporter,
        [Required] string description,
        [Required] BugReportSeen seen,
        CancellationToken cancellationToken
    )
    {
        string said = description.Trim();
        if (said.Length > MaximumLength)
        {
            throw new InvalidBugReportException();
        }

        BugReport report = id == Lobby
            ? new BugReport(Guid.NewGuid().ToString("N"), reporter, id, string.Empty, 0, 0, said, this._clock.Now)
            : await this.OfGame(id, reporter, said, seen, cancellationToken);
        await this._store.Add(report, cancellationToken);
        return report;
    }

    /// <summary>The report of a game, with the game as it stands.</summary>
    private async Task<BugReport> OfGame(
        GameId id,
        PlayerId reporter,
        string said,
        BugReportSeen seen,
        CancellationToken cancellationToken
    )
    {
        GameSnapshot snapshot = await this._games.Get(id, cancellationToken);
        GameRecord record = snapshot.Record;
        int seat = record.Controllers.FindIndex(controller =>
            controller is HumanSeat human && reporter.Equals(human.Claimant)
        );
        return new BugReport(
            Guid.NewGuid().ToString("N"),
            reporter,
            id,
            record.RulesetId,
            record.Version,
            record.Actions.Count,
            said,
            this._clock.Now
        )
        {
            Deciding = snapshot.State.DecidingSeat,
            IsOver = snapshot.State.Outcome is not null,
            Seat = seat < 0 ? null : new SeatId(seat),
            Seen = seen,
        };
    }

    /// <summary>The reporter of what the server finds wrong itself, of no player.</summary>
    public static readonly PlayerId Server = new("zaturnava");

    /// <summary>
    /// The fewest bots of each grade a game must have (the user, 2026-12-04: a bug report "if it ever happens that we
    /// have less than 3 hard bots, 3 medium bots, and/or 3 easy bots"): as many as a four-seat game's other seats.
    /// </summary>
    public const int FewestBots = 3;

    /// <summary>
    /// What is wrong with the bots each ruleset offers, never one paid for each use:
    /// <list type="bullet">
    /// <item>Each grade offered with fewer than <see cref="FewestBots"/> bots, as "chaturaji-2027: 2 Hard".</item>
    /// <item>Each bot built hard or easy whose rating does not bear it out (<see cref="BotGrading.Unproven"/>), as
    /// "chaturaji-2027: pythia built Hard, rated Medium".</item>
    /// </list>
    /// The bots are graded as the lobby offers them by default: those rated at the ruleset, as rated; the rest, medium.
    /// </summary>
    public static ImmutableList<string> Shortages(
        [Required] IEnumerable<string> rulesetIds,
        [Required] IEnumerable<BotProfile> bots
    )
    {
        ImmutableList<BotProfile> unpaid = [.. bots.Where(bot => !bot.IsPaid)];
        return [.. rulesetIds.SelectMany(ShortagesAt)];

        IEnumerable<string> ShortagesAt(string ruleset)
        {
            ImmutableList<BotProfile> playing = [.. unpaid.Where(bot => bot.Plays(ruleset))];
            ImmutableList<BotProfile> rated = [.. playing.Where(bot => bot.Ratings.ContainsKey(ruleset))];
            return new[] { BotGrade.Easy, BotGrade.Medium, BotGrade.Hard }
                .Select(grade => (Grade: grade, Count: playing.Count(bot => bot.GradeAt(ruleset) == grade)))
                .Where(each => each.Count < FewestBots)
                .Select(each => $"{ruleset}: {each.Count} {each.Grade}")
                .Concat(
                    rated
                        .Where(bot => BotGrading.Unproven(bot.Grade, bot.GradeAt(ruleset)))
                        .Select(bot => $"{ruleset}: {bot.Id} built {bot.Grade}, rated {bot.GradeAt(ruleset)}")
                );
        }
    }

    /// <summary>
    /// A report from the lobby, by <see cref="Server"/>, of the <see cref="Shortages"/> of bots, if there are any, and
    /// it has not reported them so already; none, else.
    /// </summary>
    public async Task<BugReport?> ReportShortages(
        [Required] IEnumerable<string> rulesetIds,
        [Required] IEnumerable<BotProfile> bots,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<string> shortages = Shortages(rulesetIds, bots);
        string said = $"Bots not offered as they should be (fewer than {FewestBots} of a grade, so a game cannot "
            + "seat that many of it; or built for a grade they are not rated at): "
            + string.Join("; ", shortages);
        bool isKnown = (await this.All(cancellationToken))
            .Any(report => report.Reporter == Server && report.Description == said);
        if (shortages.IsEmpty || isKnown)
        {
            return null;
        }

        BugReport report = new(Guid.NewGuid().ToString("N"), Server, Lobby, string.Empty, 0, 0, said, this._clock.Now);
        await this._store.Add(report, cancellationToken);
        return report;
    }

    /// <summary>
    /// How long a game with bots late to move goes on before they are reported, should it not end first: an hour
    /// (the user, 2027-01-01: "In case the game doesn't end, the bug report might be made earlier (perhaps after the
    /// game has gone on for a 30 minutes or an hour").
    /// </summary>
    public static readonly TimeSpan LateReportedAfter = TimeSpan.FromHours(1);

    /// <summary>
    /// A report, by <see cref="Server"/>, of each game whose bots were late to move (<see cref="Lateness"/>), once it
    /// is over, or has gone on <see cref="LateReportedAfter"/> since its first decision kept; its decisions then no
    /// longer kept, so that a game going on is reported again an hour later, if late again. The reports made.
    /// </summary>
    public async Task<ImmutableList<BugReport>> ReportLateness(
        [Required] Lateness lateness,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<BugReport>.Builder made = ImmutableList.CreateBuilder<BugReport>();
        foreach ((GameId game, DateTimeOffset since) in lateness.Late())
        {
            GameSnapshot snapshot;
            try
            {
                snapshot = await this._games.Get(game, cancellationToken);
            }
            catch (GameNotFoundException) // a game no longer kept: nothing to report it under, and the rest go on
            {
                _ = lateness.Take(game, isOver: true);
                continue;
            }

            bool isOver = snapshot.State.Outcome is not null;
            if (!isOver && this._clock.Now - since < LateReportedAfter)
            {
                continue;
            }

            GameRecord record = snapshot.Record;
            BugReport report = new(
                Guid.NewGuid().ToString("N"),
                Server,
                game,
                record.RulesetId,
                record.Version,
                record.Actions.Count,
                lateness.Take(game, isOver),
                this._clock.Now
            )
            {
                Deciding = snapshot.State.DecidingSeat,
                IsOver = isOver,
            };
            await this._store.Add(report, cancellationToken);
            made.Add(report);
        }

        return made.ToImmutable();
    }

    /// <summary>The report kept under the id, if any.</summary>
    public async Task<BugReport?> Find([Required] string id, CancellationToken cancellationToken) =>
        (await this.All(cancellationToken)).FirstOrDefault(report => report.Id == id);

    /// <summary>Every report kept, the earliest first.</summary>
    public Task<ImmutableList<BugReport>> All(CancellationToken cancellationToken) =>
        this._store.All(cancellationToken);
}
