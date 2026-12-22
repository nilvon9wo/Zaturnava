using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Test.Moves;

public sealed class MoveGeneratorTest
{
    private const int BoardLength = 6;
    private static readonly SeatId MySeatId = new(0);
    private static readonly SeatId Theirs = new(1);
    private static readonly Seat MySeat = new(MySeatId, LineTopology.Right);
    private static readonly PieceKindId Stepper = new("stepper");
    private static readonly PieceKindId Slider = new("slider");
    private static readonly PieceKindId Leaper = new("leaper");
    private static readonly PieceKindId Walker = new("walker");
    private static readonly PieceKindId Striker = new("striker");
    private static readonly PieceKindId Wanderer = new("wanderer");
    private static readonly PieceKindId Horse = new("horse");
    private static readonly PieceKindId Cannon = new("cannon");
    private static readonly PieceKindId Grasshopper = new("grasshopper");
    private static readonly PieceKindId Wary = new("wary");
    private static readonly PieceKindId Jumper = new("jumper");
    private static readonly PieceKindId Choosy = new("choosy");
    private static readonly PieceKindId Flyer = new("flyer");

    private readonly MoveGenerator _generator = new(
        new LineTopology(BoardLength),
        ImmutableDictionary<PieceKindId, PieceKind>.Empty
            .Add(Horse, Kind(Horse, MovementRule.Leap(LineTopology.Twos, 1).Lame()))
            .Add(Cannon, Kind(Cannon, MovementRule.Hop(DirectionSets.Orthogonal, int.MaxValue)))
            .Add(Grasshopper, Kind(Grasshopper, MovementRule.Hop(DirectionSets.Orthogonal, 1)))
            .Add(Wary, Kind(Wary, MovementRule.Hop(DirectionSets.Orthogonal, int.MaxValue).Shunning([Cannon])))
            .Add(Stepper, Kind(Stepper, MovementRule.Step(DirectionSets.Orthogonal)))
            .Add(Slider, Kind(Slider, MovementRule.Slide(DirectionSets.Orthogonal)))
            .Add(Leaper, Kind(Leaper, MovementRule.Leap(DirectionSets.Orthogonal, 2)))
            .Add(Walker, Kind(Walker, MovementRule.Step(DirectionSets.Forward).MoveOnly()))
            .Add(Striker, Kind(Striker, MovementRule.Step(DirectionSets.Forward).CaptureOnly()))
            .Add(Wanderer, Kind(Wanderer, MovementRule.Step(DirectionSets.Diagonal)))
            .Add(Jumper, Kind(Jumper, MovementRule.Jump(DirectionSets.Orthogonal)))
            .Add(Choosy, Kind(Choosy, MovementRule.Jump(DirectionSets.Orthogonal).Shunning([Cannon])))
            .Add(Flyer, Kind(Flyer, MovementRule.FlyingJump(DirectionSets.Orthogonal).Shunning([Cannon])))
    );

    [Fact]
    public void MovesFrom_WhenNoPieceIsThere_ThrowsArgumentException()
    {
        // Arrange - nothing beyond the empty position

        // Act
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => this._generator.MovesFrom(Position.Empty, new CellId(0), MySeat, IsEnemy)
        );

        // Assert
        Assert.Equal("from", exception.ParamName);
    }

    [Fact]
    public void MovesFrom_WhenAStepperIsMidBoard_StepsBothWays()
    {
        // Arrange
        Position position = Position.Empty.Place(new CellId(2), Friend(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(2), MySeat, IsEnemy);

        // Assert
        Assert.Equal([3, 1], Targets(moves));
    }

    [Fact]
    public void MovesFrom_WhenAStepperIsOnTheEdge_StopsAtTheEdge()
    {
        // Arrange
        Position position = Position.Empty.Place(new CellId(0), Friend(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Equal([1], Targets(moves));
    }

    [Fact]
    public void MovesFrom_WhenASliderMeetsAnEnemy_CapturesItAndGoesNoFurther()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Slider))
            .Place(new CellId(3), Enemy(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Equal([1, 2, 3], Targets(moves));
    }

    [Fact]
    public void MovesFrom_WhenTheSliderMovesAsOneThatPassesItsOwn_SlidesThroughAFriendToAnEnemyBeyond()
    {
        // Arrange - a friend on 2, an enemy on 4: the slider's restriction bought off
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Slider))
            .Place(new CellId(2), Friend(Stepper))
            .Place(new CellId(4), Enemy(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(
            position,
            new CellId(0),
            MySeat,
            IsEnemy,
            movement: [MovementRule.Slide(DirectionSets.Orthogonal) with { PassesOwn = true }]
        );

        // Assert - not onto its friend, but past it
        Assert.Equal([1, 3, 4], Targets(moves));
    }

    [Fact]
    public void AttacksFrom_WhenTheStepperMovesAsALeaper_AttacksWhereTheLeaperWould()
    {
        // Arrange
        Position position = Position.Empty.Place(new CellId(2), Friend(Stepper));

        // Act
        ImmutableList<Attack> attacks = this._generator.AttacksFrom(
            position,
            new CellId(2),
            MySeat,
            [MovementRule.Leap(DirectionSets.Orthogonal, 2)]
        );

        // Assert
        Assert.Equal([4, 0], attacks.Select(attack => attack.Target.Value));
    }

    [Fact]
    public void MovesFrom_WhenASliderMeetsAFriend_StopsShortOfIt()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Slider))
            .Place(new CellId(3), Friend(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Equal([1, 2], Targets(moves));
    }

    [Fact]
    public void MovesFrom_WhenALeaperIsBlocked_LeapsOverTheBlocker()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(2), Friend(Leaper))
            .Place(new CellId(3), Friend(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(2), MySeat, IsEnemy);

        // Assert
        Assert.Equal([4, 0], Targets(moves));
    }

    [Fact]
    public void MovesFrom_WhenAMoveOnlyPieceFacesAnEnemy_CannotCaptureIt()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Walker))
            .Place(new CellId(1), Enemy(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Empty(moves);
    }

    [Fact]
    public void MovesFrom_WhenACaptureOnlyPieceFacesAnEnemy_CapturesIt()
    {
        // Arrange
        Piece enemy = Enemy(Stepper);
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Striker))
            .Place(new CellId(1), enemy);

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Equal(enemy, Assert.Single(moves).Captured);
    }

    [Fact]
    public void MovesFrom_WhenACaptureOnlyPieceFacesAnEmptyCell_CannotMove()
    {
        // Arrange
        Position position = Position.Empty.Place(new CellId(0), Friend(Striker));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Empty(moves);
    }

    [Fact]
    public void MovesFrom_WhenTheTopologyLacksTheDirections_ThrowsUnsupportedDirectionSetException()
    {
        // Arrange
        Position position = Position.Empty.Place(new CellId(0), Friend(Wanderer));

        // Act
        UnsupportedDirectionSetException exception = Assert.Throws<UnsupportedDirectionSetException>(
            () => this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy)
        );

        // Assert
        Assert.Equal("The line topology has no 'diagonal' directions.", exception.Message);
    }

    [Fact]
    public void MovesFrom_WhenALameLeapsWayIsBlocked_LeapsOnlyTheOtherWay()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(2), Friend(Horse))
            .Place(new CellId(3), Friend(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(2), MySeat, IsEnemy);

        // Assert
        Assert.Equal([0], Targets(moves));
    }

    [Fact]
    public void MovesFrom_WhenALameLeapsWayIsBlockedAndAnEnemyLiesBeyond_DoesNotCaptureIt()
    {
        // Arrange - a piece on its leg, 3, stops it taking the enemy on 4, as a Xiangqi Horse's capture is stopped
        // (the user's report of 2026-11-19); with its leg clear, the enemy on 0 it takes
        Position position = Position.Empty
            .Place(new CellId(2), Friend(Horse))
            .Place(new CellId(3), Friend(Stepper))
            .Place(new CellId(4), Enemy(Stepper))
            .Place(new CellId(0), Enemy(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(2), MySeat, IsEnemy);

        // Assert
        Assert.Equal([0], Targets(moves));
    }

    [Theory]
    [InlineData("horse", 2, "3|4")]
    [InlineData("horse", 4, "3|2")]
    [InlineData("horse", 0, "|")]
    [InlineData("horse", 5, "|")]
    [InlineData("stepper", 2, "|")]
    [InlineData("slider", 0, "|")]
    [InlineData("slider", 5, "|")]
    [InlineData("leaper", 1, "|")]
    [InlineData("cannon", 0, "|")]
    public void BlockadesFrom_WhenAPieceStands_GivesThePiecesInItsLameLeapsWaysAndWhereTheyCannotGo(
        string kind,
        int at,
        string expected
    )
    {
        // Arrange - an enemy's piece on 3, which, as any other, blocks: a Horse leaping two either way passes the cell
        // between, so from 2 or 4 it cannot reach the cell beyond 3; from 0, its way is clear; from 5, the leap over
        // 3 would leave the board (the user, 2026-12-10: "indicate which piece is blocking and where the elephant
        // can't go"); a Stepper no other blocks so; nor a Slider, a Leaper or a Cannon (the user's report 408dd4f0,
        // 2026-12-11: blockades "should just be for pieces which jump or maybe leap")
        Position position = Position.Empty
            .Place(new CellId(at), Friend(new PieceKindId(kind)))
            .Place(new CellId(3), Enemy(Stepper));

        // Act
        Blockades blockades = this._generator.BlockadesFrom(position, new CellId(at), MySeat);

        // Assert
        Assert.Equal(
            expected,
            $"{string.Join(',', blockades.Blockers.Select(cell => cell.Value))}|"
                + string.Join(',', blockades.Blocked.Select(cell => cell.Value))
        );
    }

    [Fact]
    public void BlockadesFrom_WhenACannonSlidesToMoveAndHopsToTake_GivesNoneForItsScreen()
    {
        // Arrange - the user's report a0082894 (2026-12-11): a Cannon, sliding to move and hopping to take, its screen
        // marked a blocker, "suggests I can't jump over the very pieces I need to jump!"
        Position position = Position.Empty.Place(new CellId(0), Friend(Slider)).Place(new CellId(2), Enemy(Stepper));

        // Act
        Blockades blockades = this._generator.BlockadesFrom(
            position,
            new CellId(0),
            MySeat,
            [
                MovementRule.Slide(DirectionSets.Orthogonal).MoveOnly(),
                MovementRule.Hop(DirectionSets.Orthogonal, 1).CaptureOnly(),
            ]
        );

        // Assert
        Assert.Equal((0, 0), (blockades.Blockers.Count, blockades.Blocked.Count));
    }

    [Fact]
    public void BlockadesFrom_WhenTheMovementGivenLeapsOverAnything_GivesNone()
    {
        // Arrange - the Horse with its restriction bought off, leaping as a Leaper does, a piece on its way
        Position position = Position.Empty.Place(new CellId(2), Friend(Horse)).Place(new CellId(3), Enemy(Stepper));

        // Act
        Blockades blockades = this._generator.BlockadesFrom(
            position,
            new CellId(2),
            MySeat,
            [MovementRule.Leap(LineTopology.Twos, 1)]
        );

        // Assert
        Assert.Equal((0, 0), (blockades.Blockers.Count, blockades.Blocked.Count));
    }

    [Fact]
    public void MovesFrom_WhenAHopperHasAPieceToHop_ReachesEveryCellBeyondItUpToAndTakingTheNext()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Cannon))
            .Place(new CellId(1), Friend(Stepper))
            .Place(new CellId(4), Enemy(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Equal([2, 3, 4], Targets(moves));
    }

    [Fact]
    public void MovesFrom_WhenAHopperHasNothingToHop_CannotMove()
    {
        // Arrange
        Position position = Position.Empty.Place(new CellId(2), Friend(Cannon));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(2), MySeat, IsEnemy);

        // Assert
        Assert.Empty(moves);
    }

    [Fact]
    public void MovesFrom_WhenAHopperMayLandOnlyJustBeyond_GoesNoFurther()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Grasshopper))
            .Place(new CellId(2), Enemy(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Equal([3], Targets(moves));
    }

    [Fact]
    public void MovesFrom_WhenTheOnlyPieceToHopIsShunned_CannotMove()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Wary))
            .Place(new CellId(1), Friend(Cannon));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Empty(moves);
    }

    [Fact]
    public void MovesFrom_WhenTheEnemyBeyondIsShunned_StopsShortOfIt()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Wary))
            .Place(new CellId(1), Friend(Stepper))
            .Place(new CellId(3), Enemy(Cannon));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Equal([2], Targets(moves));
    }

    [Fact]
    public void MovesFrom_WhenAJumperHasEnemiesToJumpOneAfterAnother_MayStopAfterEachTakingThoseItJumped()
    {
        // Arrange
        Piece first = Enemy(Stepper);
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Jumper))
            .Place(new CellId(1), first)
            .Place(new CellId(3), Enemy(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Equal(
            ["2 over 1 taking stepper", "4 over 1,3 taking stepper"],
            moves.Select(move =>
                $"{move.To.Value} over {string.Join(',', move.Jumped.Select(cell => cell.Value))} taking "
                + move.Captured?.Kind.Value
            )
        );
        Assert.Same(first, moves[0].Captured);
    }

    [Fact]
    public void MovesFrom_WhenJumpByJumpAndEnemiesStandOneAfterAnother_OffersOnlyTheFirstJump()
    {
        // Arrange
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Jumper))
            .Place(new CellId(1), Enemy(Stepper))
            .Place(new CellId(3), Enemy(Stepper));

        // Act
        ImmutableList<Move> moves =
            this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy, isJumpByJump: true);

        // Assert
        Assert.Equal(
            ["2 over 1"],
            moves.Select(move => $"{move.To.Value} over {string.Join(',', move.Jumped.Select(cell => cell.Value))}")
        );
    }

    [Fact]
    public void MovesFrom_WhenAJumpersNeighboursAreFriendsOrHaveNoEmptyCellBeyond_CannotMove()
    {
        // Arrange - a friend to the right; to the left, an enemy, with a friend beyond it
        Position position = Position.Empty
            .Place(new CellId(2), Friend(Jumper))
            .Place(new CellId(3), Friend(Stepper))
            .Place(new CellId(1), Enemy(Stepper))
            .Place(new CellId(0), Friend(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(2), MySeat, IsEnemy);

        // Assert
        Assert.Empty(moves);
    }

    [Fact]
    public void MovesFrom_WhenAJumpersEnemyIsShunnedOrAtTheEdge_CannotJumpIt()
    {
        // Arrange - to the right, an enemy on the last cell; to the left, an enemy Cannon, which it shuns
        Position position = Position.Empty
            .Place(new CellId(4), Friend(Choosy))
            .Place(new CellId(5), Enemy(Stepper))
            .Place(new CellId(3), Enemy(Cannon));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(4), MySeat, IsEnemy);

        // Assert
        Assert.Empty(moves);
    }

    [Fact]
    public void MovesFrom_WhenAFlyerHasEnemiesFarAlongItsLine_LandsAnywhereBeyondEachNeverJumpingOneTwice()
    {
        // Arrange - the user's issue #742, a flying king as in International Draughts: an enemy next to it, another
        // two cells beyond that; from 5, the enemy on 4, already jumped, still stands, and is not jumped again
        Position position = Position.Empty
            .Place(new CellId(0), Friend(Flyer))
            .Place(new CellId(1), Enemy(Stepper))
            .Place(new CellId(4), Enemy(Stepper));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(0), MySeat, IsEnemy);

        // Assert
        Assert.Equal(
            ["2 over 1", "3 over 1", "5 over 1,4"],
            moves.Select(move => $"{move.To.Value} over {string.Join(',', move.Jumped.Select(cell => cell.Value))}")
                .Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public void MovesFrom_WhenAFlyersFirstPieceIsAFriendOrShunnedOrNone_CannotMove()
    {
        // Arrange - to the left, a Cannon two cells away, which it shuns; to the right, a friend, then an enemy
        Position position = Position.Empty
            .Place(new CellId(2), Friend(Flyer))
            .Place(new CellId(0), Enemy(Cannon))
            .Place(new CellId(3), Friend(Stepper))
            .Place(new CellId(4), Enemy(Stepper));
        Position alone = Position.Empty.Place(new CellId(2), Friend(Flyer));

        // Act
        ImmutableList<Move> moves = this._generator.MovesFrom(position, new CellId(2), MySeat, IsEnemy);
        ImmutableList<Move> movesAlone = this._generator.MovesFrom(alone, new CellId(2), MySeat, IsEnemy);

        // Assert
        Assert.Empty(moves);
        Assert.Empty(movesAlone);
    }

    [Fact]
    public void AttacksFrom_WhenAFlyerHasEmptyCellsThenAPiece_AttacksEachWithAnEmptyCellBeyond()
    {
        // Arrange - a friend two cells to the right, an empty cell beyond it; to the left, two empty cells, the second
        // at the edge
        Position position = Position.Empty
            .Place(new CellId(2), Friend(Flyer))
            .Place(new CellId(4), Friend(Stepper));

        // Act
        ImmutableList<Attack> attacks = this._generator.AttacksFrom(position, new CellId(2), MySeat);

        // Assert
        Assert.Equal([1, 4], attacks.Select(attack => attack.Target.Value).Order());
    }

    [Fact]
    public void AttacksFrom_WhenAJumperHasAnEmptyCellBeyondANeighbour_AttacksThatNeighbour()
    {
        // Arrange - on the second cell, with nothing beyond the first
        Position position = Position.Empty.Place(new CellId(1), Friend(Jumper));

        // Act
        ImmutableList<Attack> attacks = this._generator.AttacksFrom(position, new CellId(1), MySeat);

        // Assert
        Assert.Equal(2, Assert.Single(attacks).Target.Value);
    }

    [Fact]
    public void AttacksFrom_WhenAJumpersOnlyCellBeyondIsTaken_AttacksNothing()
    {
        // Arrange - on the last cell, a friend two cells to the left
        Position position = Position.Empty
            .Place(new CellId(5), Friend(Jumper))
            .Place(new CellId(3), Friend(Stepper));

        // Act
        ImmutableList<Attack> attacks = this._generator.AttacksFrom(position, new CellId(5), MySeat);

        // Assert
        Assert.Empty(attacks);
    }

    [Fact]
    public void AttacksFrom_WhenNoPieceIsThere_ThrowsArgumentException()
    {
        // Arrange - nothing beyond the empty position

        // Act
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => this._generator.AttacksFrom(Position.Empty, new CellId(0), MySeat)
        );

        // Assert
        Assert.Equal("from", exception.ParamName);
    }

    [Fact]
    public void AttacksFrom_WhenASliderMeetsAFriend_GuardsItAndGoesNoFurther()
    {
        // Arrange
        Piece slider = Friend(Slider);
        Position position = Position.Empty
            .Place(new CellId(2), slider)
            .Place(new CellId(4), Friend(Stepper));

        // Act
        ImmutableList<Attack> attacks = this._generator.AttacksFrom(position, new CellId(2), MySeat);

        // Assert
        Assert.Equal(
            [(slider, 2, 3), (slider, 2, 4), (slider, 2, 1), (slider, 2, 0)],
            attacks.Select(attack => (attack.Attacker, attack.From.Value, attack.Target.Value))
        );
    }

    [Fact]
    public void AttacksFrom_WhenAPieceOnlyMoves_AttacksNothing()
    {
        // Arrange
        Position position = Position.Empty.Place(new CellId(0), Friend(Walker));

        // Act
        ImmutableList<Attack> attacks = this._generator.AttacksFrom(position, new CellId(0), MySeat);

        // Assert
        Assert.Empty(attacks);
    }

    [Fact]
    public void AttacksFrom_WhenAPieceOnlyCaptures_AttacksTheEmptyCellItWouldCaptureOn()
    {
        // Arrange
        Position position = Position.Empty.Place(new CellId(0), Friend(Striker));

        // Act
        ImmutableList<Attack> attacks = this._generator.AttacksFrom(position, new CellId(0), MySeat);

        // Assert
        Assert.Equal(1, Assert.Single(attacks).Target.Value);
    }

    private static PieceKind Kind(PieceKindId id, MovementRule rule) => new(id, [rule]);

    private static Piece Friend(PieceKindId kind) => new(new PieceId(1), kind, MySeatId);

    private static Piece Enemy(PieceKindId kind) => new(new PieceId(2), kind, Theirs);

    private static bool IsEnemy(Piece piece) => piece.Owner != MySeatId;

    private static int[] Targets(ImmutableList<Move> moves) => [.. moves.Select(move => move.To.Value)];
}
