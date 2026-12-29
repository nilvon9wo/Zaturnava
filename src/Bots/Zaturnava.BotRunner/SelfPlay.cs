using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.BotRunner;

/// <summary>
/// Plays games of bots against one another, in parallel (a ruleset is a pure function, and bots
/// share nothing but what they are given), and writes each as one JSON line as soon as it ends: its
/// <see cref="GameHistory"/>, the same shape a server gives a hosted game's in. A game that reached the
/// step limit has no outcome. With a <paramref name="seed"/>, each game's dice are its own, from the seed and the
/// game's number, and the lines are written in the games' order once all are played: so that the same bots, seated
/// the other way round, may play each game again with the same dice, and luck tell less between them (the user's
/// thought of 2026-11-27, of testing bots more efficiently). With <paramref name="starts"/>, each game is played on
/// from one of them in turn (<see cref="Starts"/>), not from the beginning. With <paramref name="live"/>, the games
/// still playing are told there as they go (<see cref="Progress"/>).
/// </summary>
internal sealed class SelfPlay(
    IRulesApplying rules,
    ImmutableList<string> botIds,
    ImmutableList<IDeciding> players,
    IDiceRolling dice,
    int? seed = null,
    ImmutableList<Played>? starts = null,
    string? live = null
)
{
    private static readonly JsonSerializerOptions Lines = JsonSerializerOptions.Web;

    /// <summary>How often the games still playing are told (Proposed); as often as a test needs.</summary>
    internal static TimeSpan LiveEvery { get; set; } = TimeSpan.FromSeconds(15);

    private readonly IRulesApplying _rules = rules;
    private readonly ImmutableList<string> _botIds = botIds;
    private readonly ImmutableList<IDeciding> _players = players;
    private readonly IDiceRolling _dice = dice;
    private readonly int? _seed = seed;
    private readonly ImmutableList<Played>? _starts = starts;
    private readonly string? _live = live;
    private readonly ConcurrentDictionary<int, GameState> _playing = new();

    public async Task Run(
        int games,
        int maximumSteps,
        [Required] TextWriter output,
        CancellationToken cancellationToken
    )
    {
        using CancellationTokenSource done = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task telling = this._live is { } path ? this.Tell(path, done.Token) : Task.CompletedTask;
        try
        {
            await (this._seed is { } seed
                ? this.RunInOrder(games, maximumSteps, seed, output, cancellationToken)
                : this.RunAsTheyEnd(games, maximumSteps, output, cancellationToken));
        }
        finally
        {
            await done.CancelAsync();
            await telling;
        }
    }

    /// <summary>
    /// Every <see cref="LiveEvery"/>, the games still playing written to <paramref name="path"/>, under the table's
    /// header (<see cref="ProgressHeader"/>), one row each (<see cref="Progress"/>); the file taken away once all have
    /// ended.
    /// </summary>
    private async Task Tell(string path, CancellationToken cancellationToken)
    {
        try
        {
            // until cancelled, which ends it by OperationCanceledException
            while (true)
            {
                await Task.Delay(LiveEvery, cancellationToken);
                await File.WriteAllLinesAsync(
                    path,
                    // a snapshot first: copied as games came and went, it threw (a suite run, 2026-12-29)
                    Table(this._rules, [.. this._playing.ToArray().OrderBy(game => game.Key)]),
                    cancellationToken
                );
            }
        }
        catch (OperationCanceledException)
        {
            // all ended, or stopped
        }

        File.Delete(path);
    }

    /// <summary>
    /// The table of the games still <paramref name="playing"/>, by number: the header (<see cref="ProgressHeader"/>)
    /// and a row each (<see cref="Progress"/>); nothing if none is.
    /// </summary>
    internal static ImmutableList<string> Table(
        IRulesApplying rules,
        ImmutableList<KeyValuePair<int, GameState>> playing
    ) =>
        playing.IsEmpty
            ? []
            : [ProgressHeader(playing[0].Value), .. playing.Select(game => Progress(rules, game.Key, game.Value))];

    /// <summary>
    /// The names of what <see cref="Progress"/> says of a game, tab-separated, a table's header (the user, 2026-12-26:
    /// "rows in a table with headers saying which value is what, rather then repeating all the information"): the game,
    /// its turn, the turns since a piece was last taken, then for each team, and then each seat, its points, its pieces
    /// on the board and what they are worth.
    /// </summary>
    internal static string ProgressHeader(GameState state) =>
        string.Join(
            '\t',
            ImmutableList.Create("game", "turn", "quiet")
                .AddRange(Sides(state).SelectMany(side => new[] { $"{side} pts", $"{side} pcs", $"{side} worth" }))
        );

    /// <summary>How a game stands, a row of <see cref="ProgressHeader"/>'s table, tab-separated.</summary>
    internal static string Progress(IRulesApplying rules, int game, GameState state)
    {
        ImmutableList<(int Team, int Points, int Pieces, int Worth)> seats =
        [
            .. state.Seats.Select(seat => seat.Id).Select(seat => (
                state.Teams.TeamOf(seat),
                state.Scores.GetValueOrDefault(seat),
                state.Position.Occupants.Values.Count(piece => piece.Owner == seat),
                state.Position.Occupants.Values
                    .Where(piece => piece.Owner == seat)
                    .Sum(piece => rules.WorthOf(piece.Kind))
            )),
        ];
        IEnumerable<int> teams = seats
            .GroupBy(seat => seat.Team)
            .OrderBy(team => team.Key)
            .SelectMany(team => new[]
            {
                team.Sum(seat => seat.Points), team.Sum(seat => seat.Pieces), team.Sum(seat => seat.Worth),
            });
        IEnumerable<int> each = seats.SelectMany(seat => new[] { seat.Points, seat.Pieces, seat.Worth });
        return string.Join(
            '\t',
            new[] { game, state.TurnNumber, state.TurnsSinceCapture }
                .Concat(teams)
                .Concat(each)
                .Select(value => value.ToString(CultureInfo.InvariantCulture))
        );
    }

    /// <summary>Each team, then each seat, as the progress table names them: "team 0", then "seat 0".</summary>
    private static IEnumerable<string> Sides(GameState state) =>
        state.Seats.Select(seat => state.Teams.TeamOf(seat.Id)).Distinct().Order()
            .Select(team => string.Create(CultureInfo.InvariantCulture, $"team {team}"))
            .Concat(state.Seats.Select(seat => string.Create(CultureInfo.InvariantCulture, $"seat {seat.Id.Value}")));

    private Task RunAsTheyEnd(int games, int maximumSteps, TextWriter output, CancellationToken cancellationToken)
    {
        TextWriter lines = TextWriter.Synchronized(output);
        return Parallel.ForEachAsync(
            Enumerable.Range(0, games),
            cancellationToken,
            async (game, token) =>
            {
                // each game's line out as it ends, so that whoever counts them sees the games played so far
                await lines.WriteLineAsync(await this.PlayOne(game, this._dice, maximumSteps, token));
                await lines.FlushAsync(token);
            }
        );
    }

    private async Task RunInOrder(
        int games,
        int maximumSteps,
        int seed,
        TextWriter output,
        CancellationToken cancellationToken
    )
    {
        // each line out once every game before it has ended too, so that whoever counts them sees the games played so
        // far, in order (the user, 2026-12-26: an arena said "0/100 games ended" for 40 minutes, each chunk's games
        // written only once all ten had ended)
        string?[] lines = new string?[games];
        int next = 0;
        using SemaphoreSlim writing = new(1, 1);
        await Parallel.ForEachAsync(
            Enumerable.Range(0, games),
            cancellationToken,
            async (game, token) =>
            {
                lines[game] = await this.PlayOne(game, new RandomDice(new Random(seed + game)), maximumSteps, token);
                await writing.WaitAsync(token);
                try
                {
                    for (; next < games && lines[next] is { } line; next++)
                    {
                        await output.WriteLineAsync(line);
                    }

                    await output.FlushAsync(token);
                }
                finally
                {
                    _ = writing.Release();
                }
            }
        );
    }

    /// <summary>
    /// One game, its history as a line of JSON; a fault in it named with the game and told whole, its every frame,
    /// which an arena's report otherwise cuts short (2026-12-05: two arenas failed hours in with only "Sequence
    /// contains no matching element", and no word of where).
    /// </summary>
    private async Task<string> PlayOne(
        int game,
        IDiceRolling dice,
        int maximumSteps,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await this.Played(game, dice, maximumSteps, cancellationToken);
        }
        catch (Exception fault) when (fault is not OperationCanceledException)
        {
            throw new InvalidOperationException($"Game {game} failed: {fault}", fault);
        }
    }

    private async Task<string> Played(
        int game,
        IDiceRolling dice,
        int maximumSteps,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<IDeciding> players = this._live is null
            ? this._players
            : [.. this._players.Select(player => Watched.Of(player, state => this._playing[game] = state))];
        Played played = this._starts is { } starts
            ? await DecisionLoop.PlayWhile(
                this._rules,
                starts[game % starts.Count],
                seat => players[seat.Value],
                dice,
                maximumSteps,
                cancellationToken
            )
            : await DecisionLoop.PlayAll(this._rules, players, dice, maximumSteps, cancellationToken);
        _ = this._playing.TryRemove(game, out _);
        GameHistory history = GameHistory.Of(this._rules, played.State, this._botIds, played.Actions);
        return JsonSerializer.Serialize(history, Lines);
    }
}
