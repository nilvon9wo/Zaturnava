using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Server.Endpoints;

/// <summary>
/// The application's games as the contracts show them. Everything a client draws comes from the
/// ruleset (cell layouts, names), so a client draws any board and any pieces without knowing them.
/// A person's token hash never leaves the server.
/// </summary>
internal static class GameViews
{
    public static CatalogDto CatalogOf(
        ImmutableList<IRulesApplying> rulesets,
        ImmutableList<BotProfile> bots,
        ImmutableList<Scenario> scenarios
    ) =>
        new([.. rulesets.Select(RulesetOf)], [.. bots.Select(BotOf)])
        {
            Scenarios =
            [
                .. scenarios.Select(scenario => new ScenarioDto(
                    scenario.Id,
                    scenario.RulesetId,
                    scenario.Name,
                    scenario.Description
                )
                {
                    Turn = scenario.Turn,
                }),
            ],
        };

    /// <summary>
    /// The game as a lobby lists it, as stored: its seats named by its rules, and each person's seat by what
    /// <paramref name="names"/> call whoever holds it.
    /// </summary>
    public static GameSummaryDto SummaryOf(
        GameListing game,
        IRulesApplying rules,
        ImmutableDictionary<HumanSeat, string>? names = null
    ) =>
        new(
            game.Id.Value,
            game.RulesetId,
            game.Version,
            [.. game.Controllers.Select((controller, seat) => (controller, seat))
                .Where(entry => entry.controller.IsOpen)
                .Select(entry => entry.seat)],
            [.. game.Controllers.Select(controller => PersonOf(controller, names) ?? controller.Player)],
            game.Moves
        )
        {
            SeatNames = [.. game.Controllers.Select((_, seat) => rules.NameOf(new SeatId(seat)))],
            PlayerIds =
            [
                .. game.Controllers.Select(controller =>
                    controller is HumanSeat { IsAi: false, Claimant: { } claimant } ? claimant.Value : null
                ),
            ],
            IsOver = game.IsOver,
            Created = game.Created,
            LastChanged = game.LastChanged,
            AwaySeats = [.. game.Away.Select(seat => seat.Value)],
            DecidingSeat = game.Deciding?.Value,
            IsForPlayers = game.Controllers.Any(controller => controller is OpenSeat { IsForPlayers: true }),
            IsScenario = game.IsScenario,
            AreDiceOff = game.AreDiceOff,
            Board = SizeOf(ScenarioStart.BoardOf(DealOf(game)) ?? rules.Board),
            Budget = ScenarioStart.SpentOf(DealOf(game), rules),
        };

    /// <summary>The deal the game began with, alone, as <see cref="ScenarioStart"/> reads a game's actions.</summary>
    private static ImmutableList<ActionDescriptor> DealOf(GameListing game) => game.Deal is { } deal ? [deal] : [];

    /// <summary>A game's history, on the wire: the same shape self-play writes it in.</summary>
    public static GameHistoryDto HistoryOf(GameHistory history) =>
        new(
            history.Format,
            history.GameId,
            history.RulesetId,
            [
                .. history.Seats.Select(seat =>
                    new HistorySeatDto(seat.Id, seat.Name, seat.Team, seat.Player, seat.Score)
                ),
            ],
            [.. history.Actions.Select(action => new ActionDto(action.Kind, action.Arguments))],
            history.Outcome is { } outcome
                ? new HistoryOutcomeDto(outcome.Winners, outcome.Ending, outcome.Reason)
                : null
        );

    /// <summary>
    /// Whether the game's armies are being drafted, in secret (<see cref="DraftSettings.IsSecret"/>); a game being
    /// drafted was begun so.
    /// </summary>
    public static bool IsDraftingInSecret(GameSnapshot snapshot) =>
        snapshot.State.Draft is not null && ScenarioStart.DraftingOf(snapshot.Record.Actions)!.IsSecret;

    /// <summary>
    /// The game as the seat <paramref name="token"/> holds sees it, if it holds one, else as anyone does, naming each
    /// bot as <paramref name="bots"/> do, and whoever holds each person's seat as <paramref name="names"/> do. While
    /// the armies are drafted in secret, it shows no other team's pieces, throne, palace, points left, drafting in the
    /// log or choices; nor an ally's, if the game hides them from allies too (Stated, 2026-11-13: an option of the
    /// game; else a team drafts together, and allies see each other's).
    /// </summary>
    public static GameViewDto ViewOf(
        GameSnapshot snapshot,
        ImmutableList<BotProfile> bots,
        ImmutableDictionary<HumanSeat, string>? names = null,
        string? token = null
    )
    {
        ImmutableHashSet<SeatId> hidden = HiddenFrom(snapshot, token);
        GameState shown = hidden.IsEmpty ? snapshot.State : Masked(snapshot.State, hidden);
        ImmutableDictionary<CellId, SeatId> thrones =
            snapshot.Rules
                .ThronesOf(snapshot.State)
                .Where(throne => !hidden.Contains(throne.Key))
                .ToImmutableDictionary(throne => throne.Value, throne => throne.Key);
        SeatId? deciding = DecidingFor(snapshot, token);
        ILookup<CellId, int> reach = ReachOf(snapshot.Rules, shown);
        ImmutableList<GameAction> legal = deciding switch
        {
            { } seat when hidden.Contains(seat) => [],
            { } seat when seat != snapshot.State.DecidingSeat!.Value =>
                snapshot.Rules.ChancesOf(snapshot.State, seat),
            _ => snapshot.LegalActions,
        };
        return new GameViewDto(
            snapshot.Record.Id.Value,
            snapshot.Rules.Id,
            snapshot.Rules.Name,
            snapshot.Record.Version,
            snapshot.State.TurnNumber,
            deciding?.Value,
            snapshot.State.ActingFor?.Value,
            [.. snapshot.Rules.Topology.Cells.Select(cell => CellOf(snapshot.Rules.Topology, thrones, cell))],
            [.. shown.Position.Occupants.OrderBy(entry => entry.Key.Value)
                .Select(entry => BlockadedOf(
                    PieceOf(snapshot.Rules, shown, entry.Key, entry.Value) with
                    {
                        Diagram = snapshot.Rules.DiagramAt(shown, entry.Key) is { } standing
                            ? DiagramOf(standing)
                            : null,
                        IsMercenary = snapshot.Rules.IsMercenary(shown, entry.Value),
                        LiftedDiagram = snapshot.Rules.LiftedDiagramAt(shown, entry.Key) is { } lifted
                            ? DiagramOf(lifted)
                            : null,
                        Facing = FacingOf(
                            snapshot.Rules.Topology,
                            entry.Key,
                            snapshot.Rules.FacingAt(shown, entry.Key)
                        ),
                    },
                    snapshot.Rules.BlockadesAt(shown, entry.Key),
                    reach[entry.Key],
                    snapshot.Rules.EffectsAt(shown, entry.Key, reach[entry.Key].Select(cell => new CellId(cell)))
                ))],
            [.. snapshot.State.Seats.Select(seat => SeatOf(snapshot, bots, seat.Id, names, shown))],
            Numbered(legal, [.. legal.Select(action => ActionOf(snapshot, action))]),
            [.. snapshot.State.Dice.Select(value => DieOf(snapshot, value))],
            [
                .. GameLog.LatestOf(snapshot)
                    .Where(told => told.Kind != EventDto.Drafted || !hidden.Contains(new SeatId(told.Seat))),
            ],
            OutcomeOf(snapshot.Rules, snapshot.State.Outcome),
            snapshot.Rules.MayOffer(snapshot.State),
            OfferOf(snapshot),
            snapshot.TimeLeft?.TotalSeconds,
            snapshot.State.PromotionDue?.Value,
            snapshot.State.IsRansomWindow,
            snapshot.State.Returning is { } due ? PrisonerOf(snapshot.Rules, due.Prisoners[0]) : null,
            ThroneHolderOf(snapshot.Rules, snapshot.State),
            ProposalOf(snapshot.State),
            AwayOf(snapshot.Away),
            VacancyOf(snapshot.Vacancy)
        )
        {
            Kinds = KindsOf(snapshot.Rules, shown),
            Petition = snapshot.State.Petition is { } petition
                ? new PetitionDto(
                    petition.Piece.Owner.Value,
                    petition.Cell.Value,
                    snapshot.Rules.NameOf(petition.Piece.Kind)
                )
                : null,
            Defection = snapshot.State.Defection is { } defection
                ? new DefectionDto(
                    defection.Piece.Owner.Value,
                    defection.Cell.Value,
                    snapshot.Rules.NameOf(defection.Piece.Kind)
                )
                : null,
            Lines =
            [
                .. snapshot.Rules.LinesOf(shown)
                    .Select(line => new LineDto(line.Kind, line.FromX, line.FromY, line.ToX, line.ToY)),
            ],
            Terrain = snapshot.Rules.TerrainOf(snapshot.State),
            IsDealt = snapshot.Rules.IsDealt,
            AreArmiesAlike = ScenarioStart.AreAlike(snapshot.Record.Actions),
            IsDrafted = ScenarioStart.IsDrafted(snapshot.Record.Actions),
            DraftBudget = ScenarioStart.DraftingOf(snapshot.Record.Actions)?.Budget,
            Drafter = ScenarioStart.DraftingOf(snapshot.Record.Actions)?.Drafter?.Value,
            IsDraftSecret = ScenarioStart.DraftingOf(snapshot.Record.Actions)?.IsSecret ?? false,
            IsDraftHiddenFromAllies = ScenarioStart.DraftingOf(snapshot.Record.Actions)?.IsHiddenFromAllies ?? false,
            Board = SizeOf(ScenarioStart.BoardOf(snapshot.Record.Actions)),
            PromotesAtSide = snapshot.State.PromotesAtSide,
            AreDiceOff = snapshot.State.AreDiceOff,
            IdleRounds = snapshot.State.IdleRounds,
            IsLostWithoutLeaders = snapshot.State.IsLostWithoutLeaders,
            IdleSeconds = ScenarioStart.IdleTimeOf(snapshot.Record.Actions) is { } idle ? (int)idle.TotalSeconds : null,
            BotSeconds = (int)ScenarioStart.BotTimeOf(snapshot.Record.Actions).TotalSeconds,
            StartRows = snapshot.State.StartRows,
            FaceOffPause = ScenarioStart.FaceOffPauseOf(snapshot.Record.Actions) is { } pause
                ? (int)pause.TotalSeconds
                : null,
            PausedFor = snapshot.Pause?.Seat.Value,
            PauseLeft = snapshot.Pause?.Left.TotalSeconds,
            Fleeing = snapshot.State.Fleeing?.Value,
            DraftLeft = shown.Draft is { } draft
                ? [.. snapshot.State.Seats.Select(seat => LeftOf(draft, seat.Id))]
                : null,
            DraftKinds = [.. snapshot.Rules.DraftOffered(snapshot.State).Select(kind => KindOf(snapshot.Rules, kind))],
            IsForPlayers = snapshot.Record.Controllers.Any(controller => controller.IsForPlayers),
            Scenario = ScenarioStart.ScenarioIdOf(snapshot.Record.Actions),
        };
    }

    /// <summary>
    /// The seat shown deciding to the holder of <paramref name="token"/>: while the armies are drafted all at once, the
    /// seat it holds that is deciding, if any, else the first it holds still drafting, which may take its steps
    /// whenever it likes, as if it were its turn; else the deciding seat.
    /// </summary>
    private static SeatId? DecidingFor(GameSnapshot snapshot, string? token)
    {
        GameState state = snapshot.State;
        if (state.Draft is not { IsSimultaneous: true } draft || token is null)
        {
            return state.DecidingSeat;
        }

        ImmutableList<SeatId> drafting =
        [
            .. state.Seats.Select(seat => seat.Id)
                .Where(seat => !draft.Done.Contains(seat) && snapshot.Record.Controllers[seat.Value].IsHeldBy(token))
                .OrderBy(seat => seat == state.DecidingSeat ? 0 : 1),
        ];
        return drafting.IsEmpty ? state.DecidingSeat : drafting[0];
    }

    /// <summary>What the seat has left to spend; null, if it is hidden.</summary>
    private static int? LeftOf(ArmyDraft draft, SeatId seat) =>
        draft.Left.TryGetValue(seat, out int left) ? left : null;

    /// <summary>
    /// The seats whose drafting the holder of <paramref name="token"/> may not see: while the armies are drafted in
    /// secret, those of every team but the teams of the seats it holds, or every seat but those it holds, if hidden
    /// from allies too (every seat, if it holds none); else none.
    /// </summary>
    private static ImmutableHashSet<SeatId> HiddenFrom(GameSnapshot snapshot, string? token)
    {
        if (!IsDraftingInSecret(snapshot))
        {
            return [];
        }

        bool isFromAllies = ScenarioStart.DraftingOf(snapshot.Record.Actions)!.IsHiddenFromAllies;
        ImmutableList<SeatId> seats = [.. snapshot.State.Seats.Select(seat => seat.Id)];
        ImmutableList<SeatId> held =
            token is null ? [] : [.. seats.Where(seat => snapshot.Record.Controllers[seat.Value].IsHeldBy(token))];
        return
        [
            .. seats.Where(seat =>
                !held.Any(holder => isFromAllies ? holder == seat : snapshot.State.Teams.AreAllied(holder, seat))
            ),
        ];
    }

    /// <summary>
    /// The state without the <paramref name="hidden"/> seats' pieces, thrones, palaces or points left: of a game
    /// drafted in secret, so dealt since thrones and palaces were drafted too, both of which a draft begins with none
    /// of.
    /// </summary>
    private static GameState Masked(GameState state, ImmutableHashSet<SeatId> hidden) =>
        state with
        {
            Position = new Position(
                state.Position.Occupants
                    .Where(occupant => !hidden.Contains(occupant.Value.Owner))
                    .ToImmutableDictionary()
            ),
            Thrones = state.Thrones!.Where(throne => !hidden.Contains(throne.Key)).ToImmutableDictionary(),
            Palaces = state.Palaces!.Where(palace => !hidden.Contains(palace.Key)).ToImmutableDictionary(),
            Draft = state.Draft! with
            {
                Left = state.Draft.Left.Where(left => !hidden.Contains(left.Key)).ToImmutableDictionary(),
            },
        };

    /// <summary>
    /// Each kind of piece on the board or held prisoner, and each its own promotion may make it, by name, as one
    /// looking at it is told.
    /// </summary>
    private static ImmutableList<PieceKindDto> KindsOf(IRulesApplying rules, GameState state) =>
    [
        .. state.Position.Occupants.Values
            .Concat(state.Prisoners.Select(prisoner => prisoner.Piece))
            .Select(piece => piece.Kind)
            .Distinct()
            .SelectMany(kind => rules.GuideOf(kind).PromotesTo.Prepend(kind))
            .Distinct()
            .Select(kind => KindOf(rules, kind))
            .OrderBy(kind => kind.Name, StringComparer.Ordinal),
    ];

    private static PieceKindDto KindOf(IRulesApplying rules, PieceKindId kind)
    {
        PieceGuide guide = rules.GuideOf(kind);
        return new PieceKindDto(kind.Value, rules.NameOf(kind), rules.WorthOf(kind))
        {
            Class = guide.Class,
            IsLeader = rules.IsLeader(kind),
            IsHeavy = rules.IsHeavy(kind),
            Bearing = guide.Bearing,
            Kin = guide.Kin,
            Origin = guide.Origin,
            Moves = TextOf(guide.Kind.Movement.Where(rule => rule.CanMove), rules.NameOf),
            Captures = TextOf(guide.Kind.Movement.Where(rule => rule.CanCapture), rules.NameOf),
            Powers = guide.Powers,
            SpecialPowers = guide.SpecialPowers,
            IsMercenary = guide.IsMercenary,
            Drawbacks = guide.Drawbacks,
            PromotesTo = [.. guide.PromotesTo.Select(rules.NameOf)],
            IsPromotionPlayed = guide.IsPromotionPlayed,
            PromotesWhere = guide.PromotesWhere,
            Restrictions = guide.Restrictions,
            Weaknesses = guide.Weaknesses,
            Mark = MarkOf(rules, kind),
            Diagram = DiagramOf(guide.Diagram),
        };
    }

    private static MoveDiagramDto DiagramOf(MoveDiagram diagram) =>
        new(diagram.Side, diagram.Moves, diagram.Captures, diagram.Screens)
        {
            RiverRow = diagram.RiverRow,
            Obstacles = diagram.Obstacles,
            Obstructed = diagram.Obstructed,
            CaptureObstacles = diagram.CaptureObstacles,
            CaptureObstructed = diagram.CaptureObstructed,
            Custody = diagram.Custody is { } custody
                ? new CustodyDto(custody.Landing, custody.Taken, custody.Partner)
                : null,
            Elsewhere = diagram.Elsewhere is { } elsewhere ? DiagramOf(elsewhere) : null,
            Alternates =
            [
                .. diagram.Alternates.Select(other => new NamedDiagramDto(other.Name, DiagramOf(other.Diagram))),
            ],
            Told = diagram.Told,
            Marks = [.. diagram.Marks.Select(mark => new CellMarkDto(mark.Mark, mark.Meaning, mark.Cells))],
            Example = diagram.Example is { } example
                ? new PlayedExampleDto(example.To, example.Taken)
                {
                    EnemyFrom = example.EnemyFrom,
                    PartnerFrom = example.PartnerFrom,
                    PartnerTo = example.PartnerTo,
                    Via = example.Via,
                }
                : null,
            IsPalaceLined = diagram.IsPalaceLined,
            Leaps = diagram.Leaps,
            Jumps = diagram.Jumps,
            Palace = diagram.Palace,
            Throne = diagram.Throne,
        };

    private static ImmutableList<string> TextOf(
        IEnumerable<MovementRule> movement,
        Func<PieceKindId, string> nameOf
    ) =>
        [.. movement.Select(rule => MovementText.Of(rule, nameOf)).Distinct()];

    private static VacancyDto? VacancyOf(Vacancy? vacancy) =>
        vacancy is null
            ? null
            : new VacancyDto(
                vacancy.FirstArrival?.Value,
                vacancy.UntilFirst.TotalSeconds,
                vacancy.UntilAnyone.TotalSeconds
            );

    private static DieDto DieOf(GameSnapshot snapshot, int value) =>
        new(value, snapshot.Rules.NameOfDie(value), snapshot.Rules.MayUseDie(snapshot.State, value));

    private static AwayDto? AwayOf(AwayVoting? away) =>
        away is null
            ? null
            : new AwayDto(
                away.Absent.Value,
                away.IsOpen,
                [.. away.Voters.Select(voter => voter.Value)],
                [.. away.Voters.Where(away.Stopping.Contains).Select(voter => voter.Value)],
                away.FirstArrival?.Value,
                away.UntilAnyoneReplaces.TotalSeconds
            );

    private static EndProposalDto? ProposalOf(GameState state) =>
        state.Proposal is { } proposal
            ? new EndProposalDto(proposal.Proposer.Value, proposal.Resigns)
            : null;

    /// <summary>
    /// The enemy whose leader sits on the throne of the seat whose turn the deciding seat plays, its own or an
    /// ally's; null if none does, or the deciding seat is that enemy, sharing the turn.
    /// </summary>
    private static int? ThroneHolderOf(IRulesApplying rules, GameState state) =>
        state.DecidingSeat is { } deciding
            ? HolderOf(rules, state, deciding, state.ActingFor ?? deciding)
            : null;

    private static int? HolderOf(IRulesApplying rules, GameState state, SeatId deciding, SeatId seat) =>
        rules.ThronesOf(state)
            .Where(throne => throne.Key == seat)
            .Select(throne => state.Position.PieceAt(throne.Value))
            .OfType<Piece>()
            .Where(holder =>
                rules.IsLeader(holder.Kind)
                && !state.Teams.AreAllied(holder.Owner, seat)
                && holder.Owner != deciding
                && !state.Retired.Contains(holder.Owner)
            )
            .Select(holder => (int?)holder.Owner.Value)
            .FirstOrDefault();

    private static RulesetDto RulesetOf(IRulesApplying rules)
    {
        GameState state = rules.CreateInitialState();
        return new RulesetDto(rules.Id, rules.Name, state.Seats.Count)
        {
            Game = rules.GameId,
            GameName = rules.GameName,
            Size = rules.Size,
            IsPreview = rules.IsPreview,
            IsDealt = rules.IsDealt,
            IsDraftable = rules.IsDraftable,
            MayPromoteAtSide = rules.MayPromoteAtSide,
            HasDice = rules.HasDice,
            IdleRounds = rules.IdleRounds,
            StartRows = rules.StartRows,
            HasFaceOff = rules.HasFaceOff,
            DraftBudget = rules.DraftBudget,
            DraftBudgetLimit = rules.DraftBudgetLimit,
            RecommendedStartingPoints = rules.RecommendedStartingPoints,
            SizableBoard = SizeOf(rules.SizableBoard),
            Board = SizeOf(rules.Board),
            TerrainAxes =
            [
                .. rules.TerrainAxes.Select(axis => new TerrainAxisDto(
                    axis.Name,
                    axis.Mask,
                    [.. axis.Options.Select(option => new TerrainOptionDto(option.Name, option.Value))]
                )
                {
                    Within = axis.Within,
                }),
            ],
            SeatNames = [.. state.Seats.Select(seat => rules.NameOf(seat.Id))],
            SeatTeams = [.. state.Seats.Select(seat => state.Teams.TeamOf(seat.Id))],
        };
    }

    private static BoardSizeDto? SizeOf(BoardSize? board) =>
        board is null ? null : new BoardSizeDto(board.Width, board.Height, board.KingdomWidth, board.KingdomDepth);

    private static BotDto BotOf(BotProfile bot) =>
        new(bot.Id, bot.Name, bot.Description, bot.UsesAi, bot.IsPaid)
        {
            AsAlly = bot.AsAlly,
            AsEnemy = bot.AsEnemy,
            Ratings = bot.Ratings,
            Unconfirmed =
            [
                .. bot.Ratings.Keys.Where(rated => !bot.IsConfirmedAt(rated)).Order(StringComparer.Ordinal),
            ],
            TrueSkills = bot.Ratings.ToImmutableDictionary(
                rated => rated.Key,
                rated => Math.Round(
                    TrueSkill.FromElo(rated.Value, TrueSkill.BotDeviation).Conservative,
                    1,
                    MidpointRounding.AwayFromZero
                )
            ),
            Rulesets = bot.RulesetsInOrder,
            Family = bot.Family,
            Grade = GradeOf(bot.Grade),
            Grades = bot.Graded.ToImmutableDictionary(graded => graded.Key, graded => GradeOf(graded.Value)),
        };

    private static string GradeOf(BotGrade grade) =>
        grade switch
        {
            BotGrade.Easy => BotGrades.Easy,
            BotGrade.Hard => BotGrades.Hard,
            _ => BotGrades.Medium,
        };

    private static CellDto CellOf(
        ICellNavigating topology,
        ImmutableDictionary<CellId, SeatId> thrones,
        CellId cell
    )
    {
        CellLayout layout = topology.LayoutOf(cell);
        int? throne = thrones.TryGetValue(cell, out SeatId seat) ? seat.Value : null;
        return new CellDto(cell.Value, layout.X, layout.Y, layout.Shape, throne, topology.NameOf(cell));
    }

    /// <summary>
    /// The step, in board units, from <paramref name="cell"/> to the next cell <paramref name="facing"/>; or, at the
    /// board's edge, the step back from it, turned round; none, if it faces no way, or no cell lies either way.
    /// </summary>
    internal static FacingDto? FacingOf(ICellNavigating topology, CellId cell, Direction? facing)
    {
        if (facing is not { } way)
        {
            return null;
        }

        CellLayout at = topology.LayoutOf(cell);
        // Subtracted the other way round for the step back, not multiplied by -1, which would give -0 for no change
        FacingDto? StepTo(CellId? toward, bool isBack) =>
            toward is { } other
                ? isBack ? Between(topology.LayoutOf(other), at) : Between(at, topology.LayoutOf(other))
                : null;
        return StepTo(topology.Step(cell, way), isBack: false)
            ?? StepTo(topology.Step(cell, new Direction(-way.First, -way.Second)), isBack: true);

        static FacingDto Between(CellLayout from, CellLayout to) => new(to.X - from.X, to.Y - from.Y);
    }

    private static PieceDto PieceOf(IRulesApplying rules, GameState state, CellId cell, Piece piece) =>
        new(piece.Id.Value, piece.Kind.Value, rules.NameOf(piece.Kind), piece.Owner.Value, cell.Value)
        {
            Mark = MarkOf(rules, piece.Kind),
            Lifted = LiftedOf(state, piece),
        };

    /// <summary>
    /// <paramref name="piece"/>, with what blocks its leaps now and where they cannot go for it, where it could go
    /// (<paramref name="reach"/>), and what those moves would take or convert beyond where they go.
    /// </summary>
    private static PieceDto BlockadedOf(
        PieceDto piece,
        Blockades blockades,
        IEnumerable<int> reach,
        MoveEffects effects
    ) =>
        piece with
        {
            Blockers = [.. blockades.Blockers.Select(cell => cell.Value)],
            Blocked = [.. blockades.Blocked.Select(cell => cell.Value)],
            Reach = [.. reach],
            Takes = [.. effects.Taken.Select(cell => cell.Value)],
            Converts = [.. effects.Converted.Select(cell => cell.Value)],
            Specials = [.. effects.Specials.Select(SpecialOf)],
        };

    /// <summary>A special move as the page is told of it, its power named as the contract says.</summary>
    internal static SpecialMoveDto SpecialOf(SpecialMove special) =>
        new(
            special.To.Value,
            special.Power switch
            {
                SpecialPower.Castling => "castling",
                SpecialPower.FlyingCapture => "flying-capture",
                SpecialPower.DoubleStep => "double-step",
                SpecialPower.InPassing => "in-passing",
                _ => "face-off",
            },
            special.Also?.Value
        );

    /// <summary>
    /// Where each piece could move to as the board stands, by the cell it stands on, were it its army's turn, the dice
    /// aside (the user, 2026-12-10: green circles where a piece can go, beside the red where it cannot): wherever the
    /// rules let it, onto a piece of its own team too, where they do (rules.md §6.4: while an enemy holds that piece's
    /// throne), which only the page's safety keeps a person from (the user, 2026-12-11); and every cell it attacks,
    /// whatever stands there, its own team's pieces it guards too, as a Pawn's empty diagonals (the user's report of
    /// 2026-12-11: a Chancellor's square a10, held by the user's own piece, shown without a green circle, so thought
    /// blocked; "The circles and blockades are not just to show where they can move now, but where they can move
    /// period - so we know what they are (or may be) protecting").
    /// </summary>
    private static ILookup<CellId, int> ReachOf(IRulesApplying rules, GameState state) =>
        state.Seats
            .SelectMany(seat => rules.MovesOf(state, seat.Id).Concat(rules.AttacksOf(state, seat.Id)))
            .Select(move => (move.From, Target: move.Target.Value))
            .Distinct()
            .OrderBy(move => move.Target)
            .ToLookup(move => move.From, move => move.Target);

    /// <summary>The restrictions bought off for <paramref name="piece"/>, as the kind it is: "area".</summary>
    private static ImmutableList<string> LiftedOf(GameState state, Piece piece) =>
    [
        .. GameLog.LimitOf.Keys
            .Order()
            .Where(restriction => state.IsLifted(piece, restriction))
            .Select(LiftAction.ArgumentOf),
    ];

    private static PieceMarkDto? MarkOf(IRulesApplying rules, PieceKindId kind) =>
        rules.MarkOf(kind) is { } mark ? new PieceMarkDto(mark.Emblem, mark.Letters) { Class = mark.Class } : null;

    private static SeatDto SeatOf(
        GameSnapshot snapshot,
        ImmutableList<BotProfile> bots,
        SeatId seat,
        ImmutableDictionary<HumanSeat, string>? names,
        GameState shown
    )
    {
        SeatController controller = snapshot.Record.Controllers[seat.Value];
        string? botId = controller is BotSeat botSeat ? botSeat.BotId : null;
        return new SeatDto(
            seat.Value,
            snapshot.Rules.NameOf(seat),
            snapshot.State.Teams.TeamOf(seat),
            snapshot.State.Scores.GetValueOrDefault(seat) + (shown.Draft?.Left.GetValueOrDefault(seat) ?? 0),
            controller.Kind,
            botId is null ? null : BotNameOf(bots, botId),
            [.. snapshot.State.Prisoners.Where(prisoner => prisoner.Holder == seat)
                .Select(prisoner => PrisonerOf(snapshot.Rules, prisoner) with
                {
                    MayGoBack = snapshot.Rules.MayGoBack(snapshot.State, prisoner),
                })],
            botId,
            snapshot.State.Resigned.Contains(seat),
            snapshot.Rules.MayProposeEnd(snapshot.State, seat),
            snapshot.Rules.MayRejoin(snapshot.State, seat),
            snapshot.State.Absence.MissedBy(seat),
            bots.Any(bot => bot.Id == botId && bot.IsPaid),
            snapshot.State.Retired.Contains(seat),
            PersonOf(controller, names),
            controller.IsGuest,
            controller is HumanSeat { IsAi: true },
            controller is HumanSeat { Claimant: { } claimant } ? claimant.Value : null
        )
        {
            Chances = snapshot.State.Draft is null
                ? [.. snapshot.Rules.ChancesOf(snapshot.State, seat).Select(chance => ChanceOf(snapshot, chance))]
                : [],
            Forward = new DirectionDto(
                snapshot.State.SeatOf(seat).Forward.First,
                snapshot.State.SeatOf(seat).Forward.Second
            ),
        };
    }

    /// <summary>A chance the seat has, whoever decides: a move one only ever takes <i>en passant</i>.</summary>
    private static ActionDto ChanceOf(GameSnapshot snapshot, GameAction chance) =>
        chance is MoveAction move
            ? ActionOf(snapshot, chance) with { Label = InPassingOf(snapshot, move) }
            : ActionOf(snapshot, chance);

    /// <summary>"En passant: your Pawn on c4 to d5, taking Yellow's Pawn on d4".</summary>
    private static string InPassingOf(GameSnapshot snapshot, MoveAction move)
    {
        IRulesApplying rules = snapshot.Rules;
        Piece mover = snapshot.State.Position.PieceAt(move.From)!; // a chance moves a piece on the board
        Piece taken = rules.Apply(snapshot.State, move).Events.OfType<PieceCaptured>().First().Piece;
        CellId cell = snapshot.State.Passages.First(passage => passage.Piece == taken).To;
        return $"En passant: your {rules.NameOf(mover.Kind)} on {rules.Topology.NameOf(move.From)} to "
            + $"{rules.Topology.NameOf(move.To)}, taking {rules.NameOf(taken.Owner)}'s {rules.NameOf(taken.Kind)} on "
            + $"{rules.Topology.NameOf(cell)}";
    }

    /// <summary>
    /// What to call whoever holds a person's seat, as <paramref name="names"/> do; <c>guest</c>, if they say
    /// nothing of it. Null for a seat no person holds.
    /// </summary>
    private static string? PersonOf(SeatController controller, ImmutableDictionary<HumanSeat, string>? names) =>
        controller is HumanSeat person
            ? (names ?? []).GetValueOrDefault(person, GameSummaryDto.Guest)
            : null;

    /// <summary>The bot's name; its id, should it no longer be on offer.</summary>
    private static string BotNameOf(ImmutableList<BotProfile> bots, string id) =>
        bots.Find(bot => bot.Id == id)?.Name ?? id;

    private static PrisonerDto PrisonerOf(IRulesApplying rules, Prisoner prisoner) =>
        OffBoardOf(rules, prisoner.Piece);

    /// <summary>A piece off the board, as a prisoner is shown: held, fled, or hired.</summary>
    private static PrisonerDto OffBoardOf(IRulesApplying rules, Piece piece) =>
        new(piece.Id.Value, piece.Kind.Value, rules.NameOf(piece.Kind), piece.Owner.Value)
        {
            Mark = MarkOf(rules, piece.Kind),
        };

    /// <summary>
    /// The piece an escape, a hire or placing one hired brings onto the board, for its icon (playtest 2026-11-15, J1);
    /// none, for any other action.
    /// </summary>
    private static PrisonerDto? ComingOf(GameSnapshot snapshot, GameAction action) =>
        action switch
        {
            EscapeAction escape => OffBoardOf(
                snapshot.Rules,
                snapshot.State.Prisoners.FirstOrDefault(held => held.Piece.Id == escape.Piece)?.Piece
                    ?? snapshot.State.Fled.First(fled => fled.Id == escape.Piece)
            ),
            HireAction hire => OffBoardOf(
                snapshot.Rules,
                snapshot.State.Prisoners.First(held => held.Piece.Id == hire.Piece).Piece
            ),
            DeployAction deploy => OffBoardOf(
                snapshot.Rules,
                snapshot.State.Hired.First(hired => hired.Id == deploy.Piece)
            ),
            _ => null,
        };

    /// <summary>The ransom waiting on its answer, naming its prisoners, who are held until it is answered.</summary>
    private static OfferDto? OfferOf(GameSnapshot snapshot) =>
        snapshot.State.Offer is { } offer
            ? new OfferDto(
                offer.From.Value,
                offer.To.Value,
                PrisonersOf(snapshot, offer.Given),
                PrisonersOf(snapshot, offer.Asked)
            )
            : null;

    private static ImmutableList<PrisonerDto> PrisonersOf(GameSnapshot snapshot, ImmutableList<PieceId> pieces) =>
        [
            .. pieces.Select(piece => snapshot.State.Prisoners.First(prisoner => prisoner.Piece.Id == piece))
                .Select(prisoner => PrisonerOf(snapshot.Rules, prisoner)),
        ];

    private static OutcomeDto? OutcomeOf(IRulesApplying rules, GameOutcome? outcome) =>
        outcome is null
            ? null
            : new OutcomeDto(
                [.. outcome.Winners.Select(seat => seat.Value)],
                outcome.Ending,
                GameLog.Story(rules, outcome)
            );

    /// <summary>
    /// <paramref name="actions"/>, made of <paramref name="legal"/> one for one, but where pieces of the same name
    /// share a choice, each piece's numbered apart, "Place your hired Dragon Horse (Shogi) (2)": else the page, which
    /// groups actions by their choice, shows them as one, the others seemingly lost (the user's report ebc97b84,
    /// 2026-12-11: "I hired two dragon horses but didn't place either on the board yet. I only see one waiting to be
    /// placed").
    /// </summary>
    private static ImmutableList<ActionDto> Numbered(ImmutableList<GameAction> legal, ImmutableList<ActionDto> actions)
    {
        ImmutableList<PieceId?> pieces =
        [
            .. legal.Select(action => action switch
            {
                EscapeAction escape => escape.Piece,
                DeployAction deploy => deploy.Piece,
                _ => (PieceId?)null,
            }),
        ];
        ImmutableDictionary<string, ImmutableList<PieceId>> shared = Enumerable.Range(0, actions.Count)
            .Where(index => pieces[index] is not null)
            .GroupBy(index => actions[index].Choice!, StringComparer.Ordinal)
            .Select(group => (
                group.Key,
                Pieces: group.Select(index => pieces[index]!.Value).Distinct().ToImmutableList()
            ))
            .Where(group => group.Pieces.Count > 1)
            .ToImmutableDictionary(group => group.Key, group => group.Pieces, StringComparer.Ordinal);
        ActionDto NumberedOne(ActionDto action, int index) =>
            shared.TryGetValue(action.Choice ?? string.Empty, out ImmutableList<PieceId>? alike)
                ? action with { Choice = $"{action.Choice} ({alike.IndexOf(pieces[index]!.Value) + 1})" }
                : action;
        return [.. actions.Select(NumberedOne)];
    }

    private static ActionDto ActionOf(GameSnapshot snapshot, GameAction action)
    {
        ActionDescriptor descriptor = action.Describe();
        return new ActionDto(descriptor.Kind, descriptor.Arguments)
        {
            Label = LabelOf(snapshot, action),
            Choice = action switch
            {
                EscapeAction escape => PrisonerOf(snapshot, escape),
                DeployAction deploy => HiredOf(snapshot, deploy),
                PalaceAction palace when snapshot.State.Palaces!.ContainsKey(palace.Actor) => "Move your palace",
                PalaceAction => "Your palace",
                ThroneAction throne when snapshot.State.Thrones!.ContainsKey(throne.Actor) => "Move your throne",
                ThroneAction => "Your throne",
                UndraftAction => "Take back a piece",
                LiftAction lift => $"Lift a limit on {GameLog.LimitOf[lift.Restriction]}",
                DraftAction draft => $"{snapshot.Rules.NameOf(draft.Piece)}, {snapshot.Rules.WorthOf(draft.Piece)}",
                _ => null,
            },
            Coming = ComingOf(snapshot, action),
            Partner = action is MoveAction move ? PartnerOf(snapshot, move) : null,
        };
    }

    /// <summary>
    /// The other piece a move onto an empty cell takes along, as castling takes the Rook (the user's report of
    /// 2026-11-19: hovering the King's landing, the Rook should show where it lands too); the rules say.
    /// </summary>
    private static PartnerMoveDto? PartnerOf(GameSnapshot snapshot, MoveAction move) =>
        snapshot.State.Position.PieceAt(move.To) is null
        && snapshot.Rules.Apply(snapshot.State, move).Events.OfType<PieceMoved>().Skip(1).FirstOrDefault() is { } also
            ? new PartnerMoveDto(also.From.Value, also.To.Value)
            : null;

    /// <summary>
    /// What a button says that its kind alone cannot: which Pawn becomes what; which prisoner escapes, and
    /// where to; which ally a turn is handed to; the answers to a proposal to end the game; that passing once
    /// a turn is over means being done offering ransoms; that passing on a promotion due leaves it for
    /// later; that a move onto a piece swaps places with it rather than taking it; and what retiring means. Null
    /// for any other action.
    /// </summary>
    private static string? LabelOf(GameSnapshot snapshot, GameAction action) =>
        (action, snapshot.State.IsRansomWindow, snapshot.State.PromotionDue) switch
        {
            (PromoteAction promote, _, _) => PromotionOf(snapshot, promote),
            (PromoteOwnAction promote, _, _) => OwnPromotionOf(snapshot, promote),
            (EscapeAction escape, _, _) => EscapeOf(snapshot, escape),
            (HandOverAction handOver, _, _) => $"Let {snapshot.Rules.NameOf(handOver.Regent)} take over",
            (AnswerEndAction { Agrees: true }, _, _) => "Agree to end the game",
            (AnswerEndAction, _, _) => "Keep playing",
            (PetitionAction petition, _, _) => PetitionOf(snapshot, petition),
            (AnswerPetitionAction answer, _, _) => PetitionAnswerOf(snapshot, answer),
            (AnswerDefectionAction answer, _, _) => DefectionAnswerOf(snapshot, answer),
            (FillArmyAction, _, _) => "Fill the rest of my army at random, and be done",
            (LiftAction lift, _, _) => LiftOf(snapshot, lift),
            (PassAction, _, _) when snapshot.State.Draft is { } draft =>
                $"Done drafting: keep the {draft.Left[action.Actor]} points left as my score",
            (PassAction, _, _) when snapshot.State.Jumping is not null => "Stop jumping",
            (PassAction, _, _) when snapshot.State.Fleeing is not null => "Stay on the board",
            (PassAction, true, _) => "Done offering",
            (PassAction, _, { }) => "Promote later",
            (MoveAction move, _, _) => SwapOf(snapshot, move),
            (RetireAction, _, _) =>
                $"Retire from the game: taking your {GameLog.LeaderOf(snapshot.Rules)} will score no one",
            (FaceOffAction faceOff, _, _) => FaceOffOf(snapshot, faceOff),
            (FleeAction flee, _, _) => FleeOf(snapshot, flee),
            (CaptureAction capture, _, _) => InPlaceCaptureOf(snapshot, capture),
            (ConvertAction convert, _, _) => ConversionOf(snapshot, convert),
            (HireAction hire, _, _) => HireOf(snapshot, hire),
            (DeployAction deploy, _, _) =>
                $"{HiredOf(snapshot, deploy)}, to {snapshot.Rules.Topology.NameOf(deploy.Home)}",
            _ => null,
        };

    /// <summary>"Elephant (Xiangqi): lift its limit on where it goes, for 3".</summary>
    private static string LiftOf(GameSnapshot snapshot, LiftAction lift)
    {
        RestrictionLifted lifted =
            snapshot.Rules.Apply(snapshot.State, lift).Events.OfType<RestrictionLifted>().First();
        return $"{snapshot.Rules.NameOf(lifted.Kind)}: lift its limit on {GameLog.LimitOf[lift.Restriction]}, for "
            + $"{lifted.Price}";
    }

    /// <summary>"Hire Yellow's Dragon Horse (Shogi), your prisoner, for 19 points: it becomes yours".</summary>
    private static string HireOf(GameSnapshot snapshot, HireAction hire)
    {
        IRulesApplying rules = snapshot.Rules;
        Piece piece = snapshot.State.Prisoners.First(held => held.Piece.Id == hire.Piece).Piece; // a hire is of one
        int cost = rules.Apply(snapshot.State, hire).Events.OfType<PieceHired>().First().Cost;
        return $"Hire {rules.NameOf(piece.Owner)}'s {rules.NameOf(piece.Kind)}, your prisoner, for {cost} points: it "
            + "becomes yours";
    }

    /// <summary>"Place your hired Dragon Horse (Shogi)": the placing, wherever to.</summary>
    private static string HiredOf(GameSnapshot snapshot, DeployAction deploy) =>
        $"Place your hired {snapshot.Rules.NameOf(snapshot.State.Hired.First(hired => hired.Id == deploy.Piece).Kind)}";

    /// <summary>"Escape the board with Black's King (Tafl), from z26: no one can take it until it comes back"</summary>
    private static string FleeOf(GameSnapshot snapshot, FleeAction flee)
    {
        IRulesApplying rules = snapshot.Rules;
        Piece piece = snapshot.State.Position.PieceAt(flee.Cell)!; // a flight is offered only from a piece's cell
        return $"Escape the board with {rules.NameOf(piece.Owner)}'s {rules.NameOf(piece.Kind)}, from "
            + $"{rules.Topology.NameOf(flee.Cell)}: no one can take it until it comes back";
    }

    /// <summary>"Capture Yellow's Horse on d4, hemmed in: no piece moves".</summary>
    private static string InPlaceCaptureOf(GameSnapshot snapshot, CaptureAction capture)
    {
        IRulesApplying rules = snapshot.Rules;
        Piece target = snapshot.State.Position.PieceAt(capture.Target)!; // a capture names a piece on the board
        return $"Capture {rules.NameOf(target.Owner)}'s {rules.NameOf(target.Kind)} on "
            + $"{rules.Topology.NameOf(capture.Target)}, hemmed in: no piece moves";
    }

    /// <summary>"Convert Yellow's Horse on d4 where it stands: no piece moves".</summary>
    private static string ConversionOf(GameSnapshot snapshot, ConvertAction convert)
    {
        IRulesApplying rules = snapshot.Rules;
        Piece target = snapshot.State.Position.PieceAt(convert.Target)!; // a conversion names a piece on the board
        return $"Convert {rules.NameOf(target.Owner)}'s {rules.NameOf(target.Kind)} on "
            + $"{rules.Topology.NameOf(convert.Target)} where it stands: no piece moves";
    }

    /// <summary>"Face-off: your General (Janggi) on e1 and Yellow's Raja on e8, each taken by the other's side".
    /// </summary>
    private static string FaceOffOf(GameSnapshot snapshot, FaceOffAction faceOff)
    {
        IRulesApplying rules = snapshot.Rules;
        Piece caller = snapshot.State.Position.PieceAt(faceOff.Caller)!; // a chance names leaders on the board
        Piece faced = snapshot.State.Position.PieceAt(faceOff.Faced)!;
        return $"Face-off: your {rules.NameOf(caller.Kind)} on {rules.Topology.NameOf(faceOff.Caller)} and "
            + $"{rules.NameOf(faced.Owner)}'s {rules.NameOf(faced.Kind)} on {rules.Topology.NameOf(faceOff.Faced)}, "
            + "each taken by the other's side";
    }

    /// <summary>"Swap places with Green's Pawn", if the move swaps with the piece it goes to; the rules say.</summary>
    private static string? SwapOf(GameSnapshot snapshot, MoveAction move) =>
        snapshot.State.Position.PieceAt(move.To) is { } other
        && snapshot.Rules.Apply(snapshot.State, move).Events[0] is PawnsSwapped
            ? $"Swap places with {snapshot.Rules.NameOf(other.Owner)}'s {snapshot.Rules.NameOf(other.Kind)}"
            : null;

    /// <summary>"Escape Green's Raja, held by Red, to h4".</summary>
    private static string EscapeOf(GameSnapshot snapshot, EscapeAction escape) =>
        $"{PrisonerOf(snapshot, escape)}, to {snapshot.Rules.Topology.NameOf(escape.Home)}";

    /// <summary>
    /// "Escape Green's Raja, held by Red": the escape, wherever to; "Bring back Black's King (Tafl), which fled the
    /// board", for a piece no one holds.
    /// </summary>
    private static string PrisonerOf(GameSnapshot snapshot, EscapeAction escape)
    {
        IRulesApplying rules = snapshot.Rules;
        return snapshot.State.Prisoners.FirstOrDefault(held => held.Piece.Id == escape.Piece) is { } prisoner
            ? $"Escape {rules.NameOf(prisoner.Piece.Owner)}'s {rules.NameOf(prisoner.Piece.Kind)}, "
                + $"held by {rules.NameOf(prisoner.Holder)}"
            : FledOf(rules, snapshot.State.Fled.First(fled => fled.Id == escape.Piece));
    }

    private static string FledOf(IRulesApplying rules, Piece piece) =>
        $"Bring back {rules.NameOf(piece.Owner)}'s {rules.NameOf(piece.Kind)}, which fled the board";

    /// <summary>"Ask that your Rook (Western) on e5 become Green's: Green must agree".</summary>
    private static string PetitionOf(GameSnapshot snapshot, PetitionAction petition)
    {
        IRulesApplying rules = snapshot.Rules;
        Petition asked = rules.Apply(snapshot.State, petition).State.Petition!; // a petition waits once made
        return $"Ask that your {rules.NameOf(asked.Piece.Kind)} on {rules.Topology.NameOf(petition.Cell)} become "
            + $"{rules.NameOf(asked.To)}'s: {rules.NameOf(asked.To)} must agree";
    }

    /// <summary>
    /// "Welcome Black's Rook (Western) on e5 into your army", or "Refuse: Black's Rook (Western) stays Black's".
    /// </summary>
    private static string PetitionAnswerOf(GameSnapshot snapshot, AnswerPetitionAction answer)
    {
        IRulesApplying rules = snapshot.Rules;
        Petition petition = snapshot.State.Petition!; // answered only while a petition waits
        string piece = $"{rules.NameOf(petition.Piece.Owner)}'s {rules.NameOf(petition.Piece.Kind)}";
        return answer.Agrees
            ? $"Welcome {piece} on {rules.Topology.NameOf(petition.Cell)} into your army"
            : $"Refuse: {piece} stays {rules.NameOf(petition.Piece.Owner)}'s";
    }

    /// <summary>
    /// "Take Yellow's Rook (Western) on e5 into your army", or "Turn it away: Yellow's Rook (Western) stays Yellow's".
    /// </summary>
    private static string DefectionAnswerOf(GameSnapshot snapshot, AnswerDefectionAction answer)
    {
        IRulesApplying rules = snapshot.Rules;
        Defection defection = snapshot.State.Defection!; // answered only while a defection waits
        string piece = $"{rules.NameOf(defection.Piece.Owner)}'s {rules.NameOf(defection.Piece.Kind)}";
        return answer.Agrees
            ? $"Take {piece} on {rules.Topology.NameOf(defection.Cell)} into your army"
            : $"Turn it away: {piece} stays {rules.NameOf(defection.Piece.Owner)}'s";
    }

    /// <summary>"Promote the Pawn (Western) on c8 to a Queen (Western)", by its own promotion.</summary>
    private static string OwnPromotionOf(GameSnapshot snapshot, PromoteOwnAction promote)
    {
        IRulesApplying rules = snapshot.Rules;
        Piece piece = snapshot.State.Position.PieceAt(promote.Cell)!; // a legal promotion has a piece to promote
        return $"Promote the {rules.NameOf(piece.Kind)} on {rules.Topology.NameOf(promote.Cell)} "
            + $"to a {rules.NameOf(promote.Becomes)}";
    }

    /// <summary>"Promote the Pawn on c8 to Green's Elephant, held by Red".</summary>
    private static string PromotionOf(GameSnapshot snapshot, PromoteAction promote)
    {
        IRulesApplying rules = snapshot.Rules;
        Piece pawn = snapshot.State.Position.PieceAt(promote.Cell)!; // a legal promotion has a Pawn to promote
        Prisoner into = snapshot.State.Prisoners.First(prisoner => prisoner.Piece.Id == promote.Into);
        return $"Promote the {rules.NameOf(pawn.Kind)} on {rules.Topology.NameOf(promote.Cell)} "
            + $"to {rules.NameOf(into.Piece.Owner)}'s {rules.NameOf(into.Piece.Kind)}, "
            + $"held by {rules.NameOf(into.Holder)}";
    }
}
