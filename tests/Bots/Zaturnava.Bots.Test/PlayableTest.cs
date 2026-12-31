using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// Which promotions a thinking bot may choose: of any kind, only in their time, and of a piece's, the one of most use,
/// not the dearest (the user, 2026-12-04: "don't promote because you can as soon as you can, but because you should
/// when you should"; "don't always go for the most expensive promotion!").
/// </summary>
public sealed class PlayableTest
{
    private static readonly SeatId Black = Ransoms.Black;
    private static readonly SeatId Yellow = Ransoms.Yellow;
    private static readonly CellId Promoted = new(7);
    private static readonly CellId Enemy = new(8);
    private static readonly PassAction Pass = new(Black);
    private static readonly PromoteOwnAction Horse = new(Black, Promoted, new PieceKindId("horse"));
    private static readonly PromoteOwnAction Elephant = new(Black, Promoted, new PieceKindId("elephant"));

    [Theory]
    [InlineData(4, 3, "minister", "pawn", "5-3")]
    [InlineData(4, 2, "minister", "pawn", "5-3 5-6 2-1 pass")]
    [InlineData(2, 3, "minister", "pawn", "5-3")]
    [InlineData(4, 3, "minister", "elephant", "5-3 2-1")]
    [InlineData(4, 3, "elephant", "pawn", "5-3 2-1")]
    public void Of_WhenAPieceStandsLongInAnEnemysKingdom_OffersMovesTakingItOutOnceItIsNearlyDueUnlessMoreIsAtStake(
        int kingdomFrom,
        int stayed,
        string mover,
        string taken,
        string expected
    )
    {
        // Arrange - the bot's Horse (3) on 5, in the enemy's kingdom from 4 to the line's end (or from 2), its stay
        // counted to 3 of the 4 turns it may stand there before it defects, or to 2; it may step out to 3, or deeper in
        // to 6; or the bot's Minister (2) or Elephant (4) on 2, attacked by the enemy's Pawn (1) or Elephant (4) on 1,
        // may take it (the user's report c41ee099, #738; and the user, 2026-12-24: "it might be better to let a pawn
        // defect than to ... miss the opportunity to capture a rook")
        ImmutableList<GameAction> legal =
            [LineRules.Move(5, 3), LineRules.Move(5, 6), LineRules.Move(2, 1), new PassAction(LineRules.Seat)];
        DecisionRequest request = LineRules.Request(
            legal,
            (2, new PieceKindId(mover), LineRules.Seat),
            (5, LineRules.Horse, LineRules.Seat),
            (1, new PieceKindId(taken), LineRules.Enemy)
        );
        LineRules rules = new(legal) { DefectionTurns = 4, EnemyKingdomFrom = kingdomFrom };
        request = request with
        {
            Rules = rules,
            State = request.State with
            {
                EnemyKingdomStay = ImmutableDictionary<PieceId, KingdomStay>.Empty
                    .Add(new PieceId(1), new KingdomStay(LineRules.Enemy, stayed)),
            },
        };

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert - out in a step, if it may be, else nearer the kingdom's edge; and taking more than the Horse is
        // worth, or saving more from attack; else as any other time
        Assert.Equal(
            expected,
            string.Join(
                " ",
                playable.Select(action => action is MoveAction move ? $"{move.From.Value}-{move.To.Value}" : "pass")
            )
        );
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void RiskedOn_WhenAnEnemyPawnAttacksTheRaja_CountsWhatTheTeamWouldLoseAtWorst(
        int throneOf,
        bool isTakenBack
    )
    {
        // Arrange - the bot's Raja on 4, the enemy's Pawn on 5 beside it, the bot's Pawn on 3 taking back; the Raja's
        // cell the throne of the enemy (seat 1), of the bot's ally (seat 2), or of no one: the enemy may take though
        // it should not (the user, 2026-12-24: "A player might still attack even if he/she shouldn't"), and on an
        // enemy's throne taking back is no guard
        DecisionRequest request = LineRules.Request(
            [new PassAction(LineRules.Seat)],
            (4, LineRules.Raja, LineRules.Seat),
            (5, LineRules.Pawn, LineRules.Enemy),
            (3, LineRules.Pawn, LineRules.Seat)
        );
        LineRules rules = new([.. request.LegalActions])
        {
            Thrones = throneOf < 0 ? [] : ImmutableDictionary<SeatId, CellId>.Empty.Add(new(throneOf), new(4)),
        };
        request = request with { Rules = rules };

        // Act
        int risked = Playable.RiskedOn(request, request.State, new CellId(4));

        // Assert - the Raja, less the Pawn taken back, if it is
        Assert.Equal(
            rules.KeepingWorthOf(LineRules.Raja) - (isTakenBack ? rules.KeepingWorthOf(LineRules.Pawn) : 0),
            risked
        );
    }

    [Theory]
    [InlineData(true, 1, 0, 0, false, false)]
    [InlineData(false, 1, 0, 0, false, true)]
    [InlineData(false, 0, 0, 1, false, true)]
    [InlineData(false, 0, 0, 0, false, false)]
    [InlineData(false, 0, 0, 1, true, false)]
    public void IsTimely_WhenNotWeighingRisk_ChecksCommandWinsAndUse(
        bool losesCommand,
        int won,
        int threats,
        int further,
        bool isAttacked,
        bool isTimely
    )
    {
        // Arrange - a promotion costing the bot an army, winning command, reaching further, or doing nothing
        Playable.Use use = new(losesCommand, won, 0, further, isAttacked) { Threats = threats };

        // Act
        bool timely = use.IsTimely;

        // Assert
        Assert.Equal(isTimely, timely);
    }

    [Theory]
    [InlineData(0, false, 0, true)]
    [InlineData(5, false, 9, false)]
    [InlineData(5, true, 9, true)]
    [InlineData(5, true, 5, false)]
    public void IsTimely_WhenAPromotionWinningCommandIsAttacked_WeighsTheRiskAgainstTheCommandWon(
        int risked,
        bool isTrailing,
        int commanded,
        bool isTimely
    )
    {
        // Arrange - a promotion that wins command of one army, its piece attacked (the user, 2026-12-24: "How large
        // is the point spread and how urgent is it to close that gap?")
        Playable.Use use = new(false, 1, 0, 0, true)
        {
            Risked = risked,
            IsTrailing = isTrailing,
            CommandWon = commanded,
        };

        // Act
        bool timely = use.IsTimely;

        // Assert
        Assert.Equal(isTimely, timely);
    }

    [Fact]
    public void Of_WhenACheaperPromotionWouldAttackAnEnemyAndTheDearerNothing_OffersOnlyTheCheaper()
    {
        // Arrange - the Pawn may become a Horse, attacking Yellow's Pawn beside it, or an Elephant, dearer, attacking
        // nothing
        DecisionRequest request = Promoting([Pass, Horse, Elephant]);

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.Equal([Pass, Horse], playable);
    }

    [Fact]
    public void Of_WhenAPromotedPieceWouldAttackButCouldNotTakeThisTurn_WaitsWithIt()
    {
        // Arrange - the Horse would attack Yellow's Pawn, but may not take it this turn (the user, 2026-12-27: "if the
        // leader will be more useful on the next turn, better to wait for the next turn")
        DecisionRequest request = Promoting([Pass, Horse, Elephant], takes: false);

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.Equal([Pass], playable);
    }

    [Fact]
    public void Of_WhenOnlyPromotionsAreLeftAndNoneIsOfUse_StillOffersThem()
    {
        // Arrange - the promotion is the bot's to make, nothing else left it; the Horse would attack nothing either
        DecisionRequest request = Promoting([Horse, Elephant], attacks: false);

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.Equal([Horse, Elephant], playable);
    }

    [Fact]
    public void Of_WhenNotThoughtful_OffersEveryPromotion()
    {
        // Arrange
        DecisionRequest request = Promoting([Pass, Horse, Elephant]);

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request, isThoughtful: false);

        // Assert
        Assert.Equal([Pass, Horse, Elephant], playable);
    }

    [Fact]
    public void Of_WhenAPieceThatFledMayComeBack_WeighsItsEscapeWithoutFailing()
    {
        // Arrange - the arena of 2026-12-05 and 2026-12-10 crashed mid-game, restless Sage against Tactician, with
        // "Sequence contains no matching element": a thinking bot looked for the escaping piece among the prisoners
        // only, and a piece that fled the board, held by no one, escapes too; Black's Horse 20 fled, its only escape
        DecisionRequest escaping = Ransoms.Escaping();
        Piece horse = escaping.State.Prisoners.Single(held => held.Piece.Id == new PieceId(20)).Piece;
        GameState fled = escaping.State with { Prisoners = [], Fled = [horse] };
        EscapeAction escape = new(Black, new PieceId(20), new CellId(7));
        DecisionRequest request = escaping with
        {
            State = fled,
            Rules = new ScoringRules(escaping.LegalActions.ToImmutableDictionary(action => action, _ => 0))
            {
                Results = ImmutableDictionary<GameAction, GameState>.Empty.Add(
                    escape,
                    fled with { Fled = [], Position = fled.Position.Place(new CellId(7), horse) }
                ),
            },
        };

        // Act
        Exception? thrown = Record.Exception(() => Playable.Of(request));

        // Assert
        Assert.Null(thrown);
    }

    [Theory]
    [InlineData("raja", "horse", 1, true, false, true, "", true, false, "", "pass")]
    [InlineData("raja", "horse", 1, true, false, true, "", true, false, "turn ends", "pass")]
    [InlineData("raja", "horse", 1, true, false, true, "", true, false, "no one decides", "pass")]
    [InlineData("raja", "horse", 1, false, false, true, "", true, false, "", "pass,2")]
    [InlineData("raja", "horse", 1, true, true, true, "", true, false, "", "pass,2")]
    [InlineData("raja", "horse", 1, true, false, false, "", true, false, "", "pass,2")]
    [InlineData("horse", "raja", 1, true, false, true, "", true, false, "", "pass,2")]
    [InlineData("raja", "horse", 2, true, false, true, "", true, false, "", "pass,2")]
    [InlineData("raja", "", 1, true, false, true, "", true, false, "", "pass,2")]
    [InlineData("raja", "horse", 1, true, false, true, "lost", true, false, "", "pass,2")]
    [InlineData("raja", "horse", 1, true, false, true, "won", true, false, "", "pass")]
    [InlineData("raja", "horse", 1, true, false, true, "", false, false, "", "2")]
    [InlineData("raja", "horse", 1, true, false, true, "", true, true, "", "pass,2")]
    [InlineData("elephant", "horse", 1, true, false, true, "", true, true, "", "pass,2")]
    [InlineData("elephant", "horse", 1, true, false, true, "", true, false, "", "pass")]
    [InlineData("elephant", "horse", 1, true, false, true, "", true, false, "ahead", "pass,2")]
    [InlineData("raja", "pawn", 1, true, false, true, "", true, true, "ahead", "pass")]
    [InlineData("elephant", "pawn", 1, true, false, true, "", true, false, "ahead", "pass")]
    [InlineData("elephant", "pawn", 1, true, false, true, "", true, false, "far ahead", "pass,2")]
    [InlineData("general", "chancellor", 1, true, false, true, "", true, false, "", "pass,2")]
    [InlineData("elephant", "elephant", 1, true, false, true, "", true, false, "", "pass,2")]
    [InlineData("elephant", "elephant", 1, true, false, true, "", true, false, "holding", "pass")]
    [InlineData("elephant", "elephant", 1, false, false, true, "", true, false, "holding", "pass,2")]
    [InlineData("elephant", "elephant", 1, true, false, true, "", true, false, "points ahead", "pass,2")]
    [InlineData("raja", "raja", 1, true, false, true, "", true, false, "holding", "pass")]
    [InlineData("horse", "horse", 1, true, false, true, "", true, false, "holding", "pass,2")]
    [InlineData("raja", "horse", 1, true, true, true, "", true, false, "safe escape", "pass,6")]
    [InlineData("raja", "horse", 1, true, true, true, "", true, false, "attacked escape", "pass,2,6")]
    [InlineData("raja", "horse", 1, true, true, true, "", true, false, "other move", "pass,2,6")]
    public void Of_WhenACaptureWouldLoseTheExchange_PassesUnlessItSimplifiesOrThePieceIsLostAnyway(
        string mover,
        string target,
        int targetOwner,
        bool isRetaken,
        bool isAttackedAlready,
        bool isLeftThere,
        string passing,
        bool mayPass,
        bool isGuarded,
        string scene,
        string expected
    )
    {
        // Arrange - the user's report c09bd335 (2026-12-11): "even if it makes sense to go for points, it doesn't make
        // sense to trade down"; "If no other moves remain, consider passing unless the piece will be lost either way";
        // "too much passing can cause the game to end in a loosing state"; and "the rule's not absolute": a small
        // trade to simplify "especially when you already have a material advantage"; a piece "definitely lost" best
        // takes something with it, unless it has "a reasonable escape square that isn't also attacked". Black's piece
        // on 1 may take the piece on 2, Yellow's, or its ally Green's (a swap, leaving it there), where Yellow's Pawn
        // on 3 may take it back; or it may stand already attacked on 1; or the taking may leave it elsewhere; or a
        // Black Pawn may guard 2, to take the Pawn back in its turn: an Elephant for a Horse and a Pawn is no loss, a
        // Raja for them a small one, made when ahead ("Losing a leader does not lose the game"), a Raja for two Pawns
        // not; "ahead", a Black Boat on 9 puts Black further ahead in material; "safe escape" and "attacked
        // escape", the piece on 1 may also step to 6, where Yellow attacks it in the latter; "other move", a piece on
        // 7 may step to 6; "turn ends" and "no one decides", the taking hands the turn on or leaves no seat deciding,
        // the taker not moving on in the turn (report 062a2612); "far ahead", Black's lead lets an Elephant go for a
        // Pawn, simplifying, and a General for a Chancellor is always a marginal loss (the user, 2026-12-31);
        // "holding", Black ahead on points but behind on the board, Yellow's Boats on 9, 10 and 11, trades no heavy or
        // leader even, and "points ahead", ahead on the board too, does (the user, 2026-12-31: "even an equal trade of
        // heavies or leaders may not be a good idea when it leaves the winning team at a material disadvantage")
        DecisionRequest request = Trading(
            new Trade(mover, target, new SeatId(targetOwner), isRetaken, isAttackedAlready, isLeftThere, passing)
            {
                IsGuarded = isGuarded,
                Scene = scene,
            },
            mayPass
        );

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.Equal(
            expected,
            string.Join(",", playable.Select(action => action is MoveAction move ? $"{move.To.Value}" : "pass"))
        );
    }

    [Fact]
    public void Of_WhenASearchJudgesTheExchange_KeepsACaptureThatWouldLoseIt()
    {
        // Arrange - Black's Raja on 1 may take Yellow's Horse on 2, where Yellow's Pawn on 3 takes it back: a loss
        // the rule drops; but a search plays the recaptures out, and the traps and simplifying, itself (the user,
        // 2026-12-31: trading down may make sense "to simplify the position", "when the trade is a trap")
        DecisionRequest request = Trading(new Trade("raja", "horse", new SeatId(1), true, false, true, ""), true);

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request, isSearched: true);

        // Assert
        Assert.Equal(
            "pass,2",
            string.Join(",", playable.Select(action => action is MoveAction move ? $"{move.To.Value}" : "pass"))
        );
    }

    [Theory]
    [InlineData("only", true)]
    [InlineData("attacking", true)]
    [InlineData("attacking the guarded", false)]
    [InlineData("blocking", true)]
    [InlineData("holding ground", true)]
    [InlineData("holding ground, attacked", false)]
    [InlineData("leaderless", true)]
    public void Of_WhenAHiredPieceMayBePlaced_PlacesItOnlyForAUseNow(string scene, bool isOffered)
    {
        // Arrange - Black may place its hired Horse on 7: the only thing it may do; or there it attacks Yellow's Pawn
        // on 8; or that Pawn, guarded from 9; or it stands between that Pawn and Black's Elephant on 3, which the Pawn
        // attacks till then; or it covers 5 and 6, where Yellow's Pawn may go, unattacked or attacked there; or Black
        // has no Raja, its army moved by its ally (the user's report 989ad5fa, #858: "The general is now a target but
        // is useless as a weapon"; the user, 2026-12-27: "Be sure this also includes area control", and "placing it
        // makes it available to the regent")
        DeployAction placing = new(Black, new PieceId(60), Promoted);
        DecisionRequest request = Deploying(scene == "only" ? [placing] : [Pass, placing], scene);

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.Equal(isOffered, playable.Contains(placing));
    }

    /// <summary>
    /// Black's turn, its Elephant on cell 3, Yellow's Pawn on 8 and another on 9; Black's hired Horse placed on 7 (cell
    /// <see cref="Promoted"/>) attacks what <paramref name="scene"/> says.
    /// </summary>
    private static DecisionRequest Deploying(ImmutableList<GameAction> legal, string scene)
    {
        CellId ally = new(3);
        CellId empty = new(5);
        CellId guard = new(9);
        Piece elephant = new(new PieceId(41), new PieceKindId("elephant"), Black);
        Piece horse = new(new PieceId(60), new PieceKindId("horse"), Black);
        Piece pawn = new(new PieceId(50), new PieceKindId("pawn"), Yellow);
        Piece guardian = new(new PieceId(51), new PieceKindId("pawn"), Yellow);
        Position board = Position.Empty.Place(ally, elephant).Place(Enemy, pawn).Place(guard, guardian);
        GameState state = ScoringRules.State() with
        {
            Seats = [new Seat(Black, new Direction(1, 0)), new Seat(Yellow, new Direction(-1, 0))],
            Teams = TeamGraph.FromTeams([[Black], [Yellow]]),
            Position = scene == "leaderless"
                ? board
                : board.Place(new CellId(1), new Piece(new PieceId(42), new PieceKindId("raja"), Black)),
        };
        CellId beyond = new(6);
        GameState placed = state with { Position = state.Position.Place(Promoted, horse) };
        ScoringRules rules = new(legal.ToImmutableDictionary(action => action, _ => 0))
        {
            Results = legal.OfType<DeployAction>().ToImmutableDictionary(GameAction (deploy) => deploy, _ => placed),
            AttacksIn = (shown, seat) =>
            {
                bool isPlaced = shown.Position.PieceAt(Promoted) is not null;
                return (seat == Black, scene, isPlaced) switch
                {
                    (true, "attacking", true) => [new Attack(horse, Promoted, Enemy)],
                    // the Horse's attacks no use: on a guarded Pawn, an empty cell, its own Elephant; the Elephant's
                    // on the Pawn, not the Horse's
                    (true, "attacking the guarded", true) =>
                    [
                        new Attack(horse, Promoted, Enemy), new Attack(horse, Promoted, empty),
                        new Attack(horse, Promoted, ally), new Attack(elephant, ally, Enemy),
                    ],
                    (false, "attacking the guarded", _) => [new Attack(guardian, guard, Enemy)],
                    (false, "blocking", false) => [new Attack(pawn, Enemy, ally)],
                    (true, "holding ground" or "holding ground, attacked", true) =>
                        [new Attack(horse, Promoted, empty), new Attack(horse, Promoted, beyond)],
                    (false, "holding ground", _) => [new Attack(pawn, Enemy, empty), new Attack(pawn, Enemy, beyond)],
                    (false, "holding ground, attacked", true) =>
                    [
                        new Attack(pawn, Enemy, empty), new Attack(pawn, Enemy, beyond),
                        new Attack(pawn, Enemy, Promoted),
                    ],
                    _ => [],
                };
            },
        };
        return new DecisionRequest(rules, state, Black, legal);
    }

    /// <summary>
    /// Black's turn, its Pawn on cell 7 promotable, Yellow's Pawn on cell 8: a Horse there attacks it, if
    /// <paramref name="attacks"/>; nothing else attacks anything.
    /// </summary>
    private static DecisionRequest Promoting(ImmutableList<GameAction> legal, bool attacks = true, bool takes = true)
    {
        Piece enemy = new(new PieceId(50), new PieceKindId("pawn"), Yellow);
        GameState state = ScoringRules.State() with
        {
            Seats = [new Seat(Black, new Direction(1, 0)), new Seat(Yellow, new Direction(-1, 0))],
            Teams = TeamGraph.FromTeams([[Black], [Yellow]]),
            Position = Position.Empty
                .Place(Promoted, new Piece(new PieceId(40), new PieceKindId("pawn"), Black))
                .Place(Enemy, enemy),
        };
        ScoringRules rules = new(legal.ToImmutableDictionary(action => action, _ => 0))
        {
            Results = legal.OfType<PromoteOwnAction>().ToImmutableDictionary(
                GameAction (promotion) => promotion,
                promotion => state with
                {
                    Position = state.Position.Place(
                        Promoted,
                        new Piece(new PieceId(40), promotion.Becomes, Black)
                    ),
                }
            ),
            AttacksIn = (shown, seat) =>
                attacks && seat == Black && shown.Position.PieceAt(Promoted) is { Kind.Value: "horse" } horse
                    ? [new Attack(horse, Promoted, Enemy)]
                    : [],
            // the Horse may take the Pawn this turn, the promotion made at the turn's start
            LegalIn = shown => attacks && takes && shown.Position.PieceAt(Promoted) is { Kind.Value: "horse" }
                ? [new MoveAction(Black, Promoted, Enemy)]
                : null,
        };
        return new DecisionRequest(rules, state, Black, legal);
    }

    /// <summary>
    /// Black's piece of kind <see cref="Trade.Mover"/> on cell 1, a piece of kind <see cref="Trade.Target"/> (none, if
    /// empty) of <see cref="Trade.TargetOwner"/>'s on cell 2, Yellow's Pawn on cell 3, attacking cell 2 after the move
    /// if <see cref="Trade.IsRetaken"/>, and cell 1 before it if <see cref="Trade.IsAttackedAlready"/>; a Black guard
    /// attacking cell 2 if <see cref="Trade.IsGuarded"/>; more as <see cref="Trade.Scene"/> says. Green is Black's
    /// ally. The move lands the piece on 2, or, unless <see cref="Trade.IsLeftThere"/>, on 4; a pass ends the
    /// game, won by Yellow if <see cref="Trade.Passing"/> is "lost", by Black if "won".
    /// </summary>
    private static DecisionRequest Trading(Trade trade, bool mayPass)
    {
        CellId from = new(1);
        CellId to = new(2);
        CellId pawnCell = new(3);
        Piece moving = new(new PieceId(1), new PieceKindId(trade.Mover), Black);
        Piece pawn = new(new PieceId(3), new PieceKindId("pawn"), Yellow);
        Piece guard = new(new PieceId(5), new PieceKindId("pawn"), Black);
        CellId aside = new(6);
        Position board = Position.Empty.Place(from, moving).Place(pawnCell, pawn);
        board = trade.Target.Length == 0
            ? board
            : board.Place(to, new Piece(new PieceId(2), new PieceKindId(trade.Target), trade.TargetOwner));
        board = trade.Scene is "ahead" or "far ahead" or "points ahead"
            ? board.Place(new CellId(9), new Piece(new PieceId(9), new PieceKindId("boat"), Black))
            : board;
        board = trade.Scene == "far ahead"
            ? board
                .Place(new CellId(10), new Piece(new PieceId(10), new PieceKindId("boat"), Black))
                .Place(new CellId(11), new Piece(new PieceId(11), new PieceKindId("boat"), Black))
            : board;
        board = trade.Scene == "holding"
            ? board
                .Place(new CellId(9), new Piece(new PieceId(9), new PieceKindId("boat"), Yellow))
                .Place(new CellId(10), new Piece(new PieceId(10), new PieceKindId("boat"), Yellow))
                .Place(new CellId(11), new Piece(new PieceId(11), new PieceKindId("boat"), Yellow))
            : board;
        GameState start = ScoringRules.State();
        GameState state = start with
        {
            Seats =
            [
                new Seat(Black, new Direction(1, 0)),
                new Seat(Yellow, new Direction(-1, 0)),
                new Seat(Ransoms.Green, new Direction(0, 1)),
            ],
            Teams = TeamGraph.FromTeams([[Black, Ransoms.Green], [Yellow]]),
            Position = board,
            Scores = trade.Scene is "holding" or "points ahead" ? start.Scores.SetItem(Black, 5) : start.Scores,
        };
        MoveAction move = new(Black, from, to);
        Position landed = Position.Empty.Place(pawnCell, pawn).Place(trade.IsLeftThere ? to : new CellId(4), moving);
        GameState moved = state with
        {
            Position = trade.TargetOwner == Ransoms.Green
                ? landed.Place(from, state.Position.PieceAt(to)!)
                : landed,
            DecidingSeat = trade.Scene switch
            {
                "turn ends" => Yellow,
                "no one decides" => null,
                _ => state.DecidingSeat,
            },
        };
        GameState passed = state with
        {
            Outcome = trade.Passing switch
            {
                "lost" => new GameOutcome([Yellow], "points", "Yellow leads."),
                "won" => new GameOutcome([Black], "points", "Black leads."),
                _ => null,
            },
        };
        MoveAction stepping = new(Black, trade.Scene == "other move" ? new CellId(7) : from, aside);
        GameState stepped = state with { Position = state.Position.Relocate(from, aside) };
        ImmutableList<GameAction> legal =
        [
            .. mayPass ? [Pass] : ImmutableList<GameAction>.Empty,
            move,
            .. trade.Scene.EndsWith("escape", StringComparison.Ordinal) || trade.Scene == "other move"
                ? [stepping]
                : ImmutableList<GameAction>.Empty,
        ];
        ScoringRules rules = new(legal.ToImmutableDictionary(action => action, _ => 0))
        {
            Results = ImmutableDictionary<GameAction, GameState>.Empty
                .Add(move, moved)
                .Add(Pass, passed)
                .Add(stepping, stepped),
            AttacksIn = (shown, seat) => seat == Black
                    ? trade.IsGuarded ? [new Attack(guard, new CellId(5), to)] : []
                : seat != Yellow ? []
                : [
                    .. trade.IsAttackedAlready && shown.Position.PieceAt(from) is not null
                        ? [new Attack(pawn, pawnCell, from)]
                        : ImmutableList<Attack>.Empty,
                    .. trade.IsRetaken && shown.Position.PieceAt(to)?.Id == moving.Id
                        ? [new Attack(pawn, pawnCell, to)]
                        : ImmutableList<Attack>.Empty,
                    .. trade.Scene == "attacked escape" && shown.Position.PieceAt(aside) is not null
                        ? [new Attack(pawn, pawnCell, aside)]
                        : ImmutableList<Attack>.Empty,
                ],
        };
        return new DecisionRequest(rules, state, Black, legal);
    }

    /// <summary>A capture to weigh (<see cref="Trading"/>).</summary>
    private sealed record Trade(
        string Mover,
        string Target,
        SeatId TargetOwner,
        bool IsRetaken,
        bool IsAttackedAlready,
        bool IsLeftThere,
        string Passing
    )
    {
        /// <summary>Whether a Black Pawn on cell 5 guards cell 2.</summary>
        public bool IsGuarded { get; init; }

        /// <summary>
        /// "ahead", a Black Boat on cell 9; "far ahead", Black Boats on 9, 10 and 11; "holding", Yellow Boats on 9, 10
        /// and 11 and Black 5 points ahead; "points ahead", Black 5 points ahead and a Black Boat on 9; "safe escape"
        /// or "attacked escape", the piece on 1 may step to 6, attacked there by Yellow's Pawn in the latter; "other
        /// move", a step from 7 to 6; else nothing more.
        /// </summary>
        public string Scene { get; init; } = "";
    }
}
