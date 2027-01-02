using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.PieceClass;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// The armies the program deals a quick game, each seat its own (Stated), by weight (<see cref="Weighed"/>; the user's
/// issue 668): its aim (<see cref="TargetOf"/>: a leader for each <see cref="PiecesPerLeader"/> pieces, about half
/// infantry, the rest even among heavies, cavalry and artillery, filling at least <see cref="OccupiedPercent"/> of its
/// kingdom), each class's pieces drawn by tier, then its kingdom's squares left filled, then lifts, then dearer pieces.
/// An army of one family's pieces draws each class's pieces evenly and has one of each of its pieces but its leaders
/// whenever its kingdom holds them all (<see cref="Pinned"/>). Pieces a palace holds are left out unless the game's
/// armies may hold them, and then no more than its palace has room for; pieces a river holds, unless the game has
/// rivers (Stated). An army dealt a palace has it placed first, anywhere in its kingdom it may stand, then its throne
/// in it (<see cref="PalacesDealt"/>). The leader and the other non-infantry fill the back ranks in a random order,
/// the leader's start its throne; infantry the front ones, in a random order too. Where the kingdoms touch, with no
/// neutral ground between them (the small game), the leader takes the outer corner, as far as can be from the
/// neighbours (Stated). Pieces kept to one colour of square are then spread over both colours, as evenly as may be
/// (Proposed), but a leader stays on its throne.
/// </summary>
public static class QuickArmy
{
    /// <summary>
    /// What an army keeps back (<see cref="Pick"/>) when it is dealt for stronger pieces, not for a diverse army: it
    /// keeps nothing, and its pieces may all be raised to dearer ones (the user, 2026-12-18: "except for games
    /// configured for more powerful pieces instead of more diverse armies").
    /// </summary>
    public const int Stronger = IRulesApplying.StrongerReserve;

    /// <summary>
    /// The least share of its class's draws any piece of a mixed army has (the user, 2026-12-18: "Every piece should
    /// appear at least one percent of all times a piece of its class is selected").
    /// </summary>
    private const double LeastShare = 0.01;

    /// <summary>
    /// The share each piece of a group is drawn at, at least, to keep it above <see cref="LeastShare"/>: half as much
    /// more, as chance and what the budget leaves take some draws away (six dear leaders at exactly a hundredth each
    /// fell below it, and at a quarter more, to 0.6%).
    /// </summary>
    private const double FloorShare = LeastShare * 1.5;

    /// <summary>How much of its kingdom, in hundredths, an army aims to fill (Stated, E2: at least 80%).</summary>
    public const int OccupiedPercent = 80;

    /// <summary>How many pieces an army has for each leader, at least one (Stated, E1).</summary>
    public const int PiecesPerLeader = 20;

    /// <summary>
    /// How much of a class's draws go to its core pieces (<see cref="Core"/>), the rest to its outliers (Stated,
    /// 2026-12-03: "I expect 80% of all Cavalry to be ...").
    /// </summary>
    private const double CoreShare = 0.8;

    /// <summary>
    /// The pieces of each class dealt most, the others its outliers (the designer, 2026-12-03, by name, class by class:
    /// "With both the less and more expensive leaders being treated as outliers"). Those the designer left open for
    /// debate are outliers (Proposed): the Giraffe and the Shogi Knight, the Bishop, the Noble and the Shogi Pawn; but
    /// the Janggi Chariot is core, beside the Rook and the Dragon Horse (the user, 2026-12-20: "Why is Chariot (Janggi)
    /// showing up as cheap when it costs more and is more capable of Rook (Western)?"). The Tafl King and the Man are
    /// core, the Checkers King and the Swede cheap outliers (the user, 2026-12-18: "on further reflection actually I
    /// think it makes good sense given what they can and can't do in this game compared to the rest of their class");
    /// the Man at 4 (the user, 2026-12-23: "If we are keeping checks man at 4, it should stay core"). Shogi's own King,
    /// Rook and Bishop, mercenaries priced below the loyal pieces they move as
    /// (<see cref="BoardPrices.MercenaryShare"/>), so below the core leaders and heavies, are cheap outliers.
    /// </summary>
    public static readonly ImmutableHashSet<PieceKindId> Core =
    [
        GrandLegionsPieces.TaflKing, GrandLegionsPieces.WesternKing, GrandLegionsPieces.XiangqiGeneral,
        GrandLegionsPieces.Evangelist, GrandLegionsPieces.JanggiGeneral,
        GrandLegionsPieces.Camel, GrandLegionsPieces.Horse, GrandLegionsPieces.JanggiElephant,
        GrandLegionsPieces.DragonHorse, GrandLegionsPieces.Rook, GrandLegionsPieces.JanggiChariot,
        GrandLegionsPieces.JanggiGuard, GrandLegionsPieces.JanggiSoldier, GrandLegionsPieces.Courtier,
        GrandLegionsPieces.MakrukPawn, GrandLegionsPieces.XiangqiSoldier, GrandLegionsPieces.Man,
        GrandLegionsPieces.JanggiCannon, GrandLegionsPieces.Grasshopper,
    ];

    /// <summary>
    /// The pieces dearer and more powerful than their class's core, though far from its dearest (the user, 2026-12-20,
    /// class by class: "Queen, Manchu Chariot, Chancellor, and Dragon Bishop are expensive and powerful, but nowhere
    /// near as expensive and powerful as Amazon"; "Noble, Minister, and Pawn (Berolina) should be strong"; "Zebra and
    /// knight should be strong"; "Abbot, Dragon King, Missionary, Fairy General, and Apostle are exensive and powerful,
    /// but nowhere near as expensive and powerful as Prophet"; "let's go ahead and make Cannon (X) strong instead of
    /// 'core'"); the Witness (the user's issue #740: "possibly priced as a core (or maybe strong) infantry piece"; at
    /// 8, dearer than the core infantry's 3 to 4); the Draughts King, flying, at 72 dearer than the core leaders, and
    /// the Draughts Man, at 5 dearer than the core infantry (the user, 2026-12-23: "If draughts man is 5, it should be
    /// stong ... to keep pricing and tiers consistent"); the Turkish Man, at 8 on the board, by its price (Proposed,
    /// till measured in play); and the Western Pawn, at 8 beside the Witness and the Turkish Man (the user, 2026-12-23:
    /// "I would think they should both be strong"); and the Witness's kin, the Preacher, the Friar and the Herald
    /// (the user's report bf4f745c: "priced as strong pieces"), each dearer than its class's core; and the Pilgrim, at
    /// 8 beside the Knight it leaps as, a conversion gaining a piece where a capture only takes one (the user,
    /// 2026-12-26: "I think Pilgrim as core makes them too common ... make them 8 and change them to strong"; the tier
    /// following the price, as the user had it 2026-12-25).
    /// </summary>
    /// <remarks>
    /// A class's pieces are dealt in five tiers (<see cref="DealingTier"/>; the user, 2026-12-20: "the most expensive
    /// of these pieces should be showing up at around 5% ... the rest should be more common and should bite into that
    /// 80%"; "let's make that 45 / 25 / 25 / 5"; and then a fifth, for the "bargain basement", "only about 5%", taken
    /// from the cheap, Proposed): the core <see cref="TieredCoreShare"/> of its class's draws, <see cref="Strong"/>
    /// <see cref="StrongShare"/>, <see cref="Rare"/> <see cref="RareShare"/>, <see cref="Weak"/>
    /// <see cref="WeakShare"/>, the other outliers the rest; no outlier more often than a core piece of its class, what
    /// it would have past that going to the core (Proposed, agreed the same day, so that the Noble alone is not a third
    /// of the infantry).
    /// </remarks>
    public static readonly ImmutableHashSet<PieceKindId> Strong =
    [
        GrandLegionsPieces.Abbot, GrandLegionsPieces.DragonKing, GrandLegionsPieces.Missionary,
        GrandLegionsPieces.FairyGeneral, GrandLegionsPieces.Apostle, GrandLegionsPieces.DraughtsKing,
        GrandLegionsPieces.Queen, GrandLegionsPieces.ManchuChariot, GrandLegionsPieces.Chancellor,
        GrandLegionsPieces.DragonBishop,
        GrandLegionsPieces.Noble, GrandLegionsPieces.Minister, GrandLegionsPieces.BerolinaPawn,
        GrandLegionsPieces.WesternPawn,
        GrandLegionsPieces.DraughtsMan, GrandLegionsPieces.TurkishMan,
        GrandLegionsPieces.Zebra, GrandLegionsPieces.Knight, GrandLegionsPieces.Pilgrim,
        GrandLegionsPieces.XiangqiCannon,
        GrandLegionsPieces.Witness,
        GrandLegionsPieces.Preacher, GrandLegionsPieces.Friar, GrandLegionsPieces.Herald,
    ];

    /// <summary>
    /// The dearest and most powerful of each class, dealt seldom (the user, 2026-12-20: the Prophet, the Amazon,
    /// "Courier or Pawn (Western)"; "Knightrider should be rare"); and the Turkish King, at 90 (the user, 2026-12-23:
    /// "I expect it should be one of the most expensive leaders (probably rare)"; 2027-01-02: "terrifying how quickly
    /// it can move, how much it can take, how little can stop it").
    /// </summary>
    public static readonly ImmutableHashSet<PieceKindId> Rare =
    [
        GrandLegionsPieces.Prophet, GrandLegionsPieces.TurkishKing, GrandLegionsPieces.Amazon,
        GrandLegionsPieces.Courier, GrandLegionsPieces.Knightrider,
    ];

    /// <summary>
    /// The cheapest and least of each class, dealt seldom (the user, 2026-12-20: "to
    /// distinguish between merely inexpensive verse 'bargain basement'"; "Pawn (Shogi) and Advisor are both this 5th
    /// tier and should only be about 5%"; "Elephant (Xiangqi), Lance (Shogi), and Silver General also belongs in this
    /// tier").
    /// </summary>
    public static readonly ImmutableHashSet<PieceKindId> Weak =
    [
        GrandLegionsPieces.ShogiPawn, GrandLegionsPieces.XiangqiAdvisor, GrandLegionsPieces.XiangqiElephant,
        GrandLegionsPieces.Lance, GrandLegionsPieces.SilverGeneral,
    ];

    /// <summary>The share of its class's draws the core has.</summary>
    private const double TieredCoreShare = 0.45;

    /// <summary>The share of its class's draws its <see cref="Strong"/> pieces have.</summary>
    private const double StrongShare = 0.25;

    /// <summary>The share of its class's draws its <see cref="Rare"/> pieces have.</summary>
    private const double RareShare = 0.05;

    /// <summary>The share of its class's draws its <see cref="Weak"/> pieces have.</summary>
    private const double WeakShare = 0.05;

    /// <summary>The piece's tier in dealing.</summary>
    public static DealingTier TierOf(PieceKindId piece) =>
        Core.Contains(piece) ? DealingTier.Core
        : Strong.Contains(piece) ? DealingTier.Strong
        : Rare.Contains(piece) ? DealingTier.Rare
        : Weak.Contains(piece) ? DealingTier.Weak
        : DealingTier.Cheap;

    /// <summary>
    /// Whether the piece is core (<see cref="GrandPiece.IsCore"/>, as <see cref="BoardPrices.Catalogue"/> gives it):
    /// every piece dealt comes from that catalogue, the small board's marked from it too (<see cref="SmallBoards"/>);
    /// one of the bare catalogue, which says nothing, is no core piece.
    /// </summary>
    private static bool IsCore(GrandPiece piece) => piece.IsCore.GetValueOrDefault();

    /// <summary>
    /// What each army of the game may spend: the more of <see cref="TargetBudget"/> and <see cref="PuristBudget"/>.
    /// </summary>
    public static int BudgetOf([Required] QuickGame game) => Math.Max(TargetBudget(game), PuristBudget(game));

    /// <summary>
    /// How many pieces an army aims at (E2): <see cref="OccupiedPercent"/> of its kingdom, rounded up.
    /// </summary>
    public static int AimOf([Required] QuickGame game) => ((game.Cells * OccupiedPercent) + 99) / 100;

    /// <summary>
    /// How many of each class an army of <paramref name="count"/> pieces aims at (<see cref="Proportioned"/>). For an
    /// army of a family's pieces, which may lack whole classes (<see cref="OfFamily"/>), only the classes
    /// <paramref name="present"/>: what the others would have had shared evenly among the classes present but the
    /// leaders, the heavies first, then the cavalry, the artillery and the infantry (#781); among the leaders, if it
    /// has nothing else, as an Othello army of Evangelists (Proposed, 2026-11-20: so that its army fills its kingdom as
    /// another would, the budget allowing; a Checkers army, its Kings and a host of Men).
    /// </summary>
    public static ImmutableDictionary<PieceClass, int> TargetOf(
        int count,
        ImmutableHashSet<PieceClass>? present = null
    ) =>
        present is null ? Proportioned(count) : Shared(Proportioned(count), present);

    /// <summary>
    /// <paramref name="target"/>, the classes not <paramref name="present"/> none, what they had shared as
    /// <see cref="TargetOf"/> tells.
    /// </summary>
    private static ImmutableDictionary<PieceClass, int> Shared(
        ImmutableDictionary<PieceClass, int> target,
        ImmutableHashSet<PieceClass> present
    )
    {
        // in the trio's order, the heavies first (#781), then the infantry
        ImmutableList<PieceClass> others =
        [
            .. Trio.Append(Infantry).Where(present.Contains),
        ];
        ImmutableList<PieceClass> takers = others.IsEmpty ? [Leader] : others;
        int spare = target.Where(each => !present.Contains(each.Key)).Sum(each => each.Value);
        return target.ToImmutableDictionary(
            each => each.Key,
            each => (present.Contains(each.Key), takers.IndexOf(each.Key)) switch
            {
                (false, _) => 0,
                (_, < 0) => each.Value,
                var (_, at) => each.Value + (spare / takers.Count) + (at < spare % takers.Count ? 1 : 0),
            }
        );
    }

    /// <summary>
    /// How many of each class an army of <paramref name="count"/> pieces aims at, by the user's formula (issue 668):
    /// leaders, a twentieth, rounded, but at least one; infantry, half, rounded; of the rest, a third each to heavies,
    /// cavalry and artillery, what does not divide by three to the heavies first, then the cavalry, so that the heavies
    /// are never fewer than either (the user, 2026-12-23, #781: "Dividing evenly between heavies, cavalry, and
    /// artillary should mean that heavies come up as often as cavalry or artillary ... To the extent they aren't
    /// actually equal, err on the side of heavy being the most common of the 3"). Halves round up.
    /// </summary>
    private static ImmutableDictionary<PieceClass, int> Proportioned(int count)
    {
        int leaders = Math.Max(1, Rounded(count / (double)PiecesPerLeader));
        int infantry = Rounded(count / 2.0);
        int rest = Math.Max(0, count - leaders - infantry);
        return ImmutableDictionary.CreateRange([
            KeyValuePair.Create(Leader, leaders),
            KeyValuePair.Create(Heavy, (rest + 2) / Trio.Count),
            KeyValuePair.Create(Artillery, rest / Trio.Count),
            KeyValuePair.Create(Cavalry, (rest + 1) / Trio.Count),
            KeyValuePair.Create(Infantry, infantry),
        ]);
    }

    private static int Rounded(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>
    /// What the composition an army aims at (<see cref="TargetOf"/>, of <see cref="AimOf"/> pieces) costs, each piece
    /// at the average price of its class's core pieces (<see cref="CoreAverage"/>; with no rivers, nor pieces a
    /// palace holds), to the nearest point, and nothing more (the user's issue 668: "remove the existing additional 10%
    /// budget allowance"). The heavies, cavalry and artillery, which each army shares out among those classes at
    /// random (<see cref="Weighed"/>), as many of each as a third of them makes; any that do not divide by three at the
    /// dearest of those classes, so that an army dealt a heavy for one can pay for a core heavy (the measure of
    /// 2026-12-16: priced at the three's average, a small army's heavy was all but always a Lance or a Bishop); and its
    /// first leader at its core's dearest, so that whichever is drawn, the rest of a small army is paid for as averaged
    /// (a Tafl King of 74 left a small army's heavy no Chancellor).
    /// </summary>
    public static int TargetBudget([Required] QuickGame game)
    {
        ImmutableList<GrandPiece> eligible =
            Dealable(game with { Rivers = Rivers.None, HasPalacePieces = false, HasEdgePalaces = false });
        ImmutableDictionary<PieceClass, int> target = TargetOf(AimOf(game));
        double[] trio = [.. Trio.Select(each => CoreAverage(eligible, each)).OrderDescending()];
        int others = Trio.Sum(each => target[each]);
        int wholeTrios = others / Trio.Count; // a piece of each of the three per whole trio; the rest priced apart
        double leader = eligible.Where(piece => piece.Class == Leader && IsCore(piece))
            .Select(piece => (double)piece.Value)
            .DefaultIfEmpty(CoreAverage(eligible, Leader))
            .Max();
        return Rounded(
            leader
                + ((target[Leader] - 1) * CoreAverage(eligible, Leader))
                + (target[Infantry] * CoreAverage(eligible, Infantry))
                + (wholeTrios * trio.Sum())
                + trio.Take(others % Trio.Count).Sum()
        );
    }

    /// <summary>
    /// The most starting points recommended for a diverse army (issue 675): what the budget recommended
    /// (<see cref="BudgetOf"/>) has past what a mixed army aims at (<see cref="TargetBudget"/>), and the few points an
    /// army may be left (<see cref="FewLeft"/>) more, for good measure; so that a mixed army keeps that much as score
    /// once its kingdom is full, rather than raise its pieces to the dear (the user, 2026-12-18: "Any leftover in mixed
    /// armies would be kept as score up to the gap between the two prices ... which should default to a compatible
    /// value (perhaps with a little margin for error)"). A tenth of the gap was too little: an army whose kingdom is
    /// full of kinds it may not trade up, and whose draws came cheap, kept a few points past it.
    /// </summary>
    public static int StartingPointsOf([Required] QuickGame game)
    {
        int gap = Math.Max(0, BudgetOf(game) - TargetBudget(game));
        return gap + FewLeft;
    }

    /// <summary>
    /// What the dearest-needing family's army costs at its least (<see cref="PuristCost"/>), of every family's but
    /// those with nothing but leaders and those set aside (<see cref="SetAside"/>);
    /// with no rivers, nor pieces a palace holds, as <see cref="TargetBudget"/>.
    /// </summary>
    public static int PuristBudget([Required] QuickGame game)
    {
        QuickGame plain = game with { Rivers = Rivers.None, HasPalacePieces = false, HasEdgePalaces = false };
        return Enum.GetValues<Tradition>()
            .Where(family => !SetAside.Contains(family))
            .Select(family => PuristCost(plain, family.ToString()))
            .OfType<int>()
            .DefaultIfEmpty()
            .Max();
    }

    /// <summary>
    /// The families whose armies the budget recommended need not pay for (<see cref="PuristBudget"/>): Fairy's, no
    /// one game's fixed army, its dearest pieces dear (the user, 2026-12-18: "As long as the army is diverse and all
    /// the pieces show up at least 1% of the time, it is enough"), which had set the small and medium boards'; and
    /// Othello's (2026-12-18, of each family's least army: "except Desdemonia who may have budget problems"), whose
    /// pieces are ours too, the Witness's kin among them (the user, 2026-12-25: "I don't think Othello
    /// should be driving prices. Like the Fairy Chess, there is no tradition to uphold").
    /// </summary>
    private static readonly ImmutableHashSet<Tradition> SetAside = [Tradition.Fairy, Tradition.Othello];

    /// <summary>
    /// What an army of <paramref name="family"/>'s pieces costs at its least, as the user set it (2026-12-18: each
    /// family bot "should be able to start with at least one of each of their pieces, except the leaders, in the large
    /// game", in "a reasonable distribution", and on a smaller board have any of them): its aim's leaders
    /// (<see cref="TargetOf"/>, the shares of the classes it lacks shared among those it has, at least one of each it
    /// has), each at its family's cheapest; if
    /// its kingdom holds one of each of its other pieces
    /// with its aim's share of each class besides (<see cref="IsWhole"/>), one of each, the rest of each class's share
    /// at the class's cheapest; else, in each class, one of each if its share holds them all, or its dearest if not,
    /// the rest at the class's cheapest. None, for a family with nothing but leaders, or no pieces at all.
    /// </summary>
    public static int? PuristCost([Required] QuickGame game, [Required] string family)
    {
        ImmutableList<GrandPiece> ofFamily = Led(DealableOf(game, family), Dealable(game));
        ImmutableHashSet<PieceClass> present = [.. ofFamily.Select(piece => piece.Class)];
        if (present.All(each => each == Leader))
        {
            return null;
        }

        // the shares the dealer aims at, those of the classes the family lacks shared among those it has, so that its
        // kingdom is filled to the 80% (the user, 2026-12-18: "A minimum of one of each piece, yes... but it should
        // still have at least 80% of its kingdom full"; a Tafl army its King and a kingdom of Swedes); and a slot for
        // each class it has, as the dealer gives it (Pinned)
        ImmutableDictionary<PieceClass, int> aim = TargetOf(AimOf(game), present)
            .Where(each => present.Contains(each.Key))
            .ToImmutableDictionary(each => each.Key, each => each.Key == Leader ? each.Value : Math.Max(1, each.Value));
        bool isWhole = IsWhole(game, ofFamily, aim);
        return (aim[Leader] * CheapestOf(ofFamily, Leader)!.Value)
            + present.Where(each => each != Leader).Sum(pieceClass =>
            {
                ImmutableList<int> prices =
                    [.. ofFamily.Where(piece => piece.Class == pieceClass).Select(piece => piece.Value).Order()];
                ImmutableList<int> held = isWhole || prices.Count <= aim[pieceClass] ? prices : [prices[^1]];
                return held.Sum() + (Math.Max(0, aim[pieceClass] - held.Count) * prices[0]);
            });
    }

    /// <summary>
    /// Whether the kingdom holds one of each of <paramref name="ofFamily"/>'s pieces but its leaders, with
    /// <paramref name="aim"/>'s share of each class besides, as many more as a class has more kinds than its share.
    /// </summary>
    private static bool IsWhole(
        QuickGame game,
        ImmutableList<GrandPiece> ofFamily,
        ImmutableDictionary<PieceClass, int> aim
    ) =>
        Classes.Sum(each => SlotsOf(each, ofFamily, aim)) <= game.Cells;

    /// <summary>
    /// The slots a class needs for one of each of the family's pieces in it, or the aim's, if more; the leaders, the
    /// aim's alone.
    /// </summary>
    private static int SlotsOf(
        PieceClass pieceClass,
        ImmutableList<GrandPiece> ofFamily,
        ImmutableDictionary<PieceClass, int> aim
    ) =>
        pieceClass == Leader
            ? aim.GetValueOrDefault(Leader)
            : Math.Max(aim.GetValueOrDefault(pieceClass), ofFamily.Count(piece => piece.Class == pieceClass));

    /// <summary>
    /// What a piece drawn of the class among <paramref name="eligible"/> costs on average, each tier at its share
    /// (<see cref="TierWeights"/>): the core is under half the draws, and its price alone would not pay for the strong
    /// pieces drawn a quarter of the time. A class with no core piece among them is all one group, as
    /// <see cref="Weighted"/> draws it, its average that of all its pieces.
    /// </summary>
    private static double CoreAverage(ImmutableList<GrandPiece> eligible, PieceClass pieceClass)
    {
        ImmutableList<GrandPiece> ofClass = [.. eligible.Where(piece => piece.Class == pieceClass)];
        bool hasCore = ofClass.Any(IsCore);
        ImmutableList<IGrouping<Group, GrandPiece>> groups = [.. ofClass.GroupBy(piece => GroupOf(piece, hasCore))];
        ImmutableDictionary<Group, double> weights = TierWeights(groups, hasFloor: true);
        return groups.Sum(group => weights[group.Key] * group.Average(piece => piece.Value))
            / groups.Sum(group => weights[group.Key]);
    }

    private static readonly ImmutableList<PieceClass> Classes = [Leader, Heavy, Artillery, Cavalry, Infantry];

    /// <summary>The classes an army's pieces but its leaders and infantry are shared among evenly.</summary>
    private static readonly ImmutableList<PieceClass> Trio = [Heavy, Cavalry, Artillery];

    /// <summary>
    /// The pieces a quick army may have: any not confined to a palace, though one may have powers along palace lines
    /// (Stated); those confined to one too, if the game's armies may hold them
    /// (<see cref="QuickGame.HasPalacePieces"/>, Stated 2026-11-13) and its kingdoms have room for a palace, or for one
    /// partly outside, if it may stand so (<see cref="QuickGame.HasEdgePalaces"/>); and any a river holds only if the
    /// game has rivers. Each at its price, the same on every board (<see cref="BoardPrices"/>).
    /// </summary>
    public static ImmutableList<GrandPiece> Eligible([Required] QuickGame game)
    {
        bool palaced = game.HasPalacePieces && !Centres(game).IsEmpty;
        return
        [
            .. BoardPrices.Catalogue().Where(piece =>
                piece.Restrictions.All(restriction => restriction.Terrain switch
                {
                    Terrain.Palace => !restriction.IsConfining || palaced,
                    // a piece the river only hinders plays where there is none (the user, 2026-11-28: "Every piece
                    // should be eligible"); one the river holds, only where there is one
                    Terrain.River => !restriction.IsConfining || game.Rivers != Rivers.None,
                    _ => true,
                })
            ),
        ];
    }

    /// <summary>
    /// The pieces the program deals a quick army, or fills one with at random: <see cref="Eligible"/>, but on a small
    /// board none the designer would not have dealt there (<see cref="SmallBoards.Dealable"/>).
    /// </summary>
    public static ImmutableList<GrandPiece> Dealable([Required] QuickGame game) =>
        SmallBoards.Dealable(game, Eligible(game));

    /// <summary>
    /// Every seat's army, as <paramref name="seed"/> deals them, seat by seat; or, if <paramref name="areAlike"/>
    /// (Stated: only if the game's creator asks), the first seat's for every seat, laid out alike, each in its own
    /// kingdom. Each army spends <paramref name="budget"/>, if the game's creator set one (Stated 2026-11-19: "I still
    /// can't set the points to spend without manually drafting the armies"); else <see cref="BudgetOf"/>. A seat
    /// <paramref name="families"/> names a family for (a bot's, which plays that game's pieces) is dealt that family's
    /// pieces only (<see cref="OfFamily"/>; the user's report of 2026-11-20: Naresuan dealt an army of every game's
    /// pieces); but not if the armies are alike, which no bot's family overrides (the user's word of 2026-11-20). Each
    /// keeps back what <paramref name="reserves"/> says for its seat from dearer pieces (<see cref="Pick"/>).
    /// </summary>
    public static ImmutableList<Placement> Dealt(
        [Required] QuickGame game,
        int seed,
        bool areAlike = false,
        int? budget = null,
        ImmutableList<string?>? families = null,
        ImmutableList<int>? reserves = null
    )
    {
        game = game with { Budget = budget ?? BudgetOf(game) };
        Random random = new(seed);
        ImmutableList<ArmySquare> palaces = PalacesDealt(game, seed, areAlike);
        ImmutableList<ImmutableList<ArmyPiece>> armies =
        [
            .. Enumerable.Range(0, Pinwheel.SeatCount).Select(seat =>
                Layout(
                    game,
                    Pick(
                        game,
                        random,
                        areAlike ? null : families?.ElementAtOrDefault(seat),
                        reserves?.ElementAtOrDefault(seat) ?? 0
                    ),
                    random,
                    palaces.IsEmpty ? null : PalaceSquares.Window(palaces[seat]),
                    areAlike ? null : families?.ElementAtOrDefault(seat)
                )
            ),
        ];
        return Pinwheel.EachOwn(game.Width, game.Height, areAlike ? [.. armies.Select(_ => armies[0])] : armies);
    }

    /// <summary>
    /// The centre of each seat's palace, in seat order, as seat 0 sees its kingdom, as <paramref name="seed"/> deals
    /// them: any square of the kingdom a palace may stand about, at random, the first seat's for every seat if
    /// <paramref name="areAlike"/>; none, in a game dealt no palaces, or whose kingdom has no room for one. Drawn apart
    /// from the armies, so that the rules find the same palaces the armies were laid out in (the user's words of
    /// 2026-11-19: in a kingdom wide or deep enough, a palace need not stand against any edge of the board; the palace
    /// first, then the throne in it).
    /// </summary>
    public static ImmutableList<ArmySquare> PalacesDealt([Required] QuickGame game, int seed, bool areAlike)
    {
        if (!game.HasPalaces)
        {
            return [];
        }

        Random random = new(~seed);
        ImmutableList<ArmySquare> centres = Centres(game);
        if (centres.IsEmpty)
        {
            return []; // a kingdom too small for any palace (a 4 × 2's, without edge palaces) is dealt none
        }

        ImmutableList<ArmySquare> drawn =
            [.. Enumerable.Range(0, Pinwheel.SeatCount).Select(_ => centres[random.Next(centres.Count)])];
        return areAlike ? [.. drawn.Select(_ => drawn[0])] : drawn;
    }

    /// <summary>
    /// An army for <paramref name="game"/>, of <paramref name="family"/>'s pieces if one is named, keeping
    /// <paramref name="reserve"/> of what its pieces leave from dearer pieces, to start as its score (issue 675);
    /// nothing, if it is <see cref="Stronger"/>.
    /// </summary>
    public static ImmutableList<GrandPiece> Pick(
        [Required] QuickGame game,
        [Required] Random random,
        string? family = null,
        int reserve = 0
    ) =>
        Weighed(game, random, family, kept: Math.Max(0, reserve), isStronger: reserve == Stronger);

    /// <summary>
    /// An army dealt by weight (the user's issue 668). First its aim
    /// (<see cref="TargetOf"/> of <see cref="AimOf"/>): its leaders, its heavies, cavalry and artillery a round of the
    /// three at a time, the heavy first, then its infantry, each piece drawn by <see cref="Weighted"/> for no more than
    /// the budget leaves once the pieces still to come are paid for at their classes' cheapest; a leader, if none
    /// fits, its class's cheapest. Then, while its kingdom has a square free, a piece of the class
    /// <see cref="Added"/> says; till none fits. What is left goes to lifts, which a purist's army never buys; only if
    /// its kingdom is full, what they cannot take, to dearer pieces (<see cref="Upgraded"/>, which keeps the army's
    /// balance), no class below the least the army was dealt; <paramref name="kept"/> kept from both, to start as its
    /// score. A family's army has some of its slots set aside for pieces of its own (<see cref="Pinned"/>), each dealt
    /// that piece if it fits, the slots before keeping its price for it, and its pieces drawn evenly, none of its
    /// game's set apart as core or outlier (report 3b02ce43, 2026-12-18); no piece is raised unless another of its kind
    /// stays, unless the army <paramref name="isStronger"/>.
    /// </summary>
    private static ImmutableList<GrandPiece> Weighed(
        QuickGame game,
        Random random,
        string? family,
        int kept,
        bool isStronger = false
    )
    {
        ImmutableList<GrandPiece> ofFamily = Led(DealableOf(game, family), Dealable(game));
        ImmutableHashSet<PieceClass>? present = family is null ? null : [.. ofFamily.Select(piece => piece.Class)];
        ImmutableDictionary<PieceClass, int> aim = TargetOf(AimOf(game), present);
        // the heavies, cavalry and artillery as the aim has them, what does not divide by three to the heavies first
        // (the user, 2026-12-23, #781: "err on the side of heavy being the most common of the 3"); drawn a round of the
        // three at a time, the heavy first, so that a tight budget squeezes the cheaper classes, not the heavies (a
        // mixed army, its heavies drawn in a random order, had 2.5 heavies to 3 artillery on the large board)
        // and the one left once each has its third and the heavies theirs, to the cavalry or the artillery alike ("Okay
        // if _sometimes_ there is more artillary"), so that a small army's artillery is not always none
        bool isArtilleryAhead = ofFamily.Any(piece => piece.Class == Artillery) && random.Next(2) == 0;
        aim = AheadOf(aim, isArtilleryAhead);

        PieceClass[] others =
        [
            .. Trio.Where(each => ofFamily.Any(piece => piece.Class == each))
                .SelectMany(each => Enumerable.Range(0, aim[each]).Select(round => (Class: each, Round: round)))
                .OrderBy(each => each.Round)
                .ThenBy(each => Trio.IndexOf(each.Class))
                .Select(each => each.Class),
        ];
        // the infantry last, where any squeeze on what is left falls on the class whose core prices differ least (4 or
        // 5), not on the heavies' (14 to 22)
        ImmutableList<PieceClass> classes =
        [
            .. Enumerable.Repeat(Leader, aim[Leader]),
            .. others,
            .. Enumerable.Repeat(Infantry, aim[Infantry]),
        ];
        ImmutableList<(PieceClass Class, GrandPiece? Pin)> slots = family is not null
            ? Pinned(game, ofFamily, classes, random)
            : [.. classes.Select(each => (each, (GrandPiece?)null))];
        // a family's army whose aim the budget cannot pay for at its least gives up its last cavalry or artillery for
        // infantry, so that it fills its 80% (the user, 2026-12-18: "it should still have at least 80% of its kingdom
        // full"), the heavies kept ("err on the side of heavy"): an Othello army, its Herald artillery at 16 since
        // 2026-12-27, fell a Witness short
        while (family is not null
               && ofFamily.Any(piece => piece.Class == Infantry)
               && slots.Sum(each => each.Pin?.Value ?? Reserved(ofFamily, each.Class)) > game.Budget
               && SpareOf(slots) is var last and >= 0)
        {
            slots = slots.SetItem(last, (Infantry, null));
        }

        int room = RoomOf(game);
        bool isEven = family is not null;
        bool hasFloor = family is null;
        ImmutableList<GrandPiece> army = [];
        for (int at = 0; at < slots.Count; at++)
        {
            ImmutableList<GrandPiece> fitting = Fitting(ofFamily, army, room);
            int reserve = slots.Skip(at + 1)
                .Sum(each => each.Pin is { } pin && Fits(fitting, pin) ? pin.Value : Reserved(fitting, each.Class));
            int most = game.Budget - army.Sum(piece => piece.Value) - reserve;
            (PieceClass pieceClass, GrandPiece? pinned) = slots[at];
            // the piece set aside, if it fits the kingdom and what the budget leaves; else one drawn
            GrandPiece? drawn = fitting.FirstOrDefault(each => each.Id == pinned?.Id && each.Value <= most)
                ?? Weighted(fitting, ofFamily, pieceClass, most, army, random, isEven, hasFloor)
                ?? (pieceClass == Leader && army.All(piece => piece.Class != Leader)
                    ? CheapestOf(fitting, Leader)
                    : null);
            army = drawn is null ? army : army.Add(drawn);
        }

        while (army.Count < game.Cells
               && Added(game, ofFamily, army, room, present, random, isArtilleryAhead) is { } added)
        {
            army = army.Add(added);
        }

        // a piece raised only once the kingdom is full (issue 668: "Only after the kingdom is full, spend remaining
        // budget on upgrades and lifts"), and only with what its lifts cannot take: what is left goes to them first,
        // or starts as score, rather than turn the cheaper core pieces into the dearer ("Do not automatically replace
        // inexpensive pieces ... simply because money remains")
        int lifts = family is null ? LiftsOf([.. army]) : 0;
        // no class raised away below what the filled army has of it, its surplus past the aim shared among the classes
        // as the aim is (the user, 2026-12-04: the rest even among heavies, cavalry and artillery, "the surplus is
        // divided the same way"; 2026-12-12, balance wins over spending; 2026-12-23: "The dealing needs to be balanced
        // in terms of class pieces, tiers, and individual pieces"): a purist dealt 5 Chariots, 2 Cannons, a Horse and
        // an Elephant, its third cavalry and ninth infantry raised into Chariots, had been held only to its aim's 2-2-2
        ImmutableDictionary<PieceClass, int> least = CountsOf(army);
        return army.Count < game.Cells ? army : Upgraded(
            game.Budget - lifts - kept,
            ofFamily,
            army,
            random,
            TargetOf(army.Count, present),
            IsAboveRecommended(game),
            hasLifts: false, // what the lifts can take is kept from the budget already
            least: least,
            keepsKinds: !isStronger
        );
    }

    /// <summary>
    /// The slots of an army of one family's pieces (<paramref name="ofFamily"/>), as <paramref name="classes"/> are,
    /// some set aside for a piece of its own (the user, 2026-12-18: each family
    /// bot "should be able to start with at least one of each of their pieces, except the leaders, in the large game";
    /// on a smaller board, have any of them): if its kingdom holds one of each but its leaders, with its share of each
    /// class besides (<see cref="IsWhole"/>), one slot for each, more of a class than its share if it has more kinds;
    /// else, in each class, as many of its kinds as it has slots, drawn at random. Not its leaders, of which a family
    /// may have more than its army has room for (the user: Shogi's, "just not that it has one of each leader").
    /// </summary>
    private static ImmutableList<(PieceClass Class, GrandPiece? Pin)> Pinned(
        QuickGame game,
        ImmutableList<GrandPiece> ofFamily,
        ImmutableList<PieceClass> classes,
        Random random
    )
    {
        List<PieceClass> all = [.. classes];
        // a slot for each class the family has and the aim gave none, while the kingdom has room, so that a small
        // Western army has its heavy and its Knight (the user: "It always need to have at least one heavy")
        PieceClass[] lacking =
        [
            .. Classes.Where(each =>
                each != Leader && !all.Contains(each) && ofFamily.Any(piece => piece.Class == each)
            ),
        ];
        random.Shuffle(lacking);
        foreach (PieceClass pieceClass in lacking.Take(Math.Max(0, game.Cells - all.Count)))
        {
            all.Insert(BeforeInfantry(all), pieceClass);
        }

        ImmutableDictionary<PieceClass, int> counts =
            all.GroupBy(each => each).ToImmutableDictionary(each => each.Key, each => each.Count());
        Dictionary<PieceClass, Queue<GrandPiece>> pins = ofFamily
            .Where(piece => piece.Class != Leader)
            .GroupBy(piece => piece.Class)
            .ToDictionary(each => each.Key, each => new Queue<GrandPiece>(Shuffled(each, random)));
        List<(PieceClass Class, GrandPiece? Pin)> slots =
        [
            .. all.Select(each => (each, pins.TryGetValue(each, out Queue<GrandPiece>? kinds)
                && kinds.TryDequeue(out GrandPiece? pin) ? pin : null)),
        ];
        if (IsWhole(game, ofFamily, counts))
        {
            // the kinds a class has more of than slots, each a slot of its own, ordered with the others below
            slots.AddRange(pins.SelectMany(each => each.Value.Select(pin => (each.Key, (GrandPiece?)pin))));
        }

        // the leaders, then the slots set aside, so that the budget pays for those before the others, whose draws come
        // short first if it is tight (a Western army's Queen, drawn after its Knights, was left no room); then the
        // others, the infantry last
        return [.. slots.OrderBy(SlotOrder)];

        static int SlotOrder((PieceClass Class, GrandPiece? Pin) slot) =>
            slot.Class == Leader ? 0
            : slot.Pin is not null ? 1
            : slot.Class == Infantry ? 3
            : 2;

        static int BeforeInfantry(List<PieceClass> slots) =>
            slots.IndexOf(Infantry) is var at && at >= 0 ? at : slots.Count;
    }

    /// <summary>Whether <paramref name="piece"/> is among <paramref name="fitting"/>.</summary>
    private static bool Fits(ImmutableList<GrandPiece> fitting, GrandPiece piece) =>
        fitting.Any(each => each.Id == piece.Id);

    /// <summary>
    /// The last of <paramref name="slots"/> for a cavalry or artillery piece whose class has another slot; -1, if none.
    /// </summary>
    private static int SpareOf(ImmutableList<(PieceClass Class, GrandPiece? Pin)> slots) =>
        slots.FindLastIndex(slot =>
            slot.Class is Cavalry or Artillery && slots.Count(other => other.Class == slot.Class) > 1
        );

    /// <summary>
    /// What a piece of the class still to come is kept for: the cheapest of <paramref name="fitting"/> no palace holds,
    /// as the palace may be full by then (an Advisor of 2 kept for, and a Soldier of 4 dealt, left a huge army short of
    /// its aim); the cheapest that fits, if a palace holds them all; 0, if none does.
    /// </summary>
    private static int Reserved(ImmutableList<GrandPiece> fitting, PieceClass pieceClass)
    {
        IEnumerable<int> prices = fitting.Where(piece => piece.Class == pieceClass).Select(piece => piece.Value);
        int cheapest = prices.DefaultIfEmpty().Min();
        return fitting
            .Where(piece => piece.Class == pieceClass && !PalaceConfinement.Confined.Contains(piece.Id))
            .Select(piece => piece.Value)
            .DefaultIfEmpty(cheapest)
            .Min();
    }

    /// <summary>
    /// Where a class comes in what an army past its aim adds (<see cref="Added"/>): a leader it is short of first; the
    /// heavies, cavalry or artillery it has fewest of next; then the infantry; then one of those three it has more of,
    /// <paramref name="isAhead"/>, which tips them only when nothing else fits (the user, 2026-12-17: "For the other
    /// 20%, armies can have more of any class to fill the excess space and spend down the budget"); a leader more last.
    /// </summary>
    private static int PastAimRank(PieceClass pieceClass, int shortBy, bool isAhead) =>
        pieceClass == Leader && shortBy > 0 ? 0
        : pieceClass == Leader ? 4
        : pieceClass == Infantry ? 2
        : isAhead ? 3
        : 1;

    /// <summary>
    /// <paramref name="aim"/>, but with the one piece the cavalry has over the artillery, where it has one, the
    /// artillery's instead, if <paramref name="isArtilleryAhead"/>: so that, the heavies having the first of what does
    /// not divide by three, the next falls to the cavalry or the artillery alike, an army drawing which once for all
    /// its pieces (the user, 2026-12-23, #781: "Okay if _sometimes_ there is more artillary").
    /// </summary>
    private static ImmutableDictionary<PieceClass, int> AheadOf(
        ImmutableDictionary<PieceClass, int> aim,
        bool isArtilleryAhead
    ) =>
        isArtilleryAhead && aim[Cavalry] > aim[Artillery]
            ? aim.SetItem(Cavalry, aim[Artillery]).SetItem(Artillery, aim[Cavalry])
            : aim;

    /// <summary>
    /// The piece added to <paramref name="army"/> while its kingdom has a square free, the first class of which a piece
    /// fits what the budget leaves (<see cref="Weighted"/>), of any group; none, if none does. Short of its aim
    /// (<see cref="AimOf"/>), of the classes it has fewer of than its share of one more piece (<see cref="TargetOf"/>),
    /// the furthest short first, any tie at random; then any other. Past it, into the rest of its kingdom (the user,
    /// 2026-12-23, #781: "Fill-up should aim first to fill 80% and then if there is leftover budget, use it to fill
    /// the other 20% ... first fill this 20% with heavies, cavalry, and artillary and then only more infantry if those
    /// can't be afforded (also remembering the minimum of 1 leader per 20 pieces)"): a leader, if one more piece needs
    /// one; else the heavies, cavalry or artillery it has fewest of, a tie to the heavies, then to the one of the two
    /// that <paramref name="isArtilleryAhead"/> says; then infantry (<see cref="PastAimRank"/>).
    /// </summary>
    private static GrandPiece? Added(
        QuickGame game,
        ImmutableList<GrandPiece> ofFamily,
        ImmutableList<GrandPiece> army,
        int room,
        ImmutableHashSet<PieceClass>? present,
        Random random,
        bool isArtilleryAhead
    )
    {
        ImmutableDictionary<PieceClass, int> next = AheadOf(TargetOf(army.Count + 1, present), isArtilleryAhead);
        ImmutableList<GrandPiece> fitting = Fitting(ofFamily, army, room);
        int left = game.Budget - army.Sum(piece => piece.Value);
        PieceClass[] shuffled = [.. Classes];
        random.Shuffle(shuffled);
        bool isPastAim = army.Count >= AimOf(game);
        PieceClass second = isArtilleryAhead ? Artillery : Cavalry;
        int fewest = Trio.Where(each => ofFamily.Any(piece => piece.Class == each))
            .Select(each => army.Count(piece => piece.Class == each))
            .DefaultIfEmpty()
            .Min();
        return shuffled
            .Select(pieceClass => (
                Class: pieceClass,
                Short: next[pieceClass] - army.Count(piece => piece.Class == pieceClass),
                Has: army.Count(piece => piece.Class == pieceClass)
            ))
            .OrderBy(each => !isPastAim ? -each.Short : PastAimRank(each.Class, each.Short, each.Has > fewest))
            .ThenBy(each => !isPastAim ? 0 : each.Class == Heavy ? 0 : each.Class == second ? 1 : 2)
            .Select(each => Weighted(
                fitting,
                ofFamily,
                each.Class,
                left,
                army,
                random,
                isEven: present is not null,
                hasFloor: present is null
            ))
            .FirstOrDefault(piece => piece is not null);
    }

    /// <summary>
    /// A piece of the class among <paramref name="fitting"/> costing no more than <paramref name="most"/>, drawn by
    /// weight (the user's issue 668, and the tiers of 2026-12-20, neither disappearing): first its group, core or tier
    /// (<see cref="GroupOf"/>), by its share among the class's groups, whatever their pieces cost, so that what the
    /// budget leaves does not tilt the draw to the cheap; then a piece of the group, evenly, each the less likely the
    /// more of it <paramref name="army"/> holds already, so that no few pieces fill an army. If no piece of the group
    /// drawn fits, one of another group that does, drawn as the groups are. None, if none fits. If
    /// <paramref name="isEven"/>, the class's pieces are all one group, as a class with no core piece's are. If
    /// <paramref name="hasFloor"/>, no group's share is less than <see cref="FloorShare"/> for each of its pieces.
    /// </summary>
    private static GrandPiece? Weighted(
        ImmutableList<GrandPiece> fitting,
        ImmutableList<GrandPiece> ofFamily,
        PieceClass pieceClass,
        int most,
        ImmutableList<GrandPiece> army,
        Random random,
        bool isEven,
        bool hasFloor
    )
    {
        bool hasCore = !isEven && ofFamily.Any(piece => piece.Class == pieceClass && IsCore(piece));
        ImmutableList<IGrouping<Group, GrandPiece>> fits =
            Grouped(fitting.Where(piece => piece.Class == pieceClass && piece.Value <= most));
        if (fits.IsEmpty)
        {
            return null;
        }

        ImmutableList<IGrouping<Group, GrandPiece>> ofClass =
            Grouped(fitting.Where(piece => piece.Class == pieceClass));
        ImmutableDictionary<Group, double> weights = TierWeights(ofClass, hasFloor);
        Group drawn = PickedBy(ofClass, Share, random).Key;
        IGrouping<Group, GrandPiece> group =
            fits.FirstOrDefault(each => each.Key == drawn) ?? PickedBy(fits, Share, random);
        return PickedBy([.. group], piece => 1.0 / (1 + army.Count(held => held.Id == piece.Id)), random);

        ImmutableList<IGrouping<Group, GrandPiece>> Grouped(IEnumerable<GrandPiece> pieces) =>
            [.. pieces.GroupBy(piece => GroupOf(piece, hasCore))];

        double Share(IGrouping<Group, GrandPiece> pieces) => weights[pieces.Key];
    }

    /// <summary>
    /// What share of a class's draws each of its <paramref name="groups"/> has (<see cref="ShareOf"/>): if
    /// <paramref name="hasFloor"/>, none less than <see cref="FloorShare"/> for each of its pieces; and no outlier
    /// tier's pieces each more than each core piece, the core taking what they would have past that, so that a tier of
    /// one piece, as the Noble's would be, is not a quarter of its class.
    /// </summary>
    internal static ImmutableDictionary<Group, double> TierWeights(
        ImmutableList<IGrouping<Group, GrandPiece>> groups,
        bool hasFloor
    )
    {
        Dictionary<Group, double> weights = groups.ToDictionary(
            group => group.Key,
            group => hasFloor ? Math.Max(ShareOf(group.Key), FloorShare * group.Count()) : ShareOf(group.Key)
        );
        Dictionary<Group, int> counts = groups.ToDictionary(group => group.Key, group => group.Count());
        // the core, which every class has (a class with no core piece to be dealt all core: GroupOf), and the tiers
        // capped share alike, piece by piece, what they have together
        HashSet<Group> capped = [Group.Core];
        while (true)
        {
            double each = capped.Sum(key => weights[key]) / capped.Sum(key => counts[key]);
            Group[] over = [.. weights.Keys.Where(key => !capped.Contains(key) && weights[key] / counts[key] > each)];
            if (over.Length == 0)
            {
                return weights.ToImmutableDictionary(
                    pair => pair.Key,
                    pair => capped.Contains(pair.Key) ? each * counts[pair.Key] : pair.Value
                );
            }

            capped.UnionWith(over);
        }
    }

    /// <summary>
    /// One of <paramref name="choices"/>, each as likely as its <paramref name="weight"/> against theirs together.
    /// </summary>
    private static T PickedBy<T>(ImmutableList<T> choices, Func<T, double> weight, Random random)
    {
        double roll = random.NextDouble() * choices.Sum(weight);
        int at = 0;
        while (at < choices.Count - 1 && roll >= weight(choices[at]))
        {
            roll -= weight(choices[at]);
            at++;
        }

        return choices[at];
    }

    /// <summary>The groups a class's pieces are dealt by (<see cref="Weighted"/>).</summary>
    internal enum Group
    {
        Core,
        Cheap,
        Strong,
        Rare,
        Weak,
    }

    /// <summary>
    /// The piece's group: core, if it is (<see cref="Core"/>), or if its class has no core piece to be dealt; else its
    /// tier (<see cref="GrandPiece.Tier"/>).
    /// </summary>
    private static Group GroupOf(GrandPiece piece, bool hasCore) =>
        (!hasCore || IsCore(piece), piece.Tier) switch
        {
            (true, _) => Group.Core,
            (_, DealingTier.Strong) => Group.Strong,
            (_, DealingTier.Rare) => Group.Rare,
            (_, DealingTier.Weak) => Group.Weak,
            _ => Group.Cheap,
        };

    /// <summary>What share of a class's draws the group has.</summary>
    private static double ShareOf(Group group) =>
        group switch
        {
            Group.Core => TieredCoreShare,
            Group.Strong => StrongShare,
            Group.Rare => RareShare,
            Group.Weak => WeakShare,
            _ => 1 - TieredCoreShare - StrongShare - RareShare - WeakShare,
        };

    /// <summary>The cheapest piece of the class among <paramref name="eligible"/>; none, if it has none.</summary>
    private static GrandPiece? CheapestOf(ImmutableList<GrandPiece> eligible, PieceClass pieceClass) =>
        eligible.Where(piece => piece.Class == pieceClass).MinBy(piece => piece.Value);

    /// <summary>
    /// Of <paramref name="eligible"/>, for an army of <paramref name="family"/>'s pieces, only that family's game's
    /// (<see cref="GrandPiece.IsOf(string)"/>), none of a class it has none of: a Western army has no artillery, a
    /// Checkers army only Kings and Men (the user's word of 2026-11-20: "This game should reflect that").
    /// </summary>
    public static ImmutableList<GrandPiece> OfFamily(
        [Required] ImmutableList<GrandPiece> eligible,
        [Required] string family
    ) =>
        [.. eligible.Where(piece => piece.IsOf(family))];

    /// <summary>
    /// What may be dealt to an army of <paramref name="family"/>'s pieces (<see cref="Dealable"/>; every game's, for no
    /// family): its family's eligible pieces, on a small board its palace-bound pieces too, which no other army is
    /// dealt there, and a class kept by those the family has, not by every game's (the user's report of 2026-12-04:
    /// Yi Sun-sin, "a Janggi purist", dealt an Evangelist as its leader, the small board having set aside Janggi's
    /// General; "The dealer should never give the bots dedicated to particular games pieces from other games"; "An
    /// exception should be made for the family-bots. Also, this general can (theoretically) still use its special
    /// power to attack leaders in other palaces").
    /// </summary>
    public static ImmutableList<GrandPiece> DealableOf([Required] QuickGame game, string? family) =>
        family is null
            ? Dealable(game)
            : SmallBoards.Dealable(game, OfFamily(Eligible(game), family), keepsHemmed: true);

    /// <summary>
    /// <paramref name="ofFamily"/>, with every leader of <paramref name="dealable"/> if it has none of its own: so that
    /// a family whose leaders the board deals none of (Xiangqi's and Janggi's palace-bound Generals, in a game without
    /// palace pieces) still has an army led (the user's report of 2026-12-03: training crashed dealing a leaderless
    /// army).
    /// </summary>
    private static ImmutableList<GrandPiece> Led(
        ImmutableList<GrandPiece> ofFamily,
        ImmutableList<GrandPiece> dealable
    ) =>
        ofFamily.Any(piece => piece.Class == Leader)
            ? ofFamily
            : ofFamily.AddRange(dealable.Where(piece => piece.Class == Leader));

    /// <summary>
    /// <paramref name="army"/>, its budget spent on pieces as far as it will go once no piece more fits (the user,
    /// 2026-11-28: "when dealing, only a minimal amount of points should be left over"; "Dealing should maximize spend
    /// on pieces before buying lifts"): while any piece of it may be swapped for a dearer of its class, for what the
    /// budget still leaves, one so swapped, drawn by <see cref="Drawn{T}"/>, so that the core pieces come most often
    /// and the outliers seldom, but never not at all (the user, 2026-11-28: "seldom is not never!"); a
    /// piece a palace holds only for another that a palace holds, and one it does not for another it does not, so
    /// that the army stands as it would. Past a few points (<see cref="FewLeft"/>), what no piece can rise to within
    /// its group, core or outlier, a piece rises across; and, given the composition the army <paramref name="aim"/>s
    /// at (<see cref="TargetOf"/>), what none can within its class, the cheapest piece that can becomes a dearer one of
    /// another class, the change that leaves the army nearest its aim (<see cref="Imbalance"/>), so that a leader is
    /// added only when nothing else will take the budget, and never one taken below the aim's (<see cref="Across"/>);
    /// failing that, two pieces at once
    /// (<see cref="Paired"/>). The user's rules for dealing, 2026-12-04: "STRIVE TO EXHAUST THE ENTIRE BUDGET, FIRST
    /// ON PIECES, THEN ON LIFTS"; at least one leader per 20 pieces, but not "crazy adding leaders unless the budget is
    /// equally insane"; half infantry; the rest even among heavies, cavalry and artillery, the surplus too; and any
    /// surplus still left shifted "towards more expensive pieces even if it may skew the number of pieces in any
    /// class", kept as balanced as can be without leaving it unspent. What is left after buys lifts
    /// (<see cref="Chaturaji2027Variant.BudgetDealer"/>). The army's balance comes before spending across classes: what
    /// its lifts can take is left for them, and no piece rises across classes so that its infantry falls below the
    /// aim's; unless the budget given leaves them out already (<paramref name="hasLifts"/> false, where the lifts are
    /// kept first, and a purist buys none). Given <paramref name="least"/>, no piece rises across classes so that any
    /// class falls below what it says, not only the infantry. If <paramref name="keepsKinds"/>, no piece rises, nor two
    /// are swapped, unless another of its kind stays (the user, 2026-12-18: "Never upgrade away the last piece of a
    /// kind").
    /// </summary>
    internal static ImmutableList<GrandPiece> Upgraded(
        int budget,
        [Required] ImmutableList<GrandPiece> eligible,
        [Required] ImmutableList<GrandPiece> army,
        [Required] Random random,
        [Required] ImmutableDictionary<PieceClass, int> aim,
        bool isAboveRecommended = false,
        bool hasLifts = true,
        ImmutableDictionary<PieceClass, int>? least = null,
        bool keepsKinds = false
    ) =>
        Raised(budget, eligible, army, random, aim, new Raising(isAboveRecommended, hasLifts, keepsKinds), least);

    /// <summary>How <see cref="Raised"/> raises an army's pieces, as <see cref="Upgraded"/> tells.</summary>
    private sealed record Raising(bool IsAboveBudgetRecommended, bool HasLifts, bool KeepsKinds);

    /// <summary>
    /// Whether the game's budget is above the one recommended for it (<see cref="BudgetOf"/>): its armies then rise
    /// to the dearer outliers of their classes as readily as to the core (the user, 2026-12-04: the core and outlier
    /// split "seems to exist to describe the pieces which should predominate a game with a recommended budget. Games
    /// outside of this budget can and should use more expensive outlier pieces within the same class when
    /// possible").
    /// </summary>
    public static bool IsAboveRecommended([Required] QuickGame game) => game.Budget > BudgetOf(game);

    /// <summary>
    /// The most an army may be left to spend before its pieces rise across their group, or their class
    /// (<see cref="Upgraded"/>): a few points, which lifts may still buy, or which start as its score (Proposed).
    /// </summary>
    public const int FewLeft = 10;

    /// <summary>
    /// As <see cref="Upgraded"/>, in rounds: no piece raised rises again till every other that can has risen once, so
    /// that what is left spreads through the army rather than climbing one piece to its class's dearest. A step at a
    /// time, in a loop over plain arrays, each class's pieces sorted out once (<see cref="Rung"/>): an army of 80 at a
    /// budget of 6240 takes over a thousand steps, which, each rebuilt as immutable lists, took more than a second an
    /// army, and a huge game long enough to deal that its creation failed (the user's report d4421c07, 2026-12-05).
    /// </summary>
    private static ImmutableList<GrandPiece> Raised(
        int budget,
        ImmutableList<GrandPiece> eligible,
        ImmutableList<GrandPiece> army,
        Random random,
        ImmutableDictionary<PieceClass, int> aim,
        Raising raising,
        ImmutableDictionary<PieceClass, int>? least
    )
    {
        (bool isAboveRecommended, bool hasLifts, bool keepsKinds) = raising;
        Rung[] all = [.. eligible.Select(piece => new Rung(piece, PalaceConfinement.Confined.Contains(piece.Id)))];
        ILookup<PieceClass, Rung> rungs = all.ToLookup(rung => rung.Piece.Class);
        GrandPiece[] held = [.. army];
        HashSet<int> raised = [];
        // the least of each class a change across classes may leave: the aim's infantry, or every class's least, if
        // given, each or what the army has, if it has less (a family with too little infantry to make up half)
        ImmutableDictionary<PieceClass, int> floor =
            (least ?? ImmutableDictionary<PieceClass, int>.Empty.Add(Infantry, aim.GetValueOrDefault(Infantry)))
            .ToImmutableDictionary(
                each => each.Key,
                each => Math.Min(each.Value, army.Count(piece => piece.Class == each.Key))
            );
        while (true)
        {
            int left = budget - held.Sum(each => each.Value);
            // what the lifts cannot take, which alone may be spent across classes
            int across = hasLifts ? left - LiftsOf(held) : left;
            List<(int At, GrandPiece Piece)> every = Kept(RisesWithin(rungs, held, left));

            // a core piece rises to a core piece, an outlier to an outlier, so the share the draw gave stays (the
            // designer, 2026-12-03: core pieces "around 80%", outliers "part of the game"); across, which shifts the
            // share (an army of six is above 80% with one outlier), only once that leaves more than a few points; and
            // then across classes, the changes that leave the army nearest its aim
            List<(int At, GrandPiece Piece)> within = isAboveRecommended
                ? every
                : [.. every.Where(each => IsWithin(held[each.At], each.Piece))];
            List<(int At, GrandPiece Piece)> pool = within.Count > 0 ? within
                : left <= FewLeft ? []
                : every.Count > 0 ? every
                : across <= FewLeft ? []
                : Kept([.. Across(all, [.. held], left, aim, floor)]);
            if (pool.Count == 0)
            {
                if (across > FewLeft
                    && Paired(eligible, [.. held], left, aim, random, floor) is { } paired
                    && (!keepsKinds || held.All(piece => paired.Any(each => each.Id == piece.Id))))
                {
                    paired.CopyTo(held); // as many pieces, two swapped
                    raised.Clear();
                    continue;
                }

                return [.. held];
            }

            List<(int At, GrandPiece Piece)> dearer = [.. pool.Where(each => !raised.Contains(each.At))];
            if (dearer.Count == 0)
            {
                raised.Clear();
                continue;
            }

            // spread through the classes, a step at a time (the designer, 2026-12-03: the extra tenth "to be spent ...
            // throughout all the classes"), not climbing one piece to its class's dearest: a class drawn evenly among
            // those that can rise, a piece of it, and the next price up for it
            List<PieceClass> classes = [.. dearer.Select(each => held[each.At].Class).Distinct()];
            PieceClass risen = classes[random.Next(classes.Count)];
            List<int> pieces =
                [.. dearer.Where(each => held[each.At].Class == risen).Select(each => each.At).Distinct()];
            int at = pieces[random.Next(pieces.Count)];
            List<(int At, GrandPiece Piece)> steps = [.. dearer.Where(each => each.At == at)];
            int next = steps.Min(each => each.Piece.Value);
            (_, held[at]) = Drawn([.. steps.Where(each => each.Piece.Value == next)], each => each.Piece, random);
            _ = raised.Add(at);
        }

        // the rises that leave another of the piece's kind in the army, if it keeps its kinds
        List<(int At, GrandPiece Piece)> Kept(List<(int At, GrandPiece Piece)> rises)
        {
            if (!keepsKinds)
            {
                return rises;
            }

            Dictionary<PieceKindId, int> counts = held.CountBy(piece => piece.Id).ToDictionary();
            return [.. rises.Where(each => counts[held[each.At].Id] > 1)];
        }
    }

    /// <summary>A piece of the catalogue, and whether a palace holds it, found once.</summary>
    private sealed record Rung(GrandPiece Piece, bool IsConfined);

    /// <summary>
    /// As <see cref="RisesAcross"/>, within each piece's class: each piece of its class the piece of
    /// <paramref name="held"/> may rise to, in the catalogue's order, with where in the army it would stand.
    /// </summary>
    private static List<(int At, GrandPiece Piece)> RisesWithin(
        ILookup<PieceClass, Rung> rungs,
        GrandPiece[] held,
        int left
    )
    {
        List<(int At, GrandPiece Piece)> rises = [];
        for (int at = 0; at < held.Length; at++)
        {
            GrandPiece piece = held[at];
            bool isConfined = PalaceConfinement.Confined.Contains(piece.Id);
            int index = at;
            rises.AddRange(
                rungs[piece.Class]
                    .Where(rung => rung.Piece.Value > piece.Value
                        && rung.Piece.Value - piece.Value <= left
                        && rung.IsConfined == isConfined
                    )
                    .Select(rung => (index, rung.Piece))
            );
        }

        return rises;
    }

    /// <summary>
    /// Each piece of <paramref name="rungs"/> of another class, as <paramref name="may"/> allows, a piece of
    /// <paramref name="army"/> may rise to: dearer, by no more than is <paramref name="left"/>, and a piece a palace
    /// holds only for another that a palace holds; with where in the army it would stand, in the army's order, then
    /// the catalogue's.
    /// </summary>
    private static ImmutableList<(int At, GrandPiece Piece)> RisesAcross(
        IReadOnlyList<Rung> rungs,
        ImmutableList<GrandPiece> army,
        int left,
        Func<GrandPiece, bool> may
    ) =>
    [
        .. army.SelectMany((held, index) =>
        {
            bool isConfined = PalaceConfinement.Confined.Contains(held.Id);
            return rungs
                .Where(rung => rung.Piece.Class != held.Class
                    && rung.Piece.Value > held.Value
                    && rung.Piece.Value - held.Value <= left
                    && rung.IsConfined == isConfined
                    && may(rung.Piece)
                )
                .Select(rung => (index, rung.Piece));
        }),
    ];

    /// <summary>
    /// <paramref name="army"/>, two of its pieces swapped at once, one perhaps for a cheaper, for the most that
    /// <paramref name="left"/> still pays for, when no one piece can rise by so little (an infantry piece of 8 cannot
    /// become a heavy of 30 or more for 22 points, but a heavy of 35 a leader of 65 while an infantry piece of 8
    /// becomes a cheaper one); of those that leave the army nearest its <paramref name="aim"/>
    /// (<see cref="Nearest"/>), the dearest, drawn at random among the best; a piece a palace holds only swapped for
    /// another that a palace holds. None, if no two pieces can. None that leave the army fewer of any class than
    /// <paramref name="least"/> says.
    /// </summary>
    private static ImmutableList<GrandPiece>? Paired(
        ImmutableList<GrandPiece> eligible,
        ImmutableList<GrandPiece> army,
        int left,
        ImmutableDictionary<PieceClass, int> aim,
        Random random,
        ImmutableDictionary<PieceClass, int> least
    )
    {
        ImmutableDictionary<PieceClass, int> counts = CountsOf(army);
        ImmutableHashSet<PieceKindId> confined = PalaceConfinement.Confined;
        ImmutableList<(GrandPiece Piece, bool IsConfined)> rungs =
            [.. eligible.Select(piece => (piece, confined.Contains(piece.Id)))];
        (int At, GrandPiece Piece, int Gain)[] swaps =
        [
            .. army.SelectMany((held, index) =>
            {
                bool isConfined = confined.Contains(held.Id);
                return rungs
                    .Where(rung => rung.Piece.Id != held.Id && rung.IsConfined == isConfined)
                    .Select(rung => (index, rung.Piece, rung.Piece.Value - held.Value));
            }),
        ];

        // each swap's partners, those whose gain with its own is above nothing and no more than is left, found by
        // their gains, sorted once, not by trying every swap with every other (some 64 million, in a huge game's
        // army: the user's report d4421c07); in the order they were found in, so the same pair is drawn as before
        int[] byGain = [.. Enumerable.Range(0, swaps.Length).OrderBy(each => swaps[each].Gain)];
        int[] gains = [.. byGain.Select(each => swaps[each].Gain)];
        // each pair weighed as it is found, its classes counted in plain arrays, keeping only the nearest its aim (as
        // Nearest weighs them) of those that keep every class at its least: as many pairs, in the same order, as when
        // each was first gathered into a list, then filtered, then weighed, so the same pair is drawn; but a fifth of
        // a second an army no more (2026-12-31: on the large board at twice the budget, nearly all its deal)
        PairCounts weigh = new(counts, least, aim);
        List<(int First, GrandPiece FirstPiece, int Second, GrandPiece SecondPiece, int Gain)> nearest = [];
        int lowest = int.MaxValue;
        foreach ((int At, GrandPiece Piece, int Gain) first in swaps)
        {
            int from = LowerBound(gains, 1 - first.Gain);
            int to = LowerBound(gains, left - first.Gain + 1);
            int[] partners = [.. byGain[from..to].Where(each => swaps[each].At > first.At)];
            Array.Sort(partners);
            foreach ((int At, GrandPiece Piece, int Gain) second in partners.Select(each => swaps[each]))
            {
                int imbalance = weigh.Of(army[first.At], first.Piece, army[second.At], second.Piece);
                if (imbalance == int.MaxValue || imbalance > lowest)
                {
                    continue;
                }

                if (imbalance < lowest)
                {
                    lowest = imbalance;
                    nearest.Clear();
                }

                nearest.Add((first.At, first.Piece, second.At, second.Piece, first.Gain + second.Gain));
            }
        }

        if (nearest.Count == 0)
        {
            return null;
        }

        int most = nearest.Max(pair => pair.Gain);
        List<(int First, GrandPiece FirstPiece, int Second, GrandPiece SecondPiece, int Gain)> best =
            [.. nearest.Where(pair => pair.Gain == most)];
        (int at, GrandPiece chosen, int other, GrandPiece otherChosen, _) = best[random.Next(best.Count)];
        return army.SetItem(at, chosen).SetItem(other, otherChosen);
    }

    /// <summary>
    /// An army's classes, counted once, weighing two of its pieces swapped (<see cref="Paired"/>): how far the army
    /// would stand from its aim (<see cref="Imbalance"/>), or <see cref="int.MaxValue"/> if it would keep a class
    /// below its least (<see cref="KeepsLeast"/>) or fewer leaders than <see cref="Nearest"/> lets it.
    /// </summary>
    private sealed class PairCounts
    {
        private readonly int[] _counts = new int[Classes.Count];
        private readonly int[] _least;
        private readonly int[] _aim;
        private readonly int _fewestLeaders;

        public PairCounts(
            ImmutableDictionary<PieceClass, int> counts,
            ImmutableDictionary<PieceClass, int> least,
            ImmutableDictionary<PieceClass, int> aim
        )
        {
            foreach (PieceClass each in Classes)
            {
                this._counts[(int)each] = counts.GetValueOrDefault(each);
            }

            this._least = [.. Classes.Order().Select(each => least.GetValueOrDefault(each, int.MinValue))];
            this._aim = [.. Classes.Order().Select(each => aim.GetValueOrDefault(each))];
            this._fewestLeaders = Math.Min(aim.GetValueOrDefault(Leader), this._counts[(int)Leader]);
        }

        public int Of(GrandPiece held, GrandPiece by, GrandPiece otherHeld, GrandPiece otherBy)
        {
            int imbalance = 0;
            foreach (PieceClass each in Classes)
            {
                int count = this._counts[(int)each]
                    + (by.Class == each ? 1 : 0) - (held.Class == each ? 1 : 0)
                    + (otherBy.Class == each ? 1 : 0) - (otherHeld.Class == each ? 1 : 0);
                if (count < this._least[(int)each] || (each == Leader && count < this._fewestLeaders))
                {
                    return int.MaxValue;
                }

                int off = count - this._aim[(int)each];
                imbalance += each == Leader && off > 0 ? off * ExtraLeaderWeight : Math.Abs(off);
            }

            return imbalance;
        }
    }

    /// <summary>Where the first of <paramref name="sorted"/> no less than <paramref name="least"/> is.</summary>
    private static int LowerBound(int[] sorted, int least)
    {
        int found = Array.BinarySearch(sorted, least);
        if (found < 0)
        {
            return ~found;
        }

        while (found > 0 && sorted[found - 1] == least)
        {
            found--;
        }

        return found;
    }

    /// <summary>
    /// The rises of <paramref name="army"/>'s pieces into other classes (<see cref="CheapestFirst"/>): into any but the
    /// leaders, if one can; else into the leaders. None of a piece that would leave the army fewer of its class than
    /// <paramref name="least"/> says.
    /// </summary>
    private static ImmutableList<(int At, GrandPiece Piece)> Across(
        IReadOnlyList<Rung> rungs,
        ImmutableList<GrandPiece> army,
        int left,
        ImmutableDictionary<PieceClass, int> aim,
        ImmutableDictionary<PieceClass, int> least
    )
    {
        ImmutableDictionary<PieceClass, int> counts = CountsOf(army);
        ImmutableList<(int At, GrandPiece Piece)> moved =
            CheapestFirst(army, aim, Kept(RisesAcross(rungs, army, left, piece => piece.Class != Leader)));
        return moved.IsEmpty ? CheapestFirst(army, aim, Kept(RisesAcross(rungs, army, left, _ => true))) : moved;

        ImmutableList<(int At, GrandPiece Piece)> Kept(ImmutableList<(int At, GrandPiece Piece)> rises) =>
            [.. rises.Where(rise => KeepsLeast(counts, least, (army[rise.At], rise.Piece)))];
    }

    /// <summary>How many pieces of each class <paramref name="army"/> has.</summary>
    private static ImmutableDictionary<PieceClass, int> CountsOf(ImmutableList<GrandPiece> army) =>
        army.GroupBy(piece => piece.Class).ToImmutableDictionary(each => each.Key, each => each.Count());

    /// <summary>
    /// Whether an army of <paramref name="counts"/>, its pieces <paramref name="swaps"/> swapped, each held for the
    /// one by, keeps every class at least as <paramref name="least"/> says.
    /// </summary>
    private static bool KeepsLeast(
        ImmutableDictionary<PieceClass, int> counts,
        ImmutableDictionary<PieceClass, int> least,
        params (GrandPiece Held, GrandPiece By)[] swaps
    ) =>
        least.All(each =>
            counts.GetValueOrDefault(each.Key)
            + swaps.Sum(swap => (swap.By.Class == each.Key ? 1 : 0) - (swap.Held.Class == each.Key ? 1 : 0))
            >= each.Value
        );

    /// <summary>
    /// What every lift <paramref name="army"/>'s pieces may be bought would cost, all together: what the lifts can take
    /// of a budget its pieces leave (the rules buy them once the army is laid out).
    /// </summary>
    private static int LiftsOf(GrandPiece[] army) =>
        army.Sum(piece =>
            (QuickDraft.LiftPriceOf(piece.Id, LiftKind.Movement) ?? 0)
            + (QuickDraft.LiftPriceOf(piece.Id, LiftKind.Area) ?? 0)
        );

    /// <summary>
    /// Of <paramref name="rises"/> into other classes, those of the army's cheapest piece that has any, that leave it
    /// nearest its <paramref name="aim"/> (<see cref="Nearest"/>): the user, 2026-12-04, once every square is filled
    /// and every piece is its class's dearest, "starting with the least expensive pieces, move them into other classes
    /// so you can replace them with more expensive pieces".
    /// </summary>
    private static ImmutableList<(int At, GrandPiece Piece)> CheapestFirst(
        ImmutableList<GrandPiece> army,
        ImmutableDictionary<PieceClass, int> aim,
        ImmutableList<(int At, GrandPiece Piece)> rises
    ) =>
        rises
            .GroupBy(each => army[each.At].Value)
            .OrderBy(group => group.Key)
            .Select(group => Nearest(army, aim, [.. group], rise => [rise]))
            .FirstOrDefault(nearest => !nearest.IsEmpty) ?? [];

    /// <summary>
    /// Of <paramref name="changes"/>, those that leave the army, its pieces swapped as <paramref name="swapsOf"/> says,
    /// nearest its <paramref name="aim"/> (<see cref="Imbalance"/>); none that leaves it fewer leaders than the aim's.
    /// Each army's balance is counted from the army's own, as each swap moves a piece from one class to another, not
    /// afresh from a copy of the army (the user's report d4421c07: a huge game's deal, which weighs such changes
    /// thousands of times over, was so slow its creation failed).
    /// </summary>
    private static ImmutableList<T> Nearest<T>(
        ImmutableList<GrandPiece> army,
        ImmutableDictionary<PieceClass, int> aim,
        ImmutableList<T> changes,
        Func<T, ImmutableList<(int At, GrandPiece Piece)>> swapsOf
    )
    {
        ImmutableDictionary<PieceClass, int> counts = Classes.ToImmutableDictionary(
            pieceClass => pieceClass,
            pieceClass => army.Count(piece => piece.Class == pieceClass)
        );
        int fewest = Math.Min(aim.GetValueOrDefault(Leader), counts[Leader]);
        ImmutableList<(T Change, int Imbalance)> kept =
        [
            .. changes
                .Select(change => (Change: change, Swaps: swapsOf(change)))
                .Select(each => (each.Change, Count: (Func<PieceClass, int>)(pieceClass => counts[pieceClass]
                    + each.Swaps.Sum(swap =>
                        (swap.Piece.Class == pieceClass ? 1 : 0) - (army[swap.At].Class == pieceClass ? 1 : 0)
                    ))))
                .Where(each => each.Count(Leader) >= fewest)
                .Select(each => (each.Change, Imbalance(each.Count, aim))),
        ];
        // none kept, none nearest
        int least = kept.Select(each => each.Imbalance).DefaultIfEmpty().Min();
        return [.. kept.Where(each => each.Imbalance == least).Select(each => each.Change)];
    }

    /// <summary>
    /// How far an army, with as many of each class as <paramref name="count"/> says, stands from the composition it
    /// aims at: each piece a class has more or fewer than its <paramref name="aim"/>, a leader past the aim's counting
    /// <see cref="ExtraLeaderWeight"/> times over, so that a leader is added only when no other class will take the
    /// budget (the user, 2026-12-04: not "crazy adding leaders unless the budget is equally insane").
    /// </summary>
    private static int Imbalance(Func<PieceClass, int> count, ImmutableDictionary<PieceClass, int> aim) =>
        Classes.Sum(pieceClass =>
        {
            int off = count(pieceClass) - aim.GetValueOrDefault(pieceClass);
            return pieceClass == Leader && off > 0 ? off * ExtraLeaderWeight : Math.Abs(off);
        });

    /// <summary>
    /// How many times over a leader past an army's aim counts against its balance (<see cref="Imbalance"/>): more than
    /// any change between the other classes can (Proposed).
    /// </summary>
    private const int ExtraLeaderWeight = 100;

    /// <summary>
    /// Whether <paramref name="other"/> is of the group <paramref name="held"/> is: of its tier, so that a rise keeps
    /// the shares the draw gave.
    /// </summary>
    internal static bool IsWithin([Required] GrandPiece held, [Required] GrandPiece other) => held.Tier == other.Tier;

    /// <summary>
    /// The average price of the pieces of the class among <paramref name="eligible"/>, every one of them, whatever it
    /// may promote into (the user, 2026-11-28: "Potential for promotion should not disqualify selection ... Not for any
    /// reason!"); 0, if none. As the pieces are drawn, core and outliers (<see cref="InGroup"/>): the core's average
    /// for <see cref="CoreShare"/> of it, the outliers' for the rest, so that each class's share of what is left leaves
    /// room for the core pieces (the designer, 2026-12-03: "you may not be reserving enough for spending within each
    /// class").
    /// </summary>
    private static double Average(ImmutableList<GrandPiece> eligible, PieceClass pieceClass)
    {
        double all = Prices(_ => true).DefaultIfEmpty().Average();
        double core = Prices(IsCore).DefaultIfEmpty(all).Average();
        double outliers = Prices(piece => !IsCore(piece)).DefaultIfEmpty(all).Average();
        return (CoreShare * core) + ((1 - CoreShare) * outliers);

        IEnumerable<double> Prices(Func<GrandPiece, bool> isOf) =>
            eligible.Where(piece => piece.Class == pieceClass && isOf(piece)).Select(piece => (double)piece.Value);
    }

    /// <summary>
    /// The next piece for an army partly drafted (<see cref="QuickDraft"/>), with <paramref name="left"/> still to
    /// spend, while its kingdom has a square free; none, once nothing more fits. While the army falls short of the
    /// composition it aims at (<see cref="TargetOf"/> of <see cref="AimOf"/>), a class it lacks, drawn as often as it
    /// is lacking; past that, a class it lacks for a kingdom full, or any class that fits, if it lacks
    /// none but has squares free. The piece may cost what is left once
    /// the classes still lacking are paid for at their cheapest, and no more than its class's share of what is left,
    /// in proportion to the classes' average prices. Among the pieces of the class that fit, one drawn by
    /// <see cref="Drawn{T}"/>; if none fits, another class
    /// lacking; the class's cheapest, whatever it costs, while the army has fewer than the game's minimum of it.
    /// </summary>
    internal static GrandPiece? Next(
        [Required] QuickGame game,
        [Required] ImmutableList<GrandPiece> eligible,
        [Required] ImmutableList<GrandPiece> army,
        int left,
        [Required] Random random,
        ImmutableHashSet<PieceClass>? present = null
    )
    {
        ImmutableList<GrandPiece> fitting = Fitting(eligible, army, RoomOf(game));
        ImmutableList<PieceClass> aimed = Lacking(fitting, army, AimOf(game), present);
        // an army of a family's pieces, which the budget, reckoned from every class, may not buy a whole aim of, buys
        // as one past its aim does, keeping nothing back for pieces it may never afford (Proposed, 2026-11-20)
        bool isPast = aimed.IsEmpty || present is not null;
        ImmutableList<PieceClass> full = isPast ? Lacking(fitting, army, game.Cells, present) : aimed;
        // a kingdom with squares free once every class it may still be given has its share, as one whose throne holds
        // another piece, so that no leader can join it, takes any class that fits (#435: Morpheus left 75 points and a
        // square)
        ImmutableList<PieceClass> wanted = isPast && full.IsEmpty ? [.. fitting.Select(each => each.Class).Distinct()]
            : full;
        // none, if none is wanted: the class drawn, then, is none of them
        PieceClass drawn = wanted.ElementAtOrDefault(random.Next(wanted.Count));
        double prices = wanted.Sum(each => Math.Max(1, Average(eligible, each)));
        return wanted
            .Distinct()
            .OrderBy(each => each != drawn)
            .Select(Of)
            .FirstOrDefault(found => found is not null);

        GrandPiece? Of(PieceClass pieceClass)
        {
            ImmutableList<PieceClass> later = wanted.Remove(pieceClass);
            int reserve = isPast ? 0 : later.Sum(each => Cheapest(fitting, each).Value);
            int share = (int)Math.Round(
                left * Math.Max(1, Average(eligible, pieceClass)) / prices,
                MidpointRounding.AwayFromZero
            );
            int most = Math.Min(left - reserve, Math.Max(Cheapest(fitting, pieceClass).Value, share));
            // no piece barred for its price but what the budget allows: the weighting draws the dear ones seldom (the
            // user, 2026-11-28: "seldom is not never! ... the pieces should be elligible for draft, not blocked!")
            ImmutableList<GrandPiece> fits =
                [.. fitting.Where(piece => piece.Class == pieceClass && piece.Value <= most)];
            bool isWanting =
                army.Count(piece => piece.Class == pieceClass) < game.Minimums.GetValueOrDefault(pieceClass);
            return (fits.IsEmpty, isWanting) switch
            {
                (false, _) or (true, true) => InGroup(fits, fitting, pieceClass, left - reserve, random),
                _ => null,
            };
        }
    }

    /// <summary>
    /// Each piece <paramref name="army"/> lacks of the composition of <paramref name="count"/> it aims at, a class
    /// once for each piece of it lacking, in the order of <see cref="Classes"/>; but no class none of whose pieces it
    /// may still be given.
    /// </summary>
    private static ImmutableList<PieceClass> Lacking(
        ImmutableList<GrandPiece> fitting,
        ImmutableList<GrandPiece> army,
        int count,
        ImmutableHashSet<PieceClass>? present
    ) =>
    [
        .. TargetOf(count, present)
            .OrderBy(target => Classes.IndexOf(target.Key))
            .Where(target => fitting.Any(piece => piece.Class == target.Key))
            .SelectMany(target => Enumerable.Repeat(
                target.Key,
                Math.Max(0, target.Value - army.Count(piece => piece.Class == target.Key))
            )),
    ];

    /// <summary>
    /// A piece of the class drawn as <see cref="Drawn{T}"/> draws among <paramref name="fits"/>, the group, core or
    /// outlier, drawn first: if the slot's share fits none of that group, its cheapest that what is left still pays
    /// for, so that a class whose core all cost more than the share (the leaders, 67 to 74, beside outliers of 65 and
    /// 66) still deals its core <see cref="CoreShare"/> of the time (the designer, 2026-12-03: 80% in each class);
    /// failing that, one of the other group that fits; failing that, the class's cheapest, which an army short of its
    /// minimum takes whatever it costs.
    /// </summary>
    private static GrandPiece InGroup(
        ImmutableList<GrandPiece> fits,
        ImmutableList<GrandPiece> fitting,
        PieceClass pieceClass,
        int most,
        Random random
    )
    {
        bool isCore = random.NextDouble() < CoreShare;
        ImmutableList<GrandPiece> group = [.. fits.Where(piece => IsCore(piece) == isCore)];
        GrandPiece? stretched = fitting
            .Where(piece => piece.Class == pieceClass && IsCore(piece) == isCore && piece.Value <= most)
            .OrderBy(piece => piece.Value)
            .FirstOrDefault();
        ImmutableList<GrandPiece> drawn = !group.IsEmpty ? group
            : stretched is not null ? [stretched]
            : !fits.IsEmpty ? fits
            : [Cheapest(fitting, pieceClass)];
        return drawn[random.Next(drawn.Count)];
    }

    /// <summary>
    /// One of <paramref name="choices"/>, at random: a core one (<see cref="Core"/>, by <paramref name="pieceOf"/>)
    /// <see cref="CoreShare"/> of the time, an outlier the rest, evenly within each; from the other, if one has none.
    /// Drawn so, and not piece by piece, the core keeps its share however many outliers the budget lets in.
    /// </summary>
    private static T Drawn<T>(ImmutableList<T> choices, Func<T, GrandPiece> pieceOf, Random random)
    {
        ImmutableList<T> core = [.. choices.Where(choice => IsCore(pieceOf(choice)))];
        ImmutableList<T> outliers = [.. choices.Where(choice => !IsCore(pieceOf(choice)))];
        bool isCore = random.NextDouble() < CoreShare;
        ImmutableList<T> drawn = (isCore && !core.IsEmpty) || outliers.IsEmpty ? core : outliers;
        return drawn[random.Next(drawn.Count)];
    }

    /// <summary>Every square of the game's kingdom a palace may stand about.</summary>
    private static ImmutableList<ArmySquare> Centres(QuickGame game) =>
        game.HasEdgePalaces
            ? PalaceSquares.EdgeCentres(game.Kingdom, game.Width, game.Height)
            : PalaceSquares.Centres(game.Kingdom);

    /// <summary>
    /// The most pieces a palace holds an army may have: its palace's squares in its kingdom but its throne (8, in a
    /// palace all inside; 5, in one partly outside a 4 × 2 kingdom).
    /// </summary>
    private static int RoomOf(QuickGame game)
    {
        ImmutableHashSet<ArmySquare> kingdom = [.. game.Kingdom];
        return Centres(game) is [var centre, ..] ? PalaceSquares.Window(centre).Count(kingdom.Contains) - 1 : 0;
    }

    /// <summary>
    /// The army, as seat 0 lays it out in its kingdom, from the bottom-left corner. The pieces a palace holds, but the
    /// leader, stand in the palace about its throne (<see cref="PalaceSquares.CentreAbout"/>), as the draft would
    /// place it: on its squares furthest back, then nearest the throne's file, then leftmost (Proposed). If its palace
    /// is already <paramref name="placed"/> (a draft's palace, placed before the army is filled at random), the throne
    /// is any square of that palace, at random, and the pieces a palace holds stand in that palace. On a small board,
    /// a piece is exchanged or raised only for another of <paramref name="family"/>'s, if it names one
    /// (<see cref="DealableOf"/>).
    /// </summary>
    public static ImmutableList<ArmyPiece> Layout(
        [Required] QuickGame game,
        [Required] ImmutableList<GrandPiece> army,
        [Required] Random random,
        ImmutableList<ArmySquare>? placed = null,
        string? family = null
    )
    {
        ImmutableList<ArmySquare> backToFront = game.Kingdom;
        int crowned = army.FindIndex(piece => piece.Class == Leader);
        bool Held(GrandPiece piece, int index) => IsHeld(piece, index != crowned);
        ImmutableList<GrandPiece> others = Shuffled(
            army.Where((piece, index) => index != crowned && piece.Class != Infantry && !Held(piece, index)),
            random
        );
        ArmySquare? kept = placed is null ? null : ThroneIn(placed, game, random);
        int dealt = kept is null && game.HasNeutralZone
            ? random.Next(Math.Min(game.KingdomWidth - 2, others.Count) + 1) // never the inner side's square
            : 0;
        ImmutableList<GrandPiece> infantry =
            Shuffled(army.Where(piece => piece.Class == Infantry && !IsHeld(piece)), random);
        ImmutableList<GrandPiece> held = Shuffled(army.Where(Held), random);
        ArmySquare seat = kept ?? backToFront[dealt];
        ImmutableList<ArmySquare> palace = held.IsEmpty
            ? []
            : [.. Nearest(placed ?? PalaceAbout(game, seat), game, seat).Take(held.Count)];
        int throne = kept is null
            ? dealt
            : Math.Min(
                others.Count,
                backToFront.TakeWhile(square => square != seat).Count(square => !palace.Contains(square))
            );
        ImmutableList<GrandPiece> rear = others.Insert(throne, army[crowned]);
        ImmutableList<ArmySquare> squares =
        [
            .. backToFront.Where(square => square != seat && !palace.Contains(square)).Take(throne),
            seat,
            .. backToFront.Where(square => square != seat && !palace.Contains(square)).Skip(throne),
        ];
        ImmutableList<ArmyPiece> laid =
        [
            .. rear.Select((piece, index) => At(piece, squares[index])),
            .. infantry.Select((piece, index) => At(piece, squares[squares.Count - 1 - index])),
            .. held.Zip(palace).Select(inPalace => At(inPalace.First, inPalace.Second)),
        ];
        // a leader stays on the throne it was laid out on, as the palace is placed about it (the user's report of
        // 2026-11-19, of a Guard on d2 outside the palace a1:c3)
        ImmutableList<ArmyPiece> balanced = Enumerable.Range(0, laid.Count).Aggregate(
            laid,
            (spread, index) => ClassOf(spread[index]) == Leader ? spread : Balanced(spread, index)
        );
        return SmallBoards.Placed(game, Crowned(balanced, seat), DealableOf(game, family), game.Budget);
    }

    /// <summary>
    /// The army, the leader on <paramref name="seat"/> first: the throne is where an army's first leader starts, and
    /// an army may have several.
    /// </summary>
    private static ImmutableList<ArmyPiece> Crowned(ImmutableList<ArmyPiece> army, ArmySquare seat)
    {
        int at = army.FindIndex(piece => piece.Column == seat.Column && piece.Row == seat.Row);
        return [army[at], .. army.RemoveAt(at)];
    }

    /// <summary>The palace about <paramref name="seat"/>, as the program would place it.</summary>
    private static ImmutableList<ArmySquare> PalaceAbout(QuickGame game, ArmySquare seat) =>
        PalaceSquares.Window(PalaceSquares.CentreAbout(Centres(game), seat));

    /// <summary>
    /// The squares of <paramref name="palace"/> in the kingdom, the throne aside: those furthest back, then nearest the
    /// throne's file, then leftmost.
    /// </summary>
    private static IEnumerable<ArmySquare> Nearest(IEnumerable<ArmySquare> palace, QuickGame game, ArmySquare seat) =>
        palace
            .Where(square => square != seat && game.Kingdom.Contains(square))
            .OrderBy(square => square.Row)
            .ThenBy(square => Math.Abs(square.Column - seat.Column))
            .ThenBy(square => square.Column);

    /// <summary>
    /// A square of the palace in the kingdom, at random, off its borders: the throne, in a palace placed before
    /// (Stated 2026-11-19: a throne may be anywhere in its palace; the user's word of 2026-11-20: never, as the
    /// program deals it, on the kingdom's front rank or its inner side, even with the palace there).
    /// </summary>
    private static ArmySquare ThroneIn(ImmutableList<ArmySquare> palace, QuickGame game, Random random)
    {
        ImmutableList<ArmySquare> inside =
            [.. palace.Where(square => game.Kingdom.Contains(square) && IsInland(square, game))];
        return inside[random.Next(inside.Count)];
    }

    /// <summary>
    /// Whether the square, as seat 0 sees its kingdom in the board's corner, is off the kingdom's two borders with
    /// the rest of the board: its front rank and its inner side. Every kingdom being at least 3 × 3, every palace in
    /// it has such a square.
    /// </summary>
    private static bool IsInland(ArmySquare square, QuickGame game) =>
        square.Row < game.KingdomDepth - 1 && square.Column < game.KingdomWidth - 1;

    /// <summary>Whether the piece is one a palace holds, and not the leader, who holds the throne.</summary>
    internal static bool IsHeld(GrandPiece piece) =>
        piece.Class != Leader && PalaceConfinement.Confined.Contains(piece.Id);

    /// <summary>
    /// Whether the piece is one a palace holds, in an army that has <paramref name="hasLeader"/> a leader on its throne
    /// already: a leader a palace holds too, but for the first, which holds the throne (the user's report of
    /// 2026-11-19, of flying generals starting outside the palace).
    /// </summary>
    internal static bool IsHeld(GrandPiece piece, bool hasLeader) =>
        IsHeld(piece) || (hasLeader && piece.Class == Leader && PalaceConfinement.Confined.Contains(piece.Id));

    /// <summary>
    /// The pieces <paramref name="army"/> may still be given: those a palace holds only while its palace has room.
    /// </summary>
    private static ImmutableList<GrandPiece> Fitting(
        ImmutableList<GrandPiece> eligible,
        ImmutableList<GrandPiece> army,
        int room
    )
    {
        int held = army
            .Where((piece, index) => IsHeld(piece, army.Take(index).Any(each => each.Class == Leader)))
            .Count();
        bool hasLeader = army.Any(piece => piece.Class == Leader);
        return held < room ? eligible : [.. eligible.Where(piece => !IsHeld(piece, hasLeader))];
    }

    /// <summary>
    /// The army with the piece at <paramref name="index"/>, if one kept to the colour of square it starts on, moved
    /// to the other colour should more such pieces before it stand on its colour than on the other: so that they are
    /// spread over both colours as evenly as may be (Proposed; the user's report of 2026-11-12, of an army mostly
    /// bound to dark squares). It changes places with the first piece of its own part of the army - the rear, or the
    /// infantry - on the other colour, neither the leader nor kept to one colour itself; it stays, if there is none.
    /// </summary>
    private static ImmutableList<ArmyPiece> Balanced(ImmutableList<ArmyPiece> army, int index)
    {
        static bool IsInfantry(ArmyPiece each) => ClassOf(each) == Infantry;

        ArmyPiece piece = army[index];
        ImmutableList<ArmyPiece> before = [.. army.Take(index).Where(IsSpread)];
        int same = before.Count(other => IsDark(other) == IsDark(piece));
        int? partner = IsSpread(piece) && same > before.Count - same
            ? Enumerable.Range(0, army.Count)
                .Where(other => IsDark(army[other]) != IsDark(piece))
                .Where(other => !IsColourBound(army[other]) && ClassOf(army[other]) != Leader)
                .Where(other => !IsHeld(GrandLegionsPieces.ById[army[other].Kind]))
                .Where(other => IsInfantry(army[other]) == IsInfantry(piece))
                .Select(other => (int?)other)
                .FirstOrDefault()
            : null;
        return partner is { } at
            ? army.SetItem(index, piece with { Kind = army[at].Kind }).SetItem(at, army[at] with { Kind = piece.Kind })
            : army;
    }

    /// <summary>Whether the piece is kept to one colour of square, and not one a palace holds.</summary>
    private static bool IsSpread(ArmyPiece piece) =>
        IsColourBound(piece) && !IsHeld(GrandLegionsPieces.ById[piece.Kind]);

    private static bool IsColourBound(ArmyPiece piece) =>
        GrandLegionsPieces.ById[piece.Kind].Restrictions.Any(restriction => restriction.IsColourBinding);

    private static bool IsDark(ArmyPiece piece) => int.IsEvenInteger(piece.Column + piece.Row);

    private static PieceClass ClassOf(ArmyPiece piece) => GrandLegionsPieces.ById[piece.Kind].Class;

    private static ImmutableList<GrandPiece> Shuffled(IEnumerable<GrandPiece> pieces, Random random)
    {
        GrandPiece[] shuffled = [.. pieces];
        random.Shuffle(shuffled);
        return [.. shuffled];
    }

    private static GrandPiece Cheapest(ImmutableList<GrandPiece> eligible, PieceClass pieceClass) =>
        eligible.Where(piece => piece.Class == pieceClass).MinBy(piece => piece.Value)!;

    private static ArmyPiece At(GrandPiece piece, ArmySquare square) => new(piece.Id, square.Column, square.Row);
}
