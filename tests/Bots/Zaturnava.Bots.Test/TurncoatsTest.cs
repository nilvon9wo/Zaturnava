using System.Collections.Immutable;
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
/// Mercenaries as the bots weigh them (<see cref="Hunting.Mercenaries"/>), on Grand Legions' small board (6 × 6, a
/// cell's number its row times six and its column), with a Shogi Dragon Horse, a mercenary as every Shogi piece is (the
/// user, 2026-12-25: bots "should take extra care when using powerful mercenary pieces as those pieces, if caught might
/// be hired before they can escape", and "consider hiring the powerful mercenary pieces whenever possible").
/// </summary>
public sealed class TurncoatsTest
{
    private const int Side = 6;
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);
    private static readonly Chaturaji2027Rules Rules = GrandLegionsRules.RulesOf(QuickGame.Small);
    private static readonly CellId Horse = Cell(2, 2);

    [Fact]
    public void GainOf_WhenHiredAgainAndAgain_GainsLessEachTimeTillNothing()
    {
        // Arrange - Yellow's Dragon Horse, a prisoner, hired first for 110% of its worth, then for 110% of that, and so
        // on (Grand Legions specification §6.5): "or it will be more expensive"
        Piece horse = new(new PieceId(10), GrandLegionsPieces.DragonHorse, Yellow);
        GameState state = BlackDeciding(0, 0);
        int first = Rules.HireCostOf(state, horse)!.Value;
        int second = Rules.HireCostOf(state with { MercenaryCosts = state.MercenaryCosts.Add(horse.Id, first) }, horse)!
            .Value;

        // Act
        ImmutableList<double> gains =
            [.. new[] { first, second, second * 2 }.Select(cost => Turncoats.GainOf(Rules, state, horse, cost))];

        // Assert
        Assert.Equal(
            (true, true, true, false),
            (gains[0] > 0, gains[0] > gains[1], gains[1] > gains[2], gains[2] > 0)
        );
    }

    [Fact]
    public void GainOf_WhenTheGameIsPlayedWithoutDice_GainsNothingAsNothingEscapes()
    {
        // Arrange - with no dice, no prisoner escapes, so a hire keeps nothing from its side that it would have back
        Piece horse = new(new PieceId(10), GrandLegionsPieces.DragonHorse, Yellow);
        GameState state = BlackDeciding(0, 0) with { AreDiceOff = true };

        // Act
        double gain = Turncoats.GainOf(Rules, state, horse, Rules.HireCostOf(state, horse)!.Value);

        // Assert
        Assert.True(gain <= 0);
    }

    [Theory]
    [InlineData("a Dragon Horse, Yellow rich enough to hire it", true, true)]
    [InlineData("a Dragon Horse, Yellow too poor to hire it", true, false)]
    [InlineData("a Rook, no mercenary", false, true)]
    public void RiskOf_WhenAnEnemyAttacksAPieceOfTheTeam_CountsWhatHiringItWouldGainOnlyForAMercenaryItCouldHire(
        string attacked,
        bool isMercenary,
        bool isRich
    )
    {
        // Arrange - Black's piece on c3, Yellow's Rook on e3 attacking it along the row; Yellow, taking it, scores its
        // worth, and has the rest of what hiring it costs, or not
        PieceKindId kind = isMercenary ? GrandLegionsPieces.DragonHorse : GrandLegionsPieces.Rook;
        Piece piece = new(new PieceId(10), kind, Black);
        int scored = Rules.WorthOf(piece.Kind);
        int cost = Rules.HireCostOf(BlackDeciding(0, 0), piece) ?? 0;
        GameState state = BlackDeciding(0, isRich ? cost - scored : 0, (Horse, piece), (Cell(2, 4), YellowsRook()));
        DecisionRequest request = new(Rules, state, Black, Rules.LegalActions(state));

        // Act
        int risk = Turncoats.RiskOf(request, state, piece, Careful.AttacksBy(request, state, isAllied: false)[Horse]);

        // Assert
        int expected = isMercenary && isRich
            ? (int)Math.Round(Turncoats.GainOf(Rules, state, piece, cost), MidpointRounding.AwayFromZero)
            : 0;
        Assert.Equal((attacked, expected, isMercenary && isRich), (attacked, risk, risk > 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Exposure_WhenTheTeamsMercenaryHangs_CountsWhatHiringItWouldGainOnlyWeighingMercenaries(bool turncoats)
    {
        // Arrange - Black's Dragon Horse on c3, unguarded, Yellow's Rook on e3 attacking it (and nothing else), Yellow
        // rich enough to hire it
        Piece horse = new(new PieceId(10), GrandLegionsPieces.DragonHorse, Black);
        GameState state = BlackDeciding(0, 100, (Horse, horse), (Cell(2, 4), YellowsRook()));
        DecisionRequest request = new(Rules, state, Black, Rules.LegalActions(state));
        ILookup<CellId, Attack> theirs = Careful.AttacksBy(request, state, isAllied: false);
        ILookup<CellId, Attack> ours = Careful.AttacksBy(request, state, isAllied: true);

        // Act
        int exposure = Careful.Exposure(request, state, theirs, ours, turncoats: turncoats);

        // Assert
        Assert.Equal(
            Careful.Exposure(request, state, theirs, ours)
                + (turncoats ? Turncoats.RiskOf(request, state, horse, theirs[Horse]) : 0),
            exposure
        );
    }

    [Theory]
    [InlineData("not clearly ahead", 0.5, false, true)]
    [InlineData("not clearly ahead, plain", 0.5, true, false)]
    [InlineData("clearly behind", 2, false, false)]
    public void HireOf_WhenItHoldsAnEnemysDragonHorseAndCanAffordIt_HiresItWeighingGainsUnlessClearlyBehind(
        string standing,
        double behind,
        bool isPlain,
        bool hires
    )
    {
        // Arrange - Black holds Yellow's Dragon Horse, with the points to hire it and one more; Yellow ahead after the
        // hire by half a clear lead (as an even temper counts one), or by two
        Piece horse = new(new PieceId(10), GrandLegionsPieces.DragonHorse, Yellow);
        int cost = Rules.HireCostOf(BlackDeciding(0, 0), horse)!.Value;
        double clear = Temper.Even.Lead * Rules.ClearLead;
        GameState state = BlackDeciding(cost + 1, 1 + (int)Math.Ceiling(behind * clear)) with
        {
            Prisoners = [new Prisoner(horse, Black)],
        };
        DecisionRequest request = new(Rules, state, Black, Rules.LegalActions(state));
        HireAction hire = new(Black, horse.Id);

        // Act
        HireAction? hired = Denial.HireOf(request, Temper.Even, weighsGain: !isPlain);

        // Assert
        Assert.Equal((standing, true, hires ? hire : null), (standing, request.LegalActions.Contains(hire), hired));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Sage_WhenWeighingMercenariesAndHoldingAnEnemysDragonHorseNotClearlyAhead_HiresIt(int seed)
    {
        // Arrange - as above, Yellow ahead by half a clear lead after the hire; Sage weighing mercenaries
        Piece horse = new(new PieceId(10), GrandLegionsPieces.DragonHorse, Yellow);
        int cost = Rules.HireCostOf(BlackDeciding(0, 0), horse)!.Value;
        GameState state = BlackDeciding(cost + 1, 1 + (int)Math.Ceiling(Temper.Even.Lead * Rules.ClearLead / 2)) with
        {
            Prisoners = [new Prisoner(horse, Black)],
        };
        DecisionRequest request = new(Rules, state, Black, Rules.LegalActions(state));
        SageWeights weighing = SageWeights.Default with { Hunting = Hunting.OfLeaders with { Mercenaries = true } };

        // Act
        GameAction action = await new SageBot(new Random(seed), weighing).Decide(
            request,
            TestContext.Current.CancellationToken
        );

        // Assert
        Assert.Equal(new HireAction(Black, horse.Id), action);
    }

    private static Piece YellowsRook() => new(new PieceId(11), GrandLegionsPieces.Rook, Yellow);

    private static CellId Cell(int row, int column) => new((row * Side) + column);

    /// <summary>
    /// Black to decide, at the start of its turn, Black and Yellow scoring <paramref name="black"/> and
    /// <paramref name="yellow"/>, with <paramref name="pieces"/> on the board, and each army's King in a far corner of
    /// its own, out of the way: Black's on f6, Yellow's on a6.
    /// </summary>
    private static GameState BlackDeciding(int black, int yellow, params (CellId Cell, Piece Piece)[] pieces) =>
        Rules.CreateInitialState() with
        {
            RollOff = [],
            AwaitedDice = null,
            DecidingSeat = Black,
            Scores = ImmutableDictionary<SeatId, int>.Empty.Add(Black, black).Add(Yellow, yellow),
            Position = pieces.Aggregate(
                Position.Empty
                    .Place(Cell(5, 5), new Piece(new PieceId(1), GrandLegionsPieces.WesternKing, Black))
                    .Place(Cell(5, 0), new Piece(new PieceId(2), GrandLegionsPieces.WesternKing, Yellow)),
                (board, placed) => board.Place(placed.Cell, placed.Piece)
            ),
        };
}
