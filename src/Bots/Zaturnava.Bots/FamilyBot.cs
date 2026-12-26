using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// A strong bot with a family of its own (the specification's D4: strong Grand Legions bots by family, each
/// preferring its game's pieces while playing well): it plays as Sage does, but its army is of its family's game's
/// pieces only (<see cref="PieceGuide.IsOf"/>: its own, and those it plays under other names, as Makruk the Western
/// Rook), none of a class its game has none of (the user's word of 2026-11-20: "Western Chess doesn't have artilary
/// ... This game should reflect that"). Drafting, it buys only those, and is done once it can buy none; it never has
/// its army filled at random, which might bring it others. In a game whose armies are dealt, its army is dealt so
/// (<see cref="BotProfile.Family"/>), unless every army is alike, a game it is not offered for.
/// </summary>
public sealed class FamilyBot : IBotPlaying
{
    private readonly SageBot _sage;
    private readonly string _family;

    private FamilyBot(BotProfile profile, string family, SageBot sage)
    {
        this.Profile = profile;
        this._family = family;
        this._sage = sage;
    }

    /// <summary>This family's bot, playing as <paramref name="sage"/> does, for a challenger to try a way.</summary>
    internal FamilyBot PlayingAs(SageBot sage) => new(this.Profile, this._family, sage);

    public BotProfile Profile { get; }

    /// <summary>One bot of each family, as the specification names them: a figure of each game's own lore.</summary>
    public static ImmutableList<FamilyBot> All([Required] Random random) =>
    [
        .. Families.Select(family =>
            new FamilyBot(
                new BotProfile(
                    family.Id,
                    family.Name,
                    $"{Article(Told(family.Family))} {Told(family.Family)} purist: drafts its army only of "
                        + $"{Told(family.Family)} pieces, then plays thoughtfully, weighing the whole board (points, "
                        + "pieces, leaders, prisoners, thrones, what could be taken next) and planning the rest of its "
                        + "turn, dice included.",
                    UsesAi: false
                )
                {
                    AsAlly = $"As strong as its {Told(family.Family)} pieces are in this game; steady, as Sage is.",
                    AsEnemy =
                        $"As strong as its {Told(family.Family)} pieces are in this game; punishes loose pieces.",
                    Family = family.Family,
                    Grade = BotGrade.Hard,
                },
                family.Family,
                SageOf(family.Family, random)
            )
        ),
    ];

    /// <summary>
    /// What each step her converters and their partners need to hold an enemy between them counts against Desdemona
    /// (<see cref="Hunting.Converges"/>): one (Proposed). Shipped 2026-12-26, as `desdemona-converging` won 73% of 200
    /// games against her at Grand Legions medium (95% from 66.5% to 78.7%) and her converters no longer stand still
    /// (the user's reports 32b59836, "Why are yellow and green both staying out of the game?", and f939cd61,
    /// "Desdemona still never moves").
    /// </summary>
    internal const double ConvergeStep = 1;

    /// <summary>
    /// How the family's bot weighs a position: as Sage does; the Othello-inspired family's converters drawing nearer,
    /// with help, to what they could convert (<see cref="ConvergeStep"/>).
    /// </summary>
    private static SageBot SageOf(string family, Random random) =>
        family == "Othello"
            ? new SageBot(
                random,
                Converging(SageWeights.Default),
                SageWeights.Learned.ToImmutableDictionary(weights => weights.Key, weights => Converging(weights.Value))
            )
            : new SageBot(random);

    private static SageWeights Converging(SageWeights weights) =>
        weights with { Hunting = weights.Hunting with { Converges = ConvergeStep } };

    /// <summary>
    /// The family, for people: Othello's pieces are only inspired by Othello, which has no such pieces (the user,
    /// 2026-12-22: "we should be accurate that these are Othello inspired pieces and not actual Othello pieces");
    /// Equus's are the horses, of every game.
    /// </summary>
    public static string Told(string family) =>
        family switch
        {
            "Othello" => "Othello-inspired",
            Equus => "horse",
            Cannons => "cannon",
            _ => family,
        };

    /// <summary>
    /// The horses' family, a family of no one game: the user, 2026-12-25, "New Bot: Equus. Under the hood, Equus
    /// should have a strong bot (e.g. Sage). His army should be entirely horse related pieces".
    /// </summary>
    private const string Equus = "Equus";

    /// <summary>
    /// The cannons' family, of no one game either: the user, 2026-12-25, "New Bot: Yossarian. Army is Cannons".
    /// </summary>
    private const string Cannons = "Cannons";

    /// <summary>"An" before a vowel, else "A".</summary>
    private static string Article(string word) => "AEIOU".Contains(word[0], StringComparison.Ordinal) ? "An" : "A";

    /// <summary>
    /// Each family, its bot's id and name (Proposed, 2026-11-20): Othello's, Desdemona, of the play the game is named
    /// for, its army all Evangelists (the user's word of 2026-11-20).
    /// </summary>
    internal static ImmutableList<(string Family, string Id, string Name)> Families { get; } =
    [
        ("Western", "philidor", "Philidor"),
        ("Xiangqi", "sun-tzu", "Sun Tzu"),
        ("Janggi", "yi-sun-sin", "Yi Sun-sin"),
        ("Shogi", "musashi", "Musashi"),
        ("Makruk", "naresuan", "Naresuan"),
        ("Checkers", "palamedes", "Palamedes"),
        ("Tafl", "ragnar", "Ragnar"),
        ("Fairy", "oberon", "Oberon"),
        ("Othello", "desdemona", "Desdemona"),
        (Equus, "equus", "Equus"),
        (Cannons, "yossarian", "Yossarian"),
    ];

    /// <summary>
    /// Whether it plays the ruleset: only one whose armies may be drafted, and of pieces of its family, as Grand
    /// Legions'; not Chaturaji 2027, say, where no Shogi or Tafl piece is to be had (the user's word of 2026-11-20:
    /// "Selecting bots should be limited to the bots which make sense for the game!").
    /// </summary>
    public bool Knows([Required] IRulesApplying rules) => rules.IsDraftable && FamiliesOf(rules).Contains(this._family);

    /// <summary>
    /// The families of the ruleset's pieces (<see cref="IRulesApplying.Families"/>), found once for each ruleset, as
    /// every listing of the bots asks it of every ruleset.
    /// </summary>
    private static ImmutableHashSet<string> FamiliesOf(IRulesApplying rules) =>
        Found.GetValue(rules, each => each.Families);

    private static readonly ConditionalWeakTable<IRulesApplying, ImmutableHashSet<string>> Found = [];

    public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        this._sage.Seize(request, cancellationToken);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        this._sage.Decide(this.Narrowed(request), cancellationToken);

    /// <summary>
    /// The request, its army kept to its family's pieces: drafting, never a piece of another's bought, nor the army
    /// filled at random. Buying, only its family's pieces; once it can buy none of them, only being done - never
    /// taking back what it drafted, nor moving its throne, which a draft all at once allows and Sage might do
    /// without end. Placing its palace or throne, as Sage would, but never filling at random. As is, out of the
    /// draft, or if that would leave it nothing to do.
    /// </summary>
    private DecisionRequest Narrowed(DecisionRequest request)
    {
        ImmutableList<GameAction> legal = request.LegalActions;
        ImmutableList<GameAction> own =
        [
            .. legal.OfType<DraftAction>().Where(draft => request.Rules.GuideOf(draft.Piece).IsOf(this._family)),
        ];
        bool isDrafting = legal.Any(action => action is FillArmyAction);
        bool isBuying = legal.Any(action => action is DraftAction or PassAction);
        ImmutableList<GameAction> kept = (own.IsEmpty, isDrafting, isBuying) switch
        {
            (false, _, _) => own,
            (_, true, true) => [.. legal.OfType<PassAction>()],
            (_, true, false) => [.. legal.Where(action => action is not FillArmyAction)],
            _ => legal,
        };
        return kept.IsEmpty ? request : request with { LegalActions = kept };
    }
}
