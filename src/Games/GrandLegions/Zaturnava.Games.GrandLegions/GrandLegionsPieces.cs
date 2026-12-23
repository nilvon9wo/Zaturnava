using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.PieceClass;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.Tradition;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// The catalogue of pieces (docs/grand/pieces.md), each worth what the game's table of values says. Each moves as its
/// own game has it; what its area restrictions (palace, river) and powers (castling, the flying general...)
/// add is the ruleset's, still to come. Keys are kept apart from Chaturaji 2027's, whose Horse and Elephant
/// move otherwise.
/// </summary>
public static class GrandLegionsPieces
{
    private const string Palace = "Only its 3 × 3 palace";
    private const string BlockedAhead = "Blocked straight ahead";
    private const string OneColour = "One colour of square";
    private const string NeverBack = "Never back";

    public static readonly PieceKindId DragonKing = new("dragon-king");
    public static readonly PieceKindId FairyGeneral = new("fairy-general");
    public static readonly PieceKindId WesternKing = new("western-king");
    public static readonly PieceKindId XiangqiGeneral = new("xiangqi-general");
    public static readonly PieceKindId JanggiGeneral = new("janggi-general");
    public static readonly PieceKindId GoldGeneral = new("gold-general");
    public static readonly PieceKindId SilverGeneral = new("silver-general");

    public static readonly PieceKindId ShogiPawn = new("shogi-pawn");
    public static readonly PieceKindId WesternPawn = new("western-pawn");
    public static readonly PieceKindId JanggiGuard = new("janggi-guard");
    public static readonly PieceKindId Noble = new("noble");
    public static readonly PieceKindId JanggiSoldier = new("janggi-soldier");
    public static readonly PieceKindId Minister = new("minister");
    public static readonly PieceKindId Courtier = new("courtier");
    public static readonly PieceKindId MakrukPawn = new("makruk-pawn");
    public static readonly PieceKindId XiangqiSoldier = new("xiangqi-soldier");
    public static readonly PieceKindId XiangqiAdvisor = new("xiangqi-advisor");

    public static readonly PieceKindId Amazon = new("amazon");
    public static readonly PieceKindId Queen = new("queen");
    public static readonly PieceKindId Chancellor = new("chancellor");
    public static readonly PieceKindId DragonBishop = new("dragon-bishop");
    public static readonly PieceKindId DragonHorse = new("dragon-horse");
    public static readonly PieceKindId Lance = new("lance");
    public static readonly PieceKindId Rook = new("rook");
    public static readonly PieceKindId Bishop = new("bishop");

    public static readonly PieceKindId Knightrider = new("knightrider");
    public static readonly PieceKindId Zebra = new("zebra");
    public static readonly PieceKindId Knight = new("knight");
    public static readonly PieceKindId ShogiKnight = new("shogi-knight");
    public static readonly PieceKindId Camel = new("camel");
    public static readonly PieceKindId Horse = new("xiangqi-horse");
    public static readonly PieceKindId JanggiElephant = new("janggi-elephant");
    public static readonly PieceKindId Giraffe = new("giraffe");
    public static readonly PieceKindId Alfil = new("alfil");
    public static readonly PieceKindId Threeleaper = new("threeleaper");
    public static readonly PieceKindId XiangqiElephant = new("xiangqi-elephant");
    public static readonly PieceKindId WarEngine = new("war-engine");

    public static readonly PieceKindId XiangqiCannon = new("xiangqi-cannon");
    public static readonly PieceKindId JanggiCannon = new("janggi-cannon");
    public static readonly PieceKindId Grasshopper = new("grasshopper");

    public static readonly PieceKindId CheckersKing = new("checkers-king");
    public static readonly PieceKindId Man = new("man");
    public static readonly PieceKindId TaflKing = new("tafl-king");
    public static readonly PieceKindId Swede = new("swede");

    public static readonly PieceKindId BerolinaPawn = new("berolina-pawn");
    public static readonly PieceKindId ManchuChariot = new("manchu-chariot");
    public static readonly PieceKindId Courier = new("courier");
    public static readonly PieceKindId Evangelist = new("evangelist");
    public static readonly PieceKindId Missionary = new("missionary");
    public static readonly PieceKindId Abbot = new("abbot");
    public static readonly PieceKindId Apostle = new("apostle");
    public static readonly PieceKindId Prophet = new("prophet");
    public static readonly PieceKindId ShogiRook = new("shogi-rook");
    public static readonly PieceKindId ShogiBishop = new("shogi-bishop");
    public static readonly PieceKindId ShogiKing = new("shogi-king");
    public static readonly PieceKindId JanggiChariot = new("janggi-chariot");
    public static readonly PieceKindId Witness = new("witness");
    public static readonly PieceKindId DraughtsMan = new("draughts-man");
    public static readonly PieceKindId DraughtsKing = new("draughts-king");
    public static readonly PieceKindId TurkishMan = new("turkish-man");
    public static readonly PieceKindId TurkishKing = new("turkish-king");

    /// <summary>The edition of the catalogue the Checkers and Tafl pieces came with (2026-11-13).</summary>
    private const int CheckersAndTafl = 1;

    /// <summary>
    /// The edition of the catalogue the Berolina Pawn, the Manchu Chariot and the Courier came with (2026-11-13),
    /// after the even spread of quick armies' budgets (<see cref="QuickArmy.EvenSpreadEdition"/>).
    /// </summary>
    public const int BerolinaManchuAndCourier = 4;

    /// <summary>
    /// The edition from which the pieces that may take several pieces in one move are priced for it (2026-11-13;
    /// pieces.md, What taking several is worth): the Tafl King and the Swede, by custody, before it 71 and 11; the
    /// Checkers King and the Man, by a chain of jumps, before it 64 and 54.
    /// </summary>
    public const int MultipleCapturesRepriced = 5;

    /// <summary>
    /// The edition from which the Guard (Janggi) is priced as the Minister is, 6, its palace lines worth nothing more
    /// than freedom to leave the palace (Proposed 2026-11-13: of 80 games between Sage bots, on the medium board with
    /// palaces at the edge, armies with Guards against armies with Ministers, the Guards won 39, the Ministers 41;
    /// pieces.md, The Guard's palace lines); before it, 7.
    /// </summary>
    public const int GuardRepriced = 7;

    /// <summary>The edition of the catalogue the Evangelist came with (2026-11-19).</summary>
    public const int EvangelistAdded = 11;

    /// <summary>The edition the Evangelist became Othello's alone, no Fairy piece (2026-12-11).</summary>
    public const int EvangelistOthellos = 18;

    /// <summary>
    /// The edition the pieces of chess variants became Fairy pieces, as the Chancellor, of Capablanca chess, is: the
    /// Berolina Pawn, of Berolina chess, and the Courier, of Courier chess, Western pieces before it; the Manchu
    /// Chariot, of Manchu chess, a Xiangqi piece before it (the user, 2026-12-12, report fe5753b8: "The only infantry a
    /// western purist should have is the Pawn (Western)"; purists "should only have pieces from the EXACT game which
    /// inspire them").
    /// </summary>
    public const int VariantsFairy = 19;

    /// <summary>
    /// The edition of the catalogue the Evangelist's kin came with, converting leaders that move otherwise: the
    /// Missionary, the Abbot, the Apostle and the Prophet (the user, 2026-12-17: "variations on the Evangelist ...
    /// Everything the same as Evangelist except movement", for Desdemona's mobility).
    /// </summary>
    public const int ConvertersAdded = 24;

    /// <summary>
    /// The edition the Man became infantry, as its move is a Pawn's, artillery before it, as its capture hops a
    /// piece (the user, 2026-12-18: "Maybe they should be infantry, as per their normal movement instead of
    /// cavalry/artillary as per their abnormal capture movement ... Let's make it infantry"): so it moves on the
    /// infantry's die, stands with the infantry, and may promote at the far edge into a piece taken, as all infantry
    /// may.
    /// </summary>
    public const int ManInfantry = 26;

    /// <summary>
    /// The edition the Tafl and Checkers pieces were repriced by what they earned (the user, 2026-12-18: "prioritizing
    /// checking the values for both the Tafl and checker pieces"; pieces.md, The Tafl and Checkers prices): in 200
    /// mixed medium games, a Swede took what a Noble or a Zebra takes, an eighth of a Rook's; the Tafl King about what
    /// the Western King takes, and was lost more often; the Checkers King less than a Silver General; the Man what a
    /// Makruk Pawn takes. Before it: the Swede 14, the Tafl King 74, the Checkers King 67, the Man 4 before its
    /// premium.
    /// </summary>
    public const int TaflAndCheckersRepriced = 26;

    /// <summary>
    /// The edition Shogi gained a King, a Rook and a Bishop of its own, mercenaries as all its pieces are, the Western
    /// King, Rook and Bishop no longer counted as Shogi's (the user, 2026-12-19, report 2e56492e: "If shogi should
    /// have a rook-like piece and a bishop-like piece, we need to create additional pieces for this because all shogi
    /// pieces should be mercenaries but the ones we have should not be mercenaries"; of its King: "If we need to be
    /// able to deal the piece, then it needs its own since it needs to start as a mercenary and be valued
    /// accordingly").
    /// </summary>
    public const int ShogiSliders = 28;

    /// <summary>
    /// The edition the Shogi Rook and Bishop promote in an enemy kingdom, as the Makruk Pawn does, not in the far three
    /// rows, and a piece that has stood where it may promote by its own promotion keeps it wherever it goes, from the
    /// move that took it there or away on (the user, 2026-12-19, open question Q1: "(b) an enemy kingdom, as the Makruk
    /// Pawn"; a move leaving the zone "(b) as Shogi"; Q2, a promotion never lost: "I'm okay with that, as long as we
    /// are consistent").
    /// </summary>
    public const int ShogiZones = 29;

    /// <summary>
    /// The edition Janggi gained its Chariot, the Rook no longer counted as Janggi's, and the Chariot and the Janggi
    /// Cannon follow a palace's lines (the user, 2026-12-20, open question Q3: "The Janggi Chariot needs its own
    /// piece... Please add the piece"; "We should have Janggi variants who can correctly follow the lines -- regardless
    /// of where the throne is in the palace"): a slide along one line, either way, on past the throne only onto a line
    /// that runs straight on; two cells side by side on a line pass only if both are empty; the Cannon hops along the
    /// same lines, over exactly one piece, never a Cannon, as on its files.
    /// </summary>
    public const int JanggiChariots = 30;

    /// <summary>
    /// The edition from which the Janggi Cannon's hops along a palace's lines (<see cref="JanggiChariots"/>) are
    /// priced, as the Chariot's slides along them were when it came, at 1: 9, 8 before it, the Grasshopper's price,
    /// though it does more (the user, 2026-12-20: "we added capability to the Cannon (J) -- specifically moving on the
    /// diagonals -- but we didn't adjust its price which is still equal to grasshopper").
    /// </summary>
    public const int PalaceLinesPriced = QuickArmy.StrongCannonEdition;

    /// <summary>
    /// The edition the Witness came with: an Othello-inspired infantry piece, stepping as the King does, never taking,
    /// converting one enemy piece held between it and another of its player's in each direction (the user's issue
    /// #740, 2026-12-22: "some weak 'Othello' pieces, only able to convert one piece at a time").
    /// </summary>
    public const int WitnessAdded = 34;

    /// <summary>
    /// The edition the Checkers pieces gained their new moves (the user's issue #742, 2026-12-22, "Improve Checker
    /// Piece Mobility"): the Man jumps backward as well as forward, still stepping only forward; the King flies, as an
    /// International Draughts king does, sliding any distance diagonally, and jumping a piece however far along its
    /// line, landing on any empty cell beyond it.
    /// </summary>
    public const int CheckersRevised = 35;

    /// <summary>
    /// The edition the Checkers pieces were kept beside their stronger kin, not replaced by them (the user, 2026-12-23:
    /// "rather than complete replacing the old checker pieces with more power pieces (as you just did), we actually
    /// want to suppliment them, so we have two infantry ... and two leaders"): the Man and the Checkers King move again
    /// as before <see cref="CheckersRevised"/>, at their prices then, the Man cheap; the Draughts Man, core, jumps
    /// backward as well, and the Draughts King, strong, flies, as International Draughts has them, and as the Man and
    /// the Checkers King did from <see cref="CheckersRevised"/>. Either Man promotes into either King.
    /// </summary>
    public const int DraughtsAdded = 39;

    /// <summary>
    /// The edition Turkish draughts' man and king joined the Checkers pieces (the user, 2026-12-23: "Should we allow
    /// the checker player to also have checkers from Turkish checkers which I understand move orthogonally?"; "Please
    /// do"): moving orthogonally, they reach both colours, as no other Checkers piece does. Every Man promotes into
    /// every King.
    /// </summary>
    public const int TurkishAdded = 40;

    /// <summary>
    /// What each piece is worth, its price and what taking it scores, as the game's table of values has it
    /// (<c>Values/grand-legions.json</c>), which can be changed apart from the code.
    /// </summary>
    private static readonly ImmutableDictionary<PieceKindId, int> Values =
        PieceValues.Of(typeof(GrandLegionsPieces).Assembly, QuickGame.GameId);

    private static readonly MovementRule KnightLeap = MovementRule.Leap(DirectionSets.Knight, 1);
    private static readonly MovementRule OrthogonalStep = MovementRule.Step(DirectionSets.Orthogonal);
    private static readonly MovementRule DiagonalStep = MovementRule.Step(DirectionSets.Diagonal);
    private static readonly MovementRule ForwardStep = MovementRule.Step(DirectionSets.Forward);
    private static readonly MovementRule OrthogonalSlide = MovementRule.Slide(DirectionSets.Orthogonal);
    private static readonly MovementRule DiagonalSlide = MovementRule.Slide(DirectionSets.Diagonal);

    public static readonly ImmutableList<GrandPiece> Catalogue =
    [
        // Leaders
        Piece(DragonKing, "Dragon King (Shogi)", Leader, Shogi, OrthogonalSlide, DiagonalStep),
        Piece(FairyGeneral, "Fairy General", Leader, Fairy, Step(DirectionSets.Any), KnightLeap),
        // The pieces other games play too, under their own names (Proposed, 2026-11-20, as moving alike; the user's
        // word: such pieces, left out as redundant, count as those games' own): Makruk's Khun the Western King;
        // Makruk's Met the Courtier; Makruk's Ma the Knight; Makruk's Ruea and Xiangqi's Chariot the Rook, and
        // Janggi's till JanggiChariots, its own since, as it slides along palace lines too; Janggi's Horse Xiangqi's.
        // Shogi's King, Rook and Bishop were the Western King, Rook and Bishop till ShogiSliders, and are its own
        // since, as its pieces are mercenaries.
        Piece(WesternKing, "King (Western)", Leader, Western, Step(DirectionSets.Any))
            .Also(Makruk)
            .AlsoBefore(ShogiSliders, Shogi),
        Piece(XiangqiGeneral, "General (Xiangqi)", Leader, Xiangqi, OrthogonalStep)
            .Restricted(Confined(5)),
        Piece(JanggiGeneral, "General (Janggi)", Leader, Janggi, OrthogonalStep)
            .Restricted(Confined(5)),
        Piece(GoldGeneral, "Gold General (Shogi)", Leader, Shogi, OrthogonalStep, Step(DirectionSets.ForwardDiagonals)),
        Piece(SilverGeneral, "Silver General (Shogi)", Leader, Shogi, DiagonalStep, ForwardStep)
            .Promoting(GoldGeneral),
        Piece(TaflKing, "King (Tafl)", Leader, Tafl, OrthogonalSlide.MoveOnly())
            .Since(CheckersAndTafl)
            .ValuedBefore(MultipleCapturesRepriced, 71)
            .ValuedBefore(TaflAndCheckersRepriced, 74),
        // It flew from CheckersRevised till DraughtsAdded, as the Draughts King does since.
        Piece(
                CheckersKing,
                "King (Checkers)",
                Leader,
                Checkers,
                DiagonalStep.MoveOnly(),
                MovementRule.Jump(DirectionSets.Diagonal)
            )
            .MovedBefore(CheckersRevised, DiagonalStep.MoveOnly(), MovementRule.Jump(DirectionSets.Diagonal))
            .MovedBefore(DraughtsAdded, DiagonalSlide.MoveOnly(), MovementRule.FlyingJump(DirectionSets.Diagonal))
            .Restricted(ColourBound(OneColour))
            .Since(CheckersAndTafl)
            .ValuedBefore(MultipleCapturesRepriced, 64)
            .ValuedBefore(TaflAndCheckersRepriced, 67)
            .ValuedBefore(CheckersRevised, 63)
            .ValuedBefore(DraughtsAdded, 72),
        // Steps as the Western King does, but never takes: after it moves, it converts the enemy lines it brackets
        // against another of its player's pieces, as in Othello (Stated, 2026-11-19, the designer's sheet). Othello's
        // alone, not a Fairy piece, since 18 (the user, 2026-12-11: "it's quite different from 'traditional' fairy
        // pieces and is inspired by Othello, not other Fairy Chess games"; Oberon's leader is the Fairy General).
        Piece(Evangelist, "Evangelist", Leader, Othello, Step(DirectionSets.Any).MoveOnly())
            .Since(EvangelistAdded)
            .AlsoBefore(EvangelistOthellos, Fairy),
        // The Evangelist's kin: each converts as it does, never takes, and leads; only its move differs (the user,
        // 2026-12-17): the Missionary slides as the Rook does, the Abbot as the Bishop does, the Apostle steps as the
        // King does or leaps as the Knight does, the Prophet slides as the Queen does.
        Piece(Missionary, "Missionary", Leader, Othello, OrthogonalSlide.MoveOnly())
            .Since(ConvertersAdded),
        Piece(Abbot, "Abbot", Leader, Othello, DiagonalSlide.MoveOnly())
            .Restricted(ColourBound(OneColour))
            .Since(ConvertersAdded),
        Piece(Apostle, "Apostle", Leader, Othello, Step(DirectionSets.Any).MoveOnly(), KnightLeap.MoveOnly())
            .Since(ConvertersAdded),
        Piece(Prophet, "Prophet", Leader, Othello, MovementRule.Slide(DirectionSets.Any).MoveOnly())
            .Since(ConvertersAdded),

        // Infantry
        // Unlike the Western Pawn, it takes the piece directly ahead, as it moves (Stated, 2026-11-12): nothing ahead
        // blocks it but its own side's pieces.
        Piece(ShogiPawn, "Pawn (Shogi)", Infantry, Shogi, ForwardStep)
            .Promoting(GoldGeneral),
        Piece(WesternPawn, "Pawn (Western)", Infantry, Western, PawnMovement())
            .Restricted(Moves(BlockedAhead, 2))
            .Promoting(Queen, Rook, Bishop, Knight),
        Piece(JanggiGuard, "Guard (Janggi)", Infantry, Janggi, OrthogonalStep)
            .Restricted(Confined(5))
            .ValuedBefore(GuardRepriced, 7),
        Piece(Noble, "Noble (Makruk)", Infantry, Makruk, DiagonalStep, ForwardStep),
        Piece(JanggiSoldier, "Soldier (Janggi)", Infantry, Janggi, ForwardStep, Sideways())
            .Restricted(
                Moves(NeverBack, 2),
                // lifted, it steps diagonally forward anywhere: two cells' reach more, and a point, as every lift
                // (2026-11-26)
                Area("Diagonally only along palace lines", 3)
            ),
        Piece(Minister, "Minister", Infantry, Fairy, OrthogonalStep),
        Piece(Courtier, "Courtier", Infantry, Fairy, DiagonalStep)
            .Restricted(ColourBound(OneColour))
            .Also(Makruk),
        Piece(MakrukPawn, "Pawn (Makruk)", Infantry, Makruk, PawnMovement())
            .Restricted(Moves(BlockedAhead, 2))
            .Promoting(Courtier),
        Piece(XiangqiSoldier, "Soldier (Xiangqi)", Infantry, Xiangqi, ForwardStep, Sideways())
            .Restricted(
                Moves(NeverBack, 2),
                Area(Terrain.River, "Sideways only once across a river", 3)
            ),
        Piece(XiangqiAdvisor, "Advisor (Xiangqi)", Infantry, Xiangqi, DiagonalStep)
            .Restricted(Confined(5)),
        // As in Berolina chess, the Western Pawn turned about: it moves diagonally forward and takes straight ahead,
        // and promotes as the Western Pawn does; without its double first step or en passant (Proposed).
        Piece(
                BerolinaPawn,
                "Pawn (Berolina)",
                Infantry,
                Fairy,
                Step(DirectionSets.ForwardDiagonals).MoveOnly(),
                ForwardStep.CaptureOnly()
            )
            .Restricted(Moves("Blocked diagonally ahead", 2))
            .Promoting(Queen, Rook, Bishop, Knight)
            .PromotingOnLastRow()
            .Since(BerolinaManchuAndCourier)
            .FairySince(VariantsFairy, Western),
        // Moves exactly as the King does, without a leader's standing (Stated, 2026-11-13).
        Piece(Courier, "Courier", Infantry, Fairy, Step(DirectionSets.Any))
            .Since(BerolinaManchuAndCourier)
            .FairySince(VariantsFairy, Western),

        // Heavy / Slider
        Piece(Lance, "Lance (Shogi)", Heavy, Shogi, MovementRule.Slide(DirectionSets.Forward))
            .Restricted(Moves("Blocked by pieces in its path", 2))
            .Promoting(GoldGeneral),
        Piece(Amazon, "Amazon", Heavy, Fairy, MovementRule.Slide(DirectionSets.Any), KnightLeap),
        Piece(Queen, "Queen (Western)", Heavy, Western, MovementRule.Slide(DirectionSets.Any)),
        Piece(Chancellor, "Chancellor", Heavy, Fairy, OrthogonalSlide, KnightLeap),
        Piece(DragonBishop, "Dragon Bishop", Heavy, Fairy, DiagonalSlide, KnightLeap),
        Piece(DragonHorse, "Dragon Horse (Shogi)", Heavy, Shogi, DiagonalSlide, OrthogonalStep),
        // Shogi's own Rook and Bishop since ShogiSliders, mercenaries as all its pieces are; these Shogi's too before
        Piece(Rook, "Rook (Western)", Heavy, Western, OrthogonalSlide)
            .Also(Makruk, Xiangqi)
            .AlsoBefore(ShogiSliders, Shogi)
            .AlsoBefore(JanggiChariots, Janggi),
        Piece(Bishop, "Bishop (Western)", Heavy, Western, DiagonalSlide)
            .Restricted(ColourBound(OneColour))
            .AlsoBefore(ShogiSliders, Shogi),
        Piece(Swede, "Swede", Heavy, Tafl, OrthogonalSlide.MoveOnly())
            .Since(CheckersAndTafl)
            .ValuedBefore(MultipleCapturesRepriced, 11)
            .ValuedBefore(TaflAndCheckersRepriced, 14),

        // Cavalry / Leaper
        Piece(Knightrider, "Knightrider", Cavalry, Fairy, MovementRule.Slide(DirectionSets.Knight))
            .Restricted(Moves("Each landing short of the last must be empty", 3)),
        Piece(Zebra, "Zebra", Cavalry, Fairy, Leaper(3, 2)),
        Piece(Knight, "Knight (Western)", Cavalry, Western, KnightLeap)
            .Also(Makruk),
        // Shogi's Keima, which the catalogue had lacked (the user's word, 2026-11-20: add it): only the Knight's two
        // leaps furthest forward, promoting as Shogi's pieces do, into the Gold General, a leader.
        Piece(ShogiKnight, "Knight (Shogi)", Cavalry, Shogi, MovementRule.Leap(DirectionSets.ForwardKnight, 1))
            .Promoting(GoldGeneral),
        Piece(Camel, "Camel", Cavalry, Fairy, Leaper(3, 1))
            .Restricted(ColourBound(OneColour)),
        Piece(Horse, "Horse (Xiangqi)", Cavalry, Xiangqi, KnightLeap.Lame())
            .Restricted(Moves("The first square of its leg must be empty", 2))
            .Also(Janggi),
        Piece(JanggiElephant, "Elephant (Janggi)", Cavalry, Janggi, Leaper(3, 2).Lame())
            .Restricted(Moves("Each cell on the way must be empty", 2)),
        Piece(Giraffe, "Giraffe", Cavalry, Fairy, Leaper(4, 1)),
        Piece(Alfil, "Elephant (Alfil)", Cavalry, Fairy, Leaper(2, 2))
            .Restricted(ColourBound("One cell in eight")),
        Piece(Threeleaper, "Threeleaper", Cavalry, Fairy, Leaper(3, 0))
            .Restricted(Bound("One cell in nine")),
        Piece(XiangqiElephant, "Elephant (Xiangqi)", Cavalry, Xiangqi, Leaper(2, 2).Lame())
            .Restricted(
                Moves("The square between must be empty", 2),
                Area(Terrain.River, "May not cross a river, nor stand in one", 3),
                ColourBound("One cell in eight")
            ),
        Piece(WarEngine, "War Engine", Cavalry, Fairy, Leaper(2, 0))
            .Restricted(ColourBound("One cell in four")),

        // Specialty / Artillery
        Piece(
            XiangqiCannon,
            "Cannon (Xiangqi)",
            Artillery,
            Xiangqi,
            OrthogonalSlide.MoveOnly(),
            MovementRule.Hop(DirectionSets.Orthogonal, int.MaxValue).CaptureOnly()
        ),
        Piece(
                JanggiCannon,
                "Cannon (Janggi)",
                Artillery,
                Janggi,
                MovementRule.Hop(DirectionSets.Orthogonal, int.MaxValue).Shunning([XiangqiCannon, JanggiCannon])
            )
            .Restricted(Moves("Must hop exactly one piece, and never a Cannon", 3))
            // its palace lines (JanggiChariots) priced from PalaceLinesPriced, as the Chariot's are: 1
            .ValuedBefore(PalaceLinesPriced, 8),
        Piece(Grasshopper, "Grasshopper", Artillery, Fairy, MovementRule.Hop(DirectionSets.Any, 1))
            // lifted, it steps as the King too: eight cells' reach more, and a point, as every lift (2026-11-26)
            .Restricted(Moves("Must hop, landing just beyond", 9)),
        // Infantry since ManInfantry, artillery before; kept in its place among the artillery, so that the catalogue's
        // order, and so the armies dealt before, stay as they were. It jumped backward too from CheckersRevised till
        // DraughtsAdded, as the Draughts Man does since.
        Piece(
                Man,
                // the Man till DraughtsAdded, then told from the Man (Draughts) by its game (the user, 2026-12-23:
                // "Use "Man (Checkers)" and "Man (Draughts)""); its key stays, so that games kept still read
                "Man (Checkers)",
                Infantry,
                Checkers,
                Step(DirectionSets.ForwardDiagonals).MoveOnly(),
                MovementRule.Jump(DirectionSets.ForwardDiagonals)
            )
            .MovedBefore(
                CheckersRevised,
                Step(DirectionSets.ForwardDiagonals).MoveOnly(),
                MovementRule.Jump(DirectionSets.ForwardDiagonals)
            )
            .MovedBefore(
                DraughtsAdded,
                Step(DirectionSets.ForwardDiagonals).MoveOnly(),
                MovementRule.Jump(DirectionSets.Diagonal)
            )
            .Restricted(ColourBound(OneColour))
            .Promoting(CheckersKing, DraughtsKing)
            .Since(CheckersAndTafl)
            .ValuedBefore(MultipleCapturesRepriced, 54)
            .ValuedBefore(TaflAndCheckersRepriced, 4)
            .ValuedBefore(CheckersRevised, 3)
            .ValuedBefore(DraughtsAdded, 4)
            .ClassedBefore(ManInfantry, Artillery),
        // Manchu chess's Chariot (its Banner): the Chariot's slide, a Knight's leap (unblocked, Proposed, as the
        // designer's sheet has it), and the Cannon's capture, hopping one piece. A heavy piece, as the Chariot it
        // grows from is, not artillery (the designer, 2026-11-27); listed here, last, as it came into the catalogue.
        Piece(
                ManchuChariot,
                "Manchu Chariot",
                Heavy,
                Fairy,
                OrthogonalSlide,
                KnightLeap,
                MovementRule.Hop(DirectionSets.Orthogonal, int.MaxValue).CaptureOnly()
            )
            .Since(BerolinaManchuAndCourier)
            .FairySince(VariantsFairy, Xiangqi),
        // Shogi's Hisha and Kaku (ShogiSliders): moving as the Rook and the Bishop do, but Shogi's, so mercenaries;
        // promoting as in Shogi, the Rook into the Dragon King, the Bishop into the Dragon Horse. Listed last, as they
        // came into the catalogue, so that the armies dealt before stay as they were.
        Piece(ShogiRook, "Rook (Shogi)", Heavy, Shogi, OrthogonalSlide)
            .Promoting(DragonKing)
            .Since(ShogiSliders),
        Piece(ShogiBishop, "Bishop (Shogi)", Heavy, Shogi, DiagonalSlide)
            .Restricted(ColourBound(OneColour))
            .Promoting(DragonHorse)
            .Since(ShogiSliders),
        // Shogi's Osho, stepping as the Western King does, but Shogi's, so a mercenary (ShogiSliders).
        Piece(ShogiKing, "King (Shogi)", Leader, Shogi, Step(DirectionSets.Any))
            .Since(ShogiSliders),
        // Janggi's Cha (JanggiChariots): the Rook's slide, and along a palace's lines too (GrandLegionsRules, its
        // PalaceSliders). Listed last, as it came into the catalogue, so that the armies dealt before stay as they
        // were.
        Piece(JanggiChariot, "Chariot (Janggi)", Heavy, Janggi, OrthogonalSlide)
            .Since(JanggiChariots),
        // The Witness (WitnessAdded): the King's step, never taking; converting as the Evangelist does, but one piece
        // in each direction, never a line (GrandLegionsRules, its ConverterReaches). Listed last, as it came into the
        // catalogue, so that the armies dealt before stay as they were.
        Piece(Witness, "Witness", Infantry, Othello, Step(DirectionSets.Any).MoveOnly())
            .Since(WitnessAdded),
        // International Draughts' man and king (DraughtsAdded): the Man's step, jumping backward as well as forward;
        // the King sliding any distance diagonally, and jumping a piece however far along its line, landing on any
        // empty cell beyond it. Listed last, as they came into the catalogue, so that the armies dealt before stay as
        // they were.
        Piece(
                DraughtsMan,
                "Man (Draughts)",
                Infantry,
                Checkers,
                Step(DirectionSets.ForwardDiagonals).MoveOnly(),
                MovementRule.Jump(DirectionSets.Diagonal)
            )
            .Restricted(ColourBound(OneColour))
            .Promoting(CheckersKing, DraughtsKing)
            .Since(DraughtsAdded),
        Piece(
                DraughtsKing,
                "King (Draughts)",
                Leader,
                Checkers,
                DiagonalSlide.MoveOnly(),
                MovementRule.FlyingJump(DirectionSets.Diagonal)
            )
            .Restricted(ColourBound(OneColour))
            .Since(DraughtsAdded),
        // Turkish draughts' man and king (TurkishAdded): the man stepping and jumping straight forward or sideways,
        // never back; the king sliding any distance orthogonally, and jumping a piece however far along its line,
        // landing on any empty cell beyond it. Moving orthogonally, both reach either colour. The Turkish Man promotes
        // into the Turkish King alone, and the diagonal Men never into it (the user, 2026-12-23: "somehow the Turkish
        // variants seem too different... like going from janitor to CEO"). Listed last, as they came into the
        // catalogue, so that the armies dealt before stay as they were.
        Piece(
                TurkishMan,
                "Man (Turkish)",
                Infantry,
                Checkers,
                Step(DirectionSets.ForwardAndSideways).MoveOnly(),
                MovementRule.Jump(DirectionSets.ForwardAndSideways)
            )
            .Promoting(TurkishKing)
            .Since(TurkishAdded),
        Piece(
                TurkishKing,
                "King (Turkish)",
                Leader,
                Checkers,
                OrthogonalSlide.MoveOnly(),
                MovementRule.FlyingJump(DirectionSets.Orthogonal)
            )
            .Since(TurkishAdded),
    ];

    /// <summary>Every piece of the catalogue, by its key.</summary>
    public static readonly ImmutableDictionary<PieceKindId, GrandPiece> ById =
        Catalogue.ToImmutableDictionary(piece => piece.Id);

    /// <summary>How every piece of the catalogue moves, by its key, for a <c>MoveGenerator</c>.</summary>
    public static readonly ImmutableDictionary<PieceKindId, PieceKind> Kinds =
        Catalogue.ToImmutableDictionary(piece => piece.Id, piece => piece.Kind);

    /// <summary>
    /// The symbol each piece is drawn with, so that it is known at a glance (Stated: the chess symbols for the pieces
    /// named as chess's, the Kings of Checkers and Tafl too, told apart by their abbreviations; the elephant for the
    /// elephants; pieces alike drawn alike, the Pawns sharing one and the
    /// Generals the star, their abbreviations telling them apart; a Dragon as its piece between dragon's wings; the
    /// Knight's kin as the Knight, marked). The Amazon and Chancellor as the Queen and Rook with a Knight's leap, and
    /// the other pieces' symbols, are Proposed.
    /// </summary>
    public static readonly ImmutableDictionary<PieceKindId, string> Symbols =
        ImmutableDictionary<PieceKindId, string>.Empty
            .Add(DragonKing, "dragon-king")
            .Add(FairyGeneral, "star")
            .Add(WesternKing, "king")
            .Add(XiangqiGeneral, "star")
            .Add(JanggiGeneral, "star")
            .Add(GoldGeneral, "star")
            .Add(SilverGeneral, "star")
            .Add(ShogiPawn, "pawn")
            .Add(WesternPawn, "pawn")
            .Add(JanggiGuard, "shield")
            .Add(Noble, "tiara")
            .Add(JanggiSoldier, "sword")
            .Add(Minister, "scroll")
            .Add(Courtier, "plumed-cap")
            .Add(MakrukPawn, "pawn")
            .Add(XiangqiSoldier, "sword")
            .Add(XiangqiAdvisor, "fan")
            .Add(Amazon, "amazon")
            .Add(Queen, "queen")
            .Add(Chancellor, "chancellor")
            .Add(DragonBishop, "dragon-bishop")
            .Add(DragonHorse, "dragon-horse")
            .Add(Lance, "lance")
            .Add(Rook, "rook")
            .Add(Bishop, "bishop")
            .Add(Knightrider, "knightrider")
            .Add(Zebra, "zebra")
            .Add(Knight, "knight")
            .Add(ShogiKnight, "shogi-knight")
            .Add(Camel, "camel")
            .Add(Horse, "xiangqi-horse")
            .Add(JanggiElephant, "elephant")
            .Add(Giraffe, "giraffe")
            .Add(Alfil, "elephant")
            .Add(Threeleaper, "dots")
            .Add(XiangqiElephant, "elephant")
            .Add(WarEngine, "catapult")
            .Add(XiangqiCannon, "cannon")
            .Add(JanggiCannon, "cannon")
            .Add(Grasshopper, "grasshopper")
            .Add(CheckersKing, "king")
            .Add(Man, "checker")
            .Add(TaflKing, "king")
            .Add(Swede, "viking-helmet")
            .Add(BerolinaPawn, "pawn")
            .Add(ManchuChariot, "manchu-chariot")
            .Add(Courier, "winged-hat")
            .Add(Evangelist, "cross")
            .Add(Missionary, "compass-cross")
            .Add(Abbot, "saltire")
            .Add(Apostle, "leaping-cross")
            .Add(Prophet, "star-cross")
            .Add(ShogiRook, "rook")
            .Add(ShogiBishop, "bishop")
            .Add(ShogiKing, "king")
            .Add(JanggiChariot, "janggi-chariot")
            .Add(Witness, "eye")
            .Add(DraughtsMan, "checker")
            .Add(DraughtsKing, "king")
            .Add(TurkishMan, "checker")
            .Add(TurkishKing, "king");

    /// <summary>
    /// The abbreviation every piece bears beneath its symbol, beside its class's emblem, each its own (Stated: an
    /// abbreviation on every piece; the Pawns' "Sh", "W" and "M" and the Soldiers' "SJ" and "SX"). The rest are
    /// Proposed: a name's first letter, or its first two, or the first of each word; with the game's after it where
    /// two pieces share a name ("GX" and "GJ", the Generals).
    /// </summary>
    public static readonly ImmutableDictionary<PieceKindId, string> Letters =
        ImmutableDictionary<PieceKindId, string>.Empty
            .Add(DragonKing, "DK")
            .Add(FairyGeneral, "FG")
            .Add(WesternKing, "K")
            .Add(XiangqiGeneral, "GX")
            .Add(JanggiGeneral, "GJ")
            .Add(GoldGeneral, "Go")
            .Add(SilverGeneral, "Si")
            .Add(ShogiPawn, "Sh")
            .Add(WesternPawn, "W")
            .Add(JanggiGuard, "Gu")
            .Add(Noble, "N")
            .Add(JanggiSoldier, "SJ")
            .Add(Minister, "Mi")
            .Add(Courtier, "C")
            .Add(MakrukPawn, "M")
            .Add(XiangqiSoldier, "SX")
            .Add(XiangqiAdvisor, "A")
            .Add(Amazon, "Am")
            .Add(Queen, "Q")
            .Add(Chancellor, "Ch")
            .Add(DragonBishop, "DB")
            .Add(DragonHorse, "DH")
            .Add(Lance, "L")
            .Add(Rook, "R")
            .Add(Bishop, "B")
            .Add(Knightrider, "KR")
            .Add(Zebra, "Z")
            .Add(Knight, "Kn")
            .Add(ShogiKnight, "Ke")
            .Add(Camel, "Ca")
            .Add(Horse, "HX")
            .Add(JanggiElephant, "EJ")
            .Add(Giraffe, "Gi")
            .Add(Alfil, "Al")
            .Add(Threeleaper, "Th")
            .Add(XiangqiElephant, "EX")
            .Add(WarEngine, "WE")
            .Add(XiangqiCannon, "CX")
            .Add(JanggiCannon, "CJ")
            .Add(Grasshopper, "G")
            .Add(CheckersKing, "KC")
            .Add(Man, "Ma")
            .Add(TaflKing, "KT")
            .Add(Swede, "Sw")
            .Add(BerolinaPawn, "Be")
            .Add(ManchuChariot, "MC")
            .Add(Courier, "Co")
            .Add(Evangelist, "Ev")
            .Add(Missionary, "Ms")
            .Add(Abbot, "Ab")
            .Add(Apostle, "Ap")
            .Add(Prophet, "Pr")
            .Add(ShogiRook, "RS")
            .Add(ShogiBishop, "BS")
            .Add(ShogiKing, "KS")
            .Add(JanggiChariot, "ChJ")
            .Add(Witness, "Wi")
            .Add(DraughtsMan, "MD")
            .Add(DraughtsKing, "KD")
            .Add(TurkishMan, "MTu")
            .Add(TurkishKing, "KTu");

    /// <summary>
    /// What sort of beast each Cavalry piece is, for people sorting them (Proposed): the Knight's kin, horses; the
    /// elephants; the Camel; any other, other.
    /// </summary>
    public static readonly ImmutableDictionary<PieceKindId, string> Kins =
        ImmutableDictionary<PieceKindId, string>.Empty
            .Add(Knight, "Horse")
            .Add(ShogiKnight, "Horse")
            .Add(Horse, "Horse")
            .Add(Knightrider, "Horse")
            .Add(JanggiElephant, "Elephant")
            .Add(Alfil, "Elephant")
            .Add(XiangqiElephant, "Elephant")
            .Add(Camel, "Camel")
            .Add(Zebra, "Other")
            .Add(Giraffe, "Other")
            .Add(Threeleaper, "Other")
            .Add(WarEngine, "Other");

    /// <summary>The emblem each class's pieces bear beneath their symbols (Stated: so the class is told).</summary>
    public static readonly ImmutableDictionary<PieceClass, string> Emblems =
        ImmutableDictionary<PieceClass, string>.Empty
            .Add(Leader, "leader")
            .Add(Infantry, "infantry")
            .Add(Heavy, "heavy")
            .Add(Cavalry, "cavalry")
            .Add(Artillery, "artillery");

    /// <summary>How every piece of the catalogue is marked: its symbol, abbreviation, and class's emblem.</summary>
    public static readonly ImmutableDictionary<PieceKindId, PieceMark> Marks =
        Catalogue.ToImmutableDictionary(
            piece => piece.Id,
            piece => new PieceMark(Symbols[piece.Id], Letters[piece.Id])
            {
                Class = Emblems[piece.Class],
            }
        );

    /// <summary>A piece of the catalogue, worth what the game's table of values says.</summary>
    private static GrandPiece Piece(
        PieceKindId id,
        string name,
        PieceClass pieceClass,
        Tradition tradition,
        params MovementRule[] movement
    ) =>
        new(id, name, pieceClass, tradition, Values[id], [.. movement]);

    /// <summary>A restriction on how the piece moves, lifted for <paramref name="lift"/>.</summary>
    private static Restriction Moves(string description, int lift) => new(RestrictionKind.Movement, description, lift);

    /// <summary>A restriction on where the piece may go, about a palace, lifted for <paramref name="lift"/>.</summary>
    private static Restriction Area(string description, int lift) => Area(Terrain.Palace, description, lift);

    /// <summary>A restriction that keeps the piece within its palace, lifted for <paramref name="lift"/>.</summary>
    private static Restriction Confined(int lift) => Area(Terrain.Palace, Palace, lift) with { IsConfining = true };

    /// <summary>A restriction on where the piece may go, about <paramref name="terrain"/>, lifted at a price.</summary>
    private static Restriction Area(Terrain terrain, string description, int lift) =>
        new(RestrictionKind.Area, description, lift) { Terrain = terrain };

    /// <summary>The share of the board the piece's own move keeps it to: nothing lifts it.</summary>
    private static Restriction Bound(string description) => new(RestrictionKind.Binding, description);

    /// <summary>A share of the board within one colour of square, as <see cref="Bound"/>.</summary>
    private static Restriction ColourBound(string description) =>
        Bound(description) with { IsColourBinding = true };

    private static MovementRule Step(DirectionSet directions) => MovementRule.Step(directions);

    private static MovementRule Sideways() => MovementRule.Step(DirectionSets.Sideways);

    private static MovementRule Leaper(int first, int second) =>
        MovementRule.Leap(DirectionSets.Leaper(first, second), 1);

    private static MovementRule[] PawnMovement() =>
    [
        MovementRule.Step(DirectionSets.Forward).MoveOnly(),
        MovementRule.Step(DirectionSets.ForwardDiagonals).CaptureOnly(),
    ];
}
