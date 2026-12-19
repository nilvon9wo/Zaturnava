using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>
/// The strategic positions of the bots' strategy plan (docs/bots/strategy-plan.md), played by Sage on Chaturaji
/// 2027's own board, without dice, so that every move is Sage's to choose.
/// </summary>
public sealed class StrategicPositionsTest
{
    private const int Side = 8;

    /// <summary>How many seeds a bot that chooses at random is tried with.</summary>
    private const int Tries = 20;

    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SeatId Red = new(3);

    /// <summary>The board of the user's report of 2026-12-01, #434, before Yellow rolled, and after.</summary>
    private static readonly (int Column, int Row, PieceKindId Kind, SeatId Owner)[] ElephantsAt434 =
    [
        (5, 7, Chaturaji2027Pieces.Elephant, Green), (7, 7, Chaturaji2027Pieces.Boat, Green),
        (0, 6, Chaturaji2027Pieces.Horse, Yellow), (1, 6, Chaturaji2027Pieces.Pawn, Yellow),
        (3, 6, Chaturaji2027Pieces.Pawn, Yellow), (4, 6, Chaturaji2027Pieces.Pawn, Green),
        (6, 6, Chaturaji2027Pieces.Pawn, Green), (0, 5, Chaturaji2027Pieces.Elephant, Yellow),
        (1, 5, Chaturaji2027Pieces.Pawn, Yellow), (2, 4, Chaturaji2027Pieces.Pawn, Yellow),
        (0, 3, Chaturaji2027Pieces.Boat, Yellow), (6, 3, Chaturaji2027Pieces.Pawn, Green),
        (7, 3, Chaturaji2027Pieces.Elephant, Red), (0, 2, Chaturaji2027Pieces.Pawn, Black),
        (6, 2, Chaturaji2027Pieces.Pawn, Red), (1, 1, Chaturaji2027Pieces.Pawn, Black),
        (2, 1, Chaturaji2027Pieces.Raja, Yellow), (3, 1, Chaturaji2027Pieces.Pawn, Black),
        (6, 1, Chaturaji2027Pieces.Pawn, Red), (1, 0, Chaturaji2027Pieces.Horse, Black),
        (5, 0, Chaturaji2027Pieces.Elephant, Black),
    ];

    /// <summary>
    /// Red's Pawns, far off in the h8 corner with three more there, keeping a position from being an endgame, so that
    /// a bot judges it by its ordinary look, not its endgame search.
    /// </summary>
    private static readonly (CellId Cell, Piece Piece)[] FarPawns =
    [
        (CellAt(5, 7), new Piece(new PieceId(13), Chaturaji2027Pieces.Pawn, Red)),
        (CellAt(5, 6), new Piece(new PieceId(14), Chaturaji2027Pieces.Pawn, Red)),
        (CellAt(6, 6), new Piece(new PieceId(15), Chaturaji2027Pieces.Pawn, Red)),
    ];

    private readonly Chaturaji2027Rules _rules = new();
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sage_WhenItsPawnIsHeldBackByAnAllysBackToBack_SwapsThemRatherThanShuffle()
    {
        // Arrange - Black's Pawn on d4 faces Green's, its ally's, on d5, neither able to step on; Black's Raja holds
        // Red's throne, which any move of it would give up; Yellow's six Pawns, far off in the a8 corner, keep the game
        // going, and keep it from being an endgame, so that Sage judges its own turn only
        CellId pawn = CellAt(3, 3);
        CellId ahead = CellAt(3, 4);
        GameState state = this.BlackDeciding(
            [
                (pawn, new Piece(new PieceId(1), Chaturaji2027Pieces.Pawn, Black)),
                (ahead, new Piece(new PieceId(2), Chaturaji2027Pieces.Pawn, Green)),
                (this._rules.Thrones[Red], new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Black)),
                .. new[] { (0, 7), (1, 7), (2, 7), (0, 6), (1, 6), (0, 5) }.Select((cell, index) => (
                    CellAt(cell.Item1, cell.Item2),
                    new Piece(new PieceId(10 + index), Chaturaji2027Pieces.Pawn, Yellow)
                )),
            ]
        );
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        GameAction action = await new SageBot(new Random(7)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new MoveAction(Black, pawn, ahead), action);
    }

    [Fact]
    public async Task Tactician_WhenItsBoatCouldStepIntoTheFileOfAnAllysPawnNearPromoting_KeepsOutOfIt()
    {
        // Arrange - the user's report of 2026-12-01, #451, as the board stood: Green, with dice 1 and 6, stepped its
        // Boat from f6 to d4, behind Black's Pawn on d5, three rows from becoming a Rook, and blocked the file the
        // Rook would have used; from d4 it would eye Yellow's Pawn on b6
        (int Column, int Row, PieceKindId Kind, SeatId Owner)[] board =
        [
            (6, 7, Chaturaji2027Pieces.Horse, Green), (4, 6, Chaturaji2027Pieces.Pawn, Green),
            (6, 6, Chaturaji2027Pieces.Pawn, Green), (1, 5, Chaturaji2027Pieces.Pawn, Yellow),
            (2, 5, Chaturaji2027Pieces.Boat, Yellow), (4, 5, Chaturaji2027Pieces.Pawn, Green),
            (5, 5, Chaturaji2027Pieces.Boat, Green), (7, 5, Chaturaji2027Pieces.Pawn, Green),
            (3, 4, Chaturaji2027Pieces.Pawn, Black), (7, 4, Chaturaji2027Pieces.Raja, Red),
            (1, 3, Chaturaji2027Pieces.Pawn, Black), (5, 3, Chaturaji2027Pieces.Pawn, Red),
            (5, 2, Chaturaji2027Pieces.Boat, Red), (6, 2, Chaturaji2027Pieces.Pawn, Red),
            (7, 2, Chaturaji2027Pieces.Elephant, Red), (1, 1, Chaturaji2027Pieces.Pawn, Black),
            (7, 1, Chaturaji2027Pieces.Horse, Red), (4, 0, Chaturaji2027Pieces.Elephant, Green),
        ];
        GameState state = this.Placed(Green, [1, 6], (10, 11, 6, 10), board);
        DecisionRequest request = new(this._rules, state, Green, this._rules.LegalActions(state));
        Assert.Contains(new MoveAction(Green, CellAt(5, 5), CellAt(3, 3)), request.LegalActions);

        // Act
        GameAction action = await new TacticianBot(new Random(7)).Decide(request, this._cancellation);

        // Assert - not onto the d-file
        Assert.False(action is MoveAction { From.Value: 45 } move && move.To.Value % Side == 3, action.ToString());
    }

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(TacticianBot.BotId)]
    [InlineData(AthenaBot.BotId)]
    [InlineData(PythiaBot.BotId)]
    public async Task Bot_WhenItCanTakeForCertainWhatARollWouldLikelyGiveIt_TakesItRatherThanRoll(string bot)
    {
        // Arrange - the user's report of 2026-12-01, #434, as the board stood, Yellow to roll or move, commanding Red's
        // army: Red's Pawn on g2 could take Black's Elephant on f1 for certain; rolling would let it most of the time,
        // with a second move besides, and was worth a little more on average (the user, 2026-12-03: "A bird in the
        // hand is usually better than a bird in the bush")
        GameState state = this.Placed(Yellow, [], (4, 9, 8, 11), ElephantsAt434);
        DecisionRequest request = new(this._rules, state, Yellow, this._rules.LegalActions(state));
        MoveAction capture = new(Yellow, CellAt(6, 1), CellAt(5, 0));
        Assert.Contains(capture, request.LegalActions);
        // Act
        GameAction action = await Strong(bot, 1).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(capture, action);
    }

    [Fact]
    public async Task Athena_WhenCommandingItsHumanAllysArmy_KeepsItsElephantOutOfAnEnemysReach()
    {
        // Arrange - the user's report of 2026-12-01, #434, as the board stood, Yellow having rolled 4 and 2,
        // commanding Red's army, the user's: Athena stepped Red's Elephant from h4 to h1, where Black's Elephant on f1
        // attacked it, and the user, moving Red before Black, had to move it away or lose it (2026-12-03: bots often
        // force their human ally into something terrible)
        GameState state = this.Placed(Yellow, [4, 2], (4, 9, 8, 11), ElephantsAt434);
        DecisionRequest request = new(this._rules, state, Yellow, this._rules.LegalActions(state));
        MoveAction forcing = new(Yellow, CellAt(7, 3), CellAt(7, 0));
        Assert.Contains(forcing, request.LegalActions);

        // Act
        GameAction action = await new AthenaBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(forcing, action);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Pythia_WhenItsElephantBlocksAnEnemyPawnNearPromoting_KeepsItThereOrTakesThePawn(int seed)
    {
        // Arrange - the user's report of 2026-12-01, #448, as the board stood, Yellow having rolled 5 and 3: Pythia's
        // Elephant on c6 stood in the way of Black's Pawn on c5, two steps from becoming a Rook; Pythia moved it to
        // c8, "to Mars", and the Pawn went on
        (int Column, int Row, PieceKindId Kind, SeatId Owner)[] board =
        [
            (5, 7, Chaturaji2027Pieces.Pawn, Yellow), (2, 5, Chaturaji2027Pieces.Elephant, Yellow),
            (5, 5, Chaturaji2027Pieces.Raja, Red), (1, 4, Chaturaji2027Pieces.Elephant, Red),
            (2, 4, Chaturaji2027Pieces.Pawn, Black), (5, 3, Chaturaji2027Pieces.Pawn, Red),
            (6, 3, Chaturaji2027Pieces.Pawn, Yellow), (3, 2, Chaturaji2027Pieces.Pawn, Black),
            (5, 2, Chaturaji2027Pieces.Pawn, Red), (6, 1, Chaturaji2027Pieces.Pawn, Red),
            (7, 1, Chaturaji2027Pieces.Horse, Red), (2, 0, Chaturaji2027Pieces.Elephant, Black),
            (3, 0, Chaturaji2027Pieces.Raja, Black), (6, 0, Chaturaji2027Pieces.Pawn, Red),
            (7, 0, Chaturaji2027Pieces.Boat, Red),
        ];
        GameState state = this.Placed(Yellow, [5, 3], (11, 14, 3, 11), board);
        DecisionRequest request = new(this._rules, state, Yellow, this._rules.LegalActions(state));
        Assert.Contains(new MoveAction(Yellow, CellAt(2, 5), CellAt(2, 7)), request.LegalActions);

        // Act
        GameAction action = await new PythiaBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert - the Elephant stays, or takes the Pawn
        Assert.False(action is MoveAction { From.Value: 42 } move && move.To != CellAt(2, 4), action.ToString());
    }

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(TacticianBot.BotId)]
    [InlineData(AthenaBot.BotId)]
    [InlineData(PythiaBot.BotId)]
    public async Task Strong_WhenAnEnemyElephantThreateningItsAllyCanBeTakenSafely_TakesIt(string bot)
    {
        // Arrange - the user, 2026-11-15 (X5): intelligent bots ignore safe captures of strong pieces, especially ones
        // threatening their allies, perhaps misreading which way Pawns take. Green's Pawn on e7 can take Yellow's
        // Elephant on f6, which threatens Black's Horse on f3; the enemy Pawns beside f6 face away from it
        (int Column, int Row, PieceKindId Kind, SeatId Owner)[] board =
        [
            (4, 7, Chaturaji2027Pieces.Raja, Green), (1, 7, Chaturaji2027Pieces.Horse, Green),
            (4, 6, Chaturaji2027Pieces.Pawn, Green), (5, 5, Chaturaji2027Pieces.Elephant, Yellow),
            (6, 4, Chaturaji2027Pieces.Pawn, Yellow), (0, 3, Chaturaji2027Pieces.Raja, Yellow),
            (4, 4, Chaturaji2027Pieces.Pawn, Red), (7, 1, Chaturaji2027Pieces.Raja, Red),
            (5, 2, Chaturaji2027Pieces.Horse, Black), (3, 1, Chaturaji2027Pieces.Pawn, Black),
            (3, 0, Chaturaji2027Pieces.Raja, Black),
        ];

        // Act
        MoveAction take = new(Green, CellAt(4, 6), CellAt(5, 5));
        ImmutableList<GameAction> actions = await this.TakenBy(bot, board, take);

        // Assert
        Assert.All(actions, action => Assert.Equal(take, action));
    }

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(TacticianBot.BotId)]
    [InlineData(AthenaBot.BotId)]
    [InlineData(PythiaBot.BotId)]
    public async Task Strong_WhenAnEnemyRajaCanBeTakenSafely_TakesItRatherThanGuardAPawn(string bot)
    {
        // Arrange - X5 again, for a leader: Green's Horse on d6 can take Yellow's Raja on c4, safe there, as Yellow's
        // Pawn on b4 and Red's on d4 face away; but Yellow's Elephant on a7 attacks Green's Pawn on g7, and only
        // Green's Raja stepping to f8 would guard it. Pythia, its network crediting 5 points taken less than its
        // wariness docked it for a Pawn left open, stepped the Raja
        (int Column, int Row, PieceKindId Kind, SeatId Owner)[] board =
        [
            (4, 7, Chaturaji2027Pieces.Raja, Green), (3, 5, Chaturaji2027Pieces.Horse, Green),
            (6, 6, Chaturaji2027Pieces.Pawn, Green), (2, 3, Chaturaji2027Pieces.Raja, Yellow),
            (1, 3, Chaturaji2027Pieces.Pawn, Yellow), (0, 6, Chaturaji2027Pieces.Elephant, Yellow),
            (3, 3, Chaturaji2027Pieces.Pawn, Red), (7, 1, Chaturaji2027Pieces.Raja, Red),
            (3, 1, Chaturaji2027Pieces.Pawn, Black), (3, 0, Chaturaji2027Pieces.Raja, Black),
        ];

        // Act
        MoveAction take = new(Green, CellAt(3, 5), CellAt(2, 3));
        ImmutableList<GameAction> actions = await this.TakenBy(bot, board, take);

        // Assert
        Assert.All(actions, action => Assert.Equal(take, action));
    }

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(TacticianBot.BotId)]
    [InlineData(AthenaBot.BotId)]
    [InlineData(PythiaBot.BotId)]
    public async Task Strong_WhenItsElephantCouldTakeAGuardedPawn_LeavesIt(string bot)
    {
        // Arrange - the user, 2026-11-15 (X6): "Intelligent bots should not sacrifice rooks to capture pawns!" Green's
        // Elephant on c8 could slide to c5 and take Yellow's Pawn there, which Yellow's Pawn on b4 guards
        (int Column, int Row, PieceKindId Kind, SeatId Owner)[] board =
        [
            (4, 7, Chaturaji2027Pieces.Raja, Green), (2, 7, Chaturaji2027Pieces.Elephant, Green),
            (6, 6, Chaturaji2027Pieces.Pawn, Green), (5, 6, Chaturaji2027Pieces.Pawn, Green),
            (2, 4, Chaturaji2027Pieces.Pawn, Yellow), (1, 3, Chaturaji2027Pieces.Pawn, Yellow),
            (0, 3, Chaturaji2027Pieces.Raja, Yellow), (7, 1, Chaturaji2027Pieces.Raja, Red),
            (6, 2, Chaturaji2027Pieces.Pawn, Red), (3, 0, Chaturaji2027Pieces.Raja, Black),
            (3, 1, Chaturaji2027Pieces.Pawn, Black),
        ];
        MoveAction given = new(Green, CellAt(2, 7), CellAt(2, 4));

        // Act
        ImmutableList<GameAction> actions = await this.TakenBy(bot, board, given);

        // Assert
        Assert.DoesNotContain(given, actions);
    }

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(TacticianBot.BotId)]
    [InlineData(AthenaBot.BotId)]
    [InlineData(PythiaBot.BotId)]
    public async Task Strong_WhenItsRajaBlocksAnAllysPawnAboutToPromote_StepsAside(string bot)
    {
        // Arrange - the user, 2026-11-15 (F1): "Green Raja does not move, leaving the pawn unable to promote or even
        // escape attackers". Green's Raja on d7 stands before Black's Pawn on d6, a step from promoting
        (int Column, int Row, PieceKindId Kind, SeatId Owner)[] board =
        [
            (3, 6, Chaturaji2027Pieces.Raja, Green), (6, 6, Chaturaji2027Pieces.Pawn, Green),
            (3, 5, Chaturaji2027Pieces.Pawn, Black), (3, 0, Chaturaji2027Pieces.Raja, Black),
            (0, 3, Chaturaji2027Pieces.Raja, Yellow), (1, 2, Chaturaji2027Pieces.Pawn, Yellow),
            (7, 1, Chaturaji2027Pieces.Raja, Red), (6, 1, Chaturaji2027Pieces.Pawn, Red),
        ];
        GameState state = this.Placed(Green, [], (10, 10, 10, 10), board);
        DecisionRequest request = new(this._rules, state, Green, this._rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> actions =
        [
            .. await Task.WhenAll(
                Enumerable.Range(1, 5).Select(seed => Strong(bot, seed).Decide(request, this._cancellation))
            ),
        ];

        // Assert - the Raja leaves d7
        Assert.True(
            actions.All(action => action is MoveAction { From.Value: 51 }),
            "Assert. " + string.Join(" | ", actions)
        );
    }

    /// <summary>
    /// What the bot of <paramref name="bot"/> does, Green to roll or move on <paramref name="board"/>, by each of five
    /// seeds, once <paramref name="take"/> is shown to be legal.
    /// </summary>
    private async Task<ImmutableList<GameAction>> TakenBy(
        string bot,
        (int Column, int Row, PieceKindId Kind, SeatId Owner)[] board,
        MoveAction take
    )
    {
        GameState state = this.Placed(Green, [], (10, 10, 10, 10), board);
        DecisionRequest request = new(this._rules, state, Green, this._rules.LegalActions(state));
        Assert.Contains(take, request.LegalActions);
        return
        [
            .. await Task.WhenAll(
                Enumerable.Range(1, 5).Select(seed => Strong(bot, seed).Decide(request, this._cancellation))
            ),
        ];
    }

    [Fact]
    public async Task Croesus_WhenItsBoatCouldStepWhereAPawnTakesItForNothing_NeverDoes()
    {
        // Arrange - the user's report of 2026-12-01, #446, as the board stood, Green to roll or move: Croesus stepped
        // its Boat from f6, guarded by its Pawn, to d4, where Yellow's Pawn on c5 took it, nothing guarding it; Yellow
        // had as much to take already, so the team was no more exposed by Croesus's count
        (int Column, int Row, PieceKindId Kind, SeatId Owner)[] board =
        [
            (0, 7, Chaturaji2027Pieces.Elephant, Yellow), (2, 7, Chaturaji2027Pieces.Pawn, Yellow),
            (6, 7, Chaturaji2027Pieces.Horse, Green), (4, 6, Chaturaji2027Pieces.Pawn, Green),
            (5, 6, Chaturaji2027Pieces.Pawn, Green), (6, 6, Chaturaji2027Pieces.Pawn, Green),
            (7, 6, Chaturaji2027Pieces.Elephant, Red), (1, 5, Chaturaji2027Pieces.Pawn, Yellow),
            (2, 5, Chaturaji2027Pieces.Horse, Yellow), (5, 5, Chaturaji2027Pieces.Boat, Green),
            (0, 4, Chaturaji2027Pieces.Boat, Black), (2, 4, Chaturaji2027Pieces.Pawn, Yellow),
            (1, 3, Chaturaji2027Pieces.Pawn, Black), (6, 3, Chaturaji2027Pieces.Pawn, Red),
            (0, 2, Chaturaji2027Pieces.Pawn, Black), (2, 2, Chaturaji2027Pieces.Horse, Black),
            (5, 2, Chaturaji2027Pieces.Pawn, Red), (2, 1, Chaturaji2027Pieces.Pawn, Black),
            (3, 1, Chaturaji2027Pieces.Pawn, Black), (6, 1, Chaturaji2027Pieces.Pawn, Red),
            (7, 1, Chaturaji2027Pieces.Horse, Red), (2, 0, Chaturaji2027Pieces.Elephant, Black),
            (3, 0, Chaturaji2027Pieces.Raja, Black), (6, 0, Chaturaji2027Pieces.Pawn, Red),
            (7, 0, Chaturaji2027Pieces.Boat, Red),
        ];
        GameState state = this.Placed(Green, [], (7, 5, 3, 5), board);
        DecisionRequest request = new(this._rules, state, Green, this._rules.LegalActions(state));
        MoveAction given = new(Green, CellAt(5, 5), CellAt(3, 3));
        Assert.Contains(given, request.LegalActions);

        // Act
        ImmutableList<GameAction> actions =
        [
            .. await Task.WhenAll(Enumerable.Range(1, Tries).Select(seed =>
                new CroesusBot(new Random(seed)).Decide(request, this._cancellation)
            )),
        ];

        // Assert
        Assert.DoesNotContain(given, actions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sage_WhenPromotingIntoAnAllysRajaOrItsOwnElephantAttackedOrNot_TakesTheElephantOnlyIfSafe(
        bool isAttacked
    )
    {
        // Arrange - plan step 2, "promotion with eyes open" (seen 2026-11-25: a Pawn promoted into a Raja under
        // attack, taken at once): Black's Pawn on d8, its far edge, may become Green's Raja or Black's own Elephant
        // (the Rook), both held by Red; Red's Elephant on h8 attacks d8 along the empty row; Black's Raja holds Red's
        // throne, and Yellow's Pawns, far off, keep it from being an endgame. A weapon before a leader given back (the
        // user's report 09f8c389, 2026-12-11, #634), the ally's army in the bot's regency meanwhile
        CellId pawn = CellAt(3, 7);
        Piece greenRaja = new(new PieceId(4), Chaturaji2027Pieces.Raja, Green);
        Piece blackRook = new(new PieceId(5), Chaturaji2027Pieces.Elephant, Black);
        GameState state = this.BlackDeciding(
            [
                (pawn, new Piece(new PieceId(1), Chaturaji2027Pieces.Pawn, Black)),
                (CellAt(7, isAttacked ? 7 : 6), new Piece(new PieceId(2), Chaturaji2027Pieces.Elephant, Red)),
                (this._rules.Thrones[Red], new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Black)),
                (CellAt(7, 1), new Piece(new PieceId(6), Chaturaji2027Pieces.Raja, Red)),
                .. new[] { (0, 2), (1, 2), (0, 1), (1, 1), (0, 0), (1, 0) }.Select((cell, index) => (
                    CellAt(cell.Item1, cell.Item2),
                    new Piece(new PieceId(10 + index), Chaturaji2027Pieces.Pawn, Yellow)
                )),
            ]
        ) with
        {
            Prisoners = [new Prisoner(greenRaja, Red), new Prisoner(blackRook, Red)],
        };
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        GameAction action = await new SageBot(new Random(7)).Decide(request, this._cancellation);

        // Assert - the Raja offered either way, never brought back; the Elephant promoted into when safe (Red's
        // Elephant on h7 attacks the seventh row, not d8)
        Assert.Equal(
            (true, false, !isAttacked),
            (
                request.LegalActions.Contains(new PromoteAction(Black, pawn, greenRaja.Id)),
                action == new PromoteAction(Black, pawn, greenRaja.Id),
                action == new PromoteAction(Black, pawn, blackRook.Id)
            )
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public async Task Sage_WhenAnAllyMovesBeforeTheEnemyAttackingTheCell_PromotesIntoTheAllysPieceNotItsOwn(int seed)
    {
        // Arrange - plan step 2, with step 1's turn order (Stated 2026-11-26: "it might be advantageous for black to
        // promote to green if it can rely on green attacking or defending something before black would get its next
        // move"): Black's Pawn on c8, its far edge, may become Green's Elephant or its own, both held by Red; Red's
        // Horse on b6 forks c8 and Black's Raja on d5. Promoting is not Black's move: it still has one, and must spend
        // it saving its Raja. Then Yellow, Green and Red move before Black does again: Black's own Elephant would wait
        // for Black's turn, and Red would take it first; Green's moves before Red, and gets away. The other Rajas on
        // their thrones; Yellow's Pawns, far off, keep it from being an endgame
        CellId pawn = CellAt(2, 7);
        Piece greenRook = new(new PieceId(4), Chaturaji2027Pieces.Elephant, Green);
        Piece blackRook = new(new PieceId(5), Chaturaji2027Pieces.Elephant, Black);
        GameState state = this.BlackDeciding(
            [
                (pawn, new Piece(new PieceId(1), Chaturaji2027Pieces.Pawn, Black)),
                (CellAt(1, 5), new Piece(new PieceId(2), Chaturaji2027Pieces.Horse, Red)),
                (CellAt(3, 4), new Piece(new PieceId(6), Chaturaji2027Pieces.Raja, Black)),
                .. new[] { Yellow, Green, Red }.Select((seat, index) => (
                    this._rules.Thrones[seat],
                    new Piece(new PieceId(7 + index), Chaturaji2027Pieces.Raja, seat)
                )),
                .. new[] { (0, 2), (1, 2), (0, 1), (1, 1), (0, 0), (1, 0) }.Select((cell, index) => (
                    CellAt(cell.Item1, cell.Item2),
                    new Piece(new PieceId(10 + index), Chaturaji2027Pieces.Pawn, Yellow)
                )),
            ]
        ) with
        {
            Prisoners = [new Prisoner(blackRook, Red), new Prisoner(greenRook, Red)],
        };
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        GameAction action = await new SageBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert - both offered; Green's chosen, whatever chance breaks ties
        Assert.Equal(
            (true, new PromoteAction(Black, pawn, greenRook.Id)),
            (request.LegalActions.Contains(new PromoteAction(Black, pawn, blackRook.Id)), action)
        );
    }

    [Fact]
    public async Task Sage_WhenItsOwnRookWouldWinWhereAnAllysRajaWouldTakeBackItsArmy_PromotesIntoTheRook()
    {
        // Arrange - plan step 2, the command a promotion brings (F2-F4, seen 2026-11-25: "into a Raja of another army
        // rather than the Rook that wins, losing control of an ally's pieces"): Black's Pawn on d8, its far edge, may
        // become Green's Raja or Black's own Elephant (the Rook), both held by Red. Green has no Raja, so Black
        // commands its Horse and Boat; Green's Raja back would take them back. Red's Raja on d5, down the empty file,
        // is the Rook's to take this very turn; Yellow's Raja on its throne
        CellId pawn = CellAt(3, 7);
        Piece greenRaja = new(new PieceId(4), Chaturaji2027Pieces.Raja, Green);
        Piece blackRook = new(new PieceId(5), Chaturaji2027Pieces.Elephant, Black);
        GameState state = this.BlackDeciding(
            (pawn, new Piece(new PieceId(1), Chaturaji2027Pieces.Pawn, Black)),
            (CellAt(3, 4), new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, Red)),
            (this._rules.Thrones[Black], new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Black)),
            (this._rules.Thrones[Yellow], new Piece(new PieceId(6), Chaturaji2027Pieces.Raja, Yellow)),
            (CellAt(6, 6), new Piece(new PieceId(7), Chaturaji2027Pieces.Horse, Green)),
            (CellAt(5, 5), new Piece(new PieceId(8), Chaturaji2027Pieces.Boat, Green)),
            (CellAt(0, 2), new Piece(new PieceId(9), Chaturaji2027Pieces.Pawn, Yellow))
        ) with
        {
            Prisoners = [new Prisoner(greenRaja, Red), new Prisoner(blackRook, Red)],
        };
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        GameAction action = await new SageBot(new Random(7)).Decide(request, this._cancellation);

        // Assert - both offered; the Rook chosen
        Assert.Equal(
            (true, new PromoteAction(Black, pawn, blackRook.Id)),
            (request.LegalActions.Contains(new PromoteAction(Black, pawn, greenRaja.Id)), action)
        );
    }

    [Fact]
    public async Task Sage_WhenTwoElephantsFaceALoneRaja_PlaysItToTheEndAndWins()
    {
        // Arrange - the endgame plan's test (docs/bots/strategy-plan.md, "Endgame tables"): Black's two Elephants (the
        // Rooks) and its Raja against Red's Raja alone in the middle, no one else on the board; Sage plays every side,
        // so the lone Raja flees as well as Sage can. Black ahead on points, so that Red's retiring would lose, not
        // save a draw (Playable: a lone Raja level on points retires for the draw)
        GameState state = this.BlackDeciding(
            (CellAt(0, 0), new Piece(new PieceId(1), Chaturaji2027Pieces.Elephant, Black)),
            (CellAt(7, 0), new Piece(new PieceId(2), Chaturaji2027Pieces.Elephant, Black)),
            (CellAt(4, 0), new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Black)),
            (CellAt(3, 4), new Piece(new PieceId(4), Chaturaji2027Pieces.Raja, Red))
        ) with
        {
            Scores = ImmutableDictionary<SeatId, int>.Empty.Add(Black, 5).Add(Yellow, 0).Add(Green, 0).Add(Red, 0),
        };
        // its endgame search ended by its budget alone, not the clock, so that it plays alike on any machine
        // (2026-11-26: on CI, the clock cut it short, every decision, and it played on for eight minutes and lost)
        SageBot sage = new(new Random(7)) { EndgameLimit = TimeSpan.FromMinutes(10) };

        // Act
        int decisions = 0;
        while (state.Outcome is null && decisions < MostEndgameDecisions)
        {
            SeatId seat = state.DecidingSeat!.Value;
            DecisionRequest request = new(this._rules, state, seat, this._rules.LegalActions(state));
            state = this._rules.Apply(state, await sage.Decide(request, this._cancellation)).State;
            decisions++;
        }

        // Assert
        Assert.Equal(
            (true, true),
            (state.Outcome is not null, state.Outcome?.Winners.Contains(Black) == true)
        );
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Exposure_WhenAnEnemyArmyIsCommandedByAnEnemyWhoMovesFirstOrNot_CountsWhatItCouldTake(
        bool hasYellowRaja,
        bool isLost
    )
    {
        // Arrange - plan step 1, whose move is next (seen 2026-11-25: a Yellow Rook, moved on Red's turn by Red's
        // Raja): Green has just moved, so Red moves next, then Black, then Yellow; Yellow's Elephant on c3 attacks
        // Black's on f3 along the empty row. While Yellow has its Raja, only Yellow moves its army, after Black, who
        // saves the Elephant first, if the dice let it move (the user's report of 2026-11-29, #431); without one, Red's
        // Raja commands Yellow's army too, and Red moves before Black
        CellId blackElephant = CellAt(5, 2);
        GameState state = this.Deciding(
            Green,
            [
                (CellAt(2, 2), new Piece(new PieceId(1), Chaturaji2027Pieces.Elephant, Yellow)),
                (blackElephant, new Piece(new PieceId(2), Chaturaji2027Pieces.Elephant, Black)),
                .. new[] { Black, Green, Red, Yellow }
                    .Where(seat => hasYellowRaja || seat != Yellow)
                    .Select((seat, index) => (
                        this._rules.Thrones[seat],
                        new Piece(new PieceId(10 + index), Chaturaji2027Pieces.Raja, seat)
                    )),
            ]
        );
        DecisionRequest request = new(this._rules, state, Green, this._rules.LegalActions(state));

        // Act
        int exposure = Careful.Exposure(request, state);

        // Assert
        int worth = this._rules.KeepingWorthOf(Chaturaji2027Pieces.Elephant);
        double unsaved = 1 - Math.Min(1, this._rules.MovesPerTurn(Chaturaji2027Pieces.Elephant));
        Assert.Equal(
            isLost ? worth : (int)Math.Round(worth * unsaved, MidpointRounding.AwayFromZero),
            exposure
        );
    }

    [Fact]
    public void Chances_WhenAnAllyAttacksAnEnemyPieceBeforeOrAfterItsArmyMoves_CountItTakenOrFled()
    {
        // Arrange - plan step 1, whose move is next: Green has just moved, so Red moves next, then Black, then Yellow;
        // Black's Horse on d2 attacks an Elephant on f3, free to flee, and unable to take the Horse back. Red's
        // Elephant flees on Red's turn, before Black's; Yellow's is taken on Black's, before Yellow's
        SageWeights chances = new(0, 0, 0, 0, 0, 0, 1);
        double ValueWith(SeatId owner)
        {
            GameState state = this.Deciding(
                Green,
                [
                    (CellAt(3, 1), new Piece(new PieceId(1), Chaturaji2027Pieces.Horse, Black)),
                    (CellAt(5, 2), new Piece(new PieceId(2), Chaturaji2027Pieces.Elephant, owner)),
                    .. new[] { Black, Green, Red, Yellow }.Select((seat, index) => (
                        this._rules.Thrones[seat],
                        new Piece(new PieceId(10 + index), Chaturaji2027Pieces.Raja, seat)
                    )),
                ]
            );
            return Appraisal.ValueOf(new(this._rules, state, Green, []), state, chances);
        }

        // Act
        double gained = ValueWith(Yellow) - ValueWith(Red);

        // Assert - taken, its whole worth; fled, only the turn it costs, a quarter of it
        Assert.Equal(0.75 * this._rules.WorthOf(Chaturaji2027Pieces.Elephant), gained, 6);
    }

    /// <summary>How many decisions, every seat's, the endgame test allows before calling it not converted.</summary>
    private const int MostEndgameDecisions = 120;

    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    public void Ending_WhenAFewPointsBehindInTheOpeningWithEveryPieceLeft_DoesNotProposeEndingIt(int behind)
    {
        // Arrange - a guard, after the user's games of 2026-11-27, in which Argus proposed its defeat within its first
        // turns: every army whole, its pieces boxed in, Yellow a few points ahead
        GameState initial = this._rules.CreateInitialState();
        GameState state = initial with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            TurnNumber = 6,
            Dice = [3, 5],
            Scores = initial.Scores.SetItem(Yellow, behind),
        };
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        GameAction? action = Ending.AnswerTo(request);

        // Assert
        Assert.Null(action);
    }

    /// <summary>
    /// The user's game 7c2b73f15a3946d59c13c61c7ed8d0bf of 2026-11-27, up to Sage's (Green's) second move on a 4 and a
    /// 6, each action as its kind, its actor, then its values or its cells from and to.
    /// </summary>
    private static readonly string[] SagesRook =
    [
        "dice 0 1", "dice 1 2", "dice 2 4", "dice 3 5", "move 3 31 38", "roll 0", "dice 0 3,6", "move 0 3 12",
        "move 0 2 6", "pass 0", "roll 1", "dice 1 4,6", "move 1 32 25", "move 1 40 8", "pass 1", "roll 2",
        "dice 2 1,5", "move 2 55 47", "move 2 63 45", "roll 3", "dice 3 5,1", "move 3 7 21", "move 3 38 45", "pass 3",
        "move 0 10 18", "pass 0", "roll 1", "dice 1 3,6", "move 1 8 0", "move 1 25 26", "pass 1", "move 2 62 45",
        "pass 2", "roll 3", "dice 3 4,3", "move 3 23 47", "move 3 47 45", "pass 3", "move 0 1 16", "pass 0", "roll 1",
        "dice 1 3,3", "move 1 0 6", "move 1 45 37", "pass 1", "roll 2", "dice 2 1,6", "move 2 60 51", "pass 2",
        "move 3 37 53", "pass 3", "move 0 16 26", "pass 0", "roll 1", "dice 1 6,6", "move 1 41 42", "move 1 42 51",
        "pass 1", "move 2 61 53", "pass 2", "roll 3", "dice 3 1,2", "move 3 21 35", "move 3 15 21", "pass 3", "roll 0",
        "dice 0 2,3", "move 0 26 20", "move 0 53 61", "pass 0", "roll 1", "dice 1 2,6", "pass 1", "roll 2",
        "dice 2 4,6", "move 2 54 46",
    ];

    [Theory]
    [InlineData(SageBot.BotId, 1)]
    [InlineData(SageBot.BotId, 2)]
    [InlineData(SageBot.BotId, 3)]
    [InlineData(TacticianBot.BotId, 1)]
    [InlineData(AthenaBot.BotId, 1)]
    public async Task Strong_WhenItsRookCouldTakeAHorseTwoPawnsGuard_LeavesIt(string bot, int seed)
    {
        // Arrange - the user's game: Green's Rook on 61 could take Red's Horse on 21, which Red's Pawns guard
        DecisionRequest request = this.GreenDeciding(SagesRook);

        // Act
        GameAction action = await Strong(bot, seed).Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(new MoveAction(Green, new CellId(61), new CellId(21)), action);
    }

    /// <summary>The bot of <paramref name="id"/>, one of those strong enough to be a partner, by its seed.</summary>
    /// <summary>Pythia counting escapes (<see cref="EscapeWaryPythia"/>), a challenger.</summary>
    private const string EscapeWaryPythiaId = "pythia-escape-wary";

    private static IBotPlaying Strong(string id, int seed) =>
        id switch
        {
            TacticianBot.BotId => new TacticianBot(new Random(seed)),
            AthenaBot.BotId => new AthenaBot(new Random(seed)),
            PythiaBot.BotId => new PythiaBot(new Random(seed)),
            EscapeWaryPythiaId => new PythiaBot(new Random(seed)) { Escapes = true },
            _ => new SageBot(new Random(seed)),
        };

    /// <summary>Green to decide, once the game has gone as <paramref name="actions"/> say.</summary>
    private DecisionRequest GreenDeciding(string[] actions)
    {
        GameState state = actions.Aggregate(
            this._rules.CreateInitialState(),
            (sofar, action) => this._rules.Apply(sofar, this._rules.Parse(Described(action))).State
        );
        return new DecisionRequest(this._rules, state, Green, this._rules.LegalActions(state));
    }

    /// <summary>
    /// The user's game dc3893b4ebbd4acfa9d2554461202d67 of 2026-11-27, up to Sage's (Green's) turn on a 2 and a 3; an
    /// escape as its kind, its actor, its home and its piece.
    /// </summary>
    private static readonly string[] SagesGuard =
    [
        "dice 0 5", "dice 1 3", "dice 2 2", "dice 3 1", "move 0 8 16", "roll 1", "dice 1 1,5", "move 1 49 50",
        "move 1 56 42", "move 2 60 51", "roll 3", "dice 3 4,4", "roll 0", "dice 0 3,2", "move 0 1 18", "move 0 2 1",
        "roll 1", "dice 1 1,4", "move 1 42 28", "roll 2", "dice 2 1,2", "move 2 62 47", "move 2 63 45", "roll 3",
        "dice 3 6,2", "move 3 31 38", "move 3 15 21", "move 0 18 28", "pass 0", "roll 1", "dice 1 3,3", "move 2 61 57",
        "pass 2", "roll 3", "dice 3 5,1", "move 3 38 47", "pass 3", "roll 0", "dice 0 5,6", "move 0 10 18",
        "move 0 3 10", "pass 0", "roll 1", "dice 1 6,6", "move 1 41 42", "move 1 42 51", "pass 1", "move 2 54 47",
        "pass 2", "roll 3", "dice 3 5,4", "move 3 14 13", "pass 3", "roll 0", "dice 0 4,3", "move 0 57 41",
        "move 0 41 40", "pass 0", "move 1 32 40", "pass 1", "roll 2", "dice 2 4,4", "escape 2 61 18", "pass 2",
        "move 3 21 4", "pass 3", "move 0 10 17", "pass 0", "roll 1", "dice 1 3,5", "move 1 23 47", "move 1 22 21",
        "pass 1", "roll 2", "dice 2 2,3",
    ];

    [Theory]
    [InlineData(SageBot.BotId, 1)]
    [InlineData(SageBot.BotId, 2)]
    [InlineData(SageBot.BotId, 3)]
    [InlineData(TacticianBot.BotId, 1)]
    [InlineData(AthenaBot.BotId, 1)]
    public async Task Strong_WhenItsRookGuardsAPawnOfALine_DoesNotLeaveItOnlyToThreatenABlockedPawn(
        string bot,
        int seed
    )
    {
        // Arrange - the user's game: Green's Rook on 61 guards its Pawn on 53, while Red's Rook on 47 attacks its
        // Pawn on 55, unguarded, and its Boat on 45; Sage moved the Rook to 59, beside Yellow's Pawn on 50, to
        // threaten a Pawn that could not move, and Red, on two Rook dice, took the Boat and the Pawn on 53
        DecisionRequest request = this.GreenDeciding(SagesGuard);

        // Act
        GameAction action = await Strong(bot, seed).Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(new MoveAction(Green, new CellId(61), new CellId(59)), action);
    }

    private static ActionDescriptor Described(string action)
    {
        string[] words = action.Split(' ');
        ImmutableSortedDictionary<string, string> arguments = ImmutableSortedDictionary<string, string>.Empty
            .Add(ActionDescriptor.ActorArgument, words[1]);
        return new ActionDescriptor(
            words[0],
            (words[0], words.Length) switch
            {
                (_, 3) => arguments.Add("values", words[2]),
                ("escape", 4) => arguments.Add("home", words[2]).Add("piece", words[3]),
                (_, 4) => arguments.Add("from", words[2]).Add("to", words[3]),
                _ => arguments,
            }
        );
    }

    [Theory]
    [InlineData(15, true, true)]
    [InlineData(16, true, false)]
    [InlineData(15, false, false)]
    public async Task Tactician_WhenRetiringItsLoneRajaWouldSaveADraw_RetiresAndElsePlaysOn(
        int yellow,
        bool isOutnumbered,
        bool retires
    )
    {
        // Arrange - the user's report of 2026-11-27 (game 078a448e, action 206): Black's Raja retired on Yellow's
        // throne with the scores level (Black 23 and Green 5, against Yellow 15 and Red 13); Green, Tactician, left
        // with its Raja alone against Yellow's and Red's Rajas, Elephants and Red's Horse, played on until Yellow
        // pulled ahead, and lost. Retiring then ends the game in a draw; a point behind, it would lose it; against
        // Yellow's Raja alone, no stronger on the board, it plays on for the win
        (CellId, Piece)[] enemies = isOutnumbered
            ?
            [
                (CellAt(3, 0), new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Yellow)),
                (CellAt(1, 4), new Piece(new PieceId(4), Chaturaji2027Pieces.Elephant, Yellow)),
                (CellAt(6, 2), new Piece(new PieceId(5), Chaturaji2027Pieces.Raja, Red)),
                (CellAt(0, 6), new Piece(new PieceId(6), Chaturaji2027Pieces.Elephant, Red)),
                (CellAt(6, 3), new Piece(new PieceId(7), Chaturaji2027Pieces.Horse, Red)),
            ]
            : [(CellAt(3, 0), new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Yellow))];
        GameState state = this.Deciding(
            Green,
            [
                (this._rules.Thrones[Yellow], new Piece(new PieceId(1), Chaturaji2027Pieces.Raja, Black)),
                (CellAt(6, 6), new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, Green)),
                .. enemies,
            ]
        ) with
        {
            Retired = [Black],
            Scores = ImmutableDictionary<SeatId, int>.Empty
                .Add(Black, 23)
                .Add(Yellow, yellow)
                .Add(Green, 5)
                .Add(Red, 13),
        };
        DecisionRequest request = new(this._rules, state, Green, this._rules.LegalActions(state));

        // Act
        GameAction action = await new TacticianBot(new Random(7)).Decide(request, this._cancellation);

        // Assert - offered either way
        Assert.Equal(
            (true, retires),
            (request.LegalActions.Contains(new RetireAction(Green)), action == new RetireAction(Green))
        );
    }

    [Fact]
    public async Task Sage_WhenTheEnemyLeaderWhoseThroneItHoldsComesNear_DoesNotLeaveItThere()
    {
        // Arrange - the user's game 078a448e (2026-11-28): Black's Raja on Yellow's throne, a5, commands Yellow's army
        // on its own turn (rules.md §6.1a); Yellow's Raja on b4, a step away, would retake the throne on Yellow's turn,
        // next, taking Black's Raja. "The yellow raja needed to be actively moved away from its throne": not left, nor
        // taken by Black's Elephant on f4, as taken it might escape back onto the throne. Red's and Green's Rajas on
        // their thrones; Yellow's Pawns, far off, keep it from being an endgame
        CellId raja = CellAt(1, 3);
        GameState state = this.BlackDeciding(
            (CellAt(5, 3), new Piece(new PieceId(1), Chaturaji2027Pieces.Elephant, Black)),
            (raja, new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, Yellow)),
            (this._rules.Thrones[Yellow], new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Black)),
            (this._rules.Thrones[Red], new Piece(new PieceId(4), Chaturaji2027Pieces.Raja, Red)),
            (this._rules.Thrones[Green], new Piece(new PieceId(5), Chaturaji2027Pieces.Raja, Green)),
            (CellAt(7, 7), new Piece(new PieceId(10), Chaturaji2027Pieces.Pawn, Yellow)),
            (CellAt(6, 7), new Piece(new PieceId(11), Chaturaji2027Pieces.Pawn, Yellow)),
            (CellAt(7, 6), new Piece(new PieceId(12), Chaturaji2027Pieces.Pawn, Yellow)),
            (CellAt(6, 6), new Piece(new PieceId(13), Chaturaji2027Pieces.Pawn, Yellow)),
            (CellAt(5, 7), new Piece(new PieceId(14), Chaturaji2027Pieces.Pawn, Yellow)),
            (CellAt(5, 6), new Piece(new PieceId(15), Chaturaji2027Pieces.Pawn, Yellow))
        );
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        GameAction action = await new SageBot(new Random(7)).Decide(request, this._cancellation);

        // Assert - Yellow's Raja out of reach of its throne. Sage takes it, for now, where the user would move it away
        // and keep it (strategy-plan, "A throne is worth what it controls")
        GameState after = this._rules.ApplyLegal(state, action).State;
        Assert.False(this.ReachesThrone(after, Yellow), $"{action} left {raja} by the throne");
    }

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(TacticianBot.BotId)]
    [InlineData(AthenaBot.BotId)]
    [InlineData(PythiaBot.BotId)]
    public async Task Strong_WhenItsRajaCouldTakeAnEnemyThroneAloneAndBeTakenThere_DoesNotGo(string bot)
    {
        // Arrange - the user, 2026-12-18: "Marching to the throne without backup makes little sense. Aside from the
        // fact it usually fails, if it succeeded, the points granted for stepping on a throne are not worth the cost of
        // the raja. And no other piece is clearing the area or offering a defense, the raja is lucky to last a round on
        // the throne." Black's Raja on b6, a step from Yellow's empty throne, a5, which Yellow's Elephant on a1 sweeps,
        // nothing of Black's guarding it; Black's own Elephant on f2 may take Yellow's Pawn on f6, unguarded
        Piece raja = new(new PieceId(1), Chaturaji2027Pieces.Raja, Black);
        GameState state = this.BlackDeciding(
        [
            (CellAt(1, 5), raja),
            (CellAt(5, 1), new Piece(new PieceId(2), Chaturaji2027Pieces.Elephant, Black)),
            (CellAt(0, 0), new Piece(new PieceId(3), Chaturaji2027Pieces.Elephant, Yellow)),
            (CellAt(5, 5), new Piece(new PieceId(4), Chaturaji2027Pieces.Pawn, Yellow)),
            (CellAt(4, 7), new Piece(new PieceId(5), Chaturaji2027Pieces.Raja, Yellow)),
            (this._rules.Thrones[Red], new Piece(new PieceId(6), Chaturaji2027Pieces.Raja, Red)),
            (this._rules.Thrones[Green], new Piece(new PieceId(7), Chaturaji2027Pieces.Raja, Green)),
            (CellAt(7, 7), new Piece(new PieceId(10), Chaturaji2027Pieces.Pawn, Red)),
            (CellAt(6, 7), new Piece(new PieceId(11), Chaturaji2027Pieces.Pawn, Red)),
            (CellAt(7, 6), new Piece(new PieceId(12), Chaturaji2027Pieces.Pawn, Red)),
            .. FarPawns,
        ]);
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> actions =
        [
            .. await Task.WhenAll(
                Enumerable.Range(1, 5).Select(seed => Strong(bot, seed).Decide(request, this._cancellation))
            ),
        ];

        // Assert - the Raja not onto the throne
        Assert.True(
            actions.All(action =>
                this._rules.ApplyLegal(state, action).State.Position.PieceAt(this._rules.Thrones[Yellow]) != raja
            ),
            "Assert. " + string.Join(" | ", actions)
        );
    }

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(AthenaBot.BotId)] // Tactician and Pythia not yet: docs/backlog.md, "Seated Rajas"
    public async Task Strong_WhenItsRajaOnAnEnemyThroneIsAttackedThoughGuarded_LeavesItAttackedByNothing(string bot)
    {
        // Arrange - the user, 2026-12-18: "protecting a raja on the throne really means being able to prevent pieces
        // from attacking the throne to begin with. An intelligent bot should generally sacrafice pieces to get an enemy
        // king off its throne, so just being able to take back is not an effective guard". Black's Raja holds Yellow's
        // throne, a5, commanding Yellow's army; Red's Elephant on a1, which Black does not command, attacks it up the
        // open file; Black's Elephant on b5 could only take back
        Piece raja = new(new PieceId(1), Chaturaji2027Pieces.Raja, Black);
        CellId throne = this._rules.Thrones[Yellow];
        GameState state = this.BlackDeciding(
        [
            (throne, raja),
            (CellAt(1, 4), new Piece(new PieceId(2), Chaturaji2027Pieces.Elephant, Black)),
            (CellAt(0, 0), new Piece(new PieceId(3), Chaturaji2027Pieces.Elephant, Red)),
            (CellAt(4, 7), new Piece(new PieceId(5), Chaturaji2027Pieces.Raja, Yellow)),
            (this._rules.Thrones[Red], new Piece(new PieceId(6), Chaturaji2027Pieces.Raja, Red)),
            (this._rules.Thrones[Green], new Piece(new PieceId(7), Chaturaji2027Pieces.Raja, Green)),
            (CellAt(7, 7), new Piece(new PieceId(10), Chaturaji2027Pieces.Pawn, Red)),
            (CellAt(6, 7), new Piece(new PieceId(11), Chaturaji2027Pieces.Pawn, Red)),
            (CellAt(7, 6), new Piece(new PieceId(12), Chaturaji2027Pieces.Pawn, Red)),
            .. FarPawns,
        ]);
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> actions =
        [
            .. await Task.WhenAll(
                Enumerable.Range(1, 5).Select(seed => Strong(bot, seed).Decide(request, this._cancellation))
            ),
        ];

        // Assert - off the throne, or the throne attacked by no enemy (the file blocked, or the Elephant taken)
        Assert.True(
            actions.All(action =>
            {
                GameState after = this._rules.ApplyLegal(state, action).State;
                return after.Position.PieceAt(throne) != raja
                    || !after.Seats.Where(seat => !after.Teams.AreAllied(seat.Id, Black))
                        .Any(seat => this._rules.AttacksOf(after, seat.Id).Any(attack => attack.Target == throne));
            }),
            "Assert. " + string.Join(" | ", actions)
        );
    }

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(TacticianBot.BotId)]
    [InlineData(AthenaBot.BotId)] // Pythia not yet: docs/backlog.md, "Seated Rajas"
    public async Task Strong_WhenAnEnemyRookCouldTurnOntoItsRajasEnemyThroneInOneLuckyTurn_LeavesItSafe(string bot) =>
        await this.LeavesTheThroneSafe(bot, Red);

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(AthenaBot.BotId)] // Tactician and Pythia not yet: docs/backlog.md, "Seated Rajas"
    public async Task Strong_WhenTheThronesOwnRookCouldTurnOntoItsRajaInOneLuckyTurn_LeavesItSafe(string bot) =>
        // the user, 2026-12-18: "black only has partial control... depending upon particulars, black may not be able to
        // completely prevent the attack, particularly if doubles are rolled or if there are multiple attack vectors":
        // Black may move Yellow's Elephant on its own turn, but Yellow moves it again on its own
        await this.LeavesTheThroneSafe(bot, Yellow);

    /// <summary>
    /// Black's Raja on Yellow's throne, a5, and <paramref name="owner"/>'s Elephant on b1, attacking nothing there but
    /// able to slide to a1 and then up the open file onto it in one turn of two moves: played with dice, Black yet to
    /// roll or move, every seed of <paramref name="bot"/> moves the Raja off, or rolls to (none stands pat).
    /// </summary>
    private async Task LeavesTheThroneSafe(string bot, SeatId owner)
    {
        // Arrange - the user, 2026-12-18: "A rook may not need a completely open lane since with a lucky roll it can
        // turn once"; two moves of one turn on its owner's dice, so played with dice
        Piece raja = new(new PieceId(1), Chaturaji2027Pieces.Raja, Black);
        CellId throne = this._rules.Thrones[Yellow];
        (CellId Cell, Piece Piece)[] pieces =
        [
            (throne, raja),
            (CellAt(1, 0), new Piece(new PieceId(3), Chaturaji2027Pieces.Elephant, owner)),
            (CellAt(4, 7), new Piece(new PieceId(5), Chaturaji2027Pieces.Raja, Yellow)),
            (this._rules.Thrones[Red], new Piece(new PieceId(6), Chaturaji2027Pieces.Raja, Red)),
            (this._rules.Thrones[Green], new Piece(new PieceId(7), Chaturaji2027Pieces.Raja, Green)),
            (CellAt(7, 7), new Piece(new PieceId(10), Chaturaji2027Pieces.Pawn, Red)),
            (CellAt(6, 7), new Piece(new PieceId(11), Chaturaji2027Pieces.Pawn, Red)),
            (CellAt(7, 6), new Piece(new PieceId(12), Chaturaji2027Pieces.Pawn, Red)),
            .. FarPawns,
        ];
        GameState state = this._rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Dice = [],
            Position = pieces.Aggregate(Position.Empty, (board, placed) => board.Place(placed.Cell, placed.Piece)),
        };
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> actions =
        [
            .. await Task.WhenAll(
                Enumerable.Range(1, 5).Select(seed => Strong(bot, seed).Decide(request, this._cancellation))
            ),
        ];

        // Assert - the Raja off the throne, or rolling to move it (not standing pat)
        Assert.True(
            actions.All(action => action is RollAction
                || this._rules.ApplyLegal(state, action).State.Position.PieceAt(throne) != raja
            ),
            "Assert. " + string.Join(" | ", actions)
        );
    }

    [Theory]
    [InlineData(SageBot.BotId)]
    [InlineData(TacticianBot.BotId)]
    [InlineData(AthenaBot.BotId)] // Pythia not yet: docs/backlog.md, "Seated Rajas"
    [InlineData(EscapeWaryPythiaId)]
    public async Task Strong_WhenItsRajaHoldsAThroneOfNothingWhoseRajaMayEscape_DoesNotStayOnIt(string bot)
    {
        // Arrange - the user, 2026-12-19: "each role is an independent event with equal probability of making that
        // 1-in-18 chance even immediately after the raja took the throne. The only advantage to sitting on the throne
        // after taking it is to control pieces -- but that is no advantage if there are no pieces to control... it
        // might be a good idea to get off the throne". Black's Raja on Yellow's throne, a5; Yellow has nothing on the
        // board, its Raja Black's prisoner, free to escape onto the throne on 5-5 or 6-6; played with dice, Black yet
        // to roll or move, with nothing else to do
        Piece raja = new(new PieceId(1), Chaturaji2027Pieces.Raja, Black);
        CellId throne = this._rules.Thrones[Yellow];
        GameState state = this.DecidingWithDice(
            Black,
            [
                (throne, raja),
                (this._rules.Thrones[Red], new Piece(new PieceId(6), Chaturaji2027Pieces.Raja, Red)),
                (this._rules.Thrones[Green], new Piece(new PieceId(7), Chaturaji2027Pieces.Raja, Green)),
                (CellAt(7, 7), new Piece(new PieceId(10), Chaturaji2027Pieces.Pawn, Red)),
                (CellAt(6, 7), new Piece(new PieceId(11), Chaturaji2027Pieces.Pawn, Red)),
                (CellAt(7, 6), new Piece(new PieceId(12), Chaturaji2027Pieces.Pawn, Red)),
                .. FarPawns,
            ]
        ) with
        {
            Prisoners = [new Prisoner(new Piece(new PieceId(5), Chaturaji2027Pieces.Raja, Yellow), Black)],
        };
        DecisionRequest request = new(this._rules, state, Black, this._rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> actions =
        [
            .. await Task.WhenAll(
                Enumerable.Range(1, 5).Select(seed => Strong(bot, seed).Decide(request, this._cancellation))
            ),
        ];

        // Assert - the Raja off the throne, or rolling to move it (not standing pat)
        Assert.True(
            actions.All(action => action is RollAction
                || this._rules.ApplyLegal(state, action).State.Position.PieceAt(throne) != raja
            ),
            "Assert. " + string.Join(" | ", actions)
        );
    }

    /// <summary>Whether the seat's Raja is on the board a king's step from its throne.</summary>
    private bool ReachesThrone(GameState state, SeatId seat)
    {
        int throne = this._rules.Thrones[seat].Value;
        return state.Position.Occupants.Any(placed => placed.Value.Owner == seat
            && placed.Value.Kind == Chaturaji2027Pieces.Raja
            && Math.Abs((placed.Key.Value % Side) - (throne % Side)) <= 1
            && Math.Abs((placed.Key.Value / Side) - (throne / Side)) <= 1
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sage_WhenAnAllyHoldsTheThroneAnEnemyLeaderWouldEscapeTo_LeavesThatLeaderOnTheBoard(bool isHeld)
    {
        // Arrange - the user's game 078a448e (2026-11-28): Black's Raja on Yellow's throne, a5, Yellow's Raja on the
        // board; "If it was captured and then escaped, it would escape to the throne, capturing my raja". Green's
        // Elephant on b5 may take Yellow's Raja on f5: it leaves it, with Black on the throne; with Black's Raja at
        // home, nothing is at risk, and it takes it. Yellow's Pawns, far off, keep it from being an endgame. Played
        // with dice, Green yet to roll or move: without them no prisoner escapes, and taking it costs nothing
        bool takes = !isHeld;
        CellId elephant = CellAt(1, 4);
        CellId raja = CellAt(5, 4);
        GameState state = this.DecidingWithDice(
            Green,
            [
                (elephant, new Piece(new PieceId(1), Chaturaji2027Pieces.Elephant, Green)),
                (raja, new Piece(new PieceId(2), Chaturaji2027Pieces.Raja, Yellow)),
                (
                    this._rules.Thrones[isHeld ? Yellow : Black],
                    new Piece(new PieceId(3), Chaturaji2027Pieces.Raja, Black)
                ),
                (this._rules.Thrones[Red], new Piece(new PieceId(4), Chaturaji2027Pieces.Raja, Red)),
                (this._rules.Thrones[Green], new Piece(new PieceId(5), Chaturaji2027Pieces.Raja, Green)),
                .. new[] { (0, 7), (1, 7), (2, 7), (0, 6), (1, 6), (0, 5) }.Select((cell, index) => (
                    CellAt(cell.Item1, cell.Item2),
                    new Piece(new PieceId(10 + index), Chaturaji2027Pieces.Pawn, Yellow)
                )),
            ]
        );
        DecisionRequest request = new(this._rules, state, Green, this._rules.LegalActions(state));

        // Act
        GameAction action = await new SageBot(new Random(7)).Decide(request, this._cancellation);

        // Assert - offered either way
        Assert.Equal(
            (true, takes),
            (
                request.LegalActions.Contains(new MoveAction(Green, elephant, raja)),
                action == new MoveAction(Green, elephant, raja)
            )
        );
    }

    private static CellId CellAt(int column, int row) => new((row * Side) + column);

    /// <summary>
    /// A reported game's board as it stood: <paramref name="seat"/> to decide, having rolled <paramref name="dice"/>
    /// (none, to roll or move), the seats' scores in order, and each piece where it stood.
    /// </summary>
    private GameState Placed(
        SeatId seat,
        ImmutableList<int> dice,
        (int Black, int Yellow, int Green, int Red) scores,
        (int Column, int Row, PieceKindId Kind, SeatId Owner)[] board
    ) =>
        this._rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = seat,
            Dice = dice,
            Scores = ImmutableDictionary<SeatId, int>.Empty
                .Add(Black, scores.Black)
                .Add(Yellow, scores.Yellow)
                .Add(Green, scores.Green)
                .Add(Red, scores.Red),
            Position = board.Select((placed, index) => (placed, index)).Aggregate(
                Position.Empty,
                (position, each) => position.Place(
                    CellAt(each.placed.Column, each.placed.Row),
                    new Piece(new PieceId(each.index + 1), each.placed.Kind, each.placed.Owner)
                )
            ),
        };

    /// <summary>Black to decide, without dice, with only these pieces on the board.</summary>
    private GameState BlackDeciding(params (CellId Cell, Piece Piece)[] pieces) => this.Deciding(Black, pieces);

    /// <summary><paramref name="seat"/> to decide, without dice, with only these pieces on the board.</summary>
    private GameState Deciding(SeatId seat, params (CellId Cell, Piece Piece)[] pieces) =>
        this._rules.WithoutDice(this.DecidingWithDice(seat, pieces));

    /// <summary>
    /// <paramref name="seat"/> to decide, with dice, yet to roll or move, with only these pieces on the board.
    /// </summary>
    private GameState DecidingWithDice(SeatId seat, params (CellId Cell, Piece Piece)[] pieces) =>
        this._rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = seat,
            Dice = [],
            Position = pieces.Aggregate(Position.Empty, (board, placed) => board.Place(placed.Cell, placed.Piece)),
        };
}
