using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots.Test;

public sealed class StructuralTest
{
    /// <summary>The Horse and the Pawn as <see cref="Request"/> places them, numbered in order.</summary>
    private static readonly Piece Horse = new(new PieceId(0), LineRules.Horse, LineRules.Seat);

    private static readonly Piece Pawn = new(new PieceId(1), LineRules.Pawn, LineRules.Enemy);

    [Fact]
    public void Equals_WhenTheSameStateIsReachedTwice_IsEqualWithTheSameHash()
    {
        // Arrange - the same pieces placed in another order, and the same move applied twice over
        GameState state = Request().State;
        GameState other = Request().State with
        {
            Position = Position.Empty.Place(new CellId(5), Pawn).Place(new CellId(2), Horse),
            Seen = [2, 1],
        };
        GameState seen = state with { Seen = [1, 2] };

        // Act
        bool equal = Structural.Instance.Equals(seen, other);

        // Assert
        Assert.Equal(
            (true, Structural.Instance.GetHashCode(seen)),
            (equal, Structural.Instance.GetHashCode(other))
        );
    }

    [Theory]
    [InlineData("score")]
    [InlineData("prisoner")]
    [InlineData("seen")]
    [InlineData("seen more")]
    [InlineData("cell")]
    [InlineData("dice")]
    [InlineData("pieces")]
    [InlineData("offer")]
    public void Equals_WhenAnyPartOfTheStateDiffers_IsNotEqual(string part)
    {
        // Arrange
        GameState state = Request().State with { Seen = [1] };
        GameState other = part switch
        {
            "score" => state with { Scores = state.Scores.SetItem(LineRules.Seat, 9) },
            "prisoner" => state with { Prisoners = [new Prisoner(Horse, LineRules.Enemy)] },
            "seen" => state with { Seen = [2] },
            "seen more" => state with { Seen = [1, 2] },
            "cell" => state with
            {
                Position = Position.Empty.Place(new CellId(3), Horse).Place(new CellId(5), Pawn),
            },
            "dice" => state with { Dice = [3] },
            "pieces" => state with { Position = Position.Empty.Place(new CellId(2), Horse) },
            _ => state with { Offer = new RansomOffer(LineRules.Seat, LineRules.Enemy, [], []) },
        };

        // Act
        bool equal = Structural.Instance.Equals(state, other);

        // Assert
        Assert.False(equal);
    }

    [Theory]
    [InlineData(new[] { 1, 2 }, new[] { 1, 2 }, true)]
    [InlineData(new[] { 1, 2 }, new[] { 2, 1 }, false)]
    [InlineData(new[] { 1, 2 }, new[] { 1 }, false)]
    public void Equals_WhenListsHoldTheSame_IsEqualOnlyIfInOrder(int[] first, int[] second, bool alike)
    {
        // Act
        bool equal = Structural.Instance.Equals(first.ToImmutableList(), second.ToImmutableList());

        // Assert
        Assert.Equal(alike, equal);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(null, "a", false)]
    [InlineData("a", null, false)]
    [InlineData("a", "a", true)]
    public void Equals_WhenEitherIsNone_IsEqualOnlyIfBothAre(string? first, string? second, bool alike)
    {
        // Act
        bool equal = Structural.Instance.Equals(first, second);

        // Assert
        Assert.Equal(
            (alike, alike),
            (equal, Structural.Instance.GetHashCode(first) == Structural.Instance.GetHashCode(second))
        );
    }

    [Fact]
    public void Equals_WhenOfDifferentTypes_IsNotEqual()
    {
        // Act
        bool equal = Structural.Instance.Equals(ImmutableList.Create(1), ImmutableHashSet.Create(1));

        // Assert
        Assert.False(equal);
    }

    [Theory]
    [InlineData(new[] { 1, 2 }, new[] { 2, 1 }, true)]
    [InlineData(new[] { 1, 2 }, new[] { 1, 3 }, false)]
    [InlineData(new[] { 1, 2 }, new[] { 1 }, false)]
    public void Equals_WhenDictionariesHoldTheSameWhateverTheirOrder_IsEqual(int[] first, int[] second, bool alike)
    {
        // Arrange - each key mapped to a list of itself, twice
        ImmutableDictionary<int, ImmutableList<int>> ours =
            first.ToImmutableDictionary(key => key, key => ImmutableList.Create(key, key));
        ImmutableDictionary<int, ImmutableList<int>> theirs =
            second.ToImmutableDictionary(key => key, key => ImmutableList.Create(key, key));

        // Act
        bool equal = Structural.Instance.Equals(ours, theirs);

        // Assert
        Assert.Equal(alike, equal);
    }

    private static DecisionRequest Request() =>
        LineRules.Request(
            [new PassAction(LineRules.Seat)],
            (2, LineRules.Horse, LineRules.Seat),
            (5, LineRules.Pawn, LineRules.Enemy)
        );
}
