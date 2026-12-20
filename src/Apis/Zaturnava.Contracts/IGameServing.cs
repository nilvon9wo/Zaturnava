using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// Everything a client can ask of a game server, whatever carries the request. Every method may
/// throw <see cref="GameRequestRefusedException"/>.
/// </summary>
public interface IGameServing
{
    Task<CatalogDto> Catalog(CancellationToken cancellationToken);

    /// <summary>
    /// What the ruleset <paramref name="rulesetId"/> recommends on a board of <paramref name="board"/>'s size: its
    /// budget, the most it allows, and the starting points, as a game there is dealt. Refused, for a ruleset there is
    /// none of, or one not played at that size.
    /// </summary>
    Task<BoardBudgetDto> BoardBudget(
        [Required] string rulesetId,
        [Required] BoardSizeDto board,
        CancellationToken cancellationToken
    );

    /// <summary>A page of the games <paramref name="query"/> asks for; the newest 20, if it asks nothing.</summary>
    Task<GamePageDto> List(GameListQuery? query, CancellationToken cancellationToken);

    /// <summary>
    /// Lets go of every game started from a scenario, on a development server; refused as forbidden on any other.
    /// </summary>
    Task<ScenarioGamesRemovedDto> RemoveScenarioGames(CancellationToken cancellationToken);

    /// <summary>
    /// The signed-in players standing highest at <paramref name="game"/>, at any size, by its id
    /// (<see cref="RulesetDto.Game"/>), best first: at most 1000. Each game over counts within a minute or so.
    /// </summary>
    Task<ImmutableList<StandingDto>> Leaderboard([Required] string game, CancellationToken cancellationToken);

    /// <summary>
    /// The server's bots standing highest at <paramref name="game"/>, most games won first, then fewest lost: at
    /// most 1000.
    /// </summary>
    Task<ImmutableList<BotStandingDto>> BotLeaderboard([Required] string game, CancellationToken cancellationToken);

    Task<GameCreatedDto> Create([Required] CreateGameRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// The game as the seat <paramref name="token"/> holds sees it, if it holds one; as anyone does, else. Only a game
    /// drafted in secret differs (<see cref="GameViewDto.IsDraftSecret"/>).
    /// </summary>
    Task<GameViewDto> Get([Required] string gameId, string? token, CancellationToken cancellationToken);

    /// <summary>
    /// The game as data to learn from: every action so far, and how it ended, if it has; while its armies are drafted
    /// in secret, only how it began (<see cref="GameViewDto.IsDraftSecret"/>).
    /// </summary>
    Task<GameHistoryDto> History([Required] string gameId, CancellationToken cancellationToken);

    /// <summary>
    /// The histories of page <paramref name="page"/> (from 1) of the finished games the server keeps,
    /// <paramref name="pageSize"/> to a page (at most 100), the newest change first, as <c>List</c> pages them over.
    /// A game its rules no longer replay is left out, so a page may hold fewer; one past the last holds none.
    /// </summary>
    Task<ImmutableList<GameHistoryDto>> Histories(int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>
    /// Lets the bot whose turn it is make one decision, if the game is still at <paramref name="version"/>;
    /// otherwise, or when no bot is deciding, changes nothing. Either way, returns the game as it is then.
    /// </summary>
    /// <remarks>
    /// The game returned is as the seat <paramref name="token"/> holds sees it, if it holds one, as <c>Get</c> says.
    /// </remarks>
    Task<GameViewDto> Advance(
        [Required] string gameId,
        int version,
        string? token,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Claims an open seat; the token returned is the only way to act for it. With a signed-in player's token
    /// (<paramref name="playerToken"/>), the seat is theirs, and shows their name; without one, a guest's, shown by
    /// the <paramref name="claim"/>'s nickname, if one is given, as "Nickname (guest)". A claim that says an AI plays
    /// the seat has it shown so.
    /// </summary>
    Task<SeatClaimedDto> Claim(
        [Required] string gameId,
        int seat,
        string? playerToken,
        ClaimSeatRequest? claim,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Says anew who holds a seat already taken (<see cref="IdentifySeatRequest"/>): the player whose token
    /// <paramref name="playerToken"/> is, if one is given; else a guest, by the request's nickname, if it gives one.
    /// </summary>
    Task Identify(
        [Required] string gameId,
        int seat,
        string? playerToken,
        [Required] IdentifySeatRequest request,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Takes back the seat the player whose token <paramref name="playerToken"/> is claimed, signed in, from wherever
    /// they claimed it: the token returned holds it from now on, and the one it was held by no more. Refused for a
    /// seat they did not claim, or one their AI plays.
    /// </summary>
    Task<SeatClaimedDto> TakeBack(
        [Required] string gameId,
        int seat,
        [Required] string playerToken,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Takes the seat a bot plays over, for the rest of the game: the token returned holds it. With a signed-in
    /// player's token (<paramref name="playerToken"/>), the seat is theirs; without one, a guest's, by the
    /// <paramref name="claim"/>'s nickname, if one is given, as a claim is. Refused for a seat no bot plays, a game
    /// over, or a player who holds a seat at the game already; and for a guest, at a game only for players signed in.
    /// </summary>
    Task<SeatClaimedDto> TakeOver(
        [Required] string gameId,
        int seat,
        string? playerToken,
        ClaimSeatRequest? claim,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Has bots take the open seats of a game waiting for people, for the player whose seat <paramref name="token"/>
    /// holds, once they may (<see cref="VacancyDto"/>); the game begins, if no seat is left open.
    /// </summary>
    Task<GameViewDto> FillOpenSeats(
        [Required] string gameId,
        [Required] string token,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Has a bot take the seat of the person the game waits for, away, for the rest of the game, for the player whose
    /// seat <paramref name="token"/> holds, once they may (<see cref="AwayDto.MayReplace"/>).
    /// </summary>
    Task<GameViewDto> ReplaceAway(
        [Required] string gameId,
        [Required] string token,
        CancellationToken cancellationToken
    );

    /// <summary>Takes <paramref name="action"/> for the seat <paramref name="token"/> holds.</summary>
    Task<GameViewDto> Submit(
        [Required] string gameId,
        [Required] string token,
        [Required] ActionDto action,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// What was said at the game's table after message number <paramref name="after"/> (0 for everything) that
    /// the holder of <paramref name="token"/> may read: what was said to the table, and to their own team.
    /// Without a token, what was said to the table.
    /// </summary>
    Task<ImmutableList<ChatMessageDto>> Chat(
        [Required] string gameId,
        string? token,
        int after,
        CancellationToken cancellationToken
    );

    /// <summary>The names of the services a person may sign in with; none, if none is set up.</summary>
    Task<ImmutableList<string>> SignInProviders(CancellationToken cancellationToken);

    /// <summary>The player a player's <paramref name="token"/> stands for; none, if it stands for no one.</summary>
    Task<PlayerDto?> Me([Required] string token, CancellationToken cancellationToken);

    /// <summary>
    /// The games waiting for the player <paramref name="token"/> stands for to decide, at a seat they play themselves,
    /// the one that changed earliest first; none, if it stands for no one.
    /// </summary>
    Task<ImmutableList<AwaitedGameDto>?> Awaiting([Required] string token, CancellationToken cancellationToken);

    /// <summary>
    /// Names the player <paramref name="token"/> stands for anew (<see cref="RenameRequest"/>); none, if it stands for
    /// no one.
    /// </summary>
    Task<PlayerDto?> Rename([Required] string token, [Required] string name, CancellationToken cancellationToken);

    /// <summary>
    /// Keeps one of the page's settings for the player <paramref name="token"/> stands for
    /// (<see cref="PreferRequest"/>); none, if it stands for no one.
    /// </summary>
    Task<PlayerDto?> Prefer(
        [Required] string token,
        [Required] PreferRequest request,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Says what the profile of the player <paramref name="token"/> stands for shows anyone
    /// (<see cref="DescribeRequest"/>); none, if it stands for no one.
    /// </summary>
    Task<PlayerDto?> Describe(
        [Required] string token,
        [Required] DescribeRequest request,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// A one-time code for the player <paramref name="token"/> stands for to link another service with
    /// (<see cref="LinkCodeDto"/>); none, if it stands for no one.
    /// </summary>
    Task<string?> LinkCode([Required] string token, CancellationToken cancellationToken);

    /// <summary>
    /// Lets the player <paramref name="token"/> stands for sign in with <paramref name="provider"/> no more; none, if
    /// it stands for no one. Refused, if it is the only service they may sign in with.
    /// </summary>
    Task<PlayerDto?> Unlink([Required] string token, [Required] string provider, CancellationToken cancellationToken);

    /// <summary>
    /// A new token for an AI to play for the player <paramref name="token"/> stands for (<see cref="AiTokenDto"/>);
    /// none, if it stands for no one.
    /// </summary>
    Task<string?> AiToken([Required] string token, CancellationToken cancellationToken);

    /// <summary>
    /// The outside bots the player <paramref name="token"/> stands for has registered, by name
    /// (<see cref="OutsideBotDto"/>); none, if it stands for no one.
    /// </summary>
    Task<ImmutableList<OutsideBotDto>?> MyBots([Required] string token, CancellationToken cancellationToken);

    /// <summary>
    /// Registers an outside bot, by <paramref name="name"/>, for the player <paramref name="token"/> stands for, with
    /// its token; none, if it stands for no one. Refused, if someone goes by the name, or the player has the most.
    /// </summary>
    Task<OutsideBotDto?> RegisterBot(
        [Required] string token,
        [Required] string name,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Another token for the player's outside bot <paramref name="botId"/>; none, if <paramref name="token"/> stands
    /// for no one, or the bot is not theirs.
    /// </summary>
    Task<string?> BotToken([Required] string token, [Required] string botId, CancellationToken cancellationToken);

    /// <summary>Forgets the player's outside bot; whether there was one of theirs to forget.</summary>
    Task<bool> RemoveBot([Required] string token, [Required] string botId, CancellationToken cancellationToken);

    /// <summary>
    /// The outside bots waiting for invitations now, by name (<see cref="WaitingBotDto"/>), for a new game to name.
    /// </summary>
    Task<ImmutableList<WaitingBotDto>> WaitingBots(CancellationToken cancellationToken);

    /// <summary>The player's profile, as anyone may see it; none, if no such player is known.</summary>
    Task<ProfileDto?> Profile([Required] string playerId, CancellationToken cancellationToken);

    /// <summary>Signs out: the player's <paramref name="token"/> stands for no one from now on.</summary>
    Task SignOut([Required] string token, CancellationToken cancellationToken);

    /// <summary>
    /// Takes <paramref name="alias"/> for a guest's visit, or the first like it that is free ("Ada 2"), held by
    /// <paramref name="token"/>, if the guest holds one already, which it lets go; else by a new token.
    /// </summary>
    Task<GuestAliasDto> TakeAlias(string? alias, string? token, CancellationToken cancellationToken);

    /// <summary>The alias <paramref name="token"/> holds, renewed; none, if it has lapsed.</summary>
    Task<GuestAliasDto?> MyAlias([Required] string token, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the account the player's <paramref name="token"/> stands for: their name, sign-ins and sessions.
    /// Whether there was one to delete.
    /// </summary>
    Task<bool> DeleteMe([Required] string token, CancellationToken cancellationToken);

    /// <summary>
    /// Reports, as the player <paramref name="token"/> stands for, that something at the game may be going wrong; the
    /// report kept, by its id; none, if the token stands for no one.
    /// </summary>
    Task<BugReportedDto?> ReportBug(
        [Required] string gameId,
        [Required] string token,
        [Required] ReportBugRequest request,
        CancellationToken cancellationToken
    );

    /// <summary>Says something at the game's table, as the seat <paramref name="token"/> holds.</summary>
    Task<ChatMessageDto> Say(
        [Required] string gameId,
        [Required] string token,
        [Required] SayRequest request,
        CancellationToken cancellationToken
    );
}
