using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
using Net.NowhereAtAll.Zaturnava.Contracts;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Games.GrandLegions;
using Net.NowhereAtAll.Zaturnava.Server.Endpoints;

namespace Net.NowhereAtAll.Zaturnava.Server.Test.Endpoints;

public sealed class GameViewsTest
{
    private static readonly Chaturaji2027Rules Rules = new();
    private static readonly ImmutableList<BotProfile> Bots = [new("midas", "Midas", "Greedy.", false)];

    /// <summary>c3, e3, c5 and e5: the cells about d4, diagonally.</summary>
    private static readonly ImmutableList<int> HemmingBoats = [18, 20, 34, 36];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HistoryOf_WhenSentAsJson_HasTheShapeSelfPlayWritesItIn(bool isOver)
    {
        // Arrange
        GameOutcome outcome = new([new SeatId(0), new SeatId(2)], "agreement", "every player agreed");
        GameState state = Rules.CreateInitialState() with { Outcome = isOver ? outcome : null };
        GameHistory history = GameHistory.Of(Rules, state, ["sage", "person", "argus", "open"], [Pass(0)])
            with
        {
            GameId = "g",
        };

        // Act
        GameHistoryDto sent = GameViews.HistoryOf(history);

        // Assert
        Assert.True(
            JsonNode.DeepEquals(
                JsonSerializer.SerializeToNode(history, JsonSerializerOptions.Web),
                JsonSerializer.SerializeToNode(sent, JsonSerializerOptions.Web)
            )
        );
    }

    [Theory]
    [InlineData(2)]
    [InlineData(null)]
    public void SummaryOf_WhenListed_SaysWhoDecidesNextIfAnyone(int? deciding)
    {
        // Arrange - a game whose Green decides next, or one over, where no one does
        ImmutableList<SeatController> seats = [new OpenSeat(), new OpenSeat(), new OpenSeat(), new OpenSeat()];
        GameListing listing = new(new GameId("g"), Rules.Id, 3, seats, 9, deciding is null)
        {
            Deciding = deciding is { } seat ? new SeatId(seat) : null,
        };

        // Act
        GameSummaryDto summary = GameViews.SummaryOf(listing, Rules);

        // Assert
        Assert.Equal(deciding, summary.DecidingSeat);
    }

    [Fact]
    public void ViewOf_WhenTheGameIsOver_ShowsNoDecidingSeatAndHowItEnded()
    {
        // Arrange
        GameOutcome outcome = new([new SeatId(0), new SeatId(2)], "one-team-left", "only one team has pieces left");
        GameSnapshot over = Snapshot(Rules.CreateInitialState() with { DecidingSeat = null, Outcome = outcome });

        // Act
        GameViewDto view = GameViews.ViewOf(over, Bots);

        // Assert
        Assert.Equal(
            (null, "0,2", "Black and Green won: only one team has pieces left."),
            (view.DecidingSeat, string.Join(",", view.Outcome!.Winners), view.Outcome.Text)
        );
    }

    [Fact]
    public void ViewOf_WhenTheGameIsADraw_SaysSo()
    {
        // Arrange
        GameOutcome outcome = new([], "only-rajas-left", "only Rajas are left, an honourable peace");
        GameSnapshot over = Snapshot(Rules.CreateInitialState() with { DecidingSeat = null, Outcome = outcome });

        // Act
        GameViewDto view = GameViews.ViewOf(over, Bots);

        // Assert
        Assert.Equal("The game is drawn: only Rajas are left, an honourable peace.", view.Outcome?.Text);
    }

    [Fact]
    public void ViewOf_WhenTheGameStarts_ShowsWhereEveryArmysPiecesCouldGoAndTheirOwnPiecesTheyGuard()
    {
        // Arrange - Black to move first; the user, 2026-12-10: green circles where a piece can go, for any piece
        // clicked on, whoever's turn it is; and onto its own team's pieces it guards, could take back on (the user's
        // report of 2026-12-11: a Chancellor's square held by the user's own piece shown without a circle, so thought
        // blocked; "Showing where a piece can move should not be dependent on safety")
        GameSnapshot start = Snapshot(Rules.CreateInitialState());

        // Act
        GameViewDto view = GameViews.ViewOf(start, Bots);

        // Assert - each army has pieces that could move; the Raja's reach takes in the pieces of its own beside it
        ImmutableDictionary<int, PieceDto> byCell = view.Pieces.ToImmutableDictionary(piece => piece.Cell);
        static bool IsAllied(int seat, int other) => seat % 2 == other % 2;
        Assert.Equal(
            ("0,1,2,3", true),
            (
                string.Join(
                    ",",
                    view.Pieces.Where(piece => !piece.Reach.IsEmpty).Select(piece => piece.Owner).Distinct().Order()
                ),
                view.Pieces.Where(piece => piece.Kind == "raja").All(raja => raja.Reach.Any(cell =>
                    byCell.GetValueOrDefault(cell) is { } there && IsAllied(there.Owner, raja.Owner)
                ))
            )
        );
    }

    [Theory]
    [InlineData(3, true, "0,1")]
    [InlineData(7, true, "0,1")]
    [InlineData(3, false, "")]
    public void FacingOf_WhenAPieceFacesAWayOrNone_GivesTheStepThatWayInBoardUnits(int row, bool isFacing, string step)
    {
        // Arrange - a piece on d4, or on the far edge, d8, where no cell lies ahead, facing up the board, or no way
        // (the user, 2026-12-11: "a thin faint arrow showing which way it can/will go")
        CellId cell = new((row * 8) + 3);
        Direction? facing = isFacing ? new Direction(0, 1) : null;

        // Act
        FacingDto? dto = GameViews.FacingOf(Rules.Topology, cell, facing);

        // Assert
        Assert.Equal(step, dto is { } toward ? $"{toward.X},{toward.Y}" : "");
    }

    [Theory]
    [InlineData(SpecialPower.Castling, 7, "castling", 7)]
    [InlineData(SpecialPower.FlyingCapture, null, "flying-capture", null)]
    [InlineData(SpecialPower.DoubleStep, null, "double-step", null)]
    [InlineData(SpecialPower.InPassing, 7, "in-passing", 7)]
    [InlineData(SpecialPower.FaceOff, null, "face-off", null)]
    public void SpecialOf_WhenAMoveUsesASpecialPower_NamesThePowerAsTheContractSays(
        SpecialPower power,
        int? also,
        string named,
        int? alsoShown
    )
    {
        // Arrange - a move to cell 3, with the rook or the piece taken on 7, perhaps (the user, 2026-12-11: hints
        // "about various special powers")
        SpecialMove special = new(new CellId(3), power, also is { } cell ? new CellId(cell) : null);

        // Act
        SpecialMoveDto shown = GameViews.SpecialOf(special);

        // Assert
        Assert.Equal(new SpecialMoveDto(3, named, alsoShown), shown);
    }

    [Fact]
    public void ViewOf_WhenASeatActsForAnother_ShowsBoth()
    {
        // Arrange
        GameSnapshot shared = Snapshot(
            Rules.CreateInitialState() with { DecidingSeat = new SeatId(3), ActingFor = new SeatId(1) }
        );

        // Act
        GameViewDto view = GameViews.ViewOf(shared, Bots);

        // Assert
        Assert.Equal((3, 1), (view.DecidingSeat, view.ActingFor));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(45)]
    public void ViewOf_WhenItsCreatorSetAPlayersIdleTime_ShowsIt(int? seconds)
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(Rules.CreateInitialState());
        ImmutableList<ActionDescriptor> start = ScenarioStart.SetUp(new GameChoices(IdleSeconds: seconds)) is { } setUp
            ? [setUp]
            : [];

        // Act
        GameViewDto view = GameViews.ViewOf(snapshot with { Record = snapshot.Record with { Actions = start } }, Bots);

        // Assert
        Assert.Equal(seconds, view.IdleSeconds);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(30)]
    public void ViewOf_WhenTheGameIsPausedForAFaceOff_ShowsThePauseForWhomAndHowLongItHasLeft(int? seconds)
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(Rules.CreateInitialState());
        ImmutableList<ActionDescriptor> start = ScenarioStart.SetUp(new GameChoices(FaceOffPause: seconds)) is { } setUp
            ? [setUp]
            : [];
        FaceOffPause? pause = seconds is null ? null : new FaceOffPause(new SeatId(2), TimeSpan.FromSeconds(12.5));

        // Act
        GameViewDto view = GameViews.ViewOf(
            snapshot with { Record = snapshot.Record with { Actions = start }, Pause = pause },
            Bots
        );

        // Assert
        Assert.Equal(
            (seconds, seconds is null ? null : 2, seconds is null ? null : 12.5),
            (view.FaceOffPause, view.PausedFor, view.PauseLeft)
        );
    }

    [Fact]
    public void ViewOf_WhenSeatsHoldPrisoners_ShowsEachWithItsHolder()
    {
        // Arrange
        Piece pawn = new(new PieceId(20), Chaturaji2027Pieces.Pawn, new SeatId(1));
        GameSnapshot snapshot = Snapshot(
            Rules.CreateInitialState() with { Prisoners = [new Prisoner(pawn, new SeatId(0))] }
        );

        // Act
        GameViewDto view = GameViews.ViewOf(snapshot, Bots);

        // Assert
        Assert.Equal(
            ("pawn Pawn 1", 0),
            (
                view.Seats[0].Prisoners.Select(held => $"{held.Kind} {held.Name} {held.Owner}").Single(),
                view.Seats[1].Prisoners.Count
            )
        );
    }

    [Fact]
    public void ViewOf_WhenARansomWaitsOnItsAnswer_ShowsItsPrisonersAndTheTimeLeft()
    {
        // Arrange
        Piece pawn = new(new PieceId(20), Chaturaji2027Pieces.Pawn, new SeatId(1));
        Piece horse = new(new PieceId(9), Chaturaji2027Pieces.Horse, new SeatId(0));
        GameState state = Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(1),
            Prisoners = [new Prisoner(pawn, new SeatId(0)), new Prisoner(horse, new SeatId(1))],
            Offer = new RansomOffer(new SeatId(0), new SeatId(1), [pawn.Id], [horse.Id]),
        };
        GameSnapshot snapshot = Snapshot(state) with { TimeLeft = TimeSpan.FromSeconds(12.5) };

        // Act
        GameViewDto view = GameViews.ViewOf(snapshot, Bots);

        // Assert
        Assert.Equal(
            ("0>1: 20 Pawn 1 for 9 Horse 0", false, 12.5),
            (
                $"{view.Offer!.From}>{view.Offer.To}: {Listed(view.Offer.Given)} for {Listed(view.Offer.Asked)}",
                view.MayOffer,
                view.SecondsLeft
            )
        );
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void ViewOf_WhenASeatHoldsAPieceOfItsOwnTeam_SaysWhetherItMayGoBackYet(int turnsSince, bool mayGoBack)
    {
        // Arrange - Black took Green's Pawn on turn 10
        Piece pawn = new(new PieceId(20), Chaturaji2027Pieces.Pawn, new SeatId(2));
        GameState state = Rules.CreateInitialState() with
        {
            TurnNumber = 10 + turnsSince,
            Prisoners = [new Prisoner(pawn, new SeatId(0))],
            TakenByOwnTeam = ImmutableDictionary<PieceId, int>.Empty.Add(pawn.Id, 10),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(mayGoBack, view.Seats[0].Prisoners[0].MayGoBack);
    }

    [Fact]
    public void ViewOf_WhenTheDecidingSeatHoldsPrisonersOnItsTurn_SaysItMayOffer()
    {
        // Arrange
        Piece pawn = new(new PieceId(20), Chaturaji2027Pieces.Pawn, new SeatId(1));
        GameState state = Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            Prisoners = [new Prisoner(pawn, new SeatId(0))],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal((true, null, null), (view.MayOffer, view.Offer, view.SecondsLeft));
    }

    [Fact]
    public void ViewOf_WhenAPieceMayBePromotedByItsOwnPromotion_LabelsEachPromotion()
    {
        // Arrange - a Grand Legions game, Black's Western Pawn on c6, its last row
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        Piece pawn = new(new PieceId(4), GrandLegionsPieces.WesternPawn, new SeatId(0));
        GameState state = grand.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(0),
            Position = Position.Empty.Place(new CellId(32), pawn),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(grand, state), Bots);

        // Assert
        Assert.Equal(
            "Promote the Pawn (Western) on c6 to a Queen (Western)",
            view.LegalActions.First(action => action.Kind == "promote-own").Label
        );
    }

    [Fact]
    public void ViewOf_WhenAGuardStandsInItsPalace_DrawsItThereWithItsThroneAndAnyOtherPieceAsItsKindIs()
    {
        // Arrange - a small Grand Legions game, six squares wide: Black's palace a1 to c3, its throne b2; Black's
        // Janggi Guard on a1, in it, and its Rook on e1, out of it
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        SeatId black = new(0);
        ImmutableList<CellId> palace = [.. ((int[])[0, 1, 2, 6, 7, 8, 12, 13, 14]).Select(cell => new CellId(cell))];
        GameState state = grand.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = black,
            Palaces = ImmutableDictionary<SeatId, ImmutableList<CellId>>.Empty.Add(black, palace),
            Thrones = ImmutableDictionary<SeatId, CellId>.Empty.Add(black, new CellId(7)),
            Position = Position.Empty
                .Place(new CellId(0), new Piece(new PieceId(4), GrandLegionsPieces.JanggiGuard, black))
                .Place(new CellId(4), new Piece(new PieceId(5), GrandLegionsPieces.Rook, black)),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(grand, state), Bots);

        // Assert - with no open board beside: its palace holds it (the user's report of 2026-11-19)
        MoveDiagramDto guard = view.Pieces.Single(piece => piece.Id == 4).Diagram!;
        Assert.Equal(
            (9, true, false, null),
            (
                guard.Palace.Count,
                guard.Throne is not null,
                guard.Elsewhere is not null,
                view.Pieces.Single(piece => piece.Id == 5).Diagram
            )
        );
    }

    [Fact]
    public void ViewOf_WhenTheGameWasDealtARiver_DrawsItAndTellsWhereItRuns()
    {
        // Arrange - a small Grand Legions game, dealt a north-south river through the kingdoms
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        GameState state = grand.CreateInitialState() with { Terrain = 1 };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(grand, state), Bots);

        // Assert
        Assert.Equal(
            (6, new LineDto("river", 2.5, -0.5, 2.5, 0.5), "A river runs north to south, through the kingdoms."),
            (view.Lines.Count, view.Lines[0], view.Terrain)
        );
    }

    [Fact]
    public void ViewOf_WhenAPawnMayBePromoted_LabelsEachPromotion()
    {
        // Arrange - Black's Pawn on c8, the far edge; Green's Elephant is held by Red
        Piece pawn = new(new PieceId(4), Chaturaji2027Pieces.Pawn, new SeatId(0));
        Piece elephant = new(new PieceId(18), Chaturaji2027Pieces.Elephant, new SeatId(2));
        GameState state = Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            Position = Rules.CreateInitialState().Position.Place(Rules.Topology.Cells[58], pawn),
            Prisoners = [new Prisoner(elephant, new SeatId(3))],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(
            ["Promote the Pawn on c8 to Green's Elephant, held by Red"],
            view.LegalActions.Where(action => action.Kind == "promote").Select(action => action.Label)
        );
    }

    [Fact]
    public void ViewOf_WhenAPawnMaySwapBackToBack_LabelsTheSwapButNoOtherMove()
    {
        // Arrange - Black's Pawn on d4 faces Green's on d5; Black's Pawn on a2 may take Yellow's on b3
        GameState start = Rules.CreateInitialState();
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            Position = start.Position
                .Place(Rules.Topology.Cells[27], new Piece(new PieceId(4), Chaturaji2027Pieces.Pawn, new SeatId(0)))
                .Place(Rules.Topology.Cells[35], new Piece(new PieceId(20), Chaturaji2027Pieces.Pawn, new SeatId(2)))
                .Place(Rules.Topology.Cells[17], new Piece(new PieceId(12), Chaturaji2027Pieces.Pawn, new SeatId(1))),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(
            ["Swap places with Green's Pawn"],
            view.LegalActions.Where(action => action is { Kind: "move", Label: not null })
                .Select(action => action.Label)
        );
        Assert.Contains(view.LegalActions, action => action.Kind == "move" && action.Arguments["to"] == "17");
    }

    [Fact]
    public void ViewOf_WhenOnlyItsRajaIsLeft_LabelsRetiring()
    {
        // Arrange - Black has only its Raja, on d1
        GameState start = Rules.CreateInitialState();
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            Position = new Position(
                start.Position.Occupants.RemoveRange(
                    start.Position.Occupants
                        .Where(occupant => occupant.Value.Owner == new SeatId(0))
                        .Where(occupant => occupant.Value.Kind != Chaturaji2027Pieces.Raja)
                        .Select(occupant => occupant.Key)
                )
            ),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(
            ["Retire from the game: taking your Raja will score no one"],
            view.LegalActions.Where(action => action.Kind == "retire").Select(action => action.Label)
        );
    }

    [Fact]
    public void ViewOf_WhenADieLetsNothingMove_SaysItIsNotUsable()
    {
        // Arrange - at the start, Black's Pawns may move, but its Elephant is hemmed in
        GameState state = Rules.CreateInitialState() with { RollOff = [], AwaitedDice = null, Dice = [5, 3] };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal([true, false], view.Dice.Select(die => die.IsUsable));
    }

    [Fact]
    public void ViewOf_WhenAPieceMayEscape_LabelsEachEscapeAndChoosesItByThePrisoner()
    {
        // Arrange - Black rolled two 5s; Yellow holds Black's Raja 3, whose square, d1, is free
        Piece raja = new(new PieceId(3), Chaturaji2027Pieces.Raja, new SeatId(0));
        GameState start = Rules.CreateInitialState();
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            Dice = [5, 5],
            Position = new Position(start.Position.Occupants.Remove(Rules.Thrones[new SeatId(0)])),
            Prisoners = [new Prisoner(raja, new SeatId(1))],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(
            [("Escape Black's Raja, held by Yellow, to d1", "Escape Black's Raja, held by Yellow")],
            view.LegalActions.Where(action => action.Kind == "escape").Select(action => (action.Label, action.Choice))
        );
    }

    [Fact]
    public void ViewOf_WhenALeaderMayFleeOrComeBack_LabelsEach()
    {
        // Arrange - Raja may flee; Black's Raja 3 stands on its far corner, h8, and Black rolled two 5s, while its
        // ally Green's Raja fled the board earlier
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { Fleers = [Chaturaji2027Pieces.Raja] }
        );
        Piece raja = new(new PieceId(3), Chaturaji2027Pieces.Raja, new SeatId(0));
        Piece fled = new(new PieceId(19), Chaturaji2027Pieces.Raja, new SeatId(2));
        GameState start = rules.CreateInitialState();
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            Dice = [5, 5],
            Position = Position.Empty.Place(new CellId(63), raja)
                .Place(new CellId(0), start.Position.PieceAt(new CellId(0))!),
            Fled = [fled],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(rules, state), Bots);

        // Assert
        Assert.Equal(
            [
                "Bring back Green's Raja, which fled the board, to e8",
                "Escape the board with Black's Raja, from h8: no one can take it until it comes back",
            ],
            view.LegalActions.Where(action => action.Kind is "flee" or "escape")
                .Select(action => action.Label)
                .Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public void ViewOf_WhenAMercenaryMayBeHiredOrPlaced_LabelsEachWithItsCostAndWhere()
    {
        // Arrange - Horses are mercenaries; Black holds Yellow's Horse 9 (3, so 4 to hire), with 10 points, and hired
        // Green's Horse 17, to place about its throne, d1
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { Mercenaries = [Chaturaji2027Pieces.Horse] }
        );
        GameState start = rules.CreateInitialState();
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            Edition = 2,
            Scores = start.Scores.SetItem(new SeatId(0), 10),
            Position = Position.Empty.Place(new CellId(3), start.Position.PieceAt(new CellId(3))!),
            Prisoners =
            [
                new Prisoner(new Piece(new PieceId(9), Chaturaji2027Pieces.Horse, new SeatId(1)), new SeatId(0)),
            ],
            Hired = [new Piece(new PieceId(17), Chaturaji2027Pieces.Horse, new SeatId(0))],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(rules, state), Bots);

        // Assert
        Assert.Equal(
            (
                "Hire Yellow's Horse, your prisoner, for 4 points: it becomes yours",
                ("Place your hired Horse, to c1", "Place your hired Horse")
            ),
            (
                view.LegalActions.Single(action => action.Kind == "hire").Label,
                view.LegalActions.Where(action => action.Kind == "deploy")
                    .Select(action => (action.Label, action.Choice))
                    .First()
            )
        );
    }

    [Fact]
    public void ViewOf_WhenTwoHiredPiecesOfAKindWaitToBePlaced_OffersEachAsAChoiceOfItsOwn()
    {
        // Arrange - the user's report ebc97b84 (2026-12-11): "I hired two dragon horses but didn't place either on the
        // board yet. I only see one waiting to be placed on the board"; Horses are mercenaries, and Black has hired
        // Horses 17 and 18, to place about its throne
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { Mercenaries = [Chaturaji2027Pieces.Horse] }
        );
        GameState start = rules.CreateInitialState();
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            Edition = 2,
            Position = Position.Empty.Place(new CellId(3), start.Position.PieceAt(new CellId(3))!),
            Hired =
            [
                new Piece(new PieceId(17), Chaturaji2027Pieces.Horse, new SeatId(0)),
                new Piece(new PieceId(18), Chaturaji2027Pieces.Horse, new SeatId(0)),
            ],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(rules, state), Bots);

        // Assert - each Horse its own choice, every place it may go under it
        Assert.Equal(
            [("17", "Place your hired Horse (1)"), ("18", "Place your hired Horse (2)")],
            view.LegalActions.Where(action => action.Kind == "deploy")
                .Select(action => (action.Arguments["piece"], action.Choice!))
                .Distinct()
                .Order()
        );
    }

    [Fact]
    public void ViewOf_WhenPiecesMayComeOntoTheBoard_SaysWhichPieceEachBrings()
    {
        // Arrange - Horses are mercenaries; Black holds Yellow's Horse 9 and has hired Green's Horse 17 (playtest
        // 2026-11-15, J1)
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { Mercenaries = [Chaturaji2027Pieces.Horse] }
        );
        GameState start = rules.CreateInitialState();
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            Edition = 2,
            Scores = start.Scores.SetItem(new SeatId(0), 10),
            Position = Position.Empty.Place(new CellId(3), start.Position.PieceAt(new CellId(3))!),
            Prisoners =
            [
                new Prisoner(new Piece(new PieceId(9), Chaturaji2027Pieces.Horse, new SeatId(1)), new SeatId(0)),
            ],
            Hired = [new Piece(new PieceId(17), Chaturaji2027Pieces.Horse, new SeatId(0))],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(rules, state), Bots);

        // Assert
        Assert.Equal(
            "deploy 17 Horse 0|hire 9 Horse 1",
            string.Join(
                '|',
                view.LegalActions.Where(action => action.Kind is "deploy" or "hire")
                    .DistinctBy(action => action.Kind)
                    .Select(action => $"{action.Kind} {action.Coming?.Id} {action.Coming?.Name} {action.Coming?.Owner}")
                    .Order(StringComparer.Ordinal)
            )
        );
    }

    [Fact]
    public void ViewOf_WhenAPieceFledMayComeBack_SaysWhichPieceItBrings()
    {
        // Arrange - Black's Raja 3 on h8; Black rolled two 5s, and its ally Green's Raja 19 fled the board
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { Fleers = [Chaturaji2027Pieces.Raja] }
        );
        GameState start = rules.CreateInitialState();
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            Dice = [5, 5],
            Position = Position.Empty
                .Place(new CellId(63), new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, new SeatId(0)))
                .Place(new CellId(0), start.Position.PieceAt(new CellId(0))!),
            Fled = [new Piece(new PieceId(19), Chaturaji2027Pieces.Raja, new SeatId(2))],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(rules, state), Bots);

        // Assert
        Assert.Equal(
            "19 Raja 2",
            view.LegalActions.First(action => action.Kind == "escape").Coming is { } piece
                ? $"{piece.Id} {piece.Name} {piece.Owner}"
                : null
        );
    }

    [Fact]
    public void ViewOf_WhenAPieceMayConvertAnEnemyWithoutMoving_LabelsItAtThatPiece()
    {
        // Arrange - Black's Horse, converting as the Witness does, on b2, and Yellow's Horse on a1, against the edge,
        // with no step out; Black rolled a Horse's 2 (the user, 2026-12-24, #759: "a moveless conversion requires the
        // player to use an action")
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Converters = [Chaturaji2027Pieces.Horse],
                ConverterReaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(Chaturaji2027Pieces.Horse, 1),
            }
        );
        SeatId black = new(0);
        GameState state = rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            Dice = [2],
            Position = Position.Empty
                .Place(new CellId(7), new Piece(new PieceId(1), Chaturaji2027Pieces.Raja, black))
                .Place(new CellId(63), new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, new SeatId(1)))
                .Place(new CellId(9), new Piece(new PieceId(3), Chaturaji2027Pieces.Horse, black))
                .Place(new CellId(0), new Piece(new PieceId(4), Chaturaji2027Pieces.Horse, new SeatId(1))),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(rules, state), Bots);

        // Assert
        ActionDto conversion = view.LegalActions.Single(action => action.Kind == "convert");
        Assert.Equal(
            ("9", "0", "Convert Yellow's Horse on a1 where it stands: no piece moves"),
            (conversion.Arguments["cell"], conversion.Arguments["target"], conversion.Label)
        );
    }

    [Fact]
    public void ViewOf_WhenAPieceMayCaptureAnEnemyInPlace_LabelsItAtThatPiece()
    {
        // Arrange - Black's Boats on c3, e3, c5 and e5 hem in Yellow's Horse on d4; Black rolled a Boat's 1; the Boat
        // captures in place, as the Checkers pieces do (the user's issue #742)
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Encirclements = [new Encirclement("Boat", [Chaturaji2027Pieces.Boat], EncirclementRing.Diagonal, 2)],
            }
        );
        SeatId black = new(0);
        GameState state = rules.CreateInitialState() with
        {
            Edition = 38,
            RollOff = [],
            AwaitedDice = null,
            Dice = [1],
            Position = HemmingBoats.Aggregate(
                Position.Empty
                    .Place(new CellId(7), new Piece(new PieceId(1), Chaturaji2027Pieces.Raja, black))
                    .Place(new CellId(63), new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, new SeatId(1)))
                    .Place(new CellId(27), new Piece(new PieceId(3), Chaturaji2027Pieces.Horse, new SeatId(1))),
                (position, cell) => position.Place(
                    new CellId(cell),
                    new Piece(new PieceId(10 + cell), Chaturaji2027Pieces.Boat, black)
                )
            ),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(rules, state), Bots);

        // Assert
        ImmutableList<ActionDto> captures = [.. view.LegalActions.Where(action => action.Kind == "capture")];
        Assert.Equal(
            (
                "18,20,34,36",
                "27",
                "Capture Yellow's Horse on d4, hemmed in: no piece moves"
            ),
            (
                string.Join(',', captures.Select(action => action.Arguments["cell"]).Order(StringComparer.Ordinal)),
                string.Join(',', captures.Select(action => action.Arguments["target"]).Distinct()),
                string.Join(',', captures.Select(action => action.Label).Distinct())
            )
        );
    }

    [Fact]
    public void ViewOf_WhenAnAllyMayTakeTheTurn_LabelsHandingItOver()
    {
        // Arrange - Black's Raja is gone, so Green, which has its own, may take Black's turn
        GameState start = Rules.CreateInitialState();
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            Position = new Position(start.Position.Occupants.Remove(Rules.Thrones[new SeatId(0)])),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(
            ["Let Green take over"],
            view.LegalActions.Where(action => action.Kind == "hand-over").Select(action => action.Label)
        );
    }

    [Fact]
    public void ViewOf_WhenEndingTheGameIsProposed_ShowsTheProposalAndLabelsTheAnswers()
    {
        // Arrange - Green proposes, giving up its turns, while Black decides
        GameState playing = Rules.CreateInitialState() with { RollOff = [], AwaitedDice = null };
        GameState state = Rules.Apply(playing, new ProposeEndAction(new SeatId(2), Resigns: true)).State;

        // Act
        GameViewDto before = GameViews.ViewOf(Snapshot(playing), Bots);
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal((null, "True,True,True,True"), (before.Proposal, Flags(before, seat => seat.MayProposeEnd)));
        Assert.Equal(
            (new EndProposalDto(2, true), "False,False,True,False", "False,False,False,False"),
            (view.Proposal, Flags(view, seat => seat.HasGivenUp), Flags(view, seat => seat.MayProposeEnd))
        );
        Assert.Equal(["Agree to end the game", "Keep playing"], view.LegalActions.Select(action => action.Label));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(3)]
    public void ViewOf_WhenOthersVoteOnWaitingForASeatAway_ShowsTheVoteAndTheTurnsItMissed(int? firstArrival)
    {
        // Arrange - Black missed a turn; Yellow and Red may vote, and Red would stop waiting
        GameState state = Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            Absence = Absence.None with { Missed = Absence.None.Missed.Add(new SeatId(0), 1) },
        };
        AwayVoting away = new(new SeatId(0), [new SeatId(1), new SeatId(3)], [new SeatId(3)], TimeSpan.Zero)
        {
            FirstArrival = firstArrival is { } seat ? new SeatId(seat) : null,
            UntilAnyoneReplaces = TimeSpan.FromSeconds(90),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state) with { Away = away }, Bots);

        // Assert
        Assert.Equal(
            (0, true, 1, firstArrival, 90d),
            (
                view.Away!.Seat,
                view.Away.IsOpen,
                view.Seats[0].TurnsMissed,
                view.Away.FirstArrival,
                view.Away.SecondsUntilAnyoneReplaces
            )
        );
        Assert.Equal([1, 3], view.Away.Voters);
        Assert.Equal([3], view.Away.Stopping);
    }

    [Fact]
    public void ViewOf_WhenASeatHasGivenUpItsTurns_SaysItMayRejoinButNotProposeAgain()
    {
        // Arrange - Green gave up its turns; no proposal waits
        GameState state = Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            Resigned = [new SeatId(2)],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(
            ("False,False,True,False", "True,True,False,True"),
            (Flags(view, seat => seat.MayRejoin), Flags(view, seat => seat.MayProposeEnd))
        );
    }

    [Fact]
    public void ViewOf_WhenASeatHasRetired_SaysSo()
    {
        // Arrange - Red retired
        GameState state = Rules.CreateInitialState() with { Retired = [new SeatId(3)] };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal("False,False,False,True", Flags(view, seat => seat.IsRetired));
    }

    [Fact]
    public void ViewOf_WhenAPromotionIsDue_SaysWhereAndLabelsPassingAsLater()
    {
        // Arrange - Black's Pawn has just come to c8
        Piece pawn = new(new PieceId(4), Chaturaji2027Pieces.Pawn, new SeatId(0));
        Piece elephant = new(new PieceId(18), Chaturaji2027Pieces.Elephant, new SeatId(2));
        GameState state = Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            Position = Rules.CreateInitialState().Position.Place(Rules.Topology.Cells[58], pawn),
            Prisoners = [new Prisoner(elephant, new SeatId(3))],
            PromotionDue = Rules.Topology.Cells[58],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(
            (58, "pass: Promote later"),
            (view.PromotionDue, $"{view.LegalActions[0].Kind}: {view.LegalActions[0].Label}")
        );
    }

    [Theory]
    [InlineData("enemy's Raja", 1)]
    [InlineData("ally's Raja", null)]
    [InlineData("enemy's Pawn", null)]
    [InlineData("empty", null)]
    [InlineData("acting for an ally", null)]
    [InlineData("acting for an ally whose throne is held", 1)]
    [InlineData("sharing the turn of the throne held", null)]
    [InlineData("held by a retired seat", null)]
    [InlineData("game over", null)]
    public void ViewOf_WhenALeaderSitsOnTheDecidingSeatsThrone_SaysWhoseIfAnEnemys(string why, int? expected)
    {
        // Arrange - Black to decide, with Yellow's (an enemy's) or Green's (an ally's) piece on its throne
        GameState start = Rules.CreateInitialState();
        CellId throne = Rules.Thrones[new SeatId(0)];
        CellId greens = Rules.Thrones[new SeatId(2)];
        Position position = why switch
        {
            "ally's Raja" => start.Position.Place(throne, Holder(Chaturaji2027Pieces.Raja, 2)),
            "acting for an ally whose throne is held" =>
                start.Position.Place(greens, Holder(Chaturaji2027Pieces.Raja, 1)),
            "enemy's Pawn" => start.Position.Place(throne, Holder(Chaturaji2027Pieces.Pawn, 1)),
            "empty" => new Position(start.Position.Occupants.Remove(throne)),
            _ => start.Position.Place(throne, Holder(Chaturaji2027Pieces.Raja, 1)),
        };
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = why switch
            {
                "game over" => null,
                "sharing the turn of the throne held" => new SeatId(1),
                _ => new SeatId(0),
            },
            ActingFor = why switch
            {
                "acting for an ally" or "acting for an ally whose throne is held" => new SeatId(2),
                "sharing the turn of the throne held" => new SeatId(0),
                _ => null,
            },
            Retired = why == "held by a retired seat" ? [new SeatId(1)] : [],
            Position = position,
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(expected, view.ThroneHeldBy);
    }

    [Fact]
    public void ViewOf_WhenAPieceGoingHomeWaitsOnWhereItGoes_SaysWhichAndOffersItsPlaces()
    {
        // Arrange - Black's Pawn 4 is going home from a ransom, Yellow to decide once it is placed
        Piece pawn = new(new PieceId(4), Chaturaji2027Pieces.Pawn, new SeatId(0));
        Prisoner going = new(pawn, new SeatId(1));
        GameState state = Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            Prisoners = [going],
            Returning = new ReturnsDue([going], new SeatId(1)),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(
            (new PrisonerDto(4, "pawn", "Pawn", 0), "place"),
            (view.Returning, view.LegalActions.Select(action => action.Kind).Distinct().Single())
        );
    }

    [Fact]
    public void ViewOf_WhenAPieceIsPartWayThroughAChainOfJumps_LabelsPassingAsStopping()
    {
        // Arrange - Black's Raja, on its throne, stands where a chain of jumps stopped
        GameState initial = Rules.CreateInitialState();
        SeatId black = new(0);
        GameState state = initial with
        {
            RollOff = [],
            AwaitedDice = null,
            Dice = [1],
            Jumping = initial.Position.Occupants
                .First(occupant => occupant.Value.Owner == black && occupant.Value.Kind == Chaturaji2027Pieces.Raja)
                .Key,
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal("pass: Stop jumping", $"{view.LegalActions.Single().Kind}: {view.LegalActions.Single().Label}");
    }

    [Fact]
    public void ViewOf_WhenATurnIsOverButItsSeatMayStillOffer_LabelsPassingAsDone()
    {
        // Arrange
        Piece pawn = new(new PieceId(20), Chaturaji2027Pieces.Pawn, new SeatId(1));
        GameState state = Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            IsRansomWindow = true,
            Prisoners = [new Prisoner(pawn, new SeatId(0))],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(state), Bots);

        // Assert
        Assert.Equal(
            ("pass: Done offering", true),
            ($"{view.LegalActions.Single().Kind}: {view.LegalActions.Single().Label}", view.IsTurnOver)
        );
    }

    [Fact]
    public void ViewOf_WhenSeatsArePlayedByBots_NamesThemAsTheyAreOffered()
    {
        // Arrange
        GameRecord record = new(
            new GameId("bots"),
            Rules.Id,
            [new BotSeat("midas"), new BotSeat("retired"), new OpenSeat(), new OpenSeat()],
            [],
            0
        );
        GameSnapshot snapshot = new(record, Rules, Rules.CreateInitialState(), [], []);

        // Act
        GameViewDto view = GameViews.ViewOf(snapshot, Bots);

        // Assert
        Assert.Equal("Midas|retired||", string.Join("|", view.Seats.Select(seat => seat.Bot)));
    }

    [Fact]
    public void ViewOf_WhenASeatIsPlayedByABotPaidForEachUse_SaysSo()
    {
        // Arrange
        ImmutableList<BotProfile> bots = [.. Bots, new("claude", "Claude", "Asks Claude.", UsesAi: true, IsPaid: true)];
        GameRecord record = new(
            new GameId("paid"),
            Rules.Id,
            [new BotSeat("midas"), new BotSeat("claude"), new OpenSeat(), new OpenSeat()],
            [],
            0
        );
        GameSnapshot snapshot = new(record, Rules, Rules.CreateInitialState(), [], []);

        // Act
        GameViewDto view = GameViews.ViewOf(snapshot, bots);

        // Assert
        Assert.Equal([false, true, false, false], view.Seats.Select(seat => seat.IsPaidBot));
    }

    [Fact]
    public void ViewOf_WhenPeopleHoldSeats_NamesThemAsToldAndAnyoneUntoldAGuest()
    {
        // Arrange
        HumanSeat ada = new("A");
        GameRecord record = new(
            new GameId("people"),
            Rules.Id,
            [ada, new HumanSeat("B"), new BotSeat("midas"), new OpenSeat()],
            [],
            0
        );
        GameSnapshot snapshot = new(record, Rules, Rules.CreateInitialState(), [], []);
        ImmutableDictionary<HumanSeat, string> names = ImmutableDictionary<HumanSeat, string>.Empty.Add(ada, "Ada");

        // Act
        (GameViewDto told, GameViewDto untold) =
            (GameViews.ViewOf(snapshot, Bots, names), GameViews.ViewOf(snapshot, Bots));

        // Assert
        Assert.Equal(
            ("Ada|guest||", "guest|guest||"),
            (
                string.Join("|", told.Seats.Select(seat => seat.Player)),
                string.Join("|", untold.Seats.Select(seat => seat.Player))
            )
        );
    }

    [Fact]
    public void ViewOf_WhenDrawingTheBoard_NamesEachCell()
    {
        // Arrange
        GameSnapshot snapshot = Snapshot(Rules.CreateInitialState());

        // Act
        GameViewDto view = GameViews.ViewOf(snapshot, Bots);

        // Assert
        Assert.Equal(("a1", "h8"), (view.Cells[0].Name, view.Cells[63].Name));
    }

    [Fact]
    public void ViewOf_WhenTheRulesMarkPiecesBySymbol_MarksEachOnTheBoardAndHeld()
    {
        // Arrange - a Grand Legions game, Black holding a Rook of Yellow's
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        Piece rook = new(new PieceId(500), GrandLegionsPieces.Rook, new SeatId(1));
        GameState state = grand.CreateInitialState() with { Prisoners = [new Prisoner(rook, new SeatId(0))] };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(grand, state), Bots);

        // Assert
        PieceDto leader = view.Pieces.First(piece => grand.IsLeader(new PieceKindId(piece.Kind)));
        Assert.Equal(
            (
                GrandLegionsPieces.Symbols[new PieceKindId(leader.Kind)],
                new PieceMarkDto("rook", "R") { Class = "heavy" }
            ),
            (leader.Mark?.Emblem, view.Seats[0].Prisoners.Single().Mark)
        );
    }

    [Fact]
    public void ViewOf_WhenAPieceMayAskToBeNaturalized_LabelsThePetitionThenShowsItAndLabelsTheAnswers()
    {
        // Arrange - a Grand Legions game, Black's Rook twenty turns in Green's kingdom, on its throne, Green's leader
        // moved off it to a free square
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        GameState start = grand.CreateInitialState();
        CellId throne = grand.Thrones[new SeatId(2)];
        CellId free = grand.Topology.Cells.First(cell => start.Position.PieceAt(cell) is null);
        Piece rook = new(new PieceId(500), GrandLegionsPieces.Rook, new SeatId(0));
        GameState state = start with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(0),
            Position = start.Position.Relocate(throne, free).Place(throne, rook),
            KingdomTenure = [new(rook.Id, GrandLegionsRules.NaturalizationTurns)],
        };
        GameState waiting = grand.Apply(state, new PetitionAction(new SeatId(0), throne)).State;

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(grand, state), Bots);
        GameViewDto asked = GameViews.ViewOf(Snapshot(grand, waiting), Bots);

        // Assert
        string at = grand.Topology.NameOf(throne);
        Assert.Equal(
            [$"Ask that your Rook (Western) on {at} become Green's: Green must agree"],
            view.LegalActions.Where(action => action.Kind == "petition").Select(action => action.Label)
        );
        Assert.Equal(
            (
                new PetitionDto(0, throne.Value, "Rook (Western)"),
                $"Welcome Black's Rook (Western) on {at} into your army|Refuse: Black's Rook (Western) stays Black's"
            ),
            (asked.Petition, string.Join('|', asked.LegalActions.Select(action => action.Label)))
        );
    }

    [Fact]
    public void ViewOf_WhenAPieceWouldDefect_ShowsItAndLabelsTheAnswers()
    {
        // Arrange - a Grand Legions game, Black's Rook long in Yellow's kingdom, on its throne, would defect to Yellow
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        GameState start = grand.CreateInitialState();
        CellId throne = grand.Thrones[new SeatId(1)];
        CellId free = grand.Topology.Cells.First(cell => start.Position.PieceAt(cell) is null);
        Piece rook = new(new PieceId(500), GrandLegionsPieces.Rook, new SeatId(0));
        GameState waiting = start with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(1),
            Position = start.Position.Relocate(throne, free).Place(throne, rook),
            Defection = new Defection(rook, throne, new SeatId(1), new SeatId(0), null),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(grand, waiting), Bots);

        // Assert
        string at = grand.Topology.NameOf(throne);
        Assert.Equal(
            (
                new DefectionDto(0, throne.Value, "Rook (Western)"),
                $"Take Black's Rook (Western) on {at} into your army|Turn it away: Black's Rook (Western) stays Black's"
            ),
            (view.Defection, string.Join('|', view.LegalActions.Select(action => action.Label)))
        );
    }

    [Fact]
    public void ViewOf_WhenAPieceIsHeld_TellsOfItsKindAmongTheOnesOnTheBoard()
    {
        // Arrange - a Grand Legions game, Black holding a Rook of Yellow's
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        Piece rook = new(new PieceId(500), GrandLegionsPieces.Rook, new SeatId(1));
        GameState state = grand.CreateInitialState() with { Prisoners = [new Prisoner(rook, new SeatId(0))] };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(grand, state), Bots);

        // Assert
        PieceKindDto told = view.Kinds.Single(kind => kind.Kind == "rook");
        Assert.Equal(
            ("Rook (Western)", grand.WorthOf(GrandLegionsPieces.Rook), "Heavy", "rook",
                "Any distance orthogonally, up to the first piece in the way", 1, 0),
            (told.Name, told.Value, told.Class, told.Mark?.Emblem, told.Moves.Single(), told.Captures.Count,
                told.Powers.Count)
        );
    }

    [Fact]
    public void ViewOf_WhenAKindHasAPromotionOfItsOwn_NamesWhatItMayBecome()
    {
        // Arrange - a Grand Legions game, Black holding a Western Pawn of Yellow's
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        Piece pawn = new(new PieceId(500), GrandLegionsPieces.WesternPawn, new SeatId(1));
        GameState state = grand.CreateInitialState() with { Prisoners = [new Prisoner(pawn, new SeatId(0))] };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(grand, state), Bots);

        // Assert
        PieceKindDto told = view.Kinds.Single(kind => kind.Kind == "western-pawn");
        Assert.Equal(
            ("Queen (Western), Rook (Western), Bishop (Western), Knight (Western)", true, "on the last row", 2, 2),
            (string.Join(", ", told.PromotesTo), told.IsPromotionPlayed, told.PromotesWhere, told.Powers.Count,
                told.SpecialPowers.Count)
        );
        Assert.Contains(view.Kinds, kind => kind.Kind == "queen");
    }

    [Fact]
    public void ViewOf_WhenPiecesMoveOneWayAndCaptureAnother_TellsEachKindsWaysApartInNameOrder()
    {
        // Arrange - nothing beyond Chaturaji 2027's own start

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(Rules.CreateInitialState()), Bots);

        // Assert
        PieceKindDto pawn = view.Kinds.Single(kind => kind.Kind == "pawn");
        Assert.Equal(
            ("Boat Elephant Horse Pawn Raja", "One cell straight forward", "One cell diagonally forward",
                (string?)null),
            (string.Join(" ", view.Kinds.Select(kind => kind.Name)), pawn.Moves.Single(), pawn.Captures.Single(),
                pawn.Class)
        );
    }

    [Fact]
    public void ViewOf_WhenSeatsFaceEachTheirOwnWay_SendsEachSeatsForward()
    {
        // Arrange - nothing beyond Chaturaji 2027's pinwheel, each army facing its own way

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(Rules.CreateInitialState()), Bots);

        // Assert
        Assert.Equal(
            (
                string.Join(
                    " ",
                    Rules.CreateInitialState().Seats.Select(seat => seat.Forward.First + "," + seat.Forward.Second)
                ),
                4
            ),
            (
                string.Join(" ", view.Seats.Select(seat => seat.Forward.X + "," + seat.Forward.Y)),
                view.Seats.Select(seat => seat.Forward).Distinct().Count()
            )
        );
    }

    [Fact]
    public void ViewOf_WhenTheRulesDrawAKind_SendsItsDiagram()
    {
        // Arrange - nothing beyond Chaturaji 2027's own start

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(Rules.CreateInitialState()), Bots);

        // Assert
        MoveDiagramDto diagram = view.Kinds.Single(kind => kind.Kind == "pawn").Diagram!;
        Assert.Equal(
            (9, "49", "48,50", 0),
            (diagram.Side, string.Join(",", diagram.Moves), string.Join(",", diagram.Captures), diagram.Screens.Count)
        );
    }

    [Fact]
    public void ViewOf_WhenASeatMayCallAFaceOffWhileAnotherDecides_OffersItToThatSeatAndSaysWhatItDoes()
    {
        // Arrange - a Grand Legions game: Black's Janggi General faces Yellow's Western King up a file, nothing
        // between, while Yellow decides; Black's Pawn plays on
        Chaturaji2027Rules grand = GrandLegionsRules.RulesOf(QuickGame.Small);
        CellId general = Cell(grand, 2, 0);
        CellId king = Cell(grand, 2, 5);
        GameState state = grand.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(1),
            Position = Position.Empty
                .Place(general, Holder(GrandLegionsPieces.JanggiGeneral, 0))
                .Place(king, new Piece(new PieceId(98), GrandLegionsPieces.WesternKing, new SeatId(1)))
                .Place(Cell(grand, 0, 0), new Piece(new PieceId(97), GrandLegionsPieces.WesternPawn, new SeatId(0))),
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(grand, state), Bots);

        // Assert
        ActionDto chance = view.Seats[0].Chances.Single();
        Assert.Equal(
            (
                FaceOffAction.Kind,
                $"Face-off: your General (Janggi) on {grand.Topology.NameOf(general)} and "
                    + $"{grand.NameOf(new SeatId(1))}'s King (Western) on {grand.Topology.NameOf(king)}, "
                    + "each taken by the other's side",
                0
            ),
            (chance.Kind, chance.Label, view.Seats[1].Chances.Count)
        );
    }

    [Fact]
    public void ViewOf_WhenASeatMayTakeInPassingWhileAnotherDecides_OffersItToThatSeatAndSaysWhatItTakes()
    {
        // Arrange - Chaturaji 2027 with Pawns that take in passing: Yellow's Elephant went from c6 to c3, past
        // Black's Pawn on d4, and Yellow decides on
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { StartRowPowers = [Chaturaji2027Pieces.Pawn] }
        );
        Piece elephant = new(new PieceId(98), Chaturaji2027Pieces.Elephant, new SeatId(1));
        CellId pawn = Cell(rules, 3, 3);
        CellId landed = Cell(rules, 2, 2);
        GameState state = rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = new SeatId(1),
            Position = Position.Empty
                .Place(pawn, Holder(Chaturaji2027Pieces.Pawn, 0))
                .Place(landed, elephant),
            Passages = [new Passage(elephant, Cell(rules, 2, 5), [Cell(rules, 2, 4), Cell(rules, 2, 3)], landed)],
        };

        // Act
        GameViewDto view = GameViews.ViewOf(Snapshot(rules, state), Bots);

        // Assert
        ActionDto chance = view.Seats[0].Chances.Single();
        Assert.Equal(
            (MoveAction.Kind, "En passant: your Pawn on d4 to c5, taking Yellow's Elephant on c3"),
            (chance.Kind, chance.Label)
        );
    }

    [Fact]
    public void ViewOf_WhenTheRulesDrawPiecesAsThemselves_MarksNone()
    {
        // Arrange
        Piece pawn = new(new PieceId(20), Chaturaji2027Pieces.Pawn, new SeatId(1));
        GameSnapshot snapshot = Snapshot(
            Rules.CreateInitialState() with { Prisoners = [new Prisoner(pawn, new SeatId(0))] }
        );

        // Act
        GameViewDto view = GameViews.ViewOf(snapshot, Bots);

        // Assert
        Assert.Equal(
            (false, null),
            (view.Pieces.Any(piece => piece.Mark is not null), view.Seats[0].Prisoners.Single().Mark)
        );
    }

    private static Piece Holder(PieceKindId kind, int owner) => new(new PieceId(99), kind, new SeatId(owner));

    /// <summary>The cell of a square board, counted from the bottom left.</summary>
    private static CellId Cell(Chaturaji2027Rules rules, int column, int row) =>
        new((row * (int)Math.Sqrt(rules.Topology.Cells.Count)) + column);

    private static string Flags(GameViewDto view, Func<SeatDto, bool> flag) =>
        string.Join(',', view.Seats.Select(flag));

    private static string Listed(ImmutableList<PrisonerDto> prisoners) =>
        string.Join(", ", prisoners.Select(prisoner => $"{prisoner.Id} {prisoner.Name} {prisoner.Owner}"));

    private static ActionDescriptor Pass(int seat) => new PassAction(new SeatId(seat)).Describe();

    private static GameSnapshot Snapshot(GameState state) => Snapshot(Rules, state);

    private static GameSnapshot Snapshot(Chaturaji2027Rules rules, GameState state)
    {
        GameRecord record = new(
            new GameId("g"),
            rules.Id,
            [new OpenSeat(), new OpenSeat(), new OpenSeat(), new OpenSeat()],
            [],
            0
        );
        return new GameSnapshot(record, rules, state, [], rules.LegalActions(state));
    }
}
