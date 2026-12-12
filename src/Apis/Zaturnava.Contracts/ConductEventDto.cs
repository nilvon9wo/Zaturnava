namespace Net.NowhereAtAll.Zaturnava.Contracts;

/// <summary>
/// A strike or penalty an outside bot took (<see cref="ConductDto.Events"/>): when; what (<c>Unanswered</c>,
/// <c>Silent</c>, <c>Illegal</c> or <c>TooEager</c>, for a strike; <c>Benched</c>, <c>Barred</c> or <c>Returned</c>,
/// for a penalty or its end); and the game it came of, if any.
/// </summary>
public sealed record ConductEventDto(DateTimeOffset At, string Kind, string? Game);
