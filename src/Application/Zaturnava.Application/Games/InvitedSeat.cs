using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Players;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// A seat kept for the outside bot <see cref="Bot"/>, invited to play it (the user's spec of 2026-12-09, points 5 and
/// 6; again 2026-12-12): only it may claim the seat, with its own token, and the game waits for it as for an open seat.
/// One picked at random that does not take its seat in time gives it to one of the server's bots
/// (<see cref="GameService.ReplaceUnanswered"/>), so that the game moves on; one the creator named
/// (<see cref="IsNamed"/>) is left for the creator to choose what to do: invite it again, choose another bot, or give
/// the game up.
/// </summary>
public sealed record InvitedSeat(PlayerId Bot) : SeatController
{
    public const string KindName = "invited";

    /// <summary>What marks, in <see cref="Detail"/>, before the bot's id, a seat only for players signed in.</summary>
    private const char ForPlayersMark = '+';

    /// <summary>What marks, in <see cref="Detail"/>, before the bot's id, a bot the creator named.</summary>
    private const char NamedMark = '!';

    /// <summary>Whether the game's creator named the bot, rather than have one picked at random.</summary>
    public bool IsNamed { get; init; }

    public override string Kind => KindName;

    public override string Detail =>
        $"{(this.IsForPlayers ? ForPlayersMark : string.Empty)}{(this.IsNamed ? NamedMark : string.Empty)}"
            + this.Bot.Value;

    public override bool IsAwaited => true;

    /// <summary>The seat as <see cref="Detail"/> stores it.</summary>
    public static InvitedSeat From([Required] string detail)
    {
        bool isForPlayers = detail.StartsWith(ForPlayersMark);
        string rest = isForPlayers ? detail[1..] : detail;
        bool isNamed = rest.StartsWith(NamedMark);
        return new InvitedSeat(new PlayerId(isNamed ? rest[1..] : rest))
        {
            IsForPlayers = isForPlayers,
            IsNamed = isNamed,
        };
    }
}
