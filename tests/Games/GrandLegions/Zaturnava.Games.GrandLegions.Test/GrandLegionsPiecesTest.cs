using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Test;

/// <summary>
/// The catalogue, checked against pieces.md: each piece's reach from d4 on an empty 8 × 8 board, its own player
/// facing up the board, as the values count it; and the moves that set its pieces apart.
/// </summary>
public sealed class GrandLegionsPiecesTest
{
    private static readonly SquareGridTopology Board = new(8, 8);
    private static readonly CellId D4 = Board.CellAt(3, 3);
    private static readonly Seat MySeat = new(new SeatId(0), new Direction(0, 1));
    private static readonly SeatId TheirSeat = new(1);
    private static readonly MoveGenerator Generator = new(Board, GrandLegionsPieces.Kinds);

    public static TheoryData<string, int> Reaches => new()
    {
        { "dragon-king", 18 },
        { "fairy-general", 16 },
        { "western-king", 8 },
        { "xiangqi-general", 4 },
        { "janggi-general", 4 },
        { "gold-general", 6 },
        { "silver-general", 5 },
        { "shogi-pawn", 1 },
        { "western-pawn", 3 },
        { "janggi-guard", 4 },
        { "noble", 5 },
        { "janggi-soldier", 3 },
        { "minister", 4 },
        { "courtier", 4 },
        { "makruk-pawn", 3 },
        { "xiangqi-soldier", 3 },
        { "xiangqi-advisor", 4 },
        { "amazon", 35 },
        { "queen", 27 },
        { "chancellor", 22 },
        { "dragon-bishop", 21 },
        { "dragon-horse", 17 },
        { "lance", 4 },
        { "rook", 14 },
        { "bishop", 13 },
        { "knightrider", 12 },
        { "zebra", 8 },
        { "knight", 8 },
        { "shogi-knight", 2 },
        { "camel", 8 },
        { "xiangqi-horse", 8 },
        { "janggi-elephant", 8 },
        { "giraffe", 4 },
        { "alfil", 4 },
        { "threeleaper", 4 },
        { "xiangqi-elephant", 4 },
        { "war-engine", 4 },
        { "xiangqi-cannon", 14 },
        { "janggi-cannon", 0 },
        { "grasshopper", 0 },
        { "berolina-pawn", 3 },
        { "manchu-chariot", 22 },
        { "courier", 8 },
        { "evangelist", 8 },
        { "missionary", 14 },
        { "abbot", 13 },
        { "apostle", 16 },
        { "prophet", 27 },
        { "shogi-rook", 14 },
        { "shogi-bishop", 13 },
        { "shogi-king", 8 },
    };

    [Fact]
    public void Marks_WhenEveryPieceIsMarked_GiveEachAnAbbreviationOfItsOwn()
    {
        // Act
        ImmutableList<PieceMark> marks = [.. GrandLegionsPieces.Marks.Values];

        // Assert
        Assert.Equal(
            (GrandLegionsPieces.Catalogue.Count, GrandLegionsPieces.Catalogue.Count, 0),
            (
                marks.Count,
                marks.Select(mark => mark.Letters).Distinct(StringComparer.Ordinal).Count(),
                marks.Count(mark => mark.Letters.Length == 0)
            )
        );
    }

    [Fact]
    public void Marks_WhenPiecesShareASymbol_AreAlike()
    {
        // Arrange - a name's first word: "Pawn", "General", "Elephant", "Gold"
        static string NameOf(GrandPiece piece) => piece.Name.Split(' ', '(')[0];

        // Act
        ImmutableList<IGrouping<string, GrandPiece>> shared =
        [
            .. GrandLegionsPieces.Catalogue
                .GroupBy(piece => GrandLegionsPieces.Marks[piece.Id].Emblem)
                .Where(sharing => sharing.Count() > 1),
        ];

        // Assert
        Assert.Equal(
            "bishop:Bishop,cannon:Cannon,checker:Man,elephant:Elephant,king:King,pawn:Pawn,rook:Rook,"
                + "star:Fairy/General/Gold/Silver,sword:Soldier",
            string.Join(
                ',',
                shared
                    .OrderBy(sharing => sharing.Key, StringComparer.Ordinal)
                    .Select(sharing =>
                        sharing.Key + ":" + string.Join('/', sharing.Select(NameOf).Distinct(StringComparer.Ordinal))
                    )
            )
        );
    }

    [Theory]
    [InlineData("western-pawn", "pawn", "W", "infantry")]
    [InlineData("makruk-pawn", "pawn", "M", "infantry")]
    [InlineData("shogi-pawn", "pawn", "Sh", "infantry")]
    [InlineData("janggi-soldier", "sword", "SJ", "infantry")]
    [InlineData("minister", "scroll", "Mi", "infantry")]
    [InlineData("dragon-king", "dragon-king", "DK", "leader")]
    [InlineData("gold-general", "star", "Go", "leader")]
    [InlineData("amazon", "amazon", "Am", "heavy")]
    [InlineData("western-king", "king", "K", "leader")]
    [InlineData("queen", "queen", "Q", "heavy")]
    [InlineData("rook", "rook", "R", "heavy")]
    [InlineData("bishop", "bishop", "B", "heavy")]
    [InlineData("knight", "knight", "Kn", "cavalry")]
    [InlineData("xiangqi-horse", "xiangqi-horse", "HX", "cavalry")]
    [InlineData("shogi-knight", "shogi-knight", "Ke", "cavalry")]
    [InlineData("alfil", "elephant", "Al", "cavalry")]
    [InlineData("xiangqi-cannon", "cannon", "CX", "artillery")]
    [InlineData("berolina-pawn", "pawn", "Be", "infantry")]
    [InlineData("manchu-chariot", "manchu-chariot", "MC", "heavy")]
    [InlineData("courier", "winged-hat", "Co", "infantry")]
    [InlineData("evangelist", "cross", "Ev", "leader")]
    [InlineData("missionary", "compass-cross", "Ms", "leader")]
    [InlineData("abbot", "saltire", "Ab", "leader")]
    [InlineData("apostle", "leaping-cross", "Ap", "leader")]
    [InlineData("prophet", "star-cross", "Pr", "leader")]
    public void Marks_WhenAPieceIsMarked_AreItsSymbolAnyLettersAndItsClass(
        string kind,
        string emblem,
        string letters,
        string pieceClass
    )
    {
        // Act
        PieceMark mark = GrandLegionsPieces.Marks[new PieceKindId(kind)];

        // Assert
        Assert.Equal(new PieceMark(emblem, letters) { Class = pieceClass }, mark);
    }

    [Theory]
    [MemberData(nameof(Reaches))]
    public void Reach_WhenAloneOnTheBoard_IsWhatItsValueCounts(string kind, int expected)
    {
        // Arrange
        Position position = Position.Empty.Place(D4, Mine(new PieceKindId(kind)));

        // Act
        int reach = Reach(position);

        // Assert
        Assert.Equal(expected, reach);
    }

    [Theory]
    [InlineData("janggi-cannon", 10)]
    [InlineData("grasshopper", 8)]
    public void Reach_WhenAHopperHasAPieceOnEveryCellNextToIt_IsWhatItsValueCounts(string kind, int expected)
    {
        // Arrange
        Position position = Surrounded(Position.Empty.Place(D4, Mine(new PieceKindId(kind))));

        // Act
        int reach = Reach(position);

        // Assert
        Assert.Equal(expected, reach);
    }

    [Theory]
    [InlineData("xiangqi-horse", 0, 1, 6)]
    [InlineData("janggi-elephant", 1, 0, 6)]
    [InlineData("xiangqi-elephant", 1, 1, 3)]
    [InlineData("knight", 0, 1, 8)]
    public void Reach_WhenAPieceStandsNextToIt_BlocksOnlyTheLameLeapsThatPassIt(
        string kind,
        int columns,
        int rows,
        int expected
    )
    {
        // Arrange
        Position position = Position.Empty
            .Place(D4, Mine(new PieceKindId(kind)))
            .Place(Board.CellAt(3 + columns, 3 + rows), Theirs(GrandLegionsPieces.Rook, 2));

        // Act
        int reach = Reach(position);

        // Assert
        Assert.Equal(expected, reach);
    }

    [Fact]
    public void MovesFrom_WhenAJanggiCannonsOnlyScreenIsACannon_CannotMove()
    {
        // Arrange
        Position position = Position.Empty
            .Place(D4, Mine(GrandLegionsPieces.JanggiCannon))
            .Place(Board.CellAt(3, 4), Theirs(GrandLegionsPieces.XiangqiCannon, 2));

        // Act
        ImmutableList<Move> moves = Generator.MovesFrom(position, D4, MySeat, _ => true);

        // Assert
        Assert.Empty(moves);
    }

    [Fact]
    public void MovesFrom_WhenAXiangqiCannonHasAScreen_TakesOnlyByHoppingIt()
    {
        // Arrange - a screen on d5, and an enemy beyond it on d7
        Position position = Position.Empty
            .Place(D4, Mine(GrandLegionsPieces.XiangqiCannon))
            .Place(Board.CellAt(3, 4), Theirs(GrandLegionsPieces.Rook, 2))
            .Place(Board.CellAt(3, 6), Theirs(GrandLegionsPieces.Rook, 3));

        // Act
        ImmutableList<Move> captures =
            [.. Generator.MovesFrom(position, D4, MySeat, _ => true).Where(move => move.Captured is not null)];

        // Assert
        Assert.Equal("d7", Board.NameOf(Assert.Single(captures).To));
    }

    [Fact]
    public void MovesFrom_WhenABerolinaPawnHasPiecesAhead_MovesDiagonallyAndTakesOnlyStraightAhead()
    {
        // Arrange - enemies on d5, straight ahead, and on e5, diagonally ahead; c5 empty
        Position position = Position.Empty
            .Place(D4, Mine(GrandLegionsPieces.BerolinaPawn))
            .Place(Board.CellAt(3, 4), Theirs(GrandLegionsPieces.Rook, 2))
            .Place(Board.CellAt(4, 4), Theirs(GrandLegionsPieces.Rook, 3));

        // Act
        ImmutableList<Move> moves = Generator.MovesFrom(position, D4, MySeat, _ => true);

        // Assert
        Assert.Equal(
            "c5,d5x",
            string.Join(
                ',',
                moves.Select(move => Board.NameOf(move.To) + (move.Captured is null ? "" : "x"))
                    .Order(StringComparer.Ordinal)
            )
        );
    }

    [Fact]
    public void MovesFrom_WhenAManchuChariotHasAScreen_TakesBeyondItAsACannonAndBeforeItAsARook()
    {
        // Arrange - an enemy screen on d5, and another enemy beyond it on d7
        Position position = Position.Empty
            .Place(D4, Mine(GrandLegionsPieces.ManchuChariot))
            .Place(Board.CellAt(3, 4), Theirs(GrandLegionsPieces.Rook, 2))
            .Place(Board.CellAt(3, 6), Theirs(GrandLegionsPieces.Rook, 3));

        // Act
        ImmutableList<Move> captures =
            [.. Generator.MovesFrom(position, D4, MySeat, _ => true).Where(move => move.Captured is not null)];

        // Assert
        Assert.Equal(
            "d5,d7",
            string.Join(',', captures.Select(move => Board.NameOf(move.To)).Order(StringComparer.Ordinal))
        );
    }

    [Fact]
    public void Catalogue_WhenListed_HasEveryPieceOnceInItsClass()
    {
        // Arrange - nothing beyond the catalogue

        // Act
        ImmutableDictionary<PieceClass, int> counts = GrandLegionsPieces.Catalogue
            .GroupBy(piece => piece.Class)
            .ToImmutableDictionary(group => group.Key, group => group.Count());

        // Assert
        Assert.Equal(
            // the Man infantry since 2026-12-18, artillery before; Shogi's King, Rook and Bishop since 2026-12-19;
            // Janggi's Chariot since 2026-12-20; the Witness, infantry, since 2026-12-22; the Draughts Man and King
            // since 2026-12-23
            (59, 16, 15, 13, 12, 3),
            (
                GrandLegionsPieces.ById.Count,
                counts[PieceClass.Leader],
                counts[PieceClass.Infantry],
                counts[PieceClass.Heavy],
                counts[PieceClass.Cavalry],
                counts[PieceClass.Artillery]
            )
        );
    }

    [Theory]
    [InlineData(GrandLegionsPieces.ShogiSliders - 1, "western-king,rook,bishop")]
    [InlineData(GrandLegionsPieces.ShogiSliders, "shogi-rook,shogi-bishop,shogi-king")]
    public void IsOf_WhenShogisOwnPiecesAreAsked_AreItsOwnSinceTheyCameWesternOnesBefore(int edition, string expected)
    {
        // Arrange - report 2e56492e: Musashi was dealt the Western Rook and Bishop, which are no mercenaries
        ImmutableList<PieceKindId> sliders =
        [
            GrandLegionsPieces.WesternKing, GrandLegionsPieces.Rook, GrandLegionsPieces.Bishop,
            GrandLegionsPieces.ShogiRook, GrandLegionsPieces.ShogiBishop, GrandLegionsPieces.ShogiKing,
        ];

        // Act
        ImmutableList<PieceKindId> shogis =
        [
            .. sliders.Where(kind => GrandLegionsPieces.ById[kind].IsOf("Shogi", edition)
                && GrandLegionsPieces.ById[kind].Edition <= edition
            ),
        ];

        // Assert
        Assert.Equal(expected, string.Join(',', shogis.Select(kind => kind.Value)));
    }

    [Fact]
    public void Catalogue_WhenShogisSlidersPromote_BecomeItsDragons()
    {
        // Arrange - the user, 2026-12-19: "include suitable promotions from Bishop (Shogi) to Dragon Horse and from
        // Rook (Shogi) to Dragon King"

        // Act
        GrandPiece rook = GrandLegionsPieces.ById[GrandLegionsPieces.ShogiRook];
        GrandPiece bishop = GrandLegionsPieces.ById[GrandLegionsPieces.ShogiBishop];

        // Assert - in the far three ranks, as every Shogi piece
        Assert.Equal(
            ("dragon-king", "dragon-horse", false, false),
            (rook.PromotesTo.Single().Value, bishop.PromotesTo.Single().Value, rook.PromotesOnLastRow,
                bishop.PromotesOnLastRow)
        );
    }

    [Fact]
    public void Catalogue_WhenAPiecePromotes_PromotesIntoPiecesOfTheCatalogue()
    {
        // Arrange - nothing beyond the catalogue

        // Act
        ImmutableList<PieceKindId> into = [.. GrandLegionsPieces.Catalogue.SelectMany(piece => piece.PromotesTo)];

        // Assert
        Assert.All(into, kind => Assert.True(GrandLegionsPieces.ById.ContainsKey(kind)));
    }

    [Fact]
    public void Catalogue_WhenValued_IsWorthWhatTheGamesTableSaysForEveryPieceAndNoOther()
    {
        // Arrange
        ImmutableDictionary<PieceKindId, int> table =
            PieceValues.Of(typeof(GrandLegionsPieces).Assembly, QuickGame.GameId);

        // Act
        ImmutableDictionary<PieceKindId, int> values =
            GrandLegionsPieces.Catalogue.ToImmutableDictionary(piece => piece.Id, piece => piece.Value);

        // Assert
        Assert.Equal(table, values);
        Assert.Equal(
            (78, 8, 2),
            (
                values[GrandLegionsPieces.DragonKing],
                values[GrandLegionsPieces.WesternPawn],
                values[GrandLegionsPieces.XiangqiAdvisor]
            )
        );
    }

    [Theory]
    [InlineData("tafl-king", 71, 74, 68, 68, 68)]
    [InlineData("swede", 11, 14, 7, 7, 7)]
    [InlineData("checkers-king", 64, 67, 63, 72, 63)]
    [InlineData("man", 54, 4, 3, 4, 3)]
    [InlineData("rook", 14, 14, 14, 14, 14)]
    public void ValueAt_WhenThePieceWasRepricedOrNot_IsItsEarlierValueInAnEarlierGame(
        string kind,
        int before,
        int since,
        int unrevised,
        int revised,
        int now
    )
    {
        // Arrange - the pieces that take several in one move, repriced in edition 5, again by what they earned in
        // edition 26 (the Man's 3 before its premium), again for their new moves in edition 35 (the Man jumping
        // backward too, the King flying: the user's issue #742), and back again in edition 39, as those moves went to
        // the Draughts Man and King; the Rook, never
        GrandPiece piece = GrandLegionsPieces.ById[new PieceKindId(kind)];

        // Act
        (int Before, int Since, int Unrevised, int Revised, int Later) values = (
            piece.ValueAt(GrandLegionsPieces.MultipleCapturesRepriced - 1),
            piece.ValueAt(GrandLegionsPieces.MultipleCapturesRepriced),
            piece.ValueAt(GrandLegionsPieces.CheckersRevised - 1),
            piece.ValueAt(GrandLegionsPieces.DraughtsAdded - 1),
            piece.ValueAt(int.MaxValue)
        );

        // Assert
        Assert.Equal((before, since, unrevised, revised, now), values);
    }

    [Fact]
    public void ValueAt_WhenTheGuardIsPricedInAGameBeforeEditionSevenOrSince_IsSevenThenBelowTheMinister()
    {
        // Arrange - its reach counted inside its palace (pieces.md, The Guard's palace lines): below the Minister,
        // which may roam the board and promote
        GrandPiece guard = GrandLegionsPieces.ById[GrandLegionsPieces.JanggiGuard];
        GrandPiece minister = GrandLegionsPieces.ById[GrandLegionsPieces.Minister];

        // Act
        (int Before, int Since, int Minister) values = (
            guard.ValueAt(GrandLegionsPieces.GuardRepriced - 1),
            guard.ValueAt(GrandLegionsPieces.GuardRepriced),
            minister.Value
        );

        // Assert
        Assert.Equal((7, 4, 5), values);
    }

    /// <summary>The cells the piece on d4 could move or capture on, each once.</summary>
    private static int Reach(Position position) =>
        Generator.MovesFrom(position, D4, MySeat, _ => true)
            .Select(move => move.To)
            .Concat(Generator.AttacksFrom(position, D4, MySeat).Select(attack => attack.Target))
            .Distinct()
            .Count();

    /// <summary>The position, with an enemy Rook on every cell next to d4.</summary>
    private static Position Surrounded(Position position) =>
        Board.Resolve(DirectionSets.Any, MySeat.Forward)
            .Select((direction, index) => (Cell: Board.Step(D4, direction)!.Value, Id: 10 + index))
            .Aggregate(position, (around, next) => around.Place(next.Cell, Theirs(GrandLegionsPieces.Rook, next.Id)));

    private static Piece Mine(PieceKindId kind) => new(new PieceId(1), kind, MySeat.Id);

    private static Piece Theirs(PieceKindId kind, int id) => new(new PieceId(id), kind, TheirSeat);
}
