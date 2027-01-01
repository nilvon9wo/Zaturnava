using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class CarefulTest
{
    private static readonly SeatId Mine = LineRules.Seat;
    private static readonly SeatId First = LineRules.Enemy;
    private static readonly SeatId Second = new(3);
    private static readonly SeatId Ally = new(2);

    /// <summary>The enemy's Pawn on 5.</summary>
    private static readonly (int, PieceKindId, SeatId) EnemyPawn = (5, LineRules.Pawn, LineRules.Enemy);

    /// <summary>The enemy's Boat on 7.</summary>
    private static readonly (int, PieceKindId, SeatId) EnemyBoat = (7, LineRules.Boat, LineRules.Enemy);
    private static readonly (int, PieceKindId, SeatId)[] NoPieces = [];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConverterSteps_WhenNoEnemyOrNoPartner_CountsNone(bool hasEnemy)
    {
        // Arrange - a lone piece against an enemy, or two with no enemy: nothing to close in on together
        DecisionRequest request = hasEnemy
            ? LineRules.Request([new PassAction(Mine)], (1, LineRules.Pawn, Mine), EnemyPawn)
            : LineRules.Request([new PassAction(Mine)], (1, LineRules.Pawn, Mine), (2, LineRules.Pawn, Mine));

        // Act
        int steps = Careful.ConverterSteps(request, request.State);

        // Assert
        Assert.Equal(0, steps);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0.5, 2)]
    public void Exposure_WhenTheArmyMovesBeforeTheTaker_CountsItsPieceSavedOnlyAsSurelyAsItsDiceLetItMove(
        double pace,
        int exposure
    )
    {
        // Arrange - the ally's Horse on 4 (3), unguarded, attacked by a Pawn of the enemy moving after the ally: the
        // ally may move it away first, if its dice let it (the user's report of 2026-11-29, #431: Argus left Red's
        // Horse beside Green's Raja, for Red's army, moving first, to save)
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (4, LineRules.Horse, Ally),
            (5, LineRules.Pawn, Second)
        );
        request = request with { Rules = new LineRules([.. request.LegalActions]) { Pace = pace } };

        // Act
        int counted = Careful.Exposure(request, request.State);

        // Assert
        Assert.Equal(exposure, counted);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void Exposure_WhenTheArmyMovesBeforeTheTakerAndSavesSurely_CountsItsPieceSavedByADeliberateMove(
        bool savesSurely,
        int exposure
    )
    {
        // Arrange - the ally's Horse on 4 (3), unguarded, attacked by a Pawn of the enemy moving after the ally, its
        // dice letting it move half the time: a deliberate move, open at every turn (rules.md §4), always may move it
        // (the user's report 8d8fc4f7, 2026-12-05)
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (4, LineRules.Horse, Ally),
            (5, LineRules.Pawn, Second)
        );
        request = request with { Rules = new LineRules([.. request.LegalActions]) { Pace = 0.5 } };

        // Act
        int counted = Careful.Exposure(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: false),
            Careful.AttacksBy(request, request.State, isAllied: true),
            savesSurely: savesSurely
        );

        // Assert
        Assert.Equal(exposure, counted);
    }

    [Fact]
    public void Exposure_WhenOneSeatMovesFirstForTwoArmiesWithAPieceThreatenedEach_CountsOnlyOneSaved()
    {
        // Arrange - the ally's Horse on 4 and the bot's on 1, each attacked by a Pawn of the enemy moving after the
        // ally, who moves the bot's army too: on its one turn, the ally saves one of them, not both (the user's report
        // bbfcaa5f, 2026-12-13, #670: "too many threats to deal with")
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (4, LineRules.Horse, Ally),
            (5, LineRules.Pawn, Second),
            (1, LineRules.Horse, Mine),
            (2, LineRules.Pawn, Second)
        );
        LineRules commanded = new([.. request.LegalActions])
        {
            Movers = ImmutableDictionary<SeatId, ImmutableHashSet<SeatId>>.Empty.Add(Mine, [Mine, Ally]),
        };
        DecisionRequest alone = LineRules.Request(
            [new PassAction(Mine)],
            (1, LineRules.Horse, Mine),
            (2, LineRules.Pawn, Second)
        );

        // Act
        int counted = Careful.Exposure(request with { Rules = commanded }, request.State);

        // Assert
        Assert.Equal((Careful.Exposure(alone, alone.State), true), (counted, counted > 0));
    }

    [Theory]
    [InlineData(3, 6)]
    [InlineData(1, 5)]
    public void Exposure_WhenTwoPiecesHang_CountsEachInFullIfTwoEnemiesCouldTakeThemButHalfTheSecondIfOneMust(
        int secondTaker,
        int exposure
    )
    {
        // Arrange - Horses on 2 and 5, unguarded, the one attacked by a Pawn of the enemy moving first, the other by
        // one of the enemy moving second, or of the first again: each enemy may take its own, but one enemy takes
        // twice only if its dice fall right (the games played, 2026-11-27: with one piece hanging, another cost
        // nothing, and Yellow's Boat, then its Raja, went)
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (2, LineRules.Horse, Mine),
            (3, LineRules.Pawn, First),
            (5, LineRules.Horse, Mine),
            (6, LineRules.Pawn, new SeatId(secondTaker))
        );

        // Act
        int counted = Careful.Exposure(request, request.State);

        // Assert
        Assert.Equal(exposure, counted);
    }

    [Theory]
    [InlineData(1, "elephant", 1, true, 1)]
    [InlineData(1, "elephant", 0.5, true, 0.5)]
    [InlineData(1, "elephant", 1, false, 4)]
    [InlineData(1, "pawn", 1, true, 0)]
    [InlineData(3, "elephant", 1, true, 0)]
    public void ForkThreat_WhenAnEnemyCouldMoveToAttackTwoPieces_IsTheSecondDearestAsLikelyAsItMoves(
        int owner,
        string kind,
        double pace,
        bool isGuarded,
        double expected
    )
    {
        // Arrange - our pieces on 2 and 3, each guarding the other; an enemy Horse on 7 reaching 3 cells each way, of
        // the enemy moving before our ally (1) or after it (3), which from 5 would attack both: Elephants, worth 4
        // each, less the Horse (3) it costs to take one guarded, or 4 unguarded; Pawns would cost more than they win;
        // the other enemy's Raja on 6 is in its way there (the assessment of 2026-11-27: "Nothing models an enemy move
        // that creates attacks")
        DecisionRequest request = Forkable(owner, new PieceKindId(kind), pace);
        ILookup<CellId, Attack> guards = isGuarded
            ? Careful.AttacksBy(request, request.State, isAllied: true)
            : Array.Empty<Attack>().ToLookup(attack => attack.Target);

        // Act
        double threat = Careful.ForkThreat(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: false),
            guards
        );

        // Assert
        Assert.Equal(expected, threat);
    }

    [Theory]
    [InlineData(true, null, "mine", 1, 4)]
    [InlineData(true, null, "mine", 0.5, 1)]
    [InlineData(false, null, "mine", 1, 0)]
    [InlineData(true, "ally", "mine", 1, 0)]
    [InlineData(true, "mine", "mine", 1, 1)]
    [InlineData(true, null, "ally", 1, 0)]
    public void RegentThreat_WhenAnArmyMovesOnTwoEnemyTurnsInARow_IsWhatItsPieceCouldStepUpAndTake(
        bool movesTwice,
        string? guard,
        string target,
        double pace,
        double expected
    )
    {
        // Arrange - an Elephant (4) on 1, ours or the ally's; an enemy Horse on 5, reaching 2 cells each way, its army
        // moved by the enemy before our ally and, perhaps, by the enemy after it too, so that it may step to 3 and then
        // take from there; a Pawn on 4, the ally's, which takes the Horse on 3 between its moves, or on 2, ours, which
        // moves too late to, but guards the Elephant; the ally's Elephant flees on the ally's turn (the user's report
        // e88fcaa5, 2026-12-11: Yellow, commanding Red's army, took Green's Evangelist with Red's Bishop, which Red had
        // stepped up to j9, a cell Green guarded)
        SeatId owner = target == "ally" ? Ally : Mine;
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            [
                (1, LineRules.Elephant, owner),
                (5, LineRules.Horse, First),
                .. guard switch
                {
                    "ally" => [(4, LineRules.Pawn, Ally)],
                    "mine" => [(2, LineRules.Pawn, Mine)],
                    _ => NoPieces,
                },
            ]
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Pace = pace,
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 2),
                Movers = movesTwice
                    ? ImmutableDictionary<SeatId, ImmutableHashSet<SeatId>>.Empty.Add(First, [First, Second])
                    : [],
            },
        };

        // Act
        double threat = Careful.RegentThreat(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: false),
            Careful.AttacksBy(request, request.State, isAllied: true)
        );

        // Assert
        Assert.Equal(expected, threat, 9);
    }

    [Theory]
    [InlineData(1, 0, false, false, true, 1, 1)]
    [InlineData(1, 0, true, false, true, 1, 4)]
    [InlineData(1, 0, true, false, true, 0.5, 2)]
    [InlineData(1, 0, false, true, true, 1, 1)]
    [InlineData(3, 0, true, false, true, 1, 4)]
    [InlineData(3, 2, true, false, true, 1, 0)]
    [InlineData(1, 0, true, false, false, 1, 0)]
    public void TrapThreat_WhenAnEnemyCouldMoveToAttackAHeavy_IsItsWorthIfTrappedElseBothDicesShare(
        int owner,
        int keeper,
        bool isRooted,
        bool isGuarded,
        bool isHeavy,
        double pace,
        double expected
    )
    {
        // Arrange - an Elephant (4) on 1, ours (0) or our ally's (2); an enemy Horse on 5, reaching 2 cells each way,
        // of the enemy moving before our ally (1) or after it (3), both before us, which from 3 would attack it. Free
        // to step to 0, the Elephant is lost only if both dice let the Horse move (a quarter, at one move a turn);
        // rooted, or with our Pawn on 0 guarding it but in its way, it is trapped, the Horse (3) lost for it if guarded
        // (the user, 2026-12-03: bots "need to think more about downstream movements to keep their leaders and heavies
        // safe"); but not to an enemy moving after the Elephant's own army (report 8d8fc4f7)
        DecisionRequest request = Trappable(owner, isRooted, isGuarded, isHeavy, pace, new SeatId(keeper));

        // Act
        double threat = Careful.TrapThreat(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: false),
            Careful.AttacksBy(request, request.State, isAllied: true)
        );

        // Assert
        Assert.Equal(expected, threat, 9);
    }

    [Theory]
    [InlineData(1, 1, 5, 1, 1, 3)]
    [InlineData(1, 1, 5, 1, 0.5, 1.5)]
    [InlineData(1, 2, 5, 1, 1, 1)]
    [InlineData(1, 3, 5, 1, 1, 0)]
    [InlineData(1, 1, 3, 3, 1, 0)]
    [InlineData(3, 1, 5, 1, 1, 3)]
    [InlineData(1, 0, 5, 1, 1, 3)]
    [InlineData(1, 1, 5, 1, 0, 0)]
    public void PromotionThreat_WhenAnEnemyPawnCouldPromote_IsWhatItWouldDoAsLikelyAsItGetsThere(
        int owner,
        int pawn,
        int horse,
        int reach,
        double pace,
        double expected
    )
    {
        // Arrange - an enemy Pawn on 1, 2 or 3, as many steps from promoting into a Boat on 0, of the enemy moving
        // before our ally (1) or after it (3); our Horse on 5, which a Boat on 0 would attack, unguarded: 3; or on 3,
        // reaching 3 cells each way, guarding 0, where it would take the Boat (4) for nothing, but the Pawn only (1).
        // Two steps away, a lucky roll's (a third); three, out of reach in a turn (the user, 2026-11-29: what it would
        // do as a weapon, not what it scores; and two steps away "with a lucky roll ... shares the threat"); on 0
        // already, waiting to promote, as sure as one a step away (report 47d87e9a, 2026-12-26); and as much after
        // our ally moves as before, as only we can move our Horse out of the way (the same report: Red, Yellow's
        // ally, moved first and passed)
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (pawn, LineRules.Pawn, new SeatId(owner)),
            (horse, LineRules.Horse, Mine)
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Pace = pace,
                PromotesTo = LineRules.Boat,
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, reach),
            },
        };

        // Act
        double threat = Careful.PromotionThreat(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: true)
        );

        // Assert
        Assert.Equal(expected, threat, 9);
    }

    [Fact]
    public void PromotionThreat_WhenRememberedAndWhatItDependsOnChanges_IsJudgedAgain()
    {
        // Arrange - the user, 2027-01-01: bots should "remember threats ... and check whether they are still valid".
        // An enemy Pawn on 1, a step from promoting into a Boat on 0: our Horse on 5, unguarded, threatened, 3; then
        // the same Pawn, the Horse moved to 3, reaching 3 cells, guarding 0, so threatened by nothing, 0
        static double ThreatWith(int horse, int reach)
        {
            DecisionRequest request = LineRules.Request(
                [new PassAction(Mine)],
                (1, LineRules.Pawn, new SeatId(1)),
                (horse, LineRules.Horse, Mine)
            );
            request = request with
            {
                Rules = new LineRules([.. request.LegalActions])
                {
                    Pace = 1,
                    PromotesTo = LineRules.Boat,
                    Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, reach),
                },
            };
            return Careful.PromotionThreat(
                request,
                request.State,
                Careful.AttacksBy(request, request.State, isAllied: true)
            );
        }

        // Act - remembered, met again unchanged, then changed where it depends on it; then all forgotten, as when so
        // many are remembered
        double first = ThreatWith(5, 1);
        double again = ThreatWith(5, 1);
        double changed = ThreatWith(3, 3);
        int most = Careful.MostWeaponsRemembered;
        Careful.MostWeaponsRemembered = 0;
        double forgotten = ThreatWith(5, 1);
        Careful.MostWeaponsRemembered = most;

        // Assert
        Assert.Equal((3d, 3d, 0d, 3d), (first, again, changed, forgotten));
    }

    [Theory]
    [InlineData(1, 1, 3)]
    [InlineData(1, 0.5, 1.5)]
    [InlineData(3, 0.5, 0.5)]
    public void PromotionThreat_WhenOurAllyMovesFirstAndAttacksThePawn_IsSparedAsLikelyAsItTakesIt(
        int owner,
        double pace,
        double expected
    )
    {
        // Arrange - an enemy Pawn on 1, a step from promoting into a Boat on 0 that would attack our ally's Horse on
        // 2, which attacks the Pawn: of the enemy moving before our ally (1), the threat whole; after it (3), less as
        // the Horse may flee (counted before) and, now, as likely as it takes the Pawn first: at half a move a turn,
        // half of what was left, 1 before (the user, 2026-12-28: "Will our ally have an chance to move before the
        // pawn? Which piece is being attacked? Is any piece ready to recapture")
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (1, LineRules.Pawn, new SeatId(owner)),
            (2, LineRules.Horse, Ally)
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions]) { Pace = pace, PromotesTo = LineRules.Boat },
        };

        // Act
        double threat = Careful.PromotionThreat(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: true)
        );

        // Assert
        Assert.Equal(expected, threat, 9);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ValueOf_WhenTheTeamsPawnCouldPromote_CountsItOnlyWithTheWayClear(bool isBlocked, bool counts)
    {
        // Arrange - our Pawn on 5, two steps from promoting into a Boat on 7, which would attack the enemy's Raja on
        // 2; an enemy Horse on 6 in its way, or not (the user, 2026-11-28: take "the one blocking an ally's Pawn from
        // promoting")
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            [
                (5, LineRules.Pawn, Mine),
                (2, LineRules.Raja, First),
                .. new[] { (6, LineRules.Horse, First) }.Where(_ => isBlocked),
            ]
        );
        DecisionRequest promoting = request with
        {
            Rules = new LineRules([.. request.LegalActions]) { PromotesTo = LineRules.Boat },
        };

        // Act - the march to it left out, which counts a step taking the Horse too (March)
        double gain = Appraisal.ValueOf(promoting, promoting.State, SageWeights.Default)
            - Appraisal.ValueOf(request, request.State, SageWeights.Default)
            - (Appraisal.PerMarch
                * Endgame.ScaleOf(SageWeights.Default)
                * (Appraisal.March(promoting, promoting.State) - Appraisal.March(request, request.State)));

        // Assert
        Assert.Equal(counts, gain > 1e-9);
    }

    [Theory]
    [InlineData(5, "none", false, false, 0.5858)]
    [InlineData(2, "none", false, false, 0.3613)]
    [InlineData(5, "enemy", true, false, 0.5858)]
    [InlineData(5, "enemy", false, false, 0)]
    [InlineData(5, "own", false, false, 0)]
    [InlineData(5, "none", false, true, 0)]
    public void March_WhenAPieceIsSoFarFromItsPromotion_CountsEachStepItHasComeIfItCouldMoveOnAndSurvive(
        int cell,
        string blocker,
        bool isGuarded,
        bool hasEnemyPawn,
        double expected
    )
    {
        // Arrange - our Pawn two or five steps from promoting on 7, a Horse in its way, the enemy's, which attacks it
        // and which it may take, or its own, or none; our own Horse behind it, guarding it, or not; or an enemy Pawn
        // as far from its own promotion, on 2, against it (the user, 2027-01-01, on report 86c113e6: idling "because
        // promotion seems 'too far away' when little/nothing is blocking the path is ridiculous"; "Many pieces
        // capture where they land"; "try to work together to survive the journey")
        DecisionRequest request = LineRules.Request(
            [],
            [
                (cell, LineRules.Pawn, Mine),
                .. new[] { (cell + 1, LineRules.Horse, blocker == "own" ? Mine : First) }.Where(_ => blocker != "none"),
                .. new[] { (cell - 1, LineRules.Horse, Mine) }.Where(_ => isGuarded),
                .. new[] { (2, LineRules.Pawn, First) }.Where(_ => hasEnemyPawn),
            ]
        );
        DecisionRequest promoting = request with
        {
            Rules = new LineRules([.. request.LegalActions]) { PromotesTo = LineRules.Boat },
        };

        // Act
        double march = Appraisal.March(promoting, promoting.State);

        // Assert - for each side, the side of the board's eight cells, over itself and the steps left
        Assert.Equal(expected, march, 4);
    }

    [Fact]
    public void PromotionThreat_WhenTheWayOnIsBlocked_IsNothing()
    {
        // Arrange - the enemy Pawn on 2, two steps from promoting on 0, our Pawn on 1 in its way
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (2, LineRules.Pawn, First),
            (1, LineRules.Pawn, Mine),
            (5, LineRules.Horse, Mine)
        );
        request = request with { Rules = new LineRules([.. request.LegalActions]) { PromotesTo = LineRules.Boat } };

        // Act
        double threat = Careful.PromotionThreat(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: true)
        );

        // Assert
        Assert.Equal(0, threat);
    }

    [Theory]
    [InlineData(1, 1, 1, 1)]
    [InlineData(2, 1, 1, 1d / 3)]
    [InlineData(3, 1, 1, 0)]
    [InlineData(1, 1, 0.5, 0.5)]
    [InlineData(3, 2, 1, 5d / 9)]
    [InlineData(4, 2, 1, 1d / 9)]
    public void AtLeast_OverTurnsOfAMoveAndALuckySecond_IsTheChanceOfAsManyMoves(
        int needed,
        int turns,
        double pace,
        double expected
    )
    {
        // Arrange - each turn a move, as likely as the pace, and a second on a lucky roll, a third as likely (the user,
        // 2026-11-29: "With a lucky roll (which I think will happen 1 in 3?), two steps away shares the threat. If
        // there is a regency, two lucky rolls (1 in 9?), four steps away shares the threat")

        // Act
        double chance = Careful.AtLeast(needed, turns, pace);

        // Assert
        Assert.Equal(expected, chance, 9);
    }

    [Theory]
    [InlineData(true, 1, 4)]
    [InlineData(true, 0.5, 2)]
    [InlineData(false, 1, 0)]
    public void TrapChance_WhenTheTeamCouldMoveToAttackAnEnemyHeavy_IsItsWorthOnlyIfItCouldNotFlee(
        bool isRooted,
        double pace,
        double expected
    )
    {
        // Arrange - the enemy's Elephant (4) on 1; our Horse on 5, reaching 2 cells each way, which from 3 would attack
        // it: rooted, it is trapped; free to step to 0, the enemy, moving first, saves it (the user, 2026-12-03: "bots
        // that deliberately set traps rather than just luck into them")
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (1, LineRules.Elephant, First),
            (5, LineRules.Horse, Mine)
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Pace = pace,
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 2),
                Heavies = [LineRules.Elephant],
                Rooted = isRooted ? [LineRules.Elephant] : [],
            },
        };

        // Act
        double chance = Careful.TrapChance(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: true),
            Careful.AttacksBy(request, request.State, isAllied: false)
        );

        // Assert
        Assert.Equal(expected, chance, 9);
    }

    /// <summary>
    /// An Elephant of <paramref name="keeper"/>'s (ours, unless given) on 1, heavy if <paramref name="isHeavy"/>,
    /// unable to move if <paramref name="isRooted"/>, and our Pawn on 0 if <paramref name="isGuarded"/>; a Horse of
    /// <paramref name="owner"/>'s on 5, reaching 2 cells each way, at the <paramref name="pace"/>.
    /// </summary>
    internal static DecisionRequest Trappable(
        int owner,
        bool isRooted,
        bool isGuarded,
        bool isHeavy,
        double pace,
        SeatId? keeper = null
    )
    {
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            [
                (1, LineRules.Elephant, keeper ?? Mine),
                (5, LineRules.Horse, new SeatId(owner)),
                .. isGuarded ? [(0, LineRules.Pawn, Mine)] : NoPieces,
            ]
        );
        return request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Pace = pace,
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 2),
                Heavies = isHeavy ? [LineRules.Elephant] : [],
                Rooted = isRooted ? [LineRules.Elephant] : [],
            },
        };
    }

    /// <summary>
    /// Our two pieces of the <paramref name="kind"/> on 2 and 3; a Horse of <paramref name="owner"/>'s on 7, reaching
    /// 3 cells each way, at the <paramref name="pace"/>; and a Raja of the other enemy's on 6.
    /// </summary>
    internal static DecisionRequest Forkable(int owner, PieceKindId kind, double pace)
    {
        SeatId forker = new(owner);
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (2, kind, Mine),
            (3, kind, Mine),
            (7, LineRules.Horse, forker),
            (6, LineRules.Raja, forker == First ? Second : First)
        );
        return request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Pace = pace,
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 3),
            },
        };
    }

    [Fact]
    public void Exposure_WhenAnEnemyPieceStandsBehindTheTaker_CountsItTakingBackTheRetaker()
    {
        // Arrange - a Horse (3) on 4, guarded by a Pawn on 3, attacked by an enemy Pawn on 5, with the enemy's Boat on
        // 6 behind it: once the Pawn takes, the Boat sees 4, and takes back the Pawn that took back, so the Horse is
        // lost for a Pawn, not for nothing (the games played, 2026-11-27: Green's Rook behind its Raja)
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (3, LineRules.Pawn, Mine),
            (4, LineRules.Horse, Mine),
            (5, LineRules.Pawn, First),
            (6, LineRules.Boat, First)
        );

        // Act
        int counted = Careful.Exposure(request, request.State);

        // Assert
        Assert.Equal(3, counted);
    }

    [Theory]
    [InlineData(2, false, true)]
    [InlineData(2, true, true)]
    [InlineData(3, false, false)]
    [InlineData(0, false, false)]
    public void AlliedThroneThreat_WhenAnEnemyLeaderCouldStepOntoAnAllysThroneEmptyOrHeld_IsWhatThatAllysPiecesAreWorth(
        int owner,
        bool isHeld,
        bool isThreat
    )
    {
        // Arrange - a throne on 6, the ally's (2), an enemy's (3) or the bot's own (0, Exposure's to count), with the
        // enemy's Raja on 7 beside it; empty, or held by a Pawn of the ally's, which the Raja would take there, and the
        // throne with it; and the ally's last Boat far off, on 1, which an enemy on the throne would take control of
        // (the user, 2026-11-27; 2026-12-11: "sitting on a throne does not guard a throne!")
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            [
                (7, LineRules.Raja, First), (1, LineRules.Boat, Ally),
                .. isHeld ? [(6, LineRules.Pawn, Ally)] : NoPieces,
            ]
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Thrones = ImmutableDictionary<SeatId, CellId>.Empty.Add(new SeatId(owner), new CellId(6)),
            },
        };

        // Act
        int threat = Careful.AlliedThroneThreat(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: false)
        );

        // Assert
        int stake = request.Rules.WorthOf(LineRules.Boat) + (isHeld ? request.Rules.WorthOf(LineRules.Pawn) : 0);
        Assert.Equal(isThreat ? stake : 0, threat);
    }

    [Theory]
    [InlineData(2, false, null, false, null, 1.0)]
    [InlineData(3, false, null, false, null, 0)]
    [InlineData(3, true, null, false, null, 1.0)]
    [InlineData(2, false, null, true, null, 0.5)]
    [InlineData(3, true, "ally", false, null, 0.5)]
    [InlineData(3, true, "mine", false, null, 1.0)]
    [InlineData(-1, false, null, false, null, 0)]
    [InlineData(2, false, null, false, "theirs", 1.0)]
    [InlineData(2, false, null, false, "theirs-raja", 0)]
    [InlineData(2, false, null, false, "mine", 1.0)]
    [InlineData(3, true, "ally-raja", false, null, 1.0)]
    public void ThroneGuard_WhenAnEnemyLeaderCouldReachTheBotsThroneBeforeItIsStopped_IsTheArmyItWouldTake(
        int enemy,
        bool movesTwice,
        string? guard,
        bool isAttacked,
        string? onThrone,
        double share
    )
    {
        // Arrange - the bot's throne on 0; its Horse on 7; the enemy's Raja on enemy (none, at -1), its army moved on
        // its ally's turns too, perhaps, so reaching four steps, not two; a Pawn on 1 guarding the throne, perhaps, of
        // the ally's, or of the bot's own, which the enemy would command once on the throne; the bot's Pawn beside the
        // Raja, attacking it, perhaps; a Pawn of the enemy's on the throne, perhaps, which holds nothing, as only a
        // leader holds a throne (rules.md §6.4; report f678d385, #433: a Red Pawn on Black's throne, Yellow's Raja
        // beside it, waiting for the Pawn to step off), or the enemy's Raja, which holds it (the user, 2026-12-10:
        // "The raja needs to be taken _before_ it takes the throne"; "a throne is at grave risk of being captured when
        // the raja is just two steps away -- four steps away if the opponent's ally is on the opponent's throne";
        // report 07acb743); or the ally's Raja on 1, no guard, nor the bot's Raja sitting on the throne (2026-12-11:
        // "Leaders are too expensive to use as guards"; "sitting on a throne does not guard a throne!")
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            [
                (7, LineRules.Horse, Mine),
                .. enemy >= 0 ? [(enemy, LineRules.Raja, First)] : NoPieces,
                .. guard switch
                {
                    "ally" => [(1, LineRules.Pawn, Ally)],
                    "mine" => [(1, LineRules.Pawn, Mine)],
                    "ally-raja" => [(1, LineRules.Raja, Ally)],
                    _ => NoPieces,
                },
                .. isAttacked ? [(enemy + 1, LineRules.Pawn, Mine)] : NoPieces,
                .. onThrone switch
                {
                    "theirs" => [(0, LineRules.Pawn, First)],
                    "theirs-raja" => [(0, LineRules.Raja, First)],
                    "mine" => [(0, LineRules.Raja, Mine)],
                    _ => NoPieces,
                },
            ]
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Movers = movesTwice
                    ? ImmutableDictionary<SeatId, ImmutableHashSet<SeatId>>.Empty.Add(First, [First, Second])
                    : [],
            },
        };
        int stake = Careful.StakeOf(request.Rules, request.State, Mine);

        // Act
        double threat = Careful.ThroneGuard(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: true)
        );

        // Assert
        Assert.Equal(share * stake, threat, 6);
    }

    [Fact]
    public void ThroneGuard_WhenTheBotHasNoThrone_IsNothing()
    {
        // Arrange
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (3, LineRules.Raja, Mine),
            (1, LineRules.Raja, First)
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions]) { Thrones = [] },
        };

        // Act
        double threat = Careful.ThroneGuard(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: true)
        );

        // Assert
        Assert.Equal(0, threat);
    }

    [Fact]
    public void Exposure_WhenAnEnemyCouldTakeOnlyAPieceAnotherHasTaken_CountsItOnce()
    {
        // Arrange - one Horse, on 4, attacked by Pawns of both enemies: it can be taken only once
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (3, LineRules.Pawn, First),
            (4, LineRules.Horse, Mine),
            (5, LineRules.Pawn, Second)
        );

        // Act
        int counted = Careful.Exposure(request, request.State);

        // Assert
        Assert.Equal(3, counted);
    }

    [Theory]
    [InlineData("unblocking", true)]
    [InlineData("taking", false)]
    [InlineData("hung", false)]
    [InlineData("far", false)]
    [InlineData("no pawn", false)]
    [InlineData("passing", false)]
    public void Unblocks_WhenAMoveLetsAnEnemyPawnNearPromotingStepNearer_SaysSo(string how, bool unblocks)
    {
        // Arrange - the user's report of 2026-12-01, #448: the Horse on 2, guarded by the Pawn on 1, stands in the way
        // of the enemy Pawn on 3, three steps from promoting at 0, and steps off to 0; or takes the enemy Horse on 4;
        // or, unguarded, gets out of the Pawn's reach; or the Pawn on 6, six steps off, is let through from 5; or
        // it is a Horse on 3, never promoted; or the Horse passes
        (int From, int To, (int, PieceKindId, SeatId)[] Others) setup = how switch
        {
            "taking" => (2, 4, [(1, LineRules.Pawn, Mine), (3, LineRules.Pawn, First), (4, LineRules.Horse, First)]),
            "hung" => (2, 0, [(3, LineRules.Pawn, First)]),
            "far" => (5, 7, [(4, LineRules.Pawn, Mine), (6, LineRules.Pawn, First)]),
            "no pawn" => (2, 0, [(1, LineRules.Pawn, Mine), (3, LineRules.Horse, First)]),
            _ => (2, 0, [(1, LineRules.Pawn, Mine), (3, LineRules.Pawn, First), (7, LineRules.Raja, First)]),
        };
        GameAction action = how == "passing" ? new PassAction(Mine) : LineRules.Move(setup.From, setup.To);
        DecisionRequest request =
            LineRules.Request([action], [(setup.From, LineRules.Horse, Mine), .. setup.Others]);
        request = request with { Rules = new LineRules([action]) { PromotesTo = LineRules.Boat } };

        // Act
        bool unblocked = Careful.Unblocks(request, action);

        // Assert
        Assert.Equal(unblocks, unblocked);
    }

    [Theory]
    [InlineData("into attack", true)]
    [InlineData("guarded", false)]
    [InlineData("taking", false)]
    [InlineData("already attacked", false)]
    [InlineData("away", false)]
    [InlineData("passing", false)]
    [InlineData("an ally's", true)]
    [InlineData("an enemy's", false)]
    public void Hangs_WhenAMoveLeavesItsPieceAttackedAndUnguarded_SaysItGivesItAway(string how, bool hangs)
    {
        // Arrange - the user's report of 2026-11-28, #430: the Horse on 2 steps to 4, beside the enemy Pawn on 5; or
        // with its own Pawn on 3 guarding 4; or taking an enemy Pawn on 4; or from 6, beside that Pawn already; or
        // away to 1; or it passes; or the Horse is an ally's, its army commanded by the bot (the user's report of
        // 2026-12-01, #434); or, as no rules would let it be, an enemy's
        (int From, int To, (int, PieceKindId, SeatId)[] Others) setup = how switch
        {
            "guarded" => (2, 4, [(5, LineRules.Pawn, LineRules.Enemy), (3, LineRules.Pawn, Mine)]),
            "taking" => (2, 4, [(5, LineRules.Pawn, LineRules.Enemy), (4, LineRules.Pawn, LineRules.Enemy)]),
            "already attacked" => (6, 4, [(5, LineRules.Pawn, LineRules.Enemy)]),
            "away" => (2, 1, [(5, LineRules.Pawn, LineRules.Enemy)]),
            _ => (2, 4, [(5, LineRules.Pawn, LineRules.Enemy)]),
        };
        GameAction action = how == "passing" ? new PassAction(Mine) : LineRules.Move(setup.From, setup.To);
        SeatId owner = how switch
        {
            "an ally's" => Ally,
            "an enemy's" => Second,
            _ => Mine,
        };
        DecisionRequest request =
            LineRules.Request([action], [(setup.From, LineRules.Horse, owner), .. setup.Others]);

        // Act
        bool given = Careful.Hangs(request, action);

        // Assert
        Assert.Equal(hangs, given);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Guarded_WhenAMoveLeavesThePieceGuardedButLosing_DropsItUnlessGuardingOnlyFromNoGuard(
        bool onlyTheMoved,
        bool isKept
    )
    {
        // Arrange - the bot's Elephant from 2 to 4, beside the enemy Pawn on 5, its Pawn on 3 guarding 4; or passing
        GameAction step = LineRules.Move(2, 4);
        DecisionRequest request = LineRules.Request(
            [step, new PassAction(Mine)],
            (2, LineRules.Elephant, Mine),
            EnemyPawn,
            (3, LineRules.Pawn, Mine)
        );

        // Act
        DecisionRequest guarded = Careful.Guarded(request, onlyTheMoved);

        // Assert
        Assert.Equal(isKept, guarded.LegalActions.Contains(step));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Guarded_WhenAnAttackedPieceMovesWhereItIsLostStill_KeepsItOnlyWhereItCanBeTakenBack(
        bool isRetaken,
        bool isKept
    )
    {
        // Arrange - the bot's Horse, on 4 beside the enemy Pawn on 5, leaps to 6, beside it still, or to 2, safe; its
        // Elephant on 7 guards 6, to take back the Pawn that takes the Horse there
        GameAction lost = LineRules.Move(4, 6);
        GameAction safe = LineRules.Move(4, 2);
        DecisionRequest request = LineRules.Request(
            [lost, safe],
            [
                (4, LineRules.Horse, Mine),
                EnemyPawn,
                .. isRetaken ? [(7, LineRules.Elephant, Mine)] : NoPieces,
            ]
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 2),
            },
        };

        // Act
        DecisionRequest guarded = Careful.Guarded(request);

        // Assert
        Assert.Equal(isKept, guarded.LegalActions.Contains(lost));
    }

    [Theory]
    [InlineData("into attack", true)]
    [InlineData("guarded, losing", true)]
    [InlineData("guarded, even", false)]
    [InlineData("uncovering an ally's", true)]
    [InlineData("taking", false)]
    [InlineData("already losing", false)]
    [InlineData("passing", false)]
    public void Exposes_WhenAMoveLeavesAPieceOfTheTeamAnEnemyWouldWin_SaysItExposesIt(string how, bool exposes)
    {
        // Arrange - the bot's Horse from 2 to 4, beside the enemy Pawn on 5; its Elephant there instead, its Pawn on 3
        // guarding 4, so Elephant for Pawn; its Pawn, guarded so, even; its Pawn on 5 leaping to 0, uncovering the
        // ally's Elephant on 4 to the enemy Boat on 7; taking the enemy Pawn on 4; from 6, beside that Pawn already
        (int From, int To, (int, PieceKindId, SeatId)[] Pieces) setup = how switch
        {
            "guarded, losing" => (2, 4, [(2, LineRules.Elephant, Mine), EnemyPawn, (3, LineRules.Pawn, Mine)]),
            "guarded, even" => (2, 4, [(2, LineRules.Pawn, Mine), EnemyPawn, (3, LineRules.Pawn, Mine)]),
            "uncovering an ally's" =>
                (5, 0, [(5, LineRules.Pawn, Mine), (4, LineRules.Elephant, Ally), EnemyBoat]),
            "taking" => (2, 4, [(2, LineRules.Horse, Mine), EnemyPawn, (4, LineRules.Pawn, LineRules.Enemy)]),
            "already losing" => (6, 4, [(6, LineRules.Horse, Mine), EnemyPawn]),
            _ => (2, 4, [(2, LineRules.Horse, Mine), EnemyPawn]),
        };
        GameAction action = how == "passing" ? new PassAction(Mine) : LineRules.Move(setup.From, setup.To);
        DecisionRequest request = LineRules.Request([action], setup.Pieces);

        // Act
        bool exposed = Careful.Exposes(request, action, Careful.LosingOf(request, request.State));

        // Assert
        Assert.Equal(exposes, exposed);
    }
}
