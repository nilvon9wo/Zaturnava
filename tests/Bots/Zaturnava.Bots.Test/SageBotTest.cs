using System.Collections.Immutable;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class SageBotTest
{
    private const int Seed = 7;
    private static readonly SeatId Seat = ScriptedRules.Seat;
    private static readonly SeatId Enemy = ScriptedRules.Enemy;
    private static readonly SeatId Ally = ScriptedRules.Ally;
    private static readonly PassAction Pass = new(Seat);
    private static readonly SageWeights Nothing = new(0, 0, 0, 0, 0, 0, 0);

    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(3, "roll")]
    [InlineData(4, "move")]
    [InlineData(5, "move")]
    public async Task Decide_WhenItMayRollOrMoveForCertain_RollsOnlyIfItRisksTooLittleOfTheCertainty(
        int certain,
        string chosen
    )
    {
        // Arrange - the die scores 3 or 6, so 4.5 on average: but a certain 4 may come to 3, and a bird in the hand
        // (the user, 2026-12-03, on #434); a certain 3, nothing
        DecisionRequest request = new ChanceRules(certain).Request();

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(chosen == "roll" ? ChanceRules.Roll : ChanceRules.Deliberate, action);
    }

    [Fact]
    public async Task Decide_WhenItWeighsARollAtItsAverage_RollsForMoreThanItCouldMakeForCertain()
    {
        // Arrange - a bird in the hand is the user's bias, not every bot's (2026-12-03): the die's 4.5 on average
        // beats a certain 4, risked or not
        DecisionRequest request = new ChanceRules(4).Request();

        // Act
        GameAction action = await new SageBot(new Random(Seed)) { Hand = 1 }.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(ChanceRules.Roll, action);
    }

    [Fact]
    public async Task Decide_WhenATakingIsFree_TakesIt()
    {
        // Arrange - Sage's Pawn beside an enemy Horse no one guards
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(3, 4), LineRules.Move(3, 2), new PassAction(LineRules.Seat)],
            (3, LineRules.Pawn, LineRules.Seat),
            (4, LineRules.Horse, LineRules.Enemy)
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(3, 4), action);
    }

    [Fact]
    public async Task Decide_WhenRestless_MovesRatherThanPass()
    {
        // Arrange - a lone Pawn, nothing to take or threaten
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(3, 4), LineRules.Move(3, 2), new PassAction(LineRules.Seat)],
            (3, LineRules.Pawn, LineRules.Seat)
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed)) { IsRestless = true }
            .Decide(request, this._cancellation);

        // Assert
        Assert.True(action is MoveAction);
    }

    [Fact]
    public async Task Decide_WhenItForksAHorseAndABoatThatWouldTakeBack_TakesTheBoat()
    {
        // Arrange - Sage's Boat between an enemy Horse and an enemy Boat, nothing guarding it: taking the Horse,
        // worth less, would leave the enemy's Boat to take Sage's back along the line; taking the Boat leaves the
        // Horse nothing to take
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(3, 2), LineRules.Move(3, 4), new PassAction(LineRules.Seat)],
            (3, LineRules.Boat, LineRules.Seat),
            (2, LineRules.Horse, LineRules.Enemy),
            (4, LineRules.Boat, LineRules.Enemy)
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(3, 4), action);
    }

    [Fact]
    public async Task Decide_WhenAHorseThreatensAPawnThatCannotMove_GuardsThePawnRatherThanThreatenTheHorse()
    {
        // Arrange - an enemy Horse beside Sage's Pawn, which cannot move; Sage's Boat may go where it threatens the
        // Horse (7), which would only take the Pawn and be gone before the Boat moved again, or where it guards the
        // Pawn (3), to take the Horse back; weighed so that a threat counts for more than half a Pawn lost
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(0, 7), LineRules.Move(0, 3)],
            (0, LineRules.Boat, LineRules.Seat),
            (4, LineRules.Pawn, LineRules.Seat),
            (5, LineRules.Horse, LineRules.Enemy)
        );
        SageWeights weights = Nothing with { Exposure = 1, Chances = 0.5 };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(0, 3), action);
    }

    [Fact]
    public async Task Decide_WhenTheRajaItForkedHasMovedAway_TakesThePawnLeftRatherThanChaseTheRaja()
    {
        // Arrange - the enemy Raja it forked with a Pawn has stepped away: Sage's Boat may take the Pawn (1), or go
        // where it threatens the Raja again (4), which the enemy would only move once more, to 7; weighed so that a
        // threat on the Raja counts for more than the Pawn taken
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(2, 1), LineRules.Move(2, 4)],
            (2, LineRules.Boat, LineRules.Seat),
            (3, LineRules.Pawn, LineRules.Seat),
            (1, LineRules.Pawn, LineRules.Enemy),
            (6, LineRules.Raja, LineRules.Enemy)
        );
        SageWeights weights = Nothing with { Score = 1, Chances = 0.5 };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(2, 1), action);
    }

    [Fact]
    public async Task Decide_WhenTheRajaItCanThreatenHasNowhereToFlee_ThreatensItRatherThanTakeAPawn()
    {
        // Arrange - Sage's Boat may take a Pawn (1), or go where it threatens the enemy Raja (5), cornered at the end
        // of the line, the one cell it could go to one the Boat attacks too
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(3, 1), LineRules.Move(3, 5)],
            (3, LineRules.Boat, LineRules.Seat),
            (4, LineRules.Pawn, LineRules.Seat),
            (1, LineRules.Pawn, LineRules.Enemy),
            (7, LineRules.Raja, LineRules.Enemy)
        );
        SageWeights weights = Nothing with { Score = 1, Chances = 0.5 };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(3, 5), action);
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 1)]
    public async Task Decide_WhenAThreatenedPieceAttacksAnEmptyCellItCannotMoveTo_CountsItAsUnableToFlee(
        bool isRooted,
        int chosen
    )
    {
        // Arrange - Sage's Boat may take a Pawn (1), scoring 1, or go where it threatens another Pawn (4) that attacks
        // cell 7, empty and safe, its own Pawn on 3 in the way; a Pawn that may not move there cannot flee, and the
        // threat counts in full (the Pawn's 1), not for the tempo alone (a quarter); weighed so that the point scored
        // counts for a half (2026-11-20: Sage counted a Pawn as fleeing where it attacks, not where it moves)
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(2, 1), LineRules.Move(2, 4)],
            (2, LineRules.Boat, LineRules.Seat),
            (3, LineRules.Pawn, LineRules.Seat),
            (1, LineRules.Pawn, LineRules.Enemy),
            (6, LineRules.Pawn, LineRules.Enemy)
        );
        DecisionRequest rooted = isRooted
            ? request with { Rules = new LineRules(request.LegalActions) { Rooted = [LineRules.Pawn] } }
            : request;
        SageWeights weights = Nothing with { Score = 0.5, Chances = 1 };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights).Decide(rooted, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(2, chosen), action);
    }

    [Fact]
    public async Task Decide_WhenItCanForkPiecesOfTwoEnemies_ForksThemRatherThanThreatenOne()
    {
        // Arrange - Sage's Boat may go between seat 1's Raja and seat 3's Horse (4), threatening both, each enemy then
        // spending its turn to flee; or beside the Raja alone (1), which would take the Boat
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(0, 4), LineRules.Move(0, 1)],
            (0, LineRules.Boat, LineRules.Seat),
            (2, LineRules.Raja, LineRules.Enemy),
            (6, LineRules.Horse, new SeatId(3))
        );
        SageWeights weights = Nothing with { Chances = 1 };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(0, 4), action);
    }

    [Fact]
    public async Task Decide_WhenItCanForkTwoPiecesOfOneEnemy_ForksThem()
    {
        // Arrange - Sage's Boat may go between two enemy Horses (4), threatening both, so that the enemy can save
        // only one; or step aside (1), threatening nothing
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(0, 4), LineRules.Move(0, 1)],
            (0, LineRules.Boat, LineRules.Seat),
            (2, LineRules.Horse, LineRules.Enemy),
            (6, LineRules.Horse, LineRules.Enemy)
        );
        SageWeights weights = Nothing with { Chances = 1 };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(0, 4), action);
    }

    [Fact]
    public async Task Decide_WhenAMoveWouldLeaveAPieceToBeTaken_KeepsItSafe()
    {
        // Arrange - stepping to 4 would leave Sage's Horse beside an enemy Pawn
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(2, 4), LineRules.Move(2, 1)],
            (2, LineRules.Horse, LineRules.Seat),
            (5, LineRules.Pawn, LineRules.Enemy)
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(2, 1), action);
    }

    [Fact]
    public async Task Decide_WhenPassingLeavesTheEnemyOnItsThroneToMoveItsArmy_WeighsTheWorstTheEnemyCouldDo()
    {
        // Arrange - passing scores 2 but lets the enemy on Sage's throne move its army for it, which could score
        // the enemy 5; moving scores 1 and leaves the enemy nothing to do with it
        MoveAction move = LineRules.Move(0, 1);
        ScriptedRules rules = new(
            ImmutableDictionary<GameAction, GameState>.Empty
                .Add(Pass, ScriptedRules.State() with { Scores = Scored(Seat, 2), ActingFor = Seat })
                .Add(move, ScriptedRules.State() with { Scores = Scored(Seat, 1) }),
            ImmutableDictionary<GameAction, GameState>.Empty
                .Add(new PassAction(Enemy), ScriptedRules.State() with { Scores = Scored(Enemy, 5), ActingFor = Seat })
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(rules.Request(), this._cancellation);

        // Assert
        Assert.Equal(move, action);
    }

    [Theory]
    [InlineData("won", "end")]
    [InlineData("drawn", "score")]
    [InlineData("lost", "score")]
    public async Task Decide_WhenAnActionEndsTheGame_WeighsItsResultAboveAnyPoints(string result, string chosen)
    {
        // Arrange - one action ends the game; the other scores 5
        ImmutableList<SeatId> winners = result switch
        {
            "won" => [Seat, Ally],
            "drawn" => [],
            _ => [Enemy],
        };
        MoveAction end = LineRules.Move(0, 1);
        MoveAction score = LineRules.Move(0, 2);
        ScriptedRules rules = new(
            ImmutableDictionary<GameAction, GameState>.Empty
                .Add(end, ScriptedRules.State() with { Outcome = new GameOutcome(winners, "over", "over") })
                .Add(score, ScriptedRules.State() with { Scores = ImmutableDictionary<SeatId, int>.Empty.Add(Seat, 5) })
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(rules.Request(), this._cancellation);

        // Assert
        Assert.Equal(chosen == "end" ? end : score, action);
    }

    [Fact]
    public async Task Decide_WhenWeighingPrisoners_WouldRatherHoldTheEnemysThanHaveItsOwnHeld()
    {
        // Arrange - either way an ally holds one of Sage's Pawns, which counts for nothing
        Prisoner allied = new(Piece(9, LineRules.Pawn, Seat), Ally);
        MoveAction holding = LineRules.Move(0, 1);
        MoveAction held = LineRules.Move(0, 2);
        Prisoner theirs = new(Piece(1, LineRules.Horse, Enemy), Seat);
        Prisoner ours = new(Piece(2, LineRules.Horse, Seat), Enemy);
        ScriptedRules rules = new(
            ImmutableDictionary<GameAction, GameState>.Empty
                .Add(holding, ScriptedRules.State() with { Prisoners = [allied, theirs] })
                .Add(held, ScriptedRules.State() with { Prisoners = [allied, ours] })
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed), Nothing with { Prisoners = 1 })
            .Decide(rules.Request(), this._cancellation);

        // Assert
        Assert.Equal(holding, action);
    }

    [Fact]
    public async Task Decide_WhenWeighingThrones_WouldRatherSitOnAnEnemysThanHaveAnEnemyOnItsOwn()
    {
        // Arrange - either way its ally's Raja sits on its own throne, and a Pawn on an enemy's, neither counting
        MoveAction sitting = LineRules.Move(0, 1);
        MoveAction sat = LineRules.Move(0, 2);
        ScriptedRules rules = new(
            ImmutableDictionary<GameAction, GameState>.Empty
                .Add(sitting, ScriptedRules.State(
                    (1, LineRules.Raja, Seat),
                    (2, LineRules.Raja, Ally),
                    (3, LineRules.Pawn, Seat)
                ))
                .Add(sat, ScriptedRules.State(
                    (0, LineRules.Raja, Enemy),
                    (2, LineRules.Raja, Ally),
                    (3, LineRules.Pawn, Seat),
                    (5, LineRules.Raja, Seat)
                ))
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed), Nothing with { Thrones = 1 })
            .Decide(rules.Request(), this._cancellation);

        // Assert
        Assert.Equal(sitting, action);
    }

    [Theory]
    [InlineData(2, 1, "own")]
    [InlineData(1, 2, "ally's")]
    public async Task Decide_WhenWeighingItsOwnAndItsAllysMaterialApart_KeepsWhicheverWeighsMore(
        double own,
        double ally,
        string kept
    )
    {
        // Arrange - one way it keeps its own Horse and its ally loses theirs; the other, the other way round
        MoveAction keepingOwn = LineRules.Move(0, 1);
        MoveAction keepingAllys = LineRules.Move(0, 2);
        ScriptedRules rules = new(
            ImmutableDictionary<GameAction, GameState>.Empty
                .Add(keepingOwn, ScriptedRules.State((5, LineRules.Horse, Seat), (6, LineRules.Pawn, Enemy)))
                .Add(keepingAllys, ScriptedRules.State((5, LineRules.Horse, Ally), (6, LineRules.Pawn, Enemy)))
        );
        SageWeights weights = Nothing with { Material = new Sided(own, ally, 1) };

        // Act
        GameAction action =
            await new SageBot(new Random(Seed), weights, []).Decide(rules.Request(), this._cancellation);

        // Assert
        Assert.Equal(kept == "own" ? keepingOwn : keepingAllys, action);
    }

    [Fact]
    public async Task Decide_WhenWeighingLeaders_WouldRatherKeepItsOwnThanTheEnemyKeepTheirs()
    {
        // Arrange
        MoveAction ours = LineRules.Move(0, 1);
        MoveAction theirs = LineRules.Move(0, 2);
        ScriptedRules rules = new(
            ImmutableDictionary<GameAction, GameState>.Empty
                .Add(ours, ScriptedRules.State((5, LineRules.Raja, Seat), (6, LineRules.Pawn, Enemy)))
                .Add(theirs, ScriptedRules.State((5, LineRules.Raja, Enemy), (6, LineRules.Pawn, Seat)))
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed), Nothing with { Leaders = 1 })
            .Decide(rules.Request(), this._cancellation);

        // Assert
        Assert.Equal(ours, action);
    }

    [Theory]
    [InlineData("into attack")]
    [InlineData("off guard")]
    public async Task Decide_WhenEveryMoveLeavesItWorseThanStandingStill_StandsStill(string how)
    {
        // Arrange - the user, 2026-12-03: "they are allowed to stand still and that may often be the best move". Its
        // Horse's only move takes it from 2 to 4, beside the enemy Pawn on 5; or, guarding its Pawn on 4 from 3, back
        // to 2, leaving the Pawn to the enemy's on 5
        PassAction pass = new(LineRules.Seat);
        DecisionRequest request = how == "into attack"
            ? LineRules.Request(
                [LineRules.Move(2, 4), pass],
                (2, LineRules.Horse, LineRules.Seat),
                (5, LineRules.Pawn, LineRules.Enemy)
            )
            : LineRules.Request(
                [LineRules.Move(3, 2), pass],
                (3, LineRules.Horse, LineRules.Seat),
                (4, LineRules.Pawn, LineRules.Seat),
                (5, LineRules.Pawn, LineRules.Enemy)
            );

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(pass, action);
    }

    [Fact]
    public async Task Decide_WhenOnlyPassingIsLeft_Passes()
    {
        // Arrange
        ScriptedRules rules = new(ImmutableDictionary<GameAction, GameState>.Empty.Add(Pass, ScriptedRules.State()));

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(rules.Request(), this._cancellation);

        // Assert
        Assert.Equal(Pass, action);
    }

    [Fact]
    public async Task Decide_WhenOfferedAProfit_Accepts()
    {
        // Arrange - worth 3 for 1
        DecisionRequest offered = Ransoms.Offered([20], [10]);

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal("accept", action.Describe().Kind);
    }

    [Theory]
    [InlineData(0, "accept")]
    [InlineData(2, "decline")]
    public async Task Decide_WhenOfferedARansom_WeighsThePositionItWouldLeave(double exposure, string answer)
    {
        // Arrange - its Horse back, worth 3 on the board, but where a Pawn may take it
        DecisionRequest offered = Ransoms.Exposing(Ransoms.Offered([20], [11]), Ransoms.Black);
        SageWeights weights = Nothing with { Material = 1, Exposure = exposure };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal(answer, action.Describe().Kind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public async Task Decide_WhenOfferedARansom_PaysNoHeedToThePointsAcceptingScores(int points)
    {
        // Arrange - its Horse back, but where a Pawn may take it, which no points make up for
        DecisionRequest offered = Ransoms.Exposing(Ransoms.Offered([20], [11]), Ransoms.Black, points);
        SageWeights weights = Nothing with { Score = 1, Material = 1, Exposure = 2 };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal("decline", action.Describe().Kind);
    }

    [Theory]
    [InlineData(12, 0, "accept")]
    [InlineData(12, 5, "decline")]
    [InlineData(14, 0, "accept")]
    [InlineData(14, 5, "decline")]
    [InlineData(11, 0, "accept")]
    [InlineData(11, 5, "decline")]
    public async Task Decide_WhenItsTeamLeadsOnPoints_SendsNoEnemyLeaderNorHeavyPieceNorMoreWorthHome(
        int asked,
        int ours,
        string answer
    )
    {
        // Arrange - Green's Pawn back, for Yellow's Raja, Horse or Elephant, a position no worse as Sage weighs it
        DecisionRequest offered = Ransoms.Leading(
            Ransoms.HoldingYellowsElephant(Ransoms.HoldingYellowsRaja(Ransoms.Offered([21], [asked]))),
            ours
        );

        // Act
        GameAction action = await new SageBot(new Random(Seed), Nothing).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal(answer, action.Describe().Kind);
    }

    [Fact]
    public async Task Decide_WhenItsTeamLeadsOnPoints_StillTakesAnEvenTrade()
    {
        // Arrange - its Horse back for Yellow's Horse
        DecisionRequest offered = Ransoms.Leading(Ransoms.Offered([20], [11]), 5);

        // Act
        GameAction action = await new SageBot(new Random(Seed), Nothing).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal("accept", action.Describe().Kind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Decide_WhenNoGiftIsLeftAndTheTradeLeavesAPieceToBeTaken_OffersNoneHoweverLightlyItWeighsExposure(
        double exposure
    )
    {
        // Arrange - its Horse back, worth 3 on the board, but where a Pawn may take it, for a Horse, the most
        // even trade; a loss next weighs at least what the pieces lost are worth (the user's game of 2026-11-27)
        DecisionRequest request = Ransoms.Exposing(Ransoms.WindowWithout(30), Ransoms.Yellow);
        SageWeights weights = Nothing with { Material = 1, Exposure = exposure };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Ransoms.Done, action);
    }

    [Fact]
    public async Task Decide_WhenItsTurnIsOver_GivesItsAllysPieceBackFirst()
    {
        // Arrange
        DecisionRequest request = Ransoms.Window();

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Green, [new PieceId(30)], []), action);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Play_WhenItMayStillRoll_WeighsTradesOnlyAfterTheBoardAndOnlyWithTimeLeft(bool hasTime, bool offers)
    {
        // Arrange - the ally's piece it would give back, a roll still left it; the decision's time left or not (the
        // user, 2027-01-01: trades are "the absolute lowest priority -- if there is time left after they've
        // considered everything else"; report 86c113e6)
        DecisionRequest window = Ransoms.Window();
        DecisionRequest rolling = window with { LegalActions = window.LegalActions.Add(new RollAction(Ransoms.Black)) };
        GameAction played = new PassAction(Ransoms.Black);
        bool isChosen = false;
        Deadline whole = new(hasTime ? Deadline.Limit : TimeSpan.Zero);

        // Act
        GameAction action = SageBot.Play(
            rolling,
            null,
            new Appraiser(SageWeights.Default),
            _ =>
            {
                isChosen = true;
                return played;
            },
            whole
        );

        // Assert - the board chosen first, either way
        Assert.Equal((true, offers), (isChosen, action is OfferAction));
    }

    [Theory]
    [InlineData(3, 2, true)]
    [InlineData(2, 2, false)]
    [InlineData(1, 2, false)]
    public async Task Decide_WhenAskedToEndTheGame_AgreesOnlyIfItsTeamLeads(int ours, int theirs, bool agrees)
    {
        // Arrange
        DecisionRequest asked = Proposals.Asked(ours, theirs);

        // Act
        GameAction action = await new SageBot(new Random(Seed)).Decide(asked, this._cancellation);

        // Assert
        Assert.Equal(new AnswerEndAction(Proposals.Black, agrees), action);
    }

    [Fact]
    public async Task Decide_WhenCancelled_ThrowsTaskCanceledException()
    {
        // Arrange
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();

        // Act
        Task<GameAction> deciding = new SageBot(new Random(Seed)).Decide(new ChanceRules(0).Request(), cancelled.Token);

        // Assert
        _ = await Assert.ThrowsAsync<TaskCanceledException>(() => deciding);
    }

    [Fact]
    public void Learned_WhenAsked_HasWeightsForChaturaji2027()
    {
        // Arrange - nothing beyond what Sage has learned

        // Act
        ImmutableDictionary<string, SageWeights> learned = SageWeights.Learned;

        // Assert
        Assert.Equal(learned["chaturaji-2027"].Names.Count, learned["chaturaji-2027"].Values.Count);
    }

    [Fact]
    public void Learned_WhenAsked_HasWeightsForTheSmallGrandLegionsBoard()
    {
        // Arrange - nothing beyond what Sage has learned

        // Act
        SageWeights small = SageWeights.Learned["grand-legions-small"];

        // Assert
        Assert.Equal(
            (new Sided(0.7, 1, 1), new Sided(2.6, 2, 2), new Sided(3.9, 3, 3)),
            (small.Material, small.Leaders, small.Thrones)
        );
    }

    [Fact]
    public void Learned_WhenAsked_HasWeightsForTheMediumGrandLegionsBoard()
    {
        // Arrange - nothing beyond what Sage has learned

        // Act
        SageWeights medium = SageWeights.Learned["grand-legions-medium"];

        // Assert
        Assert.Equal(new Sided(2, 2, 2.6), medium.Leaders);
    }

    [Fact]
    public void With_WhenGivenAWeight_ChangesThatOneOnly()
    {
        // Arrange
        SageWeights weights = SageWeights.Default;

        // Act
        SageWeights changed = weights.With(weights.Names.IndexOf("thrones.ally"), 7);

        // Assert
        Assert.Equal(weights with { Thrones = new Sided(3, 7, 3) }, changed);
    }

    [Fact]
    public async Task Decide_WhenItHasLearnedTheRuleset_WeighsAsItLearned()
    {
        // Arrange - learned for these rules, Sage weighs only leaders; else only the score
        MoveAction ours = LineRules.Move(0, 1);
        MoveAction scoring = LineRules.Move(0, 2);
        ScriptedRules rules = new(
            ImmutableDictionary<GameAction, GameState>.Empty
                .Add(ours, ScriptedRules.State((5, LineRules.Raja, Seat)))
                .Add(scoring, ScriptedRules.State() with { Scores = Scored(5) })
        );
        SageBot bot = new(
            new Random(Seed),
            Nothing with { Score = 1 },
            ImmutableDictionary<string, SageWeights>.Empty.Add(rules.Id, Nothing with { Leaders = 1 })
        );

        // Act
        GameAction action = await bot.Decide(rules.Request(), this._cancellation);

        // Assert
        Assert.Equal(ours, action);
    }

    [Fact]
    public async Task Decide_WhenWeighingMobility_LeavesItsPiecesAttackingMoreCells()
    {
        // Arrange - a Pawn on the edge attacks one cell; one step in, two
        MoveAction toEdge = LineRules.Move(4, 7);
        MoveAction inside = LineRules.Move(4, 5);
        DecisionRequest request = LineRules.Request([toEdge, inside], (4, LineRules.Pawn, Seat));
        SageBot bot = new(new Random(Seed), Nothing with { Mobility = 1 }, []);

        // Act
        GameAction action = await bot.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(inside, action);
    }

    [Theory]
    [InlineData("pawns", 4)]
    [InlineData("other", 2)]
    public async Task Decide_WhenWeighingTheRulesetsOwnMeasure_CountsItForEachSide(string measure, int expected)
    {
        // Arrange - taking the enemy's Pawn leaves it fewer; with another measure weighed, the pieces' worth decides
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(3, 4), LineRules.Move(3, 2)],
            (3, LineRules.Horse, Seat),
            (4, LineRules.Pawn, LineRules.Enemy),
            (2, LineRules.Horse, LineRules.Enemy)
        );
        SageWeights weights = Nothing with
        {
            Material = measure == "other" ? 1 : 0,
            Measures = ImmutableSortedDictionary<string, Sided>.Empty.Add(measure, 1),
        };

        // Act
        GameAction action = await new SageBot(new Random(Seed), weights, []).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(LineRules.Move(3, expected), action);
    }

    [Fact]
    public async Task Decide_WhenTheRulesetMeasuresNothing_WeighsWhatElseItWeighs()
    {
        // Arrange - the scripted rules measure nothing of their own
        MoveAction ours = LineRules.Move(0, 1);
        ScriptedRules rules = new(
            ImmutableDictionary<GameAction, GameState>.Empty
                .Add(ours, ScriptedRules.State((5, LineRules.Raja, Seat)))
                .Add(LineRules.Move(0, 2), ScriptedRules.State())
        );
        SageWeights weights = Nothing with
        {
            Leaders = 1,
            Measures = ImmutableSortedDictionary<string, Sided>.Empty.Add("pawns", 100),
        };

        // Act
        GameAction action =
            await new SageBot(new Random(Seed), weights, []).Decide(rules.Request(), this._cancellation);

        // Assert
        Assert.Equal(ours, action);
    }

    [Fact]
    public void With_WhenGivenAMeasuresWeight_ChangesThatOneOnly()
    {
        // Arrange
        SageWeights weights = SageWeights.Default.Weighing(["pawn-progress", "command"]);

        // Act
        SageWeights changed = weights.With(weights.Names.IndexOf("pawn-progress.enemy"), 0.5);

        // Assert
        Assert.Equal(
            (new Sided(0, 0, 0.5), Sided.Alike(0), weights.Material),
            (changed.Measures["pawn-progress"], changed.Measures["command"], changed.Material)
        );
    }

    [Fact]
    public void Weighing_WhenAMeasureIsWeighedAlready_KeepsItsWeight()
    {
        // Arrange
        SageWeights weights = SageWeights.Default with
        {
            Measures = ImmutableSortedDictionary<string, Sided>.Empty.Add("pawn-progress", 2),
        };

        // Act
        SageWeights weighing = weights.Weighing(["pawn-progress", "command"]);

        // Assert
        Assert.Equal(
            [
                .. Sides("score"), .. Sides("material"), .. Sides("leaders"), .. Sides("prisoners"),
                .. Sides("thrones"), "exposure", "chances", .. Sides("mobility"), .. Sides("command"),
                .. Sides("pawn-progress"),
            ],
            weighing.Names
        );
        Assert.Equal(
            (Sided.Alike(0), Sided.Alike(2)),
            (weighing.Measures["command"], weighing.Measures["pawn-progress"])
        );
    }

    [Fact]
    public void WeighingMeasuresOf_WhenTheRulesetMeasures_WeighsItsMeasuresAndElseNothingMore()
    {
        // Arrange - the line rules measure Pawns; the scripted rules, nothing
        LineRules line = new([]);
        ScriptedRules scripted = new([]);

        // Act
        SageWeights measured = SageWeights.Default.WeighingMeasuresOf(line);

        // Assert
        Assert.Equal(
            ("pawns", SageWeights.Default),
            (Assert.Single(measured.Measures.Keys), SageWeights.Default.WeighingMeasuresOf(scripted))
        );
    }

    [Fact]
    public void Equals_WhenTheMeasuresDiffer_IsFalse()
    {
        // Arrange
        SageWeights weights = SageWeights.Default.Weighing(["pawn-progress"]);

        // Act
        bool isEqual = weights.Equals(SageWeights.Default.Weighing(["command"]));

        // Assert
        SageWeights? none = null;
        Assert.Equal(
            (false, false, true),
            (isEqual, weights.Equals(none), weights.Equals(SageWeights.Default.Weighing(["pawn-progress"])))
        );
    }

    [Fact]
    public void Learned_WhenReadAsJson_KeepsMobilityAndTheMeasuresAndEachSidesWeight()
    {
        // Arrange - the score weighed alike, written as one number; mobility and the measure told apart by side
        SageWeights start = SageWeights.Default.Weighing(["pawn-progress"]);
        SageWeights weights = start
            .With(start.Names.IndexOf("mobility.ally"), 0.25)
            .With(start.Names.IndexOf("pawn-progress.enemy"), 0.5);

        // Act
        SageWeights? read = JsonSerializer.Deserialize<SageWeights>(
            JsonSerializer.Serialize(weights, JsonSerializerOptions.Web),
            JsonSerializerOptions.Web
        );

        // Assert
        Assert.Equal((weights, weights.GetHashCode()), (read, read!.GetHashCode()));
    }

    [Fact]
    public void Read_WhenAWeightIsOneNumber_WeighsEverySideSo()
    {
        // Arrange - as weights learned before the sides were told apart were kept
        const string json = """{"score":0.7,"material":{"own":2,"ally":1,"enemy":1.5},"exposure":1,"chances":0}""";

        // Act
        SageWeights? read = JsonSerializer.Deserialize<SageWeights>(json, JsonSerializerOptions.Web);

        // Assert
        Assert.Equal(
            (Sided.FromDouble(0.7), new Sided(2, 1, 1.5), true, false),
            (read?.Score, read?.Material, read?.Score.IsAlike, read?.Material.IsAlike)
        );
    }

    [Fact]
    public void Profile_WhenAsked_IsAPlainAlgorithmCalledSage()
    {
        // Arrange
        SageBot bot = new(new Random(Seed));

        // Act
        BotProfile profile = bot.Profile;

        // Assert
        Assert.Equal((SageBot.BotId, "Sage", false), (profile.Id, profile.Name, profile.UsesAi));
    }

    private static Piece Piece(int id, PieceKindId kind, SeatId owner) => new(new PieceId(id), kind, owner);

    /// <summary>What a sided weight's three are called: "material.own", "material.ally", "material.enemy".</summary>
    private static IEnumerable<string> Sides(string name) => Sided.Sides.Select(side => $"{name}.{side}");

    private static ImmutableDictionary<SeatId, int> Scored(int points) => Scored(Seat, points);

    private static ImmutableDictionary<SeatId, int> Scored(SeatId seat, int points) =>
        ImmutableDictionary<SeatId, int>.Empty.Add(seat, points);
}
