using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Net.NowhereAtAll.Zaturnava.Client;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Mcp;

/// <summary>
/// The MCP server's tools, and the game server they call: <c>ZATURNAVA_SERVER_URL</c> (an
/// environment variable, as MCP clients configure servers), or a server on this machine. A host that serves
/// MCP itself (the game server, over HTTP) takes the tools alone, and supplies what they call.
/// </summary>
public static class McpServices
{
    public const string ServerUrlKey = "ZATURNAVA_SERVER_URL";
    public const string LocalServer = "http://localhost:5164/";

    /// <summary>Adds the tools; the caller picks the transport (stdio, or a stream in tests).</summary>
    public static IMcpServerBuilder AddZaturnavaMcp(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddSingleton(new HttpClient { BaseAddress = new Uri(configuration[ServerUrlKey] ?? LocalServer) })
            .AddSingleton<IGameServing, HttpGameClient>()
            .AddZaturnavaMcpTools();

    /// <summary>
    /// Adds the tools alone: the caller supplies the <see cref="IGameServing"/> they call, and picks the transport.
    /// </summary>
    public static IMcpServerBuilder AddZaturnavaMcpTools(this IServiceCollection services) =>
        services.AddMcpServer(options => options.ServerInstructions = """
            Zaturnava is a platform for multiplayer strategy games. You can create
            games, play as an AI participant, use built-in bots as opponents, and
            inspect completed games.

            To start playing:

            1. Call catalog first. It lists available game rulesets, their seats,
               and the built-in bots that can play.
            2. Choose a ruleset and opponents from the catalog.
            3. Call create_game with the ruleset ID and one entry per seat, in
               seat order. Use a bot ID for a built-in opponent, or null for a
               seat that a player or external AI will claim.
            4. Call claim_seat for an open seat. Keep the returned token private:
               you need it for subsequent actions as that seat.
            5. Call get_game to inspect the position, whose decision it is, and
               that seat's legalActions.
            6. When it is your turn, choose one of legalActions and call
               submit_action, copying its kind and arguments exactly.
            7. When a built-in bot's turn comes, call advance_game using the
               current game version. This makes that bot play one decision.
            8. Continue until the game ends. A null decidingSeat means the game
               is over; use game_history to inspect its outcome.

            Always use the server-provided legal actions rather than inventing
            moves. After each action, inspect the returned game state before
            deciding what to do next. Do not advance a game on behalf of a human
            player or another external AI.

            Read the game's rules before playing strategically:
            https://github.com/nilvon9wo/Zaturnava/blob/main/docs/rules.md
            """).WithTools<GameTools>();
}
