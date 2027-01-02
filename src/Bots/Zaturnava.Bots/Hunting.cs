namespace Net.NowhereAtAll.Zaturnava.Bots;

/// <summary>
/// What the bots that weigh a position as Sage does hunt, and guard against: in an endgame, how much pressing each
/// enemy leader counts (<see cref="Leaders"/>) and each enemy heavy piece (<see cref="Heavies"/>), as shares of the
/// press (<see cref="Endgame.Pressure"/>), and how many of a hunted piece's escapes count (<see cref="Escapes"/>); and
/// whether an enemy leader that could step onto the empty throne of an ally counts, as one onto the bot's own does
/// (<see cref="AlliedThrones"/>). Not tuned with the weights: each way is a bot's own, played against the others to
/// see which wins (the user, 2026-11-27: "we can/should have different bots with different approaches so we have
/// proof instead of speculation").
/// </summary>
public sealed record Hunting(double Leaders, double Heavies, bool AlliedThrones)
{
    /// <summary>The worth that counts as much again as a throne held: a Rook's, about (Proposed).</summary>
    public const int StakeUnit = 5;

    /// <summary>
    /// How many of a hunted piece's escapes count, at most, each as likely as the dice are to let it move: all, and
    /// each for certain, unless set (<see cref="Endgame.Pressure"/>).
    /// </summary>
    public int? Escapes { get; init; }

    /// <summary>
    /// Whether, with <see cref="Escapes"/> set, each escape counts only as safe as the team's pieces that move first
    /// leave it (<see cref="Endgame.Pressure"/>): by distance, the dice and who moves first, together.
    /// </summary>
    public bool Timed { get; init; }

    /// <summary>
    /// Whether a fork an enemy could make on its next move counts against the team, as a piece left to be taken does
    /// (<see cref="Careful.ForkThreat"/>): unset, only attacks already standing count.
    /// </summary>
    public bool Forks { get; init; }

    /// <summary>
    /// Whether an enemy move that newly attacks a leader or heavy of the team, before the piece's own army moves,
    /// counts against it, before the attack lands (<see cref="Careful.TrapThreat"/>): in full, if the piece would have
    /// nowhere safe to flee; else as likely as the dice let the attacker move twice, taking on the same turn (the user,
    /// 2026-12-03: bots "need to think more about downstream movements to keep their leaders and heavies safe"; report
    /// 8d8fc4f7). Unset, only attacks already standing count.
    /// </summary>
    public bool Traps { get; init; }

    /// <summary>
    /// Whether a piece of an enemy army that two enemy seats move one after the other counts against the team for what
    /// it could reach and take before the team can answer (<see cref="Careful.RegentThreat"/>; report e88fcaa5,
    /// 2026-12-11). Unset, a regent's second move is not foreseen.
    /// </summary>
    public bool Regents { get; init; }

    /// <summary>
    /// Whether each piece of the team that started in an enemy army, won over (converted, or hired), counts for more
    /// than its worth, by <see cref="Appraisal"/>'s share: a piece that fights for the team and cannot escape, where a
    /// prisoner only waits (report 13a07656, 2026-12-11: Oberon took Red's Nightrider rather than convert it; the user,
    /// 2026-12-12: "a relatively powerful piece which would have been more useful as part of our army then sitting in
    /// prison"). Unset, a piece counts its worth whoever it started with. Only in a game dealt its armies, whose
    /// starting position is kept (<see cref="Engine.Rules.GameState.Start"/>).
    /// </summary>
    public bool Manpower { get; init; }

    /// <summary>
    /// Whether mercenaries count for what a hire would gain (<see cref="Turncoats"/>): the team's own, taken, as lost
    /// beyond their worth by what hiring them would gain an enemy who could afford it; and an enemy's, held prisoner,
    /// as worth hiring whenever the hire gains and the team stays within a clear lead of its enemies, not only clearly
    /// ahead (<see cref="Denial"/>). Unset, a mercenary counts as any piece, and is hired only to deny it, clearly
    /// ahead.
    /// </summary>
    public bool Mercenaries { get; init; }

    /// <summary>
    /// Whether a trap the team could set on its next move counts for it (<see cref="Careful.TrapChance"/>), at half
    /// (<see cref="Appraisal"/>), as the enemy may see it coming (the user, 2026-12-03: "bots that deliberately set
    /// traps rather than just luck into them"). A trap already set counts anyway, as a threat the enemy cannot flee.
    /// Unset, none counts.
    /// </summary>
    public bool SetsTraps { get; init; }

    /// <summary>
    /// Whether a throne not an ally's, held by a leader, counts by what it controls: one, and as many again as the
    /// pieces its owner still has are worth, in <see cref="StakeUnit"/>s; not, it counts one, whatever it controls (the
    /// user, 2026-11-27: seizing a throne seldom matters, "but when it counts, it really can count").
    /// </summary>
    public bool ThronesByStake { get; init; }

    /// <summary>
    /// Whether an enemy leader that could reach the bot's own throne before it is stopped counts against it, by the
    /// army it would take (<see cref="Careful.ThroneGuard"/>; report 07acb743, 2026-12-05: Pythia's Raja wandered off,
    /// and Red took its throne and its army). Unset, only an enemy leader one move from it counts, by its own worth.
    /// </summary>
    public bool GuardsThrone { get; init; }

    /// <summary>
    /// Whether a piece of the team behind another on the line of its attack, a battery (two Rooks on a file) or a piece
    /// x-raying through the first, counts among the team's takers when it weighs what it could win from a defended
    /// enemy piece (<c>Careful.Revealed</c>), as the enemy's do against it already (the user's report d91e32d5,
    /// 2026-12-12, #662: Red, with three Rooks, "should be creating a battery on the bottom of the board rather than
    /// running away in fear"). Unset, only the pieces attacking it directly count.
    /// </summary>
    public bool Batteries { get; init; }

    /// <summary>
    /// Whether a leader of the team one move from an enemy throne it could hold counts for the team, at
    /// <see cref="Careful.SeizeShare"/> of what sitting there would (<see cref="Careful.ThroneChance"/>; the user's
    /// report daa39fd7, 2026-12-23, #772: with Red's Chancellor near and Black's pieces several steps off, "the throne
    /// could have been taken by the fairy general and held"). Unset, a throne counts only once a leader sits on it.
    /// </summary>
    public bool SeizesThrones { get; init; }

    /// <summary>
    /// Whether a piece of the team that an enemy piece alone attacks counts as lost only as likely as another of the
    /// team's armies, moving before that enemy piece's, fails to take it first, its dice not letting it
    /// (<see cref="Careful.ForestallingOf"/>; the user's report b253f67c,
    /// 2026-12-13, #674: Tactician would not take Yellow's Chancellor with the user's, as Yellow's Cannon, moved on
    /// Red's turn, could then attack its King, though the user, moving before Yellow, could take the Cannon). Unset,
    /// it counts in full.
    /// </summary>
    public bool Forestalls { get; init; }

    /// <summary>
    /// What each step between a hunted piece and the team's nearest piece counts against the team, by the piece's
    /// share, in an endgame (<see cref="Endgame.Pressure"/>): so that closing in pays before any attack lands, where a
    /// piece far off otherwise gains nothing by drawing nearer and wanders (X3, playtest 2026-11-15: meandering on a
    /// near-empty board). None, unless set.
    /// </summary>
    public double Approach { get; init; }

    /// <summary>
    /// Whether <see cref="Approach"/> counts the moves the team's nearest piece needs, as it moves, around what stands
    /// in its way, to attack a hunted piece (<see cref="Endgame.MovesTo"/>), rather than a King's steps to stand beside
    /// it (the user, 2027-01-02: "if there is no direct path to anywhere desireable, they always decide to go nowhere
    /// rather than make a detour or open a path"). Unset, a King's steps.
    /// </summary>
    public bool ByMoves { get; init; }

    /// <summary>
    /// What each cell counts against the team, by a hunted leader's share, in an endgame, that the leader could walk to
    /// over empty cells the team does not attack (<see cref="Endgame.Pressure"/>): the box it is shut in, so that
    /// shrinking it is progress. <see cref="Endgame.PerRoom"/>, unless set.
    /// </summary>
    public double Confines { get; init; } = Endgame.PerRoom;

    /// <summary>
    /// How much more the team's lead on points counts as the rounds with no piece taken run out
    /// (<see cref="Appraisal"/>'s clock): by the square of the share of them gone. <see cref="Endgame.PerClock"/>,
    /// unless set.
    /// </summary>
    public double Clock { get; init; } = Endgame.PerClock;

    /// <summary>
    /// What each step a converter of the bot's own army and a partner of its army need to hold an enemy piece between
    /// them counts against it, at any time (<see cref="Careful.ConverterSteps"/>): so that a Witness, which attacks
    /// nothing, draws nearer, with help, to what it could convert, where every move it made short of a conversion one
    /// move off was worth standing still, and
    /// Desdemona's army stayed home (the user's report 32b59836, 2026-12-25, game 17084401: "Why are yellow and green
    /// both staying out of the game?"; the user, 2026-12-26: "they should still be able to move their own pieces
    /// sometimes"). One, for every bot, unless set: every bot should use every piece it has, converters too (the
    /// user, 2027-01-01: "All bots should know how to use converters"), where only Desdemona had counted it; an army
    /// without converters counts none.
    /// </summary>
    public double Converges { get; init; } = 1;

    /// <summary>
    /// Whether a piece of the team an enemy could take counts as guarded by a converter of the team that could convert
    /// the taker where it lands (<see cref="Careful.ConvertingRetakers"/>): bait, cheaper than what takes it, costs
    /// nothing, so that the team may offer it (the user, 2026-12-26: "bots should consider sacrificing some of these as
    /// bate so that they can use other pieces to perform the conversions"). Unset, only taking back guards.
    /// </summary>
    public bool Lures { get; init; }

    /// <summary>
    /// Whether the one piece a seat moves first to save counts as saved for certain, as a deliberate move, open at
    /// every turn (rules.md §4), always may move it, not only as likely as the dice let it
    /// (<see cref="Careful.Exposure(Engine.Decisions.DecisionRequest, Engine.Rules.GameState)"/>; the user's report
    /// 8d8fc4f7, 2026-12-05: Naresuan, Red, fled with its King rather than take Green's Dragon Horse beside it, the
    /// King left on the Horse's cell counted lost a third of the time to Black's Dragon King, though Red moved
    /// first). Unset, as likely as the dice.
    /// </summary>
    public bool SavesSurely { get; init; }

    /// <summary>
    /// Whether a piece of the team an enemy could convert counts among what the team may lose as one it may take,
    /// in turn (<see cref="Careful.Exposure(Engine.Decisions.DecisionRequest, Engine.Rules.GameState)"/>): a converter
    /// whose army moves after the piece's, the seat moving it first may save it from, as from a capture (the user's
    /// report aff40b96, 2026-12-26, game f6faa162: Tactician, Red, moved its Chancellor away from Green's Rook rather
    /// than take it, as a Witness could then come beside it and the Pilgrim after it, though Red moved before Green
    /// and could step aside). Unset, the worst conversion an enemy could make counts in full, whoever moves first.
    /// </summary>
    public bool SavesFromConversion { get; init; }

    /// <summary>
    /// How much each cell the team controls counts, net of those its enemies control (<see cref="Appraisal.Control"/>):
    /// a cell a side attacks where its cheapest attacker is no dearer than the other side's, so that the other side
    /// may not safely go there. So bringing a piece into play, out of the army behind it, counts, and tucking a heavy
    /// away behind its own does not (the user, 2026-12-26: "it is worth making movements so that pieces have greater
    /// mobility and visibility, not just so they might make attacks based on where pieces now are, but to control
    /// where enemy pieces may go, or at least may safely go, and thereby constrain the outcome of the game"; and "You
    /// should prioritize developing moves and area control since that seems very sorely to be missing"; reports
    /// aff40b96 and c462e3ed). None, unless set.
    /// </summary>
    public double Controls { get; init; }

    /// <summary>
    /// How much each of the bot's own pieces counts that is developed (<see cref="Appraisal.Developed"/>): out of its
    /// home rows, or at work in them. Development, not movement for its own sake: once the army is out and working,
    /// moving gains nothing by it, and a roll for a good capture may then be worth more than a sure move (the user,
    /// 2026-12-27, on #874: "At the point where there isn't really anything/much to gain by moving, then it makes
    /// sense to roll"). For every bot, whoever's pieces they are, dealt, converted or commanded (report 765fca91,
    /// game 427e17fb: Palamedes' Checkers Men rolled for a one-in-nine capture and passed, never developing); each
    /// bot may weigh it its own way. A quarter, unless set (Proposed), times what
    /// <see cref="Appraisal.Development"/> counts: half a piece's worth for the first brought out, a quarter at half,
    /// little once all are.
    /// </summary>
    public double Develops { get; init; } = DevelopStep;

    /// <summary>What <see cref="Develops"/> is, unless set.</summary>
    public const double DevelopStep = 0.25;

    /// <summary>
    /// Whether the team finishes off an enemy nearly gone (<see cref="Endgame.IsLopsided"/>): every enemy piece then
    /// pressed as leaders are in an endgame, and each step towards it counting (<see cref="Endgame.FinishApproach"/>),
    /// however many pieces are left on the board (the user's report da258131, 2026-12-26, game 9c2b9a7c: Black and
    /// Green, Sage and Metis, 288 on the board against Yellow's 15, trailing on points, rolled while the quiet count
    /// ran out on them; and "The intelligent bots don't know how to play end games or otherwise finish off their
    /// opponents"). Unset, only an endgame by the count of pieces presses, and only leaders and heavies.
    /// </summary>
    public bool Finishes { get; init; }

    /// <summary>As the bots have hunted since the endgame came (2026-11-25): the enemy's leaders alone.</summary>
    public static Hunting OfLeaders { get; } = new(Leaders: 1, Heavies: 0, AlliedThrones: false);

    /// <summary>
    /// As the user would have it (2026-11-27): "eliminating in on enemy rooks or other heavies should generally take
    /// priority over eliminating enemy leaders since eliminating the leaders doesn't necessarily end the game and
    /// _most_ of them have limited mobility"; and "the most dangerous thing about the enemy leaders ... is their
    /// ability to take the throne". Shares Proposed.
    /// </summary>
    public static Hunting OfHeavies { get; } = new(Leaders: 0.5, Heavies: 1, AlliedThrones: true);
}
