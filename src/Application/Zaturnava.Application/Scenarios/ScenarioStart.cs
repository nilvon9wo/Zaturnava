using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Scenarios;

/// <summary>
/// How a game begins, if not as its ruleset begins every game: from a <see cref="Scenario"/>, its first action,
/// which no ruleset sees, carrying the scenario whole, so that the game replays from the scenario as it was when
/// the game began, however its file changes since; or dealt anew (<see cref="IRulesApplying.Deal"/>), its first
/// action carrying the seed it was dealt by.
/// </summary>
public static class ScenarioStart
{
    public const string Kind = "scenario";

    /// <summary>The kind of the first action of a game dealt anew.</summary>
    public const string DealKind = "deal";

    /// <summary>
    /// The kind of the first action of a game neither dealt nor from a scenario, begun as the ruleset begins every game
    /// but as its creator set it: without dice (the user's request of 2026-11-19), or ending after so many idle rounds.
    /// </summary>
    public const string SetupKind = "setup";

    /// <summary>The argument of a game's first action saying it is played without dice.</summary>
    public const string DiceOffArgument = "dice-off";

    /// <summary>The argument of a game's first action saying how many idle rounds end it.</summary>
    private const string IdleRoundsArgument = "idle-rounds";

    /// <summary>The argument of a game's first action saying which seat opens a game without dice.</summary>
    private const string OpenerArgument = "opener";

    /// <summary>The argument of a game's first action saying a team with no leader left has lost.</summary>
    private const string LeadersArgument = "lost-without-leaders";

    /// <summary>The argument of a game's first action saying how many seconds idle pass a player's turn.</summary>
    private const string IdleTimeArgument = "idle-seconds";

    /// <summary>The argument of a game's first action saying how many of each army's rows are its start rows.</summary>
    private const string StartRowsArgument = "start-rows";

    /// <summary>
    /// The argument of a game's first action saying how many seconds it pauses when a person first may call a leader
    /// face-off.
    /// </summary>
    private const string FaceOffPauseArgument = "face-off-pause";

    /// <summary>
    /// The edition of a ruleset's pieces and rules a game dealt now is dealt from (<see cref="GameState.Edition"/>): 1,
    /// since Grand Legions gained the Checkers and Tafl pieces (2026-11-13); 2, since it gained mercenaries (the same
    /// day); 3, since its quick armies spread their budget evenly (the same day); 4, since it gained the Berolina
    /// Pawn, the Manchu Chariot and the Courier (the same day); 5, since its armies' budgets follow the designer's
    /// formula, and the pieces that take several at once are priced for it (the same day); 6, since a chain of jumps
    /// is played jump by jump (the same day); 7, since the Guard is priced as the Minister (the same day); 8, since a
    /// Xiangqi Elephant's river is the one where it stands, palace-bound pieces go home within their palace, and the
    /// Tafl custodians hold with allies and go berserk (2026-11-18); 9, since an army filled at random keeps the palace
    /// its player placed (2026-11-19); 10, since an army aims at a composition and a budget for it, its pieces drawn
    /// the rarer the further their price from their class's commonest (the same day); 11, since it gained the
    /// Evangelist (the same day); 12, since a second leader a palace holds starts in its palace (the same day); 13,
    /// since an army's palace is dealt anywhere in its kingdom, not always against the board's edge (the same day);
    /// 14, since a palace standing partly outside its kingdom leaves out the squares another army's could share (the
    /// same day); 15, since the Tafl King may leave the board on the move it reaches its far corner (the same day); 16,
    /// since it may leave at any point of its turn, using no die, as a piece is promoted (the same day); 17, since a
    /// hired mercenary goes home to where it was placed (2026-12-11; editions kept again so that games reported replay
    /// as they were played, the user's word of the same day); 18, since the Evangelist is Othello's alone, never dealt
    /// to a Fairy army (the same day); 19, since the Berolina Pawn, the Courier and the Manchu Chariot, pieces of
    /// chess variants, are Fairy pieces, never dealt a Western or Xiangqi purist (2026-12-12, report fe5753b8); 20,
    /// since an army dealt keeps its balance before it spends its budget, lifts before pieces turned into another
    /// class, its infantry never below its share (2026-12-12, Yi Sun-sin dealt no Soldier); 21, since a purist's army
    /// dealt buys no lifts but starts with what its pieces leave as score (2026-12-12, report 2629e224); 22, since an
    /// army is dealt by weight, core pieces 80% of all and the dearest outliers 5%, on a budget that pays for its aim
    /// at its classes' core prices and no more (2026-12-16, issue 668); 23, since an army fills its kingdom beyond its
    /// aim with pieces of any class while any fits, its classes' shares the least it has (2026-12-17); 24, since it
    /// gained the Evangelist's kin, the Missionary, the Abbot, the Apostle and the Prophet (the same day); 25, since an
    /// army of one family's pieces draws each class's pieces evenly, none set apart as core (2026-12-18, report
    /// 3b02ce43), has at least one of each of its pieces but its leaders where its kingdom holds them, on a budget that
    /// pays for that, no piece is raised away unless another of its kind stays but in an army dealt for stronger
    /// pieces, and every piece is at least a hundredth of its class's draws (the same day); 26, since the Man is
    /// infantry, moving on the infantry's die and promoted at the far edge as they are, artillery before (the same
    /// day); 27, since allies who both take part in a capture share its points (the same day); 28, since Shogi has a
    /// King, a Rook and a Bishop of its own, mercenaries, the Rook and Bishop promoting into the Dragon King and the
    /// Dragon Horse, and the Western King, Rook and Bishop are no longer Shogi's (2026-12-19, report 2e56492e); 29,
    /// since the Shogi Rook and Bishop promote in an enemy kingdom, and a Shogi piece may be promoted on a move that
    /// starts where it may be (the same day, open question Q1); 30, since Janggi has a Chariot of its own, the Rook no
    /// longer Janggi's, and the Chariot and the Janggi Cannon follow a palace's lines (2026-12-20, open question Q3);
    /// 31, since a class's pieces are dealt in tiers, core 45%, strong 25%, cheap 20%, rare 5%, weak 5% (that day); 32,
    /// since the Xiangqi Cannon is strong, not core, the Janggi Chariot core, not cheap, and the Janggi Cannon 9, its
    /// palace lines priced (that day); 33, since a piece that changed sides goes home to its new army's kingdom, and
    /// one that has stood its turns on a throne keeps its promotion off it (2026-12-22, reports 38e3ee80 and 83f9b455,
    /// open question Q4); 34, since the Witness, an Othello-inspired infantry piece converting one piece in each
    /// direction (2026-12-22, #740); 35, since the Man jumps backward too and the Checkers King flies, as an
    /// International Draughts king (2026-12-22, #742); 36, since a custodian that moves takes a piece against the
    /// board's edge or an empty corner (2026-12-22, #741); 37, since it takes a shieldwall too (2026-12-22, #741); 38,
    /// since the Checkers pieces execute an enemy they hem in (2026-12-22, #742); 39, since the Man and the Checkers
    /// King move as before 35 again, the Draughts Man and King, added, as they did from it, either Man promoting into
    /// either King (2026-12-23); 40, since Turkish draughts' Man and King may be dealt (2026-12-23); 41, since a piece
    /// keeps its chance to become a captured piece once it has stood on the far edge, and its throne turns while taken
    /// (2026-12-23, open question Q4); 42, since an army whose pieces on the board are all bound to a palace is in
    /// Desperation, and may take them out (2026-12-23, #722); 43, since a move takes a group of enemies it completely
    /// encircles, as in Copenhagen Hnefatafl, at least half its wall Tafl pieces (2026-12-23, #741); 44, since every
    /// game, of any edition, is dealt and played by the rules and prices as they are now, the edition kept only so that
    /// a report can be understood (2026-12-23, the user's word). A game dealt before says none, and is 0.
    /// </summary>
    public const int Edition = 44;

    private const string Argument = "scenario";
    private const string SeedArgument = "seed";
    private const string AlikeArgument = "alike";
    private const string TerrainArgument = "terrain";
    private const string PalacesArgument = "palaces";
    private const string PalacePiecesArgument = "palace-pieces";
    private const string EdgePalacesArgument = "edge-palaces";
    private const string EditionArgument = "edition";
    /// <summary>The argument of a game's first action saying its armies were drafted by its players.</summary>
    public const string DraftedArgument = "drafted";
    private const string BudgetArgument = "budget";
    private const string ArmyBudgetArgument = "army-budget";
    private const string DrafterArgument = "drafter";
    private const string SecretArgument = "secret";
    private const string HiddenFromAlliesArgument = "hidden-from-allies";
    private const string AllAtOnceArgument = "all-at-once";
    private const string SideArgument = "side";
    private const string HeightArgument = "height";
    private const string SidePromotionArgument = "side-promotion";
    private const string KingdomWidthArgument = "kingdom-width";
    private const string KingdomDepthArgument = "kingdom-depth";
    private const string ChosenTerrainArgument = "chosen-terrain";
    private const string FamiliesArgument = "families";
    private const string ReservesArgument = "reserves";

    /// <summary>
    /// A coin: one die of two sides, 1 for stronger, 2 for diverse
    /// (<see cref="ReservesOf(IDiceRolling, Surplus, int, int)"/>).
    /// </summary>
    private static readonly DiceRequest Coin = new(1, 2);

    /// <summary>One die of four sides, for what <see cref="SurplusUse.Surprise"/> chooses.</summary>
    private static readonly DiceRequest Surprise = new(1, 4);

    /// <summary>The argument of a game's first action keeping what its deal dealt (<see cref="KeptDeal"/>).</summary>
    public const string KeptArgument = "kept";

    /// <summary>
    /// The argument of a drafted game's first action keeping its armies as drafted, once the draft is over
    /// (<see cref="DraftKept"/>).
    /// </summary>
    public const string KeptDraftArgument = "kept-draft";

    /// <summary>
    /// The argument of a drafted game's first action saying how many actions drafted the armies it keeps.
    /// </summary>
    private const string DraftActionsArgument = "draft-actions";

    /// <summary>The roll that seeds a game dealt anew: one die of as many sides as a seed may be.</summary>
    private static readonly DiceRequest SeedRoll = new(1, int.MaxValue - 1);

    /// <summary>Whether the action begins the game, rather than being played in it.</summary>
    public static bool IsStart([Required] ActionDescriptor action) => action.Kind is Kind or DealKind or SetupKind;

    /// <summary>The first action of a game begun as its ruleset begins every game, but without dice.</summary>
    public static ActionDescriptor WithoutDice() => SetUp(new GameChoices(AreDiceOff: true))!;

    /// <summary>
    /// The first action of a game begun as its ruleset begins every game, but as its creator set it
    /// (<paramref name="choices"/>). None, if they set nothing, for a game begun as every game is.
    /// </summary>
    public static ActionDescriptor? SetUp([Required] GameChoices choices) =>
        choices.IsNone
            ? null
            : Chosen(new ActionDescriptor(SetupKind, ImmutableSortedDictionary<string, string>.Empty), choices);

    /// <summary>
    /// The game's first action, dealing it as <paramref name="deal"/> did, but set up as <paramref name="choices"/>
    /// say, whatever the game it dealt chose: without dice, or with them; ending after so many idle rounds, if set;
    /// opened by the seat they name, if any, without dice; lost by a team with no leader left, if they say so;
    /// each player's turn passing after so many seconds idle, if set; so many of each army's rows its start rows,
    /// if set; and pausing so many seconds for a face-off, if set.
    /// </summary>
    public static ActionDescriptor Chosen([Required] ActionDescriptor deal, [Required] GameChoices choices) =>
        deal with
        {
            Arguments = new (string Name, string? Value)[]
            {
                (DiceOffArgument, choices.AreDiceOff ? ActionDescriptor.Flag(true) : null),
                (IdleRoundsArgument, choices.IdleRounds?.ToString(CultureInfo.InvariantCulture)),
                (OpenerArgument, choices.AreDiceOff ? choices.Opener?.ToString(CultureInfo.InvariantCulture) : null),
                (LeadersArgument, choices.IsLostWithoutLeaders ? ActionDescriptor.Flag(true) : null),
                (IdleTimeArgument, choices.IdleSeconds?.ToString(CultureInfo.InvariantCulture)),
                (StartRowsArgument, choices.StartRows?.ToString(CultureInfo.InvariantCulture)),
                (FaceOffPauseArgument, choices.FaceOffPause?.ToString(CultureInfo.InvariantCulture)),
            }.Aggregate(deal.Arguments, (arguments, chosen) => Set(arguments, chosen.Name, chosen.Value)),
        };

    /// <summary>
    /// How long the game the first of <paramref name="actions"/> began pauses when a person first may call a leader
    /// face-off, if its creator set it; none, if not.
    /// </summary>
    public static TimeSpan? FaceOffPauseOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind or SetupKind } first
        && first.Arguments.TryGetValue(FaceOffPauseArgument, out string? seconds)
            ? TimeSpan.FromSeconds(int.Parse(seconds, CultureInfo.InvariantCulture))
            : null;

    /// <summary>
    /// How many of each army's rows are its start rows in the game the first of <paramref name="actions"/> began, if
    /// its creator set it; none, if not.
    /// </summary>
    public static int? StartRowsOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind or SetupKind } first
        && first.Arguments.TryGetValue(StartRowsArgument, out string? rows)
            ? int.Parse(rows, CultureInfo.InvariantCulture)
            : null;

    /// <summary>
    /// How long a player may be idle, deciding, in the game the first of <paramref name="actions"/> began, before
    /// their turn passes, if its creator set it; none, if not.
    /// </summary>
    public static TimeSpan? IdleTimeOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind or SetupKind } first
        && first.Arguments.TryGetValue(IdleTimeArgument, out string? seconds)
            ? TimeSpan.FromSeconds(int.Parse(seconds, CultureInfo.InvariantCulture))
            : null;

    /// <summary>Whether the first of <paramref name="actions"/> began a game a leaderless team loses.</summary>
    public static bool IsLostWithoutLeaders([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind or SetupKind } first
        && first.Arguments.ContainsKey(LeadersArgument);

    /// <summary>
    /// The arguments with <paramref name="name"/> set to <paramref name="value"/>, or without it, if none.
    /// </summary>
    private static ImmutableSortedDictionary<string, string> Set(
        ImmutableSortedDictionary<string, string> arguments,
        string name,
        string? value
    ) =>
        value is null ? arguments.Remove(name) : arguments.SetItem(name, value);

    /// <summary>
    /// The seat that opens the game the first of <paramref name="actions"/> began without dice, if it says.
    /// </summary>
    public static int? OpenerOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind or SetupKind } first
        && first.Arguments.TryGetValue(OpenerArgument, out string? seat)
            ? int.Parse(seat, CultureInfo.InvariantCulture)
            : null;

    /// <summary>Whether the first of <paramref name="actions"/> began the game without dice.</summary>
    public static bool AreDiceOff([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind or SetupKind } first
        && first.Arguments.ContainsKey(DiceOffArgument);

    /// <summary>
    /// How many idle rounds end the game the first of <paramref name="actions"/> began, if it set them.
    /// </summary>
    public static int? IdleRoundsOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind or SetupKind } first
        && first.Arguments.TryGetValue(IdleRoundsArgument, out string? rounds)
            ? int.Parse(rounds, CultureInfo.InvariantCulture)
            : null;

    /// <summary>
    /// The first action of a game dealt by a seed <paramref name="dice"/> roll, its terrain and palaces too: every army
    /// alike, if <paramref name="areAlike"/>, which a game dealt before armies could be alike never says; nor does one
    /// dealt before terrain was say that its terrain is, nor one dealt before palaces were that its palaces are, nor
    /// one dealt before they could be that its armies may hold the pieces a palace holds, nor one dealt before they
    /// could that a palace may stand partly outside a kingdom too small for it; and the edition of the pieces it is
    /// dealt from (<see cref="Edition"/>), which one dealt before there was another never says. Its
    /// armies drafted by its players, not dealt, if <paramref name="drafting"/> says how
    /// (<see cref="IRulesApplying.Drafted"/>): its budget and its one drafter, if it sets them. On a board of
    /// <paramref name="board"/>'s size, if its creator set one (<see cref="IRulesApplying.Sized"/>). Its pieces
    /// promoted at the far edge promoted at the edge to their right too, if <paramref name="promotesAtSide"/>
    /// (<see cref="GameState.PromotesAtSide"/>). Its armies dealt, not drafted, each spending
    /// <paramref name="budget"/>, if its creator set one. Its terrain, as far as they chose it
    /// (<paramref name="terrain"/>), the rest dealt. Each seat's army of the family of pieces
    /// <paramref name="families"/> names for it, by seat, if any (a bot's own). Each keeping back what
    /// <paramref name="reserves"/> says, by seat, of what its pieces leave, to start as its score
    /// (<see cref="ReservesOf(IDiceRolling, Surplus, int, int)"/>), if any. Set up otherwise as
    /// <paramref name="choices"/> say, if any.
    /// </summary>
    public static ActionDescriptor Dealt(
        [Required] IDiceRolling dice,
        bool areAlike = false,
        DraftSettings? drafting = null,
        BoardSize? board = null,
        bool promotesAtSide = false,
        int? budget = null,
        GameChoices? choices = null,
        TerrainChoice? terrain = null,
        ImmutableList<string?>? families = null,
        ImmutableList<int>? reserves = null
    ) =>
        Chosen(
            Reserved(
                Familied(
                    Terrained(DealtWithDice(dice, areAlike, drafting, board, promotesAtSide, budget), terrain),
                    families
                ),
                drafting is null ? reserves : null
            ),
            choices ?? GameChoices.None
        );

    /// <summary>
    /// The deal, what each seat keeps back told, by seat, if any seat keeps any or is dealt for stronger pieces.
    /// </summary>
    private static ActionDescriptor Reserved(ActionDescriptor deal, ImmutableList<int>? reserves) =>
        reserves is { } kept && kept.Any(reserve => reserve != 0)
            ? deal with
            {
                Arguments = deal.Arguments.Add(
                    ReservesArgument,
                    string.Join(',', kept.Select(reserve => reserve.ToString(CultureInfo.InvariantCulture)))
                ),
            }
            : deal;

    /// <summary>
    /// What each seat keeps back of what its pieces leave, by seat, as the first of <paramref name="actions"/> dealt
    /// it; none, if it says none.
    /// </summary>
    public static ImmutableList<int>? ReservesOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind } first
        && first.Arguments.TryGetValue(ReservesArgument, out string? reserves)
            ? [.. reserves.Split(',').Select(reserve => int.Parse(reserve, CultureInfo.InvariantCulture))]
            : null;

    /// <summary>
    /// What each of <paramref name="seats"/> keeps back of what its pieces leave, as <paramref name="surplus"/> says:
    /// <see cref="IRulesApplying.StrongerReserve"/>, for an army dealt for stronger pieces; the most starting points
    /// (or the <paramref name="recommended"/>), for a diverse one; at random, by a coin, once for every seat or for
    /// each apart; or by any of those, at random, for a surprise.
    /// </summary>
    public static ImmutableList<int> ReservesOf(
        [Required] IDiceRolling dice,
        [Required] Surplus surplus,
        int recommended,
        int seats
    )
    {
        int most = Math.Max(0, surplus.MostStartingPoints ?? recommended);
        SurplusUse use = surplus.Use == SurplusUse.Surprise
            ? (SurplusUse)(dice.Roll(Surprise)[0] - 1) // Stronger, Diverse, Random or RandomEach
            : surplus.Use;
        int Flipped() => dice.Roll(Coin)[0] == 1 ? IRulesApplying.StrongerReserve : most;
        int once = use == SurplusUse.Random ? Flipped() : 0;
        return
        [
            .. Enumerable.Range(0, seats).Select(_ => use switch
            {
                SurplusUse.Stronger => IRulesApplying.StrongerReserve,
                SurplusUse.Random => once,
                SurplusUse.RandomEach => Flipped(),
                _ => most,
            }),
        ];
    }

    /// <summary>The deal, each seat's family told, by seat, "-" for none, if any seat has one.</summary>
    private static ActionDescriptor Familied(ActionDescriptor deal, ImmutableList<string?>? families) =>
        families is { } named && named.Any(family => family is not null)
            ? deal with
            {
                Arguments = deal.Arguments.Add(
                    FamiliesArgument,
                    string.Join(',', named.Select(family => family ?? NoFamily))
                ),
            }
            : deal;

    private const string NoFamily = "-";

    /// <summary>Each seat's family of pieces, as the first of <paramref name="actions"/> dealt it, if any.</summary>
    public static ImmutableList<string?>? FamiliesOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind } first
        && first.Arguments.TryGetValue(FamiliesArgument, out string? families)
            ? [.. families.Split(',').Select(family => family == NoFamily ? null : family)]
            : null;

    /// <summary>The deal, its terrain set as far as <paramref name="terrain"/> chose it, if it chose any.</summary>
    private static ActionDescriptor Terrained(ActionDescriptor deal, TerrainChoice? terrain) =>
        terrain is { Mask: not 0 } chosen
            ? deal with
            {
                Arguments = deal.Arguments.Add(
                    ChosenTerrainArgument,
                    string.Create(CultureInfo.InvariantCulture, $"{chosen.Mask}:{chosen.Value & chosen.Mask}")
                ),
            }
            : deal;

    private static ActionDescriptor DealtWithDice(
        IDiceRolling dice,
        bool areAlike,
        DraftSettings? drafting,
        BoardSize? board,
        bool promotesAtSide,
        int? budget
    )
    {
        ImmutableSortedDictionary<string, string> seeded = ImmutableSortedDictionary<string, string>.Empty
            .Add(SeedArgument, dice.Roll(SeedRoll)[0].ToString(CultureInfo.InvariantCulture))
            .Add(TerrainArgument, ActionDescriptor.Flag(true))
            .Add(PalacesArgument, ActionDescriptor.Flag(true))
            .Add(PalacePiecesArgument, ActionDescriptor.Flag(true))
            .Add(EdgePalacesArgument, ActionDescriptor.Flag(true))
            .Add(EditionArgument, Edition.ToString(CultureInfo.InvariantCulture));
        ImmutableSortedDictionary<string, string> alike =
            areAlike ? seeded.Add(AlikeArgument, ActionDescriptor.Flag(true)) : seeded;
        ImmutableSortedDictionary<string, string> sided =
            promotesAtSide ? alike.Add(SidePromotionArgument, ActionDescriptor.Flag(true)) : alike;
        ImmutableSortedDictionary<string, string> sized = board is null ? sided : Sizing(sided, board);
        return new ActionDescriptor(
            DealKind,
            (drafting, budget) switch
            {
                ({ } drafted, _) => Drafting(sized, drafted),
                (null, { } spent) => sized.Add(ArmyBudgetArgument, spent.ToString(CultureInfo.InvariantCulture)),
                _ => sized,
            }
        );
    }

    /// <summary>
    /// What of its terrain the creator of the game the first of <paramref name="actions"/> dealt chose, if any.
    /// </summary>
    public static TerrainChoice? TerrainOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind } first
        && first.Arguments.TryGetValue(ChosenTerrainArgument, out string? chosen)
            ? new TerrainChoice(
                int.Parse(chosen.Split(':')[0], CultureInfo.InvariantCulture),
                int.Parse(chosen.Split(':')[1], CultureInfo.InvariantCulture)
            )
            : null;

    /// <summary>
    /// What each army of the game the first of <paramref name="actions"/> dealt has to spend on its pieces, by
    /// <paramref name="rules"/>: the draft's budget, or the deal's, as its creator set it, else the ruleset's at the
    /// board's size; none, for a game not dealt, or begun from a scenario.
    /// </summary>
    public static int? SpentOf([Required] ImmutableList<ActionDescriptor> actions, [Required] IRulesApplying rules) =>
        actions.FirstOrDefault() is { Kind: DealKind }
            ? DraftingOf(actions)?.Budget ?? ArmyBudgetOf(actions) ?? RulesOf(actions, rules).DraftBudget
            : null;

    /// <summary>What each army dealt by the first of <paramref name="actions"/> spends, if set.</summary>
    public static int? ArmyBudgetOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind } first
        && first.Arguments.TryGetValue(ArmyBudgetArgument, out string? budget)
            ? int.Parse(budget, CultureInfo.InvariantCulture)
            : null;

    private static ImmutableSortedDictionary<string, string> Sizing(
        ImmutableSortedDictionary<string, string> arguments,
        BoardSize board
    )
    {
        ImmutableSortedDictionary<string, string> sized = arguments
            .Add(SideArgument, board.Width.ToString(CultureInfo.InvariantCulture))
            .Add(KingdomWidthArgument, board.KingdomWidth.ToString(CultureInfo.InvariantCulture))
            .Add(KingdomDepthArgument, board.KingdomDepth.ToString(CultureInfo.InvariantCulture));
        return board.Height == board.Width
            ? sized
            : sized.Add(HeightArgument, board.Height.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// The board's size the first of <paramref name="actions"/> set; none, if it set none. Its side is its width, and
    /// its height too, unless it says another (as a game set before boards could be other than square never does).
    /// </summary>
    public static BoardSize? BoardOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind } first
        && first.Arguments.TryGetValue(SideArgument, out string? side)
            ? new BoardSize(
                int.Parse(side, CultureInfo.InvariantCulture),
                int.Parse(first.Arguments.GetValueOrDefault(HeightArgument, side), CultureInfo.InvariantCulture),
                int.Parse(first.Arguments[KingdomWidthArgument], CultureInfo.InvariantCulture),
                int.Parse(first.Arguments[KingdomDepthArgument], CultureInfo.InvariantCulture)
            )
            : null;

    /// <summary>
    /// The rules a game of these actions is played by: <paramref name="rules"/> on the board's size its first set, if
    /// any; else as they are.
    /// </summary>
    /// <exception cref="ArgumentException">The rules may not be played at that size.</exception>
    public static IRulesApplying RulesOf(
        [Required] ImmutableList<ActionDescriptor> actions,
        [Required] IRulesApplying rules
    ) =>
        BoardOf(actions) is { } board
            ? rules.Sized(board)
                ?? throw new ArgumentException($"{rules.Name} is not played on {board}.", nameof(actions))
            : rules;

    private static ImmutableSortedDictionary<string, string> Drafting(
        ImmutableSortedDictionary<string, string> arguments,
        DraftSettings drafting
    )
    {
        ImmutableSortedDictionary<string, string> drafted = arguments.Add(DraftedArgument, ActionDescriptor.Flag(true));
        ImmutableSortedDictionary<string, string> budgeted = drafting.Budget is { } budget
            ? drafted.Add(BudgetArgument, budget.ToString(CultureInfo.InvariantCulture))
            : drafted;
        ImmutableSortedDictionary<string, string> secret = drafting switch
        {
            { IsSecret: true, IsHiddenFromAllies: true } => budgeted
                .Add(SecretArgument, ActionDescriptor.Flag(true))
                .Add(HiddenFromAlliesArgument, ActionDescriptor.Flag(true)),
            { IsSecret: true } => budgeted.Add(SecretArgument, ActionDescriptor.Flag(true)),
            _ => budgeted,
        };
        return drafting switch
        {
            { Drafter: { } drafter } => secret.Add(
                DrafterArgument,
                drafter.Value.ToString(CultureInfo.InvariantCulture)
            ),
            { IsSimultaneous: true } => secret.Add(AllAtOnceArgument, ActionDescriptor.Flag(true)),
            _ => secret,
        };
    }

    /// <summary>Whether the first of <paramref name="actions"/> had the armies drafted by the players.</summary>
    public static bool IsDrafted([Required] ImmutableList<ActionDescriptor> actions) =>
        DraftingOf(actions) is not null;

    /// <summary>
    /// How the first of <paramref name="actions"/> had the armies drafted, its budget and its one drafter, if it set
    /// them, whether in secret, from allies too, and whether all at once (a game begun before drafting could be never
    /// says so, and was drafted in turn); none, if they were not drafted.
    /// </summary>
    public static DraftSettings? DraftingOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind } first && first.Arguments.ContainsKey(DraftedArgument)
            ? new DraftSettings(
                first.Arguments.TryGetValue(BudgetArgument, out string? budget)
                    ? int.Parse(budget, CultureInfo.InvariantCulture)
                    : null,
                first.Arguments.TryGetValue(DrafterArgument, out string? drafter)
                    ? new SeatId(int.Parse(drafter, CultureInfo.InvariantCulture))
                    : null
            )
            {
                IsSecret = first.Arguments.ContainsKey(SecretArgument),
                IsHiddenFromAllies = first.Arguments.ContainsKey(HiddenFromAlliesArgument),
                IsSimultaneous = first.Arguments.ContainsKey(AllAtOnceArgument),
            }
            : null;

    /// <summary>Whether the first of <paramref name="actions"/> dealt every army alike.</summary>
    public static bool AreAlike([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind } first && first.Arguments.ContainsKey(AlikeArgument);

    /// <summary>
    /// The id of the scenario the first of <paramref name="actions"/> starts from, so that it may be played again;
    /// null if it starts from none, or from one set up before scenarios had ids.
    /// </summary>
    public static string? ScenarioIdOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: Kind } first && ScenarioOf(first).Id is { Length: > 0 } id ? id : null;

    /// <summary>
    /// Whether the first of <paramref name="actions"/> starts the game from a scenario, with an id or not.
    /// </summary>
    public static bool IsScenario([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: Kind };

    public static ActionDescriptor Describe([Required] Scenario scenario) =>
        new(
            Kind,
            ImmutableSortedDictionary<string, string>.Empty
                .Add(Argument, JsonSerializer.Serialize(scenario, JsonSerializerOptions.Web))
        );

    /// <summary>
    /// Where a game of these actions starts: as the scenario its first carries, if any; as dealt by the seed it
    /// carries, if it is dealt; else as new; without dice, if it says so; and, if it keeps its armies as drafted
    /// (<see cref="DraftKept"/>), with its draft over, as it ended.
    /// </summary>
    public static GameState StateOf(
        [Required] ImmutableList<ActionDescriptor> actions,
        [Required] IRulesApplying rules
    )
    {
        GameState begun = Begun(actions, rules);
        if (actions.FirstOrDefault() is not { Kind: DealKind } first
            || !first.Arguments.TryGetValue(KeptDraftArgument, out string? kept))
        {
            return begun;
        }

        KeptDeal draft = KeptDeal.Parsed(kept);
        return rules.DraftKept(draft.Placed(begun), draft.UnspentBySeat);
    }

    /// <summary>
    /// Whether the action at <paramref name="index"/> of a game's <paramref name="actions"/> is replayed after where
    /// it starts (<see cref="StateOf"/>): not one that begins the game, nor one of the picks that drafted armies it
    /// keeps as drafted.
    /// </summary>
    public static bool IsReplayed([Required] ImmutableList<ActionDescriptor> actions, int index) =>
        !IsStart(actions[index]) && (index == 0 || index > KeptDraftActionsOf(actions));

    /// <summary>
    /// How many actions, after the first, drafted the armies the game of <paramref name="actions"/> (one at least)
    /// keeps as drafted (<see cref="DraftKept"/>); none, if it keeps none.
    /// </summary>
    public static int KeptDraftActionsOf([Required] ImmutableList<ActionDescriptor> actions) =>
        actions[0].Arguments.TryGetValue(DraftActionsArgument, out string? count)
            ? int.Parse(count, CultureInfo.InvariantCulture)
            : 0;

    /// <summary>
    /// Whether the game the first of <paramref name="actions"/> began keeps its armies as drafted, or has none to
    /// keep: it was not drafted.
    /// </summary>
    public static bool IsDraftKept([Required] ImmutableList<ActionDescriptor> actions) =>
        DraftingOf(actions) is null || actions[0].Arguments.ContainsKey(KeptDraftArgument);

    /// <summary>
    /// The actions of a game whose armies its players drafted, its first keeping the armies as drafted, once the draft
    /// is over, and how many actions drafted them, so that the game replays from them however the prices change after
    /// (the user, 2026-11-29: "I really don't see why changing prices should stop in progress games from playing");
    /// as they are, if the game was not drafted, its draft goes on, or it keeps its armies already.
    /// </summary>
    public static ImmutableList<ActionDescriptor> DraftKept(
        [Required] ImmutableList<ActionDescriptor> actions,
        [Required] IRulesApplying offered
    )
    {
        if (IsDraftKept(actions))
        {
            return actions;
        }

        IRulesApplying rules = RulesOf(actions, offered);
        GameState state = StateOf(actions, rules);
        int drafted = 1;
        while (drafted < actions.Count && state.Draft is not null)
        {
            state = rules.Apply(state, rules.Parse(actions[drafted])).State;
            drafted++;
        }

        return state.Draft is not null
            ? actions
            : actions.SetItem(
                0,
                actions[0] with
                {
                    Arguments = actions[0].Arguments
                        .SetItem(KeptDraftArgument, KeptDeal.Of(state).Serialized())
                        .SetItem(DraftActionsArgument, (drafted - 1).ToString(CultureInfo.InvariantCulture)),
                }
            );
    }

    private static GameState Begun(ImmutableList<ActionDescriptor> actions, IRulesApplying rules)
    {
        GameState state = actions.FirstOrDefault() switch
        {
            { Kind: Kind } first => StateFrom(ScenarioOf(first), rules),
            { Kind: DealKind } first => DealtBy(
                rules,
                int.Parse(first.Arguments[SeedArgument], CultureInfo.InvariantCulture),
                actions
            ),
            _ => rules.CreateInitialState(),
        };
        GameState idled = IdleRoundsOf(actions) is { } rounds ? state with { IdleRounds = rounds } : state;
        GameState opened = OpenerOf(actions) is { } opener ? idled with { Opener = new SeatId(opener) } : idled;
        GameState led = opened with
        {
            IsLostWithoutLeaders = IsLostWithoutLeaders(actions),
            StartRows = StartRowsOf(actions),
        };
        return AreDiceOff(actions) ? rules.WithoutDice(led) : led;
    }

    /// <summary>
    /// The game dealt by <paramref name="seed"/>, its armies then drafted by its players, if so begun.
    /// </summary>
    private static GameState DealtBy(IRulesApplying rules, int seed, ImmutableList<ActionDescriptor> actions)
    {
        GameState dealt = Fresh(rules, seed, actions);
        GameState kept = actions[0].Arguments.TryGetValue(KeptArgument, out string? deal)
            ? KeptDeal.Parsed(deal).Applied(dealt)
            : dealt;
        return DraftingOf(actions) is { } drafting ? rules.Drafted(kept, seed, drafting) : kept;
    }

    /// <summary>
    /// The deal <paramref name="deal"/> began, with what it dealt kept in it (<see cref="KeptDeal"/>), so that the game
    /// replays as it was dealt however dealing changes; as it is, if it is no deal, or keeps its deal already.
    /// </summary>
    public static ActionDescriptor Kept([Required] ActionDescriptor deal, [Required] IRulesApplying rules) =>
        deal.Kind == DealKind && !deal.Arguments.ContainsKey(KeptArgument)
            ? deal with
            {
                Arguments = deal.Arguments.Add(
                    KeptArgument,
                    KeptDeal.Of(
                        Fresh(rules, int.Parse(deal.Arguments[SeedArgument], CultureInfo.InvariantCulture), [deal])
                    ).Serialized()
                ),
            }
            : deal;

    /// <summary>Whether the game the first of <paramref name="actions"/> dealt keeps what it dealt.</summary>
    public static bool IsKept([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is not { Kind: DealKind } first || first.Arguments.ContainsKey(KeptArgument);

    /// <summary>The game as <paramref name="seed"/> deals it now, before any draft.</summary>
    private static GameState Fresh(IRulesApplying rules, int seed, ImmutableList<ActionDescriptor> actions) =>
        rules.Deal(
            rules.CreateInitialState(),
            seed,
            AreAlike(actions),
            actions[0].Arguments.ContainsKey(TerrainArgument),
            actions[0].Arguments.ContainsKey(PalacesArgument),
            actions[0].Arguments.ContainsKey(PalacePiecesArgument),
            actions[0].Arguments.ContainsKey(EdgePalacesArgument),
            actions[0].Arguments.TryGetValue(EditionArgument, out string? edition)
                ? int.Parse(edition, CultureInfo.InvariantCulture)
                : 0,
            ArmyBudgetOf(actions),
            TerrainOf(actions),
            FamiliesOf(actions),
            ReservesOf(actions)
        ) with
        {
            PromotesAtSide = PromotesAtSide(actions),
        };

    /// <summary>
    /// Whether the first of <paramref name="actions"/> had pieces promoted at the far edge promoted at the edge to
    /// their right too.
    /// </summary>
    public static bool PromotesAtSide([Required] ImmutableList<ActionDescriptor> actions) =>
        actions.FirstOrDefault() is { Kind: DealKind } first && first.Arguments.ContainsKey(SidePromotionArgument);

    /// <summary>
    /// A new game of the ruleset, set up as the scenario says. Each piece is given the id of a piece of its seat
    /// and kind that a new game has, in turn, so that it has that piece's home; any more than a new game has
    /// are given ids of their own.
    /// </summary>
    /// <exception cref="InvalidScenarioException">It names a cell, seat or kind of piece the ruleset lacks.</exception>
    public static GameState StateFrom([Required] Scenario scenario, [Required] IRulesApplying rules)
    {
        GameState initial = rules.CreateInitialState();
        ScenarioNames names = new(rules, initial);
        ImmutableList<(SeatId Owner, PieceKindId Kind)> standing = [.. scenario.Pieces.Values.Select(names.PieceOf)];
        ImmutableList<(SeatId Owner, PieceKindId Kind)> held =
            [.. scenario.Prisoners.Select(prisoner => names.PieceOf(prisoner.Piece))];
        ImmutableList<Piece> pieces = Identified(initial, standing.AddRange(held));
        Position position = scenario.Pieces.Keys
            .Zip(pieces)
            .Aggregate(Position.Empty, (board, placed) => board.Place(names.CellOf(placed.First), placed.Second));
        return initial with
        {
            Position = position,
            DecidingSeat = scenario.Turn is { } turn ? names.SeatOf(turn) : initial.Seats[0].Id,
            TurnNumber = 1,
            Scores = initial.Scores.SetItems(
                scenario.Scores.Select(score => KeyValuePair.Create(names.SeatOf(score.Key), score.Value))
            ),
            Prisoners =
            [
                .. scenario.Prisoners
                    .Zip(pieces.Skip(standing.Count))
                    .Select(prisoner => new Prisoner(prisoner.Second, names.SeatOf(prisoner.First.Holder))),
            ],
            RollOff = [],
            AwaitedDice = null,
            Dice = scenario.Dice,
            Edition = scenario.Edition,
            PromotesAtSide = scenario.PromotesAtSide,
            Palaces = scenario.Palaces.IsEmpty
                ? initial.Palaces
                : scenario.Palaces.ToImmutableDictionary(
                    palace => names.SeatOf(palace.Key),
                    palace => PalaceAbout(rules.Topology, names.CellOf(palace.Value))
                ),
        };
    }

    /// <summary>The cell <paramref name="centre"/> and those about it on the board: a palace about it.</summary>
    private static ImmutableList<CellId> PalaceAbout(ICellNavigating topology, CellId centre) =>
    [
        .. Enumerable.Range(-1, 3)
            .SelectMany(rows => Enumerable.Range(-1, 3).Select(columns => new Direction(columns, rows)))
            .Select(way => way == new Direction(0, 0) ? centre : topology.Step(centre, way))
            .OfType<CellId>(),
    ];

    private static Scenario ScenarioOf(ActionDescriptor start) =>
        JsonSerializer.Deserialize<Scenario>(start.Arguments[Argument], JsonSerializerOptions.Web)!;

    private static ImmutableList<Piece> Identified(
        GameState initial,
        ImmutableList<(SeatId Owner, PieceKindId Kind)> wanted
    )
    {
        ILookup<(SeatId Owner, PieceKindId Kind), PieceId> starting = initial.Position.Occupants.Values
            .OrderBy(piece => piece.Id.Value)
            .ToLookup(piece => (piece.Owner, piece.Kind), piece => piece.Id);
        int spare = initial.Position.Occupants.Values.Select(piece => piece.Id.Value).DefaultIfEmpty(-1).Max() + 1;
        return
        [
            .. wanted.Select((piece, index) => new Piece(
                starting[piece]
                    .Select(id => (PieceId?)id)
                    .ElementAtOrDefault(wanted.Take(index).Count(earlier => earlier == piece))
                ?? new PieceId(spare + index),
                piece.Kind,
                piece.Owner
            )),
        ];
    }
}
