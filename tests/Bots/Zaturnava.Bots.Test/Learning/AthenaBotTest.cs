using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Bots.Learning;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test.Learning;

public sealed class AthenaBotTest
{
    private const int Seed = 7;
    private static readonly MoveAction Take = LineRules.Move(3, 4);
    private static readonly MoveAction Step = LineRules.Move(3, 2);
    private static readonly AnswerEndAction Agree = new(LineRules.Seat, true);
    private static readonly AnswerEndAction Refuse = new(LineRules.Seat, false);

    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Decide_WhenItHasNoNetworkForTheRuleset_PlaysAsSageDoes()
    {
        // Arrange - a Pawn beside an enemy Horse no one guards
        DecisionRequest request = Free();

        // Act
        GameAction action = await new AthenaBot(new Random(Seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Take, action);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Knows_WhenItHasANetworkForTheRulesetOrNot_SaysSo(bool hasNetwork, bool expected)
    {
        // Arrange - without one, it would only play as Sage does (playtest 2026-11-15, D1)
        DecisionRequest request = Free();
        ValueNetworkData network = Taught.Network(request.Rules, (request.State, LineRules.Seat, 1));
        AthenaBot athena = hasNetwork ? Athena(network) : new AthenaBot(new Random(Seed), []);

        // Act
        bool knows = athena.Knows(request.Rules);

        // Assert
        Assert.Equal(expected, knows);
    }

    [Fact]
    public async Task Decide_WhenSteadiedMostlyBySage_TakesWhatSageWould()
    {
        // Arrange - a network, and Sage's judgement counting far more than it
        DecisionRequest request = Free();
        ValueNetworkData network = Taught.Network(request.Rules, (request.State, LineRules.Seat, 1));
        AthenaBot athena = new(
            new Random(Seed),
            ImmutableDictionary<string, ValueNetworkData>.Empty.Add(network.RulesetId, network)
        )
        {
            Steadiness = 1,
        };

        // Act
        GameAction action = await athena.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Take, action);
    }

    [Fact]
    public async Task Decide_WhenItsNetworkIsOfAnotherSize_PlaysAsSageDoes()
    {
        // Arrange
        DecisionRequest request = Free();
        ValueNetworkData network = ValueNetwork.Untrained(3, 2, new Random(Seed)).ToData(request.Rules.Id);

        // Act
        GameAction action = await Athena(network).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Take, action);
    }

    [Fact]
    public async Task Decide_WhenItsNetworkJudgesTakingWorse_StepsAsideInstead()
    {
        // Arrange - taught that taking the Horse loses, and stepping aside wins
        DecisionRequest request = Free();
        ValueNetworkData network = Taught.Network(
            request.Rules,
            (request.Rules.Apply(request.State, Take).State, LineRules.Seat, -1),
            (request.Rules.Apply(request.State, Step).State, LineRules.Seat, 1)
        );

        // Act
        GameAction action = await Athena(network).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Step, action);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decide_WhenItsNetworkLikesAMoveThatGivesAnAllysPieceAway_MakesAnotherIfItCan(bool canElse)
    {
        // Arrange - the user's report of 2026-12-01, #434: commanding its ally's army, taught that stepping the ally's
        // Horse from 2 to 4, beside the enemy Pawn on 5 with nothing guarding it, wins, and stepping to 1 loses; judged
        // by the network alone; or with no other move
        MoveAction away = LineRules.Move(2, 1);
        MoveAction given = LineRules.Move(2, 4);
        DecisionRequest request = LineRules.Request(
            canElse ? [given, away] : [given],
            (2, LineRules.Horse, new SeatId(2)),
            (5, LineRules.Pawn, LineRules.Enemy)
        );
        ValueNetworkData network = Taught.Network(
            request.Rules,
            (request.Rules.Apply(request.State, given).State, LineRules.Seat, 1),
            (request.Rules.Apply(request.State, away).State, LineRules.Seat, -1)
        );
        AthenaBot athena = new(
            new Random(Seed),
            ImmutableDictionary<string, ValueNetworkData>.Empty.Add(network.RulesetId, network)
        )
        {
            Steadiness = 0,
        };

        // Act
        GameAction action = await athena.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(canElse ? away : given, action);
    }

    [Fact]
    public async Task Decide_WhenTakingAGuardedPawnWithItsRajaOnlyLosesIt_StepsAsideInstead()
    {
        // Arrange - an enemy Pawn its other Pawn guards; the network judging taking it a little better
        MoveAction take = LineRules.Move(3, 4);
        DecisionRequest request = LineRules.Request(
            [take, Step],
            (3, LineRules.Raja, LineRules.Seat),
            (4, LineRules.Pawn, LineRules.Enemy),
            (5, LineRules.Pawn, LineRules.Enemy)
        );
        ValueNetworkData network = Taught.Network(
            request.Rules,
            (request.Rules.Apply(request.State, take).State, LineRules.Seat, 0.1),
            (request.Rules.Apply(request.State, Step).State, LineRules.Seat, 0)
        );

        // Act
        GameAction action = await Athena(network).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Step, action);
    }

    [Theory]
    [InlineData(20, 5, true)]
    [InlineData(5, 20, false)]
    public async Task Decide_WhenAskedToEndTheGameAndPlayingOnIsJudgedEven_AgreesOnlyIfItsTeamLeads(
        int ours,
        int theirs,
        bool agrees
    )
    {
        // Arrange
        DecisionRequest request = LineRules.Request([Agree, Refuse], (3, LineRules.Pawn, LineRules.Seat));
        GameState state = request.State with
        {
            Scores = ImmutableDictionary<SeatId, int>.Empty.Add(new SeatId(2), ours).Add(LineRules.Enemy, theirs),
            Proposal = new EndProposal(LineRules.Enemy, false, LineRules.Seat, null),
        };
        ValueNetworkData network = Taught.Network(request.Rules, (state, LineRules.Seat, 0));

        // Act
        GameAction action = await Athena(network).Decide(request with { State = state }, this._cancellation);

        // Assert
        Assert.Equal(new AnswerEndAction(LineRules.Seat, agrees), action);
    }

    [Fact]
    public async Task Decide_WhenItsAllyAsksToEndALostGameAndItHasNothingLeft_AgreesThoughItsNetworkWouldPlayOn()
    {
        // Arrange - behind, nothing of its own on the board, its ally proposing; the network sure playing on wins (the
        // user's report of 2026-11-29, #437: Athena, with one Guard left about to be taken, would rather play on)
        DecisionRequest request = LineRules.Request([Agree, Refuse], (5, LineRules.Pawn, LineRules.Enemy));
        GameState state = request.State with
        {
            Scores = ImmutableDictionary<SeatId, int>.Empty.Add(new SeatId(2), 5).Add(LineRules.Enemy, 20),
            Proposal = new EndProposal(new SeatId(2), false, LineRules.Seat, null),
        };
        ValueNetworkData network = Taught.Network(request.Rules, (state, LineRules.Seat, 1));

        // Act
        GameAction action = await Athena(network).Decide(request with { State = state }, this._cancellation);

        // Assert
        Assert.Equal(Agree, action);
    }

    [Fact]
    public async Task Decide_WhenAskedToEndAGameItHasNoNetworkFor_AnswersAsSageDoes()
    {
        // Arrange - its team behind, by less than it may hope to take back
        DecisionRequest asked = Proposals.Asked(19, 20);

        // Act
        GameAction action = await new AthenaBot(new Random(Seed)).Decide(asked, this._cancellation);

        // Assert
        Assert.Equal(new AnswerEndAction(Proposals.Black, false), action);
    }

    [Fact]
    public async Task Decide_WhenCancelled_ThrowsTaskCanceledException()
    {
        // Arrange
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();

        // Act
        Task decided = new AthenaBot(new Random(Seed)).Decide(Free(), cancelled.Token);

        // Assert
        _ = await Assert.ThrowsAsync<TaskCanceledException>(() => decided);
    }

    [Fact]
    public void Profile_WhenAsked_IsAFreeAiCalledAthena()
    {
        // Act
        BotProfile profile = new AthenaBot(new Random(Seed)).Profile;

        // Assert
        Assert.Equal(
            (AthenaBot.BotId, "Athena", true, false),
            (profile.Id, profile.Name, profile.UsesAi, profile.IsPaid)
        );
    }

    private static DecisionRequest Free() =>
        LineRules.Request([Take, Step], (3, LineRules.Pawn, LineRules.Seat), (4, LineRules.Horse, LineRules.Enemy));

    private static AthenaBot Athena(ValueNetworkData network) =>
        new(new Random(Seed), ImmutableDictionary<string, ValueNetworkData>.Empty.Add(network.RulesetId, network));
}
