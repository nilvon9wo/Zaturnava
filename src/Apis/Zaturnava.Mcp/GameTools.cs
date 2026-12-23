using System.Collections.Immutable;
using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Mcp;

/// <summary>
/// What an AI can do at the game server: the same requests as any other client, each one tool. A
/// refused request becomes the tool's error, with the server's reason, so the AI can correct itself.
/// </summary>
[McpServerToolType]
public sealed class GameTools(IGameServing games)
{
    private readonly IGameServing _games = games;

    [McpServerTool(Name = "catalog", ReadOnly = true)]
    [Description("The rulesets games can be created with (and their seat counts), and the bots that can take a seat.")]
    public Task<CatalogDto> Catalog(CancellationToken cancellationToken) =>
        Explained(() => this._games.Catalog(cancellationToken));

    [McpServerTool(Name = "list_games", ReadOnly = true)]
    [Description(
        "A page of the games on the server, newest first, with the seats still open for a player to claim, and how "
        + "many games match in all. A game may be played at several sizes, each its own ruleset (see catalog)."
    )]
    public Task<GamePageDto> ListGames(
        [Description("Only games of this game, at any size, by its id (a ruleset's game in catalog); else any.")]
        string? game = null,
        [Description("Only games of this ruleset id, which is one game at one size; any, if left out.")]
        string? ruleset = null,
        [Description("true for only games waiting for players to take a seat; false for only those under way.")]
        bool? open = null,
        [Description("The page, from 1; the first, if left out. A page holds 20 games.")] int? page = null,
        CancellationToken cancellationToken = default
    ) =>
        Explained(
            () => this._games.List(new GameListQuery(ruleset, open, Page: page, Game: game), cancellationToken)
        );

    [McpServerTool(Name = "create_game")]
    [Description(
        "Creates a game. For each seat in order, give a bot's id to have it play that seat, or null to leave "
        + "the seat open for a player (you, with claim_seat)."
    )]
    public Task<GameCreatedDto> CreateGame(
        [Description("A ruleset id, from catalog.")] string rulesetId,
        [Description("One entry per seat: a bot id, or null for an open seat.")] string?[] bots,
        CancellationToken cancellationToken
    ) =>
        Explained(() => this._games.Create(new CreateGameRequest(rulesetId, [.. bots]), cancellationToken));

    [McpServerTool(Name = "claim_seat")]
    [Description(
        "Claims an open seat, for you, an AI: the seat is shown as one an AI plays. Returns the token that holds "
        + "it: keep it, as every action for the seat needs it, and the server cannot show it again. Played for a "
        + "person who signed in (their player token), the seat shows their name, as \"Name (AI)\", and you may "
        + "speak at the table; as a guest, you may only read what is said."
    )]
    public Task<SeatClaimedDto> ClaimSeat(
        [Description("The ID of the game, returned by create_game or list_games.")] string gameId,
        [Description("The seat's number, from 0.")] int seat,
        [Description(
            "A nickname to be shown by at the table, as \"Nickname (AI guest)\", or, played for a person, as "
                + "\"Nickname (Name's AI)\", telling their AIs apart; at most 20 characters."
        )]
        string? nickname,
        [Description(
            "The player token of the person you play for, if they gave you one; or, to play as an outside bot they "
                + "registered (rated apart from people), that bot's token, starting \"bot-\"; else leave it out."
        )]
        string? playerToken = null,
        CancellationToken cancellationToken = default
    ) =>
        Explained(() =>
            this._games.Claim(gameId, seat, playerToken, new ClaimSeatRequest(nickname, IsAi: true), cancellationToken)
        );

    [McpServerTool(Name = "get_game", ReadOnly = true)]
    [Description(
        "A game as it stands: the cells (with where each is drawn), the pieces and their cells, the seats and "
        + "scores, whose decision it is (decidingSeat, null once over), that seat's legal actions, the dice "
        + "it has rolled this turn and not used yet (with what each lets it move), and a log of what has "
        + "happened lately. A game played without dice (areDiceOff) never rolls: no roll is ever a legal action, "
        + "the first seat opens it, and nothing needing doubles, such as an escape, can happen. While armies are "
        + "drafted in secret (isDraftSecret), give your token to see what your "
        + "team drafted; no other team's is shown, nor an ally's if the game hides them from allies too "
        + "(isDraftHiddenFromAllies)."
    )]
    public Task<GameViewDto> GetGame(
        [Description("The ID of the game, returned by create_game or list_games.")] string gameId,
        [Description("The token claim_seat returned, or null to see the game as anyone does.")]
            string? token = null,
        CancellationToken cancellationToken = default
    ) =>
        Explained(() => this._games.Get(gameId, token, cancellationToken));

    [McpServerTool(Name = "game_history", ReadOnly = true)]
    [Description(
        "A game as data to learn from: each seat (who played it, and its score), every action taken in order "
        + "(the dice rolled among them), and how it ended (null while it goes on): the winners, the kind of "
        + "ending, and why."
    )]
    public Task<GameHistoryDto> GameHistory(
            [Description("The ID of the game, returned by create_game or list_games.")] string gameId,
            CancellationToken cancellationToken
        ) =>
        Explained(() => this._games.History(gameId, cancellationToken));

    [McpServerTool(Name = "advance_game")]
    [Description(
        "Lets the bot whose turn it is make one decision, if the game is still at the version given (from "
        + "get_game); bots only play when someone advances the game. Returns the game after it."
    )]
    public Task<GameViewDto> AdvanceGame(
        [Description("The ID of the game, returned by create_game or list_games.")] string gameId,
        [Description("The game's version, as get_game gave it.")] int version,
        [Description("The token claim_seat returned, or null to see the game after it as anyone does.")]
            string? token = null,
        CancellationToken cancellationToken = default
    ) =>
        Explained(() => this._games.Advance(gameId, version, token, cancellationToken));

    [McpServerTool(Name = "submit_action")]
    [Description(
        "Takes an action for the seat your token holds, when it is that seat's decision. Copy the kind and "
        + "arguments of one of get_game's legalActions. Returns the game after it. If it is refused, the error says "
        + "why (stale: the game moved on since the version you gave), the game's version now, and the actions you "
        + "may take now, to choose from again."
    )]
    public Task<GameViewDto> SubmitAction(
        [Description("The ID of the game, returned by create_game or list_games.")] string gameId,
        [Description("The token claim_seat returned.")] string token,
        [Description("The action's kind, as in legalActions.")] string kind,
        [Description("The action's arguments, as in legalActions.")] Dictionary<string, string> arguments,
        [Description("The game's version the action was chosen in, as get_game gave it; optional.")]
            int? version = null,
        CancellationToken cancellationToken = default
    ) =>
        Explained(
            () => this._games.Submit(
                gameId,
                token,
                new ActionDto(kind, arguments.ToImmutableSortedDictionary()) { Version = version },
                cancellationToken
            )
        );

    [McpServerTool(Name = "read_chat", ReadOnly = true)]
    [Description(
        "What was said at a game's table after message number 'after' (0 for everything): what was said to the "
        + "whole table, and, with your token, what your team said to itself."
    )]
    public Task<ImmutableList<ChatMessageDto>> ReadChat(
        [Description("The ID of the game, returned by create_game or list_games.")] string gameId,
        [Description("The token claim_seat returned, or null to read only what was said to the table.")]
            string? token,
        [Description("The number of the last message already read; 0 for everything.")] int after,
        CancellationToken cancellationToken
    ) =>
        Explained(() => this._games.Chat(gameId, token, after, cancellationToken));

    [McpServerTool(Name = "say")]
    [Description(
        "Says something at a game's table, as the seat your token holds: to the whole table, or to your team "
        + "alone. At most 500 characters."
    )]
    public Task<ChatMessageDto> Say(
        [Description("The ID of the game, returned by create_game or list_games.")] string gameId,
        [Description("The token claim_seat returned.")] string token,
        [Description("Whom to say it to: \"table\" or \"team\".")] string channel,
        [Description("What to say.")] string text,
        CancellationToken cancellationToken
    ) =>
        Explained(() => this._games.Say(gameId, token, new SayRequest(channel, text), cancellationToken));

    private static async Task<T> Explained<T>(Func<Task<T>> request)
    {
        try
        {
            return await request();
        }
        catch (GameRequestRefusedException refused)
        {
            throw new McpException(Told(refused), refused);
        }
        catch (HttpRequestException unreachable)
        {
            throw new McpException($"The game server could not be reached: {unreachable.Message}", unreachable);
        }
    }

    /// <summary>
    /// A refusal, for an AI: why, and, for an action refused, why in a word, the game's version now and the actions
    /// it may take now, each as submit_action takes it (issue 769), so that it can choose again without guessing.
    /// </summary>
    private static string Told(GameRequestRefusedException refused) =>
        string.Concat(
            refused.Reason is { } reason ? $"Refused ({refused.Refusal}, {reason})" : $"Refused ({refused.Refusal})",
            $": {refused.Message}",
            refused.Version is { } version ? $" The game is at version {version} now." : "",
            refused.LegalActions.IsEmpty
                ? ""
                : $" You may now: {string.Join("; ", refused.LegalActions.Select(Described))}."
        );

    /// <summary>An action as submit_action takes it: its kind, then its arguments: "move {actor=0, from=12}".</summary>
    private static string Described(ActionDto action) =>
        $"{action.Kind} {{{string.Join(", ", action.Arguments.Select(each => $"{each.Key}={each.Value}"))}}}";
}
