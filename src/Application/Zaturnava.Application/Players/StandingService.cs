using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Bots;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Ports;
using Net.NowhereAtAll.Zaturnava.Application.Rulesets;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Players;

/// <summary>
/// Where the players stand, game by game (Proposed but for experience, which is as stated): each game over counts
/// once, in the order the games ended, for every signed-in player at it, but not a seat their own AI played. Each
/// team is rated as the mean of its seats': a player's, their Elo at the game; a bot's, its rating at the ruleset;
/// anyone else's, <see cref="Standing.FirstElo"/>. A player's Elo moves by <see cref="K"/> times how far their result
/// (1 won, a half drawn, 0 lost) is from what their team's rating led to expect against the other teams, on average:
/// only for a game that counts toward Elo (<see cref="CountsTowardElo"/>).
/// Each time a player is on the winning team, they gain as experience their own points, and as much again times their
/// share of their team's (<see cref="ExperienceOf"/>); and in every game, they add their own points to those they have
/// scored. Each game counts for the server's bots at it too
/// (<see cref="BotStanding"/>), Elo aside.
/// </summary>
public sealed class StandingService(
    IRulesetLocating rulesets,
    IBotLocating bots,
    IGamePersisting games,
    IPlayerPersisting players,
    TimeProvider time,
    BotConductSettings? conduct = null
)
{
    /// <summary>How long a game must wait untouched for a player's move to count as abandoned (Stated).</summary>
    public static readonly TimeSpan AbandonedAfter = TimeSpan.FromHours(24);

    /// <summary>How far one game may move a rating (Proposed).</summary>
    public const double K = 32;

    /// <summary>
    /// How many times a person must have signed in to be trusted to confirm an outside bot's rating
    /// (<see cref="Standing.IsConfirmed"/>), as the server's own bots are (Stated, 2026-12-09).
    /// </summary>
    public const int TrustedSignIns = 4;

    /// <summary>The most games counted at a time; any more, the next time.</summary>
    public const int MostRatedAtOnce = 50;

    /// <summary>
    /// The most players, or bots, a leaderboard lists (Proposed): enough for the page to sort and page through them
    /// itself, by any column.
    /// </summary>
    public const int MostLeaders = 1000;

    private const double EloSpread = 400;

    private readonly IRulesetLocating _rulesets = rulesets;
    private readonly IBotLocating _bots = bots;
    private readonly IGamePersisting _games = games;
    private readonly IPlayerPersisting _players = players;
    private readonly TimeProvider _time = time;
    private readonly BotConductSettings _conduct = conduct ?? BotConductSettings.Default;

    /// <summary>
    /// Counts the games over, not yet counted, in their players' standings, up to <see cref="MostRatedAtOnce"/>: a
    /// game of a ruleset no longer offered, or that its rules no longer replay, counts for no one. How many there were.
    /// </summary>
    public async Task<int> RateFinished(CancellationToken cancellationToken)
    {
        ImmutableList<GameRecord> finished = await this._games.Unrated(MostRatedAtOnce, cancellationToken);
        foreach (GameRecord game in finished)
        {
            try
            {
                if (this.Replayed(game) is { State.Outcome: { } outcome } snapshot)
                {
                    await this.Rate(snapshot, outcome, cancellationToken);
                    await this.CreditBenched(game, cancellationToken);
                }
            }
            finally
            {
                // marked even when counting it failed, so that one game can never hold back every game after it
                await this._games.MarkRated(game.Id, cancellationToken);
            }
        }

        return finished.Count;
    }

    /// <summary>
    /// The players standing highest at <paramref name="game"/> (a ruleset's game id), each by name, best first, with
    /// how many of its games they have abandoned, as <paramref name="abandoned"/> last counted them
    /// (<see cref="CountAbandoned"/>), unknown if not yet counted: at most <see cref="MostLeaders"/>. Only the
    /// standings kept as each game ended are read, never a game (the user, 2026-11-26: "loading the leaderboard should
    /// not need to replay games").
    /// </summary>
    public async Task<ImmutableList<Leader>> Leaders(
        [Required] string game,
        ImmutableDictionary<PlayerId, int>? abandoned,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<Standing> leaders = await this._players.Leaders(game, MostLeaders, cancellationToken);
        ImmutableDictionary<PlayerId, Player> known =
            await this._players.ByIds([.. leaders.Select(standing => standing.Player)], cancellationToken);
        ImmutableDictionary<PlayerId, string> owners = await this._players.Names(
            [.. known.Values.Select(player => player.Owner).OfType<PlayerId>()],
            cancellationToken
        );
        return
        [
            .. leaders
                .Where(standing => known.ContainsKey(standing.Player))
                .Select(standing =>
                    new Leader(known[standing.Player].Name, standing)
                    {
                        Abandoned = abandoned?.GetValueOrDefault(standing.Player),
                        Owner = known[standing.Player].Owner is { } owner
                            ? owners.GetValueOrDefault(owner, PlayerService.Deleted)
                            : null,
                    }
                ),
        ];
    }

    /// <summary>
    /// The server's bots standing highest at <paramref name="game"/>, each by name, most games won first, then fewest
    /// lost: at most <see cref="MostLeaders"/> (Proposed). A bot no longer offered is left out. Each is rated as the
    /// mean of its ratings at the game's sizes, or, rated at none, <see cref="Standing.FirstElo"/>, as a game rates it;
    /// at one size (a ruleset's id, <see cref="RatedAt(GameSnapshot)"/>), by its rating there. Every bot that plays
    /// the game follows, with no games, in order of id, so that a bot is listed by its rating before it has finished a
    /// game counted here (the user, 2026-12-04: "Metis is a brutally hard bot but not even visible on the board").
    /// </summary>
    public async Task<ImmutableList<BotLeader>> BotLeaders([Required] string game, CancellationToken cancellationToken)
    {
        ImmutableList<BotStanding> leaders = await this._players.BotLeaders(game, MostLeaders, cancellationToken);
        ImmutableHashSet<string> sizes =
        [
            .. this._rulesets.All
                .Where(ruleset => ruleset.GameId == GameOf(game) || ruleset.Id == GameOf(game))
                .Select(ruleset => ruleset.Id),
        ];
        ImmutableList<IReadOnlyDictionary<string, int>> everywhere =
        [
            .. this._bots.Bots
                .Select(profile => (IReadOnlyDictionary<string, int>)profile.Ratings)
                .Where(ratings => sizes.All(ratings.ContainsKey)),
        ];
        ImmutableDictionary<string, double> scales = everywhere.IsEmpty
            ? []
            : sizes.ToImmutableDictionary(size => size, size => everywhere.Average(ratings => (double)ratings[size]));
        ImmutableList<IRulesApplying> rules = [.. this._rulesets.All.Where(ruleset => sizes.Contains(ruleset.Id))];
        ImmutableList<BotStanding> unplayed =
        [
            .. this._bots.Bots
                .Where(profile =>
                    leaders.All(standing => standing.BotId != profile.Id)
                    && rules.Any(ruleset => this._bots.Knows(profile.Id, ruleset))
                )
                .Select(profile => new BotStanding(profile.Id, game)),
        ];
        return
        [
            .. leaders.AddRange(unplayed).Join(
                this._bots.Bots,
                standing => standing.BotId,
                profile => profile.Id,
                (standing, profile) =>
                    new BotLeader(profile.Name, standing)
                    {
                        Elo = GameWideElo(profile.Ratings, sizes, scales),
                        UsesAi = profile.UsesAi,
                    },
                StringComparer.Ordinal
            ),
        ];
    }

    /// <summary>
    /// A bot's rating at a game of several sizes: the mean of its ratings at them, each size's on its own scale; or,
    /// rated at only some, the mean of the <paramref name="scales"/> (each size's mean rating among the bots rated at
    /// every size) plus how far, on average, it stands above or below them where it is rated (the user's report of
    /// 2026-12-04: Oberon, rated at the large size alone, where Sage is 2929 against its 2027 at the small, stood above
    /// Sage and Athena with a single win); <see cref="Standing.FirstElo"/>, rated at none.
    /// </summary>
    private static double GameWideElo(
        IReadOnlyDictionary<string, int> ratings,
        ImmutableHashSet<string> sizes,
        ImmutableDictionary<string, double> scales
    )
    {
        ImmutableList<KeyValuePair<string, int>> rated = [.. ratings.Where(rating => sizes.Contains(rating.Key))];
        return rated switch
        {
            [] => Standing.FirstElo,
            _ when rated.Count == sizes.Count || scales.IsEmpty => rated.Average(rating => (double)rating.Value),
            _ => scales.Values.Average() + rated.Average(rating => rating.Value - scales[rating.Key]),
        };
    }

    /// <summary>
    /// How many games each player has abandoned, by what each game is rated as, as they stand now (Stated): games not
    /// over, untouched for <see cref="AbandonedAfter"/>, with no guest at them (such a game is let go instead), waiting
    /// for that player to decide at a seat they play themselves, not their AI. Once they move, it counts no more.
    /// Counted in the background, from time to time, and kept (<see cref="StandingCache"/>), never as a leaderboard is
    /// asked for; and from each record's summary, never replaying a game.
    /// </summary>
    public async Task<ImmutableDictionary<string, ImmutableDictionary<PlayerId, int>>> CountAbandoned(
        CancellationToken cancellationToken
    )
    {
        ImmutableList<GameRecord> idle =
            await this._games.Idle(this._time.GetUtcNow() - AbandonedAfter, cancellationToken);
        return idle
            .Where(record => !record.Controllers.Any(controller => controller.IsGuest))
            .SelectMany(this.Awaited)
            .GroupBy(awaited => awaited.Game, StringComparer.Ordinal)
            .ToImmutableDictionary(
                games => games.Key,
                games => games
                    .GroupBy(awaited => awaited.Player)
                    .ToImmutableDictionary(players => players.Key, players => players.Count()),
                StringComparer.Ordinal
            );
    }

    /// <summary>
    /// Each standing a record counts in (<see cref="RatedAt(GameSnapshot)"/>), by its ruleset and its first action,
    /// with the player it waits for, at a seat they play themselves, by the seat it keeps as deciding; none, else.
    /// </summary>
    private IEnumerable<(string Game, PlayerId Player)> Awaited(GameRecord record) =>
        (this._rulesets.All.FirstOrDefault(ruleset => ruleset.Id == record.RulesetId), record.Deciding) is
        ({ } rules, { } seat)
        && record.Controllers[seat.Value] is HumanSeat { IsAi: false, Claimant: { } player }
            ? RatedAt(rules, ScenarioStart.AreDiceOff(record.Actions)).Select(game => (game, player))
            : [];

    private GameSnapshot? Replayed(GameRecord game) =>
        this._rulesets.All.FirstOrDefault(ruleset => ruleset.Id == game.RulesetId) is { } rules
            ? GameSnapshot.TryOf(game, rules)
            : null;

    /// <summary>
    /// What a game played without dice is rated as, apart from its game played with them: its game's id, then this
    /// (the user's request of 2026-11-19).
    /// </summary>
    public const string WithoutDice = "-without-dice";

    /// <summary>
    /// What a game, or one size of it, is rated as: itself, or, played without dice, itself without dice
    /// (<see cref="WithoutDice"/>).
    /// </summary>
    private static string RatedAs(string game, bool areDiceOff) => areDiceOff ? game + WithoutDice : game;

    /// <summary>The game whatever <paramref name="game"/> rates is of, with dice or without.</summary>
    private static string GameOf(string game) =>
        game.EndsWith(WithoutDice, StringComparison.Ordinal) ? game[..^WithoutDice.Length] : game;

    /// <summary>
    /// The standings a game counts in: its game's; and, of a fixed size of a game of several, its size's too, by the
    /// size's ruleset id, played without dice or with them as the game's are (the user, 2026-12-04: the small, medium
    /// and large ratings shown for people too, as for bots). A board its creator set counts for the game alone.
    /// </summary>
    public static ImmutableList<string> RatedAt([Required] GameSnapshot snapshot) =>
        RatedAt(snapshot.Rules, snapshot.State.AreDiceOff);

    private static ImmutableList<string> RatedAt(IRulesApplying rules, bool areDiceOff) =>
        rules.Id != rules.GameId && rules.SizableBoard is null
            ? [RatedAs(rules.GameId, areDiceOff), RatedAs(rules.Id, areDiceOff)]
            : [RatedAs(rules.GameId, areDiceOff)];

    /// <summary>
    /// Credits each outside bot benched for misbehaving that held its seat at <paramref name="game"/> to its end with a
    /// game finished reliably (<see cref="BotConduct.Finished"/>): one whose seat was given to another for its going
    /// silent no longer holds it.
    /// </summary>
    private async Task CreditBenched(GameRecord game, CancellationToken cancellationToken)
    {
        ImmutableDictionary<PlayerId, Player> held = await this._players.ByIds(
            [.. game.Controllers.OfType<HumanSeat>().Select(seat => seat.Claimant).OfType<PlayerId>()],
            cancellationToken
        );
        foreach (Player bot in held.Values.Where(player => player.Conduct.IsBenched))
        {
            await this._players.KeepConduct(
                bot.Id,
                bot.Conduct.Finished(this._conduct, this._time.GetUtcNow(), game.Id.Value),
                cancellationToken
            );
        }
    }

    private async Task Rate(GameSnapshot snapshot, GameOutcome outcome, CancellationToken cancellationToken)
    {
        foreach (string game in RatedAt(snapshot))
        {
            await this.RateAt(game, snapshot, outcome, cancellationToken);
        }
    }

    /// <summary>Counts the game in its players' and bots' standings at <paramref name="game"/>.</summary>
    private async Task RateAt(
        string game,
        GameSnapshot snapshot,
        GameOutcome outcome,
        CancellationToken cancellationToken
    )
    {
        GameState state = snapshot.State;
        ImmutableDictionary<PlayerId, Player> known = await this._players.ByIds(
            [.. snapshot.Record.Controllers.OfType<HumanSeat>().Select(seat => seat.Claimant).OfType<PlayerId>()],
            cancellationToken
        );
        ImmutableDictionary<SeatId, PlayerId> rated = state.Seats
            .Select(seat => (seat.Id, Player: RatedPlayer(snapshot.Record.Controllers[seat.Id.Value], known)))
            .Where(entry => entry.Player is not null)
            .DistinctBy(entry => entry.Player)
            .ToImmutableDictionary(entry => entry.Id, entry => entry.Player!.Value);
        ImmutableDictionary<PlayerId, Standing> stored =
            await this._players.Standings(game, [.. rated.Values], cancellationToken);
        ImmutableDictionary<SeatId, Standing> before = rated.ToImmutableDictionary(
            entry => entry.Key,
            entry => stored.GetValueOrDefault(entry.Value) ?? new Standing(entry.Value, game)
        );
        ImmutableDictionary<int, double> teams = state.Seats
            .GroupBy(seat => state.Teams.TeamOf(seat.Id))
            .ToImmutableDictionary(
                team => team.Key,
                team => team.Average(seat => this.RatingOf(snapshot, before, seat.Id))
            );
        bool isRated = CountsTowardElo(snapshot, known);
        ImmutableList<Standing> after =
        [
            .. before.Select(entry =>
            {
                Standing counted = After(snapshot, outcome, teams, entry.Key, entry.Value, isRated);
                return isRated
                    ? counted.RatedAgainst(IsAgainstOnly(snapshot, entry.Key, seat => IsTrusted(seat, known))) with
                    {
                        Glicko = this.GlickoAfter(snapshot, outcome, before, entry.Key),
                        TrueSkill = this.TrueSkillAfter(snapshot, outcome, before, entry.Key),
                    }
                    : counted;
            }),
        ];
        await this._players.Keep(after, cancellationToken);
        bool tells = isRated
            && game == snapshot.Rules.Id
            && snapshot.State.Seats.All(seat => IsTrusted(snapshot.Record.Controllers[seat.Id.Value], known));
        await this.RateBots(game, snapshot, outcome, tells ? before : null, cancellationToken);
    }

    /// <summary>
    /// How far, in Elo, either way, a bot's play may drift from a rating it shipped with before that rating counts as
    /// unconfirmed again (<see cref="IsDrifted"/>), once <see cref="DriftingGames"/> games tell (Proposed, at the
    /// user's discretion of 2026-12-10: "we need to handle the drift between rating we've confirmed locally verse how
    /// the bots are actually performing in play... I'll allow you to decide how much drift in either direction is
    /// acceptable"). Drift is a running Elo, moved by <see cref="K"/> as a player's is: settled, it still wanders by
    /// about 50 Elo either way in games of bots alone, and about 75 beside an ally, whose rating it shares the team's
    /// with; 200 is well beyond that wandering, and less than the gap between most bots next to each other in grade.
    /// </summary>
    public const double DriftTolerance = 200;

    /// <summary>
    /// How many games must tell of a bot's play (<see cref="DriftTolerance"/>) before its drift counts: enough that a
    /// few lucky or unlucky games never unconfirm a rating (Proposed).
    /// </summary>
    public const int DriftingGames = 30;

    /// <summary>Whether a bot's play, so far drifted, in so many games, unconfirms its rating.</summary>
    public static bool IsDrifted((double Drift, int Games) drifted) =>
        drifted.Games >= DriftingGames && Math.Abs(drifted.Drift) > DriftTolerance;

    /// <summary>
    /// The server's bots, by ruleset, whose play in the games that tell has drifted from their ratings there too far
    /// (<see cref="IsDrifted"/>): each ruleset of a fixed size, as bots are rated by size.
    /// </summary>
    public async Task<ImmutableDictionary<string, ImmutableHashSet<string>>> Drifted(
        CancellationToken cancellationToken
    )
    {
        ImmutableDictionary<string, ImmutableHashSet<string>> drifted = [];
        foreach (IRulesApplying ruleset in this._rulesets.All.Where(ruleset => ruleset.SizableBoard is null))
        {
            ImmutableList<BotStanding> standings =
                await this._players.BotLeaders(ruleset.Id, MostLeaders, cancellationToken);
            ImmutableHashSet<string> bots =
            [
                .. standings
                    .Where(standing => this.BotRatingAt(standing.BotId, ruleset.Id) is { } rating
                        && IsDrifted(standing.DriftedFrom(rating))
                    )
                    .Select(standing => standing.BotId),
            ];
            drifted = bots.IsEmpty ? drifted : drifted.Add(ruleset.Id, bots);
        }

        return drifted;
    }

    /// <summary>
    /// Counts the game in the standing at <paramref name="game"/> of each of the server's bots at it, once for each
    /// seat it played (Proposed); and, if it tells how they play (<paramref name="people"/>, the standings of the
    /// people at it, then given), in how far each bot rated at its ruleset, on one side only, has drifted from that
    /// rating (<see cref="BotStanding.Drift"/>), once. A game tells only if it counts toward Elo, is of a fixed size,
    /// counted at that size, and every seat at it is trusted (<see cref="IsTrusted"/>): a bot's or a person's who
    /// rates fairly, never a guest's, nor anyone's AI or outside bot, whose ratings say little.
    /// </summary>
    private async Task RateBots(
        string game,
        GameSnapshot snapshot,
        GameOutcome outcome,
        ImmutableDictionary<SeatId, Standing>? people,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<(SeatId Seat, string Bot)> seated =
        [
            .. snapshot.State.Seats
                .Where(seat => IsBot(snapshot.Record.Controllers[seat.Id.Value]))
                .Select(seat => (seat.Id, ((BotSeat)snapshot.Record.Controllers[seat.Id.Value]).BotId)),
        ];
        ImmutableDictionary<string, BotStanding> stored =
            await this._players.BotStandings(game, [.. seated.Select(entry => entry.Bot)], cancellationToken);
        ImmutableDictionary<string, BotStanding> after = seated.Aggregate(
            stored,
            (standings, entry) => standings.SetItem(
                entry.Bot,
                BotAfter(
                    snapshot,
                    outcome,
                    entry.Seat,
                    standings.GetValueOrDefault(entry.Bot) ?? new BotStanding(entry.Bot, game)
                )
            )
        );
        ImmutableDictionary<string, BotStanding> drifted = people is null
            ? after
            : after.SetItems(
                after.Values
                    .Where(standing => this.BotRatingAt(standing.BotId, snapshot.Rules.Id) is not null
                        && seated.Where(entry => entry.Bot == standing.BotId)
                            .Select(entry => snapshot.State.Teams.TeamOf(entry.Seat))
                            .Distinct()
                            .Count() == 1
                    )
                    .Select(standing => KeyValuePair.Create(
                        standing.BotId,
                        this.Drifted(snapshot, outcome, people, standing)
                    ))
            );
        await this._players.KeepBots([.. drifted.Values], cancellationToken);
    }

    /// <summary>
    /// The bot's standing, its drift moved by the game (<see cref="BotStanding.Drift"/>): as a player's Elo moves, by
    /// <see cref="K"/> times how far its team's result is from what the teams' ratings led to expect, its own seats
    /// rated as it has drifted to, from its rating at the ruleset; begun anew from that rating, if it has changed.
    /// </summary>
    private BotStanding Drifted(
        GameSnapshot snapshot,
        GameOutcome outcome,
        ImmutableDictionary<SeatId, Standing> people,
        BotStanding standing
    )
    {
        GameState state = snapshot.State;
        int rating = this.BotRatingAt(standing.BotId, snapshot.Rules.Id)!.Value;
        (double drift, int games) = standing.DriftedFrom(rating);
        bool IsItsSeat(SeatId seat) =>
            snapshot.Record.Controllers[seat.Value] is BotSeat bot && bot.BotId == standing.BotId;
        SeatId own = state.Seats.First(seat => IsItsSeat(seat.Id)).Id;
        ImmutableDictionary<int, double> teams = state.Seats
            .GroupBy(seat => state.Teams.TeamOf(seat.Id))
            .ToImmutableDictionary(
                team => team.Key,
                team => team.Average(seat =>
                    IsItsSeat(seat.Id) ? rating + drift : this.RatingOf(snapshot, people, seat.Id)
                )
            );
        int ours = state.Teams.TeamOf(own);
        double expected = teams
            .Where(team => team.Key != ours)
            .Average(team => 1 / (1 + Math.Pow(10, (team.Value - teams[ours]) / EloSpread)));
        double result = (double)ResultOf(state, outcome, own) / 2;
        return standing with
        {
            Drift = drift + (K * (result - expected)),
            DriftGames = games + 1,
            DriftFrom = rating,
        };
    }

    /// <summary>Where the bot at <paramref name="seat"/> stands, the game over.</summary>
    private static BotStanding BotAfter(GameSnapshot snapshot, GameOutcome outcome, SeatId seat, BotStanding before)
    {
        GameResult result = ResultOf(snapshot.State, outcome, seat);
        bool isAgainstPeople = IsAgainstOnly(snapshot, seat, IsPerson);
        return before with
        {
            Points = before.Points + snapshot.State.EarnedBy(seat),
            Won = before.Won + Counted(result, GameResult.Won),
            Lost = before.Lost + Counted(result, GameResult.Lost),
            Drawn = before.Drawn + Counted(result, GameResult.Drawn),
            WonAgainstPeople = before.WonAgainstPeople + Counted(result, GameResult.Won, isAgainstPeople),
            LostAgainstPeople = before.LostAgainstPeople + Counted(result, GameResult.Lost, isAgainstPeople),
            DrawnAgainstPeople = before.DrawnAgainstPeople + Counted(result, GameResult.Drawn, isAgainstPeople),
        };
    }

    /// <summary>Whether every seat not on <paramref name="seat"/>'s team is one <paramref name="isOf"/> says.</summary>
    private static bool IsAgainstOnly(GameSnapshot snapshot, SeatId seat, Func<SeatController, bool> isOf) =>
        snapshot.State.Seats
            .Where(other => !snapshot.State.Teams.AreAllied(other.Id, seat))
            .All(other => isOf(snapshot.Record.Controllers[other.Id.Value]));

    private static bool IsBot(SeatController seat) => seat is BotSeat;

    /// <summary>A person's seat: someone signed in, or a guest, playing it themselves, not their AI.</summary>
    private static bool IsPerson(SeatController seat) => seat is HumanSeat { IsAi: false };

    private static int Counted(GameResult result, GameResult counted, bool counts = true) =>
        counts && result == counted ? 1 : 0;

    /// <summary>
    /// Whether the game counts toward its players' Elo (Stated): only if its players stayed the same throughout, no
    /// seat changing hands once it began (<see cref="GameRecord.HasChangedHands"/>); no seat was a guest's, whose
    /// rating no one knows; and no player controlled seats on opposite sides, their own, their AIs' or their outside
    /// bots' (<see cref="Player.Owner"/>), as one side could then play badly to raise the other: an outside bot's games
    /// against its owner, or another of their bots, are never rated (the user, 2026-12-09). Allied seats one player
    /// controls, as their bots playing together, do not stop it. Every other count stands, whether or not it does.
    /// </summary>
    private static bool CountsTowardElo(GameSnapshot snapshot, ImmutableDictionary<PlayerId, Player> known) =>
        !snapshot.Record.HasChangedHands
        && !snapshot.Record.Controllers.Any(controller => controller.IsGuest)
        && snapshot.State.Seats
            .Select(seat => (seat.Id, Controller: snapshot.Record.Controllers[seat.Id.Value]))
            .Where(seat => seat.Controller is HumanSeat)
            .GroupBy(seat => ControllerOf((HumanSeat)seat.Controller, known))
            .All(seats => seats.All(one => seats.All(other => snapshot.State.Teams.AreAllied(one.Id, other.Id))));

    /// <summary>Who controls a seat a player claimed (no guest's): an outside bot's owner, else that player.</summary>
    private static PlayerId? ControllerOf(HumanSeat seat, ImmutableDictionary<PlayerId, Player> known) =>
        known.GetValueOrDefault(seat.Claimant.GetValueOrDefault())?.Owner ?? seat.Claimant;

    /// <summary>
    /// The player whose standing a seat counts in: a signed-in player's, unless their AI played it; or an outside
    /// bot's, which plays as itself (<see cref="PlayerService.RegisterBot"/>).
    /// </summary>
    private static PlayerId? RatedPlayer(SeatController seat, ImmutableDictionary<PlayerId, Player> known) =>
        seat switch
        {
            HumanSeat { Claimant: { } player, IsAi: false } => player,
            HumanSeat { Claimant: { } bot, IsAi: true } when known.GetValueOrDefault(bot)?.IsBot == true => bot,
            _ => null,
        };

    /// <summary>
    /// Whether a seat's player is trusted to confirm an outside bot's rating (Stated, 2026-12-09): one of the server's
    /// own bots, or a person, playing themselves, who has signed in at least <see cref="TrustedSignIns"/> times.
    /// </summary>
    private static bool IsTrusted(SeatController seat, ImmutableDictionary<PlayerId, Player> known) =>
        seat switch
        {
            BotSeat => true,
            HumanSeat { Claimant: { } player, IsAi: false } =>
                known.GetValueOrDefault(player) is { IsBot: false, SignIns: >= TrustedSignIns },
            _ => false,
        };

    /// <summary>A seat's rating: its player's, a bot's at the ruleset, or else the first.</summary>
    private double RatingOf(GameSnapshot snapshot, ImmutableDictionary<SeatId, Standing> rated, SeatId seat) =>
        rated.TryGetValue(seat, out Standing? standing)
            ? standing.Elo
            : snapshot.Record.Controllers[seat.Value] is BotSeat bot
                ? this.BotRatingOf(bot.BotId, snapshot.Rules.Id)
                : Standing.FirstElo;

    /// <summary>
    /// The Glicko-2 rating of the player at <paramref name="seat"/> after the game: their team's mean rating against
    /// each opposing team's, as <see cref="Glicko"/> rates a team game.
    /// </summary>
    private Glicko GlickoAfter(
        GameSnapshot snapshot,
        GameOutcome outcome,
        ImmutableDictionary<SeatId, Standing> rated,
        SeatId seat
    )
    {
        GameState state = snapshot.State;
        ImmutableList<IGrouping<int, Seat>> teams = [.. state.Seats.GroupBy(other => state.Teams.TeamOf(other.Id))];
        int own = state.Teams.TeamOf(seat);
        double score = (double)ResultOf(state, outcome, seat) / 2;
        return rated[seat].Glicko.After(
            teams.Single(team => team.Key == own).Average(member => this.GlickoOf(snapshot, rated, member.Id).Rating),
            [
                .. teams
                    .Where(team => team.Key != own)
                    .Select(team =>
                        (Glicko.TeamOf([.. team.Select(member => this.GlickoOf(snapshot, rated, member.Id))]), score)
                    ),
            ]
        );
    }

    /// <summary>
    /// The TrueSkill rating of the player at <paramref name="seat"/> after the game: their team against every other
    /// seat, as <see cref="TrueSkill"/> rates a game.
    /// </summary>
    private TrueSkill TrueSkillAfter(
        GameSnapshot snapshot,
        GameOutcome outcome,
        ImmutableDictionary<SeatId, Standing> rated,
        SeatId seat
    )
    {
        GameState state = snapshot.State;
        ImmutableList<SeatId> side =
        [
            .. state.Seats.Select(other => other.Id).Where(other => state.Teams.AreAllied(other, seat)),
        ];
        ImmutableList<SeatId> others =
        [
            .. state.Seats.Select(other => other.Id).Where(other => !state.Teams.AreAllied(other, seat)),
        ];
        (ImmutableList<TrueSkill> after, _) = TrueSkill.After(
            [.. side.Select(member => this.TrueSkillOf(snapshot, rated, member))],
            [.. others.Select(member => this.TrueSkillOf(snapshot, rated, member))],
            (double)ResultOf(state, outcome, seat) / 2
        );
        return after[side.IndexOf(seat)];
    }

    /// <summary>A seat's Glicko-2 rating: its player's; a bot's Elo at the ruleset, sure; or else the first.</summary>
    private Glicko GlickoOf(GameSnapshot snapshot, ImmutableDictionary<SeatId, Standing> rated, SeatId seat) =>
        rated.TryGetValue(seat, out Standing? standing)
            ? standing.Glicko
            : snapshot.Record.Controllers[seat.Value] is BotSeat bot
                ? Glicko.First with
                {
                    Rating = this.BotRatingOf(bot.BotId, snapshot.Rules.Id),
                    Deviation = Glicko.BotDeviation,
                }
                : Glicko.First;

    /// <summary>A seat's TrueSkill rating: its player's; a bot's Elo at the ruleset, sure; or else the first.</summary>
    private TrueSkill TrueSkillOf(GameSnapshot snapshot, ImmutableDictionary<SeatId, Standing> rated, SeatId seat) =>
        rated.TryGetValue(seat, out Standing? standing)
            ? standing.TrueSkill
            : snapshot.Record.Controllers[seat.Value] is BotSeat bot
                ? TrueSkill.FromElo(this.BotRatingOf(bot.BotId, snapshot.Rules.Id), TrueSkill.BotDeviation)
                : TrueSkill.First;

    private double BotRatingOf(string bot, string ruleset) => this.BotRatingAt(bot, ruleset) ?? Standing.FirstElo;

    /// <summary>The bot's rating at the ruleset, if it is rated there.</summary>
    private int? BotRatingAt(string bot, string ruleset) =>
        this._bots.Bots
            .Where(profile => profile.Id == bot && profile.Ratings.ContainsKey(ruleset))
            .Select(profile => (int?)profile.Ratings[ruleset])
            .FirstOrDefault();

    /// <summary>
    /// Where the player at <paramref name="seat"/> stands, the game over: their Elo as it was, unless the game
    /// <paramref name="isRated"/>. Their winning streaks go on (Stated, 2026-11-12): over every game; over the games
    /// that count toward Elo alone, if this one does; and over the games against people alone, if every seat they
    /// played against was a person's; each with the mean rating of the opposing teams.
    /// </summary>
    private static Standing After(
        GameSnapshot snapshot,
        GameOutcome outcome,
        ImmutableDictionary<int, double> teams,
        SeatId seat,
        Standing before,
        bool isRated
    )
    {
        GameState state = snapshot.State;
        int team = state.Teams.TeamOf(seat);
        ImmutableList<double> opponents = [.. teams.Where(other => other.Key != team).Select(other => other.Value)];
        double expected = opponents.Average(other => 1 / (1 + Math.Pow(10, (other - teams[team]) / EloSpread)));
        double opposing = opponents.Average();
        GameResult result = ResultOf(state, outcome, seat);
        return before with
        {
            Elo = isRated ? before.Elo + (K * (((double)result / 2) - expected)) : before.Elo,
            Experience = before.Experience + (result == GameResult.Won ? ExperienceOf(state, seat) : 0),
            Points = before.Points + state.EarnedBy(seat),
            Won = before.Won + Counted(result, GameResult.Won),
            Lost = before.Lost + Counted(result, GameResult.Lost),
            Drawn = before.Drawn + Counted(result, GameResult.Drawn),
            WinningStreak = before.WinningStreak.After(result, opposing),
            RatedStreak = isRated ? before.RatedStreak.After(result, opposing) : before.RatedStreak,
            PeopleStreak = IsAgainstOnly(snapshot, seat, IsPerson)
                ? before.PeopleStreak.After(result, opposing)
                : before.PeopleStreak,
        };
    }

    /// <summary>
    /// The experience the seat gains for its team's win (Stated, 2026-11-12; the user's report that a stronger ally
    /// gave more): its own points earned, and as much again times its share of its team's, so that carrying a
    /// weak ally to a win gains more than being carried by a strong one. A seat with no ally has the whole share,
    /// twice its points, as before; a seat that earned nothing, or less, gains nothing.
    /// </summary>
    private static int ExperienceOf(GameState state, SeatId seat)
    {
        int own = Math.Max(0, state.EarnedBy(seat));
        int team = state.Scores.Keys
            .Where(other => state.Teams.AreAllied(other, seat))
            .Sum(other => Math.Max(0, state.EarnedBy(other)));
        return own + (own == 0 ? 0 : own * own / team);
    }

    /// <summary>How the game ended for the seat: drawn, if no one won; else won, if its team did, or lost.</summary>
    private static GameResult ResultOf(GameState state, GameOutcome outcome, SeatId seat) =>
        outcome.Winners.IsEmpty
            ? GameResult.Drawn
            : outcome.Winners.Any(winner => state.Teams.AreAllied(winner, seat))
                ? GameResult.Won
                : GameResult.Lost;
}
