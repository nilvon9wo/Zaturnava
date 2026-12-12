using System.Collections.Immutable;

namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// How an outside bot has behaved, as its owner is shown it (<see cref="OutsideBotDto.Conduct"/>). Each time it
/// disrupts play it takes a strike: an invitation left unanswered, its seat given to another for its going silent,
/// moves the rules do not allow, asking for invitations too eagerly. <see cref="Strikes"/> are those since it was last
/// benched or let back in; at 3 it is benched (<see cref="IsBenched"/>): left out of random selection, still to be
/// picked by name, until it has finished 3 games reliably (<see cref="Reliable"/> so far). Benched 3 times, or twice
/// with every strike taken in games it was invited to at random, it is barred from random selection for good
/// (<see cref="IsBarred"/>). <see cref="Events"/> are its latest strikes and penalties, newest first.
/// </summary>
public sealed record ConductDto(
    int Strikes,
    int Benchings,
    bool IsBenched,
    int Reliable,
    bool IsBarred,
    ImmutableList<ConductEventDto> Events
);
