namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A signed-in player's report that something at a game may be going wrong (<see cref="GameRoutes.BugReports"/>): what
/// they say (<paramref name="Description"/>), at most <see cref="MaximumLength"/> characters, and what their page
/// showed: the game's version it last had (<see cref="ViewVersion"/>), the cell selected (<see cref="SelectedCell"/>)
/// and the piece whose card was open (<see cref="InspectedPiece"/>), each none if none. The server keeps the game as it
/// stands beside them.
/// </summary>
public sealed record ReportBugRequest(string Description)
{
    public const int MaximumLength = 2000;

    /// <summary>
    /// The game a report sent from the lobby names, of no game at all (the user's report of 2026-11-29, #441): kept
    /// with what the player says alone.
    /// </summary>
    public const string Lobby = "lobby";

    public int? ViewVersion { get; init; }

    public int? SelectedCell { get; init; }

    public int? InspectedPiece { get; init; }
}
