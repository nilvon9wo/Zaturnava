using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Batteries (<see cref="Hunting.Batteries"/>; the user's report d91e32d5, 2026-12-12, #662: Red, with three Rooks,
/// "should be creating a battery on the bottom of the board rather than running away in fear"; and 2027-01-01:
/// "batteries can be made of three or more sliders", "bots should deliberately create them"). On the line, a Boat
/// attacks along it up to the first piece in its way, so Boats in a row make a battery.
/// </summary>
public sealed class BatteriesTest
{
    private static readonly SeatId Mine = LineRules.Seat;
    private static readonly SeatId First = LineRules.Enemy;

    private static readonly SageWeights Plain = SageWeights.Default;
    private static readonly SageWeights WithBatteries =
        Plain with { Hunting = Plain.Hunting with { Batteries = true } };

    [Theory]
    [InlineData(new[] { 3 }, true, 0)]
    [InlineData(new[] { 2, 3 }, true, 1)]
    [InlineData(new[] { 1, 2, 3 }, true, 2)]
    [InlineData(new[] { 2, 3 }, false, 0)]
    public void BatteryPressure_WhenBoatsLineUpOnADefendedPiece_CountsEachBackerBehindTheFirst(
        int[] boats,
        bool isDefended,
        int backers
    )
    {
        // Arrange - the team's Boats on the cells given, in a row below the enemy's Elephant on 5, the first of them
        // attacking it; an enemy Boat on 7 defending it, perhaps
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            [
                .. boats.Select(cell => (cell, LineRules.Boat, Mine)),
                (5, LineRules.Elephant, First),
                .. isDefended ? [(7, LineRules.Boat, First)] : Array.Empty<(int, PieceKindId, SeatId)>(),
            ]
        );

        // Act
        double pressure = Appraisal.BatteryPressure(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: true),
            Careful.AttacksBy(request, request.State, isAllied: false)
        );

        // Assert
        Assert.Equal(
            Appraisal.PressureShare * backers * request.Rules.WorthOf(LineRules.Elephant),
            pressure,
            6
        );
    }

    [Fact]
    public void ValueOf_WhenABoatBacksTheOneAttackingADefendedPiece_CountsTheExchangeItWins()
    {
        // Arrange - the team's Boats on 2 and 3, the enemy's Elephant on 5 defended by its Boat on 7: taking with the
        // first Boat, it loses that Boat to the defender; the second takes back, and the defender would not take
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (2, LineRules.Boat, Mine),
            (3, LineRules.Boat, Mine),
            (5, LineRules.Elephant, First),
            (7, LineRules.Boat, First)
        );

        // Act
        double plain = new Appraiser(Plain).ValueOf(request, request.State);
        double battery = new Appraiser(WithBatteries).ValueOf(request, request.State);

        // Assert - more than the pressure alone
        double pressure =
            WithBatteries.Chances * Appraisal.PressureShare * request.Rules.WorthOf(LineRules.Elephant);
        Assert.True(battery - plain > pressure);
    }

    [Fact]
    public void ValueOf_WhenAMoveLinesABoatUpBehindAnother_RatesItAboveStandingStill()
    {
        // Arrange - the team's Boat on 0, behind its own Pawn on 1, and its Boat on 3 attacking the enemy's Elephant on
        // 5, defended by its Boat on 7; the first Boat may step to 2, behind the second, building a battery
        MoveAction build = new(Mine, new CellId(0), new CellId(2));
        DecisionRequest request = LineRules.Request(
            [build, new PassAction(Mine)],
            (0, LineRules.Boat, Mine),
            (1, LineRules.Pawn, Mine),
            (3, LineRules.Boat, Mine),
            (5, LineRules.Elephant, First),
            (7, LineRules.Boat, First)
        );
        Appraiser valuing = new(WithBatteries);

        // Act
        double built = valuing.ValueOf(request, request.Rules.ApplyLegal(request.State, build).State);
        double stood = valuing.ValueOf(request, request.State);

        // Assert
        Assert.True(built > stood);
    }
}
