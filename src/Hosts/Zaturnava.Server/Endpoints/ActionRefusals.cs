using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;

namespace Net.NowhereAtAll.Zaturnava.Server.Endpoints;

/// <summary>
/// Why an action sent was refused, for a client (issue 769), and the refusal logged, for whoever looks into how a bot
/// plays (issue 770): the game, the seat, the action's kind, why, the game's version and the client's, and whether it
/// came by MCP or by HTTP. Never the token, nor anything else the client sent.
/// </summary>
internal static partial class ActionRefusals
{
    /// <summary>What the client was told it may log as, by MCP or not.</summary>
    public const string Mcp = "mcp";

    public const string Http = "http";

    /// <summary>
    /// Why <paramref name="refused"/> refused an action: stale, if the client chose it in a version of the game other
    /// than <paramref name="version"/>, the one it was refused in; otherwise as the refusal says. Malformed, or taken
    /// already (a retry, always chosen in an older version), whatever the version. None, if it is no refusal of the
    /// action, as a game not found is not.
    /// </summary>
    public static string? ReasonOf(Exception refused, int? chosenIn, int version) =>
        (refused, chosenIn is null || chosenIn == version) switch
        {
            (MalformedActionException or ArgumentException, _) => ActionRefusalReasons.Malformed,
            (ActionAlreadyTakenException, _) => ActionRefusalReasons.AlreadyTaken,
            (IllegalActionException or NotYourTurnException or PausedForFaceOffException, false) =>
                ActionRefusalReasons.Stale,
            (IllegalActionException, _) => ActionRefusalReasons.NotLegal,
            (NotYourTurnException, _) => ActionRefusalReasons.NotYourTurn,
            (PausedForFaceOffException, _) => ActionRefusalReasons.Paused,
            _ => null,
        };

    /// <summary>Whether <paramref name="refused"/> refuses the action sent, rather than the request.</summary>
    public static bool IsOfAction(Exception refused) => ReasonOf(refused, null, 0) is not null;

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Action refused: game {GameId}, seat {Seat}, {Kind}, {Reason}, at version {Version} (chosen in "
            + "{ChosenIn}), by {Interface}: {Detail}"
    )]
    public static partial void LogRefused(
        ILogger logger,
        string gameId,
        string? seat,
        string kind,
        string reason,
        int version,
        int? chosenIn,
        string @interface,
        string detail
    );
}
