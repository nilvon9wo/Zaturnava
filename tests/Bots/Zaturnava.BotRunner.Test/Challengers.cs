using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Net.NowhereAtAll.Zaturnava.Bots;
using Net.NowhereAtAll.Zaturnava.Bots.Learning;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;

namespace Net.NowhereAtAll.Zaturnava.BotRunner.Test;

/// <summary>
/// A bot as ours are but for one way of playing, to play against them in the arena (<see cref="ArenaRun"/>, with
/// <c>"botAssembly": "self"</c>), so that a way earns its place in our bots by winning, not by argument (the user,
/// 2026-11-27: "we can/should have different bots with different approaches so we have proof instead of
/// speculation"). Not offered to anyone: challengers live here, among the tests.
/// </summary>
public abstract class Challenger(IBotPlaying bot, string id, string way) : IBotPlaying
{
    private readonly IBotPlaying _bot = bot;

    public BotProfile Profile { get; } = new(id, $"{bot.Profile.Name}, {way}", way, bot.Profile.UsesAi);

    public bool Knows([Required] IRulesApplying rules) => this._bot.Knows(rules);

    public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        this._bot.Seize(request, cancellationToken);

    public Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken) =>
        this._bot.Decide(request, cancellationToken);

    /// <summary>Sage's weights, as learned for each ruleset, hunting as <paramref name="hunting"/> says.</summary>
    protected static ImmutableDictionary<string, SageWeights> Learned(Hunting hunting) =>
        SageWeights.Learned.ToImmutableDictionary(
            weights => weights.Key,
            weights => weights.Value with { Hunting = hunting }
        );

    /// <summary>Sage's default weights, hunting as <paramref name="hunting"/> says.</summary>
    protected static SageWeights Fallback(Hunting hunting) => SageWeights.Default with { Hunting = hunting };

    /// <summary>Sage, weighing each side's points scored <paramref name="times"/> as much as it learned to.</summary>
    protected static SageBot Scoring(Random random, double times)
    {
        SageWeights Scaled(SageWeights weights) =>
            weights with
            {
                Score = new Sided(weights.Score.Own * times, weights.Score.Ally * times, weights.Score.Enemy * times),
            };

        return new SageBot(
            random,
            Scaled(SageWeights.Default),
            SageWeights.Learned.ToImmutableDictionary(learned => learned.Key, learned => Scaled(learned.Value))
        );
    }
}

/// <summary>
/// Sage, weighing points scored at half what it has learned: between Sage and Metis, who weighs none, to find the
/// balance between points and position (the user, 2026-12-03: "try to then optimize the inbetween").
/// </summary>
public sealed class HalfPointsSage(Random random) : Challenger(
    Scoring(random, 0.5),
    "sage-half-points",
    "weighing points at half"
);

/// <summary>Sage, weighing points scored twice what it has learned: the other side of Sage from Metis.</summary>
public sealed class DoublePointsSage(Random random) : Challenger(
    Scoring(random, 2),
    "sage-double-points",
    "weighing points twice"
);

/// <summary>Sage, hunting heavy pieces before leaders, and guarding its allies' thrones.</summary>
public sealed class HuntingSage(Random random) : Challenger(
    new SageBot(random, Fallback(Hunting.OfHeavies), Learned(Hunting.OfHeavies)),
    "sage-hunting",
    "hunting heavies"
);

/// <summary>
/// Sage, a usurper: weighing a throne seized by what it controls (the user, 2026-11-27: seizing one seldom matters,
/// "but when it counts, it really can count"), so that it makes the throne an objective, as a test of guarding needs.
/// </summary>
public sealed class UsurpingSage(Random random) : Challenger(
    new SageBot(random, Fallback(Usurping), Learned(Usurping)),
    "sage-usurping",
    "seizing thrones"
)
{
    private static Hunting Usurping => Hunting.OfLeaders with { ThronesByStake = true };
}

/// <summary>
/// Sage, a usurper that also counts a leader one move from an enemy throne it could hold
/// (<see cref="Hunting.SeizesThrones"/>; report daa39fd7, #772: "the throne could have been taken by the fairy general
/// and held").
/// </summary>
public sealed class SeizingSage(Random random) : Challenger(
    new SageBot(random, Fallback(Seizing), Learned(Seizing)),
    "sage-seizing",
    "seizing thrones it could hold"
)
{
    internal static Hunting Seizing => Hunting.OfLeaders with { ThronesByStake = true, SeizesThrones = true };
}

/// <summary>
/// Sage, guarding its allies' empty thrones by what an enemy leader stepping onto one would take control of: to play
/// against <see cref="UsurpingSage"/>, beside Sage as it is.
/// </summary>
public sealed class GuardingSage(Random random) : Challenger(
    new SageBot(random, Fallback(Guarding), Learned(Guarding)),
    "sage-guarding",
    "guarding allies' thrones"
)
{
    private static Hunting Guarding => Hunting.OfLeaders with { AlliedThrones = true };
}

/// <summary>
/// Sage, foreseeing the forks an enemy could make on its next move (<see cref="Hunting.Forks"/>), and counting them
/// as it counts a piece left to be taken.
/// </summary>
public sealed class WarySage(Random random) : Challenger(
    new SageBot(random, Fallback(Wary), Learned(Wary)),
    "sage-wary",
    "foreseeing forks"
)
{
    private static Hunting Wary => Hunting.OfLeaders with { Forks = true };
}

/// <summary>
/// Sage, foreseeing the traps an enemy could set on its leaders and heavies on its next move
/// (<see cref="Hunting.Traps"/>; the user, 2026-12-03: bots "need to think more about downstream movements to keep
/// their leaders and heavies safe").
/// </summary>
public sealed class TrapWarySage(Random random) : Challenger(
    new SageBot(random, Fallback(Wary), Learned(Wary)),
    "sage-trap-wary",
    "foreseeing traps"
)
{
    internal static Hunting Wary => Hunting.OfLeaders with { Traps = true };
}

/// <summary>Tactician, foreseeing traps as <see cref="TrapWarySage"/> does.</summary>
public sealed class TrapWaryTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(TrapWarySage.Wary),
        Learned(TrapWarySage.Wary)
    ),
    "tactician-trap-wary",
    "foreseeing traps"
);

/// <summary>
/// Sage, foreseeing what a piece of an enemy army that two enemy seats move one after the other could step up and take
/// before the team can answer (<see cref="Hunting.Regents"/>; the user's report e88fcaa5, 2026-12-11: Oberon left its
/// Evangelist to Red's Bishop, which Red and Yellow, commanding Red's army, moved in turn).
/// </summary>
public sealed class RegentWarySage(Random random) : Challenger(
    new SageBot(random, Fallback(Wary), Learned(Wary)),
    "sage-regent-wary",
    "foreseeing regents"
)
{
    private static Hunting Wary => Hunting.OfLeaders with { Regents = true };
}

/// <summary>
/// Sage, counting each piece of the team won over from an enemy above its worth (<see cref="Hunting.Manpower"/>; the
/// user's report 13a07656, 2026-12-11: Oberon took Red's Nightrider rather than convert it, "a relatively powerful
/// piece which would have been more useful as part of our army then sitting in prison").
/// </summary>
public sealed class ManpowerSage(Random random) : Challenger(
    new SageBot(random, Fallback(Manned), Learned(Manned)),
    "sage-manpower",
    "counting pieces won over above their worth"
)
{
    private static Hunting Manned => Hunting.OfLeaders with { Manpower = true };
}

/// <summary>
/// Sage, weighing mercenaries for what a hire gains (<see cref="Hunting.Mercenaries"/>; the user, 2026-12-25: take
/// "extra care when using powerful mercenary pieces", which "if caught might be hired before they can escape", and
/// "consider hiring the powerful mercenary pieces whenever possible").
/// </summary>
public sealed class MercenarySage(Random random) : Challenger(
    new SageBot(random, Fallback(Hiring), Learned(Hiring)),
    "sage-mercenaries",
    "weighing mercenaries' hires"
)
{
    private static Hunting Hiring => Hunting.OfLeaders with { Mercenaries = true };
}

/// <summary>
/// Desdemona, her converters drawing nearer to what they could convert (<see cref="Hunting.Converges"/>; the user's
/// report 32b59836, 2026-12-25: "Why are yellow and green both staying out of the game?").
/// </summary>
public sealed class ConvergingDesdemona(Random random) : Challenger(
    FamilyBot.All(random).Single(bot => bot.Profile.Id == "desdemona").PlayingAs(
        new SageBot(
            random,
            SageWeights.Default with { Hunting = SageWeights.Default.Hunting with { Converges = Step } },
            SageWeights.Learned.ToImmutableDictionary(
                weights => weights.Key,
                weights => weights.Value with { Hunting = weights.Value.Hunting with { Converges = Step } }
            )
        )
    ),
    "desdemona-converging",
    "drawing her converters nearer to enemies"
)
{
    /// <summary>What each step counts against her (Proposed).</summary>
    private const double Step = 1;
}

/// <summary>
/// Desdemona converging (<see cref="ConvergingDesdemona"/>), and counting a piece of her team whose taker her
/// converters could convert as guarded (<see cref="Hunting.Lures"/>; the user, 2026-12-26: "bots should consider
/// sacrificing some of these as bate so that they can use other pieces to perform the conversions").
/// </summary>
public sealed class LuringDesdemona(Random random) : Challenger(
    FamilyBot.All(random).Single(bot => bot.Profile.Id == "desdemona").PlayingAs(
        new SageBot(
            random,
            Luring(SageWeights.Default),
            SageWeights.Learned.ToImmutableDictionary(weights => weights.Key, weights => Luring(weights.Value))
        )
    ),
    "desdemona-luring",
    "drawing her converters nearer and offering bait to convert its taker"
)
{
    private static SageWeights Luring(SageWeights weights) =>
        weights with { Hunting = weights.Hunting with { Converges = 1, Lures = true } };
}

/// <summary>
/// Sage, counting the piece a seat moves first to save as saved for certain, by a deliberate move
/// (<see cref="Hunting.SavesSurely"/>; the user's report 8d8fc4f7, 2026-12-05: Naresuan fled with its King rather than
/// take a Dragon Horse beside it).
/// </summary>
public sealed class SurelySavingSage(Random random) : Challenger(
    new SageBot(random, Fallback(Sure), Learned(Sure)),
    "sage-saving-surely",
    "counting the piece it saves first as saved"
)
{
    private static Hunting Sure => Hunting.OfLeaders with { SavesSurely = true };
}

/// <summary>
/// Tactician, counting a piece an enemy could convert as one its seat may save first, as from a capture, when the
/// converter's army moves later (<see cref="Hunting.SavesFromConversion"/>), and the piece it saves as saved for
/// certain, by a deliberate move (<see cref="Hunting.SavesSurely"/>; the user's report aff40b96, 2026-12-26:
/// Tactician moved its Chancellor away from Green's Rook rather than take it, fearing a conversion it could flee).
/// </summary>
public sealed class ConversionSavingTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(Saving),
        Learned(Saving)
    ),
    "tactician-saving-from-conversion",
    "fleeing conversions in turn"
)
{
    internal static Hunting Saving => Hunting.OfLeaders with { SavesFromConversion = true, SavesSurely = true };
}

/// <summary>
/// Sage, counting each cell its team controls, net of its enemies', a cell a side attacks no dearer than the other
/// (<see cref="Hunting.Controls"/>; the user, 2026-12-26: "prioritize developing moves and area control"; reports
/// aff40b96 and c462e3ed).
/// </summary>
public sealed class ControllingSage(Random random) : Challenger(
    new SageBot(random, Fallback(Controlling), Learned(Controlling)),
    "sage-controlling",
    "controlling the board"
)
{
    /// <summary>
    /// A cell controlled counts one (Proposed: on the two reports, half or more ranks tucking away last).
    /// </summary>
    internal static Hunting Controlling => Hunting.OfLeaders with { Controls = 1 };
}

/// <summary>Tactician, controlling the board as <see cref="ControllingSage"/> does.</summary>
public sealed class ControllingTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(ControllingSage.Controlling),
        Learned(ControllingSage.Controlling)
    ),
    "tactician-controlling",
    "controlling the board"
);

/// <summary>
/// Metis, controlling the board as <see cref="ControllingSage"/> does (report c462e3ed: Metis stays out).
/// </summary>
public sealed class ControllingMetis(Random random) : Challenger(
    new SageBot(
        random,
        Controlling(SageWeights.Default),
        SageWeights.Learned.ToImmutableDictionary(learned => learned.Key, learned => Controlling(learned.Value))
    ),
    "metis-controlling",
    "controlling the board"
)
{
    private static SageWeights Controlling(SageWeights weights) =>
        MetisBot.Positional(weights) with { Hunting = ControllingSage.Controlling };
}

/// <summary>
/// Sage, setting traps for enemy leaders and heavies (<see cref="Hunting.SetsTraps"/>; the user, 2026-12-03: "bots
/// that deliberately set traps rather than just luck into them").
/// </summary>
public sealed class TrappingSage(Random random) : Challenger(
    new SageBot(random, Fallback(Trapping), Learned(Trapping)),
    "sage-trapping",
    "setting traps"
)
{
    private static Hunting Trapping => Hunting.OfLeaders with { SetsTraps = true };
}

/// <summary>Sage, both foreseeing traps and setting them.</summary>
public sealed class TrapWiseSage(Random random) : Challenger(
    new SageBot(random, Fallback(Wise), Learned(Wise)),
    "sage-trap-wise",
    "foreseeing and setting traps"
)
{
    private static Hunting Wise => Hunting.OfLeaders with { Traps = true, SetsTraps = true };
}

/// <summary>
/// Sage, weighing each piece an enemy commands of an army not its own at a fifth of a point against it (the ruleset's
/// <c>commanded</c> measure, which Sage weighs at nothing). Taking an enemy leader hands its army to the leader's ally,
/// who then moves it on two turns a round, so the capture is weighed against the tempo it gives (the user,
/// 2026-12-03: capturing a leader "gives the enemy improved coordination and a faster tempo on shared pieces"). At
/// half a point on every side, its first weight, it lost to Sage 17–29 over 25 games each way, Grand Legions small.
/// </summary>
public sealed class CommandingSage(Random random) : Challenger(
    new SageBot(
        random,
        Commanding(SageWeights.Default),
        SageWeights.Learned.ToImmutableDictionary(learned => learned.Key, learned => Commanding(learned.Value))
    ),
    "sage-commanding",
    "minding command"
)
{
    private const string Commanded = "commanded";

    private static SageWeights Commanding(SageWeights weights) =>
        weights with { Measures = weights.Measures.SetItem(Commanded, new Sided(0, 0, 0.2)) };
}

/// <summary>
/// Sage, weighing a roll at its average, whatever it risks of its best sure move (the user, 2026-12-03: a bird in the
/// hand is their own bias, "it may not be correct for all bots to share it or to weigh it equally").
/// </summary>
public sealed class GamblingSage(Random random) : Challenger(
    new SageBot(random) { Hand = 1 },
    "sage-gambling",
    "rolling on the average"
);

/// <summary>
/// Sage, moving rather than pass on any tie, as all bots did before 2026-12-05 (the user, that day: "It is probably
/// worth testing whether/when being static is helping verse movement for movement's sake").
/// </summary>
public sealed class RestlessSage(Random random) : Challenger(
    new SageBot(random) { IsRestless = true },
    "sage-restless",
    "moving on every tie"
);

/// <summary>Sage, counting what a roll risks of its best sure move five times over, not three.</summary>
public sealed class PrudentSage(Random random) : Challenger(
    new SageBot(random) { Hand = 5 },
    "sage-prudent",
    "rolling seldom"
);

/// <summary>
/// Sage, closing in on the pieces it hunts in an endgame, each step between them and its team's nearest piece counted
/// against it at a tenth of a point of material (<see cref="Hunting.Approach"/>; X3, meandering on a near-empty board).
/// </summary>
public sealed class ClosingSage(Random random) : Challenger(
    new SageBot(random, Fallback(Closing), Learned(Closing)),
    "sage-closing",
    "closing in"
)
{
    internal static Hunting Closing => Hunting.OfLeaders with { Approach = 0.1 };
}

/// <summary>
/// Sage, keeping its own throne defended while an enemy leader is about (<see cref="Hunting.GuardsThrone"/>; report
/// 07acb743: Pythia's Raja wandered off, and Red took its throne and its army).
/// </summary>
public sealed class ThroneGuardSage(Random random) : Challenger(
    new SageBot(random, Fallback(Guarding), Learned(Guarding)),
    "sage-throne-guard",
    "defending its throne"
)
{
    internal static Hunting Guarding => Hunting.OfLeaders with { GuardsThrone = true };
}

/// <summary>Tactician, keeping its own throne defended as <see cref="ThroneGuardSage"/> does.</summary>
public sealed class ThroneGuardTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(ThroneGuardSage.Guarding),
        Learned(ThroneGuardSage.Guarding)
    ),
    "tactician-throne-guard",
    "defending its throne"
);

/// <summary>
/// Sage, counting a piece of the team an enemy piece alone attacks as lost only as likely as another army of the team,
/// moving first, fails to take that enemy piece (<see cref="Hunting.Forestalls"/>; report b253f67c, #674).
/// </summary>
public sealed class ForestallingSage(Random random) : Challenger(
    new SageBot(random, Fallback(Forestalling), Learned(Forestalling)),
    "sage-forestalling",
    "counting on allies to strike first"
)
{
    internal static Hunting Forestalling => Hunting.OfLeaders with { Forestalls = true };
}

/// <summary>Tactician, counting on allies to strike first as <see cref="ForestallingSage"/> does.</summary>
public sealed class ForestallingTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(ForestallingSage.Forestalling),
        Learned(ForestallingSage.Forestalling)
    ),
    "tactician-forestalling",
    "counting on allies to strike first"
);

/// <summary>Pythia, keeping her throne defended as <see cref="ThroneGuardSage"/> does, in her own judgement.</summary>
public sealed class ThroneGuardPythia(Random random) : Challenger(
    new PythiaBot(random) { GuardsThrone = true },
    "pythia-throne-guard",
    "defending its throne"
);

/// <summary>
/// Sage, weighing each side's Pawns near promoting (the ruleset's <c>pawns-near-promotion</c> measure: one over the
/// rows each has still to go) at <see cref="Weight"/> a unit, for every side, the enemy's against it (Proposed: less
/// than a Pawn gains promoting, 3 points of material, as the measure ends when it promotes, so that the last step
/// still gains; report f7440292, 2026-12-13, #671: "Why isn't green moving its pawns to the promotion squares!?", Sage
/// passing over a Pawn three rows from promoting, the far rows empty, for a Horse's step).
/// </summary>
public sealed class PromotingSage(Random random) : Challenger(
    new SageBot(
        random,
        Promoting(SageWeights.Default),
        SageWeights.Learned.ToImmutableDictionary(learned => learned.Key, learned => Promoting(learned.Value))
    ),
    "sage-promoting",
    "pushing Pawns"
)
{
    private const string NearPromotion = "pawns-near-promotion";

    /// <summary>How much a unit of the measure counts, on every side (Proposed).</summary>
    public const double Weight = 2;

    internal static SageWeights Promoting(SageWeights weights) =>
        weights with { Measures = weights.Measures.SetItem(NearPromotion, new Sided(Weight, Weight, Weight)) };
}

/// <summary>Tactician, pushing Pawns as <see cref="PromotingSage"/> does.</summary>
public sealed class PromotingTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        PromotingSage.Promoting(SageWeights.Default),
        SageWeights.Learned.ToImmutableDictionary(
            learned => learned.Key,
            learned => PromotingSage.Promoting(learned.Value)
        )
    ),
    "tactician-promoting",
    "pushing Pawns"
);

/// <summary>
/// Pythia, counting what her team could win taking first, before the enemy piece's army moves, for her
/// (<see cref="PythiaBot.Strikes"/>; report fe7bb866, #677: she would not line her Rook up with Yellow's, for the user,
/// moving her army before Yellow, to take it).
/// </summary>
public sealed class StrikingPythia(Random random) : Challenger(
    new PythiaBot(random) { Strikes = true },
    "pythia-striking",
    "striking first"
);

/// <summary>
/// Pythia, making no move that shuts a heavy of her team in (<see cref="PythiaBot.KeepsFree"/>; report a2db4bd8, #564:
/// Athena shut the user's Elephant into its corner).
/// </summary>
public sealed class FreeingPythia(Random random) : Challenger(
    new PythiaBot(random) { KeepsFree = true },
    "pythia-freeing",
    "keeping heavies free"
);

/// <summary>Athena, keeping heavies free as <see cref="FreeingPythia"/> does.</summary>
public sealed class FreeingAthena(Random random) : Challenger(
    new AthenaBot(random) { KeepsFree = true },
    "athena-freeing",
    "keeping heavies free"
);

/// <summary>Athena, striking first as <see cref="StrikingPythia"/> does.</summary>
public sealed class StrikingAthena(Random random) : Challenger(
    new AthenaBot(random) { Strikes = true },
    "athena-striking",
    "striking first"
);

/// <summary>
/// Pythia counting a piece of the team lost though the team moves first and could take its attacker, as before
/// 2026-12-17 (<see cref="PythiaBot.IsUntimed"/>): to measure the timing her guard has now.
/// </summary>
public sealed class UntimedPythia(Random random) : Challenger(
    new PythiaBot(random) { IsUntimed = true },
    "pythia-untimed",
    "guarding untimed"
);

/// <summary>
/// Pythia, counting what a prisoner's escape could cost her team (<see cref="PythiaBot.Escapes"/>), as Sage does: so
/// that her Raja steps off a throne that commands nothing, its owner's Raja able to escape onto it (docs/backlog.md,
/// "Seated Rajas").
/// </summary>
public sealed class EscapeWaryPythia(Random random) : Challenger(
    new PythiaBot(random) { Escapes = true },
    "pythia-escape-wary",
    "wary of escapes"
);

/// <summary>Athena guarding untimed, as <see cref="UntimedPythia"/> does.</summary>
public sealed class UntimedAthena(Random random) : Challenger(
    new AthenaBot(random) { IsUntimed = true },
    "athena-untimed",
    "guarding untimed"
);

/// <summary>Tactician, closing in as <see cref="ClosingSage"/> does.</summary>
public sealed class ClosingTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(ClosingSage.Closing),
        Learned(ClosingSage.Closing)
    ),
    "tactician-closing",
    "closing in"
);

/// <summary>
/// Tactician, judging every line at the end of a turn, a seat's further decisions in its turn taking the look no
/// further (<see cref="TacticianBot.IsTurnWise"/>; game ffd8fbd2, action 37: its Raja stepped off its throne to be
/// taken, a line ending at its own second move set against one ending at Green's reply).
/// </summary>
public sealed class TurnWiseTactician(Random random) : Challenger(
    new TacticianBot(random) { IsTurnWise = true },
    "tactician-turns",
    "judging whole turns"
);

/// <summary>
/// Tactician planning its whole turn before it looks past it, every way of going on seen, and looking past it a whole
/// turn at a time (<see cref="TacticianBot.PlansTheTurn"/>).
/// </summary>
public sealed class TurnPlanningTactician(Random random) : Challenger(
    new TacticianBot(random) { PlansTheTurn = true },
    "tactician-planning",
    "planning the whole turn first"
);
/// <summary>Tactician, weighing a roll at its average, as <see cref="GamblingSage"/> does.</summary>
public sealed class GamblingTactician(Random random) : Challenger(
    new TacticianBot(random) { Hand = 1 },
    "tactician-gambling",
    "rolling on the average"
);

/// <summary>
/// Athena, her network's judgement steadied ten times as much by Sage's (2026-11-27: between quiet moves it swung by
/// more than a Rook left to be taken counted).
/// </summary>
public sealed class SteadyAthena(Random random) : Challenger(
    new AthenaBot(random) { Steadiness = 0.02 },
    "athena-steady",
    "steadier"
);

/// <summary>
/// Athena guarding only the piece she moves, and only from being left unguarded, as before 2026-12-04: to measure
/// whether guarding every piece of the team from a losing exchange (Careful.Exposes) costs her anything.
/// </summary>
public sealed class LenientAthena(Random random) : Challenger(
    new AthenaBot(random) { GuardsOnlyTheMoved = true },
    "athena-lenient",
    "guarding only the piece moved"
);

/// <summary>
/// Athena, judging by a network that sees the board square by square (<c>--view board</c>), as trained locally into
/// <c>artifacts/athena-board/best.json</c> (scripts/athena-rounds.py); with none there, she knows no game. To play
/// against Athena as she is, before such a network ships.
/// </summary>
public sealed class BoardAthena(Random random) : Challenger(
    new AthenaBot(random, Trained()),
    "athena-board",
    "seeing the board"
)
{
    private static ImmutableDictionary<string, ValueNetworkData> Trained()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Zaturnava.slnx")))
        {
            folder = folder.Parent;
        }

        string? path = folder is null ? null : Path.Combine(folder.FullName, "artifacts", "athena-board", "best.json");
        ValueNetworkData? data = path is not null && File.Exists(path)
            ? JsonSerializer.Deserialize<ValueNetworkData>(File.ReadAllText(path), JsonSerializerOptions.Web)
            : null;
        return data is not null
            ? ImmutableDictionary<string, ValueNetworkData>.Empty.Add(data.RulesetId, data)
            : [];
    }
}

/// <summary>
/// Tactician, hunting leaders as it does, but guarding its allies' thrones too: the guard apart from the hunt for
/// heavies (2026-11-27: the two together lost 43 to 56).
/// </summary>
public sealed class GuardingTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(Guarding),
        Learned(Guarding)
    ),
    "tactician-guarding",
    "guarding allies' thrones"
)
{
    private static Hunting Guarding => Hunting.OfLeaders with { AlliedThrones = true };
}

/// <summary>
/// Tactician, hunting heavy pieces before leaders, but counting no more than one escape of each, and that as likely
/// as the dice let it move (the user, 2026-11-27: "it only just needs one unguarded square"); its allies' thrones as
/// it does.
/// </summary>
public sealed class CorneringTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(Cornering),
        Learned(Cornering)
    ),
    "tactician-cornering",
    "cornering heavies"
)
{
    private static Hunting Cornering => Hunting.OfHeavies with { AlliedThrones = false, Escapes = 1 };
}

/// <summary>
/// Tactician, cornering heavy pieces as <see cref="CorneringTactician"/> does, but each escape counted only as safe as
/// the team's pieces that move first leave it, by distance, the dice and who moves first, together (the user,
/// 2026-11-27).
/// </summary>
public sealed class TimingTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(Timing),
        Learned(Timing)
    ),
    "tactician-timing",
    "cornering heavies, in time"
)
{
    private static Hunting Timing => Hunting.OfHeavies with { AlliedThrones = false, Escapes = 1, Timed = true };
}

/// <summary>Tactician, hunting heavy pieces before leaders, and guarding its allies' thrones.</summary>
public sealed class HuntingTactician(Random random) : Challenger(
    new TacticianBot(
        random,
        TacticianBot.Budget,
        TacticianBot.Width,
        Fallback(Hunting.OfHeavies),
        Learned(Hunting.OfHeavies)
    ),
    "tactician-hunting",
    "hunting heavies"
);

/// <summary>
/// Metis, valuing a piece as a weapon and as a target, not for existing (the user, 2026-12-04: "we don't get points
/// for existence. It's only worth more as a target or as a weapon"; 2026-12-17: "playing for points is just 2D
/// backgammon and short term gains will often lead to long term losses"): each piece on the board counts a quarter of
/// its price, every cell each side attacks a point, and what an enemy could take next at its full price, as Metis
/// counts it. Metis counts every piece at its price and attacks at nothing, so it promotes for the price (#559, #560:
/// a Silver General on an enemy throne, the user's Shogi Knight a Gold General "with limited mobility and no support
/// surrounded by enemies") and trades a strong piece for a weak leader (#664).
/// </summary>
public sealed class ArmedMetis(Random random) : Challenger(
    new SageBot(
        random,
        Armed(SageWeights.Default),
        SageWeights.Learned.ToImmutableDictionary(learned => learned.Key, learned => Armed(learned.Value))
    ),
    "metis-armed",
    "as weapons and targets"
)
{
    private const double Existing = 0.25;

    private static SageWeights Armed(SageWeights weights) =>
        weights with
        {
            Score = Sided.Alike(0),
            Material = new Sided(
                weights.Material.Own * Existing,
                weights.Material.Ally * Existing,
                weights.Material.Enemy * Existing
            ),
            Mobility = Sided.Alike(1),
            Exposure = Math.Max(weights.Exposure, Math.Max(weights.Material.Own, weights.Material.Ally)),
        };
}
