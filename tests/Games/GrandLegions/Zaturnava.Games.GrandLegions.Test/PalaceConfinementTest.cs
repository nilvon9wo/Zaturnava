using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

public sealed class PalaceConfinementTest
{
    /// <summary>Seat 0's palace, cells 0 to 8; seat 1's, cells 20 to 28.</summary>
    private static readonly ImmutableDictionary<SeatId, ImmutableList<CellId>> Palaces =
        ImmutableDictionary<SeatId, ImmutableList<CellId>>.Empty
            .Add(new SeatId(0), [.. Enumerable.Range(0, 9).Select(cell => new CellId(cell))])
            .Add(new SeatId(1), [.. Enumerable.Range(20, 9).Select(cell => new CellId(cell))]);

    [Theory]
    [InlineData("janggi-guard", 4, 5, true)]
    [InlineData("janggi-guard", 4, 10, false)]
    [InlineData("xiangqi-advisor", 24, 25, true)]
    [InlineData("xiangqi-advisor", 24, 10, false)]
    [InlineData("janggi-general", 8, 9, false)]
    [InlineData("janggi-guard", 10, 11, true)]
    [InlineData("janggi-guard", 10, 4, true)]
    [InlineData("western-king", 4, 10, true)]
    public void MayMove_WhenAPieceMovesFromWhereItStands_KeepsAConfinedOneInThePalaceItIsIn(
        string kind,
        int from,
        int to,
        bool mayMove
    )
    {
        // Arrange - a confined piece in a palace stays in it; one outside every palace moves freely, into one too
        GameState state = Game(Palaces);
        Piece piece = new(new PieceId(1), new PieceKindId(kind), new SeatId(0));

        // Act
        bool isAllowed = PalaceConfinement.MayMove(state, new Move(piece, new CellId(from), new CellId(to), null));

        // Assert
        Assert.Equal(mayMove, isAllowed);
    }

    [Theory]
    [InlineData("xiangqi-general", "western-king", true)]
    [InlineData("xiangqi-general", "queen", false)]
    [InlineData("janggi-general", "western-king", false)]
    public void MayMove_WhenAGeneralLeavesItsPalaceOntoAPiece_LetsOnlyTheXiangqiGeneralFlyOntoALeader(
        string general,
        string target,
        bool mayMove
    )
    {
        // Arrange - the piece stands on cell 40, outside every palace
        Piece taken = new(new PieceId(2), new PieceKindId(target), new SeatId(1));
        GameState state = Game(Palaces) with { Position = Position.Empty.Place(new CellId(40), taken) };
        Piece piece = new(new PieceId(1), new PieceKindId(general), new SeatId(0));

        // Act
        bool isAllowed = PalaceConfinement.MayMove(state, new Move(piece, new CellId(4), new CellId(40), null));

        // Assert
        Assert.Equal(mayMove, isAllowed);
    }

    [Fact]
    public void MayMove_WhenAConfinedPiecesConfinementWasBoughtOff_LetsItLeaveItsPalace()
    {
        // Arrange - a Janggi Guard in seat 0's palace, its confinement bought off
        Piece guard = new(new PieceId(1), GrandLegionsPieces.JanggiGuard, new SeatId(0));
        GameState state = Game(Palaces) with { Lifts = [new Lift(guard.Id, guard.Kind, LiftKind.Area)] };

        // Act
        bool isAllowed = PalaceConfinement.MayMove(state, new Move(guard, new CellId(4), new CellId(10), null));

        // Assert
        Assert.True(isAllowed);
    }

    [Fact]
    public void MayMove_WhenTheGameHasNoPalaces_LetsAConfinedPieceGoAnywhere()
    {
        // Arrange
        GameState state = Game(null);
        Piece guard = new(new PieceId(1), GrandLegionsPieces.JanggiGuard, new SeatId(0));

        // Act
        bool isAllowed = PalaceConfinement.MayMove(state, new Move(guard, new CellId(4), new CellId(40), null));

        // Assert
        Assert.True(isAllowed);
    }

    [Theory]
    [InlineData(PalaceConfinement.DesperationEdition, "janggi-guard", false, false, true)]
    [InlineData(PalaceConfinement.DesperationEdition, "janggi-guard,rook", false, false, false)]
    [InlineData(PalaceConfinement.DesperationEdition - 1, "janggi-guard", false, false, false)]
    [InlineData(PalaceConfinement.DesperationEdition, "", false, false, false)]
    [InlineData(PalaceConfinement.DesperationEdition, "janggi-guard", true, false, false)]
    [InlineData(PalaceConfinement.DesperationEdition, "janggi-guard,rook", false, true, true)]
    public void IsDesperate_WhenAnArmysPiecesOnTheBoardAreAllPalaceBound_IsSoFromTheEditionThatSaysSo(
        int edition,
        string kinds,
        bool isLifted,
        bool wasDesperate,
        bool isDesperate
    )
    {
        // Arrange - seat 0's pieces on cells 0, 1, ...; the first lifted out of its palace, or the seat in Desperation
        // since a turn's end (the user's comment on #722: "It activates automatically when no surviving pieces have
        // normal permission to leave the palace"; it stays "even if other pieces escape, are ransomed, are hired")
        ImmutableList<Piece> army =
        [
            .. kinds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select((kind, index) => new Piece(new PieceId(index + 1), new PieceKindId(kind), new SeatId(0))),
        ];
        GameState state = Game(Palaces) with
        {
            Position = army.Select((piece, index) => (piece, index))
                .Aggregate(Position.Empty, (board, placed) => board.Place(new CellId(placed.index), placed.piece)),
            Lifts = isLifted ? [new Lift(army[0].Id, army[0].Kind, LiftKind.Area)] : [],
            Desperate = wasDesperate ? [new SeatId(0)] : [],
            Edition = edition,
        };

        // Act
        bool isInDesperation = PalaceConfinement.IsDesperate(state, new SeatId(0));

        // Assert
        Assert.Equal(isDesperate, isInDesperation);
    }

    [Theory]
    [InlineData(4, 13, 3, true)]
    [InlineData(4, 40, 3, false)]
    [InlineData(4, 40, 80, true)]
    [InlineData(4, 5, 3, true)]
    public void MayMove_WhenTheArmyIsInDesperation_LetsAPalaceBoundPieceOutStayingNearItsLeader(
        int from,
        int to,
        int leader,
        bool mayMove
    )
    {
        // Arrange - on a 9 × 9 board, seat 0 in Desperation: a Janggi Guard on e1 (4) and its Janggi General near it on
        // d1 (3), or far off on i9 (80); the Guard out of the palace to e2 (13) or e5 (40), or within it to f1 (5)
        SquareGridTopology grid = new(9, 9);
        Piece guard = new(new PieceId(1), GrandLegionsPieces.JanggiGuard, new SeatId(0));
        Piece general = new(new PieceId(2), GrandLegionsPieces.JanggiGeneral, new SeatId(0));
        GameState state = Game(Palaces) with
        {
            Position = Position.Empty.Place(new CellId(from), guard).Place(new CellId(leader), general),
            Desperate = [new SeatId(0)],
            Edition = PalaceConfinement.DesperationEdition,
        };
        Move move = new(guard, new CellId(from), new CellId(to), null);

        // Act
        bool isAllowed = PalaceConfinement.MayMove(state, grid, move);

        // Assert
        Assert.Equal(mayMove, isAllowed);
    }

    [Fact]
    public void MayMove_WhenAPalaceBoundPieceOfAnArmyInDesperationHadItsConfinementBoughtOff_GoesFarFromItsLeader()
    {
        // Arrange - seat 0 in Desperation, its Guard on e1 lifted, its General beside it on d1
        SquareGridTopology grid = new(9, 9);
        Piece guard = new(new PieceId(1), GrandLegionsPieces.JanggiGuard, new SeatId(0));
        GameState state = Game(Palaces) with
        {
            Position = Position.Empty
                .Place(new CellId(4), guard)
                .Place(new CellId(3), new Piece(new PieceId(2), GrandLegionsPieces.JanggiGeneral, new SeatId(0))),
            Lifts = [new Lift(guard.Id, guard.Kind, LiftKind.Area)],
            Desperate = [new SeatId(0)],
            Edition = PalaceConfinement.DesperationEdition,
        };

        // Act
        bool isAllowed = PalaceConfinement.MayMove(state, grid, new Move(guard, new CellId(4), new CellId(40), null));

        // Assert - no leash for a piece free of its palace anyway
        Assert.True(isAllowed);
    }

    [Fact]
    public void MayMove_WhenTheArmyIsNotInDesperation_KeepsAPalaceBoundPieceInItsPalace()
    {
        // Arrange - a Janggi Guard in seat 0's palace and a Rook of its outside it
        SquareGridTopology grid = new(9, 9);
        Piece guard = new(new PieceId(1), GrandLegionsPieces.JanggiGuard, new SeatId(0));
        GameState state = Game(Palaces) with
        {
            Position = Position.Empty
                .Place(new CellId(4), guard)
                .Place(new CellId(40), new Piece(new PieceId(2), GrandLegionsPieces.Rook, new SeatId(0))),
            Edition = PalaceConfinement.DesperationEdition,
        };

        // Act
        bool isAllowed = PalaceConfinement.MayMove(state, grid, new Move(guard, new CellId(4), new CellId(13), null));

        // Assert
        Assert.False(isAllowed);
    }

    [Fact]
    public void Confined_WhenAsked_IsEveryPieceOnlyItsPalaceHolds()
    {
        // Arrange - nothing beyond the catalogue

        // Act
        ImmutableHashSet<PieceKindId> confined = PalaceConfinement.Confined;

        // Assert - the Janggi Soldier only gains a power in a palace
        Assert.Equal(
            "janggi-general|janggi-guard|xiangqi-advisor|xiangqi-general",
            string.Join('|', confined.Select(kind => kind.Value).Order(StringComparer.Ordinal))
        );
    }

    private static GameState Game(ImmutableDictionary<SeatId, ImmutableList<CellId>>? palaces) =>
        new(Position.Empty, [], TeamGraph.FromTeams([]), null, 0, [], []) { Palaces = palaces };
}
