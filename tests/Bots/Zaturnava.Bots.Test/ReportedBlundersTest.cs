using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Application.Scenarios;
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

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// The blunders the user reported in games played, each replayed from the game's history (Histories) to the move
/// the bot made, and put to the bot as it plays now; or, where today's rules no longer play the game's moves, its
/// position set up from what the game dealt.
/// </summary>
public sealed class ReportedBlundersTest
{
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly SeatId Green = new(2);
    private static readonly SeatId Red = new(3);

    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task YiSunSin_WhenItsElephantsOnlyMoveIsIntoAnEnemysReach_StandsStill(int seed)
    {
        // Arrange - the user's report of 2026-12-04, the small game: Yellow, having rolled 3 and 2, its Elephant on d3,
        // Black's leader on a5, Yellow's own throne; "the elephant moved to b6 where it could and was immediately taken
        // by the green king.... a twice over stupid move for an allegedly hard bot". Red's Zebra on c3 blocked the
        // Elephant's way to a5, so b6 was its only move; passing left the user, on Yellow's throne, to move it there,
        // or not: "I could have used my turn to do something else and left the elephant to live another turn"
        (IRulesApplying rules, GameState state) = Replayed("0b62c823.json", Yellow, 15, 31);
        DecisionRequest request = new(rules, state, Yellow, rules.LegalActions(state));
        MoveAction blunder = new(Yellow, new CellId(15), new CellId(31));
        Assert.True(
            Careful.Exposure(request, rules.ApplyLegal(state, new PassAction(Yellow)).State)
                < Careful.Exposure(request, rules.ApplyLegal(state, blunder).State)
        );
        FamilyBot bot = FamilyBot.All(new Random(seed)).Single(family => family.Profile.Id == "yi-sun-sin");

        // Act
        GameAction action = await bot.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new PassAction(Yellow), action);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Metis_WhenAnEnemyPieceMovesTwiceBeforeItsNextTurn_KeepsItsEvangelistOutOfItsReach(int seed)
    {
        // Arrange - the user's report 8444311a, 2026-12-29, game e0b40238: "Why did green keep leaving valuable pieces
        // with high mobility where yellow could take them without even rolling?" Red, commanding Yellow's army, and
        // then Yellow could move Yellow's Dragon Horse to take Green's Evangelist, its leader, on 139, worth 70; one of
        // Green's moves left only 7 at stake, but Metis moved its Soldier, 105 to 106. Two moves later, nothing saved
        // the Evangelist: Red moved the Dragon Horse to 86, and Yellow took it. The user: "The Evangelist never should
        // have been left in a position where it had no good moves"
        (IRulesApplying rules, GameState state) = Replayed("e0b40238-8444311a.json", Green, 105, 106);
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        Assert.Equal(70, Careful.DoubledStakeOf(request, state));

        // Act
        GameAction action = await new MetisBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.True(Careful.DoubledStakeOf(request, rules.ApplyLegal(state, action).State) < 70, $"{action}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Yossarian_WhenARookBothEnemiesMoveCouldReachItsGeneral_KeepsItOutOfReach(int seed)
    {
        // Arrange - the user's report bbd810c1, 2026-12-29, game fc1b92a9: "Why did Yossarian let its general be
        // taken?" Red's Rook on 16, moved by Yellow and by Red, could reach Black's General on 27 before Black's next
        // turn, worth 70; Black moved a Cannon, 14 to 19, Yellow took it with Red's other Rook, Red moved that Rook
        // to 31, and no move of Black's then saved the General from Yellow
        (IRulesApplying rules, GameState state) = Replayed("fc1b92a9.json", Black, 14, 19);
        DecisionRequest request = new(rules, state, Black, rules.LegalActions(state));
        Assert.Equal(70, Careful.DoubledStakeOf(request, state));
        FamilyBot yossarian = FamilyBot.All(new Random(seed)).Single(bot => bot.Profile.Id == "yossarian");

        // Act
        GameAction action = await yossarian.Decide(request, this._cancellation);

        // Assert
        Assert.True(
            Careful.DoubledStakeOf(request, rules.ApplyLegal(state, action).State) < 70,
            $"Expected: less at stake, {action}"
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Appraisal_WhenAHorseCanAttackACannonAndAQueenAtOnce_RanksTheForkFirstOfSureMoves(bool areDiceOff)
    {
        // Arrange - the user's report bbd810c1, 2026-12-29, game fc1b92a9: "There was also an opportunity for a red
        // horse to [fork] a black cannon and a green queen, which red ignored presumably because moving the horse would
        // have made the red rook a target of a cannon - but it was already a target of a different cannon". Red's
        // Horse on 33 could go to 56, attacking both; Yellow, moving Red's army before Green, would take the Queen.
        // Sage counted the Queen so won at the chances' 0.3 a point, and ranked a Cannon's move, 7 to 1, above it
        // ranked so too with the dice off, when no enemy may roll to save both
        (IRulesApplying rules, GameState replayed) = Replayed(
            "fc1b92a9.json",
            (rules, state, action) => action.Kind == "roll" && state.DecidingSeat == Red
                && state.Position.PieceAt(new CellId(42)) is { Owner.Value: 2, Kind.Value: "queen" }
                && rules.LegalActions(state).Contains(new MoveAction(Red, new CellId(33), new CellId(56))),
            isFirst: true
        );
        GameState state = replayed with { AreDiceOff = areDiceOff };
        DecisionRequest request = new(rules, state, Red, rules.LegalActions(state));
        SageWeights weights = SageWeights.Learned.GetValueOrDefault(rules.Id, SageWeights.Default)
            .WeighingMeasuresOf(rules);

        // Act
        GameAction best = request.LegalActions
            .Where(action => action is not RollAction)
            .MaxBy(action => Appraisal.ValueOf(request, rules.ApplyLegal(state, action).State, weights))!;

        // Assert
        Assert.True(best == new MoveAction(Red, new CellId(33), new CellId(56)), $"Expected: the fork, {best}");
    }

    [Fact]
    public void Searchable_WhenTheBotAllowsAnActionTheSearchsListLacks_SearchesItToo()
    {
        // Arrange - the background run's arena, 2026-12-29, grand-legions-medium: "Sequence contains no elements"
        // again, an action the bot's own decision allowed missing from those searched
        GameAction pass = new PassAction(Green);
        GameAction roll = new RollAction(Green);
        GameAction move = new MoveAction(Green, new CellId(1), new CellId(2));

        // Act
        ImmutableList<GameAction> searched = Tactics.Searchable([pass, move], [move, roll]);

        // Assert
        Assert.Equal([pass, move, roll], searched);
    }

    [Fact]
    public void Allowed_WhenTheDeeperLookReachedNoMoveTheBotAllows_JudgesThemByTheirFirstLook()
    {
        // Arrange - report 44938478's position, as below: the bot's own decision allows only the moves saving the
        // Elephant, but a deeper look whose budget ran out had judged only the Boat's take of the Pawn on 41 (the
        // background run's arena, 2026-12-29, grand-legions-medium, "Sequence contains no elements")
        (IRulesApplying rules, GameState state) = Replayed("77791167.json", Green, 60, 59);
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        ImmutableList<GameAction> allowed = Playable.Of(request, isOwn: true);
        ImmutableList<(GameAction Action, GameState After, double Worth)> now =
        [
            .. Playable.Of(request).Select((action, at) =>
                (action, rules.ApplyLegal(state, action).State, (double)at)
            ),
        ];
        GameAction take = new MoveAction(Green, new CellId(27), new CellId(41));
        ImmutableList<(GameAction Action, GameState After, double Worth)> deep =
            [.. now.Where(worth => worth.Action.Equals(take))];

        // Act
        ImmutableList<(GameAction Action, GameState After, double Worth)> judged = Tactics.Allowed(deep, now, allowed);

        // Assert
        Assert.True(allowed.ToImmutableHashSet().SetEquals(judged.Select(worth => worth.Action)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task Argus_WhenItsElephantIsAttackedAndAPawnIsFreeToTake_SavesTheElephant(int seed)
    {
        // Arrange - the user's report 44938478, #886, 2026-12-28: Green, Argus, its Elephant on 60 attacked by Yellow's
        // Boat on 42; "why didn't green use the boat to take the free yellow pawn?" on 41 - which would have left the
        // Elephant to be taken. Argus moved it to 59 then; it came to take a Pawn instead, by Boat or by Elephant to
        // 58, in reach of Yellow's Elephant on 50
        (IRulesApplying rules, GameState state) = Replayed("77791167.json", Green, 60, 59);
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));

        // Act
        GameAction action = await new ArgusBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert - the Elephant moved where nothing reaches it, or took the Pawn on 58, where Yellow's Elephant could
        // only trade itself for it, the Pawn gained besides
        Assert.Contains(
            action,
            new GameAction[]
            {
                new MoveAction(Green, new CellId(60), new CellId(59)),
                new MoveAction(Green, new CellId(60), new CellId(62)),
                new MoveAction(Green, new CellId(60), new CellId(58)),
            }
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Metis_WhenItsCamelWouldOpenACheckersChainOverItsAllysLeader_KeepsItOut(int seed)
    {
        // Arrange - the user's report f90a0fc8, 2026-12-29, game e0b40238, the large game: Metis, Green, moved its
        // Camel from 101 to 66, before Red's checker on 79, which jumped it, then the user's King on 40 and Chariot on
        // 14, 79 to 53 to 27 to 1: "Green's camel movement was a disaster!!!! It allowed a red checker to take the
        // camel, my king, and my chariot!"
        (IRulesApplying rules, GameState state) = Replayed("e0b40238.json", Green, 101, 66);
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));

        // Act
        GameAction action = await new MetisBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(new MoveAction(Green, new CellId(101), new CellId(66)), action);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Metis_WhenItsAllysArmyIsInItsRegency_LeavesItsLeaderCaptive(int seed)
    {
        // Arrange - the user's report 3a9df20e, 2026-12-29, game e0b40238, later: Metis, Green, still leading, escaped
        // the user's Fairy General, taken by Red's checker before, "worse than useless, an expensive piece I've had to
        // protect and keep on the run... while breaking coordination of pieces"
        (IRulesApplying rules, GameState state) =
            Replayed("e0b40238-3a9df20e.json", (_, action) => action.Kind == "escape");
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));

        // Act
        GameAction action = await new MetisBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.IsNotType<EscapeAction>(action);
    }

    [Theory]
    [InlineData(44, 16)]
    [InlineData(74, 138)]
    public void Of_WhenTheEscapedLeaderIsOfUseBackAtOnce_KeepsTheEscape(int from, int to)
    {
        // Arrange - the escape of report 3a9df20e, as above, but the user, 2026-12-29, on keeping leaders captive
        // under a regency: "a good general rule, but there should be exceptions". Red's Camel on 44 moved to 16, for
        // the Fairy General back on 15 to take with no enemy guarding it; or Yellow's Soldier on 74 to 138, beside
        // Green's Evangelist on 139, the regent, to be lost, the regency ending anyway
        (IRulesApplying rules, GameState played) =
            Replayed("e0b40238-3a9df20e.json", (_, action) => action.Kind == "escape");
        GameState state = played with { Position = played.Position.Relocate(new CellId(from), new CellId(to)) };
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        EscapeAction escape = rules.LegalActions(state).OfType<EscapeAction>().First(each => each.Home.Value == 15
            && rules.ApplyLegal(state, each).State.Position.PieceAt(each.Home)!.Kind.Value == "fairy-general"
        );

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.Contains(escape, playable);
    }

    [Fact]
    public void HandOver_WhenAnEnemyHoldsTheThrone_LeavesTheEnemyItsMovesOnceTheAllyPasses()
    {
        // Arrange - the same turn: Black's leader on Yellow's throne (the user, 2026-12-04: "Letting an ally take
        // your turn should not take the occupier's moves away!")
        (IRulesApplying rules, GameState state) = Replayed("0b62c823.json", Yellow, 15, 31);
        SeatId red = new(3);
        GameState handed = rules.ApplyLegal(state, new HandOverAction(Yellow, red)).State;

        // Act
        GameState passed = rules.ApplyLegal(handed, new PassAction(red)).State;

        // Assert - Black moves Yellow's army, as had Yellow passed itself
        Assert.Equal(
            (new SeatId(0), Yellow),
            (passed.DecidingSeat, passed.ActingFor)
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Naresuan_WhenPromotingAnAllysGuardWouldEndItsCommandOfThatArmy_WaitsForTheRightTime(int seed)
    {
        // Arrange - the user's large game of 2026-12-04: Naresuan, Green, free to move the user's leaderless army,
        // promoted the user's guard on Black's throne to Silver General: "incredibly stupid because my (1) my throne
        // and the guard on it is very exposed [which is why I didn't activate it yet] and (2) it immediately broke
        // N's ability to coordinate our pieces"; "A piece is not worth more just by existing"
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "670d48b8.json",
            (_, action) => action.Kind == "promote-own"
                && action.Arguments["actor"] == "2"
                && action.Arguments["cell"] == "1"
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));
        Assert.Contains(request.LegalActions, action => action is PromoteOwnAction { Cell.Value: 1 });
        FamilyBot naresuan = FamilyBot.All(new Random(seed)).Single(family => family.Profile.Id == "naresuan");

        // Act
        GameAction action = await naresuan.Decide(request, this._cancellation);

        // Assert
        Assert.False(action is PromoteOwnAction { Cell.Value: 1 }, $"{action}");
    }

    [Fact]
    public void Of_WhenAPromotionWinsTheBotCommandOfALeaderlessAllysArmy_OffersIt()
    {
        // Arrange - the same game, earlier: Naresuan promoted its own Noble to Silver General, "a good move since his
        // piece is well protected. This also gave him the ability to use my pieces"
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "670d48b8.json",
            (_, action) => action.Kind == "promote-own"
                && action.Arguments["actor"] == "2"
                && action.Arguments["cell"] == "128"
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.Contains(playable, action => action is PromoteOwnAction { Cell.Value: 128 });
    }

    [Fact]
    public void Of_WhenAPieceIsAboutToDefect_OffersOnlyMovesTakingItOut()
    {
        // Arrange - the user's report c41ee099, #738, game 81ff27f3: "Why did Yi Sun-sin let it's horse defect? It
        // had many chances to move the horse but ignored them!" - Green's Xiangqi Horse stood its 20 turns on 96, in
        // Yellow's kingdom, taking nothing, never a move out in one step, and Yellow took it in; here, the first
        // time Green could move it in the last quarter of its stay
        SeatId green = new(2);
        PieceId horse = new(38);
        (IRulesApplying rules, GameState state) = Replayed(
            "81ff27f3.json",
            (rules, state, _) => state.DecidingSeat == green
                && state.EnemyKingdomStay.GetValueOrDefault(horse) is { } stay
                && stay.Turns >= rules.DefectionTurns!.Value * 3 / 4
                && rules.LegalActions(state).OfType<MoveAction>()
                    .Any(move => state.Position.PieceAt(move.From)?.Id == horse),
            isFirst: true
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert - the Horse's moves, and none that only waits: no pass, no roll, no other piece's quiet move
        Assert.Contains(
            playable,
            action => action is MoveAction move && state.Position.PieceAt(move.From)?.Id == horse
        );
        Assert.All(playable, action => Assert.True(
            action is MoveAction move
                && (state.Position.PieceAt(move.From)?.Id == horse || state.Position.PieceAt(move.To) is not null
                    || Careful.AttacksBy(request, state, isAllied: false)[move.From].Any())
        ));
    }

    [Fact]
    public void Of_WhenARookCouldBecomeADragonKingOnlyToThreatenAGuardedGeneral_WaitsWithIt()
    {
        // Arrange - the user's report fa689c74, #710, game 55fd7ef0: Yellow made its Rook on 138 a Dragon King, which
        // "only on its next turn would ... be able to ... attack the green general, but if he takes the green general,
        // a guard will immediately recapture ... and the dragon king is worth more than the general"
        SeatId yellow = new(1);
        (IRulesApplying rules, GameState state) = Replayed(
            "55fd7ef0.json",
            (_, action) => action.Kind == "promote-own" && action.Arguments["cell"] == "138"
        );
        DecisionRequest request = new(rules, state, yellow, rules.LegalActions(state));
        PromoteOwnAction promotion = request.LegalActions.OfType<PromoteOwnAction>()
            .First(action => action.Cell.Value == 138 && action.Becomes.Value == "dragon-king");

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.False(playable.Contains(promotion), Playable.UseOf(request, promotion).ToString());
    }

    [Fact]
    public void Of_WhenARookJustMovedCouldBecomeADragonKingWithNothingToTakeOrGuard_WaitsWithIt()
    {
        // Arrange - the user, 2026-12-27, of game a43de6c9 (Grand Legions, no report): Green moved its Rook to 31 and
        // made it a Dragon King, "unnecessary, in danger, and didn't really have many choices about where to go";
        // "there should always be a reason, not 'just because I can'"
        (IRulesApplying rules, GameState state) = Replayed(
            "a43de6c9.json",
            (_, action) => action.Kind == "promote-own" && action.Arguments["cell"] == "31"
        );
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        PromoteOwnAction promotion = request.LegalActions.OfType<PromoteOwnAction>()
            .First(action => action.Cell.Value == 31 && action.Becomes.Value == "dragon-king");

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.False(playable.Contains(promotion), Playable.UseOf(request, promotion).ToString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Palamedes_WhenItsMenMayAdvanceOrItMayRoll_DevelopsAMan(int seed)
    {
        // Arrange - the user's report 765fca91, #874, 2026-12-27, game 427e17fb (Grand Legions): Red, Palamedes, its
        // Checkers army undeveloped, rolled with fifteen sure moves open for a one-in-nine capture two moves off,
        // could use no die, and passed, as it did through the game; "neither ever developed their pieces". The
        // user: development is not movement for its own sake, and a long shot is worth it once development is mature
        (IRulesApplying rules, GameState state) = Replayed(
            "427e17fb.json",
            (_, _, action) => action.Kind == "roll" && action.Arguments["actor"] == "3",
            isFirst: true
        );
        DecisionRequest request = new(rules, state, new SeatId(3), rules.LegalActions(state));
        FamilyBot palamedes = FamilyBot.All(new Random(seed)).Single(bot => bot.Profile.Id == "palamedes");

        // Act
        GameAction action = await palamedes.Decide(request, TestContext.Current.CancellationToken);

        // Assert
        _ = Assert.IsType<MoveAction>(action);
    }

    [Theory]
    [InlineData(1)] // one seed: each took 40 s (2026-12-30: "Ensure all the tests run in a reasonable amount of time")
    [Trait(Slow.Name, Slow.Value)]
    public async Task Ragnar_WhenItsSwedeMayStepOffAndBackToCloseCustody_TakesWithItsTwoMoves(int seed)
    {
        // Arrange - the user's report 765fca91, #874, 2026-12-27, game 427e17fb (Grand Legions): Yellow, Ragnar, with
        // 3 and 3, took seat 2's Dragon Horse on 120 by moving its Swede 108 to 109 and back, closing custody with the
        // same piece twice (the user, 2026-12-27: bots must see "the same piece moving twice to complete custody")
        SeatId yellow = new(1);
        (IRulesApplying rules, GameState state) = Replayed(
            "427e17fb.json",
            (rules, before, action) => action.Kind == "move"
                && before.Dice.SequenceEqual([3, 3])
                && rules.Parse(action) == new MoveAction(yellow, new CellId(108), new CellId(109)),
            isFirst: true
        );
        FamilyBot ragnar = FamilyBot.All(new Random(seed)).Single(bot => bot.Profile.Id == "ragnar");

        // Act - its whole turn; any offer it makes declined
        GameState after = state;
        for (int decisions = 0; decisions < 8 && after.TurnNumber == state.TurnNumber; decisions++)
        {
            GameAction action = after.DecidingSeat == yellow
                ? await ragnar.Decide(
                    new DecisionRequest(rules, after, yellow, rules.LegalActions(after)),
                    this._cancellation
                )
                : rules.LegalActions(after).OfType<DeclineAction>().First();
            after = rules.ApplyLegal(after, action).State;
        }

        // Assert
        Assert.False(after.Position.Occupants.ContainsKey(new CellId(120)));
    }

    [Fact]
    public void Of_WhenAHiredGeneralPlacedWouldAttackNothingAndGuardNothing_KeepsItInHand()
    {
        // Arrange - the user's report 989ad5fa, #858, 2026-12-26, game e23c0037 (Grand Legions): Green, Metis, placed
        // the General it had hired on 141; "Just because green hired the general, doesn't mean he needed to place it
        // yet. The general is now a target but is useless as a weapon"
        (IRulesApplying rules, GameState state) = Replayed(
            "e23c0037.json",
            (_, action) => action.Kind == "deploy" && action.Arguments["home"] == "141"
        );
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        DeployAction placing = request.LegalActions.OfType<DeployAction>()
            .First(action => action.Home.Value == 141 && action.Piece.Value == 27);

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.DoesNotContain(placing, playable);
    }

    [Theory]
    [InlineData("level", false)]
    [InlineData("trailing", true)]
    [InlineData("trailing, winning command of little", false)]
    public void Of_WhenAPromotionWinningCommandLeavesTheLeaderAttackedAndUnguarded_WeighsTheRisk(
        string standing,
        bool isOffered
    )
    {
        // Arrange - the same position, Naresuan's guards of 128 gone, so the Silver General would stand attacked with
        // no one to take back (the user, 2026-12-24: a team with no leader making one "really also needs to depend on
        // whether the piece is likely to survive capture, otherwise you are just giving the other team points"; "How
        // large is the point spread and how urgent is it to close that gap?"): the scores level, or the team far
        // behind, and then with its ally's army, which the Silver General would win command of, down to its cheapest
        // piece
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "670d48b8.json",
            (_, action) => action.Kind == "promote-own"
                && action.Arguments["actor"] == "2"
                && action.Arguments["cell"] == "128"
        );
        GameState after = rules.ApplyLegal(
            state,
            rules.LegalActions(state).OfType<PromoteOwnAction>().First(action => action.Cell.Value == 128)
        ).State;
        ImmutableHashSet<CellId> guards =
        [
            .. after.Seats
                .Where(seat => after.Teams.AreAllied(seat.Id, green))
                .SelectMany(seat => rules.AttacksOf(after, seat.Id))
                .Where(attack => attack.Target.Value == 128)
                .Select(attack => attack.From),
        ];
        GameState unguarded = state with
        {
            Position = new Position(state.Position.Occupants.RemoveRange(guards)),
        };
        SeatId ally = unguarded.Seats.First(seat => seat.Id != green && unguarded.Teams.AreAllied(seat.Id, green)).Id;
        ImmutableList<CellId> allied =
        [
            .. unguarded.Position.Occupants
                .Where(occupant => occupant.Value.Owner == ally)
                .OrderBy(occupant => rules.KeepingWorthOf(occupant.Value.Kind))
                .Skip(1)
                .Select(occupant => occupant.Key),
        ];
        ImmutableDictionary<SeatId, int> behind = unguarded.Seats.ToImmutableDictionary(
            seat => seat.Id,
            seat => unguarded.Teams.AreAllied(seat.Id, green) ? 0 : 1000
        );
        GameState changed = standing switch
        {
            "level" => unguarded with { Scores = unguarded.Seats.ToImmutableDictionary(seat => seat.Id, _ => 0) },
            "trailing" => unguarded with { Scores = behind },
            _ => unguarded with
            {
                Scores = behind,
                Position = new Position(unguarded.Position.Occupants.RemoveRange(allied)),
            },
        };
        DecisionRequest request = new(rules, changed, green, rules.LegalActions(changed));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert - guarded before, attacked still, and offered only when the risk is worth it, something else left
        Assert.Equal(
            (true, true, isOffered, true),
            (
                !guards.IsEmpty,
                request.LegalActions.Any(action => action is PromoteOwnAction { Cell.Value: 128 }),
                playable.Any(action => action is PromoteOwnAction { Cell.Value: 128 }),
                playable.Count > 0
            )
        );
    }

    [Theory]
    [InlineData(129)]
    [InlineData(121)]
    public void Of_WhenAPromotionWouldGiveATeamLedAlreadyASecondLeader_WaitsWithIt(int cell)
    {
        // Arrange - the user's large game 6db8d9d9 of 2026-12-23 (reports 291081f4 and 0a86cef7, #787 and #790):
        // Yi Sun-sin, Green, made its Guard on 129 a Silver General while the user's Black had its leader, and later,
        // regent of Black, Black's Knight on 121 a Gold General: "Green is still prematuraly promoting guards to silver
        // generals, breaking coordination between pieces"; "Again, green prematurally promoted a fucking general"
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "6db8d9d9.json",
            (_, _, action) => action.Kind.StartsWith("promote", StringComparison.Ordinal)
                && action.Arguments["actor"] == "2"
                && action.Arguments["cell"] == cell.ToString(CultureInfo.InvariantCulture),
            isFirst: true
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert - it could promote, and does not, something else left it
        Assert.Equal(
            (true, false, true),
            (
                request.LegalActions.Any(action => action is PromotionAction promotion && promotion.Cell.Value == cell),
                playable.Any(action => action is PromotionAction promotion && promotion.Cell.Value == cell),
                playable.Count > 0
            )
        );
    }

    [Fact]
    public void Of_WhenALeaderWouldStandWhereOneEnemyStepAsideOpensALineOnIt_GoesElsewhere()
    {
        // Arrange - the user's report d93a6be4, #721, game 57a383ca, 2026-12-21: Red ran its General from 46 to 35,
        // behind Green's Courier on 58 in the line of Green's Knightrider on 127; Green rolled, its Courier took on 47
        // and its Knightrider the General: "That was suicide"
        SeatId red = new(3);
        (IRulesApplying rules, GameState state) = Replayed("57a383ca.json", red, 46, 35);
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));
        MoveAction suicide = new(red, new CellId(46), new CellId(35));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert - it could go there, and does not, the General left other ways out
        Assert.Equal(
            (true, false, true),
            (
                request.LegalActions.Contains(suicide),
                playable.Contains(suicide),
                playable.OfType<MoveAction>().Any(move => move.From.Value == 46)
            )
        );
    }

    [Fact]
    public void Of_WhenItsRookWouldBeLostAndASureMoveSavesIt_DoesNotRoll()
    {
        // Arrange - the user's report f371b3d3, game de39618e, 2026-12-26 (Chaturaji 2027): "why did green just ignore
        // the horse aimed at its rook? Yes, it captured the red raja, but only because it ignored the threat to roll".
        // Green, Metis, rolled with its Rook attacked by a Horse
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "de39618e.json",
            (_, action) => action.Kind == "roll" && action.Arguments["actor"] == "2"
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert - it could roll, and does not: a sure move saves the Rook
        Assert.Equal(
            (true, false),
            (request.LegalActions.Any(action => action is RollAction), playable.Any(action => action is RollAction))
        );
    }

    [Fact]
    public void Of_WhenASureCaptureWinsMoreThanItExposes_DoesNotRoll()
    {
        // Arrange - the user's report 346ccd70, game 2da3a56f, 2026-12-26 (Grand Legions large): Green, Tactician,
        // rolled with its Janggi Cannon on 122 and its Rook on 97 both able to take Black's Knight on 98 ("Green should
        // have taken the Knight with the cheaper Cannon")
        SeatId green = new(2);
        MoveAction cannon = new(green, new CellId(122), new CellId(98));
        (IRulesApplying rules, GameState state) = Replayed(
            "2da3a56f-346ccd70.json",
            (rules, state, action) => action.Kind == "roll" && action.Arguments["actor"] == "2"
                && rules.LegalActions(state).Contains(cannon)
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request, isOwn: true);

        // Assert - it could roll, and does not; the Cannon's capture is still there to weigh
        Assert.Equal(
            (true, false, true),
            (
                request.LegalActions.Any(action => action is RollAction),
                playable.Any(action => action is RollAction),
                playable.Contains(cannon)
            )
        );
    }

    [Fact]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Tactician_WhenItsCannonAndItsRookMayTakeTheKnight_TakesWithTheCannon()
    {
        // Arrange - the same position: "green should have taken the knight with the cheaper cannon instead of the rook
        // since yellow could take back with the draught"
        SeatId green = new(2);
        MoveAction cannon = new(green, new CellId(122), new CellId(98));
        (IRulesApplying rules, GameState state) = Replayed(
            "2da3a56f-346ccd70.json",
            (rules, state, action) => action.Kind == "roll" && action.Arguments["actor"] == "2"
                && rules.LegalActions(state).Contains(cannon)
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        GameAction action = await new TacticianBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(cannon, action);
    }

    [Fact]
    public void Of_WhenItsLeaderIsAttackedAndASureMoveSavesIt_DoesNotRoll()
    {
        // Arrange - the user's report 8632ffcb, #763, game 1ef493d9, 2026-12-23: Tactician, Green, its Raja on 43
        // attacked by Yellow's Elephant on 41, rolled rather than step it away; the Horse alone rolled, it took Red's
        // Raja and left its own to be taken "with tempo on my black king"
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "1ef493d9.json",
            (_, action) => action.Kind == "roll" && action.Arguments["actor"] == "2"
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert - it could roll, and does not, the Raja's steps left it
        Assert.Equal(
            (true, false, true),
            (
                request.LegalActions.Any(action => action is RollAction),
                playable.Any(action => action is RollAction),
                playable.OfType<MoveAction>().Any(move => move.From.Value == 43)
            )
        );
    }

    [Theory]
    [InlineData("its ally's leader attacked")]
    [InlineData("it would attack an enemy")]
    [InlineData("its army has little to share")]
    public void SplitsCommand_WhenASecondLeaderWouldBeOfUse_DoesNotHoldThePromotionBack(string why)
    {
        // Arrange - the same position (#787), changed so the second leader is worth having (the user, 2026-12-23: "it
        // isn't ALWAYS bad for a player to have multiple leaders"): Black's Gold General on 0 attacked, a replacement
        // ready; an enemy piece where the Silver General would attack it, it attacked by none; or Green left only weak
        // pieces to share, no heavy, no artillery, none near its promotion (the user, 2026-12-24: "its a different
        // story when all the pieces left are weak, far from promotion")
        SeatId green = new(2);
        SeatId red = new(1);
        (IRulesApplying rules, GameState state) = Replayed(
            "6db8d9d9.json",
            (_, _, action) => action.Kind == "promote-own"
                && action.Arguments["actor"] == "2"
                && action.Arguments["cell"] == "129",
            isFirst: true
        );
        PromotionAction promotion = rules.LegalActions(state).OfType<PromotionAction>().First(p => p.Cell.Value == 129);
        ImmutableList<Piece> reds = [.. state.Position.Occupants.Values.Where(piece => piece.Owner == red)];
        IEnumerable<GameState> placed = Enumerable.Range(0, 144)
            .Select(cell => new CellId(cell))
            .Where(cell => state.Position.PieceAt(cell) is null)
            .SelectMany(cell => reds.Select(piece => state with
            {
                Position = state.Position.Place(cell, piece with { Id = new PieceId(990) }),
            }));
        GameState changed = why switch
        {
            "its ally's leader attacked" => placed.First(each => IsAttackedBy(rules, each, red, 0)),
            "it would attack an enemy" => placed.First(each => IsSafeAttacker(rules, each, promotion, green)),
            _ => WeakOnly(rules, state, green),
        };
        DecisionRequest request = new(rules, changed, green, rules.LegalActions(changed));
        DecisionRequest unchanged = new(rules, state, green, rules.LegalActions(state));

        // Act
        bool splits = Playable.SplitsCommand(request, promotion);

        // Assert - as it does unchanged
        Assert.Equal((true, false), (Playable.SplitsCommand(unchanged, promotion), splits));
    }

    [Theory]
    [InlineData("a heavy")]
    [InlineData("an artillery piece")]
    [InlineData("a piece near its promotion")]
    [InlineData("a crowded board")]
    public void SplitsCommand_WhenAnArmyLeftWeakPiecesHasOneWorthSharing_HoldsThePromotionBack(string shared)
    {
        // Arrange - the same position (#787), Green left only weak pieces, and then one worth sharing with Black, its
        // ally, who commands it while it has no leader (the user, 2026-12-24: "A shared heavy or artillary which can be
        // moved by both players, to chase or avoid traps is incredibly powerful. Or sharing infantry in a pawn race
        // could make the difference"; "unless the board is crowded, in which case sharing the infantry or cavalry
        // will often be helpful")
        SeatId green = new(2);
        SeatId black = new(0);
        (IRulesApplying rules, GameState state) = Replayed(
            "6db8d9d9.json",
            (_, _, action) => action.Kind == "promote-own"
                && action.Arguments["actor"] == "2"
                && action.Arguments["cell"] == "129",
            isFirst: true
        );
        PromotionAction promotion = rules.LegalActions(state).OfType<PromotionAction>().First(p => p.Cell.Value == 129);
        GameState weak = WeakOnly(rules, state, green);
        ImmutableList<CellId> empty =
        [
            .. Enumerable.Range(0, 144)
                .Select(cell => new CellId(cell))
                .Where(cell => weak.Position.PieceAt(cell) is null),
        ];
        static Piece Of(SeatId seat, PieceKindId kind, int id) => new(new PieceId(id), kind, seat);
        GameState changed = shared switch
        {
            "a heavy" => Placed(weak, empty[0], Of(green, GrandLegionsRules.Heavies.First(), 990)),
            "an artillery piece" => Placed(weak, empty[0], Of(green, GrandLegionsRules.Artillery.First(), 990)),
            "a piece near its promotion" => empty
                .Select(cell => Placed(weak, cell, Of(green, GrandLegionsRules.Promotables.First(), 990)))
                .First(each => each.Position.Occupants.Any(occupant => occupant.Value.Id.Value == 990
                    && rules.StepsToPromotion(each, occupant.Key) <= Ending.PromotionInReach
                )),
            _ => empty
                .Take(72)
                .Select((cell, index) => (cell, index))
                .Aggregate(weak, (each, next) => Placed(
                    each,
                    next.cell,
                    weak.Position.Occupants.Values.First(piece => piece.Owner == black) with
                    {
                        Id = new PieceId(1000 + next.index),
                    }
                )),
        };
        DecisionRequest before = new(rules, weak, green, rules.LegalActions(weak));
        DecisionRequest request = new(rules, changed, green, rules.LegalActions(changed));

        // Act
        bool splits = Playable.SplitsCommand(request, promotion);

        // Assert - made with weak pieces alone, held back with one worth sharing
        Assert.Equal((false, true), (Playable.SplitsCommand(before, promotion), splits));
    }

    /// <summary><paramref name="state"/>, <paramref name="piece"/> on <paramref name="cell"/>.</summary>
    private static GameState Placed(GameState state, CellId cell, Piece piece) =>
        state with { Position = state.Position.Place(cell, piece) };

    /// <summary>
    /// The board with <paramref name="seat"/> left its piece on 129 and its weak pieces alone: no heavy, no artillery,
    /// none within reach of its promotion.
    /// </summary>
    private static GameState WeakOnly(IRulesApplying rules, GameState state, SeatId seat) =>
        state with
        {
            Position = new Position(
                state.Position.Occupants
                    .Where(occupant => occupant.Value.Owner != seat
                        || occupant.Key.Value == 129
                        || !(rules.IsHeavy(occupant.Value.Kind)
                            || rules.IsArtillery(occupant.Value.Kind)
                            || rules.StepsToPromotion(state, occupant.Key) <= Ending.PromotionInReach)
                    )
                    .ToImmutableDictionary()
            ),
        };

    /// <summary>Whether the piece placed, numbered 990, of <paramref name="seat"/>, attacks the cell.</summary>
    private static bool IsAttackedBy(IRulesApplying rules, GameState state, SeatId seat, int cell) =>
        rules.AttacksOf(state, seat).Any(attack => attack.Attacker.Id.Value == 990 && attack.Target.Value == cell);

    /// <summary>
    /// Whether the piece promoted then attacks the piece placed, numbered 990, attacked itself by no enemy.
    /// </summary>
    private static bool IsSafeAttacker(IRulesApplying rules, GameState state, PromotionAction promotion, SeatId seat)
    {
        GameState after = rules.ApplyLegal(state, promotion).State;
        IEnumerable<Attack> theirs = after.Seats
            .Where(each => !after.Teams.AreAllied(each.Id, seat))
            .SelectMany(each => rules.AttacksOf(after, each.Id));
        return rules.AttacksOf(after, seat).Any(attack => attack.From == promotion.Cell
                && after.Position.PieceAt(attack.Target)?.Id.Value == 990
            )
            && theirs.All(attack => attack.Target != promotion.Cell);
    }

    [Fact]
    public void Of_WhenAPromotedPieceWouldOnlyReachFurther_WaitsWithIt()
    {
        // Arrange - the small game of 2026-12-04: Musashi, Green, its Shogi Pawn just stepped onto d3, may make it a
        // Gold General, which reaches further, the user's pieces no nearer: no reason to promote now (the user,
        // 2026-12-27: "there should always be a reason, not 'just because I can'")
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "0b62c823.json",
            (_, action) => action.Kind == "promote-own" && action.Arguments["cell"] == "15"
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.DoesNotContain(playable, action => action is PromoteOwnAction { Cell.Value: 15 });
    }

    [Fact]
    public void Of_WhenAPromotedPieceWouldOnlyBeADearerTarget_WaitsWithIt()
    {
        // Arrange - the same position, a Yellow Rook set where it attacks the Pawn on d3: as a Gold General it would
        // only be dearer to lose (the user, 2026-12-04: "If it isn't a useful weapon, it is only a high value target!")
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "0b62c823.json",
            (_, action) => action.Kind == "promote-own" && action.Arguments["cell"] == "15"
        );
        Piece rook = new(new PieceId(99), new PieceKindId("rook"), Yellow);
        GameState attacked = Enumerable.Range(0, 36)
            .Select(cell => new CellId(cell))
            .Where(cell => state.Position.PieceAt(cell) is null)
            .Select(cell => state with { Position = state.Position.Place(cell, rook) })
            .First(each => rules.AttacksOf(each, Yellow).Any(attack =>
                attack.Target.Value == 15 && attack.Attacker.Id.Value == 99
            ));
        DecisionRequest request = new(rules, attacked, green, rules.LegalActions(attacked));
        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.DoesNotContain(playable, action => action is PromoteOwnAction { Cell.Value: 15 });
    }

    [Fact]
    public void Of_WhenAPromotionWouldGiveThePieceNothingMoreToDo_WaitsWithIt()
    {
        // Arrange - its Pawn may become a Horse or an Elephant, but no promoted piece attacks anything there
        DecisionRequest request = Ransoms.PromotingOwn();

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.DoesNotContain(playable, action => action is PromoteOwnAction);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Naresuan_WhenItsKnightWouldThreatenFromWhereItIsTakenFirst_DoesNotStepThere(int seed)
    {
        // Arrange - the user's large game of 2026-12-04: Naresuan, Green, twice stepped its Knight from cell 93 to 70,
        // attacked there and guarded by none, and lost it each time, for a threat the enemy never let it make
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "670d48b8.json",
            (rules, _, action) => action.Kind == "move"
                && rules.Parse(action) == new MoveAction(green, new CellId(93), new CellId(70)),
            isFirst: true
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));
        FamilyBot naresuan = FamilyBot.All(new Random(seed)).Single(family => family.Profile.Id == "naresuan");

        // Act
        GameAction action = await naresuan.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(
            (true, false),
            (
                request.LegalActions.Contains(new MoveAction(green, new CellId(93), new CellId(70))),
                action == new MoveAction(green, new CellId(93), new CellId(70))
            )
        );
    }

    [Fact]
    public void IsLopsided_WhenTheEnemysPiecesAreWorthMuchButDoLittle_IsSoToFinishItOff()
    {
        // Arrange - the user's report 1ed97ceb, 2026-12-31, game 21442daa: Red and Yellow, 120 on the board, against
        // Green's 82, four Guards and a General held near one another in its palace, and Black's nothing: worth more
        // than a quarter of theirs, but with few moves ("endgame needs to consider population count and composition,
        // not just piece value")
        (IRulesApplying rules, GameState state) = Replayed("21442daa.json", (_, _, _) => true);
        DecisionRequest request = new(rules, state, new SeatId(3), rules.LegalActions(state));

        // Act
        bool isLopsided = Endgame.IsLopsided(request, state);

        // Assert
        Assert.True(isLopsided);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void EscapeThreat_WhenAPieceStandsWhereAnEnemysPrisonerWouldEscapeTo_CountsItAtRisk(int cell, bool isAtRisk)
    {
        // Arrange - the user, 2026-12-04: bots move Rooks to the far edge, where "they park themselves where pieces
        // can escape to and get lost": Black's Boat, Yellow's prisoner, would escape to its corner, a1, taking what
        // stands there; Yellow's Elephant stands there, or beside it
        Chaturaji2027Rules rules = new();
        SeatId yellow = new(1);
        GameState start = rules.CreateInitialState();
        Piece boat = start.Position.PieceAt(new CellId(0))!;
        ImmutableDictionary<CellId, Piece> rest = start.Position.Occupants.RemoveRange([new CellId(0), new CellId(1)]);
        GameState state = start with
        {
            Position = new Position(rest).Place(
                new CellId(cell),
                new Piece(new PieceId(99), Chaturaji2027Pieces.Elephant, yellow)
            ),
            Prisoners = [new Prisoner(boat, yellow)],
        };

        // Act
        double threat = Careful.EscapeThreat(new DecisionRequest(rules, state, yellow, []), state);

        // Assert
        Assert.Equal(isAtRisk, threat > 0);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void EscapeThreat_WhenTheThronesOwnRajaIsAPrisoner_CountsItsEscapeOnlyWithDice(bool isDiceOff, bool isAtRisk)
    {
        // Arrange - the user, 2026-12-19: "when the raja is sitting on the throne, if the corresponding Raja is
        // captured, there is a ... chance if the player rolls the die, the raja will escape resulting in the sitting
        // raja being lost". Black's Raja on Yellow's throne, Yellow's Raja Black's prisoner; with no dice, no doubles
        Chaturaji2027Rules rules = new();
        SeatId black = new(0);
        SeatId yellow = new(1);
        GameState start = rules.CreateInitialState();
        Piece blacks = start.Position.PieceAt(rules.Thrones[black])!;
        Piece yellows = start.Position.PieceAt(rules.Thrones[yellow])!;
        ImmutableDictionary<CellId, Piece> rest =
            start.Position.Occupants.RemoveRange([rules.Thrones[black], rules.Thrones[yellow]]);
        GameState seated = start with
        {
            Position = new Position(rest).Place(rules.Thrones[yellow], blacks),
            Prisoners = [new Prisoner(yellows, black)],
        };
        GameState state = isDiceOff ? rules.WithoutDice(seated) : seated;

        // Act
        double threat = Careful.EscapeThreat(new DecisionRequest(rules, state, black, []), state);

        // Assert
        Assert.Equal(isAtRisk, threat > 0);
    }

    [Fact]
    public void Of_WhenAnEscapedPieceWouldBeTakenAtOnce_DoesNotLetItEscape()
    {
        // Arrange - the user's Chaturaji game of 2026-12-04: the user's Boat let escape into the corner, a1, from the
        // user's seat, where Yellow's Raja on b2 took it at once ("escaping the boat was entirely useless and just gave
        // the enemy points")
        SeatId seat = new(0);
        (IRulesApplying rules, GameState state) = Replayed(
            "cc0c5f71.json",
            (_, action) => action.Kind == "escape" && action.Arguments["actor"] == "0"
        );
        DecisionRequest request = new(rules, state, seat, rules.LegalActions(state));

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.Equal(
            (true, false),
            (
                request.LegalActions.Contains(new EscapeAction(seat, new PieceId(0), new CellId(0))),
                playable.Contains(new EscapeAction(seat, new PieceId(0), new CellId(0)))
            )
        );
    }

    [Fact]
    public void Of_WhenAnEnemyHoldsAnAllysThrone_LetsNoneOfThatAllysPiecesButItsLeaderEscape()
    {
        // Arrange - the same escape, the enemies that would take the Boat taken away, so that only the throne counts:
        // with Yellow's Raja on the user's throne, Yellow would move the Boat ("it is probably stupid to help an
        // ally's piece other than a raja escape while the allied throne is occupied"; Green's own Boat, which Yellow
        // could not move, might have escaped instead)
        SeatId green = new(2);
        EscapeAction boat = new(green, new PieceId(0), new CellId(0));
        (IRulesApplying rules, GameState played) = EscapedBoat();
        GameState escaped = rules.Apply(played, boat).State;
        GameState state = played with
        {
            Position = new Position(
                played.Position.Occupants.RemoveRange(
                    Careful.AttacksBy(
                            new DecisionRequest(rules, escaped, green, []),
                            escaped,
                            isAllied: false
                        )[boat.Home]
                        .Select(attack => attack.From)
                )
            ),
        };
        GameState occupied = state with
        {
            Position = state.Position.Place(
                rules.Thrones[new SeatId(0)],
                new Piece(new PieceId(99), Chaturaji2027Pieces.Raja, new SeatId(1))
            ),
        };
        bool IsOffered(GameState position) =>
            Playable.Of(new DecisionRequest(rules, position, green, rules.LegalActions(position))).Contains(boat);

        // Act
        (bool whenFree, bool whenOccupied) = (IsOffered(state), IsOffered(occupied));

        // Assert - free to let it escape while the throne is free; not once an enemy holds it
        Assert.Equal((true, false), (whenFree, whenOccupied));
    }

    [Fact]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Pythia_GuardingHerThrone_WhenAnAllysHorseGuardsItFromAnEnemyLeaderTwoStepsOff_LeavesItThere()
    {
        // Arrange - the user's report 02581a96 of 2026-12-06 (game ffd8fbd2, Chaturaji 2027): Green, Pythia, the
        // user's ally, moved the user's Horse from 50, where it guarded Green's throne on 60, with Red's Raja on 62,
        // two steps off; "I'm trying to guard her throne and she keeps moving my horse to where it is useless". The
        // first time; Pythia without the guard still does (2026-12-10)
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed(
            "ffd8fbd2.json",
            (rules, _, action) => action.Kind == "move"
                && rules.Parse(action) == new MoveAction(green, new CellId(50), new CellId(44)),
            isFirst: true
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        GameAction action = await new PythiaBot(new Random(1)) { GuardsThrone = true }
            .Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(new CellId(50), Assert.IsType<MoveAction>(action).From);
    }

    [Fact]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Pythia_WhenAnAllysElephantStandsGuardedByHerRaja_LeavesItThere()
    {
        // Arrange - the user's report 3788f725 of 2026-12-06 (game ffd8fbd2): Green, Pythia, moved the user's
        // Elephant from 35, beside her Raja on 43, to 32, where Red's Elephant, on 23, took it with its next turn's
        // two moves ("from where her king was defending it to somewhere it was defenseless and useless")
        SeatId green = new(2);
        GameAction blunder = new MoveAction(green, new CellId(35), new CellId(32));
        (IRulesApplying rules, GameState state) = Replayed("ffd8fbd2.json", green, 35, 32);
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        GameAction action = await new PythiaBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(blunder, action);
    }

    [Fact]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Tactician_WhenAnAllyWouldTakeTheRookThreateningIt_KeepsItsDragonHorseOutOfReach()
    {
        // Arrange - the user's report 970541ce of 2026-12-05 (game 01083099, Grand Legions): Green, Tactician, moved
        // its Dragon Horse from 41 to 27, where Red's Rook on 35 took it ("Why ... did green just suicide his dragon
        // horse"): looking ahead to the user about to move, it counted that Rook free to take the user's pieces first,
        // and drew it off with the Dragon Horse
        SeatId green = new(2);
        GameAction blunder = new MoveAction(green, new CellId(41), new CellId(27));
        (IRulesApplying rules, GameState state) = Replayed(
            "01083099.json",
            (rules, _, action) => action.Kind == "move" && rules.Parse(action) == blunder,
            isFirst: true
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        GameAction action = await new TacticianBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(blunder, action);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Oberon_WhenAnEnemyChancellorIsLeftBesideItsCourtier_TakesItRatherThanPlaceAHire(int seed)
    {
        // Arrange - the user's report 6cca5192 of 2026-12-11 (game 31b0e042, Grand Legions large): the user, on
        // Yellow's throne, moved Yellow's Chancellor to 130, beside Green's Courtier on 141; Green, Oberon, the user's
        // ally, placed a hired Gold General instead ("why ... did green escape a general instead of taking the ...
        // rook I put where it could easily take it")
        SeatId green = new(2);
        GameAction placed = new DeployAction(green, new PieceId(21), new CellId(143));
        GameAction taken = new MoveAction(green, new CellId(141), new CellId(130));
        (IRulesApplying rules, GameState state) = Replayed(
            "31b0e042.json",
            (rules, _, action) => action.Kind == "deploy" && rules.Parse(action) == placed,
            isFirst: true
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));
        FamilyBot oberon = FamilyBot.All(new Random(seed)).Single(family => family.Profile.Id == "oberon");

        // Act
        GameAction action = await oberon.Decide(request, this._cancellation);

        // Assert
        Assert.Equal((true, taken), (request.LegalActions.Contains(taken), action));
    }

    [Fact]
    public void RegentThreat_WhenRedsArmyMovesAgainOnYellowsTurn_SeesItsBishopSteppingUpToTakeGreensEvangelist()
    {
        // Arrange - the user's game of 2026-12-11 (31b0e042, report e88fcaa5), Green's turn over: Red's Bishop on k8,
        // Red's army moved on Yellow's turn too, may step to j9, which Green guards, then take Green's Evangelist on
        // its throne, l11, on Yellow's turn, before Green moves again; Black, moving between, guards neither
        (IRulesApplying rules, GameState state) = Replayed("31b0e042.json", new SeatId(3), 94, 105);
        SeatId green = new(2);
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        double threat = Careful.RegentThreat(
            request,
            state,
            Careful.AttacksBy(request, state, isAllied: false),
            Careful.AttacksBy(request, state, isAllied: true)
        );

        // Assert - the Evangelist, less the Bishop, as Green guards l11, as likely as the dice let it move twice
        PieceKindId bishop = new("bishop");
        double pace = Math.Min(1, rules.MovesPerTurn(bishop));
        Assert.Equal(
            (rules.KeepingWorthOf(GrandLegionsPieces.Evangelist) - rules.KeepingWorthOf(bishop)) * pace * pace,
            threat,
            9
        );
    }

    [Theory]
    [InlineData(61, 56, 1)]
    [InlineData(61, 56, 2)]
    [InlineData(61, 56, 3)]
    [InlineData(51, 42, 1)]
    [InlineData(51, 42, 2)]
    [InlineData(51, 42, 3)]
    public async Task Metis_WhenItCouldTakeACheaperPieceWhereItIsRetaken_DoesNotTradeDown(int from, int to, int seed)
    {
        // Arrange - the user's report c09bd335 of 2026-12-11 (game da968722, Chaturaji 2027): Green, Metis, the user's
        // ally, rolled 6 and 4, took Yellow's Boat on 56 with its Elephant, where Yellow's Elephant attacks it, then
        // Yellow's Horse on 42 with its Raja, where a Yellow Pawn attacks it ("Risking an elephant for boat is an even
        // bigger blunder than a raja for a horse!")
        SeatId green = new(2);
        GameAction traded = new MoveAction(green, new CellId(from), new CellId(to));
        (IRulesApplying rules, GameState state) = Replayed(
            "da968722.json",
            (rules, _, action) => action.Kind == "move" && rules.Parse(action) == traded,
            isFirst: true
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        GameAction action = await new MetisBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal((true, false), (request.LegalActions.Contains(traded), action == traded));
    }

    [Theory]
    [InlineData("sage", 1)]
    [InlineData("sage", 2)]
    [InlineData("metis", 1)]
    [InlineData("metis", 2)]
    public async Task Bot_WhenItsRegentIsAttacked_DoesNotLeaveItToTakeAnEnemyLeader(string bot, int seed)
    {
        // Arrange - the user's report c5538e91 of 2026-12-31 (game b3f81814, Chaturaji 2027): Green, Sage, the user's
        // ally and regent of Black, which had no Raja left, took Red's Raja on 39 with its Horse from 45, leaving its
        // own Raja on 43 attacked: "taking red's king gives yellow a regency, whereas loosing the green king loses its
        // regency"
        SeatId green = new(2);
        GameAction taken = new MoveAction(green, new CellId(45), new CellId(39));
        (IRulesApplying rules, GameState state) = Replayed("b3f81814.json", green, 45, 39);
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));
        IBotPlaying player = bot == "sage" ? new SageBot(new Random(seed)) : new MetisBot(new Random(seed));

        // Act
        GameAction action = await player.Decide(request, this._cancellation);

        // Assert
        Assert.Equal((true, false), (request.LegalActions.Contains(taken), action == taken));
    }

    [Theory]
    [InlineData("sage", 1)]
    [InlineData("sage", 2)]
    [InlineData("metis", 1)]
    [InlineData("metis", 2)]
    public async Task Bot_WhenItsTeamTrailsOnPoints_DoesNotSimplifyByTradingDown(string bot, int seed)
    {
        // Arrange - the user's report 0af3ba87 of 2026-12-31 (game b3f81814, Chaturaji 2027): Green, Sage, the user's
        // ally, no Raja left on the board and a 3 rolled, took Yellow's Horse on 42 with its Elephant from 10, where
        // Yellow's Pawn on 49 takes it back: "after which our team has no hope"; a board a little ahead, the team
        // trailing on points ("It probably isn't a good idea to simplify the position when trailing")
        SeatId green = new(2);
        GameAction traded = new MoveAction(green, new CellId(10), new CellId(42));
        (IRulesApplying rules, GameState state) = Replayed("b3f81814-0af3ba87.json", green, 10, 42);
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));
        IBotPlaying player = bot == "sage" ? new SageBot(new Random(seed)) : new MetisBot(new Random(seed));

        // Act
        GameAction action = await player.Decide(request, this._cancellation);

        // Assert
        Assert.Equal((true, false), (request.LegalActions.Contains(traded), action == traded));
    }

    /// <summary>The user's Chaturaji game of 2026-12-04 (cc0c5f71), just before Green let the Boat escape.</summary>
    private static (IRulesApplying Rules, GameState State) EscapedBoat() =>
        Replayed("cc0c5f71.json", (_, action) => action.Kind == "escape" && action.Arguments["actor"] == "2");

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ValueOf_WhenGreenMayConvertRedsNightriderOrTakeIt_RanksConvertingFirstWithManpowerOrNot(
        bool manpower,
        bool isConvertingFirst
    )
    {
        // Arrange - the user's report 13a07656 of 2026-12-11 (game 31b0e042, Grand Legions large): Oberon took Red's
        // Nightrider on k11 with its Courtier from l10, when its Courtier i10 to j11 would have converted it ("a
        // relatively powerful piece which would have been more useful as part of our army then sitting in prison");
        // ranked first only with Manpower until a conversion scored half the points of the capture (2026-12-26)
        SeatId green = new(2);
        GameAction taken = new MoveAction(green, new CellId(119), new CellId(130));
        GameAction converting = new MoveAction(green, new CellId(116), new CellId(129));
        (IRulesApplying rules, GameState state) = Replayed(
            "31b0e042.json",
            (rules, _, action) => action.Kind == "move" && rules.Parse(action) == taken,
            isFirst: true
        );
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));
        SageWeights learned = SageWeights.Learned.GetValueOrDefault(rules.Id, SageWeights.Default);
        SageWeights weights = learned with { Hunting = learned.Hunting with { Manpower = manpower } };

        // Act
        double takes = Appraisal.ValueOf(request, rules.Apply(state, taken).State, weights);
        double converts = Appraisal.ValueOf(request, rules.Apply(state, converting).State, weights);

        // Assert
        Assert.Equal(
            (true, isConvertingFirst),
            (request.LegalActions.Contains(converting), converts > takes)
        );
    }

    [Theory]
    [InlineData(1)] // one seed: each took a minute (2026-12-30)
    [Trait(Slow.Name, Slow.Value)]
    public async Task Metis_WhenAnAllysBishopCouldTakeAMinisterAttackedThreeTimes_LeavesIt(int seed)
    {
        // Arrange - the user's report ccd533f0 of 2026-12-06 (game d4a0f510, Grand Legions large): Metis, Green,
        // moving the user's army, took Yellow's Minister (5) with the user's Bishop (12) from 77 to 110, where Yellow's
        // Minister and Chancellor and Red's Dragon Horse attacked it; Red's Dragon Horse took it ("WTF did Metis
        // sacrifice my bishop for a minister?")
        GameAction sacrifice = new MoveAction(Green, new CellId(77), new CellId(110));
        (IRulesApplying rules, GameState state) = Replayed(
            "d4a0f510.json",
            (rules, _, action) => action.Kind == "move" && rules.Parse(action) == sacrifice,
            isFirst: true
        );
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        MetisBot metis = new(new Random(seed));

        // Act
        GameAction action = await metis.Decide(request, this._cancellation);

        // Assert
        Assert.Equal((true, false), (request.LegalActions.Contains(sacrifice), action == sacrifice));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Palamedes_WhenItsAllysTaflPiecesMayStillTakeByCustody_ProposesNoEnd(int seed)
    {
        // Arrange - the user's report fdd33720 of 2026-12-06 (game 001c0f4e, Grand Legions large): Palamedes, Red,
        // one of its two Kings taken, 13 points to 143, proposed ending the game after 25 actions ("Why did Palamedes
        // give up so soon?"), as if its ally Ragnar's Tafl King and eight Swedes, free to move, could take nothing
        SeatId red = new(3);
        (IRulesApplying rules, GameState state) = Replayed(
            "001c0f4e.json",
            (_, action) => action.Kind == "propose-end"
        );
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));
        FamilyBot palamedes = FamilyBot.All(new Random(seed)).Single(bot => bot.Profile.Id == "palamedes");

        // Act
        GameAction action = await palamedes.Decide(request, this._cancellation);

        // Assert
        Assert.IsNotType<ProposeEndAction>(action);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Palamedes_WhenItsLeaderIsTakenButItsAllysTaflArmyIsWhole_ProposesNoEnd(int seed)
    {
        // Arrange - the user's report 3ec50558 of 2026-12-25 (game f4d14b27, Grand Legions large): Palamedes, Red, its
        // Turkish King taken on its throne, proposed ending the game after 27 actions, its team behind 88 to 114, and
        // every seat agreed: "its teammate has a leader and lot of heavies and both of them have the rare ability to
        // take multiple pieces at once ... most of Palamedes army is still intact"
        SeatId red = new(3);
        (IRulesApplying rules, GameState state) = Replayed(
            "f4d14b27.json",
            (_, action) => action.Kind == "propose-end"
        );
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));
        FamilyBot palamedes = FamilyBot.All(new Random(seed)).Single(bot => bot.Profile.Id == "palamedes");

        // Act
        GameAction action = await palamedes.Decide(request, this._cancellation);

        // Assert
        Assert.IsNotType<ProposeEndAction>(action);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Pythia_WhenItCommandsItsAllysBoat_DoesNotPutItWhereAnEnemyTakesItFree(int seed)
    {
        // Arrange - the user's report 3fec1fe8, #883, 2026-12-28, game 8185258f (Chaturaji 2027): Green, Pythia,
        // moving Black's army, put Black's Boat 36 to 18, where Yellow's Elephant on 16, which Red then commanded,
        // took it for nothing: "Why ... did green just put my boat back where yellow would take it for free"
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed("8185258f.json", green, 36, 18);
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        GameAction action = await new PythiaBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(new MoveAction(green, new CellId(36), new CellId(18)), action);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Pythia_WhenItsAllysElephantCanTakeARajaAndBeTakenBack_DoesNotSpendIt(int seed)
    {
        // Arrange - the user's report #882, game 8185258f (Chaturaji 2027): Green, Pythia, moving Black's army, took
        // Yellow's Raja on 16 with Black's Elephant from 0; Red, Yellow's regent then, moved first and took the
        // Elephant back: "having an elephant on the board is more valuable than a king on the board"
        SeatId green = new(2);
        (IRulesApplying rules, GameState state) = Replayed("8185258f.json", green, 0, 16);
        DecisionRequest request = new(rules, state, green, rules.LegalActions(state));

        // Act
        GameAction action = await new PythiaBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(new MoveAction(green, new CellId(0), new CellId(16)), action);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Athena_WhenAnEnemyPawnMayPromoteToTakeItsElephant_DoesNotLeaveItThere(int seed)
    {
        // Arrange - the user's report 47d87e9a, as below: Athena, Yellow, stepped a Pawn 44 to 45, its Elephant left
        // on 42, where Black's Pawn on 56, promoting to a Boat, took it
        SeatId yellow = new(1);
        (IRulesApplying rules, GameState state) = Replayed("863ad971.json", yellow, 44, 45);
        DecisionRequest request = new(rules, state, yellow, rules.LegalActions(state));

        // Act
        GameAction action = await new AthenaBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.NotEqual(new MoveAction(yellow, new CellId(44), new CellId(45)), action);
    }

    [Fact]
    public void PromotionThreat_WhenAnEnemyPawnWaitsOnItsLastRowToPromote_CountsWhatItWouldTake()
    {
        // Arrange - the user's report 47d87e9a of 2026-12-26 (game 863ad971, Chaturaji 2027): "yellow should have
        // realized I had an unpromoted pawn that I could promote to a boat on my next move to capture its rook".
        // Yellow, Athena, stepped a Pawn 44 to 45, its Elephant left on 42; Black's Pawn on 56, on its last row with
        // five promotions open, became a Boat and took the Elephant. Red, Sage, Yellow's ally, passed just before
        // Black moved: Black would move before either moved again
        SeatId red = new(3);
        (IRulesApplying rules, GameState state) = Replayed(
            "863ad971.json",
            (_, action) => action.Kind == "pass" && action.Arguments[ActionDescriptor.ActorArgument] == "3"
        );
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));

        // Act
        double threat = Careful.PromotionThreat(request, state, Careful.AttacksBy(request, state, isAllied: true));

        // Assert - the Elephant, which a Boat would take; it was none, the Pawn left out as if it had promoted
        // already, and a Pawn promoting was judged only as the kind reaching farthest
        Assert.Equal(4, threat, 9);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Tactician_WhenItsAllysOthelloPiecesMayStillConvert_ProposesNoEnd(int seed)
    {
        // Arrange - the user's report e6ec69fa of 2026-12-25 (game 499eaacf, Grand Legions large): "Yellow and red
        // agreed to end the game too soon again". Black, Tactician, proposed it, its team behind 132 to 151, as if its
        // ally Desdemona's Missionary and Witnesses, which convert and never capture, could win nothing; Yellow and
        // Red, ahead, agreed, winning
        SeatId black = new(0);
        (IRulesApplying rules, GameState state) = Replayed(
            "499eaacf.json",
            (_, action) => action.Kind == "propose-end"
        );
        DecisionRequest request = new(rules, state, black, rules.LegalActions(state));

        // Act
        GameAction action = await new TacticianBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.IsNotType<ProposeEndAction>(action);
    }

    [Fact]
    public void CustodyThreat_WhenAnAmazonTakesATaflKingAmongSwedes_CountsTheCustodyThatTakesIt()
    {
        // Arrange - the user's report de10137f of 2026-12-25 (game 499eaacf, Grand Legions large): "Black Amazon should
        // have ran away while it still had an exit rather than dug in where it could be captured". Black's Amazon,
        // from 96, took Ragnar's Tafl King on 108, a Swede above it on 120; Ragnar's Swede on 84, stepping to 96, held
        // it in custody against that Swede. Without the Swede on 120, none could, and only a lesser piece of Black's
        // elsewhere is left to custody
        SeatId black = new(0);
        (IRulesApplying rules, GameState replayed) = Replayed("499eaacf.json", black, 96, 108);
        GameState partnerless = replayed with
        {
            Position = new Position(replayed.Position.Occupants.Remove(new CellId(120))),
        };
        int amazon = rules.KeepingWorthOf(replayed.Position.PieceAt(new CellId(96))!.Kind);

        // Act
        int custody = CustodyAfterTheTaking(rules, replayed);
        int unpartnered = CustodyAfterTheTaking(rules, partnerless);

        // Assert
        Assert.Equal(amazon, custody);
        Assert.InRange(unpartnered, 0, amazon - 1);
    }

    [Fact]
    public void CustodyChance_WhenAnAmazonTakesATaflKingAmongSwedes_CountsTheCustodyRagnarCouldClose()
    {
        // Arrange - the mirror of the user's report de10137f of 2026-12-25 (game 499eaacf, Grand Legions large): once
        // Black's Amazon has taken Ragnar's Tafl King on 108, Ragnar's Swede on 84, stepping to 96, could hold it in
        // custody against the Swede on 120, a chance for Ragnar's team; without the Swede on 120, it could not
        SeatId black = new(0);
        (IRulesApplying rules, GameState replayed) = Replayed("499eaacf.json", black, 96, 108);
        GameState partnerless = replayed with
        {
            Position = new Position(replayed.Position.Occupants.Remove(new CellId(120))),
        };
        double amazon = Careful.ConversionShare * rules.KeepingWorthOf(replayed.Position.PieceAt(new CellId(96))!.Kind);

        // Act
        double chance = CustodyChanceAfterTheTaking(rules, replayed);
        double unpartnered = CustodyChanceAfterTheTaking(rules, partnerless);

        // Assert
        Assert.Equal(amazon, chance);
        Assert.InRange(unpartnered, 0, amazon - 1);
    }

    /// <summary>What custody could take for Ragnar's team once Black's Amazon has taken on 108 from 96.</summary>
    private static double CustodyChanceAfterTheTaking(IRulesApplying rules, GameState before)
    {
        SeatId black = new(0);
        GameState after = rules.ApplyLegal(before, new MoveAction(black, new CellId(96), new CellId(108))).State;
        SeatId ragnar = after.Position.PieceAt(new CellId(84))!.Owner;
        DecisionRequest request = new(rules, after, ragnar, rules.LegalActions(after));
        return Careful.CustodyChance(request, after, Careful.AttacksBy(request, after, isAllied: true));
    }

    [Fact]
    public void ConversionChance_WhenAWitnessMayCloseALineOnSwedes_CountsOnlyWithItsPartner()
    {
        // Arrange - the user's report aa43889f of 2026-12-25 (game 499eaacf, Grand Legions large): Desdemona's
        // Witnesses wandered, every move of theirs worth the same as standing still, what the team could convert next
        // counted nowhere. Her Witness has come to 89, beside Ragnar's Swedes on 88 and 87; another of hers on 74
        // could step to 86 and close the line; alone, it converts nothing
        (IRulesApplying rules, GameState before) = Replayed("499eaacf.json", Green, 78, 89);
        GameState moved = rules.ApplyLegal(before, new MoveAction(Green, new CellId(78), new CellId(89))).State;
        Piece witness = moved.Position.PieceAt(new CellId(89))!;
        GameState partnered = Placed(moved, new CellId(74), witness with { Id = new PieceId(999) });
        int swede = rules.KeepingWorthOf(moved.Position.PieceAt(new CellId(88))!.Kind);

        // Act
        (double Partnered, double Alone) chances = (ChanceOf(rules, partnered), ChanceOf(rules, moved));

        // Assert
        Assert.Equal((Careful.ConversionShare * Careful.ConversionCost * swede, 0d), chances);
    }

    [Fact]
    public void ConverterSteps_WhenAPieceArrivesBesideTheSwedes_CountsItAPartnerOnlyIfDesdemonasOwn()
    {
        // Arrange - game 499eaacf, as above: Desdemona's Witness on 89, beside Ragnar's Swedes; on 74, beside them
        // too, a piece of hers that is no Othello piece, which closes the line, or the same piece of her ally's, which
        // does not (the user, 2026-12-26: "We allow conversions when the other piece is not an Othello piece, but it
        // must be a piece of the same color"; "conversion should not work between 2 color-mismatched pieces even if
        // they are allies")
        (IRulesApplying rules, GameState before) = Replayed("499eaacf.json", Green, 78, 89);
        GameState moved = rules.ApplyLegal(before, new MoveAction(Green, new CellId(78), new CellId(89))).State;
        Piece swede = moved.Position.PieceAt(new CellId(88))!;
        GameState partnered = Placed(moved, new CellId(74), swede with { Id = new PieceId(999), Owner = Green });
        GameState mismatched =
            Placed(moved, new CellId(74), swede with { Id = new PieceId(999), Owner = new SeatId(0) });

        // Act
        (int alone, int together, int apart) =
            (StepsOf(rules, moved), StepsOf(rules, partnered), StepsOf(rules, mismatched));

        // Assert
        Assert.Equal((true, alone), (together < alone, apart));
    }

    [Theory]
    [InlineData(true, "green", 0)]
    [InlineData(false, "green", 1)]
    [InlineData(true, "black", 1)]
    public void Exposure_WhenTheTakerOfBaitWouldBeConverted_CountsTheBaitGuardedOnlyIfLuring(
        bool lures,
        string closer,
        int exposure
    )
    {
        // Arrange - game 499eaacf's seats on a board otherwise empty: Desdemona's Witness, her Pawn beside it, an empty
        // cell, and a second Witness, hers or her ally's, which could step in to close the line; Yellow's Rook three
        // cells off, attacking the Pawn. Witnesses take nothing, so nothing takes back; but the Rook, taking, stands
        // between Witnesses (the user, 2026-12-26: "bots should consider sacrificing some of these as bate so that
        // they can use other pieces to perform the conversions"; and "conversion should not work between 2
        // color-mismatched pieces even if they are allies")
        (IRulesApplying rules, GameState before) = Replayed("499eaacf.json", Green, 78, 89);
        CellId witness = new(89);
        CellId pawn = rules.Topology.Step(witness, new Direction(1, 0))!.Value;
        CellId gap = rules.Topology.Step(pawn, new Direction(1, 0))!.Value;
        CellId partner = rules.Topology.Step(gap, new Direction(1, 0))!.Value;
        CellId rook = Enumerable.Range(0, 3)
            .Aggregate(pawn, (cell, _) => rules.Topology.Step(cell, new Direction(0, 1))!.Value);
        GameState state = before with
        {
            Position = new Position(
                ImmutableDictionary<CellId, Piece>.Empty
                    .Add(witness, new Piece(new PieceId(991), GrandLegionsPieces.Witness, Green))
                    .Add(pawn, new Piece(new PieceId(992), GrandLegionsPieces.WesternPawn, Green))
                    .Add(
                        partner,
                        new Piece(new PieceId(993), GrandLegionsPieces.Witness, closer == "green" ? Green : new(0))
                    )
                    .Add(rook, new Piece(new PieceId(994), GrandLegionsPieces.Rook, Yellow))
            ),
        };
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));

        // Act
        int counted = Careful.Exposure(
            request,
            state,
            Careful.AttacksBy(request, state, isAllied: false),
            Careful.AttacksBy(request, state, isAllied: true),
            lures: lures
        );

        // Assert
        Assert.Equal(exposure * rules.KeepingWorthOf(GrandLegionsPieces.WesternPawn), counted);
    }

    /// <summary>The steps Green's converters and their partners need to hold an enemy piece between them.</summary>
    private static int StepsOf(IRulesApplying rules, GameState state) =>
        Careful.ConverterSteps(new DecisionRequest(rules, state, Green, rules.LegalActions(state)), state);

    [Theory]
    [InlineData(0d, false)]
    [InlineData(1d, true)]
    public async Task Decide_WhenDesdemonaHasOnlyQuietWitnessMoves_DrawsThemNearerOnlyIfConverging(
        double converges,
        bool movesAWitness
    )
    {
        // Arrange - the user's report 32b59836 of 2026-12-25 (game 17084401, Grand Legions large): "Why are yellow and
        // green both staying out of the game?" By action 185 Green, Desdemona, had moved her own Witnesses twice; there
        // she passed, every move of a Witness worth no more than standing still, as a Witness attacks nothing
        (IRulesApplying rules, GameState before) = Replayed(
            "17084401.json",
            (rules, action) => action.Kind == "pass" && rules.Parse(action).Actor == Green
        );
        // converging alone: development, which draws them out too, aside
        SageWeights Converging(SageWeights weights) =>
            weights with { Hunting = weights.Hunting with { Converges = converges, Develops = 0 } };
        FamilyBot desdemona = FamilyBot.All(new Random(1)).Single(bot => bot.Profile.Id == "desdemona").PlayingAs(
            new SageBot(
                new Random(1),
                Converging(SageWeights.Default),
                SageWeights.Learned.ToImmutableDictionary(learned => learned.Key, learned => Converging(learned.Value))
            )
        );

        // Act
        GameAction decided = await desdemona.Decide(
            new DecisionRequest(rules, before, Green, rules.LegalActions(before)),
            TestContext.Current.CancellationToken
        );

        // Assert - not converging, a Witness moves only to keep a piece out of reach of a piece Red and Yellow both
        // move before Green's next turn (Playable.Undoubled): standing still there leaves 70 at stake, any move kept 21
        DecisionRequest request = new(rules, before, Green, rules.LegalActions(before));
        bool isWitness = decided is MoveAction move && before.Position.PieceAt(move.From) is { } piece
            && piece.Owner == Green && rules.IsConverter(piece.Kind);
        bool isRescue = Careful.DoubledStakeOf(request, rules.ApplyLegal(before, decided).State)
            < Careful.DoubledStakeOf(request, rules.ApplyLegal(before, new PassAction(Green)).State);
        Assert.True(movesAWitness ? isWitness : !isWitness || isRescue, $"{decided}");
    }

    /// <summary>What Green's team could convert next, as a chance.</summary>
    private static double ChanceOf(IRulesApplying rules, GameState state) =>
        Careful.ConversionChance(new DecisionRequest(rules, state, Green, rules.LegalActions(state)), state);

    /// <summary>What custody could take of Black's team once its Amazon has taken on 108 from 96.</summary>
    private static int CustodyAfterTheTaking(IRulesApplying rules, GameState before)
    {
        SeatId black = new(0);
        DecisionRequest request = new(rules, before, black, rules.LegalActions(before));
        GameState after = rules.ApplyLegal(before, new MoveAction(black, new CellId(96), new CellId(108))).State;
        return Careful.CustodyThreat(request, after, Careful.AttacksBy(request, after, isAllied: false));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AnswerTo_WhenASwedeCanCloseCustodyOnlyWithAPartnerAlreadyBeyond_HopesOnlyWithThatPartner(
        bool partnered,
        bool proposes
    )
    {
        // Arrange - game f4d14b27 (report 3ec50558) at Palamedes' proposal, its own army and its ally's gone but one
        // Swede on 89; Green's Witness on 102, which the Swede, stepping to 101, holds against a Swede on 103, if one
        // stands there; no other piece of the team could come to 103
        SeatId red = new(3);
        (IRulesApplying rules, GameState replayed) = Replayed(
            "f4d14b27.json",
            (_, action) => action.Kind == "propose-end"
        );
        Piece swede = replayed.Position.Occupants.Values.First(piece => piece.Kind.Value == "swede");
        ImmutableList<(CellId Cell, Piece Piece)> swedes =
        [
            (new CellId(89), swede),
            .. partnered
                ? [(new CellId(103), swede with { Id = new PieceId(999) })]
                : ImmutableList<(CellId, Piece)>.Empty,
        ];
        Position position = swedes.Aggregate(
            new Position(replayed.Position.Occupants.RemoveRange(
                replayed.Position.Occupants
                    .Where(occupant => occupant.Value.Owner == red || occupant.Value.Owner == Yellow)
                    .Select(occupant => occupant.Key)
            )),
            (sofar, each) => sofar.Place(each.Cell, each.Piece)
        );
        GameState state = replayed with { Position = position };
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));

        // Act
        GameAction? action = Ending.AnswerTo(request);

        // Assert
        Assert.Equal(proposes, action is ProposeEndAction);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Palamedes_WhenItsAllyProposesEndingAGameItsWholeCheckersArmyTrails_Refuses(int seed)
    {
        // Arrange - the user's report f7c8f376 of 2026-12-12 (game 346a6d20, Grand Legions small): Morpheus, Red, its
        // King taken, proposed ending the game; Palamedes, Yellow, Red's ally, agreed, "even though it still had most
        // of its army intact". The game's moves no longer play under today's rules (its first, a lifted Knightrider's,
        // moved as the Knightrider then did), so its position is kept, not its moves: the armies it was dealt, Yellow's
        // Checkers army whole, Red's Tafl King taken by Green, Yellow's team behind by 50, and Red's proposal put to
        // Yellow
        SeatId red = new(3);
        (IRulesApplying rules, GameState dealt) =
            Replayed("346a6d20.json", (_, _, action) => action.Kind == "dice", isFirst: true);
        CellId redKing = new(5);
        GameState state = dealt with
        {
            Position = new Position(dealt.Position.Occupants.Remove(redKing)),
            Prisoners = [new Prisoner(dealt.Position.PieceAt(redKing)!, Green)],
            Scores = ImmutableDictionary<SeatId, int>.Empty
                .Add(new SeatId(0), 10)
                .Add(Yellow, 30)
                .Add(Green, 70)
                .Add(red, 0),
            DecidingSeat = Yellow,
            AwaitedDice = null,
            Proposal = new EndProposal(red, false, red, null),
        };
        DecisionRequest request = new(rules, state, Yellow, rules.LegalActions(state));
        FamilyBot palamedes = FamilyBot.All(new Random(seed)).Single(bot => bot.Profile.Id == "palamedes");

        // Act
        GameAction action = await palamedes.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new AnswerEndAction(Yellow, false), action);
    }

    [Theory]
    [InlineData(45, 70d / 9)]
    [InlineData(47, 0)]
    public void TrapThreat_WhenRedsKingFleesToTwoStepsFromGreensDragonHorse_CountsTheHorsesDouble(
        int fled,
        double expected
    )
    {
        // Arrange - the user's report 8d8fc4f7 of 2026-12-05 (game 01083099, Grand Legions medium): Green's Dragon
        // Horse stepped to 47, beside Red's King on 46; Naresuan, Red, fled to 45 rather than take it, and the user,
        // Black, took the King on 45 with that Horse on a double. Black's reply foreseen, the Dragon King to 7, leaves
        // Yellow, Red's ally, to move, then Green, then Red: each step of the Horse's to attack the King on 45 is
        // beside it, so that the King could take it, but not before both dice naming the Horse (a ninth) let it take
        // the King (70); on 47, the Horse taken, no such step
        SeatId red = new(3);
        SeatId black = new(0);
        (IRulesApplying rules, GameState state) = Replayed("01083099.json", red, 46, 45);
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));
        MoveAction flight = new(red, new CellId(46), new CellId(fled));
        GameState moved = Settled(rules, rules.ApplyLegal(state, flight).State);
        MoveAction reply = new(black, new CellId(4), new CellId(7));
        GameState replied = Settled(rules, rules.ApplyLegal(moved, reply).State);

        // Act
        double threat = Careful.TrapThreat(
            request,
            replied,
            Careful.AttacksBy(request, replied, isAllied: false),
            Careful.AttacksBy(request, replied, isAllied: true)
        );

        // Assert
        Assert.Equal(expected, threat, 9);
    }

    [Fact]
    public void Exposure_WhenRedsKingTakesTheDragonHorseAndSavesSurely_CountsTheKingSavedFromBlacksDragonKing()
    {
        // Arrange - report 8d8fc4f7, as above: Red's King takes Green's Dragon Horse on 47; Black's reply foreseen,
        // its Dragon King to 7, puts the King in its line, but Red moves before Black and may always move the King, by
        // a deliberate move (rules.md §4), where the dice let it a third of the time less (70, the King)
        SeatId red = new(3);
        SeatId black = new(0);
        (IRulesApplying rules, GameState state) = Replayed("01083099.json", red, 46, 45);
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));
        GameState moved =
            Settled(rules, rules.ApplyLegal(state, new MoveAction(red, new CellId(46), new CellId(47))).State);
        GameState replied =
            Settled(rules, rules.ApplyLegal(moved, new MoveAction(black, new CellId(4), new CellId(7))).State);
        ILookup<CellId, Attack> theirs = Careful.AttacksBy(request, replied, isAllied: false);
        ILookup<CellId, Attack> ours = Careful.AttacksBy(request, replied, isAllied: true);

        // Act
        (int dice, int surely) = (
            Careful.Exposure(request, replied, theirs, ours),
            Careful.Exposure(request, replied, theirs, ours, savesSurely: true)
        );

        // Assert
        Assert.True(dice - surely >= 20, $"by the dice {dice}, surely {surely}");
    }

    [Fact]
    public void Exposure_WhenAWitnessComesBesideTheChancellorAndSavesFromConversion_CountsItFledFromGreen()
    {
        // Arrange - the user's report aff40b96 of 2026-12-26 (game f6faa162, Grand Legions large): "Why did red mov its
        // chancellor away from the green rook, rather than taking the green rook?" Red's Chancellor takes the Rook on
        // 70; Black and Yellow pass; Green's Witness to 83 leaves its Pilgrim, 80 to 57, to convert the Chancellor
        // between them, on Green's next turn: but Red moves before then, and may step aside, by a deliberate move
        // (rules.md §4), where the dice would let the Chancellor move but rarely
        SeatId red = new(3);
        (IRulesApplying rules, GameState state) = Replayed("f6faa162.json", red, 58, 33);
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));
        GameState replied = new[] { new SeatId(0), new SeatId(1) }.Aggregate(
            Settled(rules, rules.ApplyLegal(state, new MoveAction(red, new CellId(58), new CellId(70))).State),
            (sofar, seat) => Settled(rules, rules.ApplyLegal(sofar, new PassAction(seat)).State)
        );
        // judged as Green's move leaves it, Green's turn spent, as a search judges it, Red next
        replied = rules.ApplyLegal(replied, new MoveAction(Green, new CellId(94), new CellId(83))).State;
        ILookup<CellId, Attack> theirs = Careful.AttacksBy(request, replied, isAllied: false);
        ILookup<CellId, Attack> ours = Careful.AttacksBy(request, replied, isAllied: true);
        int conversion = Careful.ConversionCost * rules.KeepingWorthOf(replied.Position.PieceAt(new CellId(70))!.Kind);

        // Act
        (int feared, int fled) = (
            Careful.Exposure(request, replied, theirs, ours),
            Careful.Exposure(request, replied, theirs, ours, savesSurely: true, savesFromConversion: true)
        );

        // Assert
        Assert.Equal(Green, replied.DecidingSeat);
        Assert.True(feared - fled >= conversion / 2, $"feared {feared}, fled {fled}, the conversion {conversion}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Decide_WhenATakingIsAttackedButItsTakerMovesOnInTheTurn_TakesBothPieces(bool isTactician)
    {
        // Arrange - the user's report 062a2612 of 2026-12-26 (game f4778b36, Chaturaji 2027): Green, Tactician, its
        // Elephant on a7 and two moves to make, went a7 to a8 and took Yellow's Elephant on c8: "Green should have gone
        // rook to c7 and then to c8 to take both the pawn and the rook, rather than just the rook". Taking the Pawn on
        // c7, attacked, was dropped as trading down, though the Elephant would go on to c8 in the same turn
        (IRulesApplying rules, GameState state) = Replayed("f4778b36.json", Green, 48, 56);
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        IBotPlaying bot = isTactician ? new TacticianBot(new Random(1)) : new SageBot(new Random(1));

        // Act
        GameAction decided = await bot.Decide(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new MoveAction(Green, new CellId(48), new CellId(50)), decided);
    }

    [Fact]
    public void ValueOf_WhenControlling_RanksTuckingTheChancellorAwayBelowEveryOpenQuietMove()
    {
        // Arrange - report aff40b96, as above, and the user, 2026-12-26: Red's move "hid the chancellor away behind
        // all its red pieces where it could no longer easily move to attack other pieces"; with area control
        // (Hunting.Controls), 58 to 33 controls 29 cells, its open moves 33 to 39
        SeatId red = new(3);
        (IRulesApplying rules, GameState state) = Replayed("f6faa162.json", red, 58, 33);
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));
        SageWeights learned = SageWeights.Learned.GetValueOrDefault(rules.Id, SageWeights.Default);
        SageWeights controlling = learned with { Hunting = learned.Hunting with { Controls = 1 } };
        double ValueOf(int to, SageWeights weights) => Appraisal.ValueOf(
            request,
            rules.ApplyLegal(state, new MoveAction(red, new CellId(58), new CellId(to))).State,
            weights
        );
        int[] open = [44, 54, 55, 57];

        // Act
        (double tucked, double opened) = (ValueOf(33, controlling), open.Min(to => ValueOf(to, controlling)));
        (double tuckedBefore, double openedBefore) = (ValueOf(33, learned), open.Min(to => ValueOf(to, learned)));

        // Assert
        Assert.True(tucked < opened, $"tucked away {tucked}, open at least {opened}");
        Assert.True(tuckedBefore > openedBefore, $"without control, tucked {tuckedBefore}, open {openedBefore}");
    }

    [Fact]
    public void ValueOf_WhenMetisControls_RanksDevelopingItsOwnPiecesAboveShufflingItsAllysDragonHorse()
    {
        // Arrange - the user's report c462e3ed of 2026-12-26 (game 9c2b9a7c, Grand Legions large): "Why is Metis
        // staying out of the game?" Metis, Green, commanding Black's army too, had made 10 of its 18 moves with
        // Black's pieces, and 14 of its 16 pieces never left home: a quiet move of its own scored no more than one of
        // Black's Dragon Horse. With area control, its own Amazon's and Cannon's best come first
        ActionDescriptor? last = null;
        (IRulesApplying rules, GameState before) = Replayed("9c2b9a7c.json", (_, _, action) =>
        {
            last = action;
            return true;
        });
        GameState state = rules.ApplyLegal(before, rules.Parse(last!)).State;
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        SageWeights positional =
            MetisBot.Positional(SageWeights.Learned.GetValueOrDefault(rules.Id, SageWeights.Default));
        SageWeights controlling = positional with { Hunting = positional.Hunting with { Controls = 1 } };
        ImmutableList<MoveAction> moves = [.. request.LegalActions.OfType<MoveAction>()];
        double Best(Func<MoveAction, bool> isOf, SageWeights weights) => moves
            .Where(isOf)
            .Max(move => Appraisal.ValueOf(request, rules.ApplyLegal(state, move).State, weights));
        bool IsOwn(MoveAction move) => state.Position.PieceAt(move.From)!.Owner == Green;
        bool IsDragonHorse(MoveAction move) => state.Position.PieceAt(move.From)!.Kind.Value == "dragon-horse";

        // Act
        (double own, double horse) = (Best(IsOwn, controlling), Best(IsDragonHorse, controlling));

        // Assert - without control, too, since sure threats count as gains (Appraisal.ThreatsWeighed, 2026-12-29):
        // its own 302.7 to the Dragon Horse's 300.4, where the Dragon Horse's had come first
        Assert.True(own > horse, $"Expected: own {own} above Dragon Horse {horse}");
    }

    [Theory]
    [InlineData(false, 70)]
    [InlineData(true, 70)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Decide_WhenTacticiansChancellorCouldTakeGreensRook_TakesIt(bool saves, int expected)
    {
        // Arrange - report aff40b96, as above: Tactician, Red, moved its Chancellor 58 to 33 rather than take the Rook.
        // It takes it now with or without saving from conversion: its taking was dropped as trading down, though the
        // Chancellor could move on in the same turn (report 062a2612, `Playable.MovesOnInTurn`)
        SeatId red = new(3);
        (IRulesApplying rules, GameState state) = Replayed("f6faa162.json", red, 58, 33);
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));
        SageWeights learned = SageWeights.Learned.GetValueOrDefault(rules.Id, SageWeights.Default);
        SageWeights weights = learned with
        {
            Hunting = learned.Hunting with { SavesFromConversion = saves, SavesSurely = saves },
        };

        // Act
        GameAction action = await new TacticianBot(new Random(1), TacticianBot.Budget, TacticianBot.Width, weights)
            .Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new MoveAction(red, new CellId(58), new CellId(expected)), action);
    }

    [Fact]
    public void Guarded_WhenTheTeamMovesFirstAndCouldTakeTheAttacker_KeepsTheMovesLiningARookUpWithAnEnemys()
    {
        // Arrange - the user's report fe7bb866 of 2026-12-15 (#677, game 5452e5ff, Chaturaji 2027): Pythia, Green, its
        // Raja gone, so that the user, Black, moved Green's army too, on their own turn, before Yellow's; Green rolled
        // rather than line its Rook up with Yellow's, "so I could take it on my turn before yellow could move it". Both
        // moves lining it up were dropped before Pythia weighed them, as if Yellow's Rook could take first
        (IRulesApplying rules, GameState state) = GreensRoll();
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        ImmutableHashSet<GameAction> lineUps =
        [
            new MoveAction(Green, new CellId(47), new CellId(63)),
            new MoveAction(Green, new CellId(47), new CellId(46)),
        ];

        // Act
        DecisionRequest timed = Careful.Guarded(request);
        DecisionRequest untimed = Careful.Guarded(request, isTimed: false);

        // Assert
        Assert.Equal(
            (true, false),
            (lineUps.IsSubsetOf(timed.LegalActions), lineUps.Overlaps(untimed.LegalActions))
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Athena_WhenStrikingAndHerAllyMovesHerArmyBeforeTheEnemy_LinesHerRookUpWithTheEnemys(int seed)
    {
        // Arrange - the user's report fe7bb866, as above: what the team could win taking first counted for it
        (IRulesApplying rules, GameState state) = GreensRoll();
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        AthenaBot athena = new(new Random(seed)) { Strikes = true };

        // Act
        GameAction action = await athena.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new MoveAction(Green, new CellId(47), new CellId(63)), action);
    }

    [Fact]
    public void Exposure_WhenAnEnemyTurnIsOverAndAnAllyMovesBeforeTheLoneAttackersArmy_CountsOnlyAsLikelyAsItsDiceFail()
    {
        // Arrange - the user's report b253f67c, 2026-12-13, #674, the large game: had Green taken Yellow's Chancellor
        // with the user's, Red, on its turn, could move Yellow's Cannon to attack Green's King; but Red's turn is then
        // over, and the user, who moves before Yellow, could take the Cannon, if the dice let their Giraffe move
        (IRulesApplying rules, GameState state) = GreensMove();
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        GameState taken = Settled(rules, rules.ApplyLegal(state, TakingTheChancellor).State);
        GameState attacked = rules.ApplyLegal(
            taken,
            new MoveAction(new SeatId(3), new CellId(66), new CellId(68))
        ).State;
        GameState unanswered = attacked with { IsRansomWindow = false };

        // Act
        int exposure = ForestalledExposure(request, attacked);

        // Assert
        Assert.InRange(exposure, 1, ForestalledExposure(request, unanswered) - 1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Tactician_WhenForestallingAndItCanTakeAnEnemysChancellorWithItsAllys_TakesIt(int seed)
    {
        // Arrange - the user's report b253f67c, as above: "green should have taken yellow's chancellor with my
        // remaining chancellor"; Tactician moved a Giraffe instead
        (IRulesApplying rules, GameState state) = GreensMove();
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        Hunting forestalling = Hunting.OfLeaders with { Forestalls = true };
        TacticianBot tactician = new(
            new Random(seed),
            TacticianBot.Budget,
            TacticianBot.Width,
            SageWeights.Default with { Hunting = forestalling },
            SageWeights.Learned.ToImmutableDictionary(
                learned => learned.Key,
                learned => learned.Value with { Hunting = forestalling }
            )
        );

        // Act
        GameAction action = await tactician.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(TakingTheChancellor, action);
    }

    [Fact]
    public void Appraisal_WhenAnAllyMovingFirstWouldTakeAnEnemyLeaderThatAttacksItsPawn_CountsTheThreat()
    {
        // Arrange - the user's report 8f7b5d77, 2026-12-13, #672: Green, Sage, moving the user's army, its dice
        // letting it step the user's Pawn from 25 to 33, beside Yellow's Raja on 40, which could take the Pawn; but the
        // user moves before Yellow ("I would have been able to take the raja before yellow could move!")
        (IRulesApplying rules, GameState state) = Replayed("a270d386.json", Green, 38, 21);
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        // without Yellow's Pawn on 42, the stepped Pawn's other target, so that the Raja is all it threatens
        GameState stepped = WithoutYellowsPawn(
            rules.ApplyLegal(state, new MoveAction(Green, new CellId(25), new CellId(33))).State
        );
        GameState passed = WithoutYellowsPawn(rules.ApplyLegal(state, new PassAction(Green)).State);
        SageWeights onlyChances = new(0, 0, 0, 0, 0, Exposure: 0, Chances: 1);

        // Act
        double chances = Appraisal.ValueOf(request, stepped, onlyChances);

        // Assert
        Assert.True(
            chances > Appraisal.ValueOf(request, passed, onlyChances),
            $"chances {chances} counted no more than standing still"
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Athena_WhenStrikingAndAnAllyMovingFirstWouldTakeTheEnemyRaja_StepsItsPawnUp(int seed)
    {
        // Arrange - the user's report 8f7b5d77, as above
        (IRulesApplying rules, GameState state) = Replayed("a270d386.json", Green, 38, 21);
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        AthenaBot athena = new(new Random(seed)) { Strikes = true };

        // Act
        GameAction action = await athena.Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new MoveAction(Green, new CellId(25), new CellId(33)), action);
    }

    [Fact]
    public async Task Sage_WhenRegentPromotingAnAllysPawnIntoItsRajaOrAnElephantAttackingTwo_PicksTheElephant()
    {
        // Arrange - the user's report 09f8c389, 2026-12-11, #634 (game 974ac093, Chaturaji 2027): Green, the user's
        // regent, promoted the user's Pawn on 60 into the user's Raja (piece 3), not their Elephant (piece 2), which
        // would have attacked Yellow's Pawn on 58 and Boat on 28
        (IRulesApplying rules, GameState state) = Replayed(
            "974ac093.json",
            (rules, action) => action.Kind == "promote" && rules.Parse(action).Actor == Green
        );
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));

        // Act
        GameAction action = await new SageBot(new Random(1)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new PieceId(2), Assert.IsType<PromoteAction>(action).Into);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Athena_WhenKeepingHeaviesFreeAndAMoveWouldShutAnAllysElephantIn_MakesItNot(int seed)
    {
        // Arrange - the user's report a2db4bd8, 2026-12-08, #564 (game 42373bb6, Chaturaji 2027): Athena, Green,
        // moved her Horse from 25 to 40, leaving the user's Elephant in its corner on 56 three cells of nine
        GameAction shutting = new MoveAction(Green, new CellId(25), new CellId(40));
        (IRulesApplying rules, GameState state) = Replayed(
            "42373bb6.json",
            (rules, _, action) => action.Kind == "move" && rules.Parse(action) == shutting,
            isFirst: true
        );
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        AthenaBot athena = new(new Random(seed)) { KeepsFree = true };

        // Act
        GameAction action = await athena.Decide(request, this._cancellation);

        // Assert
        Assert.Equal((true, false), (request.LegalActions.Contains(shutting), action == shutting));
    }

    [Fact]
    public void PlayableOf_WhenAHeavyPromotionOnlyForksItWithACheapPieceAnEnemyMovingLaterAttacks_KeepsIt()
    {
        // Arrange - the user's report ceaf381a, 2026-12-23, #771 (game 072e46e1, Grand Legions large): Yellow's
        // Draughts man on Black's back row (3) may become Red's Manchu Chariot (57), worth 24; there Black's
        // Grasshopper on 29 forks it with Red's Giraffe (25), worth 4, and Red moves before Black. Every promotion that
        // raised the team's exposure at all counted attacked, and only light ones were left ("Why hasn't yellow moved
        // its draught man into the promotion zone and promoted to a heavy?")
        (IRulesApplying rules, GameState state) = PromotingRow();
        DecisionRequest request = new(rules, state, Yellow, rules.LegalActions(state));
        PromoteAction chariot = new(Yellow, new CellId(3), new PieceId(57));
        Assert.True(
            Careful.Exposure(request, rules.ApplyLegal(state, chariot).State) > Careful.Exposure(request, state)
        );

        // Act
        ImmutableList<GameAction> playable = Playable.Of(request);

        // Assert
        Assert.Contains(chariot, playable);
    }

    [Theory]
    [InlineData(1)] // one seed: each took half a minute (2026-12-30)
    [Trait(Slow.Name, Slow.Value)]
    public async Task Sage_WhenItsManMayReachTheBackRowAndBecomeAnAllysHeavy_TakesItThere(int seed)
    {
        // Arrange - the same game, Yellow to move before its roll: the man on 14 may step to 3 and promote
        (IRulesApplying rules, GameState state) = Replayed(
            "072e46e1.json",
            (_, action) => action.Kind == "roll" && action.Arguments["actor"] == "1"
        );
        DecisionRequest request = new(rules, state, Yellow, rules.LegalActions(state));

        // Act
        GameAction action = await new SageBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new MoveAction(Yellow, new CellId(14), new CellId(3)), action);
    }

    [Theory]
    [InlineData(1)] // one seed: each took a minute and a half (2026-12-30)
    [Trait(Slow.Name, Slow.Value)]
    public async Task Tactician_WhenItsManMayReachTheBackRowAndBecomeAnAllysHeavy_TakesItThereRatherThanRoll(int seed)
    {
        // Arrange - the same position, as Tactician, Yellow, had it: it rolled, threw 4 and 2, and the man could not
        // move (a sure good move beats a roll: the user, 2026-12-03, on #434)
        (IRulesApplying rules, GameState state) = Replayed(
            "072e46e1.json",
            (_, action) => action.Kind == "roll" && action.Arguments["actor"] == "1"
        );
        DecisionRequest request = new(rules, state, Yellow, rules.LegalActions(state));

        // Act
        GameAction action = await new TacticianBot(new Random(seed)).Decide(request, this._cancellation);

        // Assert
        Assert.Equal(new MoveAction(Yellow, new CellId(14), new CellId(3)), action);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Sage_WhenSeizingThronesAndTheGuardBesideAnEmptyEnemyThroneStandsAlone_TakesIt(int seed)
    {
        // Arrange - the user's report daa39fd7, 2026-12-23, #772 (game 072e46e1, Grand Legions large): Black's throne
        // on 4 empty, Black's Janggi Guard beside it on 5 unguarded; Red, Oberon, could take it with its Chancellor
        // (11) or its Fairy General (30) at each turn, and rolled instead ("with the rook there and enough pieces
        // cleared out, the throne could have been taken by the fairy general and held")
        SeatId red = new(3);
        (IRulesApplying rules, GameState state) = Replayed(
            "072e46e1-daa39fd7.json",
            (_, action) => action.Kind == "roll" && action.Arguments["actor"] == "3"
        );
        DecisionRequest request = new(rules, state, red, rules.LegalActions(state));
        Hunting seizing = Hunting.OfLeaders with { ThronesByStake = true, SeizesThrones = true };
        SageBot bot = new(
            new Random(seed),
            SageWeights.Default with { Hunting = seizing },
            SageWeights.Learned.ToImmutableDictionary(
                learned => learned.Key,
                learned => learned.Value with { Hunting = seizing }
            )
        );

        // Act
        GameAction action = await bot.Decide(request, this._cancellation);

        // Assert
        Assert.Contains(
            action,
            new GameAction[]
            {
                new MoveAction(red, new CellId(11), new CellId(5)),
                new MoveAction(red, new CellId(30), new CellId(5)),
            }
        );
    }

    /// <summary>
    /// Report ceaf381a's game, Yellow's Draughts man just stepped from 14 to Black's back row, 3, where it may promote.
    /// </summary>
    private static (IRulesApplying Rules, GameState State) PromotingRow()
    {
        (IRulesApplying rules, GameState state) = Replayed(
            "072e46e1.json",
            (_, action) => action.Kind == "roll" && action.Arguments["actor"] == "1"
        );
        return (rules, rules.ApplyLegal(state, new MoveAction(Yellow, new CellId(14), new CellId(3))).State);
    }

    [Fact]
    public void Desdemona_WhenSheCanConvertRedsCannon_RatesTheConversionAboveAPawnMove()
    {
        // Arrange - the user's report 0deea495, 2027-01-01, game 68cc959b: "black took too long and missed the
        // obvious conversion". Black's Witness on e2 (16) steps to f1 (5), beside Red's Cannon on e1 (4), held with
        // the Witness on f2 (17): a conversion; Black moved the Pawn c3 to c4 (25 to 38) instead, as the Cannon
        // converted left her Witnesses far from any other enemy, twelve steps each
        (IRulesApplying rules, GameState state) = Replayed("68cc959b.json", Black, 25, 38);
        DecisionRequest request = new(rules, state, Black, rules.LegalActions(state));
        SageWeights weights = SageWeights.Default;

        // Act
        double converting = Appraisal.ValueOf(
            request,
            rules.Apply(state, new MoveAction(Black, new CellId(16), new CellId(5))).State,
            weights
        );
        double pawn = Appraisal.ValueOf(
            request,
            rules.Apply(state, new MoveAction(Black, new CellId(25), new CellId(38))).State,
            weights
        );

        // Assert
        Assert.True(converting > pawn, $"converting {converting}, the Pawn {pawn}");
    }

    [Theory]
    [InlineData("68cc959b.json")]
    [InlineData("77791167.json")]
    public void GameStateJson_WhenAPlayedGameIsSavedAndRead_PlaysOnAsItWould(string file)
    {
        // Arrange - the user, 2027-01-01: the host should read a game's state, never replay it. A Grand Legions game
        // and a Chaturaji game, as they stood before their last action
        (IRulesApplying rules, GameState state) = Replayed(file, (_, _) => true);

        // Act
        GameState read = GameStateJson.Read(GameStateJson.Write(state));

        // Assert - the same moves may be made, and each leaves the same state
        ImmutableList<GameAction> legal = rules.LegalActions(state);
        Assert.Equal(legal, rules.LegalActions(read));
        Assert.All(
            legal.Take(20),
            action => Assert.Equal(
                GameStateJson.Write(rules.Apply(state, action).State),
                GameStateJson.Write(rules.Apply(read, action).State)
            )
        );
    }

    /// <summary>In report 8f7b5d77's game, the state without Yellow's Pawn on 42.</summary>
    private static GameState WithoutYellowsPawn(GameState state) =>
        state with { Position = new Position(state.Position.Occupants.Remove(new CellId(42))) };

    /// <summary>What the team could lose next, a piece it may strike first for, as likely as it fails to.</summary>
    private static int ForestalledExposure(DecisionRequest request, GameState state) =>
        Careful.Exposure(
            request,
            state,
            Careful.AttacksBy(request, state, isAllied: false),
            Careful.AttacksBy(request, state, isAllied: true),
            forestalls: true
        );

    /// <summary>In report b253f67c's game, the user's Chancellor, moved by Green, taking Yellow's.</summary>
    private static MoveAction TakingTheChancellor => new(Green, new CellId(3), new CellId(111));

    /// <summary>Report b253f67c's game, as it stood when Green moved the user's Giraffe instead.</summary>
    private static (IRulesApplying Rules, GameState State) GreensMove() => Replayed("ba1e6b5f.json", Green, 76, 92);

    /// <summary>Report fe7bb866's game, as it stood when Green, its Raja gone, rolled the last time.</summary>
    private static (IRulesApplying Rules, GameState State) GreensRoll() =>
        Replayed("5452e5ff.json", (_, action) => action.Kind == "roll" && action.Arguments["actor"] == "2");

    /// <summary>
    /// The state once each step there is only one of is taken (passing at the end of a turn, say), as a search judges a
    /// position where its look ends, up to as many as it would.
    /// </summary>
    private static GameState Settled(IRulesApplying rules, GameState state)
    {
        GameState at = state;
        for (int steps = 0; steps < 32 && at.Outcome is null && at.AwaitedDice is null; steps++)
        {
            ImmutableList<GameAction> legal = rules.LegalActions(at);
            if (legal.Count != 1)
            {
                break;
            }

            at = rules.ApplyLegal(at, legal[0]).State;
        }

        return at;
    }

    [Fact]
    public void Scores_WhenAskedOfAShortSearch_ScoresEveryActionTheBotMayTake()
    {
        // Arrange - the user's report a7681ef2, 2026-12-05, #536 (game 01083099, Grand Legions medium, action 390):
        // Green's Dragon Horse, alone on 25, went to 52, attacking Yellow's Tafl King on 45, not to 11, attacking Red's
        // King on 38 beside it, which the Tafl King could not take back alone; searched briefly, to see what the
        // search scores each action
        (IRulesApplying rules, GameState state) = Replayed("01083099.json", Green, 25, 52);
        DecisionRequest request = new(rules, state, Green, rules.LegalActions(state));
        Tactics tactics = new(
            new Appraiser(SageWeights.Learned.GetValueOrDefault(rules.Id, SageWeights.Default)),
            50,
            2,
            Deadline.Limit
        );

        // Act
        ImmutableList<(GameAction Action, double Worth)> scores = tactics.Scores(request);

        // Assert
        Assert.True(
            scores.Count == Playable.Of(request, isOwn: true).Count
            && scores.Select(score => score.Action).ToHashSet().SetEquals(Playable.Of(request, isOwn: true))
        );
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public async Task Argus_WhenYellowsRajaWaitsBesideItsThrone_LeavesGreensElephantItsWayToAttackTheRaja(int seed)
    {
        // Arrange - the user's report f678d385, 2026-11-29, #433 (game 271e751c, action 171): Black, Argus, its Raja
        // gone, a Red Pawn on its throne on 3, Yellow's Raja beside it on 10, waiting for the Pawn to step off; Green's
        // Elephant on 30 could come down to 14 and attack the Raja along the row; Argus moved its Boat from 36 to 22,
        // into that column, "where it prevents my raja from getting over there to help!", with these seeds
        (IRulesApplying rules, GameState state) = Replayed("271e751c.json", Black, 36, 22);
        ArgusBot argus = new(new Random(seed));

        // Act
        GameAction chosen = await argus.Decide(
            new DecisionRequest(rules, state, Black, rules.LegalActions(state)),
            this._cancellation
        );

        // Assert
        Assert.NotEqual(new MoveAction(Black, new CellId(36), new CellId(22)), chosen);
    }

    [Fact]
    [Trait(Slow.Name, Slow.Value)]
    public async Task Tactician_WhenItHasDecidedToRoll_PlaysTheMovesOfEachThrowAsPlannedWithoutThinkingAgain()
    {
        // Arrange - the user, 2026-12-30, watching Red, Tactician, in game e36ace4f (Grand Legions large): it "always
        // takes forever even before the first move ... and then taking forever again before the second move"; Red's
        // turn after action 165 took 18 seconds over its roll, and 18 and 20 over its two moves after throwing 1 and 1
        SeatId red = new(3);
        (IRulesApplying rules, GameState state) = Replayed(
            "e36ace4f.json",
            (_, before, action) => before.DecidingSeat == red && action.Kind == "roll"
        );
        TacticianBot tactician = new(new Random(1));
        GameAction roll = await tactician.Decide(
            new DecisionRequest(rules, state, red, rules.LegalActions(state)),
            this._cancellation
        );
        GameState thrown = rules.ApplyLegal(
            rules.ApplyLegal(state, roll).State,
            new DiceAction(red, Foresight.Outcomes(rules.ApplyLegal(state, roll).State.AwaitedDice!).First().Values)
        ).State;
        Stopwatch clock = Stopwatch.StartNew();

        // Act
        GameAction first = await tactician.Decide(
            new DecisionRequest(rules, thrown, red, rules.LegalActions(thrown)),
            this._cancellation
        );
        GameState moved = rules.ApplyLegal(thrown, first).State;
        GameAction second = await tactician.Decide(
            new DecisionRequest(rules, moved, red, rules.LegalActions(moved)),
            this._cancellation
        );

        // Assert - planned as it decided to roll: no search, so no more than a moment over both
        Assert.Equal(
            (true, true, true),
            (roll is RollAction, second is MoveAction or PassAction, clock.Elapsed < TimeSpan.FromSeconds(3))
        );
    }

    /// <summary>
    /// The rules of the game in <paramref name="file"/>, and its state just before <paramref name="seat"/> moved
    /// from <paramref name="from"/> to <paramref name="to"/>, the last time it did.
    /// </summary>
    [Fact]
    public async Task Metis_WhenYellowKeepsMostOfItsArmyAndItsHeavies_ProposesNoEnd()
    {
        // Arrange - the user's report 16a13066 of 2027-01-02 (game 3bd92976, Grand Legions large): Metis, Yellow,
        // proposed ending the game after 59 actions, and everyone agreed ("Why did yellow give up so easily?"; "Yellow
        // still has most of his army including a few heavies and red is also still pretty strong ... they should not
        // be giving up just because they have no leaders")
        SeatId yellow = new(1);
        (IRulesApplying rules, GameState state) = Replayed(
            "3bd92976.json",
            (_, action) => action.Kind == "propose-end"
        );
        DecisionRequest request = new(rules, state, yellow, rules.LegalActions(state));

        // Act
        GameAction action = await new MetisBot(new Random(1)).Decide(request, this._cancellation);

        // Assert - its Rook on 133 and Shogi Rook on 108, walled in by its own pieces, still give it hope
        Assert.IsNotType<ProposeEndAction>(action);
    }

    private static (IRulesApplying Rules, GameState State) Replayed(string file, SeatId seat, int from, int to) =>
        Replayed(
            file,
            (rules, action) => action.Kind == "move"
                && rules.Parse(action) == new MoveAction(seat, new CellId(from), new CellId(to))
        );

    /// <summary>
    /// The rules of the game in <paramref name="file"/>, and its state just before the last action
    /// <paramref name="isMade"/> picks out.
    /// </summary>
    private static (IRulesApplying Rules, GameState State) Replayed(
        string file,
        Func<IRulesApplying, ActionDescriptor, bool> isMade
    ) =>
        Replayed(file, (rules, _, action) => isMade(rules, action));

    /// <summary>
    /// The rules of the game in <paramref name="file"/>, and its state just before the last action
    /// <paramref name="isMade"/> picks out, as it stood then; the first, if <paramref name="isFirst"/>. Each action is
    /// taken as played, legal when it was, not judged again by today's rules: a reported game is kept for its
    /// position, not to replay an old version of the game (the designer, 2026-12-23).
    /// </summary>
    internal static (IRulesApplying Rules, GameState State) Replayed(
        string file,
        Func<IRulesApplying, GameState, ActionDescriptor, bool> isMade,
        bool isFirst = false
    )
    {
        using JsonDocument history = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Histories", file))
        );
        string rulesetId = history.RootElement.GetProperty("rulesetId").GetString()!;
        ImmutableList<ActionDescriptor> described =
        [
            .. history.RootElement.GetProperty("actions").EnumerateArray().Select(action => new ActionDescriptor(
                action.GetProperty("kind").GetString()!,
                action.GetProperty("arguments").EnumerateObject().ToImmutableSortedDictionary(
                    argument => argument.Name,
                    argument => argument.Value.GetString() ?? string.Empty,
                    StringComparer.Ordinal
                )
            )),
        ];
        IRulesApplying rules = ScenarioStart.RulesOf(
            described,
            QuickGame.All.SingleOrDefault(game => game.Id == rulesetId) is { } quick
                ? GrandLegionsRules.RulesOf(quick)
                : new Chaturaji2027Rules()
        );
        // played as far as today's rules play it: past a rule changed since, a later action may no longer be
        // possible, and the position a test is after must come before it
        GameState state = ScenarioStart.StateOf(described, rules);
        ImmutableList<(GameState Before, ActionDescriptor Action)> played = [];
        string? stopped = null;
        foreach (int index in Enumerable.Range(0, described.Count).Where(at => ScenarioStart.IsReplayed(described, at)))
        {
            try
            {
                GameState next = rules.ApplyLegal(state, rules.Parse(described[index])).State;
                played = played.Add((state, described[index]));
                state = next;
            }
            catch (IllegalActionException)
            {
                stopped = $"{file} plays today only up to action {index}, {described[index]}";
                break;
            }
        }

        bool IsPicked((GameState Before, ActionDescriptor Action) each) => isMade(rules, each.Before, each.Action);
        int picked = isFirst ? played.FindIndex(IsPicked) : played.FindLastIndex(IsPicked);
        return picked >= 0 && (isFirst || stopped is null)
            ? (rules, played[picked].Before)
            : throw new InvalidOperationException(stopped ?? $"{file} has no such action");
    }
}
