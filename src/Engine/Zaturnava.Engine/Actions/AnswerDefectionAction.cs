using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Actions;

/// <summary>Take an enemy's piece, long in the army's kingdom, into the army as it defects, or turn it away.</summary>
public sealed record AnswerDefectionAction(SeatId Actor, bool Agrees) : GameAction(Actor)
{
    public const string Kind = "answer-defection";
    public const string AgreesArgument = "agrees";

    public override ActionDescriptor Describe() =>
        new(Kind, this.ActorArguments().Add(AgreesArgument, ActionDescriptor.Flag(this.Agrees)));

    public static AnswerDefectionAction Parse([Required] ActionDescriptor descriptor) =>
        new(descriptor.Actor(), descriptor.BooleanArgument(AgreesArgument));
}
