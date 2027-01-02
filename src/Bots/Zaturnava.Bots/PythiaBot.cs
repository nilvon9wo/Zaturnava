using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Bots.Learning;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// Like the oracle at Delphi, sees by sampling what may come: Monte Carlo tree search (<see cref="MonteCarlo"/>),
/// trying each line of play many times over, the dice rolled afresh each time, and judging where each leads by
/// Athena's neural network (<see cref="NetworkValuing"/>), as AlphaZero judges by its own. Where Tactician looks at
/// every reply a few moves deep, Pythia spends its <paramref name="iterations"/> on the lines that look most worth
/// it, as deep as <paramref name="horizon"/> decisions, and on the dice as often as they are likely. Ends games as
/// Athena does, and deals in prisoners as Sage does, by the position a trade leaves. For a ruleset it has no
/// network for (or one that cannot judge the ruleset's positions), it judges positions as Sage does.
/// </summary>
public sealed class PythiaBot(
    Random random,
    int iterations,
    int horizon,
    ImmutableDictionary<string, ValueNetworkData> networks
) : IBotPlaying
{
    public const string BotId = "pythia";

    /// <summary>How many passes down the tree it makes for each decision (Proposed).</summary>
    public const int Iterations = 1000;

    /// <summary>How many decisions deep a pass goes before it judges where it stands (Proposed).</summary>
    public const int Horizon = 8;

    /// <summary>How much UCT favours trying the actions tried seldom (Proposed: √2, the textbook constant).</summary>
    private const double Exploration = 1.41;

    private readonly Random _random = random;
    private readonly int _iterations = iterations;
    private readonly int _horizon = horizon;
    private readonly ImmutableDictionary<string, ValueNetworkData> _networks = networks;
    private readonly ConcurrentDictionary<string, NetworkValuing?> _valuings = new(StringComparer.Ordinal);

    /// <summary>Pythia with the networks trained so far, looking as far and as often as it does by default.</summary>
    public PythiaBot(Random random)
        : this(random, Iterations, Horizon, ValueNetworks.Learned)
    {
    }

    /// <summary>
    /// How many times over what a roll may leave it short of its best sure move counts against the roll
    /// (<see cref="Foresight.DefaultHand"/>, unless set, as a challenger may).
    /// </summary>
    public double Hand { get; init; } = Foresight.DefaultHand;

    /// <summary>
    /// Whether it counts an enemy leader in reach of its throne against itself
    /// (<see cref="NetworkValuing.GuardsThrone"/>): so it does, unless unset, as a challenger may. Without it, with an
    /// enemy Raja two steps from its empty throne, it took a loose Pawn with its Horse and left the throne, and the
    /// army, to the Raja; with it, the Horse came back to guard (2027-01-02).
    /// </summary>
    public bool GuardsThrone { get; init; } = true;

    /// <summary>
    /// Whether it counts a piece of the team as lost to an enemy though the team moves first and could take the
    /// attacker (<see cref="Careful.LosingOf"/>), as before 2026-12-17: not, unless set, as a challenger may.
    /// </summary>
    public bool IsUntimed { get; init; }

    /// <summary>
    /// Whether it counts what its team could win taking first for it (<see cref="NetworkValuing.Strikes"/>): not,
    /// unless set, as a challenger may.
    /// </summary>
    public bool Strikes { get; init; }

    /// <summary>
    /// Whether it makes no move that shuts a heavy of its team in (<see cref="Careful.Boxes"/>), if it has another:
    /// not, unless set, as a challenger may.
    /// </summary>
    public bool KeepsFree { get; init; }

    /// <summary>
    /// Whether it counts what a prisoner's escape could cost its team against itself
    /// (<see cref="NetworkValuing.Escapes"/>): not, unless set, as a challenger may.
    /// </summary>
    public bool Escapes { get; init; }

    public BotProfile Profile { get; } = new(
        BotId,
        "Pythia",
        "Oracular. Tries each promising line of play many times over, rolling the dice afresh each time, and "
            + "judges where each leads with a neural network trained on games between bots (Monte Carlo tree "
            + "search, as AlphaZero plays). Because it samples, it may play differently in the same position. "
            + "Agrees to end a game when ending it now is worth as much to its team as playing on; trades prisoners "
            + "when the board would be better for it. Uses AI of its own, run on the server at no cost to anyone: no "
            + "AI service. Only Chaturaji 2027 has a network so far; at any other game, it judges positions by a "
            + "weighing of points, pieces, leaders and thrones.",
        UsesAi: true
    )
    {
        AsAlly = "Looks deep along the lines that matter.",
        AsEnemy = "Can find a plan many moves long, but may overlook a line it did not sample.",
        // medium (the user, 2026-12-28: "I've never seen a game where she didn't preform badly and cost me the game if
        // she was my ally. We should change both Pythia and Argus to medium")
        Grade = BotGrade.Medium,
    };

    /// <summary>A chance that gains its team points (<see cref="Chances"/>).</summary>
    public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        Chances.Gainful(request, cancellationToken);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<GameAction>(cancellationToken)
            : Task.FromResult(this.Chosen(request, cancellationToken));

    private GameAction Chosen(DecisionRequest request, CancellationToken stopping)
    {
        NetworkValuing? learned = this.LearnedFor(request.Rules);
        IPositionValuing valuing = (IPositionValuing?)learned
            ?? new Appraiser(WeightsFor(request.Rules));
        GameAction? ending = (request.State.Proposal, learned) switch
        {
            ({ }, { } judge) =>
                new AnswerEndAction(request.Seat, judge.IsBetterEnded(request) || Ending.Agrees(request)),
            _ => Ending.AnswerTo(request),
        };
        Deadline whole = Deadline.ForDecision(stopping);
        MonteCarlo search = new(valuing, this._iterations, this._horizon, Exploration)
        {
            Hand = this.Hand,
            Within = whole,
        };
        return SageBot.Play(
            request,
            ending,
            valuing,
            deciding => search.Choose(
                Careful.Guarded(deciding, isTimed: !this.IsUntimed, keepsFree: this.KeepsFree),
                this._random
            ),
            whole
        );
    }

    private NetworkValuing? LearnedFor(IRulesApplying rules) =>
        this._valuings.GetOrAdd(rules.Id, _ => this.Valuing(rules));

    /// <summary>The network's judgement, as Athena's, if it can judge the ruleset's positions; else null.</summary>
    private NetworkValuing? Valuing(IRulesApplying rules) =>
        this._networks.TryGetValue(rules.Id, out ValueNetworkData? data)
            && PositionEncoder.Fitting(rules, data.Inputs) is { } encoder
            ? new NetworkValuing(encoder, ValueNetwork.From(data), WeightsFor(rules))
            {
                GuardsThrone = this.GuardsThrone,
                Strikes = this.Strikes,
                Escapes = this.Escapes,
            }
            : null;

    private static SageWeights WeightsFor(IRulesApplying rules) =>
        SageWeights.Learned.GetValueOrDefault(rules.Id, SageWeights.Default);
}
