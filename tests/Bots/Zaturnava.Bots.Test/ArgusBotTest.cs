using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class ArgusBotTest
{
    private const int Tries = 20;
    private static readonly SeatId Mine = LineRules.Seat;
    private static readonly SeatId Theirs = LineRules.Enemy;
    private static readonly SeatId Ally = new(2);

    /// <summary>The enemy whose turn comes after the ally's.</summary>
    private static readonly SeatId Last = new(3);
    private static readonly GameAction Pass = new PassAction(Mine);

    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Decide_WhenItWouldPassItsTurn_GivesItsAllysPieceBackFirst()
    {
        // Arrange - passing, it gets no window to offer after
        DecisionRequest request = Ransoms.Passing();

        // Act
        GameAction action = await new ArgusBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Green, [new PieceId(30)], []), action);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, false)]
    public async Task Decide_WhenTakingABoatLeavesAPawnToBeTaken_TakesOnlyIfThePawnIsWorthKeepingLess(
        int pawn,
        bool takes
    )
    {
        // Arrange - the Elephant on 3 guards the Pawn on 4 from the enemy Raja; it may take the enemy Boat (1),
        // scoring 4, but leaving the Pawn to the Raja
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(3, 1)],
            (3, LineRules.Elephant, Mine),
            (4, LineRules.Pawn, Mine),
            (1, LineRules.Boat, Theirs),
            (5, LineRules.Raja, Theirs)
        );
        DecisionRequest weighed = request with
        {
            Rules = new LineRules(request.LegalActions)
            {
                Keeping = ScoringRules.Worth.SetItem(LineRules.Pawn, pawn),
            },
        };

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(weighed);

        // Assert
        Assert.Equal([takes ? LineRules.Move(3, 1) : Pass], chosen);
    }

    [Fact]
    public async Task Decide_WhenTakingWouldLoseMoreThanItGains_DoesNotTake()
    {
        // Arrange - the Pawn on 2 is guarded by the Pawn on 3, which would take the Horse back
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(0, 2)],
            (0, LineRules.Horse, Mine),
            (2, LineRules.Pawn, Theirs),
            (3, LineRules.Pawn, Theirs)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([Pass], chosen);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0.25, false)]
    public async Task Decide_WhenATakingIsEvenOnlyIfItsGuardTakesBack_TakesOnlyIfTheDiceSurelyLetItsGuardMove(
        double pace,
        bool takes
    )
    {
        // Arrange - the Elephant on 0 may take the Horse on 2 (3), where the enemy Pawn on 3 would take the Elephant
        // (4) and the Pawn on 1 take back (1): even, if the Pawn surely may; at a quarter of a move a turn, a loss (the
        // user's games of 2026-11-27: Argus sent the user's Rook among Red's Horses, counting on a guard's die)
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(0, 2)],
            (0, LineRules.Elephant, Mine),
            (1, LineRules.Pawn, Mine),
            (2, LineRules.Horse, Theirs),
            (3, LineRules.Pawn, Theirs)
        );
        DecisionRequest paced = request with { Rules = new LineRules(request.LegalActions) { Pace = pace } };

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(paced);

        // Assert
        Assert.Equal([takes ? LineRules.Move(0, 2) : Pass], chosen);
    }

    [Fact]
    public async Task Decide_WhenTakingGainsMoreThanItLoses_Takes()
    {
        // Arrange - a Horse for a Pawn, rather than a retreat
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(1, 0), LineRules.Move(1, 2)],
            (1, LineRules.Pawn, Mine),
            (2, LineRules.Horse, Theirs),
            (3, LineRules.Pawn, Theirs)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([LineRules.Move(1, 2)], chosen);
    }

    [Fact]
    public async Task Decide_WhenAPieceIsAttacked_MovesItAway()
    {
        // Arrange
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(0, 1), LineRules.Move(4, 3)],
            (0, LineRules.Pawn, Mine),
            (4, LineRules.Horse, Mine),
            (5, LineRules.Pawn, Theirs)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([LineRules.Move(4, 3)], chosen);
    }

    [Fact]
    public async Task Decide_WhenAPieceGuardsAnAttackedOne_KeepsItThere()
    {
        // Arrange - the Pawn on 3 makes taking the Horse on 4 cost the Horse that takes it
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(3, 2)],
            (3, LineRules.Pawn, Mine),
            (4, LineRules.Horse, Mine),
            (5, LineRules.Horse, Theirs)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([Pass], chosen);
    }

    [Fact]
    public async Task Decide_WhenAnEnemyRajaCouldTakeAnyPieceOnItsThrone_PutsNoneThereAlone()
    {
        // Arrange - the Raja on 1 would take a Pawn on the throne, and enter it all the same; stepping aside instead
        // gains nothing over standing still
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(5, 6), LineRules.Move(5, 0)],
            (1, LineRules.Raja, Theirs),
            (5, LineRules.Pawn, Mine)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([Pass], chosen);
    }

    [Fact]
    public async Task Decide_WhenAnEnemyRajaCouldTakeItsLonePieceOnItsThrone_SavesThePieceAtLeast()
    {
        // Arrange - the Raja on 1 enters the throne either way; on it, the Pawn would be lost too
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(0, 7)],
            (0, LineRules.Pawn, Mine),
            (1, LineRules.Raja, Theirs)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([LineRules.Move(0, 7)], chosen);
    }

    [Fact]
    public async Task Decide_WhenOnlyAnEnemyPawnCouldReachItsEmptyThrone_LeavesItEmpty()
    {
        // Arrange - a Pawn on the throne would only be taken
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(5, 0)],
            (1, LineRules.Pawn, Theirs),
            (5, LineRules.Pawn, Mine)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([Pass], chosen);
    }

    [Fact]
    public async Task Decide_WhenItMayHandItsTurnToAnAlly_KeepsIt()
    {
        // Arrange
        DecisionRequest request = LineRules.Request([Pass, new HandOverAction(Mine, Ally)], (3, LineRules.Pawn, Mine));

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([Pass], chosen);
    }

    [Fact]
    public async Task Decide_WhenMovesWorthNoMoreThanPassingOnlyMove_StandsStill()
    {
        // Arrange - the user (2026-12-04): bots moved when "they didn't need to move at all"
        DecisionRequest request = LineRules.Request(
            [Pass, LineRules.Move(3, 2), LineRules.Move(3, 4)],
            (3, LineRules.Pawn, Mine)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([Pass], chosen);
    }

    [Fact]
    public async Task Decide_WhenActionsAreWorthTheSameAndNoneIsAPass_PicksAmongThem()
    {
        // Arrange
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(3, 2), LineRules.Move(3, 4)],
            (3, LineRules.Pawn, Mine)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([LineRules.Move(3, 2), LineRules.Move(3, 4)], chosen);
    }

    [Theory]
    [InlineData(new[] { 20 }, new[] { 10 }, "accept")]
    [InlineData(new[] { 21 }, new[] { 11 }, "decline")]
    public async Task Decide_WhenOfferedARansom_AcceptsIfItIsWithinAPointOfEven(int[] given, int[] asked, string answer)
    {
        // Arrange - worth 3 for 1; 1 for 3
        DecisionRequest offered = Ransoms.Offered([.. given], [.. asked]);

        // Act
        GameAction action = await new ArgusBot(new Random(1)).Decide(offered, this._cancellation);

        // Assert
        Assert.Equal(answer, action.Describe().Kind);
    }

    [Theory]
    [InlineData(false, "accept")]
    [InlineData(true, "decline")]
    public async Task Decide_WhenOfferedAPieceBackWhereItWouldBeTaken_Declines(bool isExposed, string answer)
    {
        // Arrange - its Horse back for Yellow's: even, unless the Horse comes back where a Pawn may take it
        DecisionRequest offered = Ransoms.Offered([20], [11]);
        DecisionRequest request = isExposed
            ? Ransoms.Exposing(offered, Ransoms.Black)
            : offered;

        // Act
        GameAction action = await new ArgusBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(answer, action.Describe().Kind);
    }

    [Theory]
    [InlineData(3, null, "accept")]
    [InlineData(1, null, "decline")]
    [InlineData(1, 3, "decline")]
    public async Task Decide_WhenOfferedAPieceBackThatMovesBeforeItsAttacker_Accepts(
        int turn,
        int? regent,
        string answer
    )
    {
        // Arrange - its Horse back where Yellow's Pawn may take it: but, on seat 3's turn, seat 0 moves next and saves
        // it; not so on Yellow's, whoever plays it
        DecisionRequest request = Ransoms.Exposing(
            Ransoms.Offered([20], [11]),
            Ransoms.Black,
            turn: new SeatId(turn),
            regent: regent is { } seat ? new SeatId(seat) : null
        );

        // Act
        GameAction action = await new ArgusBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(answer, action.Describe().Kind);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Decide_WhenNoGiftIsLeft_OffersTheBestTradeUnlessItLeavesAPieceToBeTaken(
        bool isExposed,
        bool offers
    )
    {
        // Arrange - a Horse for its Horse back, the most even trade, loses nothing, unless the Horse comes back
        // where a Pawn may take it
        DecisionRequest window = Ransoms.WindowWithout(30);
        DecisionRequest request = isExposed
            ? Ransoms.Exposing(window, Ransoms.Yellow)
            : window;
        OfferAction best = new(Ransoms.Black, Ransoms.Yellow, [new PieceId(11)], [new PieceId(20)]);

        // Act
        GameAction action = await new ArgusBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(offers ? best : Ransoms.Done, action);
    }

    [Fact]
    public async Task Decide_WhenItsTurnIsOver_GivesItsAllysPieceBack()
    {
        // Arrange
        DecisionRequest request = Ransoms.Window();

        // Act
        GameAction action = await new ArgusBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new OfferAction(Ransoms.Black, Ransoms.Green, [new PieceId(30)], []), action);
    }

    [Fact]
    public async Task Decide_WhenNothingFairIsLeftToOfferAndItHasNoThrone_IsDone()
    {
        // Arrange
        DecisionRequest request = Ransoms.WindowWithout(30, 20, 21);

        // Act
        GameAction action = await new ArgusBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(Ransoms.Done, action);
    }

    [Fact]
    public async Task Decide_WhenCancelled_ThrowsTaskCanceledException()
    {
        // Arrange
        DecisionRequest request = Ransoms.Window();
        ArgusBot bot = new(new Random(1));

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
            (0, LineRules.Horse, Mine),
            (3, LineRules.Raja, Last),
            (7, LineRules.Boat, Ally)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([LineRules.Move(0, 1)], chosen);
    }

    [Theory]
    [InlineData(3, "aside")]
    [InlineData(1, "either")]
    public async Task Decide_WhenAPieceBlocksAnAllysAttack_MovesItOutOfTheWayUnlessTheEnemyMovesFirst(
        int enemy,
        string chosen
    )
    {
        // Arrange - the Horse on 5 cuts the ally's Boat on 7 off from an enemy Raja on 3; the enemy moving before the
        // ally escapes first (the user's report of 2026-11-29, #452: Argus sent Black's Rook beside Red's Raja, Red
        // to move before Black, and Red's Raja took it)
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(5, 6), LineRules.Move(5, 1)],
            (5, LineRules.Horse, Mine),
            (3, LineRules.Raja, new SeatId(enemy)),
            (7, LineRules.Boat, Ally)
        );

        // Act
        ImmutableHashSet<GameAction> choices = await Choices(request);

        // Assert
        Assert.Equal(
            chosen == "aside" ? [LineRules.Move(5, 1)] : [LineRules.Move(5, 1), LineRules.Move(5, 6)],
            choices
        );
    }

    [Fact]
    public async Task Decide_WhenItCouldTakeWhatItsAllyThreatens_TakesItItself()
    {
        // Arrange - the enemy Raja on 3 is in the line of the ally's Boat on 7, and next to the Horse
        DecisionRequest request = LineRules.Request(
            [LineRules.Move(2, 1), LineRules.Move(2, 3)],
            (2, LineRules.Horse, Mine),
            (3, LineRules.Raja, Theirs),
            (7, LineRules.Boat, Ally)
        );

        // Act
        ImmutableHashSet<GameAction> chosen = await Choices(request);

        // Assert
        Assert.Equal([LineRules.Move(2, 3)], chosen);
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
        GameAction action = await new ArgusBot(new Random(1)).Decide(asked, this._cancellation);

        // Assert
        Assert.Equal(new AnswerEndAction(Proposals.Black, agrees), action);
    }

    [Fact]
    public void Profile_WhenAsked_IsAPlainAlgorithmCalledArgus()
    {
        // Arrange
        ArgusBot bot = new(new Random(1));

        // Act
        BotProfile profile = bot.Profile;

        // Assert
        Assert.Equal((ArgusBot.BotId, "Argus", false), (profile.Id, profile.Name, profile.UsesAi));
    }

    /// <summary>Every action the bot chooses, over many tries with different seeds.</summary>
    private static async Task<ImmutableHashSet<GameAction>> Choices(DecisionRequest request)
    {
        GameAction[] chosen = await Task.WhenAll(
            Enumerable.Range(0, Tries)
                .Select(seed => new ArgusBot(new Random(seed)).Decide(request, CancellationToken.None))
        );
        return [.. chosen];
    }
}
