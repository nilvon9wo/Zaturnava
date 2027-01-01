using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// A game as it stands: its record, its rules, the replayed state, everything that has happened so far
/// (in order), and what may be done next - and, if the deciding seat's decision is timed, how long it
/// has left.
/// </summary>
public sealed record GameSnapshot(
    GameRecord Record,
    IRulesApplying Rules,
    GameState State,
    ImmutableList<GameEvent> Events,
    ImmutableList<GameAction> LegalActions
)
{
    /// <summary>How long the deciding seat has left to decide; null if it may take as long as it likes.</summary>
    public TimeSpan? TimeLeft { get; init; }

    /// <summary>
    /// Who may vote to stop waiting for a seat away, or the deciding seat, and how they stand; null if no one may.
    /// </summary>
    public AwayVoting? Away { get; init; }

    /// <summary>While the game waits for its open seats to be taken, who may fill them with bots, and when.</summary>
    public Vacancy? Vacancy { get; init; }

    /// <summary>
    /// In a game that pauses for a face-off (<see cref="ScenarioStart.FaceOffPauseOf"/>), the one a person may call
    /// now, by the action that opened it; none, if none, or in any other game.
    /// </summary>
    public FaceOffOpening? FaceOffOpening { get; init; }

    /// <summary>The game paused for a person to see the face-off they may call, for how long; null if not.</summary>
    public FaceOffPause? Pause { get; init; }

    /// <summary>
    /// The game's log as told before <see cref="Events"/>, which are what has happened since
    /// (<see cref="GameTelling"/>): as saved, for a game read; empty, for one replayed from its start, all of whose
    /// events are <see cref="Events"/>.
    /// </summary>
    public ToldLog Told { get; init; } = ToldLog.Empty;

    /// <summary>
    /// The game <paramref name="record"/> describes, by <paramref name="offered"/> on the board's size it was set to,
    /// if any (<see cref="ScenarioStart.RulesOf"/>): as saved with it (<see cref="GameRecord.Saved"/>), read, never
    /// replayed; replayed only if it was saved before games were saved so, from the scenario it started from, if any
    /// (<see cref="ScenarioStart"/>), else from a new game.
    /// </summary>
    public static GameSnapshot Of([Required] GameRecord record, [Required] IRulesApplying offered)
    {
        IRulesApplying rules = ScenarioStart.RulesOf(record.Actions, offered);
        if (record.Saved is { } saved && saved.Version == record.Version)
        {
            GameState state = saved.StateRead();
            SavedLog log = saved.LogRead();
            return new GameSnapshot(record, rules, state, [], record.IsWaiting ? [] : rules.LegalActions(state))
            {
                Told = log.Log,
                FaceOffOpening = log.Opening,
            };
        }

        bool isPausing = ScenarioStart.FaceOffPauseOf(record.Actions) is not null;
        (Transition replayed, FaceOffOpening? opening) = record.Actions
            .Select((descriptor, index) => (Descriptor: descriptor, Index: index))
            .Where(action => ScenarioStart.IsReplayed(record.Actions, action.Index))
            .Aggregate(
                (
                    Transition: new Transition(ScenarioStart.StateOf(record.Actions, rules), []),
                    Opening: null as FaceOffOpening
                ),
                (sofar, action) =>
                {
                    Transition next = Replayed(rules, sofar.Transition, action.Descriptor);
                    FaceOffOpening? opening = isPausing
                        ? FaceOffOpening.Next(
                            rules,
                            record.Controllers,
                            sofar.Opening,
                            sofar.Transition.State,
                            next.State,
                            action.Index
                        )
                        : null;
                    return (next, opening);
                }
            );
        ImmutableList<GameAction> legal = record.IsWaiting ? [] : rules.LegalActions(replayed.State);
        return new GameSnapshot(record, rules, replayed.State, replayed.Events, legal) { FaceOffOpening = opening };
    }

    /// <summary>
    /// The game <paramref name="after"/> describes, carried on from <paramref name="before"/>, the same game at fewer
    /// actions: only the actions since applied to its state, the game never replayed from its start for a move (the
    /// user, 2026-12-23: "Why can't the system just pick up the game's last state from a cache and move?"); the
    /// face-off a person may call carried on the same way, from the board before and after each new action (the user:
    /// "You just need to check the current state of the board"). Replayed from its start (<see cref="Of"/>) only if
    /// its actions do not go on from <paramref name="before"/>'s, as a game saved by another host might not.
    /// </summary>
    public static GameSnapshot Continued([Required] GameSnapshot before, [Required] GameRecord after)
    {
        ImmutableList<ActionDescriptor> earlier = before.Record.Actions;
        if (after.Actions.Count < earlier.Count
            || earlier.Where((action, index) => !ReferenceEquals(action, after.Actions[index])).Any())
        {
            return Of(after, before.Rules);
        }

        bool isPausing = ScenarioStart.FaceOffPauseOf(after.Actions) is not null;
        (Transition carried, FaceOffOpening? opening) = Enumerable
            .Range(earlier.Count, after.Actions.Count - earlier.Count)
            .Where(index => ScenarioStart.IsReplayed(after.Actions, index))
            .Aggregate(
                (Transition: new Transition(before.State, before.Events), Opening: before.FaceOffOpening),
                (sofar, index) =>
                {
                    Transition next = Replayed(before.Rules, sofar.Transition, after.Actions[index]);
                    FaceOffOpening? opened = isPausing
                        ? FaceOffOpening.Next(
                            before.Rules,
                            after.Controllers,
                            sofar.Opening,
                            sofar.Transition.State,
                            next.State,
                            index
                        )
                        : null;
                    return (next, opened);
                }
            );
        ImmutableList<GameAction> legal = after.IsWaiting ? [] : before.Rules.LegalActions(carried.State);
        return new GameSnapshot(after, before.Rules, carried.State, carried.Events, legal)
        {
            FaceOffOpening = opening,
            Told = before.Told,
        };
    }

    /// <summary>
    /// The game replayed, as <see cref="Of"/> does; none, if its rules no longer replay it: an action no longer legal
    /// or no longer known, or a piece or square its rules no longer have, as when a game's armies change.
    /// </summary>
    public static GameSnapshot? TryOf([Required] GameRecord record, [Required] IRulesApplying rules)
    {
        try
        {
            return Of(record, rules);
        }
        catch (Exception unreplayable) when (unreplayable is IllegalActionException
            or MalformedActionException
            or KeyNotFoundException
            or ArgumentException
            or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether <paramref name="token"/> holds the seat that acts, and it may act now: the game is not waiting for
    /// its seats to be taken, and the seat is deciding, or it proposes ending the game, rejoins it, votes on
    /// waiting for another, or takes a chance it has, which a seat may do whoever decides, if the rules let it (a
    /// face-off, <i>en passant</i>, or any step of a draft taken all at once) - voting to stop waiting only once the
    /// vote on that seat is open.
    /// </summary>
    public bool MayAct([Required] GameAction action, [Required] string token) =>
        !this.Record.IsWaiting
        && (this.State.DecidingSeat == action.Actor || this.MayActOutOfTurn(action))
        && this.Record.Controllers[action.Actor.Value].IsHeldBy(token);

    private bool MayActOutOfTurn(GameAction action) =>
        action switch
        {
            ProposeEndAction => this.Rules.MayProposeEnd(this.State, action.Actor),
            RejoinAction => this.Rules.MayRejoin(this.State, action.Actor),
            VoteAwayAction { Stops: false } vote => this.Rules.MayVoteAway(this.State, vote.Actor, vote.Absent),
            VoteAwayAction vote => this.Away is { IsOpen: true } away && away.Absent == vote.Absent,
            _ => this.Rules.ChancesOf(this.State, action.Actor).Contains(action),
        };

    private static Transition Replayed(IRulesApplying rules, Transition sofar, ActionDescriptor descriptor)
    {
        Transition next = rules.Apply(sofar.State, rules.Parse(descriptor));
        return next with { Events = sofar.Events.AddRange(next.Events) };
    }
}
