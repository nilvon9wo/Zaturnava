using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Actions;

/// <summary>Welcome an ally's piece into the army, as its petition asks, or refuse it.</summary>
public sealed record AnswerPetitionAction(SeatId Actor, bool Agrees) : GameAction(Actor)
{
    public const string Kind = "answer-petition";
    public const string AgreesArgument = "agrees";

    public override ActionDescriptor Describe() =>
        new(Kind, this.ActorArguments().Add(AgreesArgument, ActionDescriptor.Flag(this.Agrees)));

    public static AnswerPetitionAction Parse([Required] ActionDescriptor descriptor) =>
        new(descriptor.Actor(), descriptor.BooleanArgument(AgreesArgument));
}
