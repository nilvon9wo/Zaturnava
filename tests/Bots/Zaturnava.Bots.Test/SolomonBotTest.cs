using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class SolomonBotTest
{
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(new[] { 20 }, new[] { 10 }, "accept")]
    [InlineData(new[] { 20, 21 }, new[] { 30 }, "accept")]
    [InlineData(new[] { 21 }, new[] { 11 }, "decline")]
    public async Task Decide_WhenOfferedARansom_AcceptsIfItIsWithinAPointOfEven(
        int[] given,
        int[] asked,
        string answer
    )
    {
        // Arrange - worth 3 for 2; 4 for 5; 1 for 3
        DecisionRequest offered = Ransoms.Offered([.. given], [.. asked]);

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal(answer, action.Describe().Kind);
    }

    [Fact]
    public async Task Decide_WhenAskedForAnEnemyLeader_DeclinesEvenWithinAPoint()
    {
        // Arrange - its Horse and Green's Pawn back, worth 4, for Yellow's Raja, worth 5
        DecisionRequest offered = Ransoms.HoldingYellowsRaja(Ransoms.Offered([20, 21], [12]));

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal("decline", action.Describe().Kind);
    }

    [Fact]
    public async Task Decide_WhenAskedForAnEnemyHeavyPiece_DeclinesEvenWithinAPoint()
    {
        // Arrange - its Horse back, worth 3, for Yellow's Elephant, as dangerous as a Rook, worth 4
        DecisionRequest offered = Ransoms.HoldingYellowsElephant(Ransoms.Offered([20], [14]));

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal("decline", action.Describe().Kind);
    }

    [Theory]
    [InlineData(1, "decline")]
    [InlineData(5, "accept")]
    public async Task Decide_WhenAnEvenTradeWouldSendAPieceHomeToPenInItsAllysBoat_DeclinesIt(int home, string answer)
    {
        // Arrange - Black's Horse for Yellow's, even; home on cell 1, the Horse leaves Green's Boat one cell to go to
        DecisionRequest offered = Ransoms.Trapping(Ransoms.Offered([20], [11]), home);

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal(answer, action.Describe().Kind);
    }

    [Fact]
    public async Task Decide_WhenAnEnemyLeadersTradeIsEvenOnlyWithPoints_DeclinesForItWeighsWorthAlone()
    {
        // Arrange - worth 4 back, and a point for sending the Raja home, for the Raja's 5
        DecisionRequest offered =
            Ransoms.ScoringRansoms(Ransoms.HoldingYellowsRaja(Ransoms.Offered([20, 21], [12])), 1);

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal("decline", action.Describe().Kind);
    }

    [Theory]
    [InlineData("pawn", "horse", true)]
    [InlineData("horse", "pawn", false)]
    public async Task Decide_WhenAnEvenTradeIsOpen_OffersItOnlyIfItsTeamIsBehindOnTheBoard(
        string ours,
        string theirs,
        bool offers
    )
    {
        // Arrange - no ally's piece to give back; a Horse for a Horse, worth the same to both
        DecisionRequest request =
            Ransoms.On(Ransoms.WindowWithout(30), (ours, Ransoms.Black), (theirs, Ransoms.Yellow));
        OfferAction even = new(Ransoms.Black, Ransoms.Yellow, [new PieceId(11)], [new PieceId(20)]);

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(offers, action == even);
    }

    [Fact]
    public async Task Decide_WhenItWouldPassItsTurn_GivesItsAllysPieceBackFirst()
    {
        // Arrange - passing, it gets no window to offer after
        DecisionRequest request = Ransoms.Passing();

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Green, [new PieceId(30)], []), action);
    }

    [Fact]
    public async Task Decide_WhenItsTurnIsOver_GivesItsAllysPieceBackFirst()
    {
        // Arrange
        DecisionRequest request = Ransoms.Window();

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Green, [new PieceId(30)], []), action);
    }

    [Fact]
    public async Task Decide_WhenNoGiftIsLeft_OffersTheMostValuableEvenTrade()
    {
        // Arrange - a Horse for a Horse, rather than a Pawn for a Pawn
        DecisionRequest request = Ransoms.WindowWithout(30);

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Yellow, [new PieceId(11)], [new PieceId(20)]), action);
    }

    [Fact]
    public async Task Decide_WhenTheEnemyDeclinedAnyOfferLately_OffersItNothingElse()
    {
        // Arrange - Yellow declined the Minister 10 for Green's Pawn 21: the even Horse for Horse is not asked either
        DecisionRequest request = Ransoms.Declined(
            Ransoms.WindowWithout(30),
            Ransoms.Offer(Ransoms.Yellow, [10], [21]),
            1,
            Position.Empty
        );

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Ransoms.Done, action);
    }

    [Fact]
    public async Task Decide_WhenItDeclinedTheEnemysOfferLately_StillOffersTheEnemyAnEvenTrade()
    {
        // Arrange - it declined Yellow's Horse 20 for its Minister 10: its own offers to Yellow were not declined
        DecisionRequest request = Ransoms.Declined(
            Ransoms.WindowWithout(30),
            new RansomOffer(Ransoms.Yellow, Ransoms.Black, [new PieceId(20)], [new PieceId(10)]),
            1,
            Position.Empty
        );

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Yellow, [new PieceId(11)], [new PieceId(20)]), action);
    }

    [Fact]
    public async Task Decide_WhenAnEnemyDeclinedLately_StillGivesItsAllyBackItsPiece()
    {
        // Arrange
        DecisionRequest request = Ransoms.Declined(
            Ransoms.Window(),
            Ransoms.Offer(Ransoms.Yellow, [11], [20]),
            1,
            Position.Empty
        );

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Green, [new PieceId(30)], []), action);
    }

    [Fact]
    public async Task Decide_WhenNothingFairIsLeftToOffer_IsDone()
    {
        // Arrange - no ally's prisoner to give back, and no pair alike in worth
        DecisionRequest request = Ransoms.WindowWithout(30, 20, 21);

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Ransoms.Done, action);
    }

    [Fact]
    public async Task Decide_WhenItsAllysPrisonerMayNotGoHomeYet_OffersAnEvenTradeInstead()
    {
        // Arrange - Green's Raja, taken by its own team, waits until every seat has had a turn
        DecisionRequest request = Ransoms.WindowWaiting([], [30]);

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Yellow, [new PieceId(11)], [new PieceId(20)]), action);
    }

    [Fact]
    public async Task Decide_WhenThePrisonersItWouldAskForMayNotGoHomeYet_IsDone()
    {
        // Arrange - no ally's prisoner to give back, and its team's held by Yellow both wait
        DecisionRequest request = Ransoms.WindowWaiting([30], [20, 21]);

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Ransoms.Done, action);
    }

    [Fact]
    public async Task Decide_WhenItsAllyHasRetired_GivesItNothingBack()
    {
        // Arrange
        DecisionRequest window = Ransoms.Window();
        DecisionRequest request = window with { State = window.State with { Retired = [Ransoms.Green] } };

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Yellow, [new PieceId(11)], [new PieceId(20)]), action);
    }

    [Fact]
    public async Task Decide_WhenItHasOfferedThisTurn_IsDone()
    {
        // Arrange
        DecisionRequest request = Ransoms.Window(Ransoms.Offer(Ransoms.Green, [30], []));

        // Act
        GameAction action = await new SolomonBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Ransoms.Done, action);
    }

    [Fact]
    public async Task Decide_WhenCancelled_ThrowsTaskCanceledException()
    {
        // Arrange
        DecisionRequest request = Ransoms.Window();
        SolomonBot bot = new(new Random(1));

        // Act
        Task<GameAction> deciding = bot.Decide(request, new CancellationToken(canceled: true));

        // Assert
        _ = await Assert.ThrowsAsync<TaskCanceledException>(() => deciding);
    }

    [Fact]
    public async Task Decide_WhenAMoveWouldBlockAnAllysAttack_MovesElsewhere()
    {
        // Arrange - the ally's Boat on 7 has the Raja on 3 of the enemy moving after the ally in its line, which the
        // Horse would cut on 5
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(0, 1), LineRules.Move(0, 5)],
            (0, LineRules.Horse, LineRules.Seat),
            (3, LineRules.Raja, new SeatId(3)),
            (7, LineRules.Boat, new SeatId(2))
        );

        // Act
        GameAction[] chosen = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(seed => new SolomonBot(new Random(seed)).Decide(request, this._cancellation))
        );

        // Assert
        Assert.Equal([LineRules.Move(0, 1)], chosen.ToImmutableHashSet());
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
        GameAction action = await new SolomonBot(new Random(1)).Decide(asked, this._cancellation);

        // Assert
        Assert.Equal(new AnswerEndAction(Proposals.Black, agrees), action);
    }

    [Fact]
    public void Profile_WhenAsked_IsAPlainAlgorithmCalledSolomon()
    {
        // Arrange
        SolomonBot bot = new(new Random(1));

        // Act
        BotProfile profile = bot.Profile;

        // Assert
        Assert.Equal((SolomonBot.BotId, "Solomon", false), (profile.Id, profile.Name, profile.UsesAi));
    }
}
