using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Actions;

/// <summary>
/// The Othello piece on <see cref="Cell"/>, one of those the enemy on <see cref="Target"/> stands between, converts it
/// where it stands, moving nothing, as a move of its own (the user, 2026-12-24, #759: "a moveless conversion requires
/// the player to use an action").
/// </summary>
public sealed record ConvertAction(SeatId Actor, CellId Cell, CellId Target) : GameAction(Actor)
{
    public const string Kind = "convert";
    public const string CellArgument = "cell";
    public const string TargetArgument = "target";

    public override ActionDescriptor Describe() =>
        new(
            Kind,
            this.ActorArguments()
                .Add(CellArgument, Text(this.Cell.Value))
                .Add(TargetArgument, Text(this.Target.Value))
        );

    public static ConvertAction Parse([Required] ActionDescriptor descriptor) =>
        new(descriptor.Actor(), descriptor.CellArgument(CellArgument), descriptor.CellArgument(TargetArgument));
}
