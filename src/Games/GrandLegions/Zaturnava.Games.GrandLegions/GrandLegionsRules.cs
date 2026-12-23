using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// Grand Legions played by Chaturaji 2027's rules (Proposed): each leader is what those rules call a Raja, its
/// start its seat's throne; the Western, Makruk and Shogi Pawns are their Pawns; they, the Lance and the Xiangqi
/// Soldier, moving only straight forward, swap back to back (<see cref="Swappers"/>); every Infantry piece is
/// promoted at the far edge into a captured piece; a die names a class, so moves any piece of it; taking a piece
/// scores its value, priced on the game's board (<see cref="BoardPrices"/>); and each piece's own promotion is played.
/// Each army has a palace about its throne, where its kingdom has room for one, drawn on the board, which holds the
/// pieces confined to one (<see cref="PalaceConfinement"/>), and along whose lines the Janggi General, Guard and
/// Soldier step (the Soldier only forward). The Tafl King and the Swede take by custody.
/// </summary>
public static class GrandLegionsRules
{
    /// <summary>
    /// The edition from which the Checkers pieces' chains of jumps are played jump by jump, each picked apart (Stated
    /// 2026-11-13: "The player needs to pick each jump individually"); a game of an edition before plays a chain as
    /// one move, as it was played.
    /// </summary>
    public const int JumpByJumpEdition = 6;

    /// <summary>The rows from the far edge a Shogi piece promotes within, as in Shogi.</summary>
    private const int FarRows = 3;

    /// <summary>The Shogi Rook and Bishop, which promote in an enemy kingdom (<see cref="OwnPromotionsOn"/>).</summary>
    private static readonly ImmutableHashSet<PieceKindId> PromotingInKingdoms =
        [GrandLegionsPieces.ShogiRook, GrandLegionsPieces.ShogiBishop];

    public static ImmutableHashSet<PieceKindId> Pawns { get; } =
        [GrandLegionsPieces.WesternPawn, GrandLegionsPieces.MakrukPawn, GrandLegionsPieces.ShogiPawn];

    /// <summary>
    /// Every piece that moves only straight forward, swapping back to back with any other such piece of an ally's,
    /// whatever their kinds (specification §6.1, Stated 2026-10-29: "any other piece whose normal move is forward only,
    /// such as the Lance; no piece that may move sideways or back"): the Pawns and the Lance. Not the Shogi Knight
    /// (Stated 2026-11-25: it "can move out of the way, unlike pawns or lances", which "swap squares they would land in
    /// and which have no other choice(s) where to go"), nor, by the same rule, the Berolina Pawn and the Man, which go
    /// diagonally forward either way. And the Xiangqi Soldier, which moves only straight forward until it crosses a
    /// river, and keeps the swap once it may step sideways too (Stated 2026-11-25: "I'm not sure they should loose
    /// that ability when they gain the ability to move sideways"); not the Janggi Soldier, which always may.
    /// </summary>
    public static ImmutableHashSet<PieceKindId> Swappers { get; } =
        [.. Pawns, GrandLegionsPieces.Lance, GrandLegionsPieces.XiangqiSoldier];

    /// <summary>Every Infantry piece, promoted at the far edge into a captured piece (specification §6.1).</summary>
    public static ImmutableHashSet<PieceKindId> Promotables { get; } =
    [
        .. GrandLegionsPieces.Catalogue
            .Where(piece => piece.Class == PieceClass.Infantry)
            .Select(piece => piece.Id),
    ];

    /// <summary>
    /// Each piece's own promotion on <paramref name="board"/>, as the catalogue names it (specification §6.2): a
    /// Western or Checkers piece's on the last row; a Shogi piece's in the far three rows; a Makruk Pawn's in an enemy
    /// kingdom (<see cref="EnemyKingdoms"/>), and so, from <see cref="GrandLegionsPieces.ShogiZones"/>, the Shogi
    /// Rook's and Bishop's, which before it promoted in the far three rows. From that edition a piece that has stood
    /// where it may be promoted keeps its promotion wherever it goes, from the move that took it there or away on.
    /// </summary>
    public static ImmutableDictionary<PieceKindId, OwnPromotion> OwnPromotionsOn([Required] GrandBoard board) =>
        GrandLegionsPieces.Catalogue
            .Where(piece => piece.PromotesTo.Count > 0)
            .ToImmutableDictionary(
                piece => piece.Id,
                piece => (piece.Id == GrandLegionsPieces.MakrukPawn
                        ? new OwnPromotion([.. piece.PromotesTo], 0)
                        {
                            Zone = EnemyKingdoms.On(board),
                            Where = EnemyKingdoms.Where,
                        }
                        : PromotingInKingdoms.Contains(piece.Id)
                            ? new OwnPromotion([.. piece.PromotesTo], FarRows)
                            {
                                Zone = EnemyKingdomsSince(board, GrandLegionsPieces.ShogiZones),
                                Where = EnemyKingdoms.Where,
                            }
                            : new OwnPromotion([.. piece.PromotesTo], piece.PromotesOnLastRow ? 1 : FarRows)
                    ) with
                {
                    KeptSince = GrandLegionsPieces.ShogiZones,
                }
            );

    /// <summary>
    /// An enemy kingdom (<see cref="EnemyKingdoms"/>), in a game of <paramref name="edition"/> or later; before it, the
    /// far <see cref="FarRows"/> rows of the piece's army's forward.
    /// </summary>
    private static PromotionZone EnemyKingdomsSince(GrandBoard board, int edition)
    {
        PromotionZone kingdoms = EnemyKingdoms.On(board);
        return (state, grid, piece, cell) => state.Edition >= edition
            ? kingdoms(state, grid, piece, cell)
            : RowsAhead(grid, cell, state.SeatOf(piece.Owner).Forward) < FarRows;
    }

    private static int RowsAhead(SquareGridTopology grid, CellId cell, Direction forward) =>
        grid.Step(cell, forward) is { } next ? 1 + RowsAhead(grid, next, forward) : 0;

    /// <summary>
    /// How many of its own army's turns a piece must have ended on a throne to promote in the field into a Silver
    /// General (asked 2026-11-25: "10 turns"; Stated the same day: its own army's turns only; any throne, 2026-12-03).
    /// </summary>
    public const int FieldPromotionTurns = 10;

    /// <summary>
    /// How many of its own army's turns in a row a piece must have ended in an ally's kingdom to petition for
    /// naturalization (the user, 2026-12-03: "20 uninterrupted rounds").
    /// </summary>
    public const int NaturalizationTurns = 20;

    /// <summary>
    /// How many of its own army's turns in a row a piece must have ended in an enemy's kingdom, taking nothing, to
    /// defect (the user, 2026-12-03: "10 rounds", then "maybe it should be 20 like naturalization"; 2026-12-04: "keep
    /// it at 20 for now").
    /// </summary>
    public const int DefectionTurns = 20;

    public static ImmutableHashSet<PieceKindId> Leaders { get; } =
    [
        .. GrandLegionsPieces.Catalogue
            .Where(piece => piece.Class == PieceClass.Leader)
            .Select(piece => piece.Id),
    ];

    public static ImmutableHashSet<PieceKindId> Heavies { get; } =
    [
        .. GrandLegionsPieces.Catalogue
            .Where(piece => piece.Class == PieceClass.Heavy)
            .Select(piece => piece.Id),
    ];

    /// <summary>
    /// What a player is told of each piece of the catalogue beyond its moves: its class, what its own promotion may
    /// make it, and what holds it back: the restrictions a lift may remove apart from the weaknesses of its own move
    /// (a binding), which nothing lifts (the user's distinction of 2026-11-19); and, for sorting pieces, which way it
    /// goes, what sort of beast a Cavalry piece is, and which game it comes from. How much lifting a restriction costs
    /// is not told: quick games lift none.
    /// </summary>
    public static ImmutableDictionary<PieceKindId, PieceGuide> Guides { get; } =
        GrandLegionsPieces.Catalogue.ToImmutableDictionary(
            piece => piece.Id,
            piece => new PieceGuide(GrandLegionsPieces.Kinds[piece.Id])
            {
                Class = piece.Class.ToString(),
                Bearing = MovementBearing.Of(piece.Movement),
                Kin = GrandLegionsPieces.Kins.GetValueOrDefault(piece.Id),
                Origin = piece.Tradition.ToString(),
                AlsoIn = [.. piece.AlsoIn.Select(game => game.ToString())],
                PromotesTo = [.. piece.PromotesTo],
                Restrictions =
                [
                    .. piece.Restrictions.Where(restriction => restriction.Kind != RestrictionKind.Binding)
                        .Select(restriction => restriction.Description),
                ],
                Weaknesses =
                [
                    .. piece.Restrictions.Where(restriction => restriction.Kind == RestrictionKind.Binding)
                        .Select(restriction => restriction.Description),
                ],
            }
        );

    /// <summary>
    /// What the Chaturaji 2027 bonuses score in Grand Legions (Stated: each × 10, beside captures worth up to 75;
    /// the clear lead to win by giving up, × 10 too, Proposed), as its table has it.
    /// </summary>
    public static Scoring Scoring { get; } = Scoring.Of(typeof(GrandLegionsRules).Assembly, QuickGame.GameId);

    /// <summary>The rules of each quick game, small, medium and large, and of a game sized by its creator.</summary>
    public static ImmutableList<Chaturaji2027Rules> Quick { get; } = QuickWith(SafetyNets.Default);

    /// <summary>The rules of each quick game, each ending on points at the limits of <paramref name="nets"/>.</summary>
    public static ImmutableList<Chaturaji2027Rules> QuickWith([Required] SafetyNets nets) =>
        [.. QuickGame.All.Select(game => RulesOf(game, nets))];

    public static Chaturaji2027Rules RulesOf([Required] QuickGame game) => RulesOf(game, SafetyNets.Default);

    public static Chaturaji2027Rules RulesOf([Required] QuickGame game, [Required] SafetyNets nets) =>
        new(
            DiceOf(ClassDice.SixSided),
            nets.IdleRounds,
            PawnPromotion.OtherArmies,
            Chaturaji2027Rules.DefaultAwayTurns,
            VariantOf(game, ClassDice.SixSided),
            nets.QuietRounds,
            nets.RepeatRounds
        );

    /// <summary>
    /// The quick game as the rules play it: its board, and its rivers and armies as the program deals them, each game
    /// its own (<see cref="QuickTerrain"/>, <see cref="QuickArmy"/>); a game begun before games were dealt starts as
    /// the first seed deals it, one begun before rivers were, with none.
    /// </summary>
    /// <summary>The quick game as <paramref name="dealing"/> deals it: its rivers, palaces and edition.</summary>
    private static QuickGame DealtAs(QuickGame game, ArmyDealing dealing) =>
        game with
        {
            Rivers = QuickTerrain.RiversOf(dealing.Terrain),
            HasPalacePieces = dealing.HasPalacePieces,
            HasEdgePalaces = dealing.HasEdgePalaces,
            HasPalaces = dealing.HasPalaces,
            Edition = dealing.Edition,
        };

    public static Chaturaji2027Variant VariantOf([Required] QuickGame game, [Required] ClassDice dice) =>
        new(
            game.Id,
            game.Name,
            game.Width,
            GrandLegionsPieces.Kinds,
            BoardPrices.On(),
            GrandLegionsPieces.Catalogue.ToImmutableDictionary(piece => piece.Id, piece => piece.Name),
            Leaders,
            Pawns,
            QuickArmy.Dealt(game, 0)
        )
        {
            Dealer = dealing => QuickArmy.Dealt(
                DealtAs(game, dealing),
                dealing.Seed,
                dealing.AreAlike,
                dealing.Budget,
                dealing.Families,
                dealing.Reserves
            ),
            BudgetDealer = dealing => dealing.Budget ?? QuickArmy.BudgetOf(DealtAs(game, dealing)),
            PalaceDealer = dealing => QuickArmy.PalacesDealt(
                game with
                {
                    HasPalaces = dealing.HasPalaces,
                    HasEdgePalaces = dealing.HasEdgePalaces,
                    Edition = dealing.Edition,
                },
                dealing.Seed,
                dealing.AreAlike
            ),
            TerrainDealer = QuickTerrain.Dealt,
            TerrainAxes = QuickTerrain.Axes,
            Drafting = QuickDraft.Of(game),
            Height = game.Height,
            Board = new BoardSize(game.Width, game.Height, game.KingdomWidth, game.KingdomDepth),
            Resized = game.Size == QuickGame.CustomSize
                ? size => QuickGame.CustomOf(size) is { } sized ? VariantOf(sized, dice) : null
                : null,
            Lines = (state, _) => QuickTerrain.LinesOf(game, state.Terrain),
            Terrain = state => QuickTerrain.Described(state.Terrain),
            PointsAt = BoardPrices.On,
            JumpByJumpEdition = JumpByJumpEdition,
            Game = game.Game,
            Heavies = Heavies,
            Promotables = Promotables,
            PromotableSince = PromotableSince,
            DiceBefore = DiceBefore(dice),
            Swappers = Swappers,
            MayPromoteAtSide = true,
            OwnPromotions = OwnPromotionsOn(QuickTerrain.BoardOf(game, 0)),
            FieldPromotion = new FieldPromotion(GrandLegionsPieces.SilverGeneral, FieldPromotionTurns),
            Naturalization = new Naturalization(NaturalizationTurns),
            Defecting = new Defecting(DefectionTurns),
            Marks = GrandLegionsPieces.Marks,
            Guides = Guides,
            Scoring = Scoring,
            StartRowPowers = [GrandLegionsPieces.WesternPawn],
            // the whole kingdom's depth, unless a game's creator sets other start rows (the user, 2026-11-26)
            StartRows = game.KingdomDepth,
            Castlers = [GrandLegionsPieces.WesternKing],
            CastlingRooks = [GrandLegionsPieces.Rook],
            FlyingCapturers = [GrandLegionsPieces.XiangqiGeneral],
            FaceOffCallers = [GrandLegionsPieces.JanggiGeneral],
            Custodians = [GrandLegionsPieces.TaflKing, GrandLegionsPieces.Swede],
            Converters =
            [
                GrandLegionsPieces.Evangelist, GrandLegionsPieces.Missionary, GrandLegionsPieces.Abbot,
                GrandLegionsPieces.Apostle, GrandLegionsPieces.Prophet, GrandLegionsPieces.Witness,
            ],
            ConverterReaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(GrandLegionsPieces.Witness, 1),
            Fleers = [GrandLegionsPieces.TaflKing],
            // the user's issues #741 (Tafl: "all four orthogonally adjacent positions are occupied by either: Friendly
            // Tafl pieces; or The board boundary") and #742 (Checkers: "all of its available diagonal escape positions
            // are blocked", "At least TWO friendly checker pieces must participate"); the Checkers pieces, bound to one
            // colour, hem in on either ring, as on the diagonal one alone they could never hem in an enemy on the other
            // colour (the user, 2026-12-23: "allow for encirclement which is orthogonal as well as diagonal"); and the
            // ring closed by any friendly pieces, two Checkers pieces among them ("maybe we should count other pieces
            // if at least 2 are checker pieces")
            Encirclements =
            [
                new Encirclement(
                    "Tafl",
                    [GrandLegionsPieces.TaflKing, GrandLegionsPieces.Swede],
                    EncirclementRing.Orthogonal,
                    Fewest: 1
                ),
                new Encirclement(
                    "Checkers",
                    [
                        GrandLegionsPieces.Man, GrandLegionsPieces.CheckersKing, GrandLegionsPieces.DraughtsMan,
                        GrandLegionsPieces.DraughtsKing, GrandLegionsPieces.TurkishMan, GrandLegionsPieces.TurkishKing,
                    ],
                    EncirclementRing.Either,
                    2,
                    IsClosedByAnyFriend: true
                ),
            ],
            Mercenaries =
            [
                .. GrandLegionsPieces.Catalogue
                    .Where(piece => piece.IsMercenary)
                    .Select(piece => piece.Id),
            ],
            PalaceSteppers =
            [
                GrandLegionsPieces.JanggiGeneral,
                GrandLegionsPieces.JanggiGuard,
                GrandLegionsPieces.JanggiSoldier,
            ],
            ForwardPalaceSteppers = [GrandLegionsPieces.JanggiSoldier],
            PalaceSliders = [GrandLegionsPieces.JanggiChariot],
            PalaceHoppers = [GrandLegionsPieces.JanggiCannon],
            PalaceUnhoppable = [GrandLegionsPieces.XiangqiCannon, GrandLegionsPieces.JanggiCannon],
            PalaceSlidesSince = GrandLegionsPieces.JanggiChariots,
            DieNames = dice.Classes.ToImmutableDictionary(face => face.Key, face => NameOf(face.Value)),
            MayMove = MayMoveOn(game),
            IsDesperate = PalaceConfinement.IsDesperate,
            RiverBound = [GrandLegionsPieces.XiangqiElephant],
            SidewaysAcrossRiver = [GrandLegionsPieces.XiangqiSoldier],
            MovementLifted = LiftedMoves.Movement,
            AreaLiftAdds = LiftedMoves.AreaAdds,
            EarlierMovementOf = (kind, edition) => GrandLegionsPieces.ById[kind].MovementBefore(edition),
        };

    /// <summary>
    /// What the board lets a piece do in <paramref name="game"/>: cross a river, and leave a palace, or, in
    /// Desperation, go anywhere near its leader (<see cref="PalaceConfinement"/>).
    /// </summary>
    private static MoveAllowing MayMoveOn(QuickGame game)
    {
        MoveAllowing river = RiverCrossing.On(game);
        return (state, grid, move) => river(state, grid, move) && PalaceConfinement.MayMove(state, grid, move);
    }

    /// <summary>
    /// The dice as kinds: each value lets every piece of the classes it names move, each piece of its class in a game
    /// of <paramref name="edition"/> (<see cref="GrandPiece.ClassAt"/>; as it is now, if none is given).
    /// </summary>
    public static DiceProfile DiceOf([Required] ClassDice dice, int edition = int.MaxValue) =>
        new(
            dice.Sides,
            dice.Classes.ToImmutableDictionary(
                face => face.Key,
                face => GrandLegionsPieces.Catalogue
                    .Where(piece => face.Value.Contains(piece.ClassAt(edition)))
                    .Select(piece => piece.Id)
                    .ToImmutableHashSet()
            )
        );

    /// <summary>
    /// The dice before each edition a piece changed class in, as a game of an edition before it has them: the Man on
    /// the artillery's face till <see cref="GrandLegionsPieces.ManInfantry"/>.
    /// </summary>
    private static ImmutableSortedDictionary<int, DiceProfile> DiceBefore(ClassDice dice) =>
        GrandLegionsPieces.Catalogue
            .SelectMany(piece => piece.EarlierClasses.Keys)
            .Distinct()
            .ToImmutableSortedDictionary(edition => edition, edition => DiceOf(dice, edition - 1));

    /// <summary>
    /// The edition each piece became infantry in, and so promoted at the far edge, for a piece that was of another
    /// class before: the Man, from <see cref="GrandLegionsPieces.ManInfantry"/>.
    /// </summary>
    private static ImmutableDictionary<PieceKindId, int> PromotableSince =>
        GrandLegionsPieces.Catalogue
            .Where(piece => piece is { Class: PieceClass.Infantry, EarlierClasses.Count: > 0 })
            .ToImmutableDictionary(piece => piece.Id, piece => piece.EarlierClasses.Keys.Max());

    /// <summary>"Infantry or Leader".</summary>
    private static string NameOf(ImmutableHashSet<PieceClass> classes) =>
        string.Join(" or ", classes.Select(pieceClass => pieceClass.ToString()).Order(StringComparer.Ordinal));
}
