using System.Collections.Immutable;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>
/// The bots' neglect, in the games of <c>artifacts/blunders/histories.json</c> (written by
/// <c>scripts/fetch-histories.py</c>): each piece of a bot's seat that it did not move in its turn, taken by an enemy
/// before its next (the user, 2026-12-18: the Raja "taking a vacation in allied territory while the rest of the army
/// sits idle and let's themselves be captured"; "the idle army either suggests inadequate threat detection or
/// inadequate threat evaluation and priorization"). For each: whether the piece stood attacked when the turn began
/// and when it ended; what the bot's own measure of its danger (<c>Careful.Exposure</c>) counted when the turn ended;
/// and whether the turn moved its Raja. A piece attacked when the turn ended, with the danger counted, was seen and
/// left (priorities); with none counted, not seen (detection); a piece not attacked then was reached in more than one
/// enemy move (the look's horizon). All to <c>artifacts/blunders/neglect.json</c>. With no games, it is skipped.
/// </summary>
public sealed class NeglectRun
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web) { WriteIndented = true };

    private readonly Chaturaji2027Rules _rules = new();

    [Fact]
    public async Task Scan_WhenGamesAreGiven_WritesThePiecesEachBotLeftToBeTaken()
    {
        // Arrange
        string folder = Path.Combine(Root(), "artifacts", "blunders");
        string gamesPath = Path.Combine(folder, "histories.json");
        Assert.SkipUnless(File.Exists(gamesPath), "No games are given.");
        using JsonDocument games = JsonDocument.Parse(
            await File.ReadAllTextAsync(gamesPath, TestContext.Current.CancellationToken)
        );

        // Act
        ImmutableList<Neglect> found =
        [
            .. games.RootElement.EnumerateArray()
                .Where(game => game.GetProperty("rulesetId").GetString() == this._rules.Id)
                .SelectMany(this.NeglectIn),
        ];
        var summary = found
            .GroupBy(neglect => neglect.Bot)
            .Select(made => new
            {
                Bot = made.Key,
                Taken = made.Count(),
                Points = made.Sum(neglect => neglect.Points),
                Seen = made.Count(neglect => neglect.Kind == "seen"),
                Unseen = made.Count(neglect => neglect.Kind == "unseen"),
                Horizon = made.Count(neglect => neglect.Kind == "horizon"),
                WhileItsRajaMoved = made.Count(neglect => neglect.RajaMoved),
                RajaMovedSeen = made.Count(neglect => neglect is { RajaMoved: true, Kind: "seen" }),
            })
            .OrderByDescending(made => made.Points);
        await File.WriteAllTextAsync(
            Path.Combine(folder, "neglect.json"),
            JsonSerializer.Serialize(
                new
                {
                    Summary = summary,
                    Each = found.Select(neglect => new
                    {
                        neglect.Game,
                        neglect.At,
                        neglect.Bot,
                        neglect.Piece,
                        neglect.Points,
                        neglect.WasAttacked,
                        neglect.IsAttacked,
                        neglect.Exposure,
                        neglect.Kind,
                        neglect.RajaMoved,
                        neglect.Moves,
                    }),
                },
                Json
            ),
            TestContext.Current.CancellationToken
        );

        // Assert
        Assert.True(File.Exists(Path.Combine(folder, "neglect.json")));
    }

    /// <summary>Each piece a bot's seat left, not moving it in its turn, that an enemy took before its next.</summary>
    private IEnumerable<Neglect> NeglectIn(JsonElement game)
    {
        string id = game.GetProperty("gameId").GetString() ?? "?";
        ImmutableDictionary<int, string> players = game.GetProperty("seats").EnumerateArray().ToImmutableDictionary(
            seat => seat.GetProperty("id").GetInt32(),
            seat => seat.GetProperty("player").GetString() ?? "?"
        );
        ImmutableList<GameAction> actions =
            [.. game.GetProperty("actions").EnumerateArray().Select(action => this._rules.Parse(Described(action)))];
        ImmutableList<(GameState Before, ImmutableList<GameEvent> Events)> steps = this.Replayed(actions);
        int at = 0;
        while (at < actions.Count)
        {
            SeatId seat = actions[at].Actor;
            int end = at;
            while (end < actions.Count && actions[end].Actor == seat)
            {
                end++;
            }

            if (players.GetValueOrDefault(seat.Value) is { } bot and not ("person" or "open") && end < actions.Count)
            {
                foreach (Neglect neglect in this.LeftIn(id, bot, steps, actions, at, end))
                {
                    yield return neglect;
                }
            }

            at = end;
        }
    }

    /// <summary>
    /// The pieces of the seat whose turn runs from <paramref name="start"/> to before <paramref name="end"/> that it
    /// did not move, taken by an enemy before the seat's next turn.
    /// </summary>
    private IEnumerable<Neglect> LeftIn(
        string game,
        string bot,
        ImmutableList<(GameState Before, ImmutableList<GameEvent> Events)> steps,
        ImmutableList<GameAction> actions,
        int start,
        int end
    )
    {
        SeatId seat = actions[start].Actor;
        GameState before = steps[start].Before;
        GameState after = steps[end].Before;
        ImmutableList<MoveAction> moves = [.. actions.Skip(start).Take(end - start).OfType<MoveAction>()];
        ImmutableHashSet<PieceId> moved =
        [
            .. moves.Select(move => steps[actions.IndexOf(move, start)].Before.Position.PieceAt(move.From))
                .OfType<Piece>()
                .Select(piece => piece.Id),
        ];
        bool rajaMoved = moves.Any(move =>
            before.Position.PieceAt(move.From) is { } piece && this._rules.IsLeader(piece.Kind) && piece.Owner == seat
        );
        DecisionRequest request = new(this._rules, before, seat, this._rules.LegalActions(before));
        int exposure = Careful.Exposure(request, after);
        int next = end;
        while (next < actions.Count && actions[next].Actor != seat)
        {
            foreach (PieceCaptured captured in steps[next].Events.OfType<PieceCaptured>()
                .Where(captured => captured.Piece.Owner == seat
                    && !moved.Contains(captured.Piece.Id)
                    && !before.Teams.AreAllied(captured.CapturedBy, seat)
                ))
            {
                bool wasAttacked = this.IsAttacked(before, seat, captured.Piece);
                bool isAttacked = this.IsAttacked(after, seat, captured.Piece);
                string kind = !isAttacked
                    ? "horizon"
                    : exposure > 0
                        ? "seen"
                        : "unseen";
                yield return new Neglect(
                    game,
                    start,
                    bot,
                    captured.Piece.Kind.Value,
                    captured.Points,
                    wasAttacked,
                    isAttacked,
                    exposure,
                    kind,
                    rajaMoved,
                    string.Join(" | ", moves.Select(move => $"{move.From.Value}-{move.To.Value}"))
                );
            }

            next++;
        }
    }

    /// <summary>Whether an enemy of <paramref name="seat"/> attacks the piece, wherever it stands.</summary>
    private bool IsAttacked(GameState state, SeatId seat, Piece piece) =>
        state.Position.Occupants.FirstOrDefault(occupant => occupant.Value.Id == piece.Id) is { Value: not null } at
        && state.Seats
            .Where(other => !state.Teams.AreAllied(other.Id, seat))
            .Any(other => this._rules.AttacksOf(state, other.Id).Any(attack => attack.Target == at.Key));

    /// <summary>Each action's state before it, and the events it told.</summary>
    private ImmutableList<(GameState Before, ImmutableList<GameEvent> Events)> Replayed(
        ImmutableList<GameAction> actions
    )
    {
        GameState state = this._rules.CreateInitialState();
        ImmutableList<(GameState Before, ImmutableList<GameEvent> Events)>.Builder steps =
            ImmutableList.CreateBuilder<(GameState Before, ImmutableList<GameEvent> Events)>();
        foreach (GameAction action in actions)
        {
            Transition transition = this._rules.Apply(state, action);
            steps.Add((state, transition.Events));
            state = transition.State;
        }

        steps.Add((state, []));
        return steps.ToImmutable();
    }

    private static ActionDescriptor Described(JsonElement action) =>
        new(
            action.GetProperty("kind").GetString()!,
            action.GetProperty("arguments").EnumerateObject().ToImmutableSortedDictionary(
                argument => argument.Name,
                argument => argument.Value.GetString() ?? string.Empty,
                StringComparer.Ordinal
            )
        );

    /// <summary>The repository's root: the nearest folder above the tests holding the solution.</summary>
    private static string Root()
    {
        DirectoryInfo folder = new(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Zaturnava.slnx")))
        {
            folder = folder.Parent!;
        }

        return folder.FullName;
    }

    /// <summary>
    /// A piece a bot's seat left to be taken: where, which, its points; whether it stood attacked as the turn began and
    /// as it ended; the danger the bot's measure counted as it ended; how this counts it; whether its Raja moved; and
    /// the turn's moves.
    /// </summary>
    private sealed record Neglect(
        string Game,
        int At,
        string Bot,
        string Piece,
        int Points,
        bool WasAttacked,
        bool IsAttacked,
        int Exposure,
        string Kind,
        bool RajaMoved,
        string Moves
    );
}
