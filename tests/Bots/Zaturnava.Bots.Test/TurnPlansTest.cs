using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class TurnPlansTest
{
    private static readonly DecisionRequest Request = LineRules.Request(
        [LineRules.Move(3, 4), LineRules.Move(3, 2), new PassAction(LineRules.Seat)],
        (3, LineRules.Pawn, LineRules.Seat),
        (6, LineRules.Horse, LineRules.Enemy)
    );

    [Fact]
    public void PlannedFor_WhenTheGameComesWhereItPlanned_IsWhatItPlanned()
    {
        // Arrange - the user, 2026-12-27: its second move as its first was chosen for, without thinking again
        TurnPlans plans = new();
        plans.Plan(Request.State, LineRules.Move(3, 2), 2);

        // Act
        GameAction? planned = plans.PlannedFor(Request);

        // Assert
        Assert.Equal(LineRules.Move(3, 2), planned);
    }

    [Fact]
    public void PlannedFor_WhenItPlannedOnceShallowerAndOnceDeeper_IsWhatItPlannedDeeper()
    {
        // Arrange - a position the search reached twice, the shallower look last
        TurnPlans plans = new();
        plans.Plan(Request.State, LineRules.Move(3, 2), 2);
        plans.Plan(Request.State, LineRules.Move(3, 4), 1);

        // Act
        GameAction? planned = plans.PlannedFor(Request);

        // Assert
        Assert.Equal(LineRules.Move(3, 2), planned);
    }

    [Fact]
    public void Play_WhenItsSecondMoveWasPlannedWithItsFirst_PlaysItWithoutThinkingAgain()
    {
        // Arrange - the user, 2026-12-27: bots paused between their two moves, thinking again, and could undo or
        // miss what the first was made for; game 427e17fb, Red's dice fallen 5 and 6 at its first roll
        (IRulesApplying rules, GameState rolled) = ReportedBlundersTest.Replayed(
            "427e17fb.json",
            (_, _, action) => action.Kind == "roll" && action.Arguments["actor"] == "3",
            isFirst: true
        );
        SeatId red = new(3);
        GameState fell = rules.ApplyLegal(
            rules.ApplyLegal(rolled, new RollAction(red)).State,
            new DiceAction(red, [5, 6])
        ).State;
        Counting valuing = new(new Appraiser(SageWeights.Default));
        TurnPlans plans = new();
        // time enough for the whole look, however busy the machine running the tests
        GameAction first = new Foresight(valuing, 3, 3, TimeSpan.FromMinutes(10)) { Plans = plans }
            .Choose(new DecisionRequest(rules, fell, red, rules.LegalActions(fell)), new Random(1));
        int searched = valuing.Count;
        GameState between = rules.ApplyLegal(fell, first).State;
        valuing.Count = 0;

        // Act
        GameAction second = SageBot.OnBoard(
            new DecisionRequest(rules, between, red, rules.LegalActions(between)),
            valuing,
            new Random(1),
            Endgame.SageLimit,
            Foresight.DefaultHand,
            plans
        );

        // Assert
        Assert.Equal((0, true), (valuing.Count, rules.LegalActions(between).Contains(second)));
        Assert.True(searched > 0);
    }

    /// <summary>A valuing that counts how often it is asked.</summary>
    private sealed class Counting(IPositionValuing valuing) : IPositionValuing
    {
        public int Count { get; set; }

        public bool WeighsHires => valuing.WeighsHires;

        public double ValueOf([Required] DecisionRequest request, [Required] GameState state)
        {
            this.Count++;
            return valuing.ValueOf(request, state);
        }
    }

    [Theory]
    [InlineData("moved")]
    [InlineData("illegal")]
    [InlineData("later")]
    public void PlannedFor_WhenTheGameIsNotAsPlanned_IsNothing(string scene)
    {
        // Arrange - a piece moved out of turn, a planned move no longer legal, or a plan of a turn gone by
        TurnPlans plans = new();
        GameState planned = scene == "moved"
            ? Request.State with { Position = Request.State.Position.Relocate(new(6), new(5)) }
            : Request.State;
        plans.Plan(planned, scene == "illegal" ? LineRules.Move(3, 5) : LineRules.Move(3, 2), 2);
        DecisionRequest request = scene == "later"
            ? Request with { State = Request.State with { TurnNumber = Request.State.TurnNumber + 1 } }
            : Request;

        // Act
        GameAction? played = plans.PlannedFor(request);

        // Assert
        Assert.Null(played);
    }
}
