using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027.Test;

public sealed class DealtGameTest
{
    private static readonly SeatId Black = new(0);

    private static readonly SquareGridTopology Grid = new(Chaturaji2027Setup.Side, Chaturaji2027Setup.Side);

    /// <summary>Chaturaji 2027's army, but for Black's, whose Raja and Boat have swapped places.</summary>
    private static readonly ImmutableList<Placement> Swapped = Pinwheel.EachOwn(
        Chaturaji2027Setup.Side,
        [
            Army(Chaturaji2027Pieces.Raja, Chaturaji2027Pieces.Boat),
            .. Enumerable.Repeat(Army(Chaturaji2027Pieces.Boat, Chaturaji2027Pieces.Raja), 3),
        ]
    );

    private readonly Chaturaji2027Rules _rules = new(
        DiceProfile.WeightedSixSided,
        Chaturaji2027Rules.DefaultIdleRounds,
        PawnPromotion.OtherArmies,
        variant: Chaturaji2027Variant.Standard with { Dealer = _ => Swapped }
    );

    /// <summary>
    /// Rules dealing terrain one more than the seed, Black's Raja and Boat swapped on any but terrain 0; a line
    /// drawn along the terrain's column, and the terrain told by its number.
    /// </summary>
    private readonly Chaturaji2027Rules _terrained = new(
        DiceProfile.WeightedSixSided,
        Chaturaji2027Rules.DefaultIdleRounds,
        PawnPromotion.OtherArmies,
        variant: Chaturaji2027Variant.Standard with
        {
            Dealer = dealing => dealing.Terrain == 0 ? Chaturaji2027Setup.Start : Swapped,
            TerrainDealer = seed => seed + 1,
            Lines = (state, grid) => [new BoardLine("river", state.Terrain, 0, state.Terrain, grid.Cells.Count)],
            Terrain = state => $"terrain {state.Terrain}",
        }
    );

    [Fact]
    public void Deal_WhenTheVariantDealsNothing_LeavesTheGameAsItIs()
    {
        // Arrange
        Chaturaji2027Rules rules = new();
        GameState initial = rules.CreateInitialState();

        // Act
        GameState dealt = rules.Deal(initial, 4);

        // Assert
        Assert.Equal((false, initial), (rules.IsDealt, dealt));
    }

    [Fact]
    public void Deal_WhenTheVariantDeals_StartsEachPieceWhereDealtAndEachLeaderOnItsThrone()
    {
        // Arrange
        GameState initial = this._rules.CreateInitialState();

        // Act
        GameState dealt = this._rules.Deal(initial, 4);

        // Assert
        Assert.True(this._rules.IsDealt);
        Assert.Equal(Pinwheel.PositionOf(Grid, Swapped).Occupants, dealt.Position.Occupants);
        Assert.Equal(dealt.Position, dealt.Start);
        Assert.Equal(Grid.CellAt(0, 0), this._rules.ThronesOf(dealt)[Black]);
        Assert.Equal(Grid.CellAt(3, 0), this._rules.ThronesOf(initial)[Black]);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1)]
    public void Deal_WhenTheVariantSetsABudget_StartsEachScoreWithWhatItsArmyLeftOfIt(int budget)
    {
        // Arrange - the user, 2026-11-28: dealing "is the same game! Points should not magically disappear"
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with { Dealer = _ => Swapped, BudgetDealer = _ => budget }
        );

        // Act
        GameState dealt = rules.Deal(rules.CreateInitialState(), 4);

        // Assert - what each army left, never less than nothing, its score and its unspent alike
        int spent = dealt.Position.Occupants.Values.Where(piece => piece.Owner == Black)
            .Sum(piece => rules.WorthOf(piece.Kind));
        int kept = Math.Max(0, budget - spent);
        Assert.Equal((kept, kept, 0), (dealt.Scores[Black], dealt.Unspent[Black], dealt.EarnedBy(Black)));
    }

    [Theory]
    [InlineData(Chaturaji2027Rules.PureEdition, false, true, false)]
    [InlineData(Chaturaji2027Rules.PureEdition - 1, false, true, true)]
    [InlineData(Chaturaji2027Rules.PureEdition, true, true, true)]
    [InlineData(Chaturaji2027Rules.PureEdition, false, false, true)]
    public void Deal_WhenAnArmyIsAPurists_BuysItLiftsOnlyBeforeThePureEdition(
        int edition,
        bool areAlike,
        bool hasFamilies,
        bool isLifted
    )
    {
        // Arrange - report 2629e224 (the user, 2026-12-12): a purist's army keeps what its pieces leave as score, its
        // pieces as their game has them; Black's army a family's, if any, every lift costing 1 of a budget of 100
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Dealer = _ => Swapped,
                BudgetDealer = _ => 100,
                Drafting = new Drafting(100, [], (_, _) => [], _ => new ArmyFilled([], new ArmySquare(0, 0)))
                {
                    LiftPrice = (_, _) => 1,
                },
            }
        );

        // Act
        GameState dealt = rules.Deal(
            rules.CreateInitialState(),
            4,
            areAlike: areAlike,
            edition: edition,
            families: hasFamilies ? ["Sittuyin", null, null, null] : null
        );

        // Assert - Black's pieces lifted or not, the other armies' lifted all the same
        ImmutableHashSet<PieceId> blacks =
            [.. dealt.Position.Occupants.Values.Where(piece => piece.Owner == Black).Select(piece => piece.Id)];
        Assert.Equal(
            (isLifted, true),
            (
                dealt.Lifts.Any(lift => blacks.Contains(lift.Piece)),
                dealt.Lifts.Any(lift => !blacks.Contains(lift.Piece))
            )
        );
    }

    [Fact]
    public void Deal_WhenASeatKeepsAReserve_StillBuysItsLiftsFirst()
    {
        // Arrange - the user's issue 675, as the user put it on 2026-12-17: "points should only be kept as score if
        // they can't be spent on any pieces or lifts that the player is allowed to have"; Black would keep all of a
        // budget of 100 back from dearer pieces; every lift costs 1
        Chaturaji2027Rules rules = new(
            DiceProfile.WeightedSixSided,
            Chaturaji2027Rules.DefaultIdleRounds,
            PawnPromotion.OtherArmies,
            variant: Chaturaji2027Variant.Standard with
            {
                Dealer = _ => Swapped,
                BudgetDealer = _ => 100,
                Drafting = new Drafting(100, [], (_, _) => [], _ => new ArmyFilled([], new ArmySquare(0, 0)))
                {
                    LiftPrice = (_, _) => 1,
                },
            }
        );

        // Act
        GameState dealt = rules.Deal(rules.CreateInitialState(), 4, edition: 1, reserves: [100]);

        // Assert - Black buys its lifts, keeping only what they leave, just as with nothing kept back
        GameState unreserved = rules.Deal(rules.CreateInitialState(), 4, edition: 1);
        ImmutableHashSet<PieceId> blacks =
            [.. dealt.Position.Occupants.Values.Where(piece => piece.Owner == Black).Select(piece => piece.Id)];
        Assert.Equal(
            (true, unreserved.Unspent[Black], unreserved.Lifts.Count),
            (dealt.Lifts.Any(lift => blacks.Contains(lift.Piece)), dealt.Unspent[Black], dealt.Lifts.Count)
        );
    }

    [Theory]
    [InlineData(false, 0, 3)]
    [InlineData(true, 5, 0)]
    public void Deal_WhenTheVariantDealsTerrain_DealsItOnlyIfAskedAndTheArmiesOnIt(
        bool dealsTerrain,
        int terrain,
        int throneColumn
    )
    {
        // Arrange
        GameState initial = this._terrained.CreateInitialState();

        // Act
        GameState dealt = this._terrained.Deal(initial, 4, dealsTerrain: dealsTerrain);

        // Assert
        Assert.Equal(
            (terrain, Grid.CellAt(throneColumn, 0), $"terrain {terrain}", (double)terrain),
            (dealt.Terrain, this._terrained.ThronesOf(dealt)[Black], this._terrained.TerrainOf(dealt),
                this._terrained.LinesOf(dealt).Single().FromX)
        );
    }

    [Theory]
    [InlineData(0b111, 0, 0, 3)]
    [InlineData(0b010, 0b000, 0b101, 0)]
    public void Deal_WhenTheCreatorChoseSomeOfTheTerrain_DealsTheRestAndTheArmiesOnIt(
        int mask,
        int value,
        int terrain,
        int throneColumn
    )
    {
        // Arrange - the seed alone would deal terrain 5 (0b101)
        GameState initial = this._terrained.CreateInitialState();

        // Act
        GameState dealt = this._terrained.Deal(
            initial,
            4,
            dealsTerrain: true,
            terrain: new TerrainChoice(mask, value)
        );

        // Assert
        Assert.Equal(
            (terrain, Grid.CellAt(throneColumn, 0), 0),
            (dealt.Terrain, this._terrained.ThronesOf(dealt)[Black], this._terrained.TerrainAxes.Count)
        );
    }

    [Fact]
    public void Deal_WhenAskedForTerrainTheVariantDoesNotDeal_DealsNoneAndTellsNoTerrainNorLines()
    {
        // Arrange
        GameState initial = this._rules.CreateInitialState();

        // Act
        GameState dealt = this._rules.Deal(initial, 4, dealsTerrain: true);

        // Assert
        Assert.Equal(
            (0, null, 0),
            (dealt.Terrain, this._rules.TerrainOf(dealt), this._rules.LinesOf(dealt).Count)
        );
    }

    [Fact]
    public void TimerOf_WhenADealtPrisonerGoesHome_SendsItWhereItWasDealt()
    {
        // Arrange - Black's Raja, dealt to the corner, goes home from Yellow
        GameState dealt = this._rules.Deal(this._rules.CreateInitialState(), 4);
        CellId home = Grid.CellAt(0, 0);
        Piece raja = dealt.Position.PieceAt(home)!;
        Prisoner prisoner = new(raja, new SeatId(1));
        GameState state = dealt with
        {
            Position = new Position(dealt.Position.Occupants.Remove(home)),
            Prisoners = [prisoner],
            Returning = new ReturnsDue([prisoner], Black),
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
        };

        // Act
        DecisionTimer? timer = this._rules.TimerOf(state);

        // Assert
        Assert.Equal(new PlaceAction(Black, home), timer?.Default);
    }

    [Fact]
    public void Apply_WhenADealtGameIsPlayedOutByAnyLegalAction_EndsTheGame()
    {
        // Arrange - dice and choices alike at random, the same each run
        GameState state = this._rules.Deal(this._rules.CreateInitialState(), 4);
        Random random = new(2027);

        // Act
        for (int step = 0; step < 20_000 && state.Outcome is null; step++)
        {
            ImmutableList<GameAction> legal = this._rules.LegalActions(state);
            GameAction action = state.AwaitedDice is { } dice
                ? new DiceAction(
                    state.DecidingSeat!.Value,
                    [.. Enumerable.Range(0, dice.Count).Select(_ => random.Next(1, dice.Sides + 1))]
                )
                : legal[random.Next(legal.Count)];
            state = this._rules.Apply(state, action).State;
        }

        // Assert
        Assert.NotNull(state.Outcome);
    }

    private static ImmutableList<ArmyPiece> Army(PieceKindId corner, PieceKindId inner) =>
    [
        new(corner, 0, 0),
        new(Chaturaji2027Pieces.Horse, 1, 0),
        new(Chaturaji2027Pieces.Elephant, 2, 0),
        new(inner, 3, 0),
        .. Enumerable.Range(0, 4).Select(column => new ArmyPiece(Chaturaji2027Pieces.Pawn, column, 1)),
    ];
}
