using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A ruleset a game can be created with, how many seats it has, and what it calls each; and which game it plays, at
/// which size, as one game may be played at several sizes, each its own ruleset.
/// </summary>
public sealed record RulesetDto(string Id, string Name, int SeatCount)
{
    /// <summary>The game's id, whatever its size: the ruleset's own, unless it is one size of several.</summary>
    public string Game { get; init; } = string.Empty;

    /// <summary>What the game is called, whatever its size.</summary>
    public string GameName { get; init; } = string.Empty;

    /// <summary>The size the game is played at ("small"); none, for a game played at one size only.</summary>
    public string? Size { get; init; }

    /// <summary>
    /// Whether the game is a preview: playable, but not yet ready for the public, so a lobby hides it unless asked.
    /// </summary>
    public bool IsPreview { get; init; }

    /// <summary>
    /// Whether each game is dealt its armies at random as it begins, so that a game may ask for them alike, or for
    /// another game's again.
    /// </summary>
    public bool IsDealt { get; init; }

    /// <summary>
    /// Whether a game's players may draft their own armies (<see cref="CreateGameRequest.IsDrafted"/>).
    /// </summary>
    public bool IsDraftable { get; init; }

    /// <summary>
    /// Whether a game's creator may have pieces promoted at the far edge promoted at the edge to their right too
    /// (<see cref="CreateGameRequest.PromotesAtSide"/>).
    /// </summary>
    public bool MayPromoteAtSide { get; init; }

    /// <summary>
    /// Whether its games roll dice, so that a game's creator may turn them off
    /// (<see cref="CreateGameRequest.AreDiceOff"/>).
    /// </summary>
    public bool HasDice { get; init; }

    /// <summary>
    /// How many rounds in a row no one may move before a game ends on points, unless its creator sets another number
    /// (<see cref="CreateGameRequest.IdleRounds"/>); null, if they may not.
    /// </summary>
    public int? IdleRounds { get; init; }

    /// <summary>
    /// How many of each army's rows are its start rows (a Western Pawn's two-cell first move is from them), unless a
    /// game's creator sets another number (<see cref="CreateGameRequest.StartRows"/>); null, if its armies have none.
    /// </summary>
    public int? StartRows { get; init; }

    /// <summary>
    /// Whether a piece may call a leader face-off (the Janggi General), so that a game's creator may have the game
    /// pause when a person first may (<see cref="CreateGameRequest.FaceOffPause"/>).
    /// </summary>
    public bool HasFaceOff { get; init; }

    /// <summary>
    /// For a game whose players may draft: what each has to spend, unless the game's creator sets another
    /// (<see cref="CreateGameRequest.DraftBudget"/>); null, for a game whose players may not.
    /// </summary>
    public int? DraftBudget { get; init; }

    /// <summary>
    /// For a game whose players may draft: the most each may have to spend, whatever its creator sets, every square of
    /// the kingdom filled with the dearest piece; on a board sized otherwise, as many times more as its kingdom has
    /// squares. Null, for a game whose players may not.
    /// </summary>
    public int? DraftBudgetLimit { get; init; }

    /// <summary>
    /// For a game whose players may draft: the price of the cheapest piece on offer, which the most an army dealt
    /// should start with as score stays below (<see cref="CreateGameRequest.MostStartingPoints"/>). Null, for a game
    /// whose players may not.
    /// </summary>
    public int? CheapestDraftable { get; init; }

    /// <summary>
    /// For a game whose creator may set its board's size (<see cref="CreateGameRequest.Board"/>): its size, unless they
    /// do, at which <see cref="DraftBudget"/> is for each army; null, for a game played at its size only. The budget
    /// grows with the kingdom, cell for cell.
    /// </summary>
    public BoardSizeDto? SizableBoard { get; init; }

    /// <summary>
    /// The board's size, for a game played at several (<see cref="Size"/>), so that a lobby may liken a board set to
    /// another size to the nearest of them; null, if it is not told.
    /// </summary>
    public BoardSizeDto? Board { get; init; }

    /// <summary>
    /// What of a dealt game's terrain its creator may choose (<see cref="CreateGameRequest.TerrainMask"/>), each axis
    /// left to chance unless they do; none, if nothing.
    /// </summary>
    public ImmutableList<TerrainAxisDto> TerrainAxes { get; init; } = [];

    public ImmutableList<string> SeatNames { get; init; } = [];

    /// <summary>Each seat's team, by number: seats of the same number are allies.</summary>
    public ImmutableList<int> SeatTeams { get; init; } = [];
}
