using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Chance;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Zaturnava's base rules. So far: a roll-off for who goes first, whose winning die is the opening
/// move (rules.md §4, §11); then turns of a deliberate move, a pass, or a roll of the dice (§4);
/// captures scored by piece, with the throne bonuses, the empire and commanding every piece (§5); command
/// of other armies through thrones and Raja-less allies, an ally's turn taken with its consent, and turns
/// shared with an enemy Raja on one's throne (§6); promotion and ransom (§8); escape on doubles (§7); and
/// the end of the game (§10). Boat triumph follows; docs/rules.md lists what is implemented.
/// </summary>
public sealed class Chaturaji2027Rules : IRulesApplying, IPositionMeasuring
{
    public const string RulesetId = "chaturaji-2027";

    /// <summary>The dice each seat rolls to see who goes first.</summary>
    public const int RollOffDice = 1;

    /// <summary>The dice rolled on a turn.</summary>
    public const int TurnDice = 2;

    /// <summary>How many rounds no one may move before the game ends on points.</summary>
    public const int DefaultIdleRounds = 3;

    /// <summary>
    /// How many rounds may pass with no piece taken before the game ends on points: fifty, each seat's fifty
    /// turns, as chess counts fifty moves (Stated 2026-11-06).
    /// </summary>
    public const int DefaultQuietRounds = 50;

    /// <summary>How many rounds every turn may end where the game has been before, ere it ends on points.</summary>
    public const int DefaultRepeatRounds = 3;

    /// <summary>The timer on a seat whose turn is over, while it may still offer ransoms.</summary>
    public const string RansomWindowTimer = "ransom-window";

    /// <summary>The timer on choosing where a piece going home from a ransom goes.</summary>
    public const string ReturnTimer = "ransom-return";

    /// <summary>The timer on a seat offered a ransom; declining is its default.</summary>
    public const string RansomAnswerTimer = "ransom-answer";

    /// <summary>How many turns in a row a seat away may have passed, by default, before it gives them up.</summary>
    public const int DefaultAwayTurns = 3;

    /// <summary>The timer on answering a proposal to end the game.</summary>
    public const string EndAnswerTimer = "end-answer";

    /// <summary>The timer on answering an ally's petition for naturalization; refusing is its default.</summary>
    public const string PetitionAnswerTimer = "petition-answer";

    /// <summary>The timer on answering an enemy's piece that would defect; turning it away is its default.</summary>
    public const string DefectionAnswerTimer = "defection-answer";

    private const int OpeningTurn = 1;

    private readonly Chaturaji2027Variant _variant;
    private readonly Lazy<bool> _isOpenedAlongLinesOnly;
    private readonly Lazy<ImmutableDictionary<(int X, int Y), CellId>> _cellsByPlace;

    // the kinds that take from afar (jump or hold in custody), and those besides that convert: known once a ruleset,
    // not worked out from each kind's movement on every call, which the bots make for every move they weigh
    private readonly Lazy<ImmutableHashSet<PieceKindId>> _takersFromAfar;
    private readonly Lazy<ImmutableHashSet<PieceKindId>> _distantKinds;
    private readonly SquareGridTopology _grid;
    private readonly ArmyMeasures _measures;
    private readonly MoveGenerator _moves;
    private readonly DiceProfile _dice;
    private readonly int _idleRounds;
    private readonly int _quietRounds;
    private readonly int _repeatRounds;
    private readonly int _awayTurns;
    private readonly PawnPromotion _pawnPromotion;
    private readonly ThroneControl _control;
    private readonly Command _command;
    private readonly EveryPiece _everyPiece;
    private readonly Farming _farming;
    private readonly Ransom _ransom;
    private readonly StartRowMoves _startRows;
    private readonly Castling _castling;
    private readonly FlyingCapture _flying;
    private readonly Custody _custody;
    private readonly Conversion _conversion;
    private readonly Flight _flight;
    private readonly InPlaceCapture _inPlaceCapture;
    private readonly Mercenaries _mercenaries;
    private readonly PalaceSteps _palaceSteps;
    private readonly PalaceSlides _palaceSlides;
    private readonly FaceOff _faceOff;
    private readonly MoveDiagrams _diagrams;
    private readonly PowerDiagrams _powers;
    private readonly LiftedDiagrams _lifted;
    private readonly ArmyDrafting? _drafting;

    /// <summary>Each seat's kingdom, where the game has kingdoms; else none.</summary>
    private readonly ImmutableDictionary<SeatId, ImmutableHashSet<CellId>> _kingdoms;

    /// <summary>The rules on each board size a game has been set to, made once each.</summary>
    private readonly ConcurrentDictionary<BoardSize, Chaturaji2027Rules?> _sized = new();

    public Chaturaji2027Rules()
        : this(SafetyNets.Default)
    {
    }

    /// <summary>Chaturaji 2027's own rules, the game ending on points at <paramref name="nets"/>' limits.</summary>
    public Chaturaji2027Rules([Required] SafetyNets nets)
        : this(
            DiceProfile.WeightedSixSided,
            nets.IdleRounds,
            PawnPromotion.OtherArmies,
            quietRounds: nets.QuietRounds,
            repeatRounds: nets.RepeatRounds
        )
    {
    }

    /// <summary>
    /// The rules as configured; <paramref name="awayTurns"/> is how many turns in a row a seat away may have
    /// passed before it gives them up; <paramref name="variant"/> what the game is played with, Chaturaji 2027's
    /// own if none; <paramref name="quietRounds"/> how many rounds may pass with no piece taken;
    /// <paramref name="repeatRounds"/> how many may each turn end where the game has been before.
    /// </summary>
    public Chaturaji2027Rules(
        [Required] DiceProfile dice,
        [Range(1, int.MaxValue)] int idleRounds,
        PawnPromotion pawnPromotion,
        [Range(1, int.MaxValue)] int awayTurns = DefaultAwayTurns,
        Chaturaji2027Variant? variant = null,
        [Range(1, int.MaxValue)] int quietRounds = DefaultQuietRounds,
        [Range(1, int.MaxValue)] int repeatRounds = DefaultRepeatRounds
    )
    {
        this._variant = variant ?? Chaturaji2027Variant.Standard;
        Chaturaji2027Variant held = this._variant;
        this._isOpenedAlongLinesOnly = new Lazy<bool>(() => held.IsOpenedAlongLinesOnly);
        this._takersFromAfar = new Lazy<ImmutableHashSet<PieceKindId>>(() =>
        [
            .. held.Kinds
                .Where(kind => held.Custodians.Contains(kind.Key) || kind.Value.Movement.Any(rule => rule.IsJumping))
                .Select(kind => kind.Key),
        ]);
        this._distantKinds = new Lazy<ImmutableHashSet<PieceKindId>>(() =>
            this._takersFromAfar.Value.Union(held.Converters)
        );
        this._quietRounds = quietRounds;
        this._repeatRounds = repeatRounds;
        this._grid = new SquareGridTopology(this._variant.Width, this._variant.Height);
        SquareGridTopology grid = this._grid;
        this._cellsByPlace = new Lazy<ImmutableDictionary<(int X, int Y), CellId>>(() =>
            grid.Cells.ToImmutableDictionary(
                each => ((int)grid.LayoutOf(each).X, (int)grid.LayoutOf(each).Y),
                each => each
            ));
        this._awayTurns = awayTurns;
        this._moves = new MoveGenerator(this._grid, this._variant.Kinds);
        this._diagrams = new MoveDiagrams(
            this._variant.Kinds,
            this._variant.RiverBound,
            this._variant.PalaceSteppers,
            this._variant.ForwardPalaceSteppers,
            this._variant.Custodians,
            this._variant.SidewaysAcrossRiver,
            this._variant.Drafting?.PalaceBound ?? [],
            this._variant.PalaceSliders,
            this._variant.PalaceHoppers
        );
        this._lifted = new LiftedDiagrams(this._variant);
        this._powers = new PowerDiagrams(this._variant, kind => this._variant.Names[kind]);
        this._dice = dice;
        this._idleRounds = idleRounds;
        this._pawnPromotion = pawnPromotion;
        this.Thrones = this._variant.Thrones(this._grid);
        this._control = new ThroneControl(this.Thrones, this._variant.Leaders);
        this._command = new Command(this._control);
        this._everyPiece = new EveryPiece(this._control, this._variant.Scoring.EveryPieceBonus);
        this._farming = new Farming(this._control, this._moves, this._variant.Scoring.ThroneEntryBonus);
        this._kingdoms = this._variant.Drafting is { } kingdoms
            ? ArmyDrafting.KingdomsOf(kingdoms, this._grid, this._variant.Width, this._variant.Height)
            : [];
        this._ransom = new Ransom(
            this._grid,
            this._variant.InitialPosition(this._grid),
            this._variant.Leaders,
            this._variant.Scoring,
            this._variant.Drafting?.PalaceBound ?? [],
            this._kingdoms
        );
        this._measures = new ArmyMeasures(
            this._grid,
            this._variant.Promotables,
            (state, cell, piece) => this.MovesFrom(state, cell, piece, piece.Owner),
            this.AttacksOf,
            this._control,
            this._ransom.HomeOf,
            this.WorthOf
        );
        this._startRows = new StartRowMoves(
            this._grid,
            this._variant.InitialPosition(this._grid),
            this._variant.StartRowPowers,
            this._variant.StartRows
        );
        this._castling = new Castling(
            this._grid,
            this._variant.Castlers,
            this._variant.CastlingRooks,
            this.AttackedAgainst
        );
        this._flying = new FlyingCapture(this._grid, this._variant.FlyingCapturers, this._variant.Leaders);
        this._custody = new Custody(this._grid, this._variant.Custodians);
        this._conversion = new Conversion(
            this._grid,
            this._variant.Converters,
            this._variant.Leaders,
            this._variant.ConverterReaches,
            (piece, cell) => this._kingdoms.TryGetValue(piece.Owner, out ImmutableHashSet<CellId>? home)
                && home.Contains(cell)
        );
        this._flight = new Flight(this._grid, this._variant.Width, this._variant.Height, this._variant.Fleers);
        this._inPlaceCapture = new InPlaceCapture(this._grid, this._variant.Encirclements);
        this._mercenaries = new Mercenaries(
            this._grid,
            this._variant.Mercenaries,
            this._variant.Points,
            this._variant.InitialPosition(this._grid),
            this._control
        );
        this._palaceSteps = new PalaceSteps(
            this._grid,
            this._variant.PalaceSteppers,
            this._variant.ForwardPalaceSteppers
        );
        this._palaceSlides = new PalaceSlides(
            this._grid,
            this._variant.PalaceSliders,
            this._variant.PalaceHoppers,
            this._variant.PalaceUnhoppable
        );
        this._faceOff = new FaceOff(this._grid, this._variant.FaceOffCallers, this._variant.Leaders);
        this._drafting = this._variant.Drafting is { } drafting
            ? new ArmyDrafting(
                drafting,
                this._grid,
                this._variant.Width,
                this._variant.Height,
                kind => this._variant.Points[kind],
                this.RollOffDie
            )
            : null;
    }

    public string Id => this._variant.Id;

    public string Name => this._variant.Name;

    public string GameId => this._variant.Game?.Id ?? this.Id;

    public string GameName => this._variant.Game?.Name ?? this.Name;

    public string? Size => this._variant.Game?.Size;

    public bool IsPreview => this._variant.Game?.IsPreview == true;

    public ICellNavigating Topology => this._grid;

    public BoardSize? SizableBoard => this._variant.Resized is null ? null : this._variant.Board;

    public BoardSize? Board => this._variant.Board;

    /// <summary>The rules on a board of <paramref name="board"/>'s size, as the variant resizes, alike else.</summary>
    public IRulesApplying? Sized([Required] BoardSize board) =>
        this._variant.Resized is { } resized
            ? this._sized.GetOrAdd(
                board,
                size => resized(size) is { } variant
                    ? new Chaturaji2027Rules(
                        this._dice,
                        this._idleRounds,
                        this._pawnPromotion,
                        this._awayTurns,
                        variant,
                        this._quietRounds,
                        this._repeatRounds
                    )
                    : null
            )
            : null;

    public ImmutableDictionary<SeatId, CellId> Thrones { get; }

    /// <summary>Every seat rolls a die, in seat order, to see who goes first.</summary>
    public GameState CreateInitialState()
    {
        ImmutableList<Seat> seats = Chaturaji2027Setup.Seats();
        GameState state = new(
            this._variant.InitialPosition(this._grid),
            seats,
            Chaturaji2027Setup.Teams(),
            seats[0].Id,
            0,
            seats.ToImmutableDictionary(seat => seat.Id, _ => 0),
            []
        );
        return state with { RollOff = [.. seats.Select(seat => seat.Id)], AwaitedDice = this.RollOffDie };
    }

    public bool IsDealt => this._variant.Dealer is not null;

    public ImmutableDictionary<SeatId, CellId> ThronesOf([Required] GameState state) => this._control.ThronesOf(state);

    /// <summary>
    /// The game dealt its own armies by <paramref name="seed"/> - or one army, the same for every seat, if
    /// <paramref name="areAlike"/> - if the variant deals them: each leader's start its throne, and every piece's its
    /// home; on its own terrain too, if <paramref name="dealsTerrain"/> and the variant deals terrain; each army with
    /// its palace about its throne, if <paramref name="dealsPalaces"/> and its kingdom has room for one
    /// (<see cref="ArmyDrafting.HasPalaces"/>), or, if <paramref name="dealsEdgePalaces"/>, room for one standing
    /// partly outside it; and the pieces a palace holds in it, if <paramref name="dealsPalacePieces"/> too; each army
    /// spending <paramref name="budget"/>, if set; else as it is; each seat's of the family of pieces
    /// <paramref name="families"/> names for it, if any; each keeping back from dearer pieces what
    /// <paramref name="reserves"/> says, for its dealer to leave as score once its lifts are bought (issue 675), never
    /// from the lifts.
    /// </summary>
    public GameState Deal(
        [Required] GameState initial,
        int seed,
        bool areAlike = false,
        bool dealsTerrain = false,
        bool dealsPalaces = false,
        bool dealsPalacePieces = false,
        bool dealsEdgePalaces = false,
        int? budget = null,
        TerrainChoice? terrain = null,
        ImmutableList<string?>? families = null,
        ImmutableList<int>? reserves = null
    )
    {
        if (this._variant.Dealer is not { } dealer)
        {
            return initial;
        }

        int dealtTerrain = dealsTerrain && this._variant.TerrainDealer is { } terrains
            ? terrain?.Applied(terrains(seed)) ?? terrains(seed)
            : 0;
        ArmyDrafting? palaced = dealsPalaces && this._drafting is { } drafting && drafting.HasPalaces(dealsEdgePalaces)
            ? drafting
            : null;
        bool hasPalacePieces = dealsPalacePieces && palaced is not null;
        ArmyDealing dealing = new(seed, areAlike, dealtTerrain, hasPalacePieces)
        {
            HasEdgePalaces = palaced is not null && dealsEdgePalaces,
            HasPalaces = palaced is not null,
            Budget = budget,
            Families = families,
            Reserves = reserves,
        };
        Chaturaji2027Variant dealt = this._variant with { Start = dealer(dealing) };
        Position position = dealt.InitialPosition(this._grid);
        ImmutableDictionary<SeatId, CellId> thrones = dealt.Thrones(this._grid);
        ImmutableList<ArmySquare> placed = this._variant.PalaceDealer?.Invoke(dealing) ?? [];
        ImmutableDictionary<SeatId, int> left = this._variant.BudgetDealer is { } budgetOf
            ? this.KeptOf(initial, position, budgetOf(dealing))
            : [];
        // a purist's army keeps what it has left as score, its pieces unlifted
        bool isPure = !areAlike;
        ImmutableHashSet<SeatId> pure =
        [
            .. initial.Seats
                .Where((_, index) => isPure && families?.ElementAtOrDefault(index) is not null)
                .Select(seat => seat.Id),
        ];
        // lifts first, whatever each army keeps back from dearer pieces (issue 675; the user, 2026-12-17: "points
        // should only be kept as score if they can't be spent on any pieces or lifts that the player is allowed to
        // have"), its dealer having left them what they cost
        (ImmutableHashSet<Lift> lifts, ImmutableDictionary<SeatId, int> kept) = this.LiftsBought(position, left, pure);
        return initial with
        {
            Lifts = lifts,
            Scores = initial.Scores.SetItems(
                kept.Select(each =>
                    KeyValuePair.Create(each.Key, initial.Scores.GetValueOrDefault(each.Key) + each.Value)
                )
            ),
            Unspent = kept,
            Position = position,
            Thrones = thrones,
            Palaces = palaced is null ? null
                : placed.IsEmpty ? palaced.PalacesAround(thrones, dealsEdgePalaces)
                : palaced.PalacesAbout(placed),
            HasPalacePieces = hasPalacePieces,
            HasEdgePalaces = palaced is not null && dealsEdgePalaces,
            Start = position,
            Terrain = dealtTerrain,
        };
    }

    /// <summary>
    /// What each seat's army, dealt to <paramref name="position"/>, leaves of <paramref name="budget"/>; none less than
    /// nothing.
    /// </summary>
    private ImmutableDictionary<SeatId, int> KeptOf(GameState initial, Position position, int budget)
    {
        ImmutableDictionary<PieceKindId, int> prices = this._variant.Points;
        return initial.Seats.ToImmutableDictionary(
            seat => seat.Id,
            seat => Math.Max(
                0,
                budget - position.Occupants.Values
                    .Where(piece => piece.Owner == seat.Id)
                    .Sum(piece => prices.GetValueOrDefault(piece.Kind))
            )
        );
    }

    /// <summary>
    /// The restrictions each army dealt buys off with what its pieces <paramref name="left"/> of its budget, once its
    /// pieces have spent all they could (the user, 2026-11-28: "Dealing should maximize spend on pieces before buying
    /// lifts"): the dearest lift it can still pay for, then the next, its pieces in the order they stand, till none
    /// fits; and what each army keeps after. The <paramref name="pure"/> armies, a purist's, buy none (agreed with the
    /// user, 2026-12-12; report 2629e224), but start with it as score.
    /// </summary>
    private (ImmutableHashSet<Lift> Lifts, ImmutableDictionary<SeatId, int> Kept) LiftsBought(
        Position position,
        ImmutableDictionary<SeatId, int> left,
        ImmutableHashSet<SeatId> pure
    )
    {
        Func<PieceKindId, LiftKind, int?> priceOf = this._variant.Drafting?.LiftPrice ?? ((_, _) => null);
        ImmutableList<(Lift Lift, int Price)> offered =
        [
            .. position.Occupants
                .Where(occupant => !pure.Contains(occupant.Value.Owner))
                .OrderBy(occupant => occupant.Key.Value)
                .SelectMany(occupant =>
                    LiftKinds.Select(restriction => (Piece: occupant.Value, Restriction: restriction))
                )
                .Select(each => (
                    Lift: new Lift(each.Piece.Id, each.Piece.Kind, each.Restriction),
                    Price: priceOf(each.Piece.Kind, each.Restriction) ?? 0
                ))
                .Where(each => each.Price > 0)
                .OrderByDescending(each => each.Price),
        ];
        return offered.Aggregate(
            (Lifts: ImmutableHashSet<Lift>.Empty, Kept: left),
            (bought, each) =>
            {
                SeatId owner = position.Occupants.Values.First(piece => piece.Id == each.Lift.Piece).Owner;
                int keeps = bought.Kept.GetValueOrDefault(owner);
                return keeps >= each.Price
                    ? (bought.Lifts.Add(each.Lift), bought.Kept.SetItem(owner, keeps - each.Price))
                    : bought;
            }
        );
    }

    public ImmutableList<TerrainAxis> TerrainAxes => this._variant.TerrainAxes;

    public bool IsDraftable => this._drafting is not null;

    public bool MayPromoteAtSide => this._variant.MayPromoteAtSide;

    /// <summary>Every game is played with dice, unless its creator turns them off.</summary>
    public bool HasDice => true;

    /// <summary>How many idle rounds end a game, as the server sets it, unless its creator sets another.</summary>
    public int? IdleRounds => this._idleRounds;

    /// <summary>How many rounds may pass with no piece taken before the game ends on points.</summary>
    public int? QuietRounds => this._quietRounds;

    /// <summary>The variant's start rows, if any of its kinds has start-row powers; else none.</summary>
    public int? StartRows => this._variant.StartRowPowers.IsEmpty ? null : this._variant.StartRows;

    /// <summary>Whether any of the variant's kinds may call a leader face-off (the Janggi General).</summary>
    public bool HasFaceOff => !this._variant.FaceOffCallers.IsEmpty;

    /// <summary>
    /// The game played without dice: no one rolling to see who goes first, its opener opening, as it opens any
    /// turn, with no die (<see cref="GameState.Opener"/>, the first seat, if none); a game still drafting its armies
    /// opens so once they are drafted.
    /// </summary>
    public GameState WithoutDice([Required] GameState state) =>
        state.RollOff.IsEmpty
            ? state with { AreDiceOff = true }
            : Opened(state with { AreDiceOff = true });

    /// <summary>A game without dice, its opener to open it (the first seat, if none), with no die.</summary>
    internal static GameState Opened(GameState state) =>
        state with
        {
            RollOff = [],
            AwaitedDice = null,
            Dice = [],
            DecidingSeat = state.Opener ?? state.Seats[0].Id,
            TurnNumber = OpeningTurn,
        };

    public int? DraftBudget => this._variant.Drafting?.BudgetToSpend;

    public int? DraftBudgetLimit => this._drafting?.Limit;

    /// <summary>
    /// <see cref="Drafting.StartingPoints"/>, if the variant sets it; else one less than the cheapest piece on offer,
    /// none below nothing (report a5338989, 2026-12-18: "The recommended starting points should be something less than
    /// the least expensive piece").
    /// </summary>
    public int? RecommendedStartingPoints =>
        this._variant.Drafting?.StartingPoints?.Invoke()
        ?? (this._drafting is { } drafting ? Math.Max(0, drafting.Cheapest - 1) : null);

    /// <summary>
    /// The game <paramref name="dealt"/>, its armies to be drafted by its players (<see cref="ArmyDrafting"/>) as
    /// <paramref name="settings"/> set, if the variant lets them; else as it is.
    /// </summary>
    public GameState Drafted([Required] GameState dealt, int seed, DraftSettings? settings = null) =>
        this._drafting?.Begun(dealt, seed, settings ?? DraftSettings.Default) ?? dealt;

    /// <summary>While the armies are drafted, every kind offered on the game's terrain.</summary>
    public ImmutableList<PieceKindId> DraftOffered([Required] GameState state) =>
        this.DraftingOf(state)?.Offered(state) ?? [];

    /// <summary>The variant's lines, such as its rivers; then each palace's (<see cref="PalaceLines"/>).</summary>
    public ImmutableList<BoardLine> LinesOf([Required] GameState state) =>
    [
        .. this._variant.Lines?.Invoke(state, this._grid) ?? [],
        .. PalaceLines.Of(state, this._grid),
    ];

    public string? TerrainOf([Required] GameState state) => this._variant.Terrain?.Invoke(state);

    public int? DefectionTurns => this._variant.Defecting?.Turns;

    public SeatId? DefectionHostOf([Required] GameState state, CellId cell, [Required] Piece piece) =>
        this._variant.Defecting is null ? null : this.EnemyHostOf(state, cell, piece);

    /// <summary>The deciding seat's choices: while the armies are drafted, those of the draft.</summary>
    public ImmutableList<GameAction> LegalActions([Required] GameState state) =>
        (state.DecidingSeat, state.AwaitedDice, this.DraftingOf(state)) switch
        {
            ({ } seat, _, { } drafting) => drafting.ChoicesOf(state, seat),
            ({ } seat, null, _) => this.ChoicesOf(state, seat),
            _ => [],
        };

    /// <summary>
    /// The action, and what follows from it; while the armies are drafted, the draft's, before any game is played to
    /// end or count.
    /// </summary>
    public Transition Apply([Required] GameState state, [Required] GameAction action) =>
        this.DraftingOf(state) is { } drafting ? drafting.Applied(state, action) : this.Played(state, action, false);

    /// <summary>As <see cref="Apply"/>, but not working out the legal actions again to check a decision.</summary>
    public Transition ApplyLegal([Required] GameState state, [Required] GameAction action) =>
        this.DraftingOf(state) is { } drafting ? drafting.Applied(state, action) : this.Played(state, action, true);

    public GameState DraftKept([Required] GameState drafting, [Required] ImmutableDictionary<SeatId, int> left) =>
        this.DraftingOf(drafting) is { } draft ? draft.Kept(drafting, left) : drafting;

    /// <summary>The draft, while the game's armies are being drafted.</summary>
    private ArmyDrafting? DraftingOf(GameState state) => state.Draft is null ? null : this._drafting;

    private Transition Played(GameState given, GameAction action, bool isKnownLegal)
    {
        if (GameEnd.BeforePlay(given, this._variant) is { } over)
        {
            return over;
        }

        GameState state = given.TurnStart?.TurnNumber == given.TurnNumber
            ? given
            : given with { TurnStart = new TurnStart(given.TurnNumber, GameEnd.KeyOf(given), given.IdlePasses) };
        return this._command.Told(
            state,
            this._everyPiece.Scored(
                this.Unstalled(
                    GameEnd.AfterGivingUp(
                        GameEnd.AfterRepeats(
                            GameEnd.AfterQuietTurns(
                                state,
                                GameEnd.Unidled(state, this.Acted(state, action, isKnownLegal)),
                                this._quietRounds
                            ),
                            this._repeatRounds
                        ),
                        this._variant
                    )
                )
            )
        );
    }

    /// <summary>The action itself, before the counts and endings that follow any action.</summary>
    private Transition Acted(GameState state, GameAction action, bool isKnownLegal) =>
        Attended(
            action,
            action switch
            {
                DiceAction dice => this.Rolled(state, dice),
                OfferAction offer => this.Offered(state, offer),
                ProposeEndAction propose => this.Proposed(state, propose),
                RejoinAction rejoin => this.Rejoined(state, rejoin),
                VoteAwayAction vote => this.Voted(state, vote),
                PassAwayAction pass => this.PassedAway(state, pass),
                FaceOffAction faceOff => this.FacedOff(state, faceOff),
                MoveAction move when state.DecidingSeat != move.Actor => this.TakenInPassing(state, move),
                _ when isKnownLegal => this.Act(state, action),
                _ => this.Decided(state, action),
            }
        );

    public bool MayOffer([Required] GameState state) => Ransom.MayOffer(state);

    public bool MayGoBack([Required] GameState state, [Required] Prisoner prisoner) =>
        Ransom.MayGoBack(state, prisoner);

    /// <summary>As <see cref="Agreement.MayPropose"/> says; never while the armies are drafted.</summary>
    public bool MayProposeEnd([Required] GameState state, SeatId seat) =>
        state.Draft is null && Agreement.MayPropose(state, seat);

    /// <summary>
    /// A seat may rejoin as <see cref="Agreement.MayRejoin"/> says; and a retired one, once it has a piece besides
    /// its Raja on the board again, to play it itself (rules.md §10).
    /// </summary>
    public bool MayRejoin([Required] GameState state, SeatId seat) =>
        Agreement.MayRejoin(state, seat)
        || (state.Outcome is null
            && state.Proposal is null
            && state.Retired.Contains(seat)
            && this._control.HasOtherThanRaja(state, seat));

    public bool MayVoteAway([Required] GameState state, SeatId voter, SeatId absent) =>
        Away.MayVote(state, voter, absent);

    /// <summary>
    /// Each leader face-off <paramref name="seat"/> may call (<see cref="FaceOff"/>), with a caller of an army it
    /// commands; and, while it does not decide, each <i>en passant</i> it may take with a piece of such an army, for
    /// no die (Stated 2026-11-06), as on its own turn it would be an ordinary move. None while the game waits on
    /// something else first (Proposed): dice, a promotion, prisoners going home, an offer, a proposal to end, a
    /// petition for naturalization, or the roll for who goes first; nor once it is over, or the seat retired. While
    /// the armies are drafted all at once, a seat whose turn it is not has its choices of the draft
    /// (<see cref="ArmyDrafting.ChoicesOf"/>), and only those.
    /// </summary>
    public ImmutableList<GameAction> ChancesOf([Required] GameState state, SeatId seat) =>
        state.Draft switch
        {
            { IsSimultaneous: true } when seat != state.DecidingSeat!.Value => this._drafting!.ChoicesOf(state, seat),
            null => this.PlayChancesOf(state, seat),
            _ => [],
        };

    private ImmutableList<GameAction> PlayChancesOf(GameState state, SeatId seat) =>
        state.Outcome is null
        && state.AwaitedDice is null
        && state.PromotionDue is null
        && state.Jumping is null
        && state.Fleeing is null
        && state.Returning is null
        && state.Offer is null
        && state.Proposal is null
        && state.Petition is null
        && state.Defection is null
        && state.RollOff.IsEmpty
        && !state.Retired.Contains(seat)
            ? this.ChancesFor(state, seat, this._control.ArmiesOf(state with { ActingFor = null }, seat))
            : [];

    private ImmutableList<GameAction> ChancesFor(GameState state, SeatId seat, ImmutableHashSet<SeatId> armies) =>
    [
        .. this._faceOff.ChancesOf(state, seat, armies),
        .. state.DecidingSeat == seat
            ? []
            : state.Position.Occupants
                .Where(occupant => armies.Contains(occupant.Value.Owner))
                .SelectMany(occupant => this._startRows.InPassingFrom(
                    state,
                    occupant.Key,
                    occupant.Value,
                    seat,
                    target => this.IsCapturable(state, target, seat)
                ))
                .Where(move => this.MayGo(state, move))
                .Select(move => new MoveAction(seat, move.From, move.To)),
    ];

    /// <summary>
    /// A seat choosing where a piece goes home, answering an offer, a petition or a defection, or offering once its
    /// turn is over, has only so long.
    /// </summary>
    public DecisionTimer? TimerOf([Required] GameState state) =>
        (state.Petition, state.Proposal, state.Returning, state.DecidingSeat) switch
        {
            _ when state.Defection is { } defection =>
                new DecisionTimer(DefectionAnswerTimer, new AnswerDefectionAction(defection.To, false)),
            ({ } petition, _, _, _) =>
                new DecisionTimer(PetitionAnswerTimer, new AnswerPetitionAction(petition.To, false)),
            (_, { }, _, { } seat) => new DecisionTimer(EndAnswerTimer, new AnswerEndAction(seat, false)),
            (_, _, { }, _) => new DecisionTimer(ReturnTimer, this._ransom.PlacesOf(state)[0]),
            _ => RansomTimerOf(state),
        };

    public GameAction Parse([Required] ActionDescriptor descriptor) => ActionParser.Standard.Parse(descriptor);

    private static DecisionTimer? RansomTimerOf(GameState state) =>
        (state.Offer, state.IsRansomWindow, state.DecidingSeat) switch
        {
            ({ } offer, _, _) => new DecisionTimer(RansomAnswerTimer, new DeclineAction(offer.To)),
            (_, true, { } seat) => new DecisionTimer(RansomWindowTimer, new PassAction(seat)),
            _ => null,
        };

    /// <summary>A piece is worth what taking it scores (rules.md §5).</summary>
    public int WorthOf(PieceKindId kind) => this._variant.Points[kind];

    public int KeepingWorthOf(PieceKindId kind) => this._variant.Keeping[kind];

    public int RansomPointsOf([Required] GameState state, [Required] RansomOffer offer) =>
        this._ransom.PointsOf(state, offer);

    public CellId? HomeOf([Required] GameState state, PieceId piece) => this._ransom.HomeOf(state, piece);

    public ImmutableList<Attack> AttacksOf([Required] GameState state, SeatId seat) =>
        this.AttacksBy(state, seat, state.Position.Occupants.Where(occupant => occupant.Value.Owner == seat));

    /// <summary>Counted for the piece on <paramref name="cell"/> alone, if <paramref name="seat"/>'s.</summary>
    public ImmutableList<Attack> AttacksFrom([Required] GameState state, SeatId seat, CellId cell) =>
        state.Position.PieceAt(cell) is { } piece && piece.Owner == seat
            ? [.. this.AttacksBy(state, seat, [new(cell, piece)]).Where(attack => attack.From == cell)]
            : [];

    /// <summary>What <paramref name="pieces"/>, of <paramref name="seat"/>'s army, attack.</summary>
    private ImmutableList<Attack> AttacksBy(
        GameState state,
        SeatId seat,
        IEnumerable<KeyValuePair<CellId, Piece>> pieces
    ) =>
    [
        .. pieces
            .SelectMany(occupant => this._moves.AttacksFrom(
                    state.Position,
                    occupant.Key,
                    state.SeatOf(seat),
                    this.MovementOf(state, occupant.Value)
                )
                .Concat(this._flying.AttacksFrom(state, occupant.Key, occupant.Value))
                .Concat(this._palaceSteps.AttacksFrom(state, occupant.Key, occupant.Value))
                .Concat(this._palaceSlides.AttacksFrom(state, occupant.Key, occupant.Value))
            )
            .Distinct()
            .Where(attack => this.MayGo(state, new Move(attack.Attacker, attack.From, attack.Target, null))),
    ];

    /// <inheritdoc/>
    public bool IsConverter(PieceKindId kind) => this._variant.Converters.Contains(kind);

    /// <summary>
    /// The conversions <paramref name="army"/> could make (<see cref="Conversion"/>), the dice aside: each move of any
    /// of its pieces (<see cref="MovesOf"/>) that converts as it lands, by bringing the converter, the far cap or the
    /// last support into place, and each conversion without a move (<see cref="Conversion.StandingOf"/>). None from an
    /// army with no Othello piece, which converts nothing, or a retired one.
    /// </summary>
    public ImmutableList<Converting> ConvertingOf([Required] GameState state, SeatId army)
    {
        if (state.Retired.Contains(army)
            || !state.Position.Occupants.Any(occupant =>
                occupant.Value.Owner == army && this._variant.Converters.Contains(occupant.Value.Kind)
            ))
        {
            return [];
        }

        bool IsEnemy(SeatId seat) => !state.Teams.AreAllied(seat, army);
        IEnumerable<Converting> moving = this.MovesOf(state, army)
            .Where(move => state.Position.PieceAt(move.Target) is not { } there || IsEnemy(there.Owner))
            .Select(move =>
                new Converting(move.Attacker, move.From, move.Target, this.ConvertedAt(state, move, IsEnemy))
            )
            .Where(each => !each.Converted.IsEmpty);
        IEnumerable<Converting> standing = this._conversion
            .StandingOf(
                state.Position,
                converter => converter.Owner == army,
                (target, owner) => !state.Teams.AreAllied(target, owner)
            )
            .Where(each => this.IsTrapped(state, each.Target))
            .Select(each =>
                new Converting(state.Position.PieceAt(each.Converter)!, each.Converter, each.Target, [each.Target])
            );
        return [.. moving, .. standing];
    }

    /// <summary>The cells of the enemy pieces <paramref name="move"/> would convert as it lands.</summary>
    private ImmutableHashSet<CellId> ConvertedAt(GameState state, Attack move, Func<SeatId, bool> isEnemy) =>
    [
        .. this._conversion
            .ConvertedBy(state.Position.Relocate(move.From, move.Target), move.Target, move.Attacker, isEnemy)
            .Select(each => each.Cell),
    ];

    /// <summary>
    /// Every move the seat's pieces could make as the board stands, the dice aside, as an attack on the cell each goes
    /// to: a Pawn's step straight on, which it does not attack, and not its diagonals, unless something stands there
    /// to take (2026-11-20: so that Sage sees where a threatened piece may really flee).
    /// </summary>
    public ImmutableList<Attack> MovesOf([Required] GameState state, SeatId seat) =>
    [
        .. state.Position.Occupants
            .Where(occupant => occupant.Value.Owner == seat)
            .SelectMany(occupant => this.MovesFrom(state, occupant.Key, occupant.Value, seat))
            .Select(move => new Attack(move.Mover, move.From, move.To))
            .Distinct(),
    ];

    /// <summary>Counted for the piece on <paramref name="cell"/> alone, if <paramref name="seat"/>'s.</summary>
    public ImmutableList<Attack> MovesAt([Required] GameState state, SeatId seat, CellId cell) =>
        state.Position.PieceAt(cell) is { } piece && piece.Owner == seat
            ?
            [
                .. this.MovesFrom(state, cell, piece, seat)
                    .Select(move => new Attack(move.Mover, move.From, move.To))
                    .Where(move => move.From == cell)
                    .Distinct(),
            ]
            : [];

    /// <summary>
    /// Where the variant's pieces reach only along lines (<see cref="Chaturaji2027Variant.IsOpenedAlongLinesOnly"/>),
    /// a slide the blocker stops is the only attack its going opens: so only the pieces on the line from
    /// <paramref name="cell"/> through <paramref name="blocker"/>, beyond it, up to the board's edge; none, for a
    /// blocker on no straight line nor diagonal through the cell. Any piece, else (null).
    /// </summary>
    public ImmutableList<CellId>? OpenedBy([Required] GameState state, CellId blocker, CellId cell)
    {
        if (!this._isOpenedAlongLinesOnly.Value)
        {
            return null;
        }

        CellLayout at = this._grid.LayoutOf(cell);
        CellLayout from = this._grid.LayoutOf(blocker);
        int dx = (int)(from.X - at.X);
        int dy = (int)(from.Y - at.Y);
        if ((dx == 0 && dy == 0) || (dx != 0 && dy != 0 && Math.Abs(dx) != Math.Abs(dy)))
        {
            return [];
        }

        int stepX = Math.Sign(dx);
        int stepY = Math.Sign(dy);
        ImmutableDictionary<(int X, int Y), CellId> cells = this._cellsByPlace.Value;
        List<CellId> beyond = [];
        for ((int x, int y) = ((int)from.X + stepX, (int)from.Y + stepY);
             cells.TryGetValue((x, y), out CellId next);
             (x, y) = (x + stepX, y + stepY))
        {
            if (state.Position.PieceAt(next) is not null)
            {
                beyond.Add(next);
            }
        }

        return [.. beyond];
    }

    /// <summary>
    /// The seats that move <paramref name="army"/>'s pieces on their own turns (rules.md §6.1): its own seat, a seat
    /// whose Raja sits on its throne, and, while it has no Raja, each ally with one (the designer's case of
    /// 2026-11-25: a Yellow Rook, moved on Red's turn by Red's Raja).
    /// </summary>
    public ImmutableHashSet<SeatId> MoversOf([Required] GameState state, SeatId army)
    {
        GameState own = state with { ActingFor = null };
        return [.. state.Seats.Select(seat => seat.Id).Where(seat => this._control.ArmiesOf(own, seat).Contains(army))];
    }

    /// <summary>The lead that wins by giving up its turns (rules.md §10), as the variant scores it.</summary>
    public int ClearLead => this._variant.Scoring.ClearLead;

    /// <summary>The dice of a turn, each letting the kind move as often as its faces name it.</summary>
    public double MovesPerTurn(PieceKindId kind) =>
        TurnDice * (double)this._dice.Kinds.Count(face => face.Value.Contains(kind)) / this._dice.Sides;

    /// <summary>
    /// Both dice of a turn naming the kind: each die lets one piece of a kind it names move, the same piece again if
    /// the player likes (rules.md §4, §7).
    /// </summary>
    public double TwiceChance(PieceKindId kind)
    {
        double each = this.MovesPerTurn(kind) / TurnDice;
        return each * each;
    }

    /// <summary>
    /// Both dice of a turn showing one same value naming the kind (rules.md §7): with the weighted dice a Raja's 5-5
    /// or 6-6, one in eighteen, where 5-6 lets it move twice but frees no prisoner.
    /// </summary>
    /// <summary>Two dice, each face letting move the kinds the dice profile names for it (rules.md §4).</summary>
    public TurnRoll TurnRoll =>
        new(TurnDice, [.. Enumerable.Range(1, this._dice.Sides).Select(this._dice.KindsOf)]);

    public double DoublesChance(PieceKindId kind) =>
        (double)this._dice.Kinds.Count(face => face.Value.Contains(kind)) / (this._dice.Sides * this._dice.Sides);

    public bool IsLeader(PieceKindId kind) => this._control.IsLeader(kind);

    public bool IsHeavy(PieceKindId kind) => this._variant.Heavies.Contains(kind);

    public bool IsArtillery(PieceKindId kind) => this._variant.Artillery.Contains(kind);

    /// <summary>
    /// For a Pawn (any of the variant's <see cref="Chaturaji2027Variant.Promotables"/>), the rows ahead of it to the
    /// far edge, as its army faces; the edge to its right, in a game promoting there, not counted.
    /// </summary>
    public int? StepsToPromotion([Required] GameState state, CellId cell) =>
        state.Position.PieceAt(cell) is { } piece && this._variant.Promotables.Contains(piece.Kind)
            ? this.RowsAhead(cell, state.SeatOf(piece.Owner).Forward)
            : null;

    /// <summary>
    /// What a bot may weigh beyond what every ruleset has: how far the army's Pawns have come and how near they are
    /// to promoting, its pieces' reach where they stand and how much of it goes back, how safe its leaders and thrones
    /// are, and how many other armies' pieces it commands (<see cref="ArmyMeasures"/>).
    /// </summary>
    public ImmutableList<string> Measures => ArmyMeasures.Names;

    public ImmutableList<double> MeasuresOf([Required] GameState state, SeatId seat) =>
        this._measures.Of(state, seat);

    public string NameOf(PieceKindId kind) => this._variant.Names[kind];

    public ImmutableList<PieceKindId> Kinds => [.. this._variant.Kinds.Keys.OrderBy(kind => kind.Value)];

    public PieceMark? MarkOf(PieceKindId kind) => this._variant.Marks.GetValueOrDefault(kind);

    /// <summary>
    /// The games its pieces come from, and the families they belong to beyond (<see cref="PieceGuide.Themes"/>), as
    /// the variant tells them: <see cref="GuideOf"/> draws each piece's moves
    /// besides, which no family needs (a test server spent three and a half seconds listing its bots, every server in
    /// the test process anew, and the server tests timed out, 2026-12-24).
    /// </summary>
    public ImmutableHashSet<string> Families =>
    [
        .. this.Kinds.Select(kind => this._variant.Guides.GetValueOrDefault(kind))
            .OfType<PieceGuide>()
            .SelectMany(guide => guide.AlsoIn.Concat(guide.Themes).Prepend(guide.Origin))
            .OfType<string>(),
    ];

    /// <summary>
    /// How a piece of <paramref name="kind"/> moves, drawn as well (<see cref="MoveDiagrams"/>), and its class and
    /// what holds it back as the variant tells them, with the powers these rules give it first: those every piece of
    /// its sort has, and its own - and its own promotion, where these rules play it, and where it may be taken.
    /// </summary>
    public PieceGuide GuideOf(PieceKindId kind)
    {
        PieceGuide told = this._variant.Guides.GetValueOrDefault(kind) ?? new PieceGuide(this._variant.Kinds[kind]);
        PieceGuide drawn = told with
        {
            Powers = [.. this.PowersOf(kind), .. told.Powers],
            SpecialPowers = [.. this.SpecialPowersOf(kind), .. told.SpecialPowers],
            IsMercenary = this._variant.Mercenaries.Contains(kind),
            Drawbacks = this._variant.Custodians.Contains(kind)
                ?
                [
                    "Berserk while an enemy holds its throne: it takes any piece, friend or foe, held between it and "
                        + "any other piece.",
                ]
                : [],
            Diagram = this._powers.Of(kind, this._diagrams.Of(kind)),
        };
        return this._variant.OwnPromotions.TryGetValue(kind, out OwnPromotion? own)
            ? drawn with
            {
                PromotesTo = own.Into,
                IsPromotionPlayed = true,
                PromotesWhere = own.Where ?? (own.Ranks == 1 ? "on the last row" : $"in the far {own.Ranks} rows"),
            }
            : drawn;
    }

    /// <summary>
    /// For a piece that steps along a palace's lines, standing in a palace whose throne is set: drawn in that palace,
    /// its throne where it is, turned as its army faces, so that its lines are those it may truly step along (the
    /// user's report of 2026-11-15, B6: the Guard's card showed diagonals it did not have). None, for any other.
    /// </summary>
    public bool IsMercenary([Required] GameState state, [Required] Piece piece) =>
        this._mercenaries.IsMercenary(state, piece);

    public int? HireCostOf([Required] GameState state, [Required] Piece piece) =>
        this._mercenaries.IsMercenary(state, piece) ? this._mercenaries.CostOf(state, piece) : null;

    /// <summary>
    /// How the piece on <paramref name="cell"/> moves with its lifts, its special powers drawn beside it as on its card
    /// (the user's report 30802921, #773: the Swap was gone once "With lifts" was ticked); none, if it has none.
    /// </summary>
    public MoveDiagram? LiftedDiagramAt([Required] GameState state, CellId cell) =>
        state.Position.PieceAt(cell) is { } piece
        && this._lifted.Of(piece.Kind, state.IsLifted(piece, LiftKind.Movement), state.IsLifted(piece, LiftKind.Area))
            is { } lifted
            ? this._powers.Of(piece.Kind, lifted)
            : null;

    public Blockades BlockadesAt([Required] GameState state, CellId cell) =>
        state.Position.PieceAt(cell) is { } piece
            ? this._moves.BlockadesFrom(state.Position, cell, state.SeatOf(piece.Owner), this.MovementOf(state, piece))
            : Blockades.None;

    /// <summary>
    /// Its army's forward, if its ways of moving change as that turns a quarter, as a Pawn's, a Lance's or a Shogi
    /// Knight's do; none, for a piece that moves alike every way round.
    /// </summary>
    public Direction? FacingAt([Required] GameState state, CellId cell)
    {
        if (state.Position.PieceAt(cell) is not { } piece)
        {
            return null;
        }

        Direction forward = state.SeatOf(piece.Owner).Forward;
        Direction turned = new(-forward.Second, forward.First);
        bool isFacing = (this.MovementOf(state, piece) ?? this._variant.Kinds[piece.Kind].Movement)
            .Any(rule => !this._grid.Resolve(rule.Directions, forward).ToHashSet()
                .SetEquals(this._grid.Resolve(rule.Directions, turned))
            );
        return isFacing ? forward : null;
    }

    /// <summary>
    /// What the piece's moves to <paramref name="targets"/> would take or convert beyond the squares they go to: each
    /// move made on the board as it stands, as though by the piece's own army, and the pieces it took elsewhere
    /// (jumped, held in custody, taken in passing) and turned (converted) counted, but only where a piece on the board
    /// jumps, holds in custody or converts, so that a board of none costs nothing (the user, 2026-12-11: hints of the
    /// pieces "which could be captured by vikings and checkers ... or converted"); and its moves by special powers.
    /// </summary>
    public MoveEffects EffectsAt([Required] GameState state, CellId cell, [Required] IEnumerable<CellId> targets)
    {
        if (state.Position.PieceAt(cell) is not { } mover)
        {
            return MoveEffects.None;
        }

        MoveEffects distant = this.HasDistantEffects(state)
            ? this.DistantEffectsOf(state, cell, mover, targets)
            : MoveEffects.None;
        ImmutableList<SpecialMove> specials = this.SpecialsOf(state, cell, mover);
        return specials.IsEmpty ? distant : distant with { Specials = specials };
    }

    /// <summary>
    /// <see cref="EffectsAt"/>'s pieces taken, counted without the piece's moves by special powers, which it gives
    /// apart (<see cref="MoveEffects.Specials"/>) and which no taking counts: worked out from what the move takes
    /// (<see cref="TakingOf"/>), without resolving the move.
    /// </summary>
    public ImmutableList<CellId> TakenAt([Required] GameState state, CellId cell, CellId target)
    {
        if (state.Position.PieceAt(cell) is not { } mover || !this.HasDistantEffects(state))
        {
            return [];
        }

        Taking taking = this.TakingOf(state, new MoveAction(mover.Owner, cell, target), mover);
        return
        [
            .. taking.Takings.Select(each => each.Cell)
                .Concat(taking.Passing is { } passage ? [passage.To] : []) // never the target, which is empty
                .Distinct()
                .OrderBy(each => each.Value),
        ];
    }

    /// <summary>
    /// The piece's moves by a special power, made by its own army as the board stands, the dice aside: castling, with
    /// the rook it moves; the flying general's capture; the pawn's two-cell first move, and its taking in passing,
    /// with the piece it takes; and each face-off it could call (the user, 2026-12-11).
    /// </summary>
    private ImmutableList<SpecialMove> SpecialsOf(GameState state, CellId cell, Piece mover)
    {
        bool MayTake(Piece target) => this.IsCapturable(state, target, mover.Owner);
        bool IsAllowed(Move move) => this.MayGo(state, move);
        CellId CellOf(Piece piece) => state.Position.Occupants.First(occupant => occupant.Value.Id == piece.Id).Key;
        return
        [
            .. this._castling.MovesFrom(state, cell, mover)
                .Where(IsAllowed)
                .Select(move => new SpecialMove(
                    move.To,
                    SpecialPower.Castling,
                    this._castling.RookOf(state, new MoveAction(mover.Owner, cell, move.To), mover)!.Value.From
                )),
            .. this._flying.MovesFrom(state, cell, mover, MayTake)
                .Where(IsAllowed)
                .Select(move => new SpecialMove(move.To, SpecialPower.FlyingCapture)),
            .. this._startRows.DoubleStepsFrom(state, cell, mover)
                .Where(IsAllowed)
                .Select(move => new SpecialMove(move.To, SpecialPower.DoubleStep)),
            .. this._startRows.InPassingFrom(state, cell, mover, mover.Owner, MayTake)
                .Where(IsAllowed)
                .Select(move => new SpecialMove(move.To, SpecialPower.InPassing, CellOf(move.Captured!))),
            .. this._faceOff.FacedBy(state, cell, mover).Select(faced => new SpecialMove(faced, SpecialPower.FaceOff)),
        ];
    }

    /// <summary>What the piece's moves to <paramref name="targets"/> take or convert beyond where they go.</summary>
    private MoveEffects DistantEffectsOf(GameState state, CellId cell, Piece mover, IEnumerable<CellId> targets)
    {
        ImmutableList<(CellId To, Dictionary<PieceId, SeatId> Owners)> made =
        [
            .. targets.Select(to => (
                to,
                this.Displaced(state, new MoveAction(mover.Owner, cell, to), mover).State.Position.Occupants.Values
                    .ToDictionary(piece => piece.Id, piece => piece.Owner)
            )),
        ];
        ImmutableList<(CellId Cell, Piece Piece)> others =
        [
            .. state.Position.Occupants.Where(other => other.Key != cell).Select(other => (other.Key, other.Value)),
        ];
        ImmutableList<CellId> taken =
        [
            .. others.Where(other => made.Any(move => move.To != other.Cell
                    && !move.Owners.ContainsKey(other.Piece.Id)
                ))
                .Select(other => other.Cell)
                .OrderBy(each => each.Value),
        ];
        ImmutableList<CellId> converted =
        [
            .. others.Where(other => made.Any(move =>
                    move.Owners.TryGetValue(other.Piece.Id, out SeatId owner) && owner != other.Piece.Owner
                ))
                .Select(other => other.Cell)
                .OrderBy(each => each.Value),
        ];
        return new MoveEffects(taken, converted);
    }

    /// <summary>Whether a piece on the board jumps or holds in custody: takes from afar.</summary>
    public bool TakesFromAfar([Required] GameState state) =>
        state.Position.Occupants.Values.Any(piece => this._takersFromAfar.Value.Contains(piece.Kind));

    /// <summary>Whether a piece on the board jumps, holds in custody or converts: takes or turns from afar.</summary>
    private bool HasDistantEffects(GameState state) =>
        state.Position.Occupants.Values.Any(piece => this._distantKinds.Value.Contains(piece.Kind));

    public MoveDiagram? DiagramAt([Required] GameState state, CellId cell) =>
        state.Position.PieceAt(cell) is { } piece && this._diagrams.IsLined(piece.Kind)
            ? (state.Palaces ?? [])
                .Where(palace => palace.Value.Contains(cell))
                .Where(palace => (state.Thrones ?? []).ContainsKey(palace.Key))
                .Select(palace => this._powers.With(
                    piece.Kind,
                    this._diagrams.InPalace(
                        piece.Kind,
                        [.. palace.Value.Select(inside => this.Seen(cell, inside, state.SeatOf(piece.Owner).Forward))],
                        this.Seen(cell, state.Thrones![palace.Key], state.SeatOf(piece.Owner).Forward)
                    )
                ))
                .FirstOrDefault()
            : null;

    /// <summary>
    /// How far <paramref name="other"/> is from <paramref name="cell"/>, as a piece there facing
    /// <paramref name="forward"/> sees it: to its right, and ahead.
    /// </summary>
    private (int Right, int Ahead) Seen(CellId cell, CellId other, Direction forward)
    {
        int across = this._grid.ColumnOf(other) - this._grid.ColumnOf(cell);
        int up = this._grid.RowOf(other) - this._grid.RowOf(cell);
        return ((across * forward.Second) - (up * forward.First), (across * forward.First) + (up * forward.Second));
    }

    public string NameOf(SeatId seat) => Chaturaji2027Setup.SeatNames[seat.Value];

    /// <summary>The kinds the die lets move: "Horse", or "Pawn or Raja"; "Nothing" for a value no die shows.</summary>
    public string NameOfDie(int value)
    {
        ImmutableList<string> names = [.. this._dice.KindsOf(value).Select(this.NameOf).Order(StringComparer.Ordinal)];
        return (this._variant.DieNames.TryGetValue(value, out string? name), names.IsEmpty) switch
        {
            (true, _) => name!,
            (_, true) => "Nothing",
            _ => string.Join(" or ", names),
        };
    }

    /// <summary>
    /// Whether the die moves or promotes anything now. Letting a piece escape does not count: that takes both
    /// dice of doubles, not either die, so a die that only lets a captured piece escape moves nothing.
    /// </summary>
    public bool MayUseDie([Required] GameState state, int value) =>
        state.DecidingSeat is not null && this.MayMove(state, this._dice.KindsOf(value).Contains);

    private DiceRequest RollOffDie => new(RollOffDice, this._dice.Sides);

    /// <summary>
    /// The powers these rules give every piece of the sort a piece of <paramref name="kind"/> is, for people: every
    /// leader's, every Pawn's. A piece a palace holds is promoted at the far edge as any of its sort, but only if it
    /// ever gets out (the user's word of 2026-11-13), so its card says so.
    /// </summary>
    private IEnumerable<string> PowersOf(PieceKindId kind)
    {
        bool isHeld = this._variant.Drafting?.PalaceBound.Contains(kind) ?? false;
        return new (bool Has, string Power)[]
            {
                (this._variant.Leaders.Contains(kind),
                    "Leads its army; standing on another army's throne, it takes command of that army too."),
                (this._variant.Promotables.Contains(kind) && !isHeld,
                    "Promoted, on reaching the far edge, into a captured piece."),
                (this._variant.Promotables.Contains(kind) && isHeld,
                    "Promoted, should it ever leave its palace and reach the far edge, into a captured piece."),
                (this._variant.Swappers.Contains(kind) && this._variant.Swappers.SetEquals(this._variant.Pawns),
                    "Swaps places with an allied Pawn straight ahead of it, the two back to back."),
                (this._variant.Swappers.Contains(kind) && !this._variant.Swappers.SetEquals(this._variant.Pawns),
                    "Swaps places with an ally's piece straight ahead of it that moves only forward too, the two back "
                        + "to back."),
            }
            .Where(power => power.Has)
            .Select(power => power.Power);
    }

    /// <summary>
    /// How a piece of <paramref name="ring"/>'s family captures in place, for people (<see cref="InPlaceCapture"/>),
    /// in short sentences (the user's report e042adc7, #786, 2026-12-23: "The special powers is an incomprehensible
    /// wall of text -- even though I know what it is trying to say, I can't understand it").
    /// </summary>
    private static string CapturesInPlace(Encirclement ring) =>
        "Capture in place: takes a surrounded enemy without moving. "
        + $"Surrounded: every {Neighbours(ring.Ring)} is the board's edge or "
        + (ring.IsClosedByAnyFriend
            ? $"a piece of your team, at least {ring.Fewest} of them {ring.Family} pieces."
            : $"{(IsVowel(ring.Family[0]) ? "an" : "a")} {ring.Family} piece of your team"
                + (ring.Fewest > 1 ? $", at least {ring.Fewest} of them." : "."))
        + $" One of those {ring.Family} pieces, of an army you command, takes it as its move and stays where it is."
        + " Each piece captures so once a turn at most."
        + " Not an enemy that could move to an empty square next to it."
        + (ring.Ring == EncirclementRing.Diagonal ? " A piece in a corner is never surrounded." : "");

    /// <summary>Whether a word starting with <paramref name="letter"/> takes "an".</summary>
    private static bool IsVowel(char letter) =>
        "AEIOU".Contains(char.ToUpperInvariant(letter), StringComparison.Ordinal);

    /// <summary>The neighbours <paramref name="ring"/> counts, for people.</summary>
    private static string Neighbours(EncirclementRing ring) =>
        ring switch
        {
            EncirclementRing.Diagonal => "diagonal neighbour",
            EncirclementRing.Orthogonal => "orthogonal neighbour",
            _ => "diagonal neighbour, or every orthogonal one,",
        };

    /// <summary>The powers these rules give <paramref name="kind"/> alone among its sort, for people.</summary>
    private IEnumerable<string> SpecialPowersOf(PieceKindId kind)
    {
        string rooks = string.Join(
            " or ",
            this._variant.CastlingRooks.Select(this.NameOf).Order(StringComparer.Ordinal)
        );
        Encirclement? encircling = this._variant.Encirclements.FirstOrDefault(each => each.Kinds.Contains(kind));
        return new (bool Has, string Power)[]
            {
                (this._variant.StartRowPowers.Contains(kind),
                    "From its start rows, its first move may go two cells straight ahead."),
                (this._variant.StartRowPowers.Contains(kind),
                    "Takes en passant any enemy piece that just went two cells or more past it, even out of turn, "
                    + "until its own turn ends."),
                (this._variant.Castlers.Contains(kind),
                    Castling.Told(rooks)),
                (this._variant.FlyingCapturers.Contains(kind),
                    "Flying general: as its move, takes an enemy leader in its row or column, however far, with "
                    + "nothing between them."),
                (this._variant.FaceOffCallers.Contains(kind),
                    "Face-off: while it and an enemy leader stand in one row or column with nothing between them, "
                    + "its player may call a face-off, even out of turn: both leaders are taken, each by the other's "
                    + "side, and both sides score. Neither moves."),
                (this._variant.Custodians.Contains(kind),
                    "Takes by custody, never by landing: moving next to an enemy in its row or column, with a piece "
                    + "of its team, or of an army its player commands, just beyond, it takes that enemy, up to three "
                    + "at once. Any piece of its team moving to the far side of an enemy next to it takes so too, for "
                    + "its own player. A piece moving in between two is not taken. "
                    + "Moving, it also takes against the board's edge or an empty corner cell, as if a piece stood "
                    + "there; and a shieldwall: two enemies or more in a row along an edge, a piece of its team or "
                    + "the corner at each end, one of its team just inward of each, it among them. "
                    + "A move of its team takes every enemy group it encircles, with no way to the edge in rows and "
                    + "columns, if at least half the pieces walling it in are Tafl pieces."),
                (this._variant.Converters.Contains(kind) && this._variant.ConverterReaches.GetValueOrDefault(kind) == 1,
                    "Converts instead of taking: after it moves, each enemy next to it with another of its player's "
                    + "pieces, or the edge, just beyond becomes its player's; one piece a direction, never a line. "
                    + "A leader needs two more Othello pieces beside or beyond it, or an Othello leader beyond. "
                    + "Standing, it may convert so as its move an enemy that cannot step away."),
                (this._variant.Converters.Contains(kind) && this._variant.ConverterReaches.GetValueOrDefault(kind) != 1,
                    "Converts instead of taking: after it moves, every unbroken line of one enemy's pieces running "
                    + "from next to it, in any of the eight directions, to another of its player's pieces becomes "
                    + "its player's where it stands. The board's edge closes a line too: one piece, at once; a "
                    + "longer line, with another Othello piece beside it. A line holding a leader needs this piece "
                    + "to lead, and an Othello piece closing it; or else an Othello piece beside it, and one more for "
                    + "each leader with none beside it, an Othello leader beside it counting one fewer. Against the "
                    + "edge, a line in its own "
                    + "kingdom needs one more beside it. Any other piece of its player's, not an ally's, moving into "
                    + "place converts the line too. Standing, it may convert a single enemy held so as its move, a "
                    + "leader with one more beside it, unless that enemy could move to an empty square next to it. "
                    + "A leader converted on a throne scores as if taken there. "
                    + "Converting comes before custody."),
                (this._variant.Fleers.Contains(kind),
                    "Escape: on its own far corner, across from its army's, it may leave the board as its move, or "
                    + "at once, with no die, on getting there; off the board, no one can take it. It comes back only "
                    + "on doubles that would let a captured piece of its kind escape."),
                (encircling is not null,
                    encircling is { } ring ? CapturesInPlace(ring) : ""),
            }
            .Where(power => power.Has)
            .Select(power => power.Power);
    }

    /// <summary>
    /// A proposal to end the game is answered; a piece going home is placed; an offer waiting is answered;
    /// once a turn is over, its seat may only offer, or be done; a Pawn just
    /// come to the far edge is promoted, or left for later (a pass); with dice rolled, the seat moves what
    /// they show, promotes, or passes.
    /// </summary>
    private ImmutableList<GameAction> ChoicesOf(GameState state, SeatId seat) =>
        (state.Petition, state.Proposal) switch
        {
            _ when state.Defection is not null =>
                [new AnswerDefectionAction(seat, true), new AnswerDefectionAction(seat, false)],
            ({ }, _) => [new AnswerPetitionAction(seat, true), new AnswerPetitionAction(seat, false)],
            (_, null) => this.PlayChoicesOf(state, seat),
            _ => [new AnswerEndAction(seat, true), new AnswerEndAction(seat, false)],
        };

    private ImmutableList<GameAction> PlayChoicesOf(GameState state, SeatId seat) =>
        (state.Jumping, state.Fleeing) switch
        {
            ({ } jumping, _) => [new PassAction(seat), .. this.JumpsOn(state, jumping, seat)],
            (_, { } fleeing) => [new PassAction(seat), new FleeAction(seat, fleeing)],
            _ => this.TurnPlayChoicesOf(state, seat),
        };

    /// <summary>The jumps the piece on <paramref name="cell"/> may go on with, each a move of its own.</summary>
    private IEnumerable<MoveAction> JumpsOn(GameState state, CellId cell, SeatId seat) =>
        this.MovesFrom(state, cell, state.Position.PieceAt(cell)!, seat)
            .Where(move => !move.Jumped.IsEmpty)
            .Select(move => new MoveAction(seat, move.From, move.To));

    private ImmutableList<GameAction> TurnPlayChoicesOf(GameState state, SeatId seat) =>
        (state.Returning, state.Offer, state.IsRansomWindow, state.PromotionDue, state.Dice.IsEmpty) switch
        {
            ({ }, _, _, _, _) => [.. this._ransom.PlacesOf(state)],
            (_, { }, _, _, _) => [new AcceptAction(seat), new DeclineAction(seat)],
            (_, _, true, _, _) => [new PassAction(seat)],
            (_, _, _, { } cell, _) =>
            [
                new PassAction(seat),
                .. this.PromotionsOf(state, seat).Where(promotion => promotion.Cell == cell),
            ],
            (_, _, _, _, true) => this.TurnChoicesOf(state, seat),
            _ =>
            [
                new PassAction(seat),
                .. this.MovesOf(state, seat, this.RolledKinds(state).Contains),
                .. this.FleesOf(state, seat, _ => true),
                .. this.InPlaceCapturesOf(state, seat, this.RolledKinds(state).Contains),
                .. this.ConversionsOf(state, seat, this.RolledKinds(state).Contains),
                .. this.HiringsOf(state, seat, this.RolledKinds(state).Contains),
                .. this.PromotionsOf(state, seat),
                .. this.PetitionsOf(state, seat),
                .. this.EscapesOf(state, seat),
                .. this.HandOversOf(state, seat),
            ],
        };

    /// <summary>
    /// A seat deciding its own turn may hand the rest of it to an ally who may be its regent (rules.md
    /// §6.2), at the start or between moves; the regent moves the seat's own army only.
    /// </summary>
    private IEnumerable<HandOverAction> HandOversOf(GameState state, SeatId seat) =>
        state.ActingFor is null
            ? this._control.RegentsFor(state, seat).Select(regent => new HandOverAction(seat, regent))
            : [];

    /// <summary>
    /// On doubles, not yet used, instead of moving: a captured piece of the kind they show, of an army the
    /// seat commands, whoever holds it, may escape (rules.md §7) - to each square it may go to. Pieces alike
    /// held by the same seat are offered once, the highest-scoring first, then by owner, then by holder. Never to
    /// an enemy moving for the seat whose throne it holds, on dice that seat rolled (Stated 2026-11-06). A piece that
    /// fled the board comes back so too, as though its own army held it (<see cref="Flight"/>).
    /// </summary>
    private IEnumerable<EscapeAction> EscapesOf(GameState state, SeatId seat)
    {
        ImmutableHashSet<SeatId> armies = this._control.ArmiesOf(state, seat);
        bool isOccupier = state.ActingFor is { } occupied && !state.Teams.AreAllied(seat, occupied);
        ImmutableHashSet<PieceKindId> kinds = !isOccupier
            && state.Dice.Count == TurnDice
            && state.Dice.Distinct().Count() == 1
            ? [.. this._dice.KindsOf(state.Dice[0])]
            : [];
        return state.Prisoners
            .Concat(state.Fled.Select(piece => new Prisoner(piece, piece.Owner)))
            .Where(prisoner => armies.Contains(prisoner.Piece.Owner) && kinds.Contains(prisoner.Piece.Kind))
            .DistinctBy(prisoner => (prisoner.Piece.Owner, prisoner.Piece.Kind, prisoner.Holder))
            .OrderByDescending(prisoner => this._variant.Points[prisoner.Piece.Kind])
            .ThenBy(prisoner => prisoner.Piece.Owner.Value)
            .ThenBy(prisoner => prisoner.Holder.Value)
            .SelectMany(prisoner => this._ransom.EscapesFor(state, prisoner)
                .Select(home => new EscapeAction(seat, prisoner.Piece.Id, home))
            );
    }

    /// <summary>
    /// At the start of a turn: roll, or move any piece, or promote, or pass - but only roll, or promote,
    /// while an enemy Raja sits on the throne of the seat whose turn it is (rules.md §6.3); or hand the turn
    /// to a regent (§6.2). Without dice, never roll: while an enemy holds the throne, pass instead
    /// (<see cref="GameState.AreDiceOff"/>; Proposed, 2026-11-19).
    /// </summary>
    private ImmutableList<GameAction> TurnChoicesOf(GameState state, SeatId seat) =>
        (this._control.OccupierOf(state, state.ActingFor ?? seat), state.AreDiceOff) switch
        {
            (null, false) => this.FreeTurnChoicesOf(state, seat).Insert(1, new RollAction(seat)),
            (null, true) => this.FreeTurnChoicesOf(state, seat),
            (_, false) =>
            [
                new RollAction(seat),
                .. this.PromotionsOf(state, seat),
                .. this.HandOversOf(state, seat),
                .. this.RetirementsOf(state, seat),
            ],
            (_, true) =>
            [
                new PassAction(seat),
                .. this.PromotionsOf(state, seat),
                .. this.HandOversOf(state, seat),
                .. this.RetirementsOf(state, seat),
            ],
        };

    /// <summary>At the start of a turn no enemy's leader holds the throne of: anything but rolling.</summary>
    private ImmutableList<GameAction> FreeTurnChoicesOf(GameState state, SeatId seat) =>
    [
        new PassAction(seat),
        .. this.MovesOf(state, seat, _ => true),
        .. this.FleesOf(state, seat, _ => true),
        .. this.InPlaceCapturesOf(state, seat, _ => true),
        .. this.ConversionsOf(state, seat, _ => true),
        .. this.HiringsOf(state, seat, _ => true),
        .. this.PromotionsOf(state, seat),
        .. this.PetitionsOf(state, seat),
        .. this.HandOversOf(state, seat),
        .. this.RetirementsOf(state, seat),
    ];

    /// <summary>The flights from the far corner the seat may make (<see cref="Flight"/>), as moves of a kind.</summary>
    private IEnumerable<FleeAction> FleesOf(GameState state, SeatId seat, Func<PieceKindId, bool> isMovable) =>
        this._flight.FleesOf(state, seat, this._control.ArmiesOf(state, seat), isMovable);

    /// <summary>
    /// The captures in place the seat may choose (<see cref="InPlaceCapture"/>): of an enemy
    /// it may take, hemmed in by pieces of its team, by one of an army it commands, but a retired seat's, of a kind
    /// <paramref name="isMovable"/>, that has not captured so this turn.
    /// </summary>
    private IEnumerable<CaptureAction> InPlaceCapturesOf(
        GameState state,
        SeatId seat,
        Func<PieceKindId, bool> isMovable
    )
    {
        ImmutableHashSet<SeatId> armies = this._control.ArmiesOf(state, seat);
        return !this._variant.Encirclements.IsEmpty
            ? this._inPlaceCapture.CapturesOf(
                state.Position,
                seat,
                target => !state.Teams.AreAllied(target.Owner, seat) && this.IsCapturable(state, target, seat),
                friend => this.MayHoldInCustody(state, friend, seat),
                hemmer => armies.Contains(hemmer.Owner)
                    && !state.Retired.Contains(hemmer.Owner)
                    && isMovable(hemmer.Kind)
                    && !state.InPlaceCaptors.Contains(hemmer.Id),
                cell => this.IsTrapped(state, cell)
            )
            : [];
    }

    /// <summary>
    /// Whether the piece on <paramref name="cell"/> has no move of its own to an empty cell next to it, so that a take
    /// without moving may be made of it: a capture in place, or a conversion without moving (Stated, the user,
    /// 2026-12-25, on report 6387f69a: "the checker pieces shouldn't be able to somehow trap everyone; they should
    /// normally need to capture and work together"; "we need comparable rules for Tafl and Othello pieces which can do
    /// moveless captures and conversions"). A leaper, which never moves next to itself, or a piece whose way out is
    /// held, is trapped; a Rook beside an empty cell it could move to is not.
    /// </summary>
    private bool IsTrapped(GameState state, CellId cell)
    {
        Piece piece = state.Position.PieceAt(cell)!; // a take without moving is only ever of a piece standing there
        ImmutableHashSet<CellId> around = this._inPlaceCapture.NeighboursOf(cell);
        return !this.MovesFrom(state, cell, piece, piece.Owner)
            .Any(move => around.Contains(move.To) && state.Position.PieceAt(move.To) is null);
    }

    /// <summary>
    /// The enemy is taken where it stands, using a die that moves its captor, if any was rolled; the turn goes on,
    /// unless the game is over.
    /// </summary>
    private Transition AfterInPlaceCapture(GameState state, CaptureAction capture)
    {
        Piece captor = state.Position.PieceAt(capture.Cell)!; // a capture in place is legal only by a piece standing
        Piece target = state.Position.PieceAt(capture.Target)!;
        Transition taken = new(
            state with
            {
                Position = new Position(state.Position.Occupants.Remove(capture.Target)),
                InPlaceCaptors = state.InPlaceCaptors.Add(captor.Id),
                EnemyKingdomStay = state.EnemyKingdomStay.Remove(captor.Id),
            },
            [new PieceCapturedInPlace(captor, capture.Cell, target, capture.Target, capture.Actor)]
        );
        Transition used = this.WithoutDieFor(
            this.Captured(taken, target, capture.Actor, capture.Target),
            captor.Kind
        );
        return GameEnd.AfterMove(used, this._variant) ?? this.GoneOn(used);
    }

    /// <summary>
    /// The conversions without a move the seat may choose (<see cref="Conversion.StandingOf"/>): of a single enemy
    /// piece, by an Othello piece of an army it commands, but a retired seat's, of a kind <paramref name="isMovable"/>;
    /// no cap on how often one piece may (the user, 2026-12-24: "if there is a legal move ... I don't see the point to
    /// limit it").
    /// </summary>
    private IEnumerable<ConvertAction> ConversionsOf(GameState state, SeatId seat, Func<PieceKindId, bool> isMovable)
    {
        ImmutableHashSet<SeatId> armies = this._control.ArmiesOf(state, seat);
        return this._conversion.StandingOf(
                state.Position,
                converter => armies.Contains(converter.Owner)
                    && !state.Retired.Contains(converter.Owner)
                    && isMovable(converter.Kind),
                (target, owner) => !state.Teams.AreAllied(target, owner)
            )
            .Where(each => this.IsTrapped(state, each.Target))
            .Select(each => new ConvertAction(seat, each.Converter, each.Target));
    }

    /// <summary>
    /// The enemy is converted where it stands, using a die that moves its converter, if any was rolled; the turn goes
    /// on, unless the game is over.
    /// </summary>
    private Transition AfterConversion(GameState state, ConvertAction convert)
    {
        Piece converter = state.Position.PieceAt(convert.Cell)!; // a conversion is legal only by a piece standing
        Transition converted = this.WithoutDieFor(
            this.Converted(new Transition(state, []), [(convert.Target, converter.Owner)]),
            converter.Kind
        );
        return GameEnd.AfterMove(converted, this._variant) ?? this.GoneOn(converted);
    }

    /// <summary>
    /// The mercenaries the seat may hire, and those hired it may place (<see cref="Mercenaries"/>), each as a move of
    /// its kind.
    /// </summary>
    private IEnumerable<GameAction> HiringsOf(GameState state, SeatId seat, Func<PieceKindId, bool> isMovable) =>
    [
        .. this._mercenaries.HiresOf(state, seat, isMovable),
        .. this._mercenaries.DeploysOf(state, seat, isMovable),
    ];

    /// <summary>
    /// The mercenary is hired, or placed, using a die that moves its kind, if any was rolled; the turn goes on.
    /// </summary>
    private Transition AfterHiring(GameState state, GameAction hiring)
    {
        (Transition done, PieceKindId kind) = hiring switch
        {
            HireAction hire => (
                this._mercenaries.Hired(state, hire),
                state.Prisoners.First(held => held.Piece.Id == hire.Piece).Piece.Kind
            ),
            _ => (
                Mercenaries.Deployed(state, (DeployAction)hiring),
                state.Hired.First(hired => hired.Id == ((DeployAction)hiring).Piece).Kind
            ),
        };
        return this.GoneOn(this.WithoutDieFor(done, kind));
    }

    /// <summary>
    /// The piece flees, using no die; the turn stays where it was, as after a promotion: not yet rolled, at its start;
    /// but one waited on as the turn would end ends it, unless the game is over.
    /// </summary>
    private Transition AfterFlight(GameState state, FleeAction flee)
    {
        Transition fled = Flight.Fled(state with { Fleeing = null }, flee);
        return (GameEnd.AfterMove(fled, this._variant), state.Fleeing is null && state.Dice.IsEmpty) switch
        {
            ({ } over, _) => over,
            (_, true) => fled,
            _ => this.GoneOn(fled),
        };
    }

    /// <summary>
    /// A seat left with only its Raja on the board may, at the start of its own turn, end its part in the
    /// game (rules.md §10).
    /// </summary>
    private IEnumerable<RetireAction> RetirementsOf(GameState state, SeatId seat)
    {
        ImmutableList<Piece> own = [.. state.Position.Occupants.Values.Where(piece => piece.Owner == seat)];
        return state.ActingFor is null && own.Count == 1 && this.IsLeader(own[0].Kind)
            ? [new RetireAction(seat)]
            : [];
    }

    /// <summary>
    /// The promotions of the pieces of the armies the seat commands, each piece's own (if it has one) first, then
    /// into a captured piece. A piece of an enemy army waits on a die that moves its kind, unless the seat has just
    /// brought it where it may be promoted (Stated 2026-11-06).
    /// </summary>
    private IEnumerable<PromotionAction> PromotionsOf(GameState state, SeatId seat)
    {
        ImmutableHashSet<SeatId> armies = this._control.ArmiesOf(state, seat);
        ImmutableHashSet<PieceKindId> rolled = this.RolledKinds(state);
        ImmutableList<Piece> pool = this.PoolOf(state);
        return state.Position.Occupants
            .Where(occupant => armies.Contains(occupant.Value.Owner))
            .Where(occupant =>
                rolled.Contains(occupant.Value.Kind)
                || state.Teams.AreAllied(occupant.Value.Owner, seat)
                || state.PromotionDue == occupant.Key
            )
            .SelectMany(occupant => (IEnumerable<PromotionAction>)
            [
                .. this.OwnPromotionsOf(state, seat, occupant.Key, occupant.Value)
                    .Concat(this.FieldPromotionsOf(state, seat, occupant.Key, occupant.Value))
                    .Distinct(),
                .. this.FarEdgePromotionsOf(state, seat, occupant.Key, occupant.Value, pool),
            ]);
    }

    /// <summary>
    /// The captured pieces a Pawn may become: alike ones held by the same seat once, the highest-scoring first, then
    /// by owner, then by holder.
    /// </summary>
    private ImmutableList<Piece> PoolOf(GameState state) =>
    [
        .. state.Prisoners
            .DistinctBy(prisoner => (prisoner.Piece.Owner, prisoner.Piece.Kind, prisoner.Holder))
            .OrderByDescending(prisoner => this._variant.Points[prisoner.Piece.Kind])
            .ThenBy(prisoner => prisoner.Piece.Owner.Value)
            .ThenBy(prisoner => prisoner.Holder.Value)
            .Select(prisoner => prisoner.Piece),
    ];

    /// <summary>
    /// The kinds the piece on <paramref name="cell"/> may become there, now: by its own promotion, or into a captured
    /// piece; none, if it may not be promoted there.
    /// </summary>
    public ImmutableList<PieceKindId> PromotionsOf([Required] GameState state, CellId cell) =>
        state.Position.PieceAt(cell) is { } piece
            ?
            [
                .. this.OwnPromotionsOf(state, piece.Owner, cell, piece)
                    .Select(promotion => promotion.Becomes)
                    .Concat(this.FarEdgePromotionsOf(state, piece.Owner, cell, piece, this.PoolOf(state))
                        .Select(promotion =>
                            state.Prisoners.First(prisoner => prisoner.Piece.Id == promotion.Into).Piece.Kind
                        )
                    )
                    .Distinct(),
            ]
            : [];

    /// <summary>
    /// A piece with a promotion of its own (<see cref="Chaturaji2027Variant.OwnPromotions"/>), standing within its
    /// rows of the far edge, or its zone, may become any kind it names, for its own army, free (specification
    /// §6.2); so may one that has stood there, wherever it is, if its promotion keeps
    /// (<see cref="OwnPromotion.IsKept"/>); a retired seat's, which no one moves, may not.
    /// </summary>
    private IEnumerable<PromoteOwnAction> OwnPromotionsOf(GameState state, SeatId seat, CellId cell, Piece piece) =>
        this._variant.OwnPromotions.TryGetValue(piece.Kind, out OwnPromotion? own)
        && (this.IsWhereOwnPromotes(state, own, cell, piece) || IsKept(state, own, piece))
        && !state.Retired.Contains(piece.Owner)
            ? own.Into.Select(kind => new PromoteOwnAction(seat, cell, kind))
            : [];

    private static bool IsKept(GameState state, OwnPromotion own, Piece piece) =>
        own.IsKept && state.PromotionsKept.Contains(piece.Id);

    /// <summary>
    /// <paramref name="state"/>, the piece just moved counted among those keeping their own promotion
    /// (<see cref="GameState.PromotionsKept"/>) if its move started or ended where it may be promoted, and its
    /// promotion keeps.
    /// </summary>
    private GameState Kept(GameState state, Piece mover, MoveAction move) =>
        this._variant.OwnPromotions.TryGetValue(mover.Kind, out OwnPromotion? own)
        && own.IsKept
        && (this.IsWhereOwnPromotes(state, own, move.From, mover)
            || this.IsWhereOwnPromotes(state, own, move.To, mover))
            ? state with { PromotionsKept = state.PromotionsKept.Add(mover.Id) }
            : state;

    private bool IsWhereOwnPromotes(GameState state, OwnPromotion own, CellId cell, Piece piece) =>
        own.Zone is { } zone
            ? zone(state, this._grid, piece, cell)
            : this.RowsAhead(cell, state.SeatOf(piece.Owner).Forward) < own.Ranks;

    /// <summary>
    /// Each Pawn (each piece of the variant's <see cref="Chaturaji2027Variant.Promotables"/>) that stands on the far
    /// edge - with nowhere forward left to go - may become any captured piece, whoever holds it: the piece goes back
    /// to its own army (rules.md §8). Pieces alike held by the same seat are offered once - the first taken - the
    /// highest-scoring first, then by owner, then by holder. In a game whose creator chose so
    /// (<see cref="GameState.PromotesAtSide"/>), on the edge to its right too, as its army faces (Stated 2026-11-13:
    /// "allowing infantry to be promoted when they get to the right side of the board"; Proposed: as at the far
    /// edge, into a captured piece, its own promotion still at the far edge alone). Only there: a piece that steps
    /// away, or is taken and comes back, keeps no chance to become a captured piece (open question Q8, answered
    /// 2026-12-23: "Promotions to captured pieces should only happen on the last row").
    /// </summary>
    private IEnumerable<PromoteAction> FarEdgePromotionsOf(
        GameState state,
        SeatId seat,
        CellId cell,
        Piece piece,
        ImmutableList<Piece> pool
    ) =>
        this._variant.Promotables.Contains(piece.Kind) && this.IsAtPromotingEdge(state, cell, piece)
            ? pool.Where(into => this.MayBecome(piece, into)).Select(into => new PromoteAction(seat, cell, into.Id))
            : [];

    /// <summary>
    /// Whether the piece has nowhere forward left to go; or, in a game promoting at the side, nowhere to its right.
    /// </summary>
    private bool IsAtPromotingEdge(GameState state, CellId cell, Piece piece)
    {
        Direction forward = state.SeatOf(piece.Owner).Forward;
        return this._grid.Step(cell, forward) is null
            || (state.PromotesAtSide && this._grid.Step(cell, new Direction(forward.Second, -forward.First)) is null);
    }

    /// <summary>How many rows lie ahead of <paramref name="cell"/>, facing <paramref name="forward"/>: 0 on the edge.
    /// </summary>
    private int RowsAhead(CellId cell, Direction forward) =>
        this._grid.Step(cell, forward) is { } next ? 1 + this.RowsAhead(next, forward) : 0;

    /// <summary>Into any piece but a Pawn of its own army; into another army's Pawn, as the rules are set.</summary>
    private bool MayBecome(Piece pawn, Piece piece) =>
        !this.IsPawn(piece) || (this._pawnPromotion == PawnPromotion.OtherArmies && piece.Owner != pawn.Owner);

    private bool IsPawn(Piece piece) => this._variant.Pawns.Contains(piece.Kind);

    /// <summary>
    /// Promoting a piece of an enemy army takes a die that moves its kind; one's own team's, none; nor one just
    /// brought where it may be promoted, whoever's it is (Stated 2026-11-06).
    /// </summary>
    private static bool UsesDie(GameState state, PromotionAction promotion) =>
        state.PromotionDue != promotion.Cell
        && !state.Teams.AreAllied(state.Position.PieceAt(promotion.Cell)!.Owner, promotion.Actor);

    private ImmutableHashSet<PieceKindId> RolledKinds(GameState state) =>
        [.. state.Dice.SelectMany(this._dice.KindsOf)];

    /// <summary>
    /// The moves of the armies the seat commands, but a retired Raja's: no one moves it (§10); and, on its own turn,
    /// of its team's shared pieces (<see cref="GameState.Shared"/>, §9).
    /// </summary>
    private IEnumerable<GameAction> MovesOf(GameState state, SeatId seat, Func<PieceKindId, bool> isMovable)
    {
        ImmutableHashSet<SeatId> armies = this._control.ArmiesOf(state, seat);
        bool IsShared(Piece piece) =>
            state.ActingFor is null && state.Shared.Contains(piece.Id) && state.Teams.AreAllied(piece.Owner, seat);
        return state.Position.Occupants
            .Where(occupant =>
                (armies.Contains(occupant.Value.Owner) || IsShared(occupant.Value)) && isMovable(occupant.Value.Kind)
            )
            .Where(occupant =>
                !state.Retired.Contains(occupant.Value.Owner) || !this.IsLeader(occupant.Value.Kind)
            )
            .SelectMany(occupant => this.MovesFrom(state, occupant.Key, occupant.Value, seat))
            .Select(move => new MoveAction(seat, move.From, move.To)
            {
                Captures = move.Captured is not null && this.IsSwap(state, move.From, move.Mover, move.To),
            })
            .Distinct();
    }

    /// <summary>
    /// How <paramref name="piece"/> moves, where a restriction of its is bought off (specification §7): with its
    /// movement restriction lifted, as the variant says it then moves; with its area restriction lifted, with the
    /// moves that adds too; else none, its kind's own.
    /// </summary>
    private ImmutableList<MovementRule>? MovementOf(GameState state, Piece piece)
    {
        ImmutableList<MovementRule>? freed = state.IsLifted(piece, LiftKind.Movement)
            ? this._variant.MovementLifted.GetValueOrDefault(piece.Kind)
            : null;
        ImmutableList<MovementRule>? added = state.IsLifted(piece, LiftKind.Area)
            ? this._variant.AreaLiftAdds.GetValueOrDefault(piece.Kind)
            : null;
        return (freed, added) switch
        {
            (null, null) => null,
            _ => [.. freed ?? this._variant.Kinds[piece.Kind].Movement, .. added ?? []],
        };
    }

    /// <summary>
    /// A piece moves the way its own army faces, as the board lets it, with its start-row powers, castling, the
    /// flying-general capture and steps, slides and hops along palace lines, if it has them; a Pawn may also swap with
    /// one back to back.
    /// </summary>
    private IEnumerable<Move> MovesFrom(GameState state, CellId cell, Piece piece, SeatId mover)
    {
        bool MayTake(Piece target) => this.IsCapturable(state, target, mover);
        bool isJumpByJump = this._variant.IsJumpByJump;
        return this._moves.MovesFrom(
                state.Position,
                cell,
                state.SeatOf(piece.Owner),
                MayTake,
                isJumpByJump,
                this.MovementOf(state, piece)
            )
            .Concat(this._startRows.MovesFrom(state, cell, piece, mover, MayTake))
            .Concat(this._castling.MovesFrom(state, cell, piece))
            .Concat(this._flying.MovesFrom(state, cell, piece, MayTake))
            .Concat(this._palaceSteps.MovesFrom(state, cell, piece, MayTake))
            .Concat(this._palaceSlides.MovesFrom(state, cell, piece, MayTake))
            .Distinct()
            .Where(move => this.MayGo(state, move))
            .Concat(this.SwapsFrom(state, cell, piece));
    }

    /// <summary>
    /// The cells a piece of an army not allied with <paramref name="seat"/>'s could capture a leader on, as a castling
    /// leader would be: every cell any piece could capture on, and those a flyer could take a leader on.
    /// </summary>
    private ImmutableHashSet<CellId> AttackedAgainst(GameState state, SeatId seat)
    {
        ImmutableList<KeyValuePair<CellId, Piece>> enemies =
        [
            .. state.Position.Occupants.Where(occupant => !state.Teams.AreAllied(occupant.Value.Owner, seat)),
        ];
        return
        [
            .. enemies
                .Select(enemy => enemy.Value.Owner)
                .Distinct()
                .SelectMany(enemy => this.AttacksOf(state, enemy))
                .Select(attack => attack.Target),
            .. enemies
                .SelectMany(enemy => this._flying.ReachFrom(state, enemy.Key, enemy.Value)
                    .Where(target => this.MayGo(state, new Move(enemy.Value, enemy.Key, target, null)))
                ),
        ];
    }

    /// <summary>Whether the board lets a piece make the move its kind allows.</summary>
    private bool MayGo(GameState state, Move move) => this._variant.MayMove?.Invoke(state, this._grid, move) ?? true;

    /// <summary>
    /// A Pawn facing an allied Pawn of another army, back to back, may swap places with it: its move
    /// (rules.md §4).
    /// </summary>
    private IEnumerable<Move> SwapsFrom(GameState state, CellId cell, Piece piece) =>
        this.IsSwap(state, cell, piece, this.Ahead(state, cell, piece))
            ? [new Move(piece, cell, this.Ahead(state, cell, piece).GetValueOrDefault(), null)]
            : [];

    /// <summary>The cell a piece faces, if the board goes on that way.</summary>
    private CellId? Ahead(GameState state, CellId cell, Piece piece) =>
        this._grid.Step(cell, state.SeatOf(piece.Owner).Forward);

    /// <summary>Whether a Pawn on <paramref name="cell"/> going to <paramref name="target"/> swaps there.</summary>
    private bool IsSwap(GameState state, CellId cell, Piece piece, CellId? target)
    {
        Piece? other = target is { } ahead ? state.Position.PieceAt(ahead) : null;
        return this._variant.Swappers.Contains(piece.Kind)
            && other is { } facing
            && this._variant.Swappers.Contains(facing.Kind)
            && facing.Owner != piece.Owner
            && state.Teams.AreAllied(facing.Owner, piece.Owner)
            && this.Ahead(state, target.GetValueOrDefault(), facing) is { } behind
            && behind == cell;
    }

    /// <summary>
    /// Any piece the mover moves takes the mover's enemies, and a piece of the mover's own team too, while an
    /// enemy holds that piece's throne, commanding it (rules.md §6.4): the page's safety keeps a person from it.
    /// </summary>
    private bool IsCapturable(GameState state, Piece target, SeatId mover) =>
        !state.Teams.AreAllied(target.Owner, mover) || this._control.OccupierOf(state, target.Owner) is not null;

    private Transition Decided(GameState state, GameAction action)
    {
        bool isLegal = this.LegalActions(state).Contains(action);
        return isLegal
            ? this.Act(state, action)
            : throw new IllegalActionException(action);
    }

    private Transition Act(GameState state, GameAction action) =>
        action switch
        {
            RollAction => new Transition(state with { AwaitedDice = new DiceRequest(TurnDice, this._dice.Sides) }, []),
            MoveAction move => this.AfterMove(state, move),
            PromoteAction promote => this.Promoted(state, promote, FromPrisoner(state, promote)),
            PromoteOwnAction promote => this.PromotedOwn(state, promote),
            EscapeAction escape => this.Escaped(state, escape),
            FleeAction flee => this.AfterFlight(state, flee),
            CaptureAction capture => this.AfterInPlaceCapture(state, capture),
            ConvertAction convert => this.AfterConversion(state, convert),
            HireAction or DeployAction => this.AfterHiring(state, action),
            HandOverAction handOver => HandedToRegent(state, handOver),
            RetireAction retire => this.Retired(state, retire),
            AnswerEndAction answer => Agreement.Answered(state, answer),
            PetitionAction petition => this.Petitioned(state, petition),
            AnswerDefectionAction answer => AnsweredDefection(state, answer),
            AnswerPetitionAction answer => AnsweredPetition(state, answer),
            AcceptAction accept => this.Accepted(state, accept),
            PlaceAction place => this._ransom.Placed(state, place),
            DeclineAction => Ransom.Declined(state),
            _ when state.Jumping is not null => this.GoneOn(new Transition(state with { Jumping = null }, [])),
            _ when state.Fleeing is not null => this.GoneOn(new Transition(state with { Fleeing = null }, [])),
            _ when state.PromotionDue is not null =>
                this.GoneOn(new Transition(state with { PromotionDue = null }, [])),
            _ when state.IsRansomWindow => this.Handed(new Transition(state, [])),
            _ when state.Dice.IsEmpty => this.IdlePass(new Transition(state, []), Ransom.MayOffer(state)),
            _ => this.Declined(new Transition(state, []), Ransom.MayOffer(state), hasPassed: true),
        };

    /// <summary>The seat retires; if its team has only retired Rajas left, the game ends (rules.md §10).</summary>
    private Transition Retired(GameState state, RetireAction retire)
    {
        Transition retired = new(
            state with { Retired = state.Retired.Add(retire.Actor) },
            [new RajaRetired(retire.Actor)]
        );
        return GameEnd.AfterMove(retired, this._variant) ?? this.Handed(retired);
    }

    /// <summary>
    /// The offer is accepted; a seat that had given up its turns, still offered ransoms, rejoins the game by
    /// accepting one (rules.md §10).
    /// </summary>
    private Transition Accepted(GameState state, AcceptAction accept)
    {
        Transition rejoined = state.Resigned.Contains(accept.Actor)
            ? Agreement.Rejoined(state, new RejoinAction(accept.Actor))
            : new Transition(state, []);
        Transition accepted = this._ransom.Accepted(rejoined.State);
        return accepted with { Events = [.. rejoined.Events, .. accepted.Events] };
    }

    /// <summary>The regent decides the rest of the turn, for the seat whose turn it is (rules.md §6.2).</summary>
    private static Transition HandedToRegent(GameState state, HandOverAction handOver) =>
        new(
            state with { DecidingSeat = handOver.Regent, ActingFor = handOver.Actor },
            [new TurnHandedOver(handOver.Actor, handOver.Regent)]
        );

    /// <exception cref="IllegalActionException">The seat may not propose ending the game now.</exception>
    private Transition Proposed(GameState state, ProposeEndAction propose) =>
        this.MayProposeEnd(state, propose.Actor)
            ? Agreement.Proposed(state, propose)
            : throw new IllegalActionException(propose);

    /// <exception cref="IllegalActionException">The seat may not vote so now.</exception>
    private Transition Voted(GameState state, VoteAwayAction vote) =>
        this.MayVoteAway(state, vote.Actor, vote.Absent)
            ? Away.Voted(state, vote)
            : throw new IllegalActionException(vote);

    /// <summary>The deciding seat, away, passes, and has missed one more turn.</summary>
    /// <exception cref="IllegalActionException">The seat does not decide, or its decision is timed.</exception>
    private Transition PassedAway(GameState state, PassAwayAction pass)
    {
        SeatId seat = pass.Actor;
        bool mayPass = state.DecidingSeat == seat && state.AwaitedDice is null && this.TimerOf(state) is null;
        Transition missed = mayPass
            ? Away.Missed(state, seat, this._awayTurns)
            : throw new IllegalActionException(pass);
        Transition passed = this.Act(missed.State, new PassAction(seat));
        return passed with { Events = [.. missed.Events, .. passed.Events] };
    }

    /// <summary>
    /// The face-off: the faced leader taken by the caller's seat, the caller by the faced leader's, both scoring;
    /// whoever decided still does, unless the game is over.
    /// </summary>
    /// <exception cref="IllegalActionException">The seat may not call this face-off now.</exception>
    private Transition FacedOff(GameState state, FaceOffAction faceOff)
    {
        Piece caller = this.ChancesOf(state, faceOff.Actor).Contains(faceOff)
            ? state.Position.PieceAt(faceOff.Caller)!
            : throw new IllegalActionException(faceOff);
        Piece faced = state.Position.PieceAt(faceOff.Faced)!;
        Position position = new(state.Position.Occupants.Remove(faceOff.Caller).Remove(faceOff.Faced));
        Transition called = new(
            state with
            {
                Position = position,
                Passages = [.. state.Passages.Where(passage => position.PieceAt(passage.To) is not null)],
            },
            [new LeadersFacedOff(caller, faced, faceOff.Actor, faceOff.Caller, faceOff.Faced)]
        );
        Transition taken = this.Captured(
            this.Captured(called, faced, faceOff.Actor, faceOff.Faced),
            caller,
            faced.Owner,
            faceOff.Caller
        );
        return GameEnd.AfterMove(taken, this._variant) ?? taken;
    }

    /// <summary>
    /// A piece taken <i>en passant</i> out of turn (Stated 2026-11-06): no die used, and whoever decided still does,
    /// unless the game is over.
    /// </summary>
    /// <exception cref="IllegalActionException">The seat may not take so now.</exception>
    private Transition TakenInPassing(GameState state, MoveAction move)
    {
        Transition taken = this.ChancesOf(state, move.Actor).Contains(move)
            ? this.Moved(state, move)
            : throw new IllegalActionException(move);
        return GameEnd.AfterMove(taken, this._variant) ?? taken;
    }

    /// <summary>Whatever a seat plays itself shows it is not away.</summary>
    private static Transition Attended(GameAction action, Transition transition) =>
        Away.IsPlaying(action) ? Away.Present(transition, action.Actor) : transition;

    /// <exception cref="IllegalActionException">The seat may not rejoin the game now.</exception>
    private Transition Rejoined(GameState state, RejoinAction rejoin) =>
        this.MayRejoin(state, rejoin.Actor)
            ? Agreement.Rejoined(state, rejoin)
            : throw new IllegalActionException(rejoin);

    /// <summary>
    /// A seat that has given up its turns passes on whatever it is left to decide that no timer decides
    /// for it (rules.md §10): its turn, or its share of another's; and on offering ransoms once its turn is
    /// over, which the clock would only make the others wait for.
    /// </summary>
    private Transition Unstalled(Transition transition)
    {
        GameState state = transition.State;
        bool isItsOwn = this.TimerOf(state) is null || state is { IsRansomWindow: true, Offer: null };
        return state.DecidingSeat is { } seat && state.Resigned.Contains(seat) && isItsOwn
            ? this.Unstalled(Followed(transition, this.Act(state, new PassAction(seat)), new TurnGivenUp(seat)))
            : transition;
    }

    private static Transition Followed(Transition first, Transition then, GameEvent between) =>
        then with { Events = [.. first.Events, between, .. then.Events] };

    /// <summary>
    /// The offer waits on its receiver's answer; but prisoners given back to their own team, asking nothing, go
    /// home at once, unless they are an ally's whose throne an enemy holds: that ally is asked first (rules.md §8).
    /// </summary>
    /// <exception cref="IllegalActionException">The offer may not be made.</exception>
    private Transition Offered(GameState state, OfferAction offer) =>
        (Ransom.IsValid(state, offer), this.IsAsked(state, offer)) switch
        {
            (false, _) => throw new IllegalActionException(offer),
            (_, true) => Ransom.Offered(state, offer),
            _ => this._ransom.Released(state, offer),
        };

    private bool IsAsked(GameState state, OfferAction offer) =>
        !state.Teams.AreAllied(offer.Receiver, offer.Actor)
        || !offer.Asked.IsEmpty
        || (offer.Receiver != offer.Actor && this._control.OccupierOf(state, offer.Receiver) is not null);

    /// <summary>The Pawn becomes the captured piece, for that piece's own army: the prisoner is freed.</summary>
    private static (Piece Into, GameState State) FromPrisoner(GameState state, PromoteAction promote)
    {
        Prisoner prisoner = state.Prisoners.First(held => held.Piece.Id == promote.Into);
        return (prisoner.Piece, state with { Prisoners = state.Prisoners.Remove(prisoner) });
    }

    /// <summary>
    /// The piece becomes the kind its own promotion names, still itself, and its army's; keeping each lift bought for
    /// it that the kind it becomes has one of too (2026-11-26: "If a lifted piece is promoted; the promoted piece can
    /// keep the lift (only if/as/when it makes sense)"), the rest gone with what it was.
    /// </summary>
    private (Piece Into, GameState State) Become(GameState state, PromoteOwnAction promote)
    {
        Piece piece = state.Position.PieceAt(promote.Cell)!;
        Piece into = piece with { Kind = promote.Becomes };
        ImmutableList<Lift> kept =
        [
            .. LiftKinds
                .Where(restriction => state.IsLifted(piece, restriction))
                .Where(restriction => this._variant.Drafting!.LiftPrice(into.Kind, restriction) is not null)
                .Select(restriction => new Lift(into.Id, into.Kind, restriction)),
        ];
        return (into, state with { Lifts = [.. state.Lifts.Where(lift => lift.Piece != piece.Id), .. kept] });
    }

    /// <summary>
    /// The piece becomes <paramref name="becoming"/>'s piece - unless that leaves only Rajas on the board.
    /// Promoting one's own team's piece uses no die, so the turn goes on as it was; an enemy's uses a die, as a
    /// move does; a piece just come to where it may be promoted lets the turn go on from that move.
    /// </summary>
    private Transition Promoted(GameState state, PromotionAction promote, (Piece Into, GameState State) becoming)
    {
        Piece pawn = state.Position.PieceAt(promote.Cell)!; // the promotion is legal, so the piece stands there
        GameState promoted = this._mercenaries.Promoted(becoming.State, pawn, becoming.Into) with
        {
            Position = state.Position.Place(promote.Cell, becoming.Into),
            PromotionDue = null,
            PromotionsKept = becoming.State.PromotionsKept.Remove(pawn.Id),
        };
        Transition transition = this.Triumphed(
            new Transition(promoted, [new PiecePromoted(pawn, becoming.Into, promote.Cell, promote.Actor)]),
            promote.Actor,
            promote.Cell
        );
        bool usesDie = UsesDie(state, promote);
        Transition used = usesDie
            ? this.WithoutDieFor(transition, pawn.Kind)
            : transition;
        return (GameEnd.AfterMove(transition, this._variant), usesDie || state.PromotionDue is not null) switch
        {
            ({ } over, _) => over,
            (_, true) => this.GoneOn(used),
            _ => used,
        };
    }

    /// <summary>
    /// The prisoner goes back onto the board for its own army, taking whatever stands there, and uses up
    /// both dice: the turn is over. So does a piece that fled, held by no one.
    /// </summary>
    private Transition Escaped(GameState state, EscapeAction escape)
    {
        Prisoner? prisoner = state.Prisoners.FirstOrDefault(held => held.Piece.Id == escape.Piece);
        Piece piece = prisoner?.Piece ?? state.Fled.First(fled => fled.Id == escape.Piece);
        Piece? captured = state.Position.PieceAt(escape.Home);
        GameState escaped = Farming.Stopped(state, escape.Actor) with
        {
            Position = state.Position.Place(escape.Home, piece),
            Prisoners = prisoner is null ? state.Prisoners : state.Prisoners.Remove(prisoner),
            Fled = state.Fled.Remove(piece),
            Dice = [],
        };
        Transition transition = new(
            escaped,
            [new PieceEscaped(piece, escape.Home, escape.Actor, captured, prisoner?.Holder)]
        );
        Transition taken = this.Triumphed(
            captured is null
                ? transition
                : this.Captured(transition, captured, escape.Actor, escape.Home),
            escape.Actor,
            escape.Home
        );
        return GameEnd.AfterMove(taken, this._variant) ?? this.GoneOn(taken);
    }

    /// <exception cref="IllegalActionException">The game is not waiting on these dice.</exception>
    private Transition Rolled(GameState state, DiceAction dice)
    {
        GameState rolled = IsAwaited(state, dice)
            ? state with { AwaitedDice = null }
            : throw new IllegalActionException(dice);
        return rolled.RollOff.IsEmpty
            ? this.TurnRolled(rolled, dice)
            : this.RolledOff(rolled, dice.Values[0]);
    }

    private static bool IsAwaited(GameState state, DiceAction dice) =>
        state.AwaitedDice is { } request
        && dice.Actor == state.DecidingSeat
        && dice.Values.Count == request.Count
        && dice.Values.All(value => value >= 1 && value <= request.Sides);

    private Transition TurnRolled(GameState state, DiceAction dice)
    {
        Transition rolled = new(state with { Dice = dice.Values }, [new DiceRolled(dice.Actor, dice.Values)]);
        return this.HasUsableDie(rolled.State)
            ? rolled
            : this.Declined(Forfeited(rolled), mayHaveOffered: false, hasPassed: false);
    }

    /// <summary>
    /// One more roll to see who goes first. Once every contender has rolled, those who rolled highest
    /// roll again, until one alone has: their die is the opening move (rules.md §4, §11).
    /// </summary>
    private Transition RolledOff(GameState state, int value)
    {
        SeatId seat = state.DecidingSeat!.Value; // the game awaited this seat's die
        GameState rolled = state with { Dice = state.Dice.Add(value) };
        ImmutableList<GameEvent> events = [new RollOffRolled(seat, value)];
        return rolled.Dice.Count < rolled.RollOff.Count
            ? new Transition(this.NextToRollOff(rolled, rolled.RollOff[rolled.Dice.Count], rolled.Dice), events)
            : this.RollOffSettled(rolled, events);
    }

    private Transition RollOffSettled(GameState state, ImmutableList<GameEvent> events)
    {
        int highest = state.Dice.Max();
        ImmutableList<SeatId> leaders = [.. state.RollOff.Where((_, index) => state.Dice[index] == highest)];
        GameState opened = state with
        {
            RollOff = [],
            DecidingSeat = leaders[0],
            TurnNumber = OpeningTurn,
            Dice = [highest],
        };
        GameState again = this.NextToRollOff(state with { RollOff = leaders }, leaders[0], []);
        return leaders.Count > 1
            ? new Transition(again, events.Add(new RollOffTied(leaders)))
            : this.EndTurnIfStuck(new Transition(opened, events.Add(new RollOffWon(leaders[0], highest))));
    }

    /// <summary>
    /// <paramref name="state"/> as though the piece just moved kept no promotion: so that the game waits on a
    /// promotion only where the move brought it, never on one the piece merely kept (the user, 2026-12-23: "I shouldn't
    /// need to actively decline it every time -- I just need a way to see it is promotable"; the board rings it, and
    /// picking it up offers it).
    /// </summary>
    private static GameState Unkept(GameState state, Piece mover) =>
        state with
        {
            PromotionsKept = state.PromotionsKept.Remove(mover.Id),
            ThroneTenure = state.ThroneTenure.Remove(mover.Id),
        };

    private GameState NextToRollOff(GameState state, SeatId seat, ImmutableList<int> rolled) =>
        state with { DecidingSeat = seat, Dice = rolled, AwaitedDice = this.RollOffDie };

    /// <summary>
    /// A deliberate move ends the turn; a rolled one uses up its die. A Pawn come to the far edge, if it
    /// may be promoted, waits on that first (rules.md §8). A piece that has jumped, where a chain is played jump by
    /// jump, may go on jumping, with no die, while it can, or stop; a jump that goes on from one uses no die either.
    /// A piece just come to where it may leave the board may leave at once, with no die, or stay; the game waits on
    /// that only if the turn would end, the piece free to leave at any later point of the turn otherwise. A promotion
    /// only kept never waits (<see cref="Unkept"/>).
    /// </summary>
    private Transition AfterMove(GameState state, MoveAction move)
    {
        Piece mover = state.Position.PieceAt(move.From)!; // the move is legal, so a piece stands there
        bool hasJumped = this._variant.IsJumpByJump
            && !this.JumpedBy(state, move, mover, target => this.IsCapturable(state, target, move.Actor)).IsEmpty;
        GameState free = state with { Jumping = null };
        Transition moved = this._farming.Tallied(free, move, this.Moved(free, move));
        Transition unkept = state.Jumping is null ? this.WithoutDieFor(moved, mover.Kind) : moved;
        Transition used = unkept with { State = this.Kept(unkept.State, mover, move) };
        GameState due = used.State with { PromotionDue = move.To };
        bool isDue = this.PromotionsOf(Unkept(due, mover), move.Actor).Any(promotion => promotion.Cell == move.To);
        GameState jumping = used.State with { Jumping = move.To };
        bool goesOn = hasJumped && this.JumpsOn(jumping, move.To, move.Actor).Any();
        bool isArrived = this._flight.IsArrived(used.State, move.To)
            && (used.State.Dice.IsEmpty || !this.HasUsableDie(used.State));
        return (GameEnd.AfterMove(moved, this._variant), isDue, goesOn, isArrived) switch
        {
            ({ } over, _, _, _) => over,
            (_, true, _, _) => used with { State = due },
            (_, _, true, _) => used with { State = jumping },
            (_, _, _, true) => used with { State = used.State with { Fleeing = move.To } },
            _ => this.GoneOn(used),
        };
    }

    /// <summary>
    /// Uses up a die that lets <paramref name="kind"/> move, if any was rolled: a deliberate move uses
    /// none (and removes 0, which no die shows).
    /// </summary>
    private Transition WithoutDieFor(Transition transition, PieceKindId kind)
    {
        GameState state = transition.State;
        int die = state.Dice.FirstOrDefault(value => this._dice.KindsOf(value).Contains(kind));
        return transition with { State = state with { Dice = state.Dice.Remove(die) } };
    }

    /// <summary>
    /// The turn goes on with the dice left, if any; else it is over. While an enemy Raja still sits on
    /// the throne of the seat whose turn it is, its first move is all it gets: the occupier moves for it
    /// next (rules.md §6.3).
    /// </summary>
    private Transition GoneOn(Transition transition) =>
        transition.State.Dice.IsEmpty
            ? this.PassTurn(transition)
            : this.HandOverOrGoOn(transition);

    private Transition HandOverOrGoOn(Transition transition) =>
        this.OccupierToHandTo(transition.State) is { } occupier
            ? this.HandedOver(transition, occupier)
            : this.EndTurnIfStuck(transition);

    /// <summary>
    /// Dice left unused: the occupier of the seat's throne may use them, if any; the occupier leaves those it
    /// does not use to the seat (rules.md §6.3); else the turn ends - with no window to offer ransoms if the
    /// seat <paramref name="mayHaveOffered"/> before it passed. The log says whether the seat
    /// <paramref name="hasPassed"/>, or could use none of its dice.
    /// </summary>
    private Transition Declined(Transition transition, bool mayHaveOffered, bool hasPassed)
    {
        GameState state = transition.State;
        SeatId deciding = state.DecidingSeat!.Value; // a seat decides while dice are left
        bool isOccupier = state.ActingFor is { } seat && !state.Teams.AreAllied(deciding, seat);
        return (this.OccupierToHandTo(state), isOccupier) switch
        {
            ({ } occupier, _) => this.HandedOver(transition, occupier, hasPassed),
            (_, true) => this.HandedBack(transition),
            _ => this.PassTurn(transition, mayHaveOffered),
        };
    }

    /// <summary>The seat whose turn it is has the dice its occupier left, to use or not, as it will.</summary>
    private Transition HandedBack(Transition transition)
    {
        GameState state = transition.State;
        SeatId occupier = state.DecidingSeat!.Value; // the occupier decided to leave them
        SeatId seat = state.ActingFor!.Value; // for the seat it moved for
        GameState back = state with { DecidingSeat = seat, ActingFor = null, IsHandedBack = true };
        return this.EndTurnIfStuck(new Transition(back, transition.Events.Add(new TurnHandedBack(occupier, seat))));
    }

    /// <summary>
    /// The enemy on the throne of the seat whose turn it is, before it has moved for that seat this turn -
    /// while the seat, or its regent, decides - unless it has left the seat the rest.
    /// </summary>
    private SeatId? OccupierToHandTo(GameState state)
    {
        SeatId deciding = state.DecidingSeat!.Value; // a seat decides while dice are left
        SeatId seat = state.ActingFor ?? deciding;
        return state.Teams.AreAllied(deciding, seat) && !state.IsHandedBack
            ? this._control.OccupierOf(state, seat)
            : null;
    }

    private Transition HandedOver(Transition transition, SeatId occupier, bool hasPassed = false)
    {
        GameState state = transition.State;
        SeatId seat = (state.ActingFor ?? state.DecidingSeat)!.Value; // a seat decides while dice are left
        GameState shared = state with { DecidingSeat = occupier, ActingFor = seat };
        TurnShared handed = new(seat, occupier) { HasPassed = hasPassed };
        return this.EndTurnIfStuck(new Transition(shared, transition.Events.Add(handed)));
    }

    /// <summary>A die no piece can use is forfeit; once no die is left to use, the turn passes.</summary>
    private Transition EndTurnIfStuck(Transition transition) =>
        this.HasUsableDie(transition.State)
            ? transition
            : this.PassTurn(Forfeited(transition));

    /// <summary>The deciding seat loses the dice it has left, which nothing it commands can use.</summary>
    private static Transition Forfeited(Transition transition)
    {
        GameState state = transition.State;
        SeatId seat = state.DecidingSeat!.Value; // dice are only rolled and used by the deciding seat
        return transition with { Events = transition.Events.Add(new DiceForfeited(seat, state.Dice)) };
    }

    private bool HasUsableDie(GameState state) => this.MayUse(state, this.RolledKinds(state).Contains);

    /// <summary>
    /// Whether the deciding seat may move a piece of a kind <paramref name="isRolled"/> lets move, promote
    /// an enemy Pawn with such a die, let a piece escape, or hire or place a mercenary of such a kind.
    /// </summary>
    private bool MayUse(GameState state, Func<PieceKindId, bool> isRolled) =>
        this.MayMove(state, isRolled)
        || this.EscapesOf(state, state.DecidingSeat!.Value).Any()
        || this.InPlaceCapturesOf(state, state.DecidingSeat!.Value, isRolled).Any()
        || this.ConversionsOf(state, state.DecidingSeat!.Value, isRolled).Any()
        || this.HiringsOf(state, state.DecidingSeat!.Value, isRolled).Any();

    /// <summary>
    /// Whether the deciding seat may move a piece of a kind <paramref name="isRolled"/> lets move, or promote
    /// an enemy Pawn with such a die.
    /// </summary>
    private bool MayMove(GameState state, Func<PieceKindId, bool> isRolled)
    {
        SeatId seat = state.DecidingSeat!.Value; // dice are only rolled and used by the deciding seat
        return this.MovesOf(state, seat, isRolled).Any()
            || this.PromotionsOf(state, seat)
                .Any(promotion =>
                    UsesDie(state, promotion) && isRolled(state.Position.PieceAt(promotion.Cell)!.Kind)
                );
    }

    /// <summary>
    /// A turn passed without moving: enough of those in a row end the game, as many rounds as the game's creator set
    /// (<see cref="GameState.IdleRounds"/>), else the server's own. Having passed it when it
    /// <paramref name="mayHaveOffered"/>, the seat gets no window to offer ransoms.
    /// </summary>
    private Transition IdlePass(Transition transition, bool mayHaveOffered)
    {
        GameState state = transition.State;
        SeatId seat = (state.ActingFor ?? state.DecidingSeat)!.Value; // someone just took a turn
        int rounds = state.IdleRounds ?? this._idleRounds;
        Transition counted = transition with { State = state with { IdlePasses = state.IdlePasses + 1 } };
        return GameEnd.AfterIdlePass(counted, rounds) ?? Warned(
            this.Ending(counted, mayHaveOffered),
            GameEnd.IsLastIdleRound(counted.State, rounds),
            new IdleWarned(seat, rounds - 1)
        );
    }

    /// <summary>The transition, telling everyone the game may soon end, if it <paramref name="isNear"/>.</summary>
    private static Transition Warned(Transition transition, bool isNear, GameEvent warning) =>
        isNear
            ? transition with { Events = transition.Events.Add(warning) }
            : transition;

    /// <summary>
    /// The turn passes: idly, if no die rolled was used, as a roll and then a pass is a pass (rules.md §10); or if it
    /// leaves the board and the prisoners as it found them, a piece moved there and back being "effectively a pass"
    /// (the user's word of 2026-11-20), counted on from the passes before it.
    /// </summary>
    private Transition PassTurn(Transition transition, bool mayHaveOffered = false)
    {
        GameState state = transition.State;
        TurnStart start = state.TurnStart!; // every action is played from a turn's start
        return (state.Dice.Count == TurnDice, GameEnd.KeyOf(state) == start.Key) switch
        {
            (true, _) => this.IdlePass(transition, mayHaveOffered),
            (_, true) => this.IdlePass(
                transition with { State = state with { IdlePasses = start.IdlePasses } },
                mayHaveOffered
            ),
            _ => this.Ending(transition with { State = state with { IdlePasses = 0 } }, mayHaveOffered),
        };
    }

    /// <summary>
    /// The turn is over. A seat holding prisoners may still offer ransoms (rules.md §8) before it
    /// passes, unless it has given up its turns, or chose to pass when it <paramref name="mayHaveOffered"/>
    /// instead; any other seat's turn passes now.
    /// </summary>
    private Transition Ending(Transition transition, bool mayHaveOffered = false)
    {
        GameState state = transition.State;
        SeatId seat = (state.ActingFor ?? state.DecidingSeat)!.Value; // someone just took a turn
        GameState window = state with
        {
            DecidingSeat = seat,
            ActingFor = null,
            AwaitedDice = null,
            Dice = [],
            IsRansomWindow = true,
        };
        return Ransom.HoldsRansom(state, seat) && !state.Resigned.Contains(seat) && !mayHaveOffered
            ? new Transition(window, transition.Events.Add(new RansomWindowOpened(seat)))
            : this.Handed(transition);
    }

    /// <summary>
    /// The turn goes clockwise to the next seat still playing (rules.md §10) - and, if that seat has
    /// given up its turns, on to its ally, if the ally may be its regent (§6.2).
    /// </summary>
    private Transition Handed(Transition transition)
    {
        GameState state = transition.State;
        SeatId current = (state.ActingFor ?? state.DecidingSeat)!.Value; // someone just took a turn
        SeatId next = Enumerable
            .Range(1, state.Seats.Count)
            .Select(offset => new SeatId((current.Value + offset) % state.Seats.Count))
            .First(seat => GameEnd.IsPlaying(state, seat));
        GameState passed = state with
        {
            DecidingSeat = next,
            ActingFor = null,
            InPlaceCaptors = [],
            TurnNumber = state.TurnNumber + 1,
            AwaitedDice = null,
            Dice = [],
            IsRansomWindow = false,
            OffersMade = [],
            PromotionDue = null,
            IsHandedBack = false,
            Passages = Closed(state, current),
            ThroneTenure = this.TenureAfterTurn(state, current),
            KingdomTenure = this.KingdomTenureAfterTurn(state, current),
            EnemyKingdomStay = this.EnemyKingdomStayAfterTurn(state, current),
            Desperate = this.DesperateAfterTurn(state),
        };
        SeatId? regent = passed.Resigned.Contains(next)
            ? this._control.RegentsFor(passed, next).Cast<SeatId?>().FirstOrDefault()
            : null;
        Transition handed = new(
            passed,
            transition.Events.AddRange(this.DefectionWarnings(passed, current)).Add(new TurnPassed(current, next))
        );
        return this.DefectionAsked(
            regent is { } ally
                ? HandedToRegent(passed, new HandOverAction(next, ally)) with
                {
                    Events = handed.Events.Add(new TurnHandedOver(next, ally)),
                }
                : handed,
            current
        );
    }

    /// <summary>
    /// A warning for each piece of <paramref name="ended"/>'s whose stay in an enemy's kingdom has just come to a
    /// quarter of the turns it may last (two, at the fewest), or to its last: told twice a stay, not every turn
    /// (<see cref="DefectionWarned"/>). None, unless the rules let pieces defect.
    /// </summary>
    private ImmutableList<GameEvent> DefectionWarnings(GameState passed, SeatId ended) =>
        this._variant.Defecting is { } defecting
            ?
            [
                .. passed.Position.Occupants
                    .Where(occupant => occupant.Value.Owner == ended)
                    .Select(occupant => (occupant, Stay: passed.EnemyKingdomStay.GetValueOrDefault(occupant.Value.Id)))
                    .Where(each => each.Stay is { } stay
                        && defecting.Turns - stay.Turns is var left
                        && (left == 1 || left == Math.Max(2, defecting.Turns / 4))
                    )
                    .Select(each => new DefectionWarned(
                        each.occupant.Value,
                        each.occupant.Key,
                        each.Stay!.Host,
                        defecting.Turns - each.Stay.Turns
                    )),
            ]
            : [];

    /// <summary>
    /// Each piece, leaders too, in an enemy's kingdom as <paramref name="ended"/>'s turn ends: one turn longer there
    /// than it had been, if it is that seat's own, as only its own army's turns count; as long as it had been, if not;
    /// from nothing, if it had been in another's. A piece anywhere else is dropped, to start again from nothing; and so
    /// is one that takes a piece (<see cref="Displaced"/>). While a leader stands on an enemy's throne, the count of
    /// every piece of its team, the leader itself included, is reset to 0 and paused, each starting again from 0 once
    /// no leader of the team does (the user, 2027-01-02). None, unless the rules let pieces defect
    /// (<see cref="Chaturaji2027Variant.Defecting"/>).
    /// </summary>
    private ImmutableDictionary<PieceId, KingdomStay> EnemyKingdomStayAfterTurn(GameState state, SeatId ended)
    {
        if (this._variant.Defecting is null)
        {
            return state.EnemyKingdomStay;
        }

        ImmutableList<SeatId> enthroned =
        [
            .. state.Position.Occupants
                .Where(occupant => this.IsLeader(occupant.Value.Kind)
                    && this._control.OwnerOf(state, occupant.Key) is { } throne
                    && !state.Teams.AreAllied(throne, occupant.Value.Owner)
                )
                .Select(occupant => occupant.Value.Owner),
        ];
        return
        [
            .. state.Position.Occupants
                .Where(occupant => !enthroned.Any(seat => state.Teams.AreAllied(seat, occupant.Value.Owner)))
                .Select(occupant => (occupant.Value, Host: this.EnemyHostOf(state, occupant.Key, occupant.Value)))
                .Where(stay => stay.Host is not null)
                .Select(stay => KeyValuePair.Create(
                    stay.Value.Id,
                    new KingdomStay(
                        stay.Host!.Value,
                        (state.EnemyKingdomStay.GetValueOrDefault(stay.Value.Id) is { } before
                            && before.Host == stay.Host
                                ? before.Turns
                                : 0)
                        + (stay.Value.Owner == ended ? 1 : 0)
                    )
                )),
        ];
    }

    /// <summary>The enemy whose kingdom the piece, a leader as any other, stands in; null if none's.</summary>
    private SeatId? EnemyHostOf(GameState state, CellId cell, Piece piece) =>
        this._kingdoms
            .Where(kingdom => !state.Teams.AreAllied(kingdom.Key, piece.Owner) && kingdom.Value.Contains(cell))
            .Select(kingdom => (SeatId?)kingdom.Key)
            .FirstOrDefault();

    /// <summary>
    /// The turn just handed on, unless a piece of <paramref name="ended"/>'s has now stood long enough in an enemy's
    /// kingdom, taking nothing, to defect (<see cref="Chaturaji2027Variant.Defecting"/>), and that enemy still plays,
    /// has not given up its turns, nor retired: then the first such waits on the enemy's answer, the turn resuming as
    /// handed once it is given; any other waits for a later turn's end (Proposed).
    /// </summary>
    private Transition DefectionAsked(Transition handed, SeatId ended)
    {
        GameState state = handed.State;
        bool IsDue(Piece candidate, int turns) =>
            candidate.Owner == ended
            && state.EnemyKingdomStay.GetValueOrDefault(candidate.Id) is { } stay
            && stay.Turns >= turns
            && GameEnd.IsPlaying(state, stay.Host)
            && !state.Retired.Contains(stay.Host)
            && !state.Resigned.Contains(stay.Host);
        KeyValuePair<CellId, Piece>? due = this._variant.Defecting is { } defecting
            ? state.Position.Occupants
                .Where(occupant => IsDue(occupant.Value, defecting.Turns))
                .Cast<KeyValuePair<CellId, Piece>?>()
                .FirstOrDefault()
            : null;
        if (due is not { Key: var cell, Value: var piece })
        {
            return handed;
        }

        SeatId host = state.EnemyKingdomStay[piece.Id].Host;
        Defection defection = new(piece, cell, host, state.DecidingSeat!.Value, state.ActingFor);
        return new Transition(
            state with { Defection = defection, DecidingSeat = host, ActingFor = null },
            handed.Events.Add(new DefectionOffered(piece, cell, host))
        );
    }

    /// <summary>
    /// Taken in, the piece becomes the enemy's where it stands, and its count ends; turned away, it stays its army's,
    /// and its count starts again from nothing (the user, 2026-12-03). Either way, the turn resumes as it was handed.
    /// </summary>
    private static Transition AnsweredDefection(GameState state, AnswerDefectionAction answer)
    {
        Defection defection = state.Defection!; // only the enemy answers, while a defection waits
        Piece was = defection.Piece;
        Piece now = was with { Owner = defection.To };
        GameState resumed = state with
        {
            Defection = null,
            DecidingSeat = defection.Resume,
            ActingFor = defection.ResumeActingFor,
        };
        return answer.Agrees
            ? new Transition(
                resumed with
                {
                    Position = resumed.Position.Place(defection.Cell, now),
                    Billets = BilletedOn(resumed, was.Id, defection.Cell),
                    EnemyKingdomStay = resumed.EnemyKingdomStay.Remove(was.Id),
                    KingdomTenure = resumed.KingdomTenure.Remove(was.Id),
                    ThroneTenure = resumed.ThroneTenure.Remove(was.Id),
                },
                [new PieceDefected(was, now, defection.Cell)]
            )
            : new Transition(
                resumed with
                {
                    EnemyKingdomStay = resumed.EnemyKingdomStay.SetItem(was.Id, new KingdomStay(defection.To, 0)),
                },
                [new DefectionRefused(was, defection.Cell, answer.Actor)]
            );
    }

    /// <summary>
    /// Each piece, not a leader, standing on a throne as <paramref name="ended"/>'s turn ends: one turn longer there
    /// than it had been, if it is that seat's own, as only its own army's turns count (Stated 2026-11-25: "the piece
    /// needs to sit there for awhile to earn the promotion"); as long as it had been, if not. None, unless the rules
    /// promote in the field (<see cref="Chaturaji2027Variant.FieldPromotion"/>).
    /// </summary>
    /// <remarks>
    /// A piece that has stood its turns keeps them wherever it goes on the board (Stated 2026-12-22, open question Q4:
    /// "the promotion option should be kept even if/as/when the piece steps off the throne as long as it qualified
    /// before it stepped off"), and while taken too, so that it has them still when it is back on the board.
    /// </remarks>
    private ImmutableDictionary<PieceId, int> TenureAfterTurn(GameState state, SeatId ended) =>
        this._variant.FieldPromotion is not { } field
            ? state.ThroneTenure
            :
            [
                .. state.Position.Occupants
                    .Where(occupant => this.IsOnThrone(state, occupant.Key, occupant.Value)
                        || this.HasQualified(state, occupant.Value, field)
                    )
                    .Select(occupant => KeyValuePair.Create(
                        occupant.Value.Id,
                        state.ThroneTenure.GetValueOrDefault(occupant.Value.Id)
                            + (occupant.Value.Owner == ended && this.IsOnThrone(state, occupant.Key, occupant.Value)
                                ? 1
                                : 0)
                    )),
                .. state.ThroneTenure.Where(tenure => tenure.Value >= field.Turns
                    && state.Prisoners.Any(prisoner => prisoner.Piece.Id == tenure.Key)
                ),
            ];

    /// <summary>
    /// Whether the piece, not a leader (as what it would become is), has stood its turns on a throne, and so keeps its
    /// promotion off it.
    /// </summary>
    private bool HasQualified(GameState state, Piece piece, FieldPromotion field) =>
        !this.IsLeader(piece.Kind)
        && state.ThroneTenure.GetValueOrDefault(piece.Id) >= field.Turns;

    /// <summary>
    /// Whether the piece, not a leader, stands on a throne: any seat's, its own army's, an ally's or an enemy's (the
    /// user, 2026-12-03: holding any throne that long "is really an accomplishment considering how much the board can
    /// change", and the piece "might need to make a very long journey to get to the allied throne"; before, an enemy's
    /// alone).
    /// </summary>
    private bool IsOnThrone(GameState state, CellId cell, Piece piece) =>
        !this.IsLeader(piece.Kind) && this._control.OwnerOf(state, cell) is not null;

    /// <summary>
    /// A piece that has stood on a throne for as many turns as the rules ask may become the leader they name, for its
    /// own army (<see cref="Chaturaji2027Variant.FieldPromotion"/>), there or, once it has, anywhere it goes; a retired
    /// seat's may not.
    /// </summary>
    private IEnumerable<PromoteOwnAction> FieldPromotionsOf(GameState state, SeatId seat, CellId cell, Piece piece) =>
        this._variant.FieldPromotion is { } field
        && state.ThroneTenure.GetValueOrDefault(piece.Id) >= field.Turns
        && (this.IsOnThrone(state, cell, piece) || this.HasQualified(state, piece, field))
        && !state.Retired.Contains(piece.Owner)
            ? [new PromoteOwnAction(seat, cell, this.FieldIntoOf(field, piece))]
            : [];

    /// <summary>
    /// The leader the piece becomes in the field: an Othello piece's, if the rules name one
    /// (<see cref="FieldPromotion.ConvertersInto"/>), else any piece's.
    /// </summary>
    private PieceKindId FieldIntoOf(FieldPromotion field, Piece piece) =>
        field.ConvertersInto is { } into && this._variant.Converters.Contains(piece.Kind) ? into : field.Into;

    /// <summary>
    /// The seats in Desperation as a turn ends: those that were, and those whose armies are now
    /// (<see cref="Chaturaji2027Variant.IsDesperate"/>), for good; none, in a game whose rules know none.
    /// </summary>
    private ImmutableHashSet<SeatId> DesperateAfterTurn(GameState state) =>
        this._variant.IsDesperate is { } isDesperate
            ? state.Desperate.Union(state.Seats.Select(seat => seat.Id).Where(seat => isDesperate(state, seat)))
            : state.Desperate;

    /// <summary>
    /// Each piece, leaders too, in an ally's kingdom as <paramref name="ended"/>'s turn ends: one turn longer there
    /// than it had been, if it is that seat's own, as only its own army's turns count; as long as it had been, if not.
    /// A piece anywhere else is dropped, to start again from nothing: so it may leave the kingdom only on a turn whose
    /// later move brings it back (the user, 2026-12-03). None, unless the rules naturalize
    /// (<see cref="Chaturaji2027Variant.Naturalization"/>).
    /// </summary>
    private ImmutableDictionary<PieceId, int> KingdomTenureAfterTurn(GameState state, SeatId ended) =>
        this._variant.Naturalization is null
            ? state.KingdomTenure
            :
            [
                .. state.Position.Occupants
                    .Where(occupant => this.HostOf(state, occupant.Key, occupant.Value) is not null)
                    .Select(occupant => KeyValuePair.Create(
                        occupant.Value.Id,
                        state.KingdomTenure.GetValueOrDefault(occupant.Value.Id)
                            + (occupant.Value.Owner == ended ? 1 : 0)
                    )),
            ];

    /// <summary>The ally whose kingdom the piece, a leader as any other, stands in; null if none's.</summary>
    private SeatId? HostOf(GameState state, CellId cell, Piece piece) =>
        this._kingdoms
            .Where(kingdom => kingdom.Key != piece.Owner
                && state.Teams.AreAllied(kingdom.Key, piece.Owner)
                && kingdom.Value.Contains(cell)
            )
            .Select(kingdom => (SeatId?)kingdom.Key)
            .FirstOrDefault();

    /// <summary>
    /// On its own turn, not acting for another, the seat may petition for each of its own pieces that has stood
    /// long enough in an ally's kingdom (<see cref="Chaturaji2027Variant.Naturalization"/>) to become that ally's,
    /// if the ally is still playing, has not given up its turns, nor retired; but not again on the turn it was
    /// refused (Proposed).
    /// </summary>
    private IEnumerable<PetitionAction> PetitionsOf(GameState state, SeatId seat) =>
        this._variant.Naturalization is { } naturalization && state.ActingFor is null && !state.Retired.Contains(seat)
            ? state.Position.Occupants
                .Where(occupant => occupant.Value.Owner == seat
                    && state.KingdomTenure.GetValueOrDefault(occupant.Value.Id) >= naturalization.Turns
                    && state.PetitionRefusedOn.GetValueOrDefault(occupant.Value.Id, -1) != state.TurnNumber
                    && this.HostOf(state, occupant.Key, occupant.Value) is { } host
                    && GameEnd.IsPlaying(state, host)
                    && !state.Retired.Contains(host)
                    && !state.Resigned.Contains(host)
                )
                .Select(occupant => new PetitionAction(seat, occupant.Key))
            : [];

    /// <summary>The petition waits on the ally's answer, the one deciding meanwhile.</summary>
    private Transition Petitioned(GameState state, PetitionAction petition)
    {
        Piece piece = state.Position.PieceAt(petition.Cell)!; // the petition is legal, so the piece stands there
        SeatId host = this.HostOf(state, petition.Cell, piece)!.Value;
        GameState waiting = state with { Petition = new Petition(piece, petition.Cell, host), DecidingSeat = host };
        return new Transition(waiting, [new PetitionMade(piece, petition.Cell, host)]);
    }

    /// <summary>
    /// <paramref name="state"/>'s billets, the piece that changed sides on <paramref name="cell"/> billeted there, to
    /// go home to, if in its new army's kingdom.
    /// </summary>
    private static ImmutableDictionary<PieceId, CellId> BilletedOn(GameState state, PieceId piece, CellId cell) =>
        state.Billets.SetItem(piece, cell);

    /// <summary>
    /// Agreed, the piece becomes the ally's where it stands, and its count ends; refused, it stays its army's, and may
    /// not ask again this turn. Either way, its owner decides again.
    /// </summary>
    private static Transition AnsweredPetition(GameState state, AnswerPetitionAction answer)
    {
        Petition petition = state.Petition!; // only an ally answers, while a petition waits
        Piece was = petition.Piece;
        Piece now = was with { Owner = petition.To };
        GameState resumed = state with { Petition = null, DecidingSeat = was.Owner };
        return answer.Agrees
            ? new Transition(
                resumed with
                {
                    Position = resumed.Position.Place(petition.Cell, now),
                    Billets = BilletedOn(resumed, was.Id, petition.Cell),
                    KingdomTenure = resumed.KingdomTenure.Remove(was.Id),
                },
                [new PieceNaturalized(was, now, petition.Cell)]
            )
            : new Transition(
                resumed with { PetitionRefusedOn = resumed.PetitionRefusedOn.SetItem(was.Id, state.TurnNumber) },
                [new PetitionRefused(was, petition.Cell, answer.Actor)]
            );
    }

    /// <summary>
    /// Promoting in the field scores as a leader entering the throne would (asked 2026-11-25): the bonus on an
    /// enemy's, nothing on its own army's or an ally's; any other promotion of a piece's own scores nothing of itself.
    /// </summary>
    private Transition PromotedOwn(GameState state, PromoteOwnAction promote)
    {
        Piece piece = state.Position.PieceAt(promote.Cell)!; // the promotion is legal, so the piece stands there
        bool isInField = this._variant.FieldPromotion is { } field
            && this.FieldIntoOf(field, piece) == promote.Becomes
            && this.IsOnThrone(state, promote.Cell, piece);
        Transition entered = isInField
            ? this.EnteredThrone(new Transition(state, []), piece with { Kind = promote.Becomes }, promote.Cell)
            : new Transition(state, []);
        Transition promoted = this.Promoted(entered.State, promote, this.Become(entered.State, promote));
        return promoted with { Events = [.. promoted.Events.Take(1), .. entered.Events, .. promoted.Events.Skip(1)] };
    }

    /// <summary>
    /// The pieces that may still be taken <i>en passant</i> once <paramref name="ended"/>'s turn is over: no longer by
    /// that seat; and none at all once no seat still playing that is an enemy of its piece's may take it.
    /// </summary>
    private static ImmutableList<Passage> Closed(GameState state, SeatId ended) =>
    [
        .. state.Passages
            .Select(passage => passage with { Closed = passage.Closed.Add(ended) })
            .Where(passage => state.Seats.Any(seat => !state.Teams.AreAllied(seat.Id, passage.Piece.Owner)
                && GameEnd.IsPlaying(state, seat.Id)
                && !passage.Closed.Contains(seat.Id)
            )),
    ];

    private Transition Moved(GameState state, MoveAction move)
    {
        Piece mover = state.Position.PieceAt(move.From)!; // the move is legal, so a piece stands there
        Transition moved = !move.Captures && this.IsSwap(state, move.From, mover, move.To)
            ? Swapped(state, move, mover)
            : this.Triumphed(this.Displaced(state, move, mover), move.Actor, move.To);
        bool MayStop(CellId cell) =>
            this.MovesFrom(state, move.From, mover, move.Actor).Any(other => other.To == cell);
        return moved with { State = this._startRows.Passed(moved.State, move, mover, MayStop) };
    }

    /// <summary>
    /// A piece of the triumphant kind (the Boat) come to <paramref name="cell"/> - moved, escaped or promoted there,
    /// but not placed by a ransom (Stated 2026-11-26) - to make one of every army's on the four cells of a 2 x 2
    /// square makes a Boat triumph (rules.md §9): the seat that brought it, <paramref name="triumpher"/>, takes every
    /// one there not of its team, each scoring as any capture; and then, for them all, it scores as much again, and
    /// its ally as much once more (Stated 2026-11-26: three times a plain capture's points between them, twice the
    /// triumpher's, once its ally's). Its team's there, the capturing Boats, are shared, either seat moving each,
    /// until it is taken.
    /// </summary>
    private Transition Triumphed(Transition moved, SeatId triumpher, CellId cell)
    {
        GameState state = moved.State;
        PieceKindId kind = state.Position.PieceAt(cell)!.Kind; // the piece just come there
        ImmutableList<CellId> square = this._variant.Triumphant.Contains(kind)
            ? this.TriumphAt(state, cell, kind)
            : [];
        ImmutableList<CellId> taken =
            [.. square.Where(boat => !state.Teams.AreAllied(state.Position.PieceAt(boat)!.Owner, triumpher))];
        int points = taken.Sum(boat => this._variant.Points[state.Position.PieceAt(boat)!.Kind]);
        Transition cleared = moved with
        {
            State = state with
            {
                Position = new Position(state.Position.Occupants.RemoveRange(taken)),
                Shared = state.Shared.Union(square.Except(taken).Select(boat => state.Position.PieceAt(boat)!.Id)),
            },
        };
        Transition captured = taken.Aggregate(
            cleared,
            (sofar, boat) => this.Captured(sofar, state.Position.PieceAt(boat)!, triumpher, boat)
        );
        return square.IsEmpty
            ? moved
            : state.Seats
                .Select(seat => seat.Id)
                .Where(seat => state.Teams.AreAllied(seat, triumpher) && !state.Retired.Contains(seat))
                .OrderBy(seat => seat != triumpher)
                .ThenBy(seat => seat.Value)
                .Aggregate(
                    captured,
                    (sofar, seat) => Scored(sofar, seat, points, new BoatTriumph(triumpher, seat, points))
                );
    }

    /// <summary>
    /// The four cells of a 2 x 2 square about <paramref name="cell"/> that hold a piece of <paramref name="kind"/> of
    /// every army, if any do; else none.
    /// </summary>
    private ImmutableList<CellId> TriumphAt(GameState state, CellId cell, PieceKindId kind)
    {
        int column = this._grid.ColumnOf(cell);
        int row = this._grid.RowOf(cell);
        return new[] { (-1, -1), (-1, 0), (0, -1), (0, 0) }
            .Select(corner => (Column: column + corner.Item1, Row: row + corner.Item2))
            .Where(corner => corner is { Column: >= 0, Row: >= 0 }
                && corner.Column + 1 < this._variant.Width
                && corner.Row + 1 < this._variant.Height
            )
            .Select(corner => (ImmutableList<CellId>)
            [
                this._grid.CellAt(corner.Column, corner.Row),
                this._grid.CellAt(corner.Column + 1, corner.Row),
                this._grid.CellAt(corner.Column, corner.Row + 1),
                this._grid.CellAt(corner.Column + 1, corner.Row + 1),
            ])
            .FirstOrDefault(square =>
                square.All(inside => state.Position.PieceAt(inside)?.Kind == kind)
                && square.Select(inside => state.Position.PieceAt(inside)!.Owner).Distinct().Count()
                    == state.Seats.Count
            ) ?? [];
    }

    /// <summary>Two Pawns back to back trade places; nothing is taken.</summary>
    private static Transition Swapped(GameState state, MoveAction move, Piece mover)
    {
        Piece other = state.Position.PieceAt(move.To)!; // a swap goes to a Pawn
        GameState swapped = state with { Position = state.Position.Place(move.From, other).Place(move.To, mover) };
        return new Transition(swapped, [new PawnsSwapped(mover, other, move.From, move.To, move.Actor)]);
    }

    /// <summary>
    /// The piece moves, taking what stands where it goes, or what it takes <i>en passant</i>; or castles, its rook
    /// moving too; and takes what it jumps over, and what it then holds in custody.
    /// </summary>
    private Transition Displaced(GameState state, MoveAction move, Piece mover)
    {
        (Passage? passing, Piece? captured, (CellId From, CellId To)? castled, Position position,
            ImmutableList<(CellId Cell, SeatId To)> converts,
            ImmutableList<(CellId Cell, SeatId Captor, Piece Taker)> takings) = this.TakingOf(state, move, mover);
        ImmutableList<CellId> taken = [.. takings.Select(each => each.Cell)];
        PieceMoved went = new(mover, move.From, move.To, move.Actor);
        ImmutableList<GameEvent> events = castled is { } rookMove
            ? [went, new PieceMoved(state.Position.PieceAt(rookMove.From)!, rookMove.From, rookMove.To, move.Actor)]
            : [went];
        Position cleared = new(position.Occupants.RemoveRange(taken));
        Transition moved = this.Converted(new Transition(state with { Position = cleared }, events), converts);
        Transition onArrival = captured is null
            ? moved
            : this.Captured(moved, captured, move.Actor, passing?.To ?? move.To, (mover.Owner, IsMover: false));
        Transition all = takings.Aggregate(
            onArrival,
            (sofar, each) => this.Captured(
                sofar,
                position.PieceAt(each.Cell)!,
                each.Captor,
                each.Cell,
                each.Captor == move.Actor ? (each.Taker.Owner, IsMover: false) : (move.Actor, IsMover: true)
            )
        );
        // a piece that takes anything starts its count towards defecting again (the user, 2026-12-03: "without
        // capturing any pieces"); a custodian standing that takes is the piece that takes
        ImmutableHashSet<PieceId> takers =
        [
            .. takings.Select(each => each.Taker.Id),
            .. captured is null ? [] : new[] { mover.Id },
        ];
        Transition counted = all with
        {
            State = all.State with { EnemyKingdomStay = all.State.EnemyKingdomStay.RemoveRange(takers) },
        };
        return this.EnteredThrone(counted, mover, move.To);
    }

    /// <summary>
    /// What a move takes and converts, before any of it is resolved: the piece taken in passing
    /// (<see cref="Taking.Passing"/>) or on arrival (<see cref="Taking.Captured"/>), the rook castled, the board with
    /// the mover moved, and the pieces converted and taken beyond where it goes.
    /// </summary>
    private sealed record Taking(
        Passage? Passing,
        Piece? Captured,
        (CellId From, CellId To)? Castled,
        Position Position,
        ImmutableList<(CellId Cell, SeatId To)> Converts,
        ImmutableList<(CellId Cell, SeatId Captor, Piece Taker)> Takings
    );

    /// <summary>What <paramref name="move"/> takes and converts (<see cref="Taking"/>).</summary>
    private Taking TakingOf(GameState state, MoveAction move, Piece mover)
    {
        bool MayTake(Piece target) => this.IsCapturable(state, target, move.Actor);
        Passage? passing = this._startRows.TakenBy(state, move, mover, MayTake);
        Piece? captured = state.Position.PieceAt(move.To) ?? passing?.Piece;
        (CellId From, CellId To)? castled = captured is null ? this._castling.RookOf(state, move, mover) : null;
        Position relocated = state.Position.Relocate(move.From, move.To);
        Position position = passing is { } passage
            ? new Position(relocated.Occupants.Remove(passage.To))
            : castled is { } rook
                ? relocated.Relocate(rook.From, rook.To)
                : relocated;
        // berserk, a custodian whose throne an enemy holds, moving or standing: whatever stands between it and the
        // piece beyond is taken, whoever's that piece is, "a dangerous trap for everyone" (the user, 2026-12-04:
        // "colour maneuvered into place shouldn't matter and whatever is in between is captured")
        bool IsBerserk(Piece custodian) => this._control.OccupierOf(state, custodian.Owner) is not null;
        // conversion before custody: a piece both would take is converted (the user, 2026-12-04: "In the event that
        // one piece is an Evangelist and the teammate is either a King Tafl or a Swede, conversion takes priority over
        // custody")
        ImmutableList<(CellId Cell, SeatId To)> converts = this._conversion.ConvertedBy(
            position,
            move.To,
            mover,
            seat => !state.Teams.AreAllied(seat, mover.Owner)
        );
        ImmutableHashSet<CellId> convertedCells = [.. converts.Select(each => each.Cell)];
        // each piece taken, and who takes it: the mover's player, but a custodian standing takes for its own player
        // (the user, 2026-12-04: "the sandwiched pieces are captured by the King Tafl or the Swede, not the piece which
        // just moved ... This, of course, matters for both points and knowing who imprisons the pieces")
        ImmutableList<(CellId Cell, SeatId Captor, Piece Taker)> custodial =
        [
            .. this.JumpedBy(state, move, mover, MayTake).Select(cell => (cell, move.Actor, mover)),
            .. this._custody.TakenBy(
                    position,
                    move.To,
                    mover,
                    (custodian, target) => IsBerserk(custodian)
                        || (!state.Teams.AreAllied(target.Owner, move.Actor) && MayTake(target)),
                    (custodian, holder) => IsBerserk(custodian) || this.MayHoldInCustody(state, holder, move.Actor)
                )
                .Where(each => !convertedCells.Contains(each.Cell))
                .Select(each => (
                    each.Cell,
                    each.Custodian == mover ? move.Actor : each.Custodian.Owner,
                    each.Custodian
                )),
        ];
        ImmutableList<CellId> walled =
        [
            .. this._custody.ShieldwallTakenBy(
                    position,
                    move.To,
                    mover,
                    target => !state.Teams.AreAllied(target.Owner, move.Actor) && MayTake(target),
                    friend => this.MayHoldInCustody(state, friend, move.Actor)
                )
                .Where(cell => !convertedCells.Contains(cell) && custodial.All(each => each.Cell != cell)),
        ];
        ImmutableList<(CellId Cell, SeatId Captor, Piece Taker)> held =
            custodial.AddRange(walled.Select(cell => (cell, move.Actor, mover)));
        ImmutableList<(CellId Cell, SeatId Captor, Piece Taker)> takings = held.AddRange(
            this.EnclosedBy(state, position, move, held.Select(each => each.Cell), converts, IsBerserk, MayTake)
                .Select(cell => (cell, move.Actor, mover))
        );
        return new Taking(passing, captured, castled, position, converts, takings);
    }

    /// <summary>
    /// The cells of the pieces <paramref name="move"/> takes by complete encirclement
    /// (<see cref="Custody.EnclosedBy"/>): resolved after the custody and the
    /// shieldwall, on the board as they leave it, <paramref name="held"/> taken and <paramref name="converts"/>
    /// converted (the user's issue #741, §5); walled by the mover's team, a custodian whose throne an enemy holds
    /// counting for both sides (<paramref name="isBerserk"/>). None, unless a custodian of the team is on the board.
    /// </summary>
    private ImmutableList<CellId> EnclosedBy(
        GameState state,
        Position position,
        MoveAction move,
        IEnumerable<CellId> held,
        ImmutableList<(CellId Cell, SeatId To)> converts,
        Func<Piece, bool> isBerserk,
        Func<Piece, bool> mayTake
    )
    {
        Position cleared = new(position.Occupants.RemoveRange(held));
        Position board = converts
            .Where(each => cleared.PieceAt(each.Cell) is not null)
            .Aggregate(
                cleared,
                (sofar, each) => sofar.Place(each.Cell, sofar.PieceAt(each.Cell)! with { Owner = each.To })
            );
        bool IsEnemy(Piece piece) => !state.Teams.AreAllied(piece.Owner, move.Actor);
        bool IsBerserk(Piece piece) => this._variant.Custodians.Contains(piece.Kind) && isBerserk(piece);
        return board.Occupants.Values.Any(piece => this._variant.Custodians.Contains(piece.Kind) && !IsEnemy(piece))
            ? this._custody.EnclosedBy(board, move.To, IsEnemy, IsBerserk, mayTake)
            : [];
    }

    /// <summary>
    /// Whether <paramref name="holder"/> holds a piece in custody for <paramref name="mover"/>: a piece of an army the
    /// mover commands, or of the mover's team.
    /// </summary>
    private bool MayHoldInCustody(GameState state, Piece holder, SeatId mover) =>
        this._control.ArmiesOf(state, mover).Contains(holder.Owner) || state.Teams.AreAllied(holder.Owner, mover);

    /// <summary>The cells of the pieces the move jumps over, and takes, in order; none unless it jumps.</summary>
    private ImmutableList<CellId> JumpedBy(GameState state, MoveAction move, Piece mover, Func<Piece, bool> mayTake) =>
        this._variant.Kinds[mover.Kind].Movement.Any(rule => rule.IsJumping)
            ? this._moves.MovesFrom(
                    state.Position,
                    move.From,
                    state.SeatOf(mover.Owner),
                    mayTake,
                    this._variant.IsJumpByJump
                )
                .FirstOrDefault(jump => jump.To == move.To && !jump.Jumped.IsEmpty)?.Jumped ?? []
            : [];

    /// <summary>
    /// What was paid to buy off the restrictions <paramref name="piece"/> has lifted, as the kind it is: taking it
    /// scores that too (Stated, 2026-11-26: "the costs should effect the value of the piece if it is taken").
    /// </summary>
    private int LiftsPaidFor(GameState state, Piece piece) =>
        LiftKinds
            .Where(restriction => state.IsLifted(piece, restriction))
            .Sum(restriction => this._variant.Drafting!.LiftPrice(piece.Kind, restriction).GetValueOrDefault());

    private static ImmutableList<LiftKind> LiftKinds { get; } = [LiftKind.Movement, LiftKind.Area];

    /// <summary>
    /// A capture by <paramref name="captor"/> on <paramref name="cell"/> scores by piece, and by the lifts bought for
    /// it (<see cref="LiftsPaidFor"/>), but taking a piece of one's own team, or a retired seat's Raja, scores no one
    /// (rules.md §10). An ally who took part, <paramref name="partner"/>, shares the points.
    /// </summary>
    private Transition Captured(
        Transition moved,
        Piece captured,
        SeatId captor,
        CellId cell,
        (SeatId Seat, bool IsMover)? partner = null
    )
    {
        bool isEnemy = !moved.State.Teams.AreAllied(captured.Owner, captor)
            && !moved.State.Retired.Contains(captured.Owner);
        int points = isEnemy
            ? this._variant.Points[captured.Kind] + this.LiftsPaidFor(moved.State, captured)
            : 0;
        bool isEnemyRaja = isEnemy && this.IsLeader(captured.Kind);
        bool isOnThrone = isEnemyRaja && this._control.IsThroneOf(moved.State, cell, captured.Owner);
        Transition scored = Shared(
            this._farming.Forfeited(
                Scored(moved, captor, points, new PieceCaptured(captured, captor, points)),
                captured,
                captor,
                isEnemy
            ),
            captured,
            captor,
            points,
            partner
        );
        GameState state = scored.State;
        bool isOwnTeam = moved.State.Teams.AreAllied(captured.Owner, captor);
        Transition taken = scored with
        {
            State = state with
            {
                Prisoners = state.Prisoners.Add(new Prisoner(captured, captor)),
                Shared = state.Shared.Remove(captured.Id),
                TakenByOwnTeam = isOwnTeam
                    ? state.TakenByOwnTeam.SetItem(captured.Id, state.TurnNumber)
                    : state.TakenByOwnTeam,
            },
        };
        int onThronePoints = this._variant.Scoring.RajaOnThroneBonus;
        RajaCapturedOnThrone bonus = new(captured, captor, onThronePoints);
        SeatId? foreign = isEnemyRaja && !isOnThrone ? this._control.OwnerOf(moved.State, cell) : null;
        int foreignPoints = this._variant.Scoring.ForeignThroneCaptureBonus;
        Transition onThrone = (isOnThrone, foreign) switch
        {
            (true, _) => Scored(taken, captor, onThronePoints, bonus),
            (false, { } throne) => Scored(
                taken,
                captor,
                foreignPoints,
                new RajaCapturedOnThrone(captured, captor, foreignPoints) { Throne = throne }
            ),
            _ => taken,
        };
        return isEnemyRaja
            ? this.Empire(onThrone, captured.Owner, captor, isOnThrone)
            : onThrone;
    }

    /// <summary>
    /// Each piece <paramref name="converts"/> names, still on the board, becomes its new player's where it stands,
    /// billeted there, scoring its new player twice what taking it would (the user, 2027-01-02: "because of the
    /// difficulty, investment, and material swing": two pieces aligned that cannot capture alone, no ally's help, dear
    /// converters; half, from 2026-12-26, likely a mistake). A leader converted on a throne
    /// scores its new player that throne's bonus too, as taking it there would: its own throne's, or another's (the
    /// user, 2026-12-24, #759).
    /// </summary>
    private Transition Converted(Transition before, IEnumerable<(CellId Cell, SeatId To)> converts)
    {
        GameState state = before.State;
        ImmutableList<PieceConverted> converted =
        [
            .. converts
                .Where(each => state.Position.PieceAt(each.Cell) is not null)
                .Select(each =>
                {
                    Piece piece = state.Position.PieceAt(each.Cell)!;
                    bool isEnemy = !state.Teams.AreAllied(piece.Owner, each.To) && !state.Retired.Contains(piece.Owner);
                    int points = isEnemy ? 2 * (this._variant.Points[piece.Kind] + this.LiftsPaidFor(state, piece)) : 0;
                    return new PieceConverted(piece, each.To, each.Cell) { Points = points };
                }),
        ];
        Transition placed = new(
            state with
            {
                Scores = converted.Aggregate(
                    state.Scores,
                    (sofar, change) => sofar.SetItem(
                        change.ConvertedTo,
                        sofar.GetValueOrDefault(change.ConvertedTo) + change.Points
                    )
                ),
                Position = converted.Aggregate(
                    state.Position,
                    (sofar, change) => sofar.Place(change.Cell, change.Piece with { Owner = change.ConvertedTo })
                ),
                Billets = converted.Aggregate(
                    state.Billets,
                    (sofar, change) => BilletedOn(state with { Billets = sofar }, change.Piece.Id, change.Cell)
                ),
            },
            [.. before.Events, .. converted]
        );
        return converted
            .Where(change => this.IsLeader(change.Piece.Kind))
            .Select(change => (Change: change, Throne: this._control.OwnerOf(state, change.Cell)))
            .Where(each => each.Throne is not null)
            .Aggregate(
                placed,
                (sofar, each) =>
                {
                    int points = each.Throne == each.Change.Piece.Owner
                        ? this._variant.Scoring.RajaOnThroneBonus
                        : this._variant.Scoring.ForeignThroneCaptureBonus;
                    LeaderConvertedOnThrone bonus =
                        new(each.Change.Piece, each.Change.ConvertedTo, each.Throne!.Value, points);
                    return Scored(sofar, each.Change.ConvertedTo, points, bonus);
                }
            );
    }

    /// <summary>
    /// Taking the last Raja of <paramref name="enemy"/>'s team creates the empire (rules.md §5) for every
    /// seat of the other team that commands an ally's army then: the captor first, then by seat. A retired
    /// seat's Raja counts for nothing, and a retired seat creates nothing (§10).
    /// </summary>
    private Transition Empire(Transition taken, SeatId enemy, SeatId captor, bool isOnThrone)
    {
        GameState state = taken.State;
        bool isLastRaja = !state.Position.Occupants.Values
            .Where(piece => !state.Retired.Contains(piece.Owner))
            .Any(piece => this.IsLeader(piece.Kind) && state.Teams.AreAllied(piece.Owner, enemy));
        IEnumerable<SeatId> creators = isLastRaja
            ? state.Seats
                .Select(seat => seat.Id)
                .Where(seat => !state.Teams.AreAllied(seat, enemy) && !state.Retired.Contains(seat))
                .Where(seat => this._control.CommandsAnAlly(state, seat))
                .OrderBy(seat => seat != captor)
                .ThenBy(seat => seat.Value)
            : [];
        return creators.Aggregate(
            taken,
            (empire, creator) =>
            {
                int points = this.EmpirePoints(creator == captor, isOnThrone);
                return Scored(empire, creator, points, new EmpireCreated(creator, points));
            }
        );
    }

    /// <summary>The empire's points: more for its captor, and more still if it took the Raja on its throne.</summary>
    private int EmpirePoints(bool isCaptor, bool isOnThrone)
    {
        Scoring scoring = this._variant.Scoring;
        return (isCaptor, isOnThrone) switch
        {
            (false, _) => scoring.EmpireBonus,
            (true, false) => scoring.EmpireBonus + scoring.EmpireByCaptureBonus,
            (true, true) => scoring.EmpireBonus + scoring.EmpireByThroneCaptureBonus,
        };
    }

    /// <summary>A Raja entering an enemy's throne scores its owner a bonus (rules.md §5).</summary>
    private Transition EnteredThrone(Transition moved, Piece mover, CellId cell)
    {
        SeatId? throne = this.IsLeader(mover.Kind)
            ? this._control.OwnerOf(moved.State, cell)
            : null;
        int points = this._variant.Scoring.ThroneEntryBonus;
        return throne is { } enemy && !moved.State.Teams.AreAllied(enemy, mover.Owner)
            ? Scored(moved, mover.Owner, points, new ThroneEntered(mover, enemy, points))
            : moved;
    }

    /// <summary>
    /// The points of a capture shared with the ally who took part (the user, 2026-12-18, and for Chaturaji 2027 too,
    /// 2026-12-23): half, rounded
    /// up for the one who moved, down for the other, passing from the captor; none to an enemy, nor to the captor.
    /// </summary>
    private static Transition Shared(
        Transition scored,
        Piece captured,
        SeatId captor,
        int points,
        (SeatId Seat, bool IsMover)? partner
    )
    {
        GameState state = scored.State;
        if (partner is not { } other
            || other.Seat == captor
            || !state.Teams.AreAllied(other.Seat, captor))
        {
            return scored;
        }

        int share = other.IsMover ? (points + 1) / 2 : points / 2;
        GameState shared = state with
        {
            Scores = state.Scores.SetItem(captor, state.Scores[captor] - share)
                .SetItem(other.Seat, state.Scores[other.Seat] + share),
        };
        return share == 0
            ? scored
            : new Transition(shared, scored.Events.Add(new CapturePointsShared(captured, captor, other.Seat, share)));
    }

    internal static Transition Scored(Transition transition, SeatId seat, int points, GameEvent happened)
    {
        GameState state = transition.State;
        GameState scored = state with { Scores = state.Scores.SetItem(seat, state.Scores[seat] + points) };
        return new Transition(scored, transition.Events.Add(happened));
    }
}
