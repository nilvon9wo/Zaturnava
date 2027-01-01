using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Server.Endpoints;

/// <summary>
/// What has happened in a game, told for people (<see cref="GameTelling"/>): the log saved with the game, with what
/// has happened since it was read told after it, never the game replayed.
/// </summary>
internal static class GameLog
{
    /// <summary>How many of the latest events a view carries, besides every highlight before them.</summary>
    public const int Length = GameTelling.Length;

    /// <summary>What each kind of restriction limits, for people: "where it goes", "how it moves".</summary>
    public static ImmutableDictionary<LiftKind, string> LimitOf => GameTelling.LimitOf;

    /// <summary>The latest events, and every highlight before them.</summary>
    public static ImmutableList<EventDto> LatestOf(GameSnapshot snapshot) =>
    [
        .. GameTelling.Told(snapshot.Rules, snapshot.Told, snapshot.Events).Lines.Select(line => new EventDto(
            line.Number,
            line.Kind,
            line.Seat,
            line.Text,
            line.From,
            line.To,
            line.Owner,
            line.IsLeader,
            line.IsOver
        )),
    ];

    /// <summary>What the ruleset's leaders are called (<see cref="GameTelling.LeaderOf"/>).</summary>
    public static string LeaderOf(IRulesApplying rules) => GameTelling.LeaderOf(rules);

    /// <summary>"Black and Green won: only one team has pieces left.", or "The game is drawn: ...".</summary>
    public static string Story(IRulesApplying rules, GameOutcome outcome) => GameTelling.Story(rules, outcome);
}
