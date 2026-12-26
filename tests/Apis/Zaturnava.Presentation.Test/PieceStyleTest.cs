using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Presentation.Test;

public sealed class PieceStyleTest
{
    [Theory]
    [InlineData("pawn,boat,raja", true)]
    [InlineData("elephant", true)]
    [InlineData("horse", true)]
    [InlineData("pawn,boat", false)]
    [InlineData("xiangqi-elephant,xiangqi-horse,western-king", false)]
    public void HasChessForms_WhenTheSetChangesAnyOfTheKinds_IsTrue(string kinds, bool expected)
    {
        // Arrange - nothing beyond the kinds

        // Act
        bool hasChessForms = PieceStyle.HasChessForms(kinds.Split(','));

        // Assert
        Assert.Equal(expected, hasChessForms);
    }

    [Fact]
    public void EmblemOf_WhenTheSymbolIsTheElephant_IsTheChaturajiElephant()
    {
        // Act
        string? shape = PieceStyle.EmblemOf("elephant");

        // Assert
        Assert.Equal(PieceStyle.ShapeOf("elephant", PieceSet.Chaturaji), shape);
    }

    [Fact]
    public void EmblemOf_ForEachSymbol_IsAShapeAGlyphOrAGlyphWithWhatItAdds()
    {
        // Arrange - shapes alone; chess glyphs alone; chess glyphs with more drawn round them
        string[] shapes =
        [
            "star", "shield", "fan", "scroll", "tiara", "plumed-cap", "sword", "lance", "camel", "elephant", "giraffe",
            "dots", "catapult", "cannon", "grasshopper", "checker", "viking-helmet", "winged-hat",
            "cross", "compass-cross", "saltire", "leaping-cross", "star-cross",
        ];
        string[] glyphs = ["king", "queen", "rook", "bishop", "knight", "pawn"];
        string[] both =
        [
            "dragon-king", "dragon-bishop", "dragon-horse", "amazon", "chancellor", "manchu-chariot", "knightrider",
            "zebra", "xiangqi-horse", "shogi-knight",
        ];

        // Act
        (string? Shape, string? Glyph)[] drawn =
        [
            .. shapes.Concat(glyphs).Concat(both).Select(symbol =>
                (PieceStyle.EmblemOf(symbol), PieceStyle.EmblemGlyphOf(symbol))
            ),
        ];

        // Assert
        Assert.Equal(
            (shapes.Length + glyphs.Length + both.Length, shapes.Length + both.Length, glyphs.Length + both.Length,
                "♜︎"),
            (
                drawn.Distinct().Count(),
                drawn.Count(symbol => symbol.Shape is not null),
                drawn.Count(symbol => symbol.Glyph is not null),
                drawn[shapes.Length + 2].Glyph
            )
        );
    }

    [Theory]
    [InlineData("radiant-eye", true)]
    [InlineData("leaping-eye", true)]
    [InlineData("cannon-eye", true)]
    [InlineData("chancellor-eye", true)]
    [InlineData("eye", false)]
    [InlineData("queen", false)]
    public void EyeBadgeOf_WhenTheSymbolIsTheWitnesssKin_IsAnEyeWellInsideThePiece(string symbol, bool isBadged)
    {
        // Arrange - the user, 2026-12-26: the kin's small eye was "too close to the border and too small to see
        // clearly even on my 24 inch screen"; a piece's disc is 0.4 across from its centre
        // Act
        (string Almond, string Pupil)? eye = PieceStyle.EyeBadgeOf(symbol);

        // Assert
        Assert.Equal(isBadged, eye is { } drawn && Inside(drawn.Almond, 0.38) && Inside(drawn.Pupil, 0.38));
    }

    /// <summary>
    /// Whether the path lies within the distance of the piece's centre: a circle (M, then arcs) by its start and
    /// radius, its start being on its rim; else a start and quadratic curves (M, then Qs), by each curve's end and
    /// middle.
    /// </summary>
    private static bool Inside(string path, double distance)
    {
        double[] numbers =
        [
            .. path.Split(['M', 'Q', 'A', 'Z', ' '], StringSplitOptions.RemoveEmptyEntries)
                .Select(number => double.Parse(number, System.Globalization.CultureInfo.InvariantCulture)),
        ];
        if (path.Contains('A', StringComparison.Ordinal))
        {
            return Far(numbers[0] + numbers[2], numbers[1]) + numbers[2] <= distance;
        }

        (double X, double Y) from = (numbers[0], numbers[1]);
        bool inside = Far(from.X, from.Y) <= distance;
        foreach (double[] curve in numbers.Skip(2).Chunk(4))
        {
            double middleX = (0.25 * from.X) + (0.5 * curve[0]) + (0.25 * curve[2]);
            double middleY = (0.25 * from.Y) + (0.5 * curve[1]) + (0.25 * curve[3]);
            inside = inside && Far(middleX, middleY) <= distance && Far(curve[2], curve[3]) <= distance;
            from = (curve[2], curve[3]);
        }

        return inside;

        static double Far(double x, double y) => Math.Sqrt((x * x) + (y * y));
    }

    [Fact]
    public void EmblemOf_WhenTheSymbolIsNotKnownHere_IsNone()
    {
        // Act
        (string? shape, string? glyph) = (PieceStyle.EmblemOf("wizard"), PieceStyle.EmblemGlyphOf("wizard"));

        // Assert
        Assert.Equal(((string?)null, (string?)null), (shape, glyph));
    }

    [Fact]
    public void ClassEmblemOf_ForEachClass_IsAShapeOfItsOwnElseNone()
    {
        // Arrange
        string[] classes = ["leader", "infantry", "heavy", "cavalry", "artillery"];

        // Act
        string?[] shapes = [.. classes.Select(PieceStyle.ClassEmblemOf)];

        // Assert
        Assert.Equal(
            (classes.Length, 0, null),
            (
                shapes.OfType<string>().Distinct(StringComparer.Ordinal).Count(),
                shapes.Count(shape => shape == PieceStyle.EmblemOf("star") || shape == PieceStyle.EmblemOf("cannon")),
                PieceStyle.ClassEmblemOf("wizard")
            )
        );
    }

    [Theory]
    [InlineData("", "translate(0 0.24) scale(0.28)")]
    [InlineData("Sh", "translate(-0.1 0.24) scale(0.28)")]
    public void ClassPlacementBeside_WhenThePieceHasLettersOrNot_IsAtTheirLeftElseInTheMiddle(
        string letters,
        string expected
    )
    {
        // Act
        string placement = PieceStyle.ClassPlacementBeside(letters);

        // Assert
        Assert.Equal(expected, placement);
    }

    [Theory]
    [InlineData("raja", "\u265A\uFE0E")]
    [InlineData("elephant", "\u265C\uFE0E")]
    [InlineData("horse", "\u265E\uFE0E")]
    [InlineData("pawn", "\u265F\uFE0E")]
    public void GlyphOf_WhenTheKindMovesLikeAChessPieceInTheChessSet_IsThatPiece(string kind, string expected)
    {
        // Arrange
        PieceDto piece = new(0, kind, "Any", 0, 0);

        // Act
        string glyph = PieceStyle.GlyphOf(piece, PieceSet.Chess);

        // Assert
        Assert.Equal(expected, glyph);
    }

    [Theory]
    [InlineData(PieceSet.Chaturaji)]
    [InlineData(PieceSet.Chess)]
    public void GlyphOf_WhenTheKindIsUnknown_IsTheFirstLetterOfItsName(PieceSet set)
    {
        // Arrange
        PieceDto piece = new(0, "wazir", "Wazir", 0, 0);

        // Act
        string glyph = PieceStyle.GlyphOf(piece, set);

        // Assert
        Assert.Equal("W", glyph);
    }

    [Theory]
    [InlineData("raja", PieceSet.Chaturaji, "M-0.25 0.18")]
    [InlineData("elephant", PieceSet.Chaturaji, "M-0.14 0A")]
    [InlineData("horse", PieceSet.Chaturaji, "M0.18 0.26")]
    [InlineData("boat", PieceSet.Chaturaji, "M-0.27 0.1")]
    [InlineData("boat", PieceSet.Chess, "M-0.27 0.1")]
    public void ShapeOf_WhenTheKindIsDrawnAsAShape_IsItsPath(string kind, PieceSet set, string expected)
    {
        // Arrange - nothing beyond the style

        // Act
        string? shape = PieceStyle.ShapeOf(kind, set);

        // Assert
        Assert.StartsWith(expected, shape, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("horse", PieceSet.Chess)]
    [InlineData("pawn", PieceSet.Chaturaji)]
    public void ShapeOf_WhenTheKindIsDrawnAsAGlyph_IsNull(string kind, PieceSet set)
    {
        // Arrange - nothing beyond the style

        // Act
        string? shape = PieceStyle.ShapeOf(kind, set);

        // Assert
        Assert.Null(shape);
    }

    [Theory]
    [InlineData(PieceSet.Chess, "Black took Red's Rook; only Kings and Knights left, and a Horseshoe.")]
    [InlineData(PieceSet.Chaturaji, "Black took Red's Elephant; only Rajas and Horses left, and a Horseshoe.")]
    public void Named_WhenTheTextNamesPieces_NamesThemAsTheSetDoes(PieceSet set, string expected)
    {
        // Arrange
        const string text = "Black took Red's Elephant; only Rajas and Horses left, and a Horseshoe.";

        // Act
        string named = PieceStyle.Named(text, set);

        // Assert
        Assert.Equal(expected, named);
    }
}
