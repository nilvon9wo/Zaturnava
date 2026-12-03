using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// How a bot weighs a piece becoming an ally's, to answer the ally's petition for its piece, or to petition for one of
/// its own (the user, 2026-12-03, ideas to work with: refuse "if the piece will go to the weaker player, unless that
/// player is doing very well that game", but allow it where the receiver could take a piece with it that its owner
/// might not reach on its roll, or where it would move on more turns than it does now; and petition by "the inverted
/// logic"). The piece going over is worth it if any of these holds (Proposed):
/// <list type="bullet">
/// <item>the receiver is doing better this game than the owner, by points (<see cref="Lead"/>): as well, when the bot
/// answers, as then it is not the weaker player as far as the game shows; strictly, when it asks, so that pieces do
/// not change hands for nothing;</item>
/// <item>the piece, the receiver's, would attack an enemy piece where it stands (<see cref="WouldAttack"/>);</item>
/// <item>the piece would move on more seats' turns as the receiver's than as its owner's (<see cref="WouldMoveMore"/>),
/// as when its owner commands the receiver's army too.</item>
/// </list>
/// </summary>
internal static class Naturalizing
{
    /// <summary>Whether the bot grants the petition waiting.</summary>
    public static bool Grants(DecisionRequest request) =>
        IsWorthIt(request.Rules, request.State, request.State.Petition!, isAsking: false); // asked only while one waits

    /// <summary>The first petition the bot may make that it judges worth making; null if none is.</summary>
    public static PetitionAction? PetitionOf(DecisionRequest request) =>
        request.LegalActions.OfType<PetitionAction>()
            .FirstOrDefault(petition =>
                request.Rules.ApplyLegal(request.State, petition).State.Petition is { } asked
                && IsWorthIt(request.Rules, request.State, asked, isAsking: true)
            );

    private static bool IsWorthIt(IRulesApplying rules, GameState state, Petition petition, bool isAsking)
    {
        GameState after = state with
        {
            Position = state.Position.Place(petition.Cell, petition.Piece with { Owner = petition.To }),
            Petition = null,
        };
        int lead = Lead(state, petition);
        return (isAsking ? lead > 0 : lead >= 0) || WouldAttack(rules, petition, after)
            || WouldMoveMore(rules, state, petition, after);
    }

    /// <summary>What the receiver has scored, less what the piece's owner has.</summary>
    private static int Lead(GameState state, Petition petition) =>
        state.Scores.GetValueOrDefault(petition.To) - state.Scores.GetValueOrDefault(petition.Piece.Owner);

    /// <summary>Whether the piece, the receiver's, would attack an enemy piece from where it stands.</summary>
    private static bool WouldAttack(IRulesApplying rules, Petition petition, GameState after) =>
        rules.AttacksOf(after, petition.To).Any(attack =>
            attack.From == petition.Cell
            && after.Position.PieceAt(attack.Target) is { } target
            && !after.Teams.AreAllied(target.Owner, petition.To)
        );

    /// <summary>Whether the piece would move on more seats' turns as the receiver's than as its owner's.</summary>
    private static bool WouldMoveMore(IRulesApplying rules, GameState state, Petition petition, GameState after)
    {
        SeatId owner = petition.Piece.Owner;
        return rules.MoversOf(after, petition.To).Count > rules.MoversOf(state, owner).Count;
    }
}
