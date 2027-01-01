using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Ports;

/// <summary>Where games are kept. In memory, a relational database, or anything else.</summary>
public interface IGamePersisting
{
    Task<GameRecord?> Find(GameId id, CancellationToken cancellationToken);

    Task<ImmutableList<GameRecord>> List(CancellationToken cancellationToken);

    /// <summary>
    /// The page of games <paramref name="query"/> asks for, of the <paramref name="rulesets"/> given, newest change
    /// first (games never changed since this was kept last), read as stored: no game is replayed.
    /// </summary>
    Task<GamePage> Page(
        [Required] GameQuery query,
        [Required] IReadOnlySet<string> rulesets,
        CancellationToken cancellationToken
    );

    /// <summary>The games saved before whether each is over, and who decides next, was kept.</summary>
    Task<ImmutableList<GameRecord>> Unsummarized(CancellationToken cancellationToken);

    /// <summary>
    /// Keeps whether the game is over, and which seat decides next (none, if it is over), as worked out, leaving its
    /// version as it is.
    /// </summary>
    Task MarkSummarized(GameId id, bool isOver, SeatId? deciding, CancellationToken cancellationToken);

    /// <summary>
    /// The games not over, as last saved, that have not changed since <paramref name="since"/>; none from before when
    /// a game last changed was kept.
    /// </summary>
    Task<ImmutableList<GameRecord>> Idle(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>
    /// The games not over, every seat held, unchanged since <paramref name="since"/>, waiting, as last saved, for one
    /// of the server's bots to decide: each by its id and ruleset alone, nothing else of it read, as the server looks
    /// for them every few seconds (<see cref="GameService.PlayIdleBots"/>).
    /// </summary>
    Task<ImmutableList<DueGame>> BotsDue(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>
    /// Every game dealt (<see cref="ScenarioStart.DealKind"/>) whose first action does not yet keep what it dealt
    /// (<see cref="ScenarioStart.IsKept"/>).
    /// </summary>
    Task<ImmutableList<GameRecord>> UnkeptDeals(CancellationToken cancellationToken);

    /// <summary>
    /// Every game whose armies its players drafted (<see cref="ScenarioStart.IsDrafted"/>) whose first action does not
    /// yet keep them as drafted (<see cref="ScenarioStart.IsDraftKept"/>).
    /// </summary>
    Task<ImmutableList<GameRecord>> UnkeptDrafts(CancellationToken cancellationToken);

    /// <summary>
    /// Sets the game's first action to <paramref name="deal"/>, the deal it began with, keeping what it dealt; nothing
    /// else of it changes, nor its version.
    /// </summary>
    Task KeepDeal(GameId id, [Required] ActionDescriptor deal, CancellationToken cancellationToken);

    /// <summary>
    /// The first <paramref name="count"/> games over, as last saved, not yet counted in their players' standings: the
    /// one that last changed earliest first, then by id, so that each counts in the order the games ended.
    /// </summary>
    Task<ImmutableList<GameRecord>> Unrated(int count, CancellationToken cancellationToken);

    /// <summary>
    /// Keeps <paramref name="saved"/> as the game as it stands, if the game is still at the saved game's version,
    /// leaving its version as it is: for a game saved before games were saved so, replayed once to read it.
    /// </summary>
    Task KeepSaved(GameId id, [Required] SavedGame saved, CancellationToken cancellationToken);

    /// <summary>Keeps that the game has been counted in its players' standings, leaving its version as it is.</summary>
    Task MarkRated(GameId id, CancellationToken cancellationToken);

    /// <summary>
    /// Every seat <paramref name="from"/> claimed, in any game, claimed by <paramref name="into"/> instead
    /// (<see cref="HumanSeat.Reclaimed"/>), leaving each game's version as it is.
    /// </summary>
    Task Reclaim(PlayerId from, PlayerId into, CancellationToken cancellationToken);

    /// <summary>
    /// The games not over, as last saved, at which <paramref name="player"/> claimed a seat signed in, whether they or
    /// their AI play it.
    /// </summary>
    Task<ImmutableList<GameRecord>> ClaimedBy(PlayerId player, CancellationToken cancellationToken);

    /// <summary>
    /// The games not over, as last saved, with a seat kept for an outside bot invited to it
    /// (<see cref="InvitedSeat"/>): for <paramref name="bot"/>, if given, else for any; unchanged since
    /// <paramref name="since"/>, if given.
    /// </summary>
    Task<ImmutableList<GameRecord>> Invited(PlayerId? bot, DateTimeOffset? since, CancellationToken cancellationToken);

    /// <summary>Lets go of the games, with everything kept of them.</summary>
    Task Remove([Required] ImmutableList<GameId> ids, CancellationToken cancellationToken);

    Task Add([Required] GameRecord record, CancellationToken cancellationToken);

    /// <summary>Stores <paramref name="record"/> over the one whose version is one less.</summary>
    /// <exception cref="ConcurrencyConflictException">The stored game has changed since it was read.</exception>
    Task Replace([Required] GameRecord record, CancellationToken cancellationToken);
}
