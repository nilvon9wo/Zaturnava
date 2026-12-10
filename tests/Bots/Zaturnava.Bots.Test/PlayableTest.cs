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

    /// <summary>
    /// Black's turn, its Pawn on cell 7 promotable, Yellow's Pawn on cell 8: a Horse there attacks it, if
    /// <paramref name="attacks"/>; nothing else attacks anything.
    /// </summary>
    private static DecisionRequest Promoting(ImmutableList<GameAction> legal, bool attacks = true)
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
        };
        return new DecisionRequest(rules, state, Black, legal);
    }
}
