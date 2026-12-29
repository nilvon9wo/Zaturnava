using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Engine.Rules;

/// <summary>
/// The dice a seat's turn may roll (<see cref="IRulesApplying.TurnRoll"/>): how many, and for each face, all equally
/// likely, the kinds of piece it lets move.
/// </summary>
public sealed record TurnRoll(int Dice, ImmutableList<ImmutableHashSet<PieceKindId>> Faces)
{
    /// <summary>No dice: a turn is never rolled.</summary>
    public static TurnRoll None { get; } = new(0, []);

    /// <summary>
    /// Each way the dice could fall, all equally likely, as the faces each die shows, in order: none, without dice.
    /// </summary>
    public IEnumerable<ImmutableList<ImmutableHashSet<PieceKindId>>> Falls =>
        this.Faces.IsEmpty
            ? []
            : Enumerable.Range(0, this.Dice).Aggregate(
                (IEnumerable<ImmutableList<ImmutableHashSet<PieceKindId>>>)[[]],
                (partial, _) => partial.SelectMany(faces => this.Faces.Select(faces.Add))
            );
}
