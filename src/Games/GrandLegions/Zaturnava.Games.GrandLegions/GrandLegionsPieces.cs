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
    private const string Palace =
        "Only its 3 × 3 palace, until Desperation (all its army's pieces so held): then anywhere, but within 2 king's"
        + " steps of each leader of its army it is within 2 of";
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
    public static readonly PieceKindId Preacher = new("preacher");
    public static readonly PieceKindId Pilgrim = new("pilgrim");
    public static readonly PieceKindId Herald = new("herald");
    public static readonly PieceKindId Friar = new("friar");

    /// <summary>
    /// What each piece is worth, its price and what taking it scores, as the game's table of values has it
    /// (<c>Values/grand-legions.json</c>), which can be changed apart from the code.
    /// </summary>
    private static readonly ImmutableDictionary<PieceKindId, int> Values =
        PieceValues.Of(typeof(GrandLegionsPieces).Assembly, QuickGame.GameId);

    /// <summary>
    /// The horses' family, Equus's army (the user, 2026-12-25: "His army should be entirely horse related pieces (e.g.
    /// Horse, Knight, Zebra, Knight Rider, Dragon Horse)"): those, the Shogi Knight, and, as its leader, the Fairy
    /// General, the one leader that leaps as a Knight does (Proposed; the user: "Not sure which piece(s) should be
    /// available for his leader"). Not the Chancellor, Amazon or Dragon Bishop, which leap so too but are named
    /// for no horse.
    /// </summary>
    public const string Equus = "Equus";

    /// <summary>
    /// The cannons' family, Yossarian's army (the user, 2026-12-25: "Army is Cannons"): Xiangqi's and Janggi's
    /// Cannons, and, as its leaders, those games' own Generals, which command the cannons there (Proposed; the user:
    /// "Not sure which piece(s) should be available for his leader"). On a board that deals no palace-bound piece,
    /// its army is led by any leader the board deals, as Sun Tzu's and Yi Sun-sin's are. Not the Grasshopper, which
    /// hops as a Cannon does but is no cannon, nor the War Engine.
    /// </summary>
    public const string Cannons = "Cannons";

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
        Piece(FairyGeneral, "Fairy General", Leader, Fairy, Step(DirectionSets.Any), KnightLeap)
            .Themed(Equus),
        // The pieces other games play too, under their own names (Proposed, 2026-11-20, as moving alike; the user's
        // word: such pieces, left out as redundant, count as those games' own): Makruk's Khun the Western King;
        // Makruk's Met the Courtier; Makruk's Ma the Knight; Makruk's Ruea and Xiangqi's Chariot the Rook, and
        // Janggi's Horse Xiangqi's. Janggi's Chariot and Shogi's King, Rook and Bishop are their own, as the Chariot
        // slides along palace lines too and Shogi's pieces are mercenaries.
        Piece(WesternKing, "King (Western)", Leader, Western, Step(DirectionSets.Any))
            .Also(Makruk),
        Piece(XiangqiGeneral, "General (Xiangqi)", Leader, Xiangqi, OrthogonalStep)
            .Restricted(Confined(5))
            .Themed(Cannons),
        Piece(JanggiGeneral, "General (Janggi)", Leader, Janggi, OrthogonalStep)
            .Restricted(Confined(5))
            .Themed(Cannons),
        Piece(GoldGeneral, "Gold General (Shogi)", Leader, Shogi, OrthogonalStep, Step(DirectionSets.ForwardDiagonals)),
        Piece(SilverGeneral, "Silver General (Shogi)", Leader, Shogi, DiagonalStep, ForwardStep)
            .Promoting(GoldGeneral),
        Piece(TaflKing, "King (Tafl)", Leader, Tafl, OrthogonalSlide.MoveOnly()),
        Piece(
                CheckersKing,
                "King (Checkers)",
                Leader,
                Checkers,
                DiagonalStep.MoveOnly(),
                MovementRule.Jump(DirectionSets.Diagonal)
            )
            .Restricted(ColourBound(OneColour)),
        // Steps as the Western King does, but never takes: after it moves, it converts the enemy lines it brackets
        // against another of its player's pieces, as in Othello (Stated, 2026-11-19, the designer's sheet). Othello's
        // alone, not a Fairy piece (the user, 2026-12-11: "it's quite different from 'traditional' fairy pieces and is
        // inspired by Othello, not other Fairy Chess games"; Oberon's leader is the Fairy General).
        Piece(Evangelist, "Evangelist", Leader, Othello, Step(DirectionSets.Any).MoveOnly()),
        // The Evangelist's kin: each converts as it does, never takes, and leads; only its move differs (the user,
        // 2026-12-17): the Missionary slides as the Rook does, the Abbot as the Bishop does, the Apostle steps as the
        // King does or leaps as the Knight does, the Prophet slides as the Queen does.
        Piece(Missionary, "Missionary", Leader, Othello, OrthogonalSlide.MoveOnly()),
        Piece(Abbot, "Abbot", Leader, Othello, DiagonalSlide.MoveOnly())
            .Restricted(ColourBound(OneColour)),
        Piece(Apostle, "Apostle", Leader, Othello, Step(DirectionSets.Any).MoveOnly(), KnightLeap.MoveOnly()),
        Piece(Prophet, "Prophet", Leader, Othello, MovementRule.Slide(DirectionSets.Any).MoveOnly()),

        // Infantry
        // Unlike the Western Pawn, it takes the piece directly ahead, as it moves (Stated, 2026-11-12): nothing ahead
        // blocks it but its own side's pieces.
        Piece(ShogiPawn, "Pawn (Shogi)", Infantry, Shogi, ForwardStep)
            .Promoting(GoldGeneral),
        Piece(WesternPawn, "Pawn (Western)", Infantry, Western, PawnMovement())
            .Restricted(Moves(BlockedAhead, 2))
            .Promoting(Queen, Rook, Bishop, Knight),
        Piece(JanggiGuard, "Guard (Janggi)", Infantry, Janggi, OrthogonalStep)
            .Restricted(Confined(5)),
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
            .PromotingOnLastRow(),
        // Moves exactly as the King does, without a leader's standing (Stated, 2026-11-13).
        Piece(Courier, "Courier", Infantry, Fairy, Step(DirectionSets.Any)),

        // Heavy / Slider
        Piece(Lance, "Lance (Shogi)", Heavy, Shogi, MovementRule.Slide(DirectionSets.Forward))
            .Restricted(Moves("Blocked by pieces in its path", 2))
            .Promoting(GoldGeneral),
        Piece(Amazon, "Amazon", Heavy, Fairy, MovementRule.Slide(DirectionSets.Any), KnightLeap),
        Piece(Queen, "Queen (Western)", Heavy, Western, MovementRule.Slide(DirectionSets.Any)),
        Piece(Chancellor, "Chancellor", Heavy, Fairy, OrthogonalSlide, KnightLeap),
        Piece(DragonBishop, "Dragon Bishop", Heavy, Fairy, DiagonalSlide, KnightLeap),
        Piece(DragonHorse, "Dragon Horse (Shogi)", Heavy, Shogi, DiagonalSlide, OrthogonalStep)
            .Themed(Equus),
        Piece(Rook, "Rook (Western)", Heavy, Western, OrthogonalSlide)
            .Also(Makruk, Xiangqi),
        Piece(Bishop, "Bishop (Western)", Heavy, Western, DiagonalSlide)
            .Restricted(ColourBound(OneColour)),
        Piece(Swede, "Swede", Heavy, Tafl, OrthogonalSlide.MoveOnly()),

        // Cavalry / Leaper
        Piece(Knightrider, "Knightrider", Cavalry, Fairy, MovementRule.Slide(DirectionSets.Knight))
            .Restricted(Moves("Each landing short of the last must be empty", 3))
            .Themed(Equus),
        Piece(Zebra, "Zebra", Cavalry, Fairy, Leaper(3, 2))
            .Themed(Equus),
        Piece(Knight, "Knight (Western)", Cavalry, Western, KnightLeap)
            .Also(Makruk)
            .Themed(Equus),
        // Shogi's Keima, which the catalogue had lacked (the user's word, 2026-11-20: add it): only the Knight's two
        // leaps furthest forward, promoting as Shogi's pieces do, into the Gold General, a leader.
        Piece(ShogiKnight, "Knight (Shogi)", Cavalry, Shogi, MovementRule.Leap(DirectionSets.ForwardKnight, 1))
            .Promoting(GoldGeneral)
            .Themed(Equus),
        Piece(Camel, "Camel", Cavalry, Fairy, Leaper(3, 1))
            .Restricted(ColourBound(OneColour)),
        Piece(Horse, "Horse (Xiangqi)", Cavalry, Xiangqi, KnightLeap.Lame())
            .Restricted(Moves("The first square of its leg must be empty", 2))
            .Also(Janggi)
            .Themed(Equus),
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
        ).Themed(Cannons),
        Piece(
                JanggiCannon,
                "Cannon (Janggi)",
                Artillery,
                Janggi,
                MovementRule.Hop(DirectionSets.Orthogonal, int.MaxValue).Shunning([XiangqiCannon, JanggiCannon])
            )
            .Restricted(Moves("Must hop exactly one piece, and never a Cannon", 3))
            .Themed(Cannons),
        Piece(Grasshopper, "Grasshopper", Artillery, Fairy, MovementRule.Hop(DirectionSets.Any, 1))
            // lifted, it steps as the King too: eight cells' reach more, and a point, as every lift (2026-11-26)
            .Restricted(Moves("Must hop, landing just beyond", 9)),
        // Infantry (the user, 2026-12-18: "Maybe they should be infantry, as per their normal movement"), kept in its
        // place among the artillery, where it came into the catalogue, so that the catalogue's order stays as it was.
        Piece(
                Man,
                // told from the Man (Draughts) by its game (the user, 2026-12-23: "Use "Man (Checkers)" and "Man
                // (Draughts)""); its key stays, so that games kept still read
                "Man (Checkers)",
                Infantry,
                Checkers,
                Step(DirectionSets.ForwardDiagonals).MoveOnly(),
                MovementRule.Jump(DirectionSets.ForwardDiagonals)
            )
            .Restricted(ColourBound(OneColour))
            .Promoting(CheckersKing, DraughtsKing),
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
            ),
        // Shogi's Hisha and Kaku: moving as the Rook and the Bishop do, but Shogi's, so mercenaries; promoting as in
        // Shogi, the Rook into the Dragon King, the Bishop into the Dragon Horse. The pieces from here on are listed as
        // they came into the catalogue.
        Piece(ShogiRook, "Rook (Shogi)", Heavy, Shogi, OrthogonalSlide)
            .Promoting(DragonKing),
        Piece(ShogiBishop, "Bishop (Shogi)", Heavy, Shogi, DiagonalSlide)
            .Restricted(ColourBound(OneColour))
            .Promoting(DragonHorse),
        // Shogi's Osho, stepping as the Western King does, but Shogi's, so a mercenary.
        Piece(ShogiKing, "King (Shogi)", Leader, Shogi, Step(DirectionSets.Any)),
        // Janggi's Cha: the Rook's slide, and along a palace's lines too (GrandLegionsRules, its PalaceSliders).
        Piece(JanggiChariot, "Chariot (Janggi)", Heavy, Janggi, OrthogonalSlide),
        // The Witness: the King's step, never taking; converting as the Evangelist does, but one piece in each
        // direction, never a line (GrandLegionsRules, its ConverterReaches).
        Piece(Witness, "Witness", Infantry, Othello, Step(DirectionSets.Any).MoveOnly()),
        // International Draughts' man and king: the Man's step, jumping backward as well as forward; the King sliding
        // any distance diagonally, and jumping a piece however far along its line, landing on any empty cell beyond
        // it.
        Piece(
                DraughtsMan,
                "Man (Draughts)",
                Infantry,
                Checkers,
                Step(DirectionSets.ForwardDiagonals).MoveOnly(),
                MovementRule.Jump(DirectionSets.Diagonal)
            )
            .Restricted(ColourBound(OneColour))
            .Promoting(CheckersKing, DraughtsKing),
        Piece(
                DraughtsKing,
                "King (Draughts)",
                Leader,
                Checkers,
                DiagonalSlide.MoveOnly(),
                MovementRule.FlyingJump(DirectionSets.Diagonal)
            )
            .Restricted(ColourBound(OneColour)),
        // Turkish draughts' man and king: the man stepping and jumping straight forward or sideways,
        // never back; the king sliding any distance orthogonally, and jumping a piece however far along its line,
        // landing on any empty cell beyond it. Moving orthogonally, both reach either colour. The Turkish Man promotes
        // into the Turkish King alone, and the diagonal Men never into it (the user, 2026-12-23: "somehow the Turkish
        // variants seem too different... like going from janitor to CEO").
        Piece(
                TurkishMan,
                "Man (Turkish)",
                Infantry,
                Checkers,
                Step(DirectionSets.ForwardAndSideways).MoveOnly(),
                MovementRule.Jump(DirectionSets.ForwardAndSideways)
            )
            .Promoting(TurkishKing),
        Piece(
                TurkishKing,
                "King (Turkish)",
                Leader,
                Checkers,
                OrthogonalSlide.MoveOnly(),
                MovementRule.FlyingJump(DirectionSets.Orthogonal)
            ),
        // The Witness's kin, one for each class but the infantry and the leaders (the user's report bf4f745c: "at
        // least one othello-piece for each class ... like the witness they should only be able to convert immediately
        // adjacent pieces ... priced as strong pieces; I leave the particulars of their movement and exact pricing to
        // you"): each converts as the Witness does, one piece in each direction, never takes, and moves as its class's
        // strong piece does (Proposed): the Preacher as the Queen, the Pilgrim as the Knight. The Herald, artillery,
        // hops (the user, 2026-12-27: "Artillary must hop or it is not artillary! And the conversion needs to be by
        // sandwiching a piece between another of its same colour. The rest of the particulars, I leave to you but it
        // should be a strong piece and priced accordingly"): it slides orthogonally, or hops one piece of either side
        // to any empty cell beyond, as the Janggi Cannon moves, though it may hop a Cannon; then converts as the
        // Witness.
        Piece(Preacher, "Preacher", Heavy, Othello, MovementRule.Slide(DirectionSets.Any).MoveOnly()),
        Piece(Pilgrim, "Pilgrim", Cavalry, Othello, KnightLeap.MoveOnly()),
        Piece(
            Herald,
            "Herald",
            Artillery,
            Othello,
            OrthogonalSlide.MoveOnly(),
            MovementRule.Hop(DirectionSets.Orthogonal, int.MaxValue).MoveOnly()
        ),
        // A second heavy, cheaper than the Preacher, so that an Othello army may afford two (the user, 2026-12-25:
        // "another heavy othello-piece with a price around 21 so Desdemonia might afford a second heavy; you can decide
        // the appropriate weaknesses"): it moves as the Chancellor, never sliding diagonally as the Preacher does
        // (Proposed)
        Piece(Friar, "Friar", Heavy, Othello, OrthogonalSlide.MoveOnly(), KnightLeap.MoveOnly()),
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
            .Add(TurkishKing, "king")
            .Add(Preacher, "radiant-eye")
            .Add(Pilgrim, "leaping-eye")
            .Add(Herald, "cannon-eye")
            .Add(Friar, "chancellor-eye");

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
            .Add(TurkishKing, "KTu")
            .Add(Preacher, "Pc")
            .Add(Pilgrim, "Pg")
            .Add(Herald, "He")
            .Add(Friar, "Fr");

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
            .Add(WarEngine, "Other")
            .Add(Pilgrim, "Other");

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
