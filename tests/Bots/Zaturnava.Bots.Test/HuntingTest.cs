using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class HuntingTest
{
    [Fact]
    public async Task Pythia_WhenAnEnemyRajaIsTwoStepsFromHerEmptyThrone_LeavesALoosePawnToGuardIt()
    {
        // Arrange - Chaturaji 2027, Red to move, its throne on 3 empty, Black's Raja on 19, two steps from it; Red's
        // Raja far off on 36, its Horse on 24 free to take Black's loose Pawn on 41, or to come back to 9, guarding
        // the throne out of the Raja's reach (report 07acb743: Pythia's Raja wandered off, and Red took its throne and
        // its army). Without the guard, she took the Pawn (2027-01-02)
        Games.Chaturaji2027.Chaturaji2027Rules rules = new();
        (int Cell, string Kind, int Owner)[] pieces =
        [
            (0, "boat", 0), (2, "elephant", 0), (24, "horse", 0), (36, "raja", 0), (8, "pawn", 0),
            (19, "raja", 1), (41, "pawn", 1), (60, "raja", 2), (63, "boat", 2), (31, "raja", 3), (23, "elephant", 3),
        ];
        Position position = pieces.Select((piece, index) => (piece, index)).Aggregate(
            Position.Empty,
            (placed, next) => placed.Place(
                new CellId(next.piece.Cell),
                new Piece(new PieceId(next.index), new PieceKindId(next.piece.Kind), new SeatId(next.piece.Owner))
            )
        );
        GameState state = rules.CreateInitialState() with { Position = position, AwaitedDice = null };
        SeatId red = new(0);
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));

        // Act
        GameAction action = await new PythiaBot(new Random(1)).Decide(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEqual(new MoveAction(red, new CellId(24), new CellId(41)), action);
    }

    [Fact]
    public void ValueOf_WhenAlliedThronesAreGuarded_JudgesAnEnemyLeaderBesideAnAllysEmptyThroneWorse()
    {
        // Arrange - the ally's empty throne on 6, the enemy's Raja on 7 beside it, the ally's Boat on 1
        DecisionRequest request = AllysThrone(7);
        SageWeights unguarded = SageWeights.Default;
        SageWeights guarded = SageWeights.Default with { Hunting = Hunting.OfLeaders with { AlliedThrones = true } };

        // Act
        double withoutGuard = Appraisal.ValueOf(request, request.State, unguarded);
        double withGuard = Appraisal.ValueOf(request, request.State, guarded);

        // Assert
        Assert.True(withGuard < withoutGuard, $"{withGuard} should be below {withoutGuard}");
    }

    [Fact]
    public void ValueOf_WhenThronesCountByStake_JudgesAnEnemyOnAnAllysThroneWorseTheMoreItControls()
    {
        // Arrange - the enemy's Raja on the ally's throne, on 6, the ally's Boat on 1 under its control
        DecisionRequest request = AllysThrone(6);
        // (by stake for Sage since 2027-01-02)
        SageWeights flat = SageWeights.Default with
        {
            Hunting = SageWeights.Default.Hunting with { ThronesByStake = false },
        };
        SageWeights byStake = SageWeights.Default;

        // Act
        double counted = Appraisal.ValueOf(request, request.State, flat);
        double staked = Appraisal.ValueOf(request, request.State, byStake);

        // Assert
        Assert.True(staked < counted, $"{staked} should be below {counted}");
    }

    [Fact]
    public void ValueOf_WhenGuardingTheThrone_JudgesAnEnemyLeaderInReachOfTheBotsThroneWorse()
    {
        // Arrange - the bot's empty throne on 0, the enemy's Raja two steps from it, on 2; the bot's Raja on 5, its
        // Horse on 7, neither attacking it (report 07acb743)
        DecisionRequest request = LineRules.Request(
            [new PassAction(LineRules.Seat)],
            (2, LineRules.Raja, LineRules.Enemy),
            (5, LineRules.Raja, LineRules.Seat),
            (7, LineRules.Horse, LineRules.Seat)
        );
        SageWeights blind = SageWeights.Default;
        SageWeights guarding = SageWeights.Default with { Hunting = Hunting.OfLeaders with { GuardsThrone = true } };

        // Act
        double unseen = Appraisal.ValueOf(request, request.State, blind);
        double foreseen = Appraisal.ValueOf(request, request.State, guarding);

        // Assert
        Assert.True(foreseen < unseen, $"{foreseen} should be below {unseen}");
    }

    [Fact]
    public void ValueOf_WhenSeizingThrones_JudgesTheBotsLeaderBesideAnEnemyThroneNothingAttacksBetter()
    {
        // Arrange - the enemy's empty throne on 7, the bot's Raja beside it on 6, the enemy's Boat far off on 1 (report
        // daa39fd7, #772: "the throne could have been taken by the fairy general and held")
        DecisionRequest request = EnemysThrone();
        SageWeights blind = SageWeights.Default with { Hunting = Hunting.OfLeaders with { ThronesByStake = true } };
        SageWeights seizing = blind with { Hunting = blind.Hunting with { SeizesThrones = true } };

        // Act
        double unseen = Appraisal.ValueOf(request, request.State, blind);
        double seen = Appraisal.ValueOf(request, request.State, seizing);

        // Assert
        Assert.Equal(
            SageWeights.Default.Thrones.Own
                * Careful.SeizeShare
                * (1 + (request.Rules.WorthOf(LineRules.Boat) / (double)Hunting.StakeUnit)),
            seen - unseen,
            6
        );
    }

    [Fact]
    public void ValueOf_WhenSeizingThrones_CountsNothingForAThroneAnEnemyPieceAttacks()
    {
        // Arrange - as above, but the enemy's Horse on 5, leaping two cells each way, strikes the throne: the Raja
        // stepping on would be taken off it, a march alone into the enemy's reach
        DecisionRequest request = EnemysThrone((5, LineRules.Horse, LineRules.Enemy));
        SageWeights blind = SageWeights.Default with { Hunting = Hunting.OfLeaders with { ThronesByStake = true } };
        SageWeights seizing = blind with { Hunting = blind.Hunting with { SeizesThrones = true } };

        // Act
        double unseen = Appraisal.ValueOf(request, request.State, blind);
        double seen = Appraisal.ValueOf(request, request.State, seizing);

        // Assert
        Assert.Equal(unseen, seen, 6);
    }

    [Fact]
    public void ValueOf_WhenForksAreForeseen_JudgesAPositionAnEnemyCouldForkWorse()
    {
        // Arrange - our Elephants on 2 and 3, which the enemy's long-reaching Horse on 7 could fork from 5
        DecisionRequest request = CarefulTest.Forkable(1, LineRules.Elephant, 1);
        SageWeights blind = SageWeights.Default;
        SageWeights wary = SageWeights.Default with { Hunting = Hunting.OfLeaders with { Forks = true } };

        // Act
        double unseen = Appraisal.ValueOf(request, request.State, blind);
        double foreseen = Appraisal.ValueOf(request, request.State, wary);

        // Assert
        Assert.True(foreseen < unseen, $"{foreseen} should be below {unseen}");
    }

    [Fact]
    public void ValueOf_WhenRegentsAreForeseen_JudgesAPositionWhereARegentsPieceCouldStepUpAndTakeWorse()
    {
        // Arrange - our Elephant on 1; the enemy's Horse on 5, reaching 2 cells each way, its army moved by the enemy
        // after our ally too, so that it may step to 3 and take from there before we move (report e88fcaa5)
        DecisionRequest request = LineRules.Request(
            [new PassAction(LineRules.Seat)],
            (1, LineRules.Elephant, LineRules.Seat),
            (5, LineRules.Horse, LineRules.Enemy)
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 2),
                Movers = ImmutableDictionary<SeatId, ImmutableHashSet<SeatId>>.Empty
                    .Add(LineRules.Enemy, [LineRules.Enemy, new SeatId(3)]),
            },
        };
        SageWeights blind = SageWeights.Default;
        SageWeights wary = SageWeights.Default with { Hunting = Hunting.OfLeaders with { Regents = true } };

        // Act
        double unseen = Appraisal.ValueOf(request, request.State, blind);
        double foreseen = Appraisal.ValueOf(request, request.State, wary);

        // Assert
        Assert.True(foreseen < unseen, $"{foreseen} should be below {unseen}");
    }

    [Theory]
    [InlineData(true, 0.75)]
    [InlineData(false, 0)]
    public void ValueOf_WhenManpowerCounts_CountsAPieceWonOverFromAnEnemyAboveItsWorth(bool isStartKept, double share)
    {
        // Arrange - our Elephant on 1, which started as the enemy's (report 13a07656: "more useful as part of our army
        // then sitting in prison"); our Horse on 3, ours from the start; the enemy's Raja on 6
        DecisionRequest request = LineRules.Request(
            [new PassAction(LineRules.Seat)],
            (1, LineRules.Elephant, LineRules.Seat),
            (3, LineRules.Horse, LineRules.Seat),
            (6, LineRules.Raja, LineRules.Enemy)
        );
        Position start = Position.Empty
            .Place(new CellId(1), new Piece(new PieceId(0), LineRules.Elephant, LineRules.Enemy))
            .Place(new CellId(3), new Piece(new PieceId(1), LineRules.Horse, LineRules.Seat))
            .Place(new CellId(6), new Piece(new PieceId(2), LineRules.Raja, LineRules.Enemy));
        GameState state = request.State with { Start = isStartKept ? start : null };
        SageWeights plain = SageWeights.Default;
        SageWeights manned = SageWeights.Default with
        {
            Hunting = SageWeights.Default.Hunting with { Manpower = true },
        };

        // Act
        double counted = Appraisal.ValueOf(request, state, plain);
        double manpower = Appraisal.ValueOf(request, state, manned);

        // Assert
        Assert.Equal(share * request.Rules.WorthOf(LineRules.Elephant), manpower - counted, 6);
    }

    [Fact]
    public void ValueOf_WhenTrapsAreForeseen_JudgesAPositionWhereAnEnemyCouldTrapAHeavyWorse()
    {
        // Arrange - our rooted Elephant on 1, which the enemy's Horse on 5 could attack from 3
        DecisionRequest request = CarefulTest.Trappable(1, isRooted: true, isGuarded: false, isHeavy: true, pace: 1);
        SageWeights blind = SageWeights.Default;
        SageWeights wary = SageWeights.Default with { Hunting = Hunting.OfLeaders with { Traps = true } };

        // Act
        double unseen = Appraisal.ValueOf(request, request.State, blind);
        double foreseen = Appraisal.ValueOf(request, request.State, wary);

        // Assert
        Assert.True(foreseen < unseen, $"{foreseen} should be below {unseen}");
    }

    [Fact]
    public void ValueOf_WhenSettingTraps_JudgesAPositionWhereTheTeamCouldTrapAnEnemyHeavyBetter()
    {
        // Arrange - the enemy's rooted Elephant on 1, which our Horse on 5 could attack from 3
        DecisionRequest request = LineRules.Request(
            [new PassAction(LineRules.Seat)],
            (1, LineRules.Elephant, LineRules.Enemy),
            (5, LineRules.Horse, LineRules.Seat)
        );
        request = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 2),
                Heavies = [LineRules.Elephant],
                Rooted = [LineRules.Elephant],
            },
        };
        SageWeights blind = SageWeights.Default;
        SageWeights trapping = SageWeights.Default with { Hunting = Hunting.OfLeaders with { SetsTraps = true } };

        // Act
        double unseen = Appraisal.ValueOf(request, request.State, blind);
        double seen = Appraisal.ValueOf(request, request.State, trapping);

        // Assert
        Assert.True(seen > unseen, $"{seen} should be above {unseen}");
    }

    [Fact]
    public void Equals_WhenOnlyTheHuntingDiffers_IsFalse()
    {
        // Arrange
        SageWeights leaders = SageWeights.Default;
        SageWeights heavies = SageWeights.Default with { Hunting = Hunting.OfHeavies };

        // Act
        bool isEqual = leaders.Equals(heavies);

        // Assert
        Assert.False(isEqual);
    }

    [Fact]
    public void With_WhenAWeightIsChanged_KeepsTheHunting()
    {
        // Arrange
        SageWeights heavies = SageWeights.Default with { Hunting = Hunting.OfHeavies };

        // Act
        SageWeights changed = heavies.With(0, 2);

        // Assert
        Assert.Equal(Hunting.OfHeavies, changed.Hunting);
    }

    /// <summary>
    /// The enemy's empty throne on 7, the bot's Raja beside it on 6, the enemy's Boat on 1; and any
    /// <paramref name="more"/>, a Horse among them leaping two cells each way.
    /// </summary>
    private static DecisionRequest EnemysThrone(params (int Cell, PieceKindId Kind, SeatId Owner)[] more)
    {
        DecisionRequest request = LineRules.Request(
            [new PassAction(LineRules.Seat)],
            [(6, LineRules.Raja, LineRules.Seat), (1, LineRules.Boat, LineRules.Enemy), .. more]
        );
        return request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Thrones = ImmutableDictionary<SeatId, CellId>.Empty.Add(LineRules.Enemy, new CellId(7)),
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 2),
            },
        };
    }

    /// <summary>The ally's throne on 6 and its Boat on 1, and the enemy's Raja on <paramref name="raja"/>.</summary>
    private static DecisionRequest AllysThrone(int raja)
    {
        DecisionRequest request = LineRules.Request(
            [new PassAction(LineRules.Seat)],
            (raja, LineRules.Raja, LineRules.Enemy),
            (1, LineRules.Boat, new SeatId(2))
        );
        return request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Thrones = ImmutableDictionary<SeatId, CellId>.Empty.Add(new SeatId(2), new CellId(6)),
            },
        };
    }
}
