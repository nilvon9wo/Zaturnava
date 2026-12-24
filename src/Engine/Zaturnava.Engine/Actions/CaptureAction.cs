using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Actions;

/// <summary>
/// The piece on <see cref="Cell"/>, one of those hemming in the enemy on <see cref="Target"/>, captures it in place,
/// moving nothing, as a move of its own (the Tafl and Checkers pieces, issues #741 and #742; named so on 2026-12-24,
/// the user: "'capture' offers the most clarity and offers the best consistancy").
/// </summary>
public sealed record CaptureAction(SeatId Actor, CellId Cell, CellId Target) : GameAction(Actor)
{
    public const string Kind = "capture";

    public const string CellArgument = "cell";
    public const string TargetArgument = "target";

    public override ActionDescriptor Describe() =>
        new(
            Kind,
            this.ActorArguments()
                .Add(CellArgument, Text(this.Cell.Value))
                .Add(TargetArgument, Text(this.Target.Value))
        );

    public static CaptureAction Parse([Required] ActionDescriptor descriptor) =>
        new(descriptor.Actor(), descriptor.CellArgument(CellArgument), descriptor.CellArgument(TargetArgument));
}
