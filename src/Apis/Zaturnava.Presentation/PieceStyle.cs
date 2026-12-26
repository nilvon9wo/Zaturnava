using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Presentation;

/// <summary>
/// How a piece is drawn and named, as the player has chosen (<see cref="PieceSet"/>). Chaturaji: as a
/// silhouette of what it is (a crown for the Raja, an elephant, a horse's head, a boat), by its own
/// name. Chess: as the chess piece that moves most like it (the Elephant moves like a Rook), by that
/// piece's name - but the Boat, which chess lacks, as a boat. Either way a Pawn is a chess pawn, and
/// any other kind is its name's first letter. Kinds are known only by their ids, so a ruleset with
/// other pieces still draws.
/// </summary>
public static partial class PieceStyle
{
    /// <summary>Asks for the text (not the emoji) form of the chess symbols, so that they take a colour.</summary>
    private const string TextPresentation = "\uFE0E";

    private const string Boat =
        "M-0.27 0.1H0.27L0.17 0.24H-0.17Z"
            + "M-0.02 0.08V-0.3H0.02V0.08Z"
            + "M0.05 -0.27L0.23 0.05H0.05Z"
            + "M-0.05 -0.18V0.05H-0.21Z";

    private static readonly ImmutableDictionary<string, string> ChessSymbols =
        ImmutableDictionary<string, string>.Empty
            .Add("raja", "\u265A")
            .Add("elephant", "\u265C")
            .Add("horse", "\u265E")
            .Add("pawn", "\u265F");

    private const string Crown =
        "M-0.25 0.18H0.25L0.28 -0.14L0.13 0L0 -0.22L-0.13 0L-0.28 -0.14Z"
            + "M-0.25 0.17V0.26H0.25V0.17Z";

    private const string HorseHead =
        "M0.18 0.26H-0.12L-0.06 0.06L-0.24 0.02L-0.27 -0.08L-0.06 -0.24L0 -0.32L0.05 -0.22"
            + "Q0.24 -0.12 0.18 0.26Z";

    private const string Elephant =
        "M-0.14 0A0.2 0.14 0 1 0 0.26 0A0.2 0.14 0 1 0 -0.14 0Z"
            + "M-0.27 -0.06A0.11 0.11 0 1 0 -0.05 -0.06A0.11 0.11 0 1 0 -0.27 -0.06Z"
            + "M-0.27 -0.04Q-0.33 0.12 -0.26 0.24L-0.21 0.22Q-0.26 0.12 -0.2 0Z"
            + "M-0.08 0.08V0.26H-0.01V0.08Z"
            + "M0.03 0.08V0.26H0.1V0.08Z"
            + "M0.14 0.08V0.26H0.21V0.08Z";

    /// <summary>Two dragon's wings, either side of the piece a Dragon is drawn as.</summary>
    private const string Wings =
        "M0.24 -0.05L0.3 -0.27Q0.39 -0.21 0.44 -0.1L0.39 -0.08L0.41 0.02L0.33 0L0.3 0.1Z"
            + "M-0.24 -0.05L-0.3 -0.27Q-0.39 -0.21 -0.44 -0.1L-0.39 -0.08L-0.41 0.02L-0.33 0L-0.3 0.1Z";

    /// <summary>A small horseshoe, at the right of a piece that also leaps as a Knight does.</summary>
    private const string KnightsLeap =
        "M0.27 0.06V0.14A0.09 0.09 0 0 0 0.45 0.14V0.06H0.41V0.14A0.05 0.05 0 0 1 0.31 0.14V0.06Z";

    /// <summary>A small cannon, at the left of a piece that also takes as a Cannon does, by hopping a piece.</summary>
    private const string CannonsHop =
        "M-0.46 0.02L-0.3 -0.08L-0.27 -0.03L-0.43 0.07Z"
            + "M-0.46 0.08A0.04 0.04 0 1 1 -0.38 0.08A0.04 0.04 0 1 1 -0.46 0.08Z";

    /// <summary>A small diagonal cross, a palace's lines, at the left of a piece that also slides along them.</summary>
    private const string PalaceLines =
        "M-0.46 -0.1L-0.42 -0.14L-0.26 0.02L-0.3 0.06Z" + "M-0.3 -0.14L-0.26 -0.1L-0.42 0.06L-0.46 0.02Z";

    /// <summary>The Evangelist's cross.</summary>
    private const string Cross = "M-0.05 -0.3H0.05V-0.14H0.2V-0.04H0.05V0.3H-0.05V-0.04H-0.2V-0.14H-0.05Z";

    /// <summary>A diagonal cross, as the Abbot slides.</summary>
    private const string Saltire =
        "M-0.26 -0.2L-0.2 -0.26L0.26 0.2L0.2 0.26Z" + "M0.2 -0.26L0.26 -0.2L-0.2 0.26L-0.26 0.2Z";

    /// <summary>The Witness's eye, which converts what it sees held next to it; its kin's too.</summary>
    private const string Eye =
        "M-0.3 0Q0 -0.26 0.3 0Q0 -0.18 -0.3 0Z"
            + "M-0.3 0Q0 0.26 0.3 0Q0 0.18 -0.3 0Z"
            + "M-0.09 0A0.09 0.09 0 1 1 0.09 0A0.09 0.09 0 1 1 -0.09 0Z";

    /// <summary>
    /// The eye's almond, of the Witness's kin, about the piece's centre unscaled, at its upper left: twice the width
    /// the first small eye had, and well inside the piece's rim (the user, 2026-12-26: it was "too close to the border
    /// and too small to see clearly even on my 24 inch screen"). Drawn over the symbol, outlined in the piece's own
    /// colour, so that it stands clear of what it overlaps.
    /// </summary>
    private const string EyeBadge = "M-0.31 -0.2Q-0.17 -0.38 -0.03 -0.2Q-0.17 -0.02 -0.31 -0.2Z";

    /// <summary>The badge eye's pupil, in the piece's own colour.</summary>
    private const string EyeBadgePupil = "M-0.22 -0.2A0.05 0.05 0 1 1 -0.12 -0.2A0.05 0.05 0 1 1 -0.22 -0.2Z";

    /// <summary>The symbols of the Witness's kin, each drawn as the piece it moves as, with the badge eye.</summary>
    private static readonly ImmutableHashSet<string> EyeBadged =
        ["radiant-eye", "leaping-eye", "cannon-eye", "chancellor-eye"];

    /// <summary>
    /// SVG path data for each symbol a marked piece is drawn with (Proposed), about the piece's centre as a shape is,
    /// alike for pieces alike (Stated): a star for every General; a shield for the Guard, a fan for the Advisor, a
    /// scroll for the Minister, a tiara for the Noble, a plumed cap for the Courtier, a sword for a Soldier; a lance
    /// with its pennant; a camel, an elephant, a giraffe, three dots for the Threeleaper, a catapult for the War
    /// Engine; a cannon on its wheel, and a grasshopper; a draughtsman for the Man of Checkers, a horned helmet for
    /// the Swede; a messenger's winged hat for the Courier; a cross for the Evangelist, and for its kin a cross of how
    /// each moves: the Missionary's arrow-tipped, along the lines it slides; the Abbot's a saltire, diagonal; the
    /// Apostle's the Evangelist's with the Knight's horseshoe; the Prophet's both crosses at once; an eye for the
    /// Witness, which converts what it sees held next to it, and for its kin the piece each moves as, with an eye over
    /// it (<see cref="EyeBadgeOf"/>; the user, 2026-12-26: their icons "look almost the same even though their
    /// movement is ... quite different"):
    /// the Preacher the Queen, the Pilgrim the Knight, the Herald a cannon, the Friar the Chancellor. A piece drawn as
    /// a chess piece with more to it has here what it adds (<see cref="SymbolGlyphs"/>): a Dragon its wings; the Amazon
    /// and Chancellor a small horseshoe, as they leap as a Knight does too, and the Manchu Chariot a small cannon
    /// besides, as it also takes as a Cannon does; the Janggi Chariot a small diagonal cross, a palace's lines, as it
    /// also slides along them; and the Knight's kin the mark of how they differ: the Knightrider
    /// speed lines, as it rides on, the Zebra stripes, the Xiangqi Horse a block, as its leap may be blocked, and the
    /// Shogi Knight an arrow pointing ahead, as it leaps only forward.
    /// </summary>
    private static readonly ImmutableDictionary<string, string> Symbols =
        ImmutableDictionary<string, string>.Empty
            .Add(
                "star",
                "M0 -0.3L0.071 -0.097L0.285 -0.093L0.114 0.037L0.176 0.243L0 0.12L-0.176 0.243L-0.114 0.037"
                    + "L-0.285 -0.093L-0.071 -0.097Z"
            )
            .Add("dragon-king", Wings)
            .Add("dragon-bishop", Wings)
            .Add("dragon-horse", Wings)
            .Add("amazon", KnightsLeap)
            .Add("chancellor", KnightsLeap)
            .Add("manchu-chariot", KnightsLeap + CannonsHop)
            .Add("janggi-chariot", PalaceLines)
            .Add(
                "knightrider",
                "M-0.46 -0.14H-0.26V-0.1H-0.46Z" + "M-0.42 -0.02H-0.26V0.02H-0.42Z" + "M-0.46 0.1H-0.26V0.14H-0.46Z"
            )
            .Add(
                "zebra",
                "M0.26 -0.2H0.31L0.37 0.1H0.32Z"
                    + "M0.36 -0.2H0.41L0.45 0.02H0.4Z"
                    + "M-0.31 -0.2H-0.26L-0.32 0.1H-0.37Z"
                    + "M-0.41 -0.2H-0.36L-0.4 0.02H-0.45Z"
            )
            .Add("xiangqi-horse", "M-0.44 -0.06H-0.28V0.1H-0.44Z")
            .Add("shogi-knight", "M-0.36 -0.22L-0.26 -0.08H-0.33V0.14H-0.39V-0.08H-0.46Z")
            .Add("shield", "M-0.24 -0.28H0.24V0Q0.24 0.18 0 0.3Q-0.24 0.18 -0.24 0Z")
            .Add("fan", "M0 0.2L-0.28 -0.08A0.3 0.3 0 0 1 0.28 -0.08Z" + "M-0.03 0.18H0.03V0.3H-0.03Z")
            .Add(
                "scroll",
                "M-0.18 -0.2H0.18V0.2H-0.18Z"
                    + "M-0.26 -0.26H0.26V-0.16H-0.26Z"
                    + "M-0.26 0.16H0.26V0.26H-0.26Z"
                    + Circle(-0.26, -0.21, 0.05)
                    + Circle(0.26, -0.21, 0.05)
                    + Circle(-0.26, 0.21, 0.05)
                    + Circle(0.26, 0.21, 0.05)
            )
            .Add(
                "tiara",
                "M-0.26 0.12L-0.22 -0.1L-0.1 0.02L0 -0.26L0.1 0.02L0.22 -0.1L0.26 0.12Z"
                    + "M-0.26 0.14H0.26V0.24H-0.26Z"
            )
            .Add(
                "plumed-cap",
                "M-0.18 0.06Q-0.18 -0.14 0 -0.14Q0.18 -0.14 0.18 0.06Z"
                    + "M-0.3 0.06H0.3Q0.3 0.16 0 0.16Q-0.3 0.16 -0.3 0.06Z"
                    + "M0.06 -0.08Q0.22 -0.24 0.02 -0.32Q0.3 -0.3 0.1 -0.1Z"
            )
            .Add(
                "sword",
                "M0 -0.3L0.045 -0.22V0.1H-0.045V-0.22Z"
                    + "M-0.16 0.1H0.16V0.15H-0.16Z"
                    + "M-0.03 0.15H0.03V0.25H-0.03Z"
                    + Circle(0, 0.27, 0.04)
            )
            .Add(
                "lance",
                "M0 -0.3L0.06 -0.16H-0.06Z" + "M-0.025 -0.16H0.025V0.3H-0.025Z" + "M0.025 -0.14L0.22 -0.08L0.025 -0.02Z"
            )
            .Add(
                "camel",
                "M-0.3 -0.14L-0.22 -0.2L-0.18 -0.12L-0.16 0Q-0.1 -0.24 -0.02 -0.04Q0.06 -0.24 0.14 -0.04L0.24 0"
                    + "L0.24 0.1L0.2 0.1L0.2 0.28L0.15 0.28L0.15 0.1L-0.05 0.1L-0.05 0.28L-0.1 0.28L-0.1 0.1"
                    + "L-0.16 0.08L-0.24 -0.08L-0.3 -0.08Z"
            )
            .Add("elephant", Elephant)
            .Add(
                "giraffe",
                "M-0.06 -0.3L0.06 -0.3L0.08 -0.24L0.02 -0.22L0.02 0.02L0.2 0.06L0.2 0.28L0.15 0.28L0.15 0.12"
                    + "L-0.1 0.12L-0.1 0.28L-0.15 0.28L-0.15 0.06L-0.04 0L-0.04 -0.22Z"
            )
            .Add("dots", Circle(0, -0.2, 0.07) + Circle(0, 0, 0.07) + Circle(0, 0.2, 0.07))
            .Add(
                "catapult",
                "M-0.26 0.14H0.26V0.22H-0.26Z"
                    + Circle(-0.17, 0.24, 0.06)
                    + Circle(0.17, 0.24, 0.06)
                    + "M-0.2 0.12L0.18 -0.24L0.23 -0.19L-0.15 0.16Z"
                    + "M-0.04 0.14L0.04 -0.04L0.12 0.14Z"
                    + Circle(0.2, -0.22, 0.07)
            )
            .Add(
                "cannon",
                "M-0.28 0.02L0.2 -0.22L0.26 -0.1L-0.2 0.14Z"
                    + "M-0.2 0.14A0.12 0.12 0 1 1 0.04 0.14A0.12 0.12 0 1 1 -0.2 0.14Z"
            )
            .Add("checker", "M-0.28 -0.06A0.28 0.12 0 0 1 0.28 -0.06V0.1A0.28 0.12 0 0 1 -0.28 0.1Z")
            .Add(
                "winged-hat",
                "M-0.3 0.1A0.3 0.07 0 1 1 0.3 0.1A0.3 0.07 0 1 1 -0.3 0.1Z"
                    + "M-0.13 0.06Q-0.13 -0.1 0 -0.1Q0.13 -0.1 0.13 0.06Z"
                    + "M-0.14 -0.02L-0.38 -0.26L-0.32 -0.16L-0.42 -0.18L-0.32 -0.08L-0.4 -0.06L-0.15 0.03Z"
                    + "M0.15 0.03L0.4 -0.06L0.32 -0.08L0.42 -0.18L0.32 -0.16L0.38 -0.26L0.14 -0.02Z"
            )
            .Add("cross", Cross)
            .Add(
                "compass-cross",
                "M-0.04 -0.2H0.04V0.2H-0.04Z"
                    + "M-0.2 -0.04H0.2V0.04H-0.2Z"
                    + "M0 -0.32L0.1 -0.2H-0.1Z"
                    + "M0 0.32L-0.1 0.2H0.1Z"
                    + "M0.32 0L0.2 0.1V-0.1Z"
                    + "M-0.32 0L-0.2 -0.1V0.1Z"
            )
            .Add("saltire", Saltire)
            .Add("leaping-cross", Cross + KnightsLeap)
            .Add("star-cross", "M-0.04 -0.3H0.04V0.3H-0.04Z" + "M-0.3 -0.04H0.3V0.04H-0.3Z" + Saltire)
            .Add(
                "viking-helmet",
                "M-0.2 0.1Q-0.2 -0.2 0 -0.2Q0.2 -0.2 0.2 0.1Z"
                    + "M-0.24 0.1H0.24V0.18H-0.24Z"
                    + "M-0.18 -0.02Q-0.36 -0.08 -0.34 -0.3Q-0.28 -0.12 -0.14 -0.1Z"
                    + "M0.14 -0.1Q0.28 -0.12 0.34 -0.3Q0.36 -0.08 0.18 -0.02Z"
            )
            .Add(
                "grasshopper",
                "M-0.26 0A0.2 0.07 0 1 1 0.14 0A0.2 0.07 0 1 1 -0.26 0Z"
                    + Circle(0.2, -0.02, 0.06)
                    + "M-0.02 -0.02L-0.16 -0.22L-0.11 -0.24L0.03 -0.04Z"
                    + "M-0.16 -0.22L-0.11 -0.2L-0.25 0.21L-0.3 0.2Z"
                    + "M0.08 0.04L0.12 0.2H0.08L0.04 0.05Z"
                    + "M0.22 -0.07L0.28 -0.26L0.3 -0.25L0.25 -0.06Z"
            )
            .Add("eye", Eye)
            .Add(
                "cannon-eye",
                "M-0.2 0.06L0.24 -0.16L0.3 -0.04L-0.12 0.18Z"
                    + "M-0.12 0.18A0.11 0.11 0 1 1 0.1 0.18A0.11 0.11 0 1 1 -0.12 0.18Z"
            )
            .Add("chancellor-eye", KnightsLeap);

    /// <summary>
    /// SVG path data for each class's emblem (Proposed), drawn small beneath a piece's symbol, each unlike any
    /// piece's symbol (Stated), and each a thing of its own outline, so that it can be told even so small: a leader's
    /// a swallow-tailed flag on its staff; infantry's two swords crossed, unlike the Soldier's one upright; cavalry's
    /// a stirrup; a heavy piece's a weight
    /// with its handle; artillery's a bomb, its fuse lit. Each hole is drawn the other way round, so that it stays
    /// open.
    /// </summary>
    private static readonly ImmutableDictionary<string, string> ClassEmblems =
        ImmutableDictionary<string, string>.Empty
            .Add("leader", "M-0.24 -0.3H-0.17V0.3H-0.24Z" + "M-0.17 -0.3H0.3L0.18 -0.15L0.3 0H-0.17Z")
            .Add(
                "infantry",
                "M0.28 -0.28L0.26 -0.2L-0.18 0.24L-0.24 0.18L0.2 -0.26Z"
                    + "M-0.26 0.06L-0.22 0.02L-0.02 0.22L-0.06 0.26Z"
                    + Circle(-0.25, 0.25, 0.05)
                    + "M-0.28 -0.28L-0.2 -0.26L0.24 0.18L0.18 0.24L-0.26 -0.2Z"
                    + "M0.06 0.26L0.02 0.22L0.22 0.02L0.26 0.06Z"
                    + Circle(0.25, 0.25, 0.05)
            )
            .Add(
                "cavalry",
                "M-0.06 -0.3H0.06V-0.2H-0.06Z"
                    + "M-0.24 0.3V0Q-0.24 -0.22 0 -0.22Q0.24 -0.22 0.24 0V0.3Z"
                    + "M-0.14 0.2H0.14V0Q0.14 -0.12 0 -0.12Q-0.14 -0.12 -0.14 0Z"
            )
            .Add(
                "heavy",
                "M-0.22 -0.06H0.22L0.3 0.3H-0.3Z"
                    + "M-0.14 -0.06V-0.16Q-0.14 -0.3 0 -0.3Q0.14 -0.3 0.14 -0.16V-0.06Z"
                    + "M-0.07 -0.06H0.07V-0.16Q0.07 -0.23 0 -0.23Q-0.07 -0.23 -0.07 -0.16Z"
            )
            .Add(
                "artillery",
                Circle(-0.04, 0.06, 0.22) + "M0.1 -0.14L0.2 -0.26L0.24 -0.22L0.14 -0.1Z" + Circle(0.26, -0.28, 0.05)
            );

    /// <summary>
    /// The symbols drawn as chess's pieces, as its glyphs: King, Queen, Rook, Bishop, Knight, Pawn; and the pieces
    /// that are one of those with more to it (Stated: the Dragons, the Knight's kin), each with what it adds drawn
    /// round it (<see cref="Symbols"/>). The Amazon is a Queen that leaps too, the Chancellor a Rook (Proposed).
    /// </summary>
    private static readonly ImmutableDictionary<string, string> SymbolGlyphs =
        ImmutableDictionary<string, string>.Empty
            .Add("king", "♚")
            .Add("queen", "♛")
            .Add("rook", "♜")
            .Add("bishop", "♝")
            .Add("knight", "♞")
            .Add("pawn", "♟")
            .Add("dragon-king", "♚")
            .Add("dragon-bishop", "♝")
            .Add("dragon-horse", "♞")
            .Add("amazon", "♛")
            .Add("radiant-eye", "♛")
            .Add("leaping-eye", "♞")
            .Add("chancellor-eye", "♜")
            .Add("chancellor", "♜")
            .Add("manchu-chariot", "♜")
            .Add("janggi-chariot", "♜")
            .Add("knightrider", "♞")
            .Add("zebra", "♞")
            .Add("xiangqi-horse", "♞")
            .Add("shogi-knight", "♞");

    private static readonly ImmutableDictionary<string, string> ChaturajiSymbols =
        ImmutableDictionary<string, string>.Empty.Add("pawn", "\u265F");

    /// <summary>
    /// SVG path data for the kinds drawn as shapes, about a piece's centre, in board units, y down, to
    /// fill like a glyph, each part drawn the same way round so that overlaps stay filled: a crown on
    /// its band; an elephant, trunk down, on four legs; a horse's head; a sailing boat.
    /// </summary>
    private static readonly ImmutableDictionary<string, string> ChaturajiShapes =
        ImmutableDictionary<string, string>.Empty
            .Add("raja", Crown)
            .Add("elephant", Elephant)
            .Add("horse", HorseHead)
            .Add("boat", Boat);

    private static readonly ImmutableDictionary<string, string> ChessShapes =
        ImmutableDictionary<string, string>.Empty.Add("boat", Boat);

    private static readonly ImmutableDictionary<string, string> ChessNames =
        ImmutableDictionary<string, string>.Empty
            .Add("Raja", "King")
            .Add("Elephant", "Rook")
            .Add("Horse", "Knight");

    public static string GlyphOf([Required] PieceDto piece, PieceSet set) => GlyphOf(piece.Kind, piece.Name, set);

    public static string GlyphOf([Required] string kind, [Required] string name, PieceSet set) =>
        (set == PieceSet.Chess ? ChessSymbols : ChaturajiSymbols).TryGetValue(kind, out string? symbol)
            ? symbol + TextPresentation
            : name[..1];

    /// <summary>
    /// Whether the set chosen changes any of <paramref name="kinds"/>: the Raja, Elephant and Horse are drawn and
    /// named as chess pieces; every other kind, as a game with other pieces has (Grand Legions), stays as it is, so
    /// such a game offers no choice of set, and shows its pieces by its own names.
    /// </summary>
    public static bool HasChessForms([Required] IEnumerable<string> kinds) =>
        kinds.Any(kind => ChessSymbols.ContainsKey(kind) && ChaturajiShapes.ContainsKey(kind));

    /// <summary>How far below its piece's centre a marked piece's class and letters are, in board units.</summary>
    public const double LettersDrop = 0.24;

    /// <summary>How far right of its piece's centre a marked piece's letters are, beside its class emblem.</summary>
    public const double LettersShift = 0.09;

    /// <summary>How a symbol is placed about its piece's centre: a little shrunk, and raised, over its class.</summary>
    public const string EmblemPlacement = "translate(0 -0.07) scale(0.66)";

    /// <summary>How far above its piece's centre a symbol drawn as a glyph is written, in board units.</summary>
    public const double GlyphRise = 0.07;

    /// <summary>
    /// A marked piece's symbol as SVG path data: the whole of it, or what it adds round its glyph; null for one drawn
    /// as a glyph alone, or not known here.
    /// </summary>
    public static string? EmblemOf([Required] string emblem) => Symbols.GetValueOrDefault(emblem);

    /// <summary>
    /// A marked piece's symbol, as a chess glyph; null for one drawn as a shape alone, or not known here.
    /// </summary>
    public static string? EmblemGlyphOf([Required] string emblem) =>
        SymbolGlyphs.TryGetValue(emblem, out string? glyph) ? glyph + TextPresentation : null;

    /// <summary>
    /// The eye drawn over a symbol of the Witness's kin, as SVG path data about the piece's centre, unscaled: its
    /// almond and its pupil; null for any other symbol.
    /// </summary>
    public static (string Almond, string Pupil)? EyeBadgeOf([Required] string emblem) =>
        EyeBadged.Contains(emblem) ? (EyeBadge, EyeBadgePupil) : null;

    /// <summary>A class's emblem, as SVG path data; null for a class not known here.</summary>
    public static string? ClassEmblemOf([Required] string pieceClass) => ClassEmblems.GetValueOrDefault(pieceClass);

    /// <summary>
    /// How a class's emblem is placed, small, beneath its piece's symbol: in the middle, alone; at the left, where
    /// the piece's letters follow it.
    /// </summary>
    public static string ClassPlacementBeside([Required(AllowEmptyStrings = true)] string letters) =>
        $"translate({(letters.Length == 0 ? "0" : "-0.1")} {Number(LettersDrop)}) scale(0.28)";

    /// <summary>A circle, as SVG path data, drawn the same way round as every shape here.</summary>
    private static string Circle(double x, double y, double radius)
    {
        string left = Number(x - radius);
        string right = Number(x + radius);
        string across = $"{Number(radius)} {Number(radius)} 0 1 1";
        return $"M{left} {Number(y)}A{across} {right} {Number(y)}A{across} {left} {Number(y)}Z";
    }

    private static string Number(double value) =>
        Math.Round(value, 3).ToString(CultureInfo.InvariantCulture);

    /// <summary>The kind's shape, as SVG path data; null for a kind drawn as a glyph.</summary>
    public static string? ShapeOf([Required] string kind, PieceSet set) =>
        (set == PieceSet.Chess ? ChessShapes : ChaturajiShapes).GetValueOrDefault(kind);

    /// <summary>
    /// The text as the set names the pieces: "Black took Red's Rook (+4)." for the chess set, where the
    /// server wrote "Elephant"; unchanged for the chaturaji set.
    /// </summary>
    public static string Named([Required] string text, PieceSet set) =>
        set == PieceSet.Chess
            ? ChaturajiNames().Replace(text, match => ChessNames[match.Groups[1].Value] + match.Groups[2].Value)
            : text;

    [GeneratedRegex(@"\b(Raja|Elephant|Horse)(s?)\b", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex ChaturajiNames();
}
