using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Net.NowhereAtAll.Zaturnava.Application.Chat;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Reports;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Server.Composition;

namespace Net.NowhereAtAll.Zaturnava.Server.Endpoints;

/// <summary>
/// The routes of <see cref="GameRoutes"/>, each one call of the <see cref="GameService"/> between
/// translations to and from the contracts. A refusal is thrown, and answered by
/// <see cref="RefusalHandler"/>.
/// </summary>
internal static class GameEndpoints
{
    private const string GameRoute = GameRoutes.Games + "/{gameId}";

    public static IEndpointRouteBuilder MapGames(this IEndpointRouteBuilder routes)
    {
        _ = routes.MapGet(GameRoutes.Catalog, Catalog);
        _ = routes.MapGet(GameRoutes.Rulesets + "/{rulesetId}/" + GameRoutes.BudgetSegment, BoardBudget);
        _ = routes.MapGet(GameRoutes.Games, List);
        _ = routes.MapDelete(GameRoutes.ScenarioGames, RemoveScenarioGames);
        _ = routes.MapGet(GameRoutes.Leaderboards + "/{game}", Leaderboard);
        _ = routes.MapGet(GameRoutes.Leaderboards + "/{game}/" + GameRoutes.BotsSegment, BotLeaderboard);
        _ = routes.MapPost(GameRoutes.Games, Create).RequireRateLimiting(RequestLimits.NewGames);
        _ = routes.MapGet(GameRoute, Get);
        _ = routes.MapGet(GameRoute + "/history", History);
        _ = routes.MapGet(GameRoutes.Histories, Histories);
        _ = routes.MapPost(GameRoute + "/seats/{seat:int}", Claim);
        _ = routes.MapPut(GameRoute + "/seats/{seat:int}", Identify);
        _ = routes.MapPost(GameRoute + "/seats/{seat:int}/take-back", TakeBack);
        _ = routes.MapPost(GameRoute + "/seats/{seat:int}/take-over", TakeOver);
        _ = routes.MapPost(GameRoute + "/actions", Submit);
        _ = routes.MapPost(GameRoute + "/advance", Advance);
        _ = routes.MapPost(GameRoute + "/fill", Fill);
        _ = routes.MapPost(GameRoute + "/replace", Replace);
        _ = routes.MapGet(GameRoute + "/chat", Chat);
        _ = routes.MapPost(GameRoute + "/chat", Say);
        _ = routes.MapPost(GameRoute + "/bug-reports", ReportBug);
        _ = routes.MapGet(GameRoutes.BugReport("{id}"), ReadBugReport);
        _ = routes.MapGet(GameRoutes.AllBugReports, ReadBugReports);
        return routes;
    }

    /// <summary>
    /// A bug report kept, by its id, for whoever looks into it; not found, if there is none. Who sent it is left out.
    /// </summary>
    private static async Task<Results<Ok<BugReportDto>, NotFound>> ReadBugReport(
        string id,
        BugReportService reports,
        CancellationToken cancellationToken
    ) =>
        await reports.Find(id, cancellationToken) is { } report
            ? TypedResults.Ok(DtoOf(report))
            : TypedResults.NotFound();

    /// <summary>
    /// Every bug report kept, the earliest first, as the workflow that posts them as GitHub issues reads them (the
    /// user's request of 2026-12-02). Who sent each is left out.
    /// </summary>
    private static async Task<ImmutableList<BugReportDto>> ReadBugReports(
        BugReportService reports,
        CancellationToken cancellationToken
    ) => [.. (await reports.All(cancellationToken)).Select(DtoOf)];

    /// <summary>The report as told: all but who sent it.</summary>
    private static BugReportDto DtoOf(BugReport report) =>
        new(
            report.Id,
            report.Game.Value,
            report.RulesetId,
            report.Version,
            report.Actions,
            report.Description,
            report.At
        )
        {
            Deciding = NumberOf(report.Deciding),
            IsOver = report.IsOver,
            Seat = NumberOf(report.Seat),
            ViewVersion = report.Seen.ViewVersion,
            SelectedCell = report.Seen.SelectedCell,
            InspectedPiece = report.Seen.InspectedPiece,
        };

    /// <summary>The seat's number, if there is one.</summary>
    private static int? NumberOf(SeatId? seat) => seat?.Value;

    /// <summary>
    /// A bug report from the player the token stands for, kept with the game as it stands; unauthorized, for anyone
    /// not signed in (playtest 2026-11-19, T4).
    /// </summary>
    private static async Task<Results<Ok<BugReportedDto>, UnauthorizedHttpResult>> ReportBug(
        string gameId,
        ReportBugRequest reporting,
        HttpRequest request,
        PlayerService players,
        BugReportService reports,
        CancellationToken cancellationToken
    )
    {
        if (
            SeatToken.OrNull(request) is not { } token
            || await players.Find(token, cancellationToken) is not { } player
        )
        {
            return TypedResults.Unauthorized();
        }

        BugReport report = await reports.Report(
            new GameId(gameId),
            player.Id,
            reporting.Description,
            new BugReportSeen(reporting.ViewVersion, reporting.SelectedCell, reporting.InspectedPiece),
            cancellationToken
        );
        return TypedResults.Ok(new BugReportedDto(report.Id));
    }

    /// <summary>
    /// Lets go of every game started from a scenario, on a development server; forbidden on any other (the user's
    /// request of 2026-11-19).
    /// </summary>
    private static async Task<ScenarioGamesRemovedDto> RemoveScenarioGames(
        GameService games,
        CancellationToken cancellationToken
    ) =>
        new(await games.RemoveScenarioGames(cancellationToken));

    private static CatalogDto Catalog(GameService games) =>
        GameViews.CatalogOf(games.Rulesets, games.Bots, games.Scenarios);

    /// <summary>
    /// What the ruleset recommends on a board of the size asked (<see cref="BoardBudgetDto"/>), as a game there is
    /// dealt; refused, for a size outside the contract's (<see cref="BoardSizeDto"/>), before any ruleset is sized to
    /// it, a ruleset there is none of, or a size it is not played at.
    /// </summary>
    /// <exception cref="InvalidGameSetupException">The size is outside the contract's.</exception>
    private static BoardBudgetDto BoardBudget(string rulesetId, [AsParameters] BoardSizeDto board, GameService games)
    {
        if (!Validator.TryValidateObject(board, new ValidationContext(board), null, validateAllProperties: true))
        {
            throw new InvalidGameSetupException("A board's sides and its kingdoms' are from 1 to 26 cells.");
        }

        IRulesApplying sized = games.SizedRuleset(
            rulesetId,
            new BoardSize(board.Width, board.Height, board.KingdomWidth, board.KingdomDepth)
        );
        return new BoardBudgetDto
        {
            DraftBudget = sized.DraftBudget,
            DraftBudgetLimit = sized.DraftBudgetLimit,
            RecommendedStartingPoints = sized.RecommendedStartingPoints,
        };
    }

    /// <summary>
    /// A page of the games asked for, read as stored: none is replayed. Games asked for by who is at them are all
    /// read, to be matched by what their players are called, or by the player's id, before the page is cut.
    /// </summary>
    private static async Task<GamePageDto> List(
        [AsParameters] GameListQuery asked,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        GameQuery query = new GameQuery(
            asked.Ruleset,
            asked.Open,
            asked.PeopleOnly,
            asked.Over,
            asked.Page ?? 1,
            asked.PageSize ?? GameQuery.DefaultPageSize,
            asked.Game,
            asked.Preview,
            asked.Code?.Trim().ToLowerInvariant(),
            asked.Scenario
        ).Bounded();
        ImmutableList<string> wanted = PlayerPatterns.Of(asked.Players);
        GamePage page = wanted.IsEmpty && asked.Player is null
            ? await games.Page(query, cancellationToken)
            : await Matching(query, wanted, asked.Player, games, players, cancellationToken);
        ImmutableDictionary<HumanSeat, string> names = await players.NamesOf(
            page.Games.SelectMany(game => game.Controllers),
            cancellationToken
        );
        ImmutableDictionary<string, IRulesApplying> rulesets = games.Rulesets.ToImmutableDictionary(rules => rules.Id);
        return new GamePageDto(
            [.. page.Games.Select(game => GameViews.SummaryOf(game, rulesets[game.RulesetId], names))],
            page.Total,
            query.Page,
            query.PageSize
        );
    }

    /// <summary>
    /// The players standing highest at the game, each in their place, their Elo rounded: as last read, if within a
    /// minute, with the games abandoned as last counted in the background (<see cref="StandingCache"/>). People and
    /// outside bots are each placed among their own kind, people first.
    /// </summary>
    private static Task<ImmutableList<StandingDto>> Leaderboard(
        string game,
        StandingService standings,
        StandingCache cache,
        CancellationToken cancellationToken
    ) =>
        cache.Of(
            "people/" + game,
            async () =>
            {
                ImmutableList<Leader> leaders =
                    await standings.Leaders(game, cache.AbandonedAt(game), cancellationToken);
                return (ImmutableList<StandingDto>)
                [
                    .. leaders.Where(leader => leader.Owner is null).Select(ToStandingDto),
                    .. leaders.Where(leader => leader.Owner is not null).Select(ToStandingDto),
                ];
            }
        );

    /// <summary>The server's bots standing highest at the game, each in its place: as last counted, if fresh.</summary>
    private static Task<ImmutableList<BotStandingDto>> BotLeaderboard(
        string game,
        StandingService standings,
        StandingCache cache,
        CancellationToken cancellationToken
    ) => cache.Of("bots/" + game, () => BotStandings(game, standings, cancellationToken));

    private static async Task<ImmutableList<BotStandingDto>> BotStandings(
        string game,
        StandingService standings,
        CancellationToken cancellationToken
    ) =>
    [
        .. (await standings.BotLeaders(game, cancellationToken)).Select((leader, index) =>
        {
            // as people's games against it take it (StandingService): its Elo, sure (the user's report of 2026-11-20)
            TrueSkill trueSkill = TrueSkill.FromElo(leader.Elo, TrueSkill.BotDeviation);
            return new BotStandingDto(
                index + 1,
                leader.Name,
                leader.Standing.Points,
                leader.Standing.Won,
                leader.Standing.Lost,
                leader.Standing.Drawn
            )
            {
                WonAgainstPeople = leader.Standing.WonAgainstPeople,
                LostAgainstPeople = leader.Standing.LostAgainstPeople,
                DrawnAgainstPeople = leader.Standing.DrawnAgainstPeople,
                BotId = leader.Standing.BotId,
                Elo = (int)Math.Round(leader.Elo, MidpointRounding.AwayFromZero),
                Glicko = (int)Math.Round(leader.Elo, MidpointRounding.AwayFromZero),
                GlickoDeviation = (int)Glicko.BotDeviation,
                TrueSkill = Math.Round(trueSkill.Conservative, 1, MidpointRounding.AwayFromZero),
                TrueSkillMean = Math.Round(trueSkill.Mean, 1, MidpointRounding.AwayFromZero),
                TrueSkillDeviation = trueSkill.Deviation,
                UsesAi = leader.UsesAi,
            };
        }),
    ];

    /// <summary>A player in their place on a leaderboard, their Elo rounded.</summary>
    private static StandingDto ToStandingDto(Leader leader, int index) =>
        new(
            index + 1,
            leader.Name,
            (int)Math.Round(leader.Standing.Elo, MidpointRounding.AwayFromZero),
            leader.Standing.Experience,
            leader.Standing.Won,
            leader.Standing.Lost,
            leader.Standing.Drawn,
            leader.Abandoned
        )
        {
            Points = leader.Standing.Points,
            Glicko = (int)Math.Round(leader.Standing.Glicko.Rating, MidpointRounding.AwayFromZero),
            GlickoDeviation = (int)Math.Round(leader.Standing.Glicko.Deviation, MidpointRounding.AwayFromZero),
            TrueSkill = Math.Round(leader.Standing.TrueSkill.Conservative, 1, MidpointRounding.AwayFromZero),
            TrueSkillMean = Math.Round(leader.Standing.TrueSkill.Mean, 1, MidpointRounding.AwayFromZero),
            TrueSkillDeviation = Math.Round(leader.Standing.TrueSkill.Deviation, 1, MidpointRounding.AwayFromZero),
            PlayerId = leader.Standing.Player.Value,
            Streak = ToStreakDto(leader.Standing.WinningStreak),
            RatedStreak = ToStreakDto(leader.Standing.RatedStreak),
            PeopleStreak = ToStreakDto(leader.Standing.PeopleStreak),
            Owner = leader.Owner,
            IsConfirmed = leader.Owner is null || leader.Standing.IsConfirmed,
        };

    /// <summary>A winning streak, the mean opposing Elo rounded.</summary>
    private static StreakDto ToStreakDto(Streak streak) =>
        new(
            streak.Wins,
            streak.MeanOpponentElo is { } mean ? (int)Math.Round(mean, MidpointRounding.AwayFromZero) : null
        );

    /// <summary>
    /// The page asked for of the games everyone <paramref name="wanted"/> is at, and <paramref name="player"/> too, if
    /// asked: at a seat they claimed signed in.
    /// </summary>
    private static async Task<GamePage> Matching(
        GameQuery query,
        ImmutableList<string> wanted,
        string? player,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<GameListing> all = await games.All(query, cancellationToken);
        ImmutableDictionary<HumanSeat, string> names =
            await players.NamesOf(all.SelectMany(game => game.Controllers), cancellationToken);
        ImmutableList<GameListing> matching =
        [
            .. all.Where(game =>
                PlayerPatterns.AreAllAt(wanted, game, names, games.Bots) && IsAt(player, game)
            ),
        ];
        return new GamePage([.. matching.Skip(query.Skipped).Take(query.PageSize)], matching.Count);
    }

    /// <summary>Whether the player, by id, claimed a seat at the game signed in; yes, if none is asked for.</summary>
    private static bool IsAt(string? player, GameListing game) =>
        player is null
        || game.Controllers.Any(seat => seat is HumanSeat { Claimant: { } claimant } && claimant.Value == player);

    /// <summary>
    /// The game as the seat <paramref name="token"/> holds sees it, if any (as anyone does, else), naming the bots and
    /// whoever holds each person's seat.
    /// </summary>
    private static async Task<GameViewDto> ViewOf(
        GameSnapshot snapshot,
        string? token,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        GameViews.ViewOf(
            snapshot,
            games.Bots,
            await players.NamesOf(snapshot.Record.Controllers, cancellationToken),
            token
        );

    private static async Task<Created<GameCreatedDto>> Create(
        CreateGameRequest request,
        GameService games,
        ChatService chat,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<SeatPlan> seats =
            [.. request.Bots.Select(bot => new SeatPlan(bot) { IsForPlayers = request.IsForPlayers })];
        Dealing dealing = new(request.AreArmiesAlike, request.ArmiesOf is { } armies ? new GameId(armies) : null)
        {
            Drafting = request.IsDrafted
                ? new DraftSettings(request.DraftBudget, request.Drafter is { } drafter ? new SeatId(drafter) : null)
                {
                    IsSecret = request is { IsDraftSecret: true, Drafter: null },
                    IsHiddenFromAllies = request.IsDraftHiddenFromAllies,
                    IsSimultaneous = request is { IsDraftSecret: true, Drafter: null },
                }
                : null,
            Board = request.Board is { } board
                ? new BoardSize(board.Width, board.Height, board.KingdomWidth, board.KingdomDepth)
                : null,
            PromotesAtSide = request.PromotesAtSide,
            Budget = request.IsDrafted ? null : request.DraftBudget,
            Surplus = new Surplus(SurplusOf(request.Surplus), request.MostStartingPoints),
            AreDiceOff = request.AreDiceOff,
            IdleRounds = request.IdleRounds,
            Opener = request.Opener,
            IsLostWithoutLeaders = request.IsLostWithoutLeaders,
            IdleSeconds = request.IdleSeconds,
            StartRows = request.StartRows,
            FaceOffPause = request.FaceOffPause,
            BotSeconds = request.BotSeconds,
            Terrain = request.TerrainMask is not 0
                ? new TerrainChoice(request.TerrainMask, request.TerrainValue)
                : null,
        };
        GameId id = await games.Create(request.RulesetId, seats, request.Scenario, dealing, cancellationToken);
        if (request.Continuing is { } previous)
        {
            chat.Continue(id, new GameId(previous));
        }

        return TypedResults.Created("/" + GameRoutes.Game(id.Value), new GameCreatedDto(id.Value));
    }

    /// <summary>
    /// How the armies use what their pieces leave, as the request names it (<see cref="CreateGameRequest.Surplus"/>);
    /// diverse, if it names none.
    /// </summary>
    /// <exception cref="InvalidGameSetupException">It names another.</exception>
    private static SurplusUse SurplusOf(string? named) =>
        named switch
        {
            null or "diverse" => SurplusUse.Diverse,
            "stronger" => SurplusUse.Stronger,
            "random" => SurplusUse.Random,
            "random-each" => SurplusUse.RandomEach,
            "surprise" => SurplusUse.Surprise,
            _ => throw new InvalidGameSetupException(
                "Points left over may be used stronger, diverse, random, random-each or surprise."
            ),
        };

    private static async Task<GameViewDto> Get(
        string gameId,
        HttpRequest request,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        GameSnapshot snapshot = await games.Get(new GameId(gameId), cancellationToken);
        return await ViewOf(snapshot, SeatToken.OrNull(request), games, players, cancellationToken);
    }

    /// <summary>The game's history; while its armies are drafted in secret, only how it began.</summary>
    private static async Task<GameHistoryDto> History(
        string gameId,
        GameService games,
        CancellationToken cancellationToken
    )
    {
        GameSnapshot snapshot = await games.Get(new GameId(gameId), cancellationToken);
        GameHistoryDto history = GameViews.HistoryOf(GameHistory.Of(snapshot));
        return GameViews.IsDraftingInSecret(snapshot)
            ? history with { Actions = [.. history.Actions.Take(1)] }
            : history;
    }

    /// <summary>
    /// The histories of a page of the finished games, as <c>api/games?over=true</c> pages them (the first 20, if no
    /// page is asked for): a game its rules no longer replay left out, so a page may hold fewer.
    /// </summary>
    private static async Task<ImmutableList<GameHistoryDto>> Histories(
        int? page,
        int? pageSize,
        GameService games,
        CancellationToken cancellationToken
    )
    {
        GameQuery query = new GameQuery(
            Page: page ?? 1,
            PageSize: pageSize ?? GameQuery.DefaultPageSize
        ).Bounded();
        ImmutableList<GameSnapshot> finished = await games.Finished(query, cancellationToken);
        return [.. finished.Select(snapshot => GameViews.HistoryOf(GameHistory.Of(snapshot)))];
    }

    private static async Task<GameViewDto> Advance(
        string gameId,
        AdvanceRequest advance,
        HttpRequest request,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        GameSnapshot snapshot = await games.Advance(new GameId(gameId), advance.Version, cancellationToken);
        return await ViewOf(snapshot, SeatToken.OrNull(request), games, players, cancellationToken);
    }

    /// <summary>Has bots take the open seats, for whoever holds the request token's seat, when they may.</summary>
    private static async Task<GameViewDto> Fill(
        string gameId,
        HttpRequest request,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        GameId id = new(gameId);
        string token = SeatToken.From(request, id);
        GameSnapshot snapshot = await games.FillOpenSeats(id, token, cancellationToken);
        return await ViewOf(snapshot, token, games, players, cancellationToken);
    }

    /// <summary>Has a bot take the seat of one away, for whoever holds the request token's seat, if they may.</summary>
    private static async Task<GameViewDto> Replace(
        string gameId,
        HttpRequest request,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        GameId id = new(gameId);
        string token = SeatToken.From(request, id);
        GameSnapshot snapshot = await games.ReplaceAway(id, token, cancellationToken);
        return await ViewOf(snapshot, token, games, players, cancellationToken);
    }

    /// <summary>
    /// Claims the seat: for the player the request's token stands for, if it carries one (refused, if it stands
    /// for no one); else for a guest, by the nickname the body gives, if it gives one. An AI's token claims it as an
    /// AI's, whatever the body says.
    /// </summary>
    private static async Task<SeatClaimedDto> Claim(
        string gameId,
        int seat,
        ClaimSeatRequest? claim,
        HttpRequest request,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        PlayerId? claimant =
            await GuestChecked(request, claim?.Nickname, claim?.AliasToken, players, cancellationToken);
        string token = await games.Claim(
            new GameId(gameId),
            new SeatId(seat),
            claimant,
            claim?.Nickname,
            claim?.IsAi == true
            || PlayerService.IsAiToken(SeatToken.OrNull(request))
            || PlayerService.IsBotToken(SeatToken.OrNull(request)),
            cancellationToken
        );
        return new SeatClaimedDto(token);
    }

    /// <summary>
    /// Says anew who holds the seat the body's token holds: the player the request's token stands for, if it carries
    /// one (refused, if it stands for no one); else a guest, by the nickname the body gives, if it gives one.
    /// </summary>
    private static async Task<NoContent> Identify(
        string gameId,
        int seat,
        IdentifySeatRequest identify,
        HttpRequest request,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        PlayerId? claimant =
            await GuestChecked(request, identify.Nickname, identify.AliasToken, players, cancellationToken);
        await games.Identify(
            new GameId(gameId),
            new SeatId(seat),
            identify.Token,
            claimant,
            identify.Nickname,
            cancellationToken
        );
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Hands the player the request's token stands for a new token for the seat they claimed: refused, if it carries
    /// none, or stands for no one.
    /// </summary>
    private static async Task<SeatClaimedDto> TakeBack(
        string gameId,
        int seat,
        HttpRequest request,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        PlayerId player = await ClaimantOf(request, players, cancellationToken) ?? throw new UnknownPlayerException();
        string token = await games.TakeBack(new GameId(gameId), new SeatId(seat), player, cancellationToken);
        return new SeatClaimedDto(token);
    }

    /// <summary>
    /// Hands the seat a bot plays, and a token to hold it by, as a claim does: to the player the request's token
    /// stands for, if it carries one (refused, if it stands for no one); else to a guest, by the nickname the body
    /// gives, if it gives one.
    /// </summary>
    private static async Task<SeatClaimedDto> TakeOver(
        string gameId,
        int seat,
        ClaimSeatRequest? claim,
        HttpRequest request,
        GameService games,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        PlayerId? claimant =
            await GuestChecked(request, claim?.Nickname, claim?.AliasToken, players, cancellationToken);
        string token = await games.TakeOver(
            new GameId(gameId),
            new SeatId(seat),
            claimant,
            claim?.Nickname,
            cancellationToken
        );
        return new SeatClaimedDto(token);
    }

    /// <summary>
    /// The player the request's token stands for, as <see cref="ClaimantOf"/>; or, if it carries none, none, once
    /// the guest is seen to be free to go by <paramref name="nickname"/> (<see cref="PlayerService.CheckGuestName"/>).
    /// </summary>
    private static async Task<PlayerId?> GuestChecked(
        HttpRequest request,
        string? nickname,
        string? aliasToken,
        PlayerService players,
        CancellationToken cancellationToken
    )
    {
        PlayerId? claimant = await ClaimantOf(request, players, cancellationToken);
        if (claimant is null)
        {
            await players.CheckGuestName(nickname, aliasToken, cancellationToken);
        }

        return claimant;
    }

    /// <summary>The player the request's token stands for, if it carries one; refused, if it is no one's.</summary>
    private static async Task<PlayerId?> ClaimantOf(
        HttpRequest request,
        PlayerService players,
        CancellationToken cancellationToken
    ) =>
        SeatToken.OrNull(request) is { } playerToken
            ? (await players.Find(playerToken, cancellationToken) ?? throw new UnknownPlayerException()).Id
            : null;

    private static async Task<GameViewDto> Submit(
        string gameId,
        ActionDto action,
        HttpRequest request,
        GameService games,
        PlayerService players,
        SelfPass pass,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        GameId id = new(gameId);
        ActionDescriptor descriptor = new(action.Kind, action.Arguments);
        string token = SeatToken.From(request, id);
        GameSnapshot snapshot;
        try
        {
            snapshot = await games.Submit(id, token, descriptor, action.Faked, cancellationToken);
        }
        catch (Exception refused) when (ActionRefusals.IsOfAction(refused))
        {
            GameSnapshot current = await games.Get(id, cancellationToken);
            GameViewDto now = await ViewOf(current, token, games, players, cancellationToken);
            string reason = ActionRefusals.ReasonOf(refused, action.Version, now.Version)!;
            ILogger logger = logs.CreateLogger(typeof(ActionRefusals));
            string? seat = action.Arguments.GetValueOrDefault(ActionArguments.Actor);
            string via = pass.IsCarriedBy(request) ? ActionRefusals.Mcp : ActionRefusals.Http;
            ActionRefusals.LogRefused(
                logger,
                gameId,
                seat,
                action.Kind,
                reason,
                now.Version,
                action.Version,
                via,
                refused.Message
            );
            throw new ActionRefusedException(refused, reason, now.Version, now.LegalActions);
        }

        return await ViewOf(snapshot, token, games, players, cancellationToken);
    }

    private static async Task<ImmutableList<ChatMessageDto>> Chat(
        string gameId,
        int? after,
        HttpRequest request,
        ChatService chat,
        CancellationToken cancellationToken
    )
    {
        ImmutableList<ChatMessage> said =
            await chat.Read(new GameId(gameId), SeatToken.OrNull(request), after ?? 0, cancellationToken);
        return [.. said.Select(ChatViews.MessageOf)];
    }

    private static async Task<ChatMessageDto> Say(
        string gameId,
        SayRequest say,
        HttpRequest request,
        ChatService chat,
        CancellationToken cancellationToken
    )
    {
        GameId id = new(gameId);
        string token = SeatToken.From(request, id);
        ChatMessage message =
            await chat.Say(id, token, ChatViews.ChannelOf(say.Channel), say.Text, cancellationToken);
        return ChatViews.MessageOf(message);
    }
}
