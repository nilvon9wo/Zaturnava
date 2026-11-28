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
    private static readonly (int, PieceKindId, SeatId)[] NoPieces = [];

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
    [InlineData(1, 6, 1, 4)]
    [InlineData(1, 6, 0.5, 2)]
    [InlineData(1, 3, 1, 0)]
    [InlineData(3, 6, 1, 0)]
    public void PromotionThreat_WhenAnEnemyPawnCouldPromoteNext_IsWhatItGainsUnlessTheTeamTakesWhatItBecomes(
        int owner,
        int horse,
        double pace,
        double expected
    )
    {
        // Arrange - an enemy Pawn on 1, a step from promoting on 0, gaining 4 there, of the enemy moving before our
        // ally (1) or after it (3); our Horse, reaching 3 cells each way, on 3, guarding 0, or on 6, far off (the user,
        // 2026-11-28: the Pawn about to promote is to be taken; one promoting where the team attacks, let promote and
        // taken)
        DecisionRequest request = LineRules.Request(
            [new PassAction(Mine)],
            (1, LineRules.Pawn, new SeatId(owner)),
            (horse, LineRules.Horse, Mine)
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Pace = pace,
                PromotionGain = 4,
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 3),
            },
        };

        // Act
        double threat = Careful.PromotionThreat(
            request,
            request.State,
            Careful.AttacksBy(request, request.State, isAllied: true)
        );

        // Assert
        Assert.Equal(expected, threat);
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
    [InlineData(2, true, false)]
    [InlineData(3, false, false)]
    [InlineData(0, false, false)]
    public void AlliedThroneThreat_WhenAnEnemyLeaderCouldStepOntoAnAllysEmptyThrone_IsWhatThatAllysPiecesAreWorth(
        int owner,
        bool isHeld,
        bool isThreat
    )
    {
        // Arrange - a throne on 6, the ally's (2), an enemy's (3) or the bot's own (0, Exposure's to count), with the
        // enemy's Raja on 7 beside it; empty, or held by a Pawn of the ally's; and the ally's last Boat far off, on 1,
        // which an enemy on the throne would take control of (the user, 2026-11-27)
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
        Assert.Equal(isThreat ? request.Rules.WorthOf(LineRules.Boat) : 0, threat);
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
}
