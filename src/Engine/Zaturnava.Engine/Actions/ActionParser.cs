using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;

namespace Net.NowhereAtAll.Zaturnava.Engine.Actions;

/// <summary>Turns descriptors back into actions, by kind; a ruleset adds the kinds it introduces.</summary>
public sealed class ActionParser(ImmutableDictionary<string, Func<ActionDescriptor, GameAction>> parsers)
{
    private readonly ImmutableDictionary<string, Func<ActionDescriptor, GameAction>> _parsers = parsers;

    /// <summary>The kinds of action the kernel itself defines.</summary>
    public static ActionParser Standard { get; } = new(
        ImmutableDictionary<string, Func<ActionDescriptor, GameAction>>.Empty
            .Add(MoveAction.Kind, MoveAction.Parse)
            .Add(PassAction.Kind, PassAction.Parse)
            .Add(RetireAction.Kind, RetireAction.Parse)
            .Add(RollAction.Kind, RollAction.Parse)
            .Add(DiceAction.Kind, DiceAction.Parse)
            .Add(PromoteAction.Kind, PromoteAction.Parse)
            .Add(PromoteOwnAction.Kind, PromoteOwnAction.Parse)
            .Add(PlaceAction.Kind, PlaceAction.Parse)
            .Add(EscapeAction.Kind, EscapeAction.Parse)
            .Add(HandOverAction.Kind, HandOverAction.Parse)
            .Add(ProposeEndAction.Kind, ProposeEndAction.Parse)
            .Add(RejoinAction.Kind, RejoinAction.Parse)
            .Add(VoteAwayAction.Kind, VoteAwayAction.Parse)
            .Add(PassAwayAction.Kind, PassAwayAction.Parse)
            .Add(AnswerEndAction.Kind, AnswerEndAction.Parse)
            .Add(PetitionAction.Kind, PetitionAction.Parse)
            .Add(AnswerPetitionAction.Kind, AnswerPetitionAction.Parse)
            .Add(AnswerDefectionAction.Kind, AnswerDefectionAction.Parse)
            .Add(OfferAction.Kind, OfferAction.Parse)
            .Add(AcceptAction.Kind, AcceptAction.Parse)
            .Add(DeclineAction.Kind, DeclineAction.Parse)
            .Add(FaceOffAction.Kind, FaceOffAction.Parse)
            .Add(PalaceAction.Kind, PalaceAction.Parse)
            .Add(ThroneAction.Kind, ThroneAction.Parse)
            .Add(DraftAction.Kind, DraftAction.Parse)
            .Add(UndraftAction.Kind, UndraftAction.Parse)
            .Add(LiftAction.Kind, LiftAction.Parse)
            .Add(FillArmyAction.Kind, FillArmyAction.Parse)
            .Add(FleeAction.Kind, FleeAction.Parse)
            .Add(ExecuteAction.Kind, ExecuteAction.Parse)
            .Add(ConvertAction.Kind, ConvertAction.Parse)
            .Add(HireAction.Kind, HireAction.Parse)
            .Add(DeployAction.Kind, DeployAction.Parse)
    );

    /// <exception cref="MalformedActionException">The kind is unknown, or an argument is malformed.</exception>
    public GameAction Parse([Required] ActionDescriptor descriptor) =>
        this._parsers.TryGetValue(descriptor.Kind, out Func<ActionDescriptor, GameAction>? parse)
            ? parse(descriptor)
            : throw new MalformedActionException($"There is no '{descriptor.Kind}' action.");
}
