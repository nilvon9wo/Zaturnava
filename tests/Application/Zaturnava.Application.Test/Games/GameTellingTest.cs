using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Games;

public sealed class GameTellingTest
{
    private static readonly Chaturaji2027Rules Rules = new();
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SeatId Red = new(3);
    private static readonly Piece Horse = new(new PieceId(9), Chaturaji2027Pieces.Horse, Black);
    private static readonly Piece Pawn = new(new PieceId(20), Chaturaji2027Pieces.Pawn, Yellow);
    private static readonly Piece RedRaja = new(new PieceId(27), Chaturaji2027Pieces.Raja, Red);

    [Fact]
    public void LatestOf_WhenTheGameOpens_TellsOfTheRollOff()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(
            new RollOffRolled(Black, 5),
            new RollOffRolled(Yellow, 5),
            new RollOffRolled(Green, 5),
            new RollOffRolled(Red, 2),
            new RollOffTied([Black, Yellow, Green]),
            new RollOffWon(Yellow, 6)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "rolled-off 0: Black rolled 5 to see who goes first.",
                "rolled-off 1: Yellow rolled 5 to see who goes first.",
                "rolled-off 2: Green rolled 5 to see who goes first.",
                "rolled-off 3: Red rolled 2 to see who goes first.",
                "rolled-off 0: Black, Yellow and Green rolled highest together, and roll again.",
                "rolled-off 1: Yellow goes first, with the 6 (Pawn or Raja) they rolled.",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhileTheArmiesAreDrafted_TellsOfEachStepMarkingTheSquareItWasOn()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(
            new PalacePlaced(Black, Cell("b2")),
            new ThroneSet(Black, Cell("a1")),
            new PieceDrafted(Black, Chaturaji2027Pieces.Horse, Cell("b1"), 3),
            new PieceDrafted(Black, Chaturaji2027Pieces.Pawn, Cell("c1"), 1),
            new PieceUndrafted(Black, Chaturaji2027Pieces.Horse, Cell("b1"), 3),
            new RestrictionLifted(Black, Chaturaji2027Pieces.Pawn, Cell("c1"), LiftKind.Area, 2),
            new RestrictionLifted(Black, Chaturaji2027Pieces.Pawn, Cell("c1"), LiftKind.Movement, 1),
            new DraftFinished(Black, 1),
            new ArmyFilledAtRandom(Yellow, 1),
            new DraftFinished(Yellow, 0),
            new ArmyFilledAtRandom(Green, 3),
            new ArmyFilledAtRandom(Red, 0),
            new ArmiesCopied(Red)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "drafted 0: Black placed their palace about b2. at b2",
                "drafted 0: Black set their throne on a1. at a1",
                "drafted 0: Black placed their new Horse on b1, paying 3 points. at b1",
                "drafted 0: Black placed their new Pawn on c1, paying 1 point. at c1",
                "drafted 0: Black took back their Horse from b1, getting back 3 points. at b1",
                "drafted 0: Black lifted their Pawn's limit on where it goes on c1, paying 2 points. at c1",
                "drafted 0: Black lifted their Pawn's limit on how it moves on c1, paying 1 point. at c1",
                "drafted 0: Black is done drafting, and keeps 1 point to start with.",
                "drafted 1: Yellow had the rest of their army filled at random, gaining 1 piece.",
                "drafted 1: Yellow is done drafting, and keeps 0 points to start with.",
                "drafted 2: Green had the rest of their army filled at random, gaining 3 pieces.",
                "drafted 3: Red had the rest of their army filled at random, gaining no more pieces.",
                "drafted 3: Red drafted for everyone: every other army is drafted alike.",
            ],
            log.Select(happened => happened.To is { } to
                ? $"{Told(happened)} at {Rules.Topology.NameOf(new CellId(to))}"
                : Told(happened)
            )
        );
    }

    [Fact]
    public void LatestOf_WhenAFaceOffIsCalled_TellsWhoCalledItAndWhichLeadersTookEachOther()
    {
        // Arrange
        Piece blackRaja = new(new PieceId(1), Chaturaji2027Pieces.Raja, Black);
        GameSnapshot snapshot = Snapshot(new LeadersFacedOff(blackRaja, RedRaja, Black, Cell("d1"), Cell("h4")));

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert - both leaders' cells named, so that the page marks both emptied
        Assert.Equal(
            [
                "moved 0: Black called a face-off: their Raja and Red's Raja each take the other. "
                    + $"{Cell("d1").Value}-{Cell("h4").Value}",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhenThingsHappened_TellsOfEachInTheRulesetsNames()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(
            new DiceRolled(Black, [2, 5]),
            new PieceMoved(Horse, Cell("b1"), Cell("c3"), Black),
            new PieceCaptured(Pawn, Black, 1),
            new DiceForfeited(Black, [5]),
            new TurnPassed(Black, Yellow),
            new PieceMoved(Pawn, Cell("h2"), Cell("g2"), Yellow),
            new DiceForfeited(Yellow, [1, 3]),
            new TurnPassed(Yellow, Green)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "rolled 0: Black rolled 2 (Horse) and 5 (Pawn or Raja).",
                "moved 0: Black moved their Horse from b1 to c3. 1-18",
                "captured 0: Black took Yellow's Pawn (+1).",
                "forfeited 0: Black could move nothing with 5 (Pawn or Raja), so lost it.",
                "passed 1: Yellow to play.",
                "moved 1: Yellow moved their Pawn from h2 to g2, without rolling. 15-14",
                "forfeited 1: Yellow could move nothing with 1 (Boat) and 3 (Elephant), so lost them.",
                "passed 2: Green to play.",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhenPawnsSwap_TellsWhoseSwappedWhereAndWhetherRolled()
    {
        // Arrange
        Piece blackPawn = new(new PieceId(10), Chaturaji2027Pieces.Pawn, Black);
        Piece greenPawn = new(new PieceId(30), Chaturaji2027Pieces.Pawn, Green);
        Piece redPawn = new(new PieceId(40), Chaturaji2027Pieces.Pawn, Red);
        GameSnapshot snapshot = Snapshot(
            new DiceRolled(Black, [5]),
            new PawnsSwapped(blackPawn, greenPawn, Cell("c4"), Cell("c5"), Black),
            new TurnPassed(Black, Yellow),
            new PawnsSwapped(Pawn, redPawn, Cell("h4"), Cell("g4"), Yellow)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "rolled 0: Black rolled 5 (Pawn or Raja).",
                "moved 0: Black swapped their Pawn on c4 with Green's Pawn on c5, back to back. 26-34",
                "passed 1: Yellow to play.",
                "moved 1: Yellow swapped their Pawn on h4 with Red's Pawn on g4, back to back, without rolling. 31-30",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhenCommandOfArmiesChanges_TellsWhoControlsWhoseAndHowFar()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(
            new CommandBegun(Green, Black, CommandBasis.Regency),
            new CommandBegun(Green, Black, CommandBasis.AllyThrone),
            new CommandBegun(Yellow, Black, CommandBasis.EnemyThrone),
            new CommandBegun(Red, Yellow, CommandBasis.LeaderlessAlly),
            new CommandEnded(Yellow, Black),
            new EmpireBegun([Black, Green]),
            new EmpireEnded([Black, Green])
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "command 2: Green now has complete control of Black's army, for the rest of Black's turn.",
                "command 2: Green now has partial control of Black's army: with their Raja on Black's throne, they "
                    + "move it on their own turns, and may play Black's turns, if Black lets them.",
                "command 1: Yellow now has partial control of Black's army: with their Raja on Black's throne, they "
                    + "move it on their own turns, and make the second move of Black's.",
                "command 3: Red now has partial control of Yellow's army: as Yellow has no Raja, they move it on "
                    + "their own turns, and may play Yellow's turns, if Yellow lets them.",
                "command 1: Yellow no longer controls Black's army.",
                "empire 0: Black and Green now rule an empire: no enemy Raja is left on the board, and one of them "
                    + "commands an ally's army. It scores only as the last enemy Raja is taken, so no one scores for "
                    + "it now.",
                "empire 0: Black and Green's empire is over.",
            ],
            log.Select(Told)
        );
        Assert.Equal([false, false, false, false, true, false, true], log.Select(happened => happened.IsOver));
    }

    [Fact]
    public void LatestOf_WhenARajaEscapesOrGoesHome_SaysWhoseLeaderItIs()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(
            new PieceEscaped(RedRaja, Cell("h4"), Yellow),
            new PieceReturned(RedRaja, Cell("h4")),
            new PieceReturned(Pawn, Cell("a7"))
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [(Red.Value, true), (Red.Value, true), (Yellow.Value, false)],
            log.Select(happened => (happened.Owner.GetValueOrDefault(), happened.IsLeader))
        );
    }

    [Fact]
    public void LatestOf_WhenAPlayerIsAway_TellsOfTheVotesAndEachTurnTheyMissed()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(
            new AwayVoted(Yellow, Black, true),
            new AwayVoted(Red, Black, false),
            new TurnPassedAway(Black, 1, 3),
            new TurnPassedAway(Black, 3, 3)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "away 1: Yellow would stop waiting for Black.",
                "away 3: Red will keep waiting for Black.",
                "away 0: Black is away, so passes: 1 of 3 turns missed in a row.",
                "away 0: Black is away, so passes: 3 of 3 turns missed in a row. Black has given up their turns, "
                    + "until they rejoin.",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhenAPieceIsCaptured_SaysWhoseItWasAndWhetherItLed()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(new PieceCaptured(RedRaja, Black, 5), new PieceCaptured(Pawn, Black, 1));

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [(3, true), (1, false)],
            log.Select(captured => (captured.Owner.GetValueOrDefault(), captured.IsLeader))
        );
    }

    [Fact]
    public void LatestOf_WhenEndingTheGameIsProposed_TellsOfTheProposalAndEachAnswer()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(
            new EndProposed(Black, false),
            new EndAgreed(Yellow),
            new EndRefused(Green),
            new EndProposed(Red, true),
            new EndProposed(Yellow, true, IsAhead: true),
            new TurnGivenUp(Red),
            new Rejoined(Red)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "ending 0: Black proposed ending the game, and waits for the others to agree.",
                "ending 1: Yellow agreed to end the game.",
                "ending 2: Green would rather play on, so the game goes on.",
                "ending 3: Red proposed ending the game, and gave up their turns.",
                "ending 1: Yellow proposed ending the game, and rests on their team's lead, taking no more turns.",
                "passed 3: Red takes no more turns, so passes.",
                "ending 3: Red is back in the game.",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhenAPieceAsksToBeNaturalized_TellsOfThePetitionAndItsAnswer()
    {
        // Arrange - Black's Horse, long in Green's kingdom, asks twice: refused, then welcomed
        CellId cell = Cell("h8");
        GameSnapshot snapshot = Snapshot(
            new PetitionMade(Horse, cell, Green),
            new PetitionRefused(Horse, cell, Green),
            new PetitionMade(Horse, cell, Green),
            new PieceNaturalized(Horse, Horse with { Owner = Green }, cell)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "shared 0: Black's Horse on h8, long in Green's kingdom, asked to become Green's.",
                "declined 2: Green refused Black's Horse: it stays Black's.",
                "shared 0: Black's Horse on h8, long in Green's kingdom, asked to become Green's.",
                "shared 2: Green welcomed Black's Horse on h8: it is Green's now.",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhenAPieceMayDefectSoon_WarnsOfTheTurnsLeft()
    {
        // Arrange - Black's Horse, long in Yellow's kingdom, five turns from defecting, then one
        CellId cell = Cell("a8");
        GameSnapshot snapshot = Snapshot(
            new DefectionWarned(Horse, cell, Yellow, 5),
            new DefectionWarned(Horse, cell, Yellow, 1)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "shared 0: Black's Horse on a8, long in Yellow's kingdom, may defect to Yellow after 5 more turns "
                    + "there, unless it leaves or takes a piece.",
                "shared 0: Black's Horse on a8, long in Yellow's kingdom, may defect to Yellow after its next turn "
                    + "there, unless it leaves or takes a piece.",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhenAPieceWouldDefect_TellsOfTheOfferAndItsAnswer()
    {
        // Arrange - Black's Horse, long in Yellow's kingdom, would defect twice: turned away, then taken in
        CellId cell = Cell("a8");
        GameSnapshot snapshot = Snapshot(
            new DefectionOffered(Horse, cell, Yellow),
            new DefectionRefused(Horse, cell, Yellow),
            new DefectionOffered(Horse, cell, Yellow),
            new PieceDefected(Horse, Horse with { Owner = Yellow }, cell)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "shared 0: Black's Horse on a8, long in Yellow's kingdom, would defect to Yellow.",
                "declined 1: Yellow turned away Black's Horse: it stays Black's.",
                "shared 0: Black's Horse on a8, long in Yellow's kingdom, would defect to Yellow.",
                "shared 1: Black's Horse on a8 defected: it is Yellow's now.",
            ],
            log.Select(Told)
        );
    }

    [Theory]
    [InlineData(2, "2 rounds")]
    [InlineData(1, "1 round")]
    public void LatestOf_WhenTurnsHaveEndedWhereTheGameHasBeen_WarnsTheGameMayEnd(int rounds, string told)
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(new RepetitionWarned(Green, rounds));

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            $"ending 2: For {told}, every turn has ended where the game has been before: if this round does too, "
                + "the game ends, and points decide.",
            Told(Assert.Single(log))
        );
    }

    [Theory]
    [InlineData(40, 10, "the next 10 rounds")]
    [InlineData(49, 1, "the next round")]
    public void LatestOf_WhenNoPieceHasBeenTakenForLong_WarnsTheGameMayEnd(int rounds, int left, string next)
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(new QuietWarned(Green, rounds, left));

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            $"ending 2: No piece has been taken for {rounds} rounds: if none is taken in {next}, the game ends, "
                + "and points decide.",
            Told(Assert.Single(log))
        );
    }

    [Theory]
    [InlineData(2, "rounds")]
    [InlineData(1, "round")]
    public void LatestOf_WhenNoOneHasMovedForAllButTheLastIdleRound_WarnsTheGameMayEnd(int rounds, string unit)
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(new IdleWarned(Green, rounds));

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            $"ending 2: No one has moved for {rounds} {unit}: if no one moves this round either, the game ends, "
                + "and points decide.",
            Told(Assert.Single(log))
        );
    }

    [Fact]
    public void LatestOf_WhenThronesComeIntoPlay_TellsOfTheBonusesAndTheSharedTurn()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(
            new TurnHandedOver(Red, Black),
            new TurnShared(Red, Black),
            new TurnShared(Red, Black) { HasPassed = true },
            new PieceMoved(Pawn, Cell("h2"), Cell("g2"), Black),
            new ThroneEntered(RedRaja, Yellow, 1),
            new PieceCaptured(RedRaja, Black, 5),
            new CapturePointsShared(RedRaja, Black, Green, 2),
            new RajaCapturedOnThrone(RedRaja, Black, 2),
            new RajaCapturedOnThrone(RedRaja, Black, 1) { Throne = Yellow },
            new EmpireCreated(Black, 5),
            new BoatTriumph(Black, Black, 4),
            new BoatTriumph(Black, Green, 4),
            new EveryPieceCommanded(Black, 2),
            new FarmedPointsLost(Yellow, Black, 3, 6),
            new DiceForfeited(Black, [1])
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "shared 0: Red let Black take the rest of their turn.",
                "shared 0: Black holds Red's throne, so moves for Red now.",
                "shared 0: Red passed, leaving their dice to Black, who holds Red's throne and moves for Red now.",
                "moved 0: Black moved Yellow's Pawn from h2 to g2, without rolling. 15-14",
                "bonus 3: Red's Raja entered Yellow's throne (+1).",
                "captured 0: Black took Red's Raja, with Yellow's Pawn, and holds it prisoner (+5).",
                "bonus 2: Black shared 2 of those points with Green, who took part.",
                "bonus 0: Black took that Raja on its own throne (+2 more).",
                "bonus 0: Black took that Raja on Yellow's throne (+1 more).",
                "empire 0: Black created the empire, with no enemy Raja left on the board (+5).",
                "bonus 0: Black made a Boat triumph, every army's Boat on one square of four (+4 more).",
                "bonus 2: Green scored for Black's Boat triumph (+4).",
                "bonus 0: Black commands every piece on the board (+2).",
                "bonus 0: Yellow's Raja was taken while farming a throne: Yellow loses the 3 it farmed, "
                    + "and Black scores (+6).",
                "forfeited 0: Black could move nothing of Red's with 1 (Boat), so lost it.",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhenPrisonersArePromotedOrRansomed_TellsOfIt()
    {
        // Arrange
        Piece blackPawn = new(new PieceId(4), Chaturaji2027Pieces.Pawn, Black);
        Piece elephant = new(new PieceId(18), Chaturaji2027Pieces.Elephant, Green);
        RansomOffer gift = new(Black, Yellow, [Pawn.Id], []);
        RansomOffer trade = new(Black, Yellow, [Pawn.Id, new PieceId(21)], [Horse.Id]);
        GameSnapshot snapshot = Snapshot(
            new PiecePromoted(Pawn, Horse, Cell("h8"), Black),
            new PiecePromoted(blackPawn, elephant, Cell("c8"), Black),
            new PieceCaptured(Horse, Black, 0),
            new RansomWindowOpened(Black),
            new RansomOffered(gift),
            new RansomDeclined(gift),
            new RansomOffered(trade),
            new RansomAccepted(trade),
            new PrisonersReleased(new RansomOffer(Black, Black, [blackPawn.Id], [])),
            new PrisonersReleased(new RansomOffer(Black, Green, [elephant.Id, Horse.Id], [])),
            new RansomRewarded(Yellow, 3, 3),
            new RajaRetired(Red),
            new TurnHandedBack(Black, Yellow),
            new PieceReturned(Pawn, Cell("a7"))
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "promoted 0: Black promoted Yellow's Pawn on h8 to their Horse.",
                "promoted 0: Black promoted their Pawn on c8 to Green's Elephant.",
                "captured 0: Black took their Horse (no points).",
                "ransom 0: Black's turn is over, but they may still offer prisoners back.",
                "ransom 0: Black offered Yellow a prisoner back, as a gift.",
                "declined 1: Yellow declined Black's offer.",
                "ransom 0: Black offered Yellow 2 prisoners back, for a prisoner in return.",
                "ransom 1: Yellow accepted Black's offer.",
                "ransom 0: Black released a prisoner of their own.",
                "ransom 0: Black released 2 prisoners of Green's own.",
                "bonus 1: Yellow scored for accepting, for the prisoners they sent home (+3).",
                "passed 3: Red retired from the game: their Raja stays, and taking it scores no one.",
                "shared 1: Black left the rest of Yellow's turn to Yellow.",
                "ransom 1: Yellow's Pawn went home, to a7.",
            ],
            log.Select(Told)
        );
        Assert.Equal((Cell("h8").Value, Cell("a7").Value), (log[0].To, log[^1].To));
    }

    [Fact]
    public void LatestOf_InAGameOfSeveralKindsOfLeader_SaysLeaderOrTheLeadersOwnNameNeverRaja()
    {
        // Arrange - Grand Legions, whose leaders are many kinds (the user's report 0a266207, 2026-12-23: "there is
        // no 'Raja' in Grand Legions")
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        Piece king = new(new PieceId(27), GrandLegionsPieces.WesternKing, Red);
        GameRecord record = new(new GameId("g"), grand.Id, [], [], 0);
        GameSnapshot snapshot = new(
            record,
            grand,
            grand.CreateInitialState(),
            [new ThroneEntered(king, Yellow, 1), new RajaCapturedOnThrone(king, Black, 2), new RajaRetired(Red)],
            []
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        string red = grand.NameOf(Red);
        string named = grand.NameOf(GrandLegionsPieces.WesternKing);
        Assert.Equal(
            [
                $"bonus 3: {red}'s {named} entered {grand.NameOf(Yellow)}'s throne (+1).",
                $"bonus 0: {grand.NameOf(Black)} took that {named} on its own throne (+2 more).",
                $"passed 3: {red} retired from the game: their leader stays, and taking it scores no one.",
            ],
            log.Select(Told)
        );
    }

    [Fact]
    public void LatestOf_WhenPrisonersEscape_TellsOfItAndOfWhatTheyTake()
    {
        // Arrange - Black's own Horse escapes Red, taking Yellow's Pawn; then Red helps Yellow's Pawn escape Black;
        // then, in a game from before whom it escaped from was told, Yellow's Pawn escapes again
        GameSnapshot snapshot = Snapshot(
            new PieceEscaped(Horse, Cell("b1"), Black, Pawn, Red),
            new PieceCaptured(Pawn, Black, 1),
            new PieceEscaped(Pawn, Cell("a7"), Red, HeldBy: Black),
            new PieceEscaped(Pawn, Cell("a6"), Yellow)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "escaped 0: Black's Horse escaped from Red, to b1, taking Yellow's Pawn!",
                "captured 0: Black took Yellow's Pawn (+1).",
                "escaped 3: Red helped Yellow's Pawn escape from Black, to a7.",
                "escaped 1: Yellow's Pawn escaped, to a6.",
            ],
            log.Select(Told)
        );
        Assert.Equal((Cell("a7").Value, Yellow.Value), (log[2].To, log[2].Owner));
    }

    [Fact]
    public void LatestOf_WhenALeaderFleesTheBoard_TellsOfItsEscape()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(new PieceFled(RedRaja, Cell("a8"), Red));

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            ["escaped 3: Red's Raja escaped the board from a8: no one can take it until it comes back."],
            log.Select(Told)
        );
    }

    [Theory]
    [InlineData(true, "bonus 0: Black converted that Raja on its own throne (+2).")]
    [InlineData(false, "bonus 0: Black converted that Raja on Yellow's throne (+1).")]
    public void LatestOf_WhenALeaderIsConvertedOnAThrone_TellsWhoseThroneAndTheBonus(bool isOwn, string told)
    {
        // Arrange - Red's Raja, converted by Black on Red's throne or Yellow's (the user, 2026-12-24, #759)
        GameSnapshot snapshot = Snapshot(
            isOwn
                ? new LeaderConvertedOnThrone(RedRaja, Black, Red, 2)
                : new LeaderConvertedOnThrone(RedRaja, Black, Yellow, 1)
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal([told], log.Select(Told));
    }

    [Fact]
    public void LatestOf_WhenAPieceIsCapturedInPlace_TellsWhichPieceTookWhichWhereItStood()
    {
        // Arrange - Black's Horse on c3 captures Yellow's Pawn on d4 in place (the issue #742's Checkers power, on
        // any kind)
        GameSnapshot snapshot = Snapshot(new PieceCapturedInPlace(Horse, Cell("c3"), Pawn, Cell("d4"), Black));

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert - its target named, so that the page marks it emptied
        const string expected = "moved 0: Black's Horse on c3 captured Yellow's Pawn on d4, hemmed in.";
        Assert.Equal(
            (1, expected, (int?)null, (int?)Cell("d4").Value),
            (log.Count, Told(log[0]), log[0].From, log[0].To)
        );
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(6, " (+6)")]
    public void LatestOf_WhenAPieceIsConverted_TellsWhoseItWasAndWhoseItIsNowAndAnyPoints(int points, string scored)
    {
        // Arrange - a conversion scores twice what taking the piece would (the user, 2027-01-02), none for a retired
        // seat's
        GameSnapshot snapshot = Snapshot(new PieceConverted(Horse, Red, Cell("h4")) { Points = points });

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert - its cell named, so that the page marks it turned
        string expected = $"captured 3: Red converted Black's Horse on h4: it is now theirs{scored}.";
        Assert.Equal(
            (1, expected, (int?)null, (int?)Cell("h4").Value),
            (log.Count, Told(log[0]), log[0].From, log[0].To)
        );
    }

    [Fact]
    public void LatestOf_WhenAMercenaryIsHiredThenPlaced_TellsOfEach()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(
            new PieceHired(Horse, Red, 4),
            new PieceDeployed(Horse with { Owner = Red }, Cell("h4"))
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            [
                "escaped 3: Red hired Black's Horse, a mercenary, paying 4 points.",
                "escaped 3: Red placed their hired Horse on h4.",
            ],
            log.Select(Told)
        );
    }

    [Theory]
    [InlineData(new[] { 0, 2 }, "ended 0: Black and Green won: only one team has pieces left.")]
    [InlineData(new[] { 1 }, "ended 1: Yellow won: only one team has pieces left.")]
    [InlineData(new int[0], "ended 0: The game is drawn: only one team has pieces left.")]
    public void LatestOf_WhenTheGameEnded_TellsHow(int[] seats, string expected)
    {
        // Arrange
        ImmutableList<SeatId> winners = [.. seats.Select(seat => new SeatId(seat))];
        GameOutcome outcome = new(winners, "one-team-left", "only one team has pieces left");
        GameSnapshot snapshot = Snapshot(new GameEnded(outcome));

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(expected, Told(log.Single()));
    }

    [Fact]
    public void LatestOf_WhenMoreHappenedThanALogHolds_TellsOfTheLatest()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot([.. Enumerable.Repeat<GameEvent>(new TurnPassed(Black, Yellow), 50)]);

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal((GameTelling.Length, 10, 49), (log.Count, log[0].Number, log[^1].Number));
    }

    [Fact]
    public void LatestOf_WhenMoreHappenedThanALogHolds_KeepsEveryHighlightBeforeTheLatest()
    {
        // Arrange - an empire created, then 50 turns passed
        GameSnapshot snapshot = Snapshot(
            [
                new TurnPassed(Black, Yellow),
                new EmpireCreated(Black, 54),
                .. Enumerable.Repeat<GameEvent>(new TurnPassed(Black, Yellow), 50),
            ]
        );

        // Act
        ImmutableList<LogLine> log = Latest(snapshot);

        // Assert
        Assert.Equal(
            (GameTelling.Length + 1, 1, LogLine.Empire, 12),
            (log.Count, log[0].Number, log[0].Kind, log[1].Number)
        );
    }

    [Fact]
    public void Told_WhenSavedPartWayAndTheRestToldAfterTheLogSaved_TellsAsTheWholeToldAtOnce()
    {
        // Arrange - a game saved after each move: the rest told after the log read back as saved, at every point,
        // the Horse that took the Pawn remembered across the save
        GameEvent[] events =
        [
            new DiceRolled(Black, [2, 5]),
            new PieceMoved(Horse, Cell("b1"), Cell("c3"), Black),
            new PieceCaptured(Pawn, Black, 1),
            new DiceForfeited(Black, [5]),
            new TurnPassed(Black, Yellow),
            new PieceMoved(Pawn, Cell("h2"), Cell("g2"), Yellow),
            .. Enumerable.Repeat<GameEvent>(new TurnPassed(Yellow, Green), GameTelling.Length),
        ];
        string whole = string.Join("|", Latest(Snapshot(events)).Select(Told));

        // Act
        ImmutableList<string> inParts =
        [
            .. Enumerable.Range(0, events.Length + 1).Select(split =>
            {
                SavedLog saved = SavedGame.Of(Snapshot(events[..split])).LogRead();
                ToldLog rest = GameTelling.Told(Rules, saved.Log, events[split..]);
                return string.Join("|", rest.Lines.Select(Told));
            }),
        ];

        // Assert
        Assert.All(inParts, told => Assert.Equal(whole, told));
    }

    [Fact]
    public void LogRead_WhenTheLogWasSavedAsNull_ThrowsJsonException()
    {
        // Arrange
        SavedGame saved = new(0, "{}", "null");

        // Act
        Exception? refused = Record.Exception(saved.LogRead);

        // Assert
        _ = Assert.IsType<System.Text.Json.JsonException>(refused);
    }

    [Fact]
    public void LatestOf_WhenSomethingHappenedThatItCannotTell_ThrowsNotSupportedException()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(new Mystery());

        // Act
        NotSupportedException exception = Assert.Throws<NotSupportedException>(() => Latest(snapshot));

        // Assert
        Assert.StartsWith("There is no way yet to tell of ", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>The log as told of the snapshot's events, from the game's start.</summary>
    private static ImmutableList<LogLine> Latest(GameSnapshot snapshot) =>
        GameTelling.Told(snapshot.Rules, ToldLog.Empty, snapshot.Events).Lines;

    private static string Told(LogLine happened) =>
        happened.From is { } from
            ? $"{happened.Kind} {happened.Seat}: {happened.Text} {from}-{happened.To}"
            : $"{happened.Kind} {happened.Seat}: {happened.Text}";

    private static CellId Cell(string name) => Rules.Topology.Cells.Single(cell => Rules.Topology.NameOf(cell) == name);

    private static GameSnapshot Snapshot(params GameEvent[] events)
    {
        GameRecord record = new(new GameId("g"), Rules.Id, [], [], 0);
        return new GameSnapshot(record, Rules, Rules.CreateInitialState(), [.. events], []);
    }
}

/// <summary>Something no log knows how to tell of.</summary>
file sealed record Mystery : GameEvent;
