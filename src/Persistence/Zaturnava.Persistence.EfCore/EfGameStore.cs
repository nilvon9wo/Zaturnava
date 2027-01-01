using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Ports;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Persistence.EfCore.Entities;

namespace Net.NowhereAtAll.Zaturnava.Persistence.EfCore;

/// <summary>
/// Games in a relational database. A save adds only the actions that are new, and the game's
/// version is a concurrency token, so two requests racing on one game cannot both win.
/// </summary>
public sealed class EfGameStore(GameDbContext context) : IGamePersisting
{
    private readonly GameDbContext _context = context;

    public async Task<GameRecord?> Find(GameId id, CancellationToken cancellationToken)
    {
        GameEntity? entity = await this.Load(id, cancellationToken);
        if (entity is null)
        {
            return null;
        }

        SavedGameEntity? saved = await this._context.SavedGames.FindAsync([id.Value], cancellationToken);
        return GameRecordMapping.ToRecord(entity) with { Saved = GameRecordMapping.ToSaved(saved) };
    }

    public async Task KeepSaved(GameId id, [Required] SavedGame saved, CancellationToken cancellationToken)
    {
        if (await this._context.Games.AnyAsync(
                game => game.Id == id.Value && game.Version == saved.Version,
                cancellationToken
            ))
        {
            await this.Keep(id, saved, cancellationToken);
            _ = await this._context.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>Sets the game's saved row as <paramref name="saved"/> has it, to be saved with the rest.</summary>
    private async Task Keep(GameId id, SavedGame? saved, CancellationToken cancellationToken)
    {
        SavedGameEntity? row = await this._context.SavedGames.FindAsync([id.Value], cancellationToken);
        switch (row, saved)
        {
            case (null, { } added):
                _ = this._context.SavedGames.Add(GameRecordMapping.ToEntity(id, added));
                break;
            case ({ } kept, { } changed):
                GameRecordMapping.Update(kept, changed);
                break;
            case ({ } stale, null):
                _ = this._context.SavedGames.Remove(stale);
                break;
        }
    }

    public async Task<ImmutableList<GameRecord>> List(CancellationToken cancellationToken)
    {
        List<GameEntity> entities = await this.Games().OrderBy(game => game.Id).ToListAsync(cancellationToken);
        return [.. entities.Select(GameRecordMapping.ToRecord)];
    }

    public async Task<GamePage> Page(
        [Required] GameQuery query,
        [Required] IReadOnlySet<string> rulesets,
        CancellationToken cancellationToken
    )
    {
        IQueryable<GameEntity> matching = this._context.Games
            .AsNoTracking()
            .Where(game => rulesets.Contains(game.RulesetId));
        matching = query.HasOpenSeats is { } open
            ? matching.Where(game => game.Seats.Any(seat => seat.Kind == OpenSeat.KindName) == open)
            : matching;
        matching = query.PeopleOnly is { } people
            ? matching.Where(game => game.Seats.All(seat => seat.Kind != BotSeat.KindName) == people)
            : matching;
        matching = query.IsOver is { } over
            ? matching.Where(game => (game.IsOver ?? false) == over)
            : matching;
        matching = query.Code is { } code ? matching.Where(game => game.Id.StartsWith(code)) : matching;
        matching = query.IsScenario is { } scenario
            ? matching.Where(game =>
                game.Actions.Any(action => action.Sequence == 0 && action.Kind == ScenarioStart.Kind) == scenario
            )
            : matching;
        int total = await matching.CountAsync(cancellationToken);
        List<ListedRow> rows = await matching
            .OrderByDescending(game => game.LastChanged)
            .ThenBy(game => game.Id)
            .Skip(query.Skipped)
            .Take(query.PageSize)
            .Select(game => new ListedRow(
                game,
                game.Seats.ToList(),
                game.Actions.Count,
                game.Actions.Any(action => action.Sequence == 0 && action.Kind == ScenarioStart.Kind),
                game.Actions.Any(action => action.Sequence == 0 && action.Arguments.Contains(DiceOff)),
                game.Actions.FirstOrDefault(action => action.Sequence == 0 && action.Kind == ScenarioStart.DealKind)
            ))
            .ToListAsync(cancellationToken);
        return new GamePage(
            [
                .. rows.Select(row =>
                    GameRecordMapping.ToListing(row.Game, row.Seats, row.Moves) with
                    {
                        IsScenario = row.IsScenario,
                        AreDiceOff = row.AreDiceOff,
                        Deal = row.Deal is { } deal ? GameRecordMapping.ToDescriptor(deal) : null,
                    }
                ),
            ],
            total
        );
    }

    public async Task<ImmutableList<GameRecord>> Unsummarized(CancellationToken cancellationToken)
    {
        List<GameEntity> entities =
            await this.Games().Where(game => game.IsOver == null).ToListAsync(cancellationToken);
        return [.. entities.Select(GameRecordMapping.ToRecord)];
    }

    public async Task MarkSummarized(
        GameId id,
        bool isOver,
        SeatId? deciding,
        CancellationToken cancellationToken
    )
    {
        int? seat = deciding?.Value;
        _ = await this._context.Games
            .Where(game => game.Id == id.Value)
            .ExecuteUpdateAsync(
                set => set.SetProperty(game => game.IsOver, isOver).SetProperty(game => game.Deciding, seat),
                cancellationToken
            );
    }

    public async Task<ImmutableList<GameRecord>> Idle(DateTimeOffset since, CancellationToken cancellationToken)
    {
        DateTime? utc = GameRecordMapping.ToUtc(since);
        List<GameEntity> entities = await this.Games()
            .AsNoTracking()
            .Where(game => game.IsOver != true && game.LastChanged < utc)
            .ToListAsync(cancellationToken);
        return [.. entities.Select(GameRecordMapping.ToRecord)];
    }

    public async Task<ImmutableList<DueGame>> BotsDue(DateTimeOffset since, CancellationToken cancellationToken)
    {
        DateTime? utc = GameRecordMapping.ToUtc(since);
        List<DueGame> due = await this._context.Games
            .AsNoTracking()
            .Where(game => game.IsOver == false
                && game.LastChanged < utc
                && game.Deciding != null
                && game.Seats.All(seat => seat.Kind != OpenSeat.KindName && seat.Kind != InvitedSeat.KindName)
                && game.Seats.Any(seat => seat.Seat == game.Deciding && seat.Kind == BotSeat.KindName)
            )
            .Select(game => new DueGame(new GameId(game.Id), game.RulesetId))
            .ToListAsync(cancellationToken);
        return [.. due];
    }

    public async Task<ImmutableList<GameRecord>> UnkeptDeals(CancellationToken cancellationToken)
    {
        List<GameEntity> entities = await this.Games()
            .AsNoTracking()
            .Where(game => game.Actions.Any(action =>
                action.Sequence == 0 && action.Kind == ScenarioStart.DealKind && !action.Arguments.Contains(Kept)
            ))
            .ToListAsync(cancellationToken);
        return [.. entities.Select(GameRecordMapping.ToRecord)];
    }

    public async Task<ImmutableList<GameRecord>> UnkeptDrafts(CancellationToken cancellationToken)
    {
        List<GameEntity> entities = await this.Games()
            .AsNoTracking()
            .Where(game => game.Actions.Any(action =>
                action.Sequence == 0
                && action.Kind == ScenarioStart.DealKind
                && action.Arguments.Contains(Drafted)
                && !action.Arguments.Contains(KeptDraft)
            ))
            .ToListAsync(cancellationToken);
        return [.. entities.Select(GameRecordMapping.ToRecord)];
    }

    public async Task KeepDeal(GameId id, [Required] ActionDescriptor deal, CancellationToken cancellationToken)
    {
        string arguments = GameRecordMapping.ArgumentsOf(deal);
        _ = await this._context.Set<ActionEntity>()
            .Where(action => action.GameId == id.Value && action.Sequence == 0)
            .ExecuteUpdateAsync(set => set.SetProperty(action => action.Arguments, arguments), cancellationToken);
    }

    public async Task<ImmutableList<GameRecord>> Unrated(int count, CancellationToken cancellationToken)
    {
        List<GameEntity> entities = await this.Games()
            .AsNoTracking()
            .Where(game => game.IsOver == true && !game.IsRated)
            .OrderBy(game => game.LastChanged)
            .ThenBy(game => game.Id)
            .Take(count)
            .ToListAsync(cancellationToken);
        return [.. entities.Select(GameRecordMapping.ToRecord)];
    }

    public async Task MarkRated(GameId id, CancellationToken cancellationToken) =>
        _ = await this._context.Games
            .Where(game => game.Id == id.Value)
            .ExecuteUpdateAsync(set => set.SetProperty(game => game.IsRated, true), cancellationToken);

    public async Task Reclaim(PlayerId from, PlayerId into, CancellationToken cancellationToken)
    {
        string claimedBy = $"%{from.Value}"; // a player's id is hex digits only, nothing LIKE reads as a wildcard
        List<SeatEntity> seats = await this._context.Set<SeatEntity>()
            .Where(seat => seat.Kind == HumanSeat.KindName && EF.Functions.Like(seat.Detail, claimedBy))
            .ToListAsync(cancellationToken);
        foreach (SeatEntity seat in seats)
        {
            GameRecordMapping.Update(
                seat,
                HumanSeat.Reclaimed(SeatController.From(seat.Kind, seat.Detail), from, into)
            );
        }

        _ = await this._context.SaveChangesAsync(cancellationToken);
    }

    public async Task<ImmutableList<GameRecord>> ClaimedBy(PlayerId player, CancellationToken cancellationToken)
    {
        string claimedBy = $"%{player.Value}"; // as Reclaim's; a guest's nickname may end so too, and is left out
        List<GameEntity> entities = await this.Games()
            .AsNoTracking()
            .Where(game =>
                game.IsOver != true
                && game.Seats.Any(seat => seat.Kind == HumanSeat.KindName && EF.Functions.Like(seat.Detail, claimedBy))
            )
            .ToListAsync(cancellationToken);
        return [.. entities.Select(GameRecordMapping.ToRecord).Where(game => game.IsClaimedBy(player))];
    }

    public async Task<ImmutableList<GameRecord>> Invited(
        PlayerId? bot,
        DateTimeOffset? since,
        CancellationToken cancellationToken
    )
    {
        // as InvitedSeat's detail: the bot's id, after its marks, if any; another bot's id may end so too, left out
        string invited = $"%{bot?.Value}";
        DateTime? utc = since is { } before ? GameRecordMapping.ToUtc(before) : null;
        List<GameEntity> entities = await this.Games()
            .AsNoTracking()
            .Where(game =>
                game.IsOver != true
                && (utc == null || game.LastChanged < utc)
                && game.Seats.Any(seat => seat.Kind == InvitedSeat.KindName && EF.Functions.Like(seat.Detail, invited))
            )
            .ToListAsync(cancellationToken);
        return
        [
            .. entities
                .Select(GameRecordMapping.ToRecord)
                .Where(game => game.Controllers.Any(controller =>
                    controller is InvitedSeat seat && (bot is null || seat.Bot == bot)
                )),
        ];
    }

    public async Task Remove([Required] ImmutableList<GameId> ids, CancellationToken cancellationToken)
    {
        ImmutableList<string> keys = [.. ids.Select(id => id.Value)];
        _ = await this._context.SavedGames
            .Where(saved => keys.Contains(saved.GameId))
            .ExecuteDeleteAsync(cancellationToken);
        _ = await this._context.Set<ActionEntity>()
            .Where(action => keys.Contains(action.GameId))
            .ExecuteDeleteAsync(cancellationToken);
        _ = await this._context.Set<SeatEntity>()
            .Where(seat => keys.Contains(seat.GameId))
            .ExecuteDeleteAsync(cancellationToken);
        _ = await this._context.Games.Where(game => keys.Contains(game.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task Add([Required] GameRecord record, CancellationToken cancellationToken)
    {
        _ = this._context.Games.Add(GameRecordMapping.ToEntity(record));
        await this.Keep(record.Id, record.Saved, cancellationToken);
        await this.SaveChanges(record.Id, cancellationToken);
    }

    public async Task Replace([Required] GameRecord record, CancellationToken cancellationToken)
    {
        GameEntity? stored = await this.Load(record.Id, cancellationToken);
        bool isNextVersion = stored?.Version == record.Version - 1;
        GameEntity current = isNextVersion
            ? stored!
            : throw new ConcurrencyConflictException(record.Id);
        current.Version = record.Version;
        current.IsOver = record.IsOver;
        current.Deciding = record.Deciding?.Value;
        current.HasChangedHands = record.HasChangedHands;
        current.LastChanged = GameRecordMapping.ToUtc(record.LastChanged);
        foreach (SeatEntity seat in current.Seats)
        {
            GameRecordMapping.Update(seat, record);
        }

        current.Actions.AddRange(GameRecordMapping.NewActions(record, current.Actions.Count));
        // a saved game not of this version says nothing of it: let go of, not kept stale
        await this.Keep(record.Id, record.Saved?.Version == record.Version ? record.Saved : null, cancellationToken);
        await this.SaveChanges(record.Id, cancellationToken);
    }

    /// <summary>A game's row as a lobby lists it: with its seats and how many actions, but not the actions.</summary>
    private sealed record ListedRow(
        GameEntity Game,
        List<SeatEntity> Seats,
        int Moves,
        bool IsScenario,
        bool AreDiceOff,
        ActionEntity? Deal
    );

    /// <summary>A first action's arguments, as stored, saying the game is played without dice.</summary>
    private const string DiceOff = $"\"{ScenarioStart.DiceOffArgument}\"";

    /// <summary>A first action's arguments, as stored, keeping what its deal dealt.</summary>
    private const string Kept = $"\"{ScenarioStart.KeptArgument}\"";

    /// <summary>A first action's arguments, as stored, saying its armies were drafted by its players.</summary>
    private const string Drafted = $"\"{ScenarioStart.DraftedArgument}\"";

    /// <summary>A first action's arguments, as stored, keeping its armies as drafted.</summary>
    private const string KeptDraft = $"\"{ScenarioStart.KeptDraftArgument}\"";

    private IQueryable<GameEntity> Games() =>
        this._context.Games
            .Include(game => game.Seats)
            .Include(game => game.Actions);

    private Task<GameEntity?> Load(GameId id, CancellationToken cancellationToken) =>
        this.Games().FirstOrDefaultAsync(game => game.Id == id.Value, cancellationToken);

    private async Task SaveChanges(GameId id, CancellationToken cancellationToken)
    {
        try
        {
            _ = await this._context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            this._context.ChangeTracker.Clear();
            throw new ConcurrencyConflictException(id, exception);
        }
    }
}
