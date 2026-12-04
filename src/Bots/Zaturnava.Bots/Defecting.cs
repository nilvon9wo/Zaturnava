using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// How a bot answers an enemy's piece that would defect to it (the user, 2026-12-03: the kingdom's owner may turn it
/// away "if he sees it as any sort of liability, such as a high value target he can't weaponize"). It takes the piece
/// in (Proposed): a piece the enemy loses and it gains, unless it would be a liability - attacked where it stands by
/// an enemy of the bot, so that taking it in hands that enemy a capture and its points, while it attacks no enemy
/// itself.
/// </summary>
internal static class Defecting
{
    /// <summary>Whether the bot takes in the piece that would defect.</summary>
    public static bool TakesIn(DecisionRequest request)
    {
        Defection defection = request.State.Defection!; // asked only while one waits
        GameState after = request.State with
        {
            Position = request.State.Position.Place(defection.Cell, defection.Piece with { Owner = request.Seat }),
            Defection = null,
        };
        bool IsEnemy(SeatId seat) => !after.Teams.AreAllied(seat, request.Seat);
        bool isTarget = after.Seats
            .Select(seat => seat.Id)
            .Where(IsEnemy)
            .Any(enemy => request.Rules.AttacksOf(after, enemy).Any(attack => attack.Target == defection.Cell));
        bool isWeapon = request.Rules.AttacksOf(after, request.Seat).Any(attack =>
            attack.From == defection.Cell
            && after.Position.PieceAt(attack.Target) is { } target
            && IsEnemy(target.Owner)
        );
        return !isTarget || isWeapon;
    }
}
