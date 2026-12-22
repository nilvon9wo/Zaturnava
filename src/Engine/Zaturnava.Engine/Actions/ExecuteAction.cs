using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Actions;

/// <summary>
/// The piece on <see cref="Cell"/>, one of those hemming in the enemy on <see cref="Target"/>, takes it where it
/// stands, moving nothing, as a move of its own (the Tafl and Checkers pieces' execution, issues #741 and #742).
/// </summary>
public sealed record ExecuteAction(SeatId Actor, CellId Cell, CellId Target) : GameAction(Actor)
{
    public const string Kind = "execute";
    public const string CellArgument = "cell";
    public const string TargetArgument = "target";

    public override ActionDescriptor Describe() =>
        new(
            Kind,
            this.ActorArguments()
                .Add(CellArgument, Text(this.Cell.Value))
                .Add(TargetArgument, Text(this.Target.Value))
        );

    public static ExecuteAction Parse([Required] ActionDescriptor descriptor) =>
        new(descriptor.Actor(), descriptor.CellArgument(CellArgument), descriptor.CellArgument(TargetArgument));
}
