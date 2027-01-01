using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Ports;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Persistence.InMemory;

public sealed class InMemoryGameStore : IGamePersisting
{
    private readonly ConcurrentDictionary<GameId, GameRecord> _games = new();
    private readonly ConcurrentDictionary<GameId, bool> _rated = new();

    public Task<GameRecord?> Find(GameId id, CancellationToken cancellationToken) =>
        Task.FromResult(this._games.GetValueOrDefault(id));

    public Task<ImmutableList<GameRecord>> List(CancellationToken cancellationToken)
    {
        IEnumerable<GameRecord> ordered = this._games.Values.OrderBy(game => game.Id.Value, StringComparer.Ordinal);
        ImmutableList<GameRecord> games = [.. ordered];
        return Task.FromResult(games);
    }

    public Task<GamePage> Page(
        [Required] GameQuery query,
        [Required] IReadOnlySet<string> rulesets,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<GameRecord> matching =
        [
            .. this._games.Values
                .Where(game => rulesets.Contains(game.RulesetId))
                .Where(game => query.HasOpenSeats is not { } open || game.IsWaiting == open)
                .Where(game => query.PeopleOnly is not { } people || !game.Controllers.Any(IsBot) == people)
                .Where(game => query.IsOver is not { } over || (game.IsOver ?? false) == over)
                .Where(game => query.Code is not { } code || game.Id.Value.StartsWith(code, StringComparison.Ordinal))
                .Where(game => query.IsScenario is not { } scenario
                    || ScenarioStart.IsScenario(game.Actions) == scenario
                )
                .OrderByDescending(game => game.LastChanged)
                .ThenBy(game => game.Id.Value, StringComparer.Ordinal),
        ];
        GamePage page = new(
            [.. matching.Skip(query.Skipped).Take(query.PageSize).Select(GameListing.Of)],
            matching.Count
        );
        return Task.FromResult(page);
    }

    public Task<ImmutableList<GameRecord>> Unsummarized(CancellationToken cancellationToken)
    {
        ImmutableList<GameRecord> games = [.. this._games.Values.Where(game => game.IsOver is null)];
        return Task.FromResult(games);
    }

    public Task MarkSummarized(GameId id, bool isOver, SeatId? deciding, CancellationToken cancellationToken)
    {
        this._games[id] = this._games[id] with { IsOver = isOver, Deciding = deciding };
        return Task.CompletedTask;
    }

    public Task<ImmutableList<GameRecord>> Idle(DateTimeOffset since, CancellationToken cancellationToken)
    {
        ImmutableList<GameRecord> games =
            [.. this._games.Values.Where(game => game.IsOver != true && game.LastChanged < since)];
        return Task.FromResult(games);
    }

    public Task<ImmutableList<DueGame>> BotsDue(DateTimeOffset since, CancellationToken cancellationToken)
    {
        ImmutableList<DueGame> games =
        [
            .. this._games.Values
                .Where(game => game is { IsOver: false, IsWaiting: false, Deciding: { } seat }
                    && game.LastChanged < since
                    && game.Controllers[seat.Value] is BotSeat
                )
                .Select(game => new DueGame(game.Id, game.RulesetId)),
        ];
        return Task.FromResult(games);
    }

    public Task<ImmutableList<GameRecord>> UnkeptDeals(CancellationToken cancellationToken)
    {
        ImmutableList<GameRecord> games = [.. this._games.Values.Where(game => !ScenarioStart.IsKept(game.Actions))];
        return Task.FromResult(games);
    }

    public Task<ImmutableList<GameRecord>> UnkeptDrafts(CancellationToken cancellationToken)
    {
        ImmutableList<GameRecord> games =
            [.. this._games.Values.Where(game => !ScenarioStart.IsDraftKept(game.Actions))];
        return Task.FromResult(games);
    }

    public Task KeepDeal(GameId id, [Required] ActionDescriptor deal, CancellationToken cancellationToken)
    {
        GameRecord game = this._games[id];
        this._games[id] = game with { Actions = game.Actions.SetItem(0, deal) };
        return Task.CompletedTask;
    }

    public Task<ImmutableList<GameRecord>> Unrated(int count, CancellationToken cancellationToken)
    {
        ImmutableList<GameRecord> games =
        [
            .. this._games.Values
                .Where(game => game.IsOver == true && !this._rated.ContainsKey(game.Id))
                .OrderBy(game => game.LastChanged)
                .ThenBy(game => game.Id.Value, StringComparer.Ordinal)
                .Take(count),
        ];
        return Task.FromResult(games);
    }

    public Task KeepSaved(GameId id, [Required] SavedGame saved, CancellationToken cancellationToken)
    {
        if (this._games.TryGetValue(id, out GameRecord? game) && game.Version == saved.Version)
        {
            this._games[id] = game with { Saved = saved };
        }

        return Task.CompletedTask;
    }

    public Task MarkRated(GameId id, CancellationToken cancellationToken)
    {
        this._rated[id] = true;
        return Task.CompletedTask;
    }

    public Task Reclaim(PlayerId from, PlayerId into, CancellationToken cancellationToken)
    {
        foreach (GameRecord game in this._games.Values)
        {
            this._games[game.Id] = game with
            {
                Controllers = [.. game.Controllers.Select(seat => HumanSeat.Reclaimed(seat, from, into))],
            };
        }

        return Task.CompletedTask;
    }

    public Task<ImmutableList<GameRecord>> ClaimedBy(PlayerId player, CancellationToken cancellationToken)
    {
        ImmutableList<GameRecord> games =
            [.. this._games.Values.Where(game => game.IsOver != true && game.IsClaimedBy(player))];
        return Task.FromResult(games);
    }

    public Task<ImmutableList<GameRecord>> Invited(
        PlayerId? bot,
        DateTimeOffset? since,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<GameRecord> games =
        [
            .. this._games.Values.Where(game =>
                game.IsOver != true
                && (since is not { } before || game.LastChanged < before)
                && game.Controllers.Any(controller =>
                    controller is InvitedSeat invited && (bot is null || invited.Bot == bot)
                )
            ),
        ];
        return Task.FromResult(games);
    }

    public Task Remove([Required] ImmutableList<GameId> ids, CancellationToken cancellationToken)
    {
        foreach (GameId id in ids)
        {
            _ = this._games.TryRemove(id, out _);
            _ = this._rated.TryRemove(id, out _);
        }

        return Task.CompletedTask;
    }

    public Task Add([Required] GameRecord record, CancellationToken cancellationToken) =>
        this._games.TryAdd(record.Id, record)
            ? Task.CompletedTask
            : Task.FromException(new ConcurrencyConflictException(record.Id));

    public Task Replace([Required] GameRecord record, CancellationToken cancellationToken)
    {
        GameRecord? stored = this._games.GetValueOrDefault(record.Id);
        bool isNextVersion = stored?.Version == record.Version - 1;
        bool isReplaced = isNextVersion && this._games.TryUpdate(record.Id, record, stored!);
        return isReplaced
            ? Task.CompletedTask
            : Task.FromException(new ConcurrencyConflictException(record.Id));
    }

    private static bool IsBot(SeatController controller) => controller is BotSeat;
}
