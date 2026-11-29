using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class DenialTest
{
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SeatId Red = new(3);
    private static readonly Piece Mercenary = new(new PieceId(9), new PieceKindId("horse"), Yellow);
    private static readonly HireAction Hire = new(Black, Mercenary.Id);
    private static readonly PassAction Pass = new(Black);

    [Theory]
    [InlineData(30, 5, false, true)]
    [InlineData(30, 20, false, false)]
    [InlineData(30, 5, true, false)]
    public void HireOf_WhenItHoldsAnEnemyMercenary_HiresItOnlyIfStillClearlyAheadAndNoCaptureWaits(
        int lead,
        int cost,
        bool mayTake,
        bool hires
    )
    {
        // Arrange - Black holds Yellow's mercenary Horse (the user, 2026-11-28: hired, even if not needed, "just so it
        // doesn't escape and return to services of their enemy", weighed against "the current margin of points" and
        // the tempo the move costs); a clear lead 10, which an even temper wants half as much again of: 15
        (GameState state, ScoringRules rules) = Holding(Mercenary, lead, cost);
        MoveAction capture = new(Black, new CellId(0), new CellId(1));
        ImmutableList<GameAction> quiet =
        [
            Hire,
            new MoveAction(Black, new CellId(0), new CellId(2)),
            new MoveAction(Black, new CellId(0), new CellId(3)),
            Pass,
        ];

        // Act
        HireAction? hire = Denial.HireOf(
            new DecisionRequest(rules, state, Black, mayTake ? quiet.Add(capture) : quiet),
            Temper.Even
        );

        // Assert
        Assert.Equal(hires ? Hire : null, hire);
    }

    [Fact]
    public async Task Decide_WhenSageHoldsAnEnemyMercenaryClearlyAhead_HiresIt()
    {
        // Arrange - as above: 30 ahead, the hire costing 5, no capture to be had
        (GameState state, ScoringRules rules) = Holding(Mercenary, 30, 5);

        // Act
        GameAction action = await new SageBot(new Random(1)).Decide(
            new DecisionRequest(rules, state, Black, [Hire, Pass]),
            TestContext.Current.CancellationToken
        );

        // Assert
        Assert.Equal(Hire, action);
    }

    [Fact]
    public void HireOf_WhenTheMercenaryIsLittleThreat_LeavesItHeld()
    {
        // Arrange - the mercenary Black holds is a Pawn, reaching 1 square (the user, 2026-11-29: "A Pawn(S) isn't
        // really much of a threat, but a Dragon Horse is a big one")
        (GameState state, ScoringRules rules) = Holding(Mercenary with { Kind = new PieceKindId("pawn") }, 30, 5);

        // Act
        HireAction? hire = Denial.HireOf(new DecisionRequest(rules, state, Black, [Hire, Pass]), Temper.Even);

        // Assert
        Assert.Null(hire);
    }

    [Fact]
    public void HireOf_WhenTheMercenaryIsAnAllys_LeavesItHeld()
    {
        // Arrange - the Horse Black holds is Green's, its ally's
        Piece allys = Mercenary with { Owner = Green };
        (GameState state, ScoringRules rules) = Holding(allys, 30, 5);

        // Act
        HireAction? hire = Denial.HireOf(new DecisionRequest(rules, state, Black, [Hire, Pass]), Temper.Even);

        // Assert
        Assert.Null(hire);
    }

    private static (GameState State, ScoringRules Rules) Holding(Piece held, int lead, int cost)
    {
        GameState state = ScoringRules.State() with
        {
            Teams = TeamGraph.FromTeams([[Black, Green], [Yellow, Red]]),
            Scores = ImmutableDictionary<SeatId, int>.Empty.Add(Black, lead),
            Prisoners = [new Prisoner(held, Black)],
            Position = ScoringRules.State().Position
                .Place(new CellId(1), new Piece(new PieceId(1), new PieceKindId("pawn"), Yellow))
                .Place(new CellId(3), new Piece(new PieceId(3), new PieceKindId("pawn"), Green)),
        };
        GameState hired = state with
        {
            Prisoners = [],
            Scores = state.Scores.SetItem(Black, lead - cost),
        };
        ScoringRules rules = new([])
        {
            Results = ImmutableDictionary<GameAction, GameState>.Empty.Add(Hire, hired),
        };
        return (state, rules);
    }
}
