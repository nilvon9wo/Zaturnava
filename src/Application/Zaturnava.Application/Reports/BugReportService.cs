using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Ports;
using Net.NowhereAtAll.Zaturnava.Application.Running;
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

    /// <summary>The report kept under the id, if any.</summary>
    public async Task<BugReport?> Find([Required] string id, CancellationToken cancellationToken) =>
        (await this.All(cancellationToken)).FirstOrDefault(report => report.Id == id);

    /// <summary>Every report kept, the earliest first.</summary>
    public Task<ImmutableList<BugReport>> All(CancellationToken cancellationToken) =>
        this._store.All(cancellationToken);
}
