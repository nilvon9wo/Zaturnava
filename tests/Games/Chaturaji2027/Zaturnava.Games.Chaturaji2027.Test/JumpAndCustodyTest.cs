using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

/// <summary>
/// Taking by jumping and by custody, given here to Chaturaji 2027's Boat (which steps diagonally and jumps as a piece
/// of Checkers does) and Elephant (which also takes by custody): Black moves; Yellow's pieces are its enemies, Green's
/// its allies.
/// </summary>
public sealed class JumpAndCustodyTest
{
    private const int BoatDie = 1;
    private const int ElephantDie = 3;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);

    private static readonly Piece BlackRaja = new(new PieceId(1), Chaturaji2027Pieces.Raja, Black);
    private static readonly Piece YellowRaja = new(new PieceId(2), Chaturaji2027Pieces.Raja, Yellow);
    private static readonly Piece BlackBoat = new(new PieceId(3), Chaturaji2027Pieces.Boat, Black);
    private static readonly Piece BlackElephant = new(new PieceId(4), Chaturaji2027Pieces.Elephant, Black);
    private static readonly Piece BlackPawn = new(new PieceId(5), Chaturaji2027Pieces.Pawn, Black);
    private static readonly Piece FirstHorse = new(new PieceId(6), Chaturaji2027Pieces.Horse, Yellow);
    private static readonly Piece SecondHorse = new(new PieceId(7), Chaturaji2027Pieces.Horse, Yellow);
    private static readonly Piece ThirdHorse = new(new PieceId(8), Chaturaji2027Pieces.Horse, Yellow);
    private static readonly Piece GreenPawn = new(new PieceId(9), Chaturaji2027Pieces.Pawn, Green);

    private readonly Chaturaji2027Rules _rules = new(
        DiceProfile.WeightedSixSided,
        Chaturaji2027Rules.DefaultIdleRounds,
        PawnPromotion.OtherArmies,
        variant: Chaturaji2027Variant.Standard with
        {
            Kinds = Chaturaji2027Variant.Standard.Kinds.SetItem(
                Chaturaji2027Pieces.Boat,
                new PieceKind(
                    Chaturaji2027Pieces.Boat,
                    [MovementRule.Step(DirectionSets.Diagonal).MoveOnly(), MovementRule.Jump(DirectionSets.Diagonal)]
                )
            ),
            Custodians = [Chaturaji2027Pieces.Elephant],
        }
    );

    [Fact]
    public void GuideOf_WhenAKindTakesByCustody_DrawsACaptureWithItsPartnerBeyondAndNoneForAnyOther()
    {
        // Arrange - the Elephant slides along rows and columns: from the centre, 40, two squares forward, to 58

        // Act
        (CustodyExample? Elephant, CustodyExample? Raja) drawn = (
            this._rules.GuideOf(Chaturaji2027Pieces.Elephant).Diagram.Custody,
            this._rules.GuideOf(Chaturaji2027Pieces.Raja).Diagram.Custody
        );

        // Assert
        Assert.Equal((new CustodyExample(58, 67, 76), null), drawn);
    }

    [Fact]
    public void Apply_WhenAPieceJumpsTwoEnemiesInTurn_TakesBothAndLandsBeyondTheLast()
    {
        // Arrange - Black's Boat on c1; Yellow's Horses on d2 and d4, with e3 and c5 empty
        GameState state = BlackToMove(
            BoatDie,
            (Cell(2, 0), BlackBoat),
            (Cell(3, 1), FirstHorse),
            (Cell(3, 3), SecondHorse)
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(2, 0), Cell(2, 4)));

        // Assert
        Assert.Equal(
            (BlackBoat, null, null, "6,7"),
            (
                transition.State.Position.PieceAt(Cell(2, 4)),
                transition.State.Position.PieceAt(Cell(3, 1)),
                transition.State.Position.PieceAt(Cell(3, 3)),
                string.Join(',', transition.Events.OfType<PieceCaptured>().Select(captured => captured.Piece.Id.Value))
            )
        );
    }

    [Fact]
    public void Apply_WhenAPieceThatJumpsOnlySteps_TakesNothing()
    {
        // Arrange - Black's Boat on c1, Yellow's Horse on d2, the Boat stepping to b2
        GameState state = BlackToMove(BoatDie, (Cell(2, 0), BlackBoat), (Cell(3, 1), FirstHorse));

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(2, 0), Cell(1, 1)));

        // Assert
        Assert.Equal(
            (BlackBoat, FirstHorse, 0),
            (
                transition.State.Position.PieceAt(Cell(1, 1)),
                transition.State.Position.PieceAt(Cell(3, 1)),
                transition.Events.OfType<PieceCaptured>().Count()
            )
        );
    }

    [Fact]
    public void ApplyLegal_WhenGivenALegalMove_LeadsWhereApplyDoes()
    {
        // Arrange - Black's Boat on c1 jumping Yellow's Horses on d2 and d4
        GameState state = BlackToMove(
            BoatDie,
            (Cell(2, 0), BlackBoat),
            (Cell(3, 1), FirstHorse),
            (Cell(3, 3), SecondHorse)
        );
        MoveAction jump = new(Black, Cell(2, 0), Cell(2, 4));

        // Act
        Transition applied = this._rules.ApplyLegal(state, jump);

        // Assert
        Assert.Equal(
            this._rules.Apply(state, jump).State.Position.Occupants.OrderBy(occupant => occupant.Key.Value),
            applied.State.Position.Occupants.OrderBy(occupant => occupant.Key.Value)
        );
    }

    [Fact]
    public void LegalActions_WhenAPieceMayJump_OffersEachJumpOfTheChainAsAMove()
    {
        // Arrange
        GameState state = BlackToMove(
            BoatDie,
            (Cell(2, 0), BlackBoat),
            (Cell(3, 1), FirstHorse),
            (Cell(3, 3), SecondHorse)
        );

        // Act
        ImmutableList<GameAction> actions = this._rules.LegalActions(state);

        // Assert
        Assert.Contains(new MoveAction(Black, Cell(2, 0), Cell(4, 2)), actions);
        Assert.Contains(new MoveAction(Black, Cell(2, 0), Cell(2, 4)), actions);
    }

    [Fact]
    public void Apply_WhenACustodianHoldsAnEnemyAgainstOneOfItsOwn_TakesItButNotAnAlly()
    {
        // Arrange - the Elephant goes a1 to a3: Yellow's Horse on b3, Black's Pawn on c3 beyond it; Green's Pawn on
        // a4, Black's on a5 beyond it
        GameState state = BlackToMove(
            ElephantDie,
            (Cell(0, 0), BlackElephant),
            (Cell(1, 2), FirstHorse),
            (Cell(2, 2), BlackPawn),
            (Cell(0, 3), GreenPawn),
            (Cell(0, 4), BlackPawn with { Id = new PieceId(10) })
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(0, 0), Cell(0, 2)));

        // Assert
        Assert.Equal(
            (null, GreenPawn, FirstHorse),
            (
                transition.State.Position.PieceAt(Cell(1, 2)),
                transition.State.Position.PieceAt(Cell(0, 3)),
                Assert.Single(transition.Events.OfType<PieceCaptured>()).Piece
            )
        );
    }

    [Theory]
    [InlineData(8, "6")]
    [InlineData(7, "")]
    public void Apply_WhenACustodianHoldsAnEnemyAgainstAnAlly_TakesItFromEditionEight(int edition, string expected)
    {
        // Arrange - the Elephant goes a1 to a3: Yellow's Horse on b3, Green's Pawn, Black's ally, on c3 beyond it;
        // Green's Raja on f8, so that Green is Black's ally, not an army it commands (playtest 2026-11-15, B7: "able
        // to use allies")
        GameState state = BlackToMove(
            ElephantDie,
            (Cell(0, 0), BlackElephant),
            (Cell(1, 2), FirstHorse),
            (Cell(2, 2), GreenPawn),
            (Cell(5, 7), new Piece(new PieceId(12), Chaturaji2027Pieces.Raja, Green))
        ) with
        {
            Edition = edition,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(0, 0), Cell(0, 2)));

        // Assert
        Assert.Equal(expected, Captured(transition));
    }

    [Theory]
    [InlineData(8, true, "6,9")]
    [InlineData(8, false, "")]
    [InlineData(7, true, "")]
    public void Apply_WhenACustodiansThroneIsHeldByAnEnemy_TakesFriendAndFoeAlikeHeldAgainstAnyPiece(
        int edition,
        bool isThroneHeld,
        string expected
    )
    {
        // Arrange - the Elephant goes a1 to a3: Green's Pawn, Black's ally, on b3, with Yellow's Horse on c3 beyond;
        // Yellow's Horse on a4, with another of Yellow's on a5 beyond. Its throne, d1, held by Yellow's Raja, Yellow
        // moves it for Black (rules.md §6.3); else Black moves it (B7: berserk)
        GameState placed = BlackToMove(
            ElephantDie,
            (Cell(0, 0), BlackElephant),
            (Cell(1, 2), GreenPawn),
            (Cell(2, 2), SecondHorse),
            (Cell(0, 3), FirstHorse),
            (Cell(0, 4), ThirdHorse)
        ) with
        {
            Edition = edition,
        };
        GameState state = isThroneHeld
            ? placed with
            {
                Position = new Position(placed.Position.Occupants.Remove(Cell(7, 7))).Place(Cell(3, 0), YellowRaja),
                DecidingSeat = Yellow,
                ActingFor = Black,
            }
            : placed;
        SeatId mover = isThroneHeld ? Yellow : Black;

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(mover, Cell(0, 0), Cell(0, 2)));

        // Assert
        Assert.Equal(expected, Captured(transition));
    }

    [Fact]
    public void Apply_WhenAnyPieceOfItsTeamClosesOnACustodianStanding_TakesThePieceBetween()
    {
        // Arrange - Black's Elephant, the custodian, stands on a3, Yellow's Horse on b3; Black's Boat steps from d2 to
        // c3, closing the trap (the user, 2026-12-04: "any piece arrives at the opposite flank")
        GameState state = BlackToMove(
            BoatDie,
            (Cell(0, 2), BlackElephant),
            (Cell(1, 2), FirstHorse),
            (Cell(3, 1), BlackBoat)
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(3, 1), Cell(2, 2)));

        // Assert
        Assert.Equal("6", Captured(transition));
    }

    [Fact]
    public void Apply_WhenAnAllysPieceClosesOnACustodianStanding_TheCustodiansPlayerTakesThePiece()
    {
        // Arrange - Black's Elephant, the custodian, stands on a3, Yellow's Horse on b3; Green's Boat, Black's ally's,
        // steps from d2 to c3 (the user, 2026-12-04: "the sandwiched pieces are captured by the King Tafl or the
        // Swede, not the piece which just moved ... This, of course, matters for both points and knowing who imprisons
        // the pieces")
        GameState state = BlackToMove(
            BoatDie,
            (Cell(0, 2), BlackElephant),
            (Cell(1, 2), FirstHorse),
            (Cell(3, 1), BlackBoat with { Owner = Green }),
            (Cell(5, 7), new Piece(new PieceId(12), Chaturaji2027Pieces.Raja, Green))
        ) with
        {
            DecidingSeat = Green,
            Edition = 8,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Green, Cell(3, 1), Cell(2, 2)));

        // Assert
        PieceCaptured taken = Assert.Single(transition.Events.OfType<PieceCaptured>());
        Assert.Equal(
            (6, Black, Black),
            (taken.Piece.Id.Value, taken.CapturedBy, Assert.Single(transition.State.Prisoners).Holder)
        );
    }

    [Fact]
    public void Apply_WhenAnAllysPieceClosesOnACustodianStanding_SharesThePointsTheMoverTheOddOne()
    {
        // Arrange - as above, from the edition allies share a capture both took part in (the user, 2026-12-18: "not
        // only from custody but also allies moving each other's pieces ... no points should be added or lost to
        // rounding"): Black's custodian takes, and Green, who closed on it, has the larger half
        GameState state = BlackToMove(
            BoatDie,
            (Cell(0, 2), BlackElephant),
            (Cell(1, 2), FirstHorse),
            (Cell(3, 1), BlackBoat with { Owner = Green }),
            (Cell(5, 7), new Piece(new PieceId(12), Chaturaji2027Pieces.Raja, Green))
        ) with
        {
            DecidingSeat = Green,
            Edition = Chaturaji2027Rules.SharedCaptureEdition,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Green, Cell(3, 1), Cell(2, 2)));

        // Assert
        int points = Assert.Single(transition.Events.OfType<PieceCaptured>()).Points;
        Assert.Equal(
            ((points + 1) / 2, points / 2, Black),
            (
                transition.State.Scores[Green] - state.Scores[Green],
                transition.State.Scores[Black] - state.Scores[Black],
                Assert.Single(transition.State.Prisoners).Holder
            )
        );
    }

    [Fact]
    public void Apply_WhenAnyPieceClosesOnABerserkCustodianStanding_TakesWhateverIsBetween()
    {
        // Arrange - Black's Elephant stands on a3, berserk, Yellow's Raja on its throne, d1; Yellow's own Horse on b3;
        // Yellow's Boat steps from d2 to c3 (the user, 2026-12-04: "colour maneuvered into place shouldn't matter and
        // whatever is in between is captured")
        GameState placed = BlackToMove(
            BoatDie,
            (Cell(0, 2), BlackElephant),
            (Cell(1, 2), FirstHorse),
            (Cell(3, 1), BlackBoat with { Owner = Yellow })
        );
        GameState state = placed with
        {
            Position = new Position(placed.Position.Occupants.Remove(Cell(7, 7))).Place(Cell(3, 0), YellowRaja),
            DecidingSeat = Yellow,
            Edition = 8,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Yellow, Cell(3, 1), Cell(2, 2)));

        // Assert - Black's berserk Elephant takes it, not Yellow's Boat
        PieceCaptured taken = Assert.Single(transition.Events.OfType<PieceCaptured>());
        Assert.Equal((6, Black), (taken.Piece.Id.Value, taken.CapturedBy));
    }

    [Fact]
    public void Apply_WhenNoEnemyNextToTheCustodianHasOneOfItsOwnBeyond_TakesNothing()
    {
        // Arrange - the Elephant goes b1 to b2: Yellow's Horses on a2, by the edge; on c2, with d2 empty; and on b3,
        // with another of Yellow's beyond, on b4
        GameState state = BlackToMove(
            ElephantDie,
            (Cell(1, 0), BlackElephant),
            (Cell(0, 1), FirstHorse),
            (Cell(2, 1), SecondHorse),
            (Cell(1, 2), ThirdHorse),
            (Cell(1, 3), FirstHorse with { Id = new PieceId(11) })
        );

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(1, 0), Cell(1, 1)));

        // Assert
        Assert.Empty(transition.Events.OfType<PieceCaptured>());
    }

    [Theory]
    [InlineData("edge", 36, "6")]
    [InlineData("edge", 35, "")]
    [InlineData("corner", 36, "6")]
    [InlineData("side", 36, "")]
    [InlineData("boat", 36, "")]
    public void Apply_WhenACustodianMovesToHoldAnEnemyAgainstTheEdgeOrACorner_TakesItFromTheEdition(
        string held,
        int edition,
        string expected
    )
    {
        // Arrange - the user's issue #741: "An enemy piece can be captured when it is trapped between a moving friendly
        // Tafl piece and ... The board boundary on the opposite side"; "Corners can also serve as hostile supporting
        // positions". Yellow's Horse on a2: the Elephant goes c2 to b2, the edge beyond the Horse; or a4 to a3, the
        // empty corner a1 beyond it. Or Yellow's Horse on a3: the Elephant goes a5 to a4, a2 beyond it empty, but no
        // corner. Or Black's Boat, no custodian, goes c3 to b2, the edge beyond the Horse on a2
        (CellId from, CellId to, CellId horse, Piece mover) = held switch
        {
            "edge" => (Cell(2, 1), Cell(1, 1), Cell(0, 1), BlackElephant),
            "corner" => (Cell(0, 3), Cell(0, 2), Cell(0, 1), BlackElephant),
            "side" => (Cell(0, 4), Cell(0, 3), Cell(0, 2), BlackElephant),
            _ => (Cell(2, 2), Cell(1, 1), Cell(0, 1), BlackBoat),
        };
        GameState state = BlackToMove(
            held == "boat" ? BoatDie : ElephantDie,
            (from, mover),
            (horse, FirstHorse)
        ) with
        {
            Edition = edition,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, from, to));

        // Assert
        Assert.Equal(expected, Captured(transition));
    }

    [Theory]
    [InlineData("bracketed", 37, "6,7")]
    [InlineData("bracketed", 36, "")]
    [InlineData("on the corner", 37, "6,7")]
    [InlineData("empty corner", 37, "6,7")]
    [InlineData("inward", 37, "6,7")]
    [InlineData("one unsupported", 37, "")]
    [InlineData("no anchor", 37, "")]
    [InlineData("alone", 37, "6")]
    [InlineData("boat", 37, "")]
    public void Apply_WhenACustodianMovesToCloseAShieldwall_TakesTheWholeRowFromTheEdition(
        string wall,
        int edition,
        string expected
    )
    {
        // Arrange - the user's issue #741: "At least two enemy pieces occupy consecutive squares along the same board
        // edge", "bracketed at both ends by friendly pieces, or by a friendly piece at one end and a board corner at
        // the other", "Every enemy piece in the formation has a friendly piece occupying the square immediately
        // inward". Yellow's Horses on c1 and d1, Black's Pawns on b1, c2 and d2, the Elephant going e3 to e1; or the
        // Horses on a1 and b1, the Pawns on a2 and b2, the Elephant going c3 to c1; or the Horses on b1 and c1, a1
        // empty, the Pawns on b2 and c2, the Elephant going d3 to d1; or the Pawns on b1, e1 and c2, the Elephant
        // going d4 to d2, inward of d1; or as first, but no Pawn on d2, or none on b1; or a Horse on d1 alone, a Pawn
        // on c1 (custody, not a wall); or Black's Boat, no custodian, going f2 to e1
        (CellId, Piece)[] horses = wall switch
        {
            "on the corner" => Horses(Cell(0, 0), Cell(1, 0)),
            "empty corner" => Horses(Cell(1, 0), Cell(2, 0)),
            "alone" => [(Cell(3, 0), FirstHorse)],
            _ => Horses(Cell(2, 0), Cell(3, 0)),
        };
        (CellId, Piece)[] pawns = wall switch
        {
            "on the corner" => Pawns(Cell(0, 1), Cell(1, 1)),
            "empty corner" => Pawns(Cell(1, 1), Cell(2, 1)),
            "inward" => Pawns(Cell(1, 0), Cell(4, 0), Cell(2, 1)),
            "one unsupported" => Pawns(Cell(1, 0), Cell(2, 1)),
            "no anchor" => Pawns(Cell(2, 1), Cell(3, 1)),
            "alone" => Pawns(Cell(2, 0)),
            _ => Pawns(Cell(1, 0), Cell(2, 1), Cell(3, 1)),
        };
        (CellId from, CellId to) = wall switch
        {
            "on the corner" => (Cell(2, 2), Cell(2, 0)),
            "empty corner" => (Cell(3, 2), Cell(3, 0)),
            "inward" => (Cell(3, 3), Cell(3, 1)),
            "boat" => (Cell(5, 1), Cell(4, 0)),
            _ => (Cell(4, 2), Cell(4, 0)),
        };
        GameState state = BlackToMove(
            wall == "boat" ? BoatDie : ElephantDie,
            [.. horses, .. pawns, (from, wall == "boat" ? BlackBoat : BlackElephant)]
        ) with
        {
            Edition = edition,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, from, to));

        // Assert
        Assert.Equal(expected, Captured(transition));
    }

    [Theory]
    [InlineData("half", 43, "6,7")]
    [InlineData("half", 42, "")]
    [InlineData("fewer than half", 43, "")]
    [InlineData("gap", 43, "")]
    [InlineData("empty inside", 43, "6")]
    [InlineData("on the edge", 43, "")]
    [InlineData("boat", 43, "6,7")]
    [InlineData("no custodian", 43, "")]
    [InlineData("mover on the edge", 43, "6,7")]
    public void Apply_WhenAMoveCompletelyEncirclesAGroup_TakesItFromTheEditionIfHalfTheWallAreCustodians(
        string wall,
        int edition,
        string expected
    )
    {
        // Arrange - the user's issue #741, §4, as Copenhagen Hnefatafl (Q6, 2026-12-23): no route through empty cells
        // and enemies reaches the board's edge, the wall at least half custodians. Yellow's Horses on d4 and d5,
        // walled by Black's Elephants on d6 and c4, its Pawns on c5, e4 and e5, the Elephant going d1 to d3: three of
        // six custodians; or d6 a Pawn, two of six; or no Pawn on e5; or d5 empty; or the Horses on a4 and b4, walled
        // on a3, b3, a5 and b5, the Elephant going c1 to c4, three of five, but a4 on the edge (no shieldwall: a row
        // across the edge, not along it); or Black's Boat going c2 to d3, an Elephant on c5, or no Elephant at all; or
        // the Horses on e2 and e3, walled on d2 and e4 by Elephants, on d3, f2 and f3 by Pawns, the Elephant going b1
        // to e1, on the edge itself
        (CellId, Piece)[] horses = wall switch
        {
            "on the edge" => Horses(Cell(0, 3), Cell(1, 3)),
            "empty inside" => [(Cell(3, 3), FirstHorse)],
            "mover on the edge" => Horses(Cell(4, 1), Cell(4, 2)),
            _ => Horses(Cell(3, 3), Cell(3, 4)),
        };
        (CellId, Piece)[] elephants = wall switch
        {
            "on the edge" => Elephants(Cell(0, 2), Cell(1, 4)),
            "fewer than half" => Elephants(Cell(2, 3)),
            "boat" => Elephants(Cell(3, 5), Cell(2, 3), Cell(2, 4)),
            "no custodian" => [],
            "mover on the edge" => Elephants(Cell(3, 1), Cell(4, 3)),
            _ => Elephants(Cell(3, 5), Cell(2, 3)),
        };
        (CellId, Piece)[] pawns = wall switch
        {
            "on the edge" => Pawns(Cell(0, 4), Cell(1, 2)),
            "fewer than half" => Pawns(Cell(3, 5), Cell(2, 4), Cell(4, 3), Cell(4, 4)),
            "gap" => Pawns(Cell(2, 4), Cell(4, 3)),
            "boat" => Pawns(Cell(4, 3), Cell(4, 4)),
            "no custodian" => Pawns(Cell(3, 5), Cell(2, 3), Cell(2, 4), Cell(4, 3), Cell(4, 4)),
            "mover on the edge" => Pawns(Cell(3, 2), Cell(5, 1), Cell(5, 2)),
            _ => Pawns(Cell(2, 4), Cell(4, 3), Cell(4, 4)),
        };
        bool isBoat = wall is "boat" or "no custodian";
        (CellId from, CellId to, Piece mover) = wall switch
        {
            "on the edge" => (Cell(2, 0), Cell(2, 3), BlackElephant),
            _ when isBoat => (Cell(2, 1), Cell(3, 2), BlackBoat),
            "mover on the edge" => (Cell(1, 0), Cell(4, 0), BlackElephant),
            _ => (Cell(3, 0), Cell(3, 2), BlackElephant),
        };
        GameState state = BlackToMove(
            isBoat ? BoatDie : ElephantDie,
            [.. horses, .. elephants, .. pawns, (from, mover)]
        ) with
        {
            Edition = edition,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, from, to));

        // Assert
        Assert.Equal(expected, Captured(transition));
    }

    [Fact]
    public void Apply_WhenAMoveEnclosesABerserkCustodianOfTheTeam_TakesItAsAnEnemy()
    {
        // Arrange - Yellow's Raja on Green's throne, so Green's Elephant on d4 is berserk: walled in by Black's
        // Elephants on c4 and e4, its Pawn on d5 and its Boat going c2 to d3, two of four custodians (the user,
        // 2026-12-23: "berserkers counting for both")
        CellId greens = Chaturaji2027Setup.Thrones(Grid)[Green];
        Piece berserk = BlackElephant with { Id = new PieceId(50), Owner = Green };
        GameState placed = BlackToMove(
            BoatDie,
            [
                (Cell(3, 3), berserk), .. Elephants(Cell(2, 3), Cell(4, 3)), .. Pawns(Cell(3, 4)),
                (Cell(2, 1), BlackBoat),
            ]
        );
        GameState state = placed with
        {
            Position = new Position(placed.Position.Occupants.Remove(Cell(7, 7))).Place(greens, YellowRaja),
            Edition = 43,
        };

        // Act
        Transition transition = this._rules.Apply(state, new MoveAction(Black, Cell(2, 1), Cell(3, 2)));

        // Assert
        Assert.Equal("50", Captured(transition));
    }

    /// <summary>Black's Elephants, on the cells given, each its own.</summary>
    private static (CellId, Piece)[] Elephants(params CellId[] cells) =>
        [.. cells.Select((cell, index) => (cell, BlackElephant with { Id = new PieceId(40 + index) }))];

    /// <summary>Yellow's two Horses, on the cells given.</summary>
    private static (CellId, Piece)[] Horses(CellId first, CellId second) =>
        [(first, FirstHorse), (second, SecondHorse)];

    /// <summary>Black's Pawns, on the cells given, each its own.</summary>
    private static (CellId, Piece)[] Pawns(params CellId[] cells) =>
        [.. cells.Select((cell, index) => (cell, BlackPawn with { Id = new PieceId(20 + index) }))];

    [Fact]
    public void GuideOf_WhenTheKindTakesByCustody_TellsSo()
    {
        // Arrange - nothing beyond the rules

        // Act
        PieceGuide guide = this._rules.GuideOf(Chaturaji2027Pieces.Elephant);

        // Assert
        Assert.Contains(guide.SpecialPowers, power => power.StartsWith("Takes by custody", StringComparison.Ordinal));
    }

    [Fact]
    public void GuideOf_WhenTheKindJumps_DrawsItLandingBeyondEachPieceItTakesAndJumpingOnAgain()
    {
        // Arrange - the Boat, from the centre, 40, of a diagram 9 squares across: steps diagonally; an enemy one and
        // three squares out along each diagonal

        // Act
        MoveDiagram diagram = this._rules.GuideOf(Chaturaji2027Pieces.Boat).Diagram;

        // Assert
        Assert.Equal(
            ("30,32,48,50", "10,16,30,32,48,50,64,70", "0,8,20,24,56,60,72,80"),
            (
                string.Join(",", diagram.Moves),
                string.Join(",", diagram.Captures),
                string.Join(",", diagram.Jumps)
            )
        );
    }

    private static CellId Cell(int column, int row) => Grid.CellAt(column, row);

    /// <summary>The ids of the pieces taken, in order of id.</summary>
    private static string Captured(Transition transition) =>
        string.Join(
            ',',
            transition.Events.OfType<PieceCaptured>().Select(captured => captured.Piece.Id.Value).Order()
        );

    /// <summary>Black to move, the die rolled, its Raja on h1 and Yellow's on h8, with the pieces placed.</summary>
    private static GameState BlackToMove(int die, params (CellId Cell, Piece Piece)[] placements) =>
        new Chaturaji2027Rules().CreateInitialState() with
        {
            TurnNumber = 2,
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = [die],
            Position = placements.Aggregate(
                Position.Empty.Place(Cell(7, 0), BlackRaja).Place(Cell(7, 7), YellowRaja),
                (position, placed) => position.Place(placed.Cell, placed.Piece)
            ),
        };
}
