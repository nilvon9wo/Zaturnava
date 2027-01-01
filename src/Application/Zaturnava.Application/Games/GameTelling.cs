using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Games;

/// <summary>
/// What has happened in a game, told for people in the ruleset's own names, once, as it happens: each event told
/// knowing those before it (a move says if it was rolled for), and kept (<see cref="ToldLog"/>) with the game, so that
/// showing it never replays it.
/// </summary>
public static class GameTelling
{
    /// <summary>How many of the latest lines a log keeps, besides every highlight before them.</summary>
    public const int Length = 40;

    /// <summary>What each kind of restriction limits, for people: "where it goes", "how it moves".</summary>
    public static ImmutableDictionary<LiftKind, string> LimitOf { get; } =
        ImmutableDictionary<LiftKind, string>.Empty
            .Add(LiftKind.Movement, "how it moves")
            .Add(LiftKind.Area, "where it goes");

    /// <summary>
    /// The log <paramref name="log"/> was, with <paramref name="events"/> told after it: the latest
    /// <see cref="Length"/> lines, and every highlight before them.
    /// </summary>
    public static ToldLog Told(
        [Required] IRulesApplying rules,
        [Required] ToldLog log,
        [Required] IEnumerable<GameEvent> events
    )
    {
        Teller told = events.Aggregate(
            new Teller(rules, log),
            (teller, happened) => teller.Tell(happened, teller.Log.Count)
        );
        ImmutableList<LogLine> lines = told.Log.Lines;
        return told.Log with
        {
            Lines = lines.Count > Length
                ?
                [
                    .. lines.Take(lines.Count - Length).Where(line => LogLine.Highlights.Contains(line.Kind)),
                    .. lines.TakeLast(Length),
                ]
                : lines,
        };
    }

    /// <summary>
    /// What the ruleset's leaders are called, for people: its one kind of leader's name, "Raja"; "leader", if it has
    /// several or names none (the user's report 0a266207, 2026-12-23: "there is no 'Raja' in Grand Legions").
    /// </summary>
    public static string LeaderOf([Required] IRulesApplying rules)
    {
        ImmutableList<PieceKindId> leaders = [.. rules.Kinds.Where(rules.IsLeader)];
        return leaders.Count == 1 ? rules.NameOf(leaders[0]) : "leader";
    }

    /// <summary>"Black", "Black and Green", "Black, Yellow and Green".</summary>
    public static string Listed([Required] IRulesApplying rules, [Required] ImmutableList<SeatId> seats)
    {
        ImmutableList<string> names = [.. seats.Select(rules.NameOf)];
        return names.Count > 1
            ? $"{string.Join(", ", names.RemoveAt(names.Count - 1))} and {names[^1]}"
            : names[0];
    }

    /// <summary>"Black and Green won: only one team has pieces left.", or "The game is drawn: ...".</summary>
    public static string Story([Required] IRulesApplying rules, [Required] GameOutcome outcome) =>
        outcome.IsDraw
            ? $"The game is drawn: {outcome.Reason}."
            : $"{Listed(rules, outcome.Winners)} won: {outcome.Reason}.";
}

/// <summary>
/// A game's log as told so far (<see cref="GameTelling"/>): its lines kept, how many things have been told in all,
/// whether the seat whose turn it is has rolled yet, whom an occupier moves for while it shares that turn, and the
/// piece moved last, which takes whatever the move takes: all a teller needs to tell what happens next.
/// </summary>
public sealed record ToldLog(
    ImmutableList<LogLine> Lines,
    int Count,
    bool HasRolled,
    SeatId? SharedFor,
    Piece? LastMoved
)
{
    /// <summary>A game's log before anything has happened.</summary>
    public static readonly ToldLog Empty = new([], 0, HasRolled: false, SharedFor: null, LastMoved: null);
}

/// <summary>Tells one event after another, into a log (<see cref="ToldLog"/>).</summary>
internal sealed record Teller(IRulesApplying Rules, ToldLog Log)
{
    /// <summary>What the ruleset's leaders are called (<see cref="GameTelling.LeaderOf"/>).</summary>
    private string Leader => GameTelling.LeaderOf(this.Rules);

    public Teller Tell(GameEvent happened, int number) =>
        (happened switch
        {
            RollOffRolled rolled => this.Add(
                number,
                LogLine.RolledOff,
                rolled.Seat,
                $"{this.Name(rolled.Seat)} rolled {Text(rolled.Value)} to see who goes first."
            ),
            RollOffTied tied => this.Add(
                number,
                LogLine.RolledOff,
                tied.Seats[0],
                $"{GameTelling.Listed(this.Rules, tied.Seats)} rolled highest together, and roll again."
            ),
            RollOffWon won => this.Add(
                number,
                LogLine.RolledOff,
                won.Seat,
                $"{this.Name(won.Seat)} goes first, with the {this.Face(won.Value)} they rolled."
            ).Rolled(isRolled: true),
            DiceRolled rolled => this.Add(
                number,
                LogLine.Rolled,
                rolled.Seat,
                $"{this.Name(rolled.Seat)} rolled {this.Faces(rolled.Values)}."
            ).Rolled(isRolled: true),
            DiceForfeited forfeited => this.Add(
                number,
                LogLine.Forfeited,
                forfeited.Seat,
                $"{this.Name(forfeited.Seat)} could move nothing{this.OfWhom()} with "
                    + $"{this.Faces(forfeited.Values)}, so lost {(forfeited.Values.Count == 1 ? "it" : "them")}."
            ),
            PieceMoved moved => this.Moved(number, moved),
            PawnsSwapped swapped => this.Swapped(number, swapped),
            PieceCaptured captured => this.Captured(number, captured),
            PieceConverted converted => this.Changed(
                number,
                LogLine.Captured,
                converted.ConvertedTo,
                $"{this.Name(converted.ConvertedTo)} converted {this.Name(converted.Piece.Owner)}'s "
                    + $"{this.Rules.NameOf(converted.Piece.Kind)} on "
                    + $"{this.Rules.Topology.NameOf(converted.Cell)}: it is now theirs"
                    + $"{(converted.Points > 0 ? $" ({Scored(converted.Points)})" : string.Empty)}.",
                converted.Cell
            ),
            LeadersFacedOff faced => this.FacedOff(number, faced),
            CommandBegun begun => this.Add(number, LogLine.Command, begun.Commander, this.Begun(begun)),
            CommandEnded ended => this.Ended(
                number,
                LogLine.Command,
                ended.Commander,
                $"{this.Name(ended.Commander)} no longer controls {this.Name(ended.Army)}'s army."
            ),
            EmpireBegun empire => this.Add(
                number,
                LogLine.Empire,
                empire.Rulers[0],
                $"{GameTelling.Listed(this.Rules, empire.Rulers)} now rule an empire: no enemy {this.Leader} is left "
                    + $"on the board, and one of them commands an ally's army. It scores only as the last enemy "
                    + $"{this.Leader} is taken, so no one scores for it now."
            ),
            EmpireEnded fallen => this.Ended(
                number,
                LogLine.Empire,
                fallen.Rulers[0],
                $"{GameTelling.Listed(this.Rules, fallen.Rulers)}'s empire is over."
            ),
            PiecePromoted promoted => this.Promoted(number, promoted),
            RansomWindowOpened window => this.Add(
                number,
                LogLine.Ransom,
                window.Seat,
                $"{this.Name(window.Seat)}'s turn is over, but they may still offer prisoners back."
            ),
            RansomOffered offered => this.Add(
                number,
                LogLine.Ransom,
                offered.Offer.From,
                $"{this.Name(offered.Offer.From)} offered {this.Name(offered.Offer.To)} "
                    + $"{Prisoners(offered.Offer.Given.Count)} back, {Asking(offered.Offer.Asked.Count)}."
            ),
            PrisonersReleased released => this.Add(
                number,
                LogLine.Ransom,
                released.Offer.From,
                $"{this.Name(released.Offer.From)} released {Prisoners(released.Offer.Given.Count)} of "
                    + $"{this.Whose(released.Offer.To, released.Offer.From)} own."
            ),
            RansomAccepted accepted => this.Add(
                number,
                LogLine.Ransom,
                accepted.Offer.To,
                $"{this.Name(accepted.Offer.To)} accepted {this.Name(accepted.Offer.From)}'s offer."
            ),
            RansomRewarded rewarded => this.Add(
                number,
                LogLine.Bonus,
                rewarded.Seat,
                $"{this.Name(rewarded.Seat)} scored for accepting, for the prisoners they sent home "
                    + $"(+{rewarded.Points})."
            ),
            RansomDeclined declined => this.Add(
                number,
                LogLine.Declined,
                declined.Offer.To,
                $"{this.Name(declined.Offer.To)} declined {this.Name(declined.Offer.From)}'s offer."
            ),
            PieceReturned returned => this.Returned(number, returned),
            PieceEscaped escaped => this.Escaped(number, escaped),
            PieceFled fled => this.Add(
                number,
                LogLine.Escaped,
                fled.FledBy,
                $"{this.Name(fled.Piece.Owner)}'s {this.Rules.NameOf(fled.Piece.Kind)} escaped the board from "
                    + $"{this.Rules.Topology.NameOf(fled.Cell)}: no one can take it until it comes back."
            ),
            PieceCapturedInPlace taken => this.Changed(
                number,
                LogLine.Moved,
                taken.CapturedBy,
                $"{this.Name(taken.CapturedBy)}'s {this.Rules.NameOf(taken.Captor.Kind)} on "
                    + $"{this.Rules.Topology.NameOf(taken.Cell)} captured {this.Name(taken.Piece.Owner)}'s "
                    + $"{this.Rules.NameOf(taken.Piece.Kind)} on {this.Rules.Topology.NameOf(taken.Target)}, "
                    + "hemmed in.",
                taken.Target
            ),
            PieceHired hired => this.Add(
                number,
                LogLine.Escaped,
                hired.HiredBy,
                $"{this.Name(hired.HiredBy)} hired {this.Name(hired.Piece.Owner)}'s "
                    + $"{this.Rules.NameOf(hired.Piece.Kind)}, a mercenary, paying {Text(hired.Cost)} points."
            ),
            PieceDeployed deployed => this.Add(
                number,
                LogLine.Escaped,
                deployed.Piece.Owner,
                $"{this.Name(deployed.Piece.Owner)} placed their hired {this.Rules.NameOf(deployed.Piece.Kind)} on "
                    + $"{this.Rules.Topology.NameOf(deployed.Cell)}."
            ),
            CapturePointsShared shared => this.Add(
                number,
                LogLine.Bonus,
                shared.To,
                $"{this.Name(shared.From)} shared {Text(shared.Points)} of those points with {this.Name(shared.To)}, "
                + "who took part."
            ),
            RajaCapturedOnThrone onThrone => this.Add(
                number,
                LogLine.Bonus,
                onThrone.CapturedBy,
                $"{this.Name(onThrone.CapturedBy)} took that {this.Rules.NameOf(onThrone.Raja.Kind)} on "
                    + (onThrone.Throne is { } throne ? $"{this.Name(throne)}'s" : "its own")
                    + $" throne (+{Text(onThrone.Points)} more)."
            ),
            LeaderConvertedOnThrone converted => this.Add(
                number,
                LogLine.Bonus,
                converted.ConvertedTo,
                $"{this.Name(converted.ConvertedTo)} converted that {this.Rules.NameOf(converted.Leader.Kind)} on "
                    + (converted.Throne == converted.Leader.Owner ? "its own" : $"{this.Name(converted.Throne)}'s")
                    + $" throne (+{Text(converted.Points)})."
            ),
            BoatTriumph triumph => this.Add(
                number,
                LogLine.Bonus,
                triumph.Seat,
                triumph.Seat == triumph.Triumpher
                    ? $"{this.Name(triumph.Seat)} made a Boat triumph, every army's Boat on one square of four "
                        + $"(+{Text(triumph.Points)} more)."
                    : $"{this.Name(triumph.Seat)} scored for {this.Name(triumph.Triumpher)}'s Boat triumph "
                        + $"(+{Text(triumph.Points)})."
            ),
            EmpireCreated empire => this.Add(
                number,
                LogLine.Empire,
                empire.Creator,
                $"{this.Name(empire.Creator)} created the empire, with no enemy {this.Leader} left on the board "
                    + $"(+{Text(empire.Points)})."
            ),
            FarmedPointsLost lost => this.Add(
                number,
                LogLine.Bonus,
                lost.Captor,
                $"{this.Name(lost.Farmer)}'s {this.Leader} was taken while farming a throne: "
                    + $"{this.Name(lost.Farmer)} loses "
                    + $"the {Text(lost.Lost)} it farmed, and {this.Name(lost.Captor)} scores (+{Text(lost.Gained)})."
            ),
            EveryPieceCommanded commanded => this.Add(
                number,
                LogLine.Bonus,
                commanded.Commander,
                $"{this.Name(commanded.Commander)} commands every piece on the board (+{Text(commanded.Points)})."
            ),
            ThroneEntered entered => this.Add(
                number,
                LogLine.Bonus,
                entered.Raja.Owner,
                $"{this.Name(entered.Raja.Owner)}'s {this.Rules.NameOf(entered.Raja.Kind)} entered "
                    + $"{this.Name(entered.Throne)}'s throne "
                    + $"(+{Text(entered.Points)})."
            ),
            EndProposed proposed => this.Add(
                number,
                LogLine.Ending,
                proposed.Proposer,
                $"{this.Name(proposed.Proposer)} proposed ending the game"
                    + (proposed.Resigns, proposed.IsAhead) switch
                    {
                        (true, true) => ", and rests on their team's lead, taking no more turns.",
                        (true, false) => ", and gave up their turns.",
                        _ => ", and waits for the others to agree.",
                    }
            ),
            EndAgreed agreed => this.Add(
                number,
                LogLine.Ending,
                agreed.Seat,
                $"{this.Name(agreed.Seat)} agreed to end the game."
            ),
            EndRefused refused => this.Add(
                number,
                LogLine.Ending,
                refused.Seat,
                $"{this.Name(refused.Seat)} would rather play on, so the game goes on."
            ),
            PetitionMade made => this.Add(
                number,
                LogLine.Shared,
                made.Piece.Owner,
                $"{this.Name(made.Piece.Owner)}'s {this.Rules.NameOf(made.Piece.Kind)} on "
                    + $"{this.Rules.Topology.NameOf(made.Cell)}, long in {this.Name(made.To)}'s kingdom, asked to "
                    + $"become {this.Name(made.To)}'s."
            ),
            PieceNaturalized naturalized => this.Add(
                number,
                LogLine.Shared,
                naturalized.Now.Owner,
                $"{this.Name(naturalized.Now.Owner)} welcomed {this.Name(naturalized.Was.Owner)}'s "
                    + $"{this.Rules.NameOf(naturalized.Was.Kind)} on {this.Rules.Topology.NameOf(naturalized.Cell)}: "
                    + $"it is {this.Name(naturalized.Now.Owner)}'s now."
            ),
            PetitionRefused refusedPetition => this.Add(
                number,
                LogLine.Declined,
                refusedPetition.By,
                $"{this.Name(refusedPetition.By)} refused {this.Name(refusedPetition.Piece.Owner)}'s "
                    + $"{this.Rules.NameOf(refusedPetition.Piece.Kind)}: it stays "
                    + $"{this.Name(refusedPetition.Piece.Owner)}'s."
            ),
            DefectionOffered offered => this.Add(
                number,
                LogLine.Shared,
                offered.Piece.Owner,
                $"{this.Name(offered.Piece.Owner)}'s {this.Rules.NameOf(offered.Piece.Kind)} on "
                    + $"{this.Rules.Topology.NameOf(offered.Cell)}, long in {this.Name(offered.To)}'s kingdom, "
                    + $"would defect to {this.Name(offered.To)}."
            ),
            DefectionWarned warned => this.Add(
                number,
                LogLine.Shared,
                warned.Piece.Owner,
                $"{this.Name(warned.Piece.Owner)}'s {this.Rules.NameOf(warned.Piece.Kind)} on "
                    + $"{this.Rules.Topology.NameOf(warned.Cell)}, long in {this.Name(warned.Host)}'s kingdom, "
                    + $"may defect to {this.Name(warned.Host)} after "
                    + $"{(warned.TurnsLeft == 1 ? "its next turn" : $"{Text(warned.TurnsLeft)} more turns")} "
                    + "there, unless it leaves or takes a piece."
            ),
            PieceDefected defected => this.Add(
                number,
                LogLine.Shared,
                defected.Now.Owner,
                $"{this.Name(defected.Was.Owner)}'s {this.Rules.NameOf(defected.Was.Kind)} on "
                    + $"{this.Rules.Topology.NameOf(defected.Cell)} defected: it is {this.Name(defected.Now.Owner)}'s "
                    + "now."
            ),
            DefectionRefused turnedAway => this.Add(
                number,
                LogLine.Declined,
                turnedAway.By,
                $"{this.Name(turnedAway.By)} turned away {this.Name(turnedAway.Piece.Owner)}'s "
                    + $"{this.Rules.NameOf(turnedAway.Piece.Kind)}: it stays {this.Name(turnedAway.Piece.Owner)}'s."
            ),
            Rejoined rejoined => this.Add(
                number,
                LogLine.Ending,
                rejoined.Seat,
                $"{this.Name(rejoined.Seat)} is back in the game."
            ),
            AwayVoted voted => this.Add(
                number,
                LogLine.Away,
                voted.Voter,
                voted.Stops
                    ? $"{this.Name(voted.Voter)} would stop waiting for {this.Name(voted.Absent)}."
                    : $"{this.Name(voted.Voter)} will keep waiting for {this.Name(voted.Absent)}."
            ),
            TurnPassedAway missed => this.Add(number, LogLine.Away, missed.Seat, this.Missed(missed)),
            TurnGivenUp givenUp => this.Add(
                number,
                LogLine.Passed,
                givenUp.Seat,
                $"{this.Name(givenUp.Seat)} takes no more turns, so passes."
            ),
            IdleWarned warned => this.Add(
                number,
                LogLine.Ending,
                warned.Seat,
                $"No one has moved for {Text(warned.Rounds)} {(warned.Rounds == 1 ? "round" : "rounds")}: "
                    + "if no one moves this round either, the game ends, and points decide."
            ),
            QuietWarned quiet => this.Add(
                number,
                LogLine.Ending,
                quiet.Seat,
                $"No piece has been taken for {Text(quiet.Rounds)} rounds: if none is taken in the next "
                    + $"{(quiet.RoundsLeft == 1 ? "round" : $"{Text(quiet.RoundsLeft)} rounds")}, the game ends, "
                    + "and points decide."
            ),
            RepetitionWarned repeated => this.Add(
                number,
                LogLine.Ending,
                repeated.Seat,
                $"For {Text(repeated.Rounds)} {(repeated.Rounds == 1 ? "round" : "rounds")}, every turn has ended "
                    + "where the game has been before: if this round does too, the game ends, and points decide."
            ),
            RajaRetired retired => this.Add(
                number,
                LogLine.Passed,
                retired.Seat,
                $"{this.Name(retired.Seat)} retired from the game: their {this.Leader} stays, and taking it scores "
                    + "no one."
            ),
            TurnHandedBack back => this.Add(
                number,
                LogLine.Shared,
                back.Seat,
                $"{this.Name(back.Occupier)} left the rest of {this.Name(back.Seat)}'s turn to {this.Name(back.Seat)}."
            ),
            TurnHandedOver handed => this.Add(
                number,
                LogLine.Shared,
                handed.Regent,
                $"{this.Name(handed.Seat)} let {this.Name(handed.Regent)} take the rest of their turn."
            ).Sharing(handed.Seat),
            TurnShared { HasPassed: true } shared => this.Add(
                number,
                LogLine.Shared,
                shared.Occupier,
                $"{this.Name(shared.Seat)} passed, leaving their dice to {this.Name(shared.Occupier)}, who holds "
                    + $"{this.Name(shared.Seat)}'s throne and moves for {this.Name(shared.Seat)} now."
            ).Sharing(shared.Seat),
            TurnShared shared => this.Add(
                number,
                LogLine.Shared,
                shared.Occupier,
                $"{this.Name(shared.Occupier)} holds {this.Name(shared.Seat)}'s throne, so moves for "
                    + $"{this.Name(shared.Seat)} now."
            ).Sharing(shared.Seat),
            TurnPassed passed => this.Add(number, LogLine.Passed, passed.To, $"{this.Name(passed.To)} to play.")
                .Rolled(isRolled: false)
                .Sharing(null),
            PalacePlaced placed => this.Drafted(
                number,
                placed.Seat,
                $"{this.Name(placed.Seat)} placed their palace about {this.Rules.Topology.NameOf(placed.Centre)}.",
                placed.Centre
            ),
            ThroneSet throne => this.Drafted(
                number,
                throne.Seat,
                $"{this.Name(throne.Seat)} set their throne on {this.Rules.Topology.NameOf(throne.Cell)}.",
                throne.Cell
            ),
            PieceDrafted bought => this.Drafted(
                number,
                bought.Seat,
                $"{this.Name(bought.Seat)} placed their new {this.Rules.NameOf(bought.Kind)} on "
                    + $"{this.Rules.Topology.NameOf(bought.Cell)}, paying {Points(bought.Price)}.",
                bought.Cell
            ),
            PieceUndrafted returned => this.Drafted(
                number,
                returned.Seat,
                $"{this.Name(returned.Seat)} took back their {this.Rules.NameOf(returned.Kind)} from "
                    + $"{this.Rules.Topology.NameOf(returned.Cell)}, getting back {Points(returned.Price)}.",
                returned.Cell
            ),
            RestrictionLifted lifted => this.Drafted(
                number,
                lifted.Seat,
                $"{this.Name(lifted.Seat)} lifted their {this.Rules.NameOf(lifted.Kind)}'s limit on "
                    + $"{GameTelling.LimitOf[lifted.Restriction]} on "
                    + $"{this.Rules.Topology.NameOf(lifted.Cell)}, paying {Points(lifted.Price)}.",
                lifted.Cell
            ),
            ArmyFilledAtRandom filled => this.Drafted(
                number,
                filled.Seat,
                $"{this.Name(filled.Seat)} had the rest of their army filled at random, "
                    + (filled.Added == 0 ? "gaining no more pieces." : $"gaining {Pieces(filled.Added)}."),
                null
            ),
            DraftFinished finished => this.Drafted(
                number,
                finished.Seat,
                $"{this.Name(finished.Seat)} is done drafting, and keeps {Points(finished.Kept)} to start with.",
                null
            ),
            ArmiesCopied copied => this.Drafted(
                number,
                copied.Drafter,
                $"{this.Name(copied.Drafter)} drafted for everyone: every other army is drafted alike.",
                null
            ),
            GameEnded ended => this.Add(
                number,
                LogLine.Ended,
                ended.Outcome.Winners.FirstOrDefault(),
                GameTelling.Story(this.Rules, ended.Outcome)
            ),
            _ => throw new NotSupportedException($"There is no way yet to tell of {happened.GetType().Name}."),
        }).Counted();

    private Teller Counted() => this with { Log = this.Log with { Count = this.Log.Count + 1 } };

    private Teller Rolled(bool isRolled) => this with { Log = this.Log with { HasRolled = isRolled } };

    private Teller Sharing(SeatId? seat) => this with { Log = this.Log with { SharedFor = seat } };

    private Teller Moving(Piece piece) => this with { Log = this.Log with { LastMoved = piece } };

    private Teller With(LogLine line) => this with { Log = this.Log with { Lines = this.Log.Lines.Add(line) } };

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>"+3"; "no points", for taking a piece of one's own team.</summary>
    private static string Scored(int points) =>
        points > 0
            ? $"+{Text(points)}"
            : "no points";

    private static string Prisoners(int count) =>
        count == 1
            ? "a prisoner"
            : $"{Text(count)} prisoners";

    private static string Points(int count) =>
        count == 1
            ? "1 point"
            : $"{Text(count)} points";

    private static string Pieces(int count) =>
        count == 1
            ? "1 piece"
            : $"{Text(count)} pieces";

    private static string Asking(int count) =>
        count == 0
            ? "as a gift"
            : $"for {Prisoners(count)} in return";

    /// <summary>"their", for the seat's own piece; "Red's", for another's.</summary>
    private string Whose(SeatId owner, SeatId seat) =>
        owner == seat
            ? "their"
            : $"{this.Name(owner)}'s";

    /// <summary>"Black promoted Red's Pawn on h4 to Green's Elephant."</summary>
    private Teller Promoted(int number, PiecePromoted promoted)
    {
        string pawn = $"{this.Whose(promoted.Pawn.Owner, promoted.PromotedBy)} {this.Rules.NameOf(promoted.Pawn.Kind)}";
        string into = $"{this.Whose(promoted.Into.Owner, promoted.PromotedBy)} {this.Rules.NameOf(promoted.Into.Kind)}";
        string cell = this.Rules.Topology.NameOf(promoted.Cell);
        string text = $"{this.Name(promoted.PromotedBy)} promoted {pawn} on {cell} to {into}.";
        int by = promoted.PromotedBy.Value;
        return this.With(new LogLine(number, LogLine.Promoted, by, text, null, promoted.Cell.Value));
    }

    /// <summary>"Yellow's Pawn went home, to a7."</summary>
    private Teller Returned(int number, PieceReturned returned)
    {
        Piece piece = returned.Piece;
        string cell = this.Rules.Topology.NameOf(returned.Cell);
        string text = $"{this.Name(piece.Owner)}'s {this.Rules.NameOf(piece.Kind)} went home, to {cell}.";
        return this.With(
            new LogLine(
                number,
                LogLine.Ransom,
                piece.Owner.Value,
                text,
                null,
                returned.Cell.Value,
                piece.Owner.Value,
                this.Rules.IsLeader(piece.Kind)
            )
        );
    }

    /// <summary>
    /// "Black's Raja escaped from Yellow, to d1.", or "Black helped Green's Raja escape from Red, to h4."; without
    /// whom it escaped from, in a game played before that was told.
    /// </summary>
    private Teller Escaped(int number, PieceEscaped escaped)
    {
        Piece piece = escaped.Piece;
        string kind = this.Rules.NameOf(piece.Kind);
        string cell = this.Rules.Topology.NameOf(escaped.Cell);
        string from = escaped.HeldBy is { } holder ? $" from {this.Name(holder)}" : string.Empty;
        string taking = escaped.Took is { } took
            ? $", taking {this.Name(took.Owner)}'s {this.Rules.NameOf(took.Kind)}!"
            : ".";
        string whose = $"{this.Name(piece.Owner)}'s {kind}";
        string text = piece.Owner == escaped.EscapedBy
            ? $"{whose} escaped{from}, to {cell}{taking}"
            : $"{this.Name(escaped.EscapedBy)} helped {whose} escape{from}, to {cell}{taking}";
        return this.With(
            new LogLine(
                number,
                LogLine.Escaped,
                escaped.EscapedBy.Value,
                text,
                null,
                escaped.Cell.Value,
                piece.Owner.Value,
                this.Rules.IsLeader(piece.Kind)
            )
        ).Moving(piece);
    }

    private Teller Captured(int number, PieceCaptured captured)
    {
        Piece piece = captured.Piece;
        string text = $"{this.Name(captured.CapturedBy)} took {this.Whose(piece.Owner, captured.CapturedBy)} "
            + $"{this.Rules.NameOf(piece.Kind)}{this.WithWhose(captured.CapturedBy)} ({Scored(captured.Points)}).";
        return this.With(
            new LogLine(
                number,
                LogLine.Captured,
                captured.CapturedBy.Value,
                text,
                null,
                null,
                piece.Owner.Value,
                this.Rules.IsLeader(piece.Kind)
            )
        );
    }

    /// <summary>
    /// "Green now has partial control of Black's army: ..." - complete, while it plays Black's turn as
    /// regent; partial, while it moves Black's army on its own turns, saying why and what more it may do.
    /// </summary>
    private string Begun(CommandBegun begun)
    {
        string commander = this.Name(begun.Commander);
        string army = this.Name(begun.Army);
        string partial = $"{commander} now has partial control of {army}'s army:";
        return begun.Basis switch
        {
            CommandBasis.Regency =>
                $"{commander} now has complete control of {army}'s army, for the rest of {army}'s turn.",
            CommandBasis.AllyThrone => $"{partial} with their {this.Leader} on {army}'s throne, they move it on "
                + $"their own turns, and may play {army}'s turns, if {army} lets them.",
            CommandBasis.EnemyThrone => $"{partial} with their {this.Leader} on {army}'s throne, they move it on "
                + $"their own turns, and make the second move of {army}'s.",
            _ => $"{partial} as {army} has no {this.Leader}, they move it on their own turns, and may play "
                + $"{army}'s turns, if {army} lets them.",
        };
    }

    /// <summary>
    /// "Black is away, so passes: 1 of 3 turns missed in a row.", and, at the last, that Black has given up
    /// their turns.
    /// </summary>
    private string Missed(TurnPassedAway missed)
    {
        string name = this.Name(missed.Seat);
        string passed = string.Create(
            CultureInfo.InvariantCulture,
            $"{name} is away, so passes: {missed.Missed} of {missed.Limit} turns missed in a row."
        );
        return missed.Missed >= missed.Limit
            ? $"{passed} {name} has given up their turns, until they rejoin."
            : passed;
    }

    private Teller Add(int number, string kind, SeatId seat, string text) =>
        this.With(new LogLine(number, kind, seat.Value, text, null, null));

    /// <summary>
    /// Something that changed <paramref name="cell"/> without a piece moving to it (a capture in place emptying it, a
    /// conversion turning its piece), told with it as its <see cref="LogLine.To"/>, so that a client can mark it.
    /// </summary>
    private Teller Changed(int number, string kind, SeatId seat, string text, CellId cell) =>
        this.With(new LogLine(number, kind, seat.Value, text, null, cell.Value));

    /// <summary>
    /// "Black called a face-off: their Raja and Red's Raja each take the other.", the caller's cell as
    /// <see cref="LogLine.From"/> and the faced leader's as <see cref="LogLine.To"/>, so that a client can mark both
    /// emptied, though neither leader moves.
    /// </summary>
    private Teller FacedOff(int number, LeadersFacedOff faced)
    {
        string caller = $"{this.Whose(faced.Caller.Owner, faced.CalledBy)} {this.Rules.NameOf(faced.Caller.Kind)}";
        string text = $"{this.Name(faced.CalledBy)} called a face-off: {caller} and {this.Name(faced.Faced.Owner)}'s "
            + $"{this.Rules.NameOf(faced.Faced.Kind)} each take the other.";
        return this.With(
            new LogLine(
                number,
                LogLine.Moved,
                faced.CalledBy.Value,
                text,
                faced.CallerCell.Value,
                faced.FacedCell.Value
            )
        );
    }

    /// <summary>A step of drafting an army, marking <paramref name="cell"/>, if it has one.</summary>
    private Teller Drafted(int number, SeatId seat, string text, CellId? cell) =>
        this.With(new LogLine(number, LogLine.Drafted, seat.Value, text, null, cell?.Value));

    /// <summary>A command or an empire over.</summary>
    private Teller Ended(int number, string kind, SeatId seat, string text) =>
        this.With(new LogLine(number, kind, seat.Value, text, null, null, IsOver: true));

    private string Name(SeatId seat) => this.Rules.NameOf(seat);

    private string Face(int value) => $"{Text(value)} ({this.Rules.NameOfDie(value)})";

    /// <summary>
    /// ", with Red's Elephant, and holds it prisoner", when the captor took with another army's piece;
    /// nothing otherwise.
    /// </summary>
    private string WithWhose(SeatId captor) =>
        this.Log.LastMoved is { } taker && taker.Owner != captor
            ? $", with {this.Name(taker.Owner)}'s {this.Rules.NameOf(taker.Kind)}, and holds it prisoner"
            : string.Empty;

    /// <summary>" of Red's", while moving for Red; nothing otherwise.</summary>
    private string OfWhom() => this.Log.SharedFor is { } seat ? $" of {this.Name(seat)}'s" : string.Empty;

    /// <summary>"2 (Horse) and 5 (Pawn or Raja)".</summary>
    private string Faces(ImmutableList<int> values) => string.Join(" and ", values.Select(this.Face));

    /// <summary>"Black moved their Horse from b1 to c3, without rolling.", or "Black moved Red's Pawn...".</summary>
    private Teller Moved(int number, PieceMoved moved)
    {
        string whose = this.Whose(moved.Piece.Owner, moved.MovedBy);
        string how = this.Log.HasRolled
            ? string.Empty
            : ", without rolling";
        string from = this.Rules.Topology.NameOf(moved.From);
        string to = this.Rules.Topology.NameOf(moved.To);
        string text = $"{this.Name(moved.MovedBy)} moved {whose} {this.Rules.NameOf(moved.Piece.Kind)} "
            + $"from {from} to {to}{how}.";
        LogLine line = new(number, LogLine.Moved, moved.MovedBy.Value, text, moved.From.Value, moved.To.Value);
        return this.With(line).Moving(moved.Piece);
    }

    /// <summary>"Black swapped their Pawn on c4 with Green's Pawn on c5, back to back, without rolling.".</summary>
    private Teller Swapped(int number, PawnsSwapped swapped)
    {
        string whose = this.Whose(swapped.Pawn.Owner, swapped.MovedBy);
        string how = this.Log.HasRolled
            ? string.Empty
            : ", without rolling";
        string from = this.Rules.Topology.NameOf(swapped.From);
        string to = this.Rules.Topology.NameOf(swapped.To);
        string pawn = this.Rules.NameOf(swapped.Pawn.Kind);
        string other = this.Rules.NameOf(swapped.Other.Kind);
        string text = $"{this.Name(swapped.MovedBy)} swapped {whose} {pawn} on {from} with "
            + $"{this.Name(swapped.Other.Owner)}'s {other} on {to}, back to back{how}.";
        return this.With(
            new LogLine(
                number,
                LogLine.Moved,
                swapped.MovedBy.Value,
                text,
                swapped.From.Value,
                swapped.To.Value
            )
        ).Moving(swapped.Pawn);
    }
}
