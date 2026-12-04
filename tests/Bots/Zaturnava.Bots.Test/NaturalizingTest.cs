using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

/// <summary>
/// How a bot answers its ally's petition for a piece to become its own, and when it petitions for one of its own (the
/// user's ideas of 2026-12-03): on the line, an Elephant on 3, the bot seat 0 and its ally seat 2.
/// </summary>
public sealed class NaturalizingTest
{
    private static readonly SeatId Ally = new(2);

    [Theory]
    [InlineData(10, 20, false, false, false)]
    [InlineData(20, 10, false, false, true)]
    [InlineData(10, 10, false, false, true)]
    [InlineData(10, 20, true, false, true)]
    [InlineData(10, 20, false, true, true)]
    public void AnswerTo_WhenAnAllysPieceAsksToBecomeTheBots_GrantsItOnlyIfTheBotIsNotTheWeakerOrGainsByIt(
        int ours,
        int allys,
        bool isEnemyBeside,
        bool movesMore,
        bool grants
    )
    {
        // Arrange - the bot's points and the ally's; an enemy Pawn on 4 the Elephant would attack, if beside; the
        // bot's army moving on the ally's turns too, if it moves more (as when the ally holds the bot's throne)
        DecisionRequest request = LineRules.Request(
            [new AnswerPetitionAction(LineRules.Seat, true), new AnswerPetitionAction(LineRules.Seat, false)],
            [(3, LineRules.Elephant, Ally), .. isEnemyBeside ? [(4, LineRules.Pawn, LineRules.Enemy)] : NoPieces]
        );
        Piece elephant = request.State.Position.PieceAt(new CellId(3))!;
        DecisionRequest asked = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Movers = movesMore
                    ? ImmutableDictionary<SeatId, ImmutableHashSet<SeatId>>.Empty
                        .Add(LineRules.Seat, [LineRules.Seat, Ally])
                    : [],
            },
            State = request.State with
            {
                Scores = ImmutableDictionary<SeatId, int>.Empty.Add(LineRules.Seat, ours).Add(Ally, allys),
                Petition = new Petition(elephant, new CellId(3), LineRules.Seat),
            },
        };

        // Act
        GameAction? answer = Ending.AnswerTo(asked);

        // Assert
        Assert.Equal(new AnswerPetitionAction(LineRules.Seat, grants), answer);
    }

    [Theory]
    [InlineData(10, 20, false, true)]
    [InlineData(10, 10, false, false)]
    [InlineData(20, 10, false, false)]
    [InlineData(20, 10, true, true)]
    public void AnswerTo_WhenItMayPetitionForItsPieceToBecomeTheAllys_AsksOnlyIfTheAllyIsStrongerOrGainsByIt(
        int ours,
        int allys,
        bool isEnemyBeside,
        bool asks
    )
    {
        // Arrange - the bot's own Elephant on 3, which may ask to become the ally's; an enemy Pawn on 4, if beside
        PetitionAction petition = new(LineRules.Seat, new CellId(3));
        DecisionRequest request = LineRules.Request(
            [new PassAction(LineRules.Seat), petition],
            [
                (3, LineRules.Elephant, LineRules.Seat),
                .. isEnemyBeside ? [(4, LineRules.Pawn, LineRules.Enemy)] : NoPieces,
            ]
        );
        DecisionRequest asking = request with
        {
            Rules = new LineRules([.. request.LegalActions]) { Host = Ally },
            State = request.State with
            {
                Scores = ImmutableDictionary<SeatId, int>.Empty.Add(LineRules.Seat, ours).Add(Ally, allys),
            },
        };

        // Act
        GameAction? action = Ending.AnswerTo(asking);

        // Assert - the inverse of answering (the user, 2026-12-03), but never for level points
        Assert.Equal(asks ? petition : null, action);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void AnswerTo_WhenAnEnemysPieceWouldDefect_TakesItInUnlessItIsATargetItCannotWeaponize(
        bool isTarget,
        bool hasPrey,
        bool takesIn
    )
    {
        // Arrange - the enemy's Elephant on 3 would defect to the bot; Red's Horse on 5, reaching two, attacks 3, if a
        // target; Red's Pawn on 2, which the Elephant would attack, if it has prey
        SeatId red = new(3);
        DecisionRequest request = LineRules.Request(
            [new AnswerDefectionAction(LineRules.Seat, true), new AnswerDefectionAction(LineRules.Seat, false)],
            [
                (3, LineRules.Elephant, LineRules.Enemy),
                .. isTarget ? [(5, LineRules.Horse, red)] : NoPieces,
                .. hasPrey ? [(2, LineRules.Pawn, red)] : NoPieces,
            ]
        );
        Piece elephant = request.State.Position.PieceAt(new CellId(3))!;
        DecisionRequest asked = request with
        {
            Rules = new LineRules([.. request.LegalActions])
            {
                Reaches = ImmutableDictionary<PieceKindId, int>.Empty.Add(LineRules.Horse, 2),
            },
            State = request.State with
            {
                Defection = new Defection(elephant, new CellId(3), LineRules.Seat, LineRules.Enemy, null),
            },
        };

        // Act
        GameAction? answer = Ending.AnswerTo(asked);

        // Assert
        Assert.Equal(new AnswerDefectionAction(LineRules.Seat, takesIn), answer);
    }

    private static (int Cell, PieceKindId Kind, SeatId Owner)[] NoPieces => [];
}
