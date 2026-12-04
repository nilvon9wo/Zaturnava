using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Actions;

/// <summary>
/// Petition for the piece on <see cref="Cell"/>, long enough in an ally's kingdom, to be naturalized: to become that
/// ally's piece, if the ally agrees (<see cref="AnswerPetitionAction"/>).
/// </summary>
public sealed record PetitionAction(SeatId Actor, CellId Cell) : GameAction(Actor)
{
    public const string Kind = "petition";
    public const string CellArgument = "cell";

    public override ActionDescriptor Describe() =>
        new(Kind, this.ActorArguments().Add(CellArgument, Text(this.Cell.Value)));

    public static PetitionAction Parse([Required] ActionDescriptor descriptor) =>
        new(descriptor.Actor(), descriptor.CellArgument(CellArgument));
}
