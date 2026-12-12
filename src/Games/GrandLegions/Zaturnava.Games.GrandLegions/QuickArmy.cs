using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using static Net.NowhereAtAll.Zaturnava.Games.GrandLegions.PieceClass;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// The armies the program deals a quick game, each seat its own (Stated). Each is picked at random, in one pass: the
/// minimum of each class, the one leader among them, slot by slot in a random order, each piece drawn evenly from
/// those of its class the budget can still pay for, leaving enough for the slots still to fill at their classes'
/// cheapest (Proposed); so that dear pieces come seldom, as they seldom fit, but no class is always left what the
/// others did not spend, and no piece comes the more for being the next cheaper than another; from
/// <see cref="EvenSpreadEdition"/> on, within the slot's even share of what is left (Stated). The class's cheapest,
/// if even that does not fit. Then, while the kingdom has
/// room and the budget allows, more pieces at random, never another leader. Pieces a palace holds are left out unless
/// the game's armies may hold them, and then no more than its palace has room for; pieces a river holds, unless the
/// game has rivers (Stated); lifts, which nothing plays yet, are not bought. The leader
/// and the other non-infantry fill the back ranks in a random order, the leader's start its throne; infantry the
/// front ones, in a random order too. Where the kingdoms touch, with no neutral ground between them (the small
/// game), the leader takes the outer corner, as far as can be from the neighbours (Stated). Pieces kept to one colour
/// of square are then spread over both colours, as evenly as may be (Proposed).
/// </summary>
public static class QuickArmy
{
    /// <summary>
    /// The edition (<see cref="QuickGame.Edition"/>) from which each slot may spend only its even share of what the
    /// budget leaves; a game dealt before replays as it was dealt.
    /// </summary>
    public const int EvenSpreadEdition = 3;

    /// <summary>
    /// The edition (<see cref="QuickGame.Edition"/>) from which an army's budget is what the designer's formula gives
    /// (<see cref="FormulaBudget"/>), and each slot may spend its share of what is left in proportion to its class's
    /// average price, not an even share (Stated 2026-11-13: "the budget ... was intended to reflect the sum of the
    /// average cost of [each] class of piece ... multiplied by the minimum frequency ..., with a bit of extra points
    /// left over"). A game dealt before replays as it was dealt.
    /// </summary>
    public const int FormulaEdition = GrandLegionsPieces.MultipleCapturesRepriced;

    /// <summary>
    /// The edition (<see cref="QuickGame.Edition"/>) from which a leader kept to one colour of square stays on the
    /// throne it was laid out on, not spread over both colours with the rest: the palace is placed about its throne, so
    /// moving it left the pieces a palace holds outside (the user's report of 2026-11-19, of a Guard on d2 outside the
    /// palace a1:c3); and from which an army filled at random keeps the palace placed before
    /// (<see cref="QuickDraft.PalaceKeptEdition"/>). A game dealt before replays as it was dealt.
    /// </summary>
    public const int ThroneKeptEdition = 9;

    /// <summary>
    /// The edition (<see cref="QuickGame.Edition"/>) from which an army aims at a composition (playtest 2026-11-15,
    /// E1 to E3; <see cref="TargetOf"/>): a leader for each <see cref="PiecesPerLeader"/> pieces, about half infantry,
    /// the rest even among heavies, cavalry and artillery, filling at least <see cref="OccupiedPercent"/> of its
    /// kingdom; its budget what that composition costs at its classes' average prices
    /// (<see cref="CompositionBudget"/>); and each class's core pieces drawn most, its outliers seldom
    /// (<see cref="Drawn{T}"/>): dear pieces seldom, the cheapest seldom too. A game dealt
    /// before replays as it was.
    /// </summary>
    public const int CompositionEdition = 10;

    /// <summary>
    /// The edition (<see cref="QuickGame.Edition"/>) from which a leader a palace holds, as a Xiangqi or Janggi
    /// General, starts in its palace when its army has another leader on the throne already; before it, one started
    /// anywhere, outside the palace that should hold it (the user's report of 2026-11-19, of flying generals starting
    /// outside the palace). A game dealt before replays as it was.
    /// </summary>
    public const int HeldLeadersEdition = 12;

    /// <summary>
    /// The edition (<see cref="QuickGame.Edition"/>) from which an army dealt a palace has it placed first, anywhere
    /// in its kingdom it may stand, at random (<see cref="PalacesDealt"/>), then its throne on any square of it, as an
    /// army filled at random in a palace placed before is (the user's words of 2026-11-19: in a kingdom wide or deep
    /// enough, a palace need not stand against any edge of the board; the palace first, then the throne in it);
    /// before it, the throne was laid out on the back rank, and the palace about it stood against the board's edge. A
    /// game dealt before replays as it was.
    /// </summary>
    public const int PalacesAnywhereEdition = 13;

    /// <summary>
    /// The edition (<see cref="QuickGame.Edition"/>) from which an army keeps its balance before it spends its budget
    /// (<see cref="Raised"/>): once no piece can rise within its class, what is left goes to lifts first; a piece rises
    /// into another class only for what even the lifts cannot take, into the class furthest below its share, and never
    /// so that the army has less infantry than its share (the user, 2026-12-12: Yi Sun-sin, a Janggi purist, dealt
    /// eight Cannons, five Guards and no Soldier, Elephant or Horse; Sun Tzu eight Horses and three Soldiers; the
    /// cheap pieces of a purist's game cannot spend a budget reckoned from every game's in balance, and balance, then
    /// lifts, comes first). A game dealt before replays as it was.
    /// </summary>
    public const int BalancedEdition = 20;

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
    /// the Xiangqi Cannon is core, as artillery would otherwise have only two.
    /// </summary>
    public static readonly ImmutableHashSet<PieceKindId> Core =
    [
        GrandLegionsPieces.TaflKing, GrandLegionsPieces.WesternKing, GrandLegionsPieces.XiangqiGeneral,
        GrandLegionsPieces.Evangelist, GrandLegionsPieces.CheckersKing, GrandLegionsPieces.JanggiGeneral,
        GrandLegionsPieces.Zebra, GrandLegionsPieces.Knight, GrandLegionsPieces.Camel, GrandLegionsPieces.Horse,
        GrandLegionsPieces.JanggiElephant,
        GrandLegionsPieces.Chancellor, GrandLegionsPieces.DragonBishop, GrandLegionsPieces.DragonHorse,
        GrandLegionsPieces.Rook, GrandLegionsPieces.Swede,
        GrandLegionsPieces.Minister, GrandLegionsPieces.BerolinaPawn, GrandLegionsPieces.JanggiGuard,
        GrandLegionsPieces.JanggiSoldier, GrandLegionsPieces.Courtier, GrandLegionsPieces.MakrukPawn,
        GrandLegionsPieces.XiangqiSoldier,
        GrandLegionsPieces.JanggiCannon, GrandLegionsPieces.Grasshopper, GrandLegionsPieces.XiangqiCannon,
    ];

    /// <summary>The bit left over, past the formula's sum, in hundredths of it (Proposed: a tenth).</summary>
    public const int LeftOverPercent = 10;

    /// <summary>
    /// What each army of the game may spend: from <see cref="CompositionEdition"/> on, <see cref="CompositionBudget"/>;
    /// from <see cref="FormulaEdition"/>, <see cref="FormulaBudget"/>; before, the game's own budget.
    /// </summary>
    public static int BudgetOf([Required] QuickGame game) =>
        game.Edition switch
        {
            >= CompositionEdition => CompositionBudget(game),
            >= FormulaEdition => FormulaBudget(game),
            _ => game.Budget,
        };

    /// <summary>
    /// How many pieces an army aims at (E2): <see cref="OccupiedPercent"/> of its kingdom, rounded up; or, if more,
    /// the game's minimums.
    /// </summary>
    public static int AimOf([Required] QuickGame game) =>
        Math.Max(game.Minimums.Values.Sum(), ((game.Cells * OccupiedPercent) + 99) / 100);

    /// <summary>
    /// How many of each class an army of <paramref name="count"/> pieces aims at (E1): a leader for each
    /// <see cref="PiecesPerLeader"/>, rounded up; half infantry, rounded up; the rest even among heavies, cavalry and
    /// artillery, any odd one to the heavies first, then the cavalry; and never fewer than the game's minimums. For an
    /// army of a family's pieces, which may lack whole classes (<see cref="OfFamily"/>), only the classes
    /// <paramref name="present"/>: what the others would have had shared evenly among the classes present but the
    /// leaders, in the order of <see cref="Classes"/>; among the leaders, if it has nothing else, as an Othello army of
    /// Evangelists (Proposed, 2026-11-20: so that its army fills its kingdom as another would, the budget allowing; a
    /// Checkers army, its Kings and a host of Men).
    /// </summary>
    public static ImmutableDictionary<PieceClass, int> TargetOf(
        [Required] QuickGame game,
        int count,
        ImmutableHashSet<PieceClass>? present = null
    )
    {
        int leaders = (count + PiecesPerLeader - 1) / PiecesPerLeader;
        int infantry = (count + 1) / 2;
        int rest = Math.Max(0, count - leaders - infantry);
        PieceClass[] others = [Heavy, Cavalry, Artillery];
        ImmutableDictionary<PieceClass, int> target = Classes.ToImmutableDictionary(
            pieceClass => pieceClass,
            pieceClass => Math.Max(
                game.Minimums.GetValueOrDefault(pieceClass),
                pieceClass switch
                {
                    Leader => leaders,
                    Infantry => infantry,
                    _ => (rest / others.Length) + (Array.IndexOf(others, pieceClass) < rest % others.Length ? 1 : 0),
                }
            )
        );
        return present is null ? target : Shared(target, present);
    }

    /// <summary>
    /// <paramref name="target"/>, the classes not <paramref name="present"/> none, what they had shared as
    /// <see cref="TargetOf"/> tells.
    /// </summary>
    private static ImmutableDictionary<PieceClass, int> Shared(
        ImmutableDictionary<PieceClass, int> target,
        ImmutableHashSet<PieceClass> present
    )
    {
        ImmutableList<PieceClass> others = [.. Classes.Where(each => each != Leader && present.Contains(each))];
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
    /// What the composition an army aims at (<see cref="TargetOf"/>, of <see cref="AimOf"/> pieces) costs, each piece
    /// at its class's average price (with no rivers, nor pieces a palace holds; at the board's prices), and
    /// <see cref="LeftOverPercent"/> more, to the nearest point (E2).
    /// </summary>
    public static int CompositionBudget([Required] QuickGame game)
    {
        ImmutableList<GrandPiece> eligible =
            Dealable(game with { Rivers = Rivers.None, HasPalacePieces = false, HasEdgePalaces = false });
        double sum = TargetOf(game, AimOf(game)).Sum(target => target.Value * Average(eligible, target.Key));
        return (int)Math.Round(sum * (100 + LeftOverPercent) / 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// The designer's formula: for each class, the average price of the pieces a quick army of the game may have of it
    /// (with no rivers, nor pieces a palace holds; at the board's prices), times the least the army has of the class;
    /// summed, and <see cref="LeftOverPercent"/> more, to the nearest point.
    /// </summary>
    public static int FormulaBudget([Required] QuickGame game)
    {
        ImmutableList<GrandPiece> eligible =
            Eligible(game with { Rivers = Rivers.None, HasPalacePieces = false, HasEdgePalaces = false });
        double sum = game.Minimums.Sum(minimum => minimum.Value * Average(eligible, minimum.Key));
        return (int)Math.Round(sum * (100 + LeftOverPercent) / 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// The average price of the pieces of the class among <paramref name="eligible"/>, every one of them, whatever it
    /// may promote into (the user, 2026-11-28: "Potential for promotion should not disqualify selection ... Not for any
    /// reason!"; those that might promote into a leader were left out till then, so that Palamedes was dealt a King and
    /// two Men of 288 points, a Man's class averaging 0); 0, if none. As the pieces are drawn, core and outliers
    /// (<see cref="Drawn{T}"/>): the core's average for <see cref="CoreShare"/> of it, the outliers' for the rest, so
    /// that the budget and each class's share of it leave room for the core pieces (the designer, 2026-12-03: "you may
    /// not be reserving enough for spending within each class").
    /// </summary>
    private static double Average(ImmutableList<GrandPiece> eligible, PieceClass pieceClass)
    {
        double all = Prices(_ => true).DefaultIfEmpty().Average();
        double core = Prices(Core.Contains).DefaultIfEmpty(all).Average();
        double outliers = Prices(id => !Core.Contains(id)).DefaultIfEmpty(all).Average();
        return (CoreShare * core) + ((1 - CoreShare) * outliers);

        IEnumerable<double> Prices(Func<PieceKindId, bool> isOf) =>
            eligible.Where(piece => piece.Class == pieceClass && isOf(piece.Id)).Select(piece => (double)piece.Value);
    }

    /// <summary>
    /// The most a piece added past the minimums may cost, from <see cref="FormulaEdition"/> on: its class's average
    /// and the bit left over (Proposed), so that the dearest pieces, as the Amazon, come very seldom.
    /// </summary>
    private static double MostAdded(ImmutableList<GrandPiece> eligible, PieceClass pieceClass) =>
        Average(eligible, pieceClass) * (100 + LeftOverPercent) / 100;

    private static readonly ImmutableList<PieceClass> Classes = [Leader, Heavy, Artillery, Cavalry, Infantry];

    /// <summary>
    /// The pieces a quick army may have: any not confined to a palace, though one may have powers along palace lines
    /// (Stated); those confined to one too, if the game's armies may hold them
    /// (<see cref="QuickGame.HasPalacePieces"/>, Stated 2026-11-13) and its kingdoms have room for a palace, or for one
    /// partly outside, if it may stand so (<see cref="QuickGame.HasEdgePalaces"/>); and any a river holds only if the
    /// game has rivers; and none come with an edition of the catalogue after the game's. Each at its price, the same on
    /// every board (<see cref="BoardPrices"/>).
    /// </summary>
    public static ImmutableList<GrandPiece> Eligible([Required] QuickGame game)
    {
        bool palaced = game.HasPalacePieces && !Centres(game).IsEmpty;
        return
        [
            .. BoardPrices.Catalogue(game.Edition).Where(piece =>
                piece.Edition <= game.Edition
                && piece.Restrictions.All(restriction => restriction.Terrain switch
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
    /// pieces); but not if the armies are alike, which no bot's family overrides (the user's word of 2026-11-20).
    /// </summary>
    public static ImmutableList<Placement> Dealt(
        [Required] QuickGame game,
        int seed,
        bool areAlike = false,
        int? budget = null,
        ImmutableList<string?>? families = null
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
                    Pick(game, random, areAlike ? null : families?.ElementAtOrDefault(seat)),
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
    /// them from <see cref="PalacesAnywhereEdition"/> on: any square of the kingdom a palace may stand about, at
    /// random, the first seat's for every seat if <paramref name="areAlike"/>; none, in a game dealt no palaces, or
    /// before, or whose kingdom has no room for one.
    /// Drawn apart from the armies, so that the rules find the same palaces the armies were laid out in.
    /// </summary>
    public static ImmutableList<ArmySquare> PalacesDealt([Required] QuickGame game, int seed, bool areAlike)
    {
        if (!game.HasPalaces || game.Edition < PalacesAnywhereEdition)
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

    public static ImmutableList<GrandPiece> Pick(
        [Required] QuickGame game,
        [Required] Random random,
        string? family = null
    )
    {
        if (game.Edition >= CompositionEdition)
        {
            ImmutableList<GrandPiece> dealable = Dealable(game);
            ImmutableList<GrandPiece> ofFamily = Led(DealableOf(game, family), dealable);
            ImmutableHashSet<PieceClass>? present = family is null ? null : [.. ofFamily.Select(piece => piece.Class)];
            // from BalancedEdition on, the user's order (2026-12-04, restated 2026-12-12): the kingdom filled to its
            // aim, the surplus spent on stronger pieces within their classes, and only then the squares left filled
            ImmutableList<GrandPiece> composed = game.Edition >= BalancedEdition
                ? Composed(
                    game,
                    ofFamily,
                    Upgraded(
                        game.Budget,
                        ofFamily,
                        Composed(game, ofFamily, [], random, present, AimOf(game)),
                        random,
                        TargetOf(game, AimOf(game), present),
                        IsAboveRecommended(game),
                        isBalanced: true,
                        isWithinOnly: true
                    ),
                    random,
                    present
                )
                : Composed(game, ofFamily, [], random, present);
            return Upgraded(
                game.Budget,
                ofFamily,
                composed,
                random,
                TargetOf(game, composed.Count, family is null ? null : [.. ofFamily.Select(piece => piece.Class)]),
                IsAboveRecommended(game),
                game.Edition >= BalancedEdition
            );
        }

        ImmutableList<GrandPiece> eligible = Eligible(game);

        int room = RoomOf(game);
        PieceClass[] order =
        [
            .. Classes.SelectMany(pieceClass =>
                Enumerable.Repeat(pieceClass, game.Minimums.GetValueOrDefault(pieceClass))
            ),
        ];
        random.Shuffle(order);
        ImmutableList<PieceClass> slots = [.. order];
        ImmutableList<GrandPiece> drawn = slots
            .Select((pieceClass, index) => (Class: pieceClass, Later: slots.Skip(index + 1)))
            .Aggregate(
                ImmutableList<GrandPiece>.Empty,
                (army, slot) => army.Add(
                    Drawn(
                        Within(
                            Fitting(eligible, army, room, game.Edition),
                            slot.Class,
                            LeftFor(game, eligible, army, slot.Class, [.. slot.Later])
                        ),
                        random
                    )
                )
            );
        return Filled(eligible, drawn, game, random);
    }

    /// <summary>
    /// Of <paramref name="eligible"/>, for an army of <paramref name="family"/>'s pieces, only that family's game's
    /// (<see cref="GrandPiece.IsOf(string, int)"/>, as in a game of <paramref name="edition"/>), none of a class it has
    /// none of: a Western army has no artillery, a Checkers
    /// army only Kings and Men (the user's word of 2026-11-20: "This game should reflect that").
    /// </summary>
    public static ImmutableList<GrandPiece> OfFamily(
        [Required] ImmutableList<GrandPiece> eligible,
        [Required] string family,
        int edition
    ) =>
        [.. eligible.Where(piece => piece.IsOf(family, edition))];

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
            : SmallBoards.Dealable(game, OfFamily(Eligible(game), family, game.Edition), keepsHemmed: true);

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
    /// (<see cref="Chaturaji2027Variant.BudgetDealer"/>). From <see cref="BalancedEdition"/> on
    /// (<paramref name="isBalanced"/>), the army's balance comes before spending across classes: what its lifts can
    /// take is left for them, and no piece rises across classes so that its infantry falls below the aim's.
    /// </summary>
    internal static ImmutableList<GrandPiece> Upgraded(
        int budget,
        [Required] ImmutableList<GrandPiece> eligible,
        [Required] ImmutableList<GrandPiece> army,
        [Required] Random random,
        [Required] ImmutableDictionary<PieceClass, int> aim,
        bool isAboveRecommended = false,
        bool isBalanced = false,
        bool isWithinOnly = false
    ) =>
        Raised(budget, eligible, army, random, aim, isAboveRecommended, isBalanced, isWithinOnly);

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
        bool isAboveRecommended,
        bool isBalanced,
        bool isWithinOnly
    )
    {
        Rung[] all = [.. eligible.Select(piece => new Rung(piece, PalaceConfinement.Confined.Contains(piece.Id)))];
        ILookup<PieceClass, Rung> rungs = all.ToLookup(rung => rung.Piece.Class);
        GrandPiece[] held = [.. army];
        HashSet<int> raised = [];
        // the least infantry a change across classes may leave, from BalancedEdition on: the aim's, or what the army
        // has, if it has less (a family with too little infantry to make up half)
        int? leastInfantry = isBalanced
            ? Math.Min(aim.GetValueOrDefault(Infantry), army.Count(piece => piece.Class == Infantry))
            : null;
        while (true)
        {
            int left = budget - held.Sum(each => each.Value);
            // what the lifts cannot take, from BalancedEdition on, which alone may be spent across classes
            int across = isBalanced ? left - LiftsOf(held) : left;
            List<(int At, GrandPiece Piece)> every = RisesWithin(rungs, held, left);

            // a core piece rises to a core piece, an outlier to an outlier, so the share the draw gave stays (the
            // designer, 2026-12-03: core pieces "around 80%", outliers "part of the game"); across, which shifts the
            // share (an army of six is above 80% with one outlier), only once that leaves more than a few points; and
            // then across classes, the changes that leave the army nearest its aim
            List<(int At, GrandPiece Piece)> within = isAboveRecommended
                ? every
                : [.. every.Where(each => IsWithin(held[each.At], each.Piece))];
            IReadOnlyList<(int At, GrandPiece Piece)> pool = within.Count > 0 ? within
                : left <= FewLeft ? []
                : every.Count > 0 ? every
                : isWithinOnly || across <= FewLeft ? []
                : Across(all, [.. held], left, aim, leastInfantry);
            if (pool.Count == 0)
            {
                if (!isWithinOnly
                    && across > FewLeft
                    && Paired(eligible, [.. held], left, aim, random, leastInfantry: leastInfantry) is { } paired)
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
    /// another that a palace holds.
    /// None, if no two pieces can. Only such swaps as <paramref name="may"/> allows, if given: a piece where it may
    /// stand, once the army is laid out (<see cref="SmallBoards"/>). None that leave the army less infantry than
    /// <paramref name="leastInfantry"/>, if given (<see cref="BalancedEdition"/>).
    /// </summary>
    internal static ImmutableList<GrandPiece>? Paired(
        [Required] ImmutableList<GrandPiece> eligible,
        [Required] ImmutableList<GrandPiece> army,
        int left,
        [Required] ImmutableDictionary<PieceClass, int> aim,
        [Required] Random random,
        Func<int, GrandPiece, bool>? may = null,
        int? leastInfantry = null
    )
    {
        int infantry = army.Count(IsInfantryPiece);
        ImmutableHashSet<PieceKindId> confined = PalaceConfinement.Confined;
        ImmutableList<(GrandPiece Piece, bool IsConfined)> rungs =
            [.. eligible.Select(piece => (piece, confined.Contains(piece.Id)))];
        (int At, GrandPiece Piece, int Gain)[] swaps =
        [
            .. army.SelectMany((held, index) =>
            {
                bool isConfined = confined.Contains(held.Id);
                return rungs
                    .Where(rung =>
                        rung.Piece.Id != held.Id
                        && rung.IsConfined == isConfined
                        && (may is null || may(index, rung.Piece))
                    )
                    .Select(rung => (index, rung.Piece, rung.Piece.Value - held.Value));
            }),
        ];

        // each swap's partners, those whose gain with its own is above nothing and no more than is left, found by
        // their gains, sorted once, not by trying every swap with every other (some 64 million, in a huge game's
        // army: the user's report d4421c07); in the order they were found in, so the same pair is drawn as before
        int[] byGain = [.. Enumerable.Range(0, swaps.Length).OrderBy(each => swaps[each].Gain)];
        int[] gains = [.. byGain.Select(each => swaps[each].Gain)];
        ImmutableList<(int First, GrandPiece FirstPiece, int Second, GrandPiece SecondPiece, int Gain)> pairs =
        [
            .. swaps.SelectMany(first =>
            {
                int from = LowerBound(gains, 1 - first.Gain);
                int to = LowerBound(gains, left - first.Gain + 1);
                return byGain[from..to]
                    .Where(each => swaps[each].At > first.At)
                    .Order()
                    .Select(each => swaps[each])
                    .Select(second => (first.At, first.Piece, second.At, second.Piece, first.Gain + second.Gain));
            }),
        ];
        if (leastInfantry is { } least)
        {
            pairs =
            [
                .. pairs.Where(pair =>
                    infantry
                    + InfantryGain(army[pair.First], pair.FirstPiece)
                    + InfantryGain(army[pair.Second], pair.SecondPiece)
                    >= Math.Min(least, infantry)
                ),
            ];
        }

        ImmutableList<(int First, GrandPiece FirstPiece, int Second, GrandPiece SecondPiece, int Gain)> nearest =
            Nearest(army, aim, pairs, pair => [(pair.First, pair.FirstPiece), (pair.Second, pair.SecondPiece)]);
        if (nearest.IsEmpty)
        {
            return null;
        }

        int most = nearest.Max(pair => pair.Gain);
        ImmutableList<(int First, GrandPiece FirstPiece, int Second, GrandPiece SecondPiece, int Gain)> best =
            [.. nearest.Where(pair => pair.Gain == most)];
        (int at, GrandPiece chosen, int other, GrandPiece otherChosen, _) = best[random.Next(best.Count)];
        return army.SetItem(at, chosen).SetItem(other, otherChosen);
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
    /// leaders, if one can; else into the leaders. None of an infantry piece that would leave the army less infantry
    /// than <paramref name="leastInfantry"/>, if given (<see cref="BalancedEdition"/>).
    /// </summary>
    private static ImmutableList<(int At, GrandPiece Piece)> Across(
        IReadOnlyList<Rung> rungs,
        ImmutableList<GrandPiece> army,
        int left,
        ImmutableDictionary<PieceClass, int> aim,
        int? leastInfantry
    )
    {
        bool mayLoseInfantry = leastInfantry is not { } least || army.Count(IsInfantryPiece) > least;
        ImmutableList<(int At, GrandPiece Piece)> moved =
            CheapestFirst(army, aim, Kept(RisesAcross(rungs, army, left, piece => piece.Class != Leader)));
        return moved.IsEmpty ? CheapestFirst(army, aim, Kept(RisesAcross(rungs, army, left, _ => true))) : moved;

        ImmutableList<(int At, GrandPiece Piece)> Kept(ImmutableList<(int At, GrandPiece Piece)> rises) =>
            mayLoseInfantry ? rises : [.. rises.Where(rise => !IsInfantryPiece(army[rise.At]))];
    }

    private static bool IsInfantryPiece(GrandPiece piece) => piece.Class == Infantry;

    /// <summary>
    /// The infantry an army gains, or loses, by <paramref name="held"/> swapped for <paramref name="by"/>.
    /// </summary>
    private static int InfantryGain(GrandPiece held, GrandPiece by) =>
        (IsInfantryPiece(by) ? 1 : 0) - (IsInfantryPiece(held) ? 1 : 0);

    /// <summary>
    /// What every lift <paramref name="army"/>'s pieces may be bought would cost, all together: what the lifts can take
    /// of a budget its pieces leave (<see cref="BalancedEdition"/>; the rules buy them once the army is laid out).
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
        if (kept.IsEmpty)
        {
            return [];
        }

        int least = kept.Min(each => each.Imbalance);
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

    /// <summary>Whether <paramref name="other"/> is of the group <paramref name="held"/> is, core or outlier.</summary>
    internal static bool IsWithin([Required] GrandPiece held, [Required] GrandPiece other) =>
        Core.Contains(held.Id) == Core.Contains(other.Id);

    /// <summary>
    /// <paramref name="army"/>, and the pieces <see cref="Next"/> adds to it, one at a time, while it adds one.
    /// </summary>
    private static ImmutableList<GrandPiece> Composed(
        QuickGame game,
        ImmutableList<GrandPiece> eligible,
        ImmutableList<GrandPiece> army,
        Random random,
        ImmutableHashSet<PieceClass>? present,
        int? most = null
    ) =>
        army.Count < (most ?? int.MaxValue)
        && Next(game, eligible, army, game.Budget - army.Sum(each => each.Value), random, present) is { } next
            ? Composed(game, eligible, army.Add(next), random, present, most)
            : army;

    /// <summary>
    /// The next piece for <paramref name="army"/>, from <see cref="CompositionEdition"/> on, with
    /// <paramref name="left"/> still to spend; none, once its kingdom is full or nothing more fits. While the army
    /// falls
    /// short of the composition it aims at (<see cref="TargetOf"/> of <see cref="AimOf"/>), a class it lacks, drawn
    /// as often as it is lacking; past that, a class it lacks for a kingdom full, or any class that fits, if it lacks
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
        ImmutableList<GrandPiece> fitting = Fitting(eligible, army, RoomOf(game), game.Edition);
        ImmutableList<PieceClass> aimed = Lacking(game, fitting, army, AimOf(game), present);
        // an army of a family's pieces, which the budget, reckoned from every class, may not buy a whole aim of, buys
        // as one past its aim does, keeping nothing back for pieces it may never afford (Proposed, 2026-11-20)
        bool isPast = aimed.IsEmpty || present is not null;
        ImmutableList<PieceClass> full = isPast ? Lacking(game, fitting, army, game.Cells, present) : aimed;
        // a kingdom with squares free once every class it may still be given has its share, as one whose throne holds
        // another piece, so that no leader can join it, takes any class that fits (#435: Morpheus left 75 points and a
        // square)
        ImmutableList<PieceClass> wanted = isPast && full.IsEmpty ? [.. fitting.Select(each => each.Class).Distinct()]
            : full;
        if (army.Count >= game.Cells || wanted.IsEmpty)
        {
            return null;
        }

        PieceClass drawn = wanted[random.Next(wanted.Count)];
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
        QuickGame game,
        ImmutableList<GrandPiece> fitting,
        ImmutableList<GrandPiece> army,
        int count,
        ImmutableHashSet<PieceClass>? present
    ) =>
    [
        .. TargetOf(game, count, present)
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
        ImmutableList<GrandPiece> group = [.. fits.Where(piece => Core.Contains(piece.Id) == isCore)];
        GrandPiece? stretched = fitting
            .Where(piece => piece.Class == pieceClass && Core.Contains(piece.Id) == isCore && piece.Value <= most)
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
        ImmutableList<T> core = [.. choices.Where(choice => Core.Contains(pieceOf(choice).Id))];
        ImmutableList<T> outliers = [.. choices.Where(choice => !Core.Contains(pieceOf(choice).Id))];
        bool isCore = random.NextDouble() < CoreShare;
        ImmutableList<T> drawn = (isCore && !core.IsEmpty) || outliers.IsEmpty ? core : outliers;
        return drawn[random.Next(drawn.Count)];
    }

    /// <summary>
    /// The most a slot may spend: what the budget leaves once the slots still to fill are paid for at their classes'
    /// cheapest. From <see cref="EvenSpreadEdition"/> on, only the slot's even share of that, past its class's
    /// cheapest (Stated 2026-11-13, the user's answer to OQ13: so that the first slots do not spend what the last
    /// needed, and dear pieces, like the Amazon, come very seldom).
    /// </summary>
    private static int LeftFor(
        QuickGame game,
        ImmutableList<GrandPiece> eligible,
        ImmutableList<GrandPiece> army,
        PieceClass pieceClass,
        ImmutableList<PieceClass> later
    )
    {
        int spent = army.Sum(piece => piece.Value);
        int left = game.Budget - spent - later.Sum(each => Cheapest(eligible, each).Value);
        int cheapest = Cheapest(eligible, pieceClass).Value;
        return game.Edition switch
        {
            < EvenSpreadEdition => left,
            < FormulaEdition => cheapest + (Math.Max(0, left - cheapest) / (later.Count + 1)),
            _ => Math.Min(
                left,
                Math.Max(
                    cheapest,
                    (int)Math.Round(
                        (game.Budget - spent) * Average(eligible, pieceClass)
                            / later.Add(pieceClass).Sum(each => Average(eligible, each)),
                        MidpointRounding.AwayFromZero
                    )
                )
            ),
        };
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
        bool Held(GrandPiece piece, int index) => IsHeld(piece, game.Edition, index != crowned);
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
        ImmutableList<ArmyPiece> balanced = Enumerable.Range(0, laid.Count).Aggregate(
            laid,
            (spread, index) => game.Edition >= ThroneKeptEdition && ClassOf(spread[index]) == Leader
                ? spread
                : Balanced(spread, index)
        );
        return SmallBoards.Placed(
            game,
            game.Edition >= CompositionEdition ? Crowned(balanced, seat) : balanced,
            DealableOf(game, family),
            game.Budget
        );
    }

    /// <summary>
    /// The army, the leader on <paramref name="seat"/> first: the throne is where an army's first leader starts, and
    /// from <see cref="CompositionEdition"/> on an army may have several.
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
    /// already: from <see cref="HeldLeadersEdition"/> on, a leader a palace holds too, but for the first, which holds
    /// the throne.
    /// </summary>
    internal static bool IsHeld(GrandPiece piece, int edition, bool hasLeader) =>
        IsHeld(piece)
        || (edition >= HeldLeadersEdition
            && hasLeader
            && piece.Class == Leader
            && PalaceConfinement.Confined.Contains(piece.Id));

    /// <summary>
    /// The pieces <paramref name="army"/> may still be given: those a palace holds only while its palace has room.
    /// </summary>
    private static ImmutableList<GrandPiece> Fitting(
        ImmutableList<GrandPiece> eligible,
        ImmutableList<GrandPiece> army,
        int room,
        int edition
    )
    {
        int held = army
            .Where((piece, index) => IsHeld(piece, edition, army.Take(index).Any(each => each.Class == Leader)))
            .Count();
        bool hasLeader = army.Any(piece => piece.Class == Leader);
        return held < room ? eligible : [.. eligible.Where(piece => !IsHeld(piece, edition, hasLeader))];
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

    private static bool IsInfantry(ArmyPiece piece) => ClassOf(piece) == Infantry;

    private static GrandPiece Drawn(IEnumerable<GrandPiece> pieces, Random random)
    {
        ImmutableList<GrandPiece> choices = [.. pieces];
        return choices[random.Next(choices.Count)];
    }

    private static ImmutableList<GrandPiece> Shuffled(IEnumerable<GrandPiece> pieces, Random random)
    {
        GrandPiece[] shuffled = [.. pieces];
        random.Shuffle(shuffled);
        return [.. shuffled];
    }

    /// <summary>
    /// The pieces of the class that cost no more than <paramref name="left"/>, what the budget leaves once the
    /// slots still to fill are paid for at their classes' cheapest; or, if none does, the class's cheapest alone.
    /// </summary>
    private static ImmutableList<GrandPiece> Within(
        ImmutableList<GrandPiece> eligible,
        PieceClass pieceClass,
        int left
    )
    {
        ImmutableList<GrandPiece> affordable =
            [.. eligible.Where(piece => piece.Class == pieceClass && piece.Value <= left)];
        return affordable.IsEmpty ? [Cheapest(eligible, pieceClass)] : affordable;
    }

    private static GrandPiece Cheapest(ImmutableList<GrandPiece> eligible, PieceClass pieceClass) =>
        eligible.Where(piece => piece.Class == pieceClass).MinBy(piece => piece.Value)!;

    /// <summary>The army, with pieces but leaders added at random while its kingdom has room and it can pay.</summary>
    private static ImmutableList<GrandPiece> Filled(
        ImmutableList<GrandPiece> eligible,
        ImmutableList<GrandPiece> army,
        QuickGame game,
        Random random
    )
    {
        int left = game.Budget - army.Sum(piece => piece.Value);
        ImmutableList<GrandPiece> affordable = army.Count < game.Cells
            ?
            [
                .. Fitting(eligible, army, RoomOf(game), game.Edition)
                    .Where(piece => piece.Class != Leader && piece.Value <= left)
                    .Where(piece => game.Edition < FormulaEdition || piece.Value <= MostAdded(eligible, piece.Class)),
            ]
            : [];
        return affordable.IsEmpty ? army : Filled(eligible, army.Add(Drawn(affordable, random)), game, random);
    }

    private static ArmyPiece At(GrandPiece piece, ArmySquare square) => new(piece.Id, square.Column, square.Row);
}
