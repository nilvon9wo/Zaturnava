using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Events;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;

/// <summary>
/// Ransom (rules.md §8): on its own turn, or once it is over, a seat may offer another seat back
/// prisoners it holds of that seat's, for prisoners that seat holds of the offerer's team - or for
/// nothing. The game waits on the receiver, who accepts or declines; either way the offerer decides
/// again. Accepted, each prisoner goes home to its own starting square if free; else to a free starting
/// square of its kind's (any of its army's Pawns' for a Pawn); else to the free squares nearest its own.
/// When it may go to more than one, its owner chooses, and the game waits on that choice. A seat may also give
/// back prisoners of its own team (§8): its own, at once, or an ally's, at once unless an enemy holds the
/// ally's throne; but only once every seat has had a turn since they were taken. No piece going home takes
/// anything. Accepting scores as <paramref name="scoring"/> says. Starting squares are where the game was dealt
/// its pieces, if it was; else <paramref name="start"/>. A piece of a kind bound to its palace
/// (<paramref name="palaceBound"/>) goes, failing its own and its kind's starting squares, to the free squares of
/// its palace nearest its own, and outside only when the palace is full (playtest 2026-11-15). Any other piece goes,
/// failing those, in a game whose armies are drafted into kingdoms (<paramref name="kingdoms"/>; none, for Chaturaji
/// 2027, whose recorded games replay unchanged), to the free squares of its army's kingdom nearest its own; when
/// the kingdom is full, to those in no other army's kingdom or palace; and only when those are full too, to any (the
/// user's report of 2026-11-28: "How did Green's Amazon escape from me into the c5 square in my palace rather than
/// its own kingdom?!"; and "it would be a rare edge case where not only is nothing available in either the kingdom
/// but outside the kingdom but not in my palace").
/// </summary>
internal sealed class Ransom(
    SquareGridTopology grid,
    Position start,
    ImmutableHashSet<PieceKindId> leaders,
    Scoring scoring,
    ImmutableHashSet<PieceKindId> palaceBound,
    ImmutableDictionary<SeatId, ImmutableHashSet<CellId>> kingdoms
)
{
    private readonly ImmutableDictionary<SeatId, ImmutableHashSet<CellId>> _kingdoms = kingdoms;

    private readonly ImmutableHashSet<PieceKindId> _palaceBound = palaceBound;
    private readonly SquareGridTopology _grid = grid;
    private readonly ImmutableHashSet<PieceKindId> _leaders = leaders;
    private readonly Scoring _scoring = scoring;
    private readonly Homes _homes = new(start);

    /// <summary>Whether <paramref name="seat"/> holds a prisoner it could give back now.</summary>
    public static bool HoldsRansom(GameState state, SeatId seat) =>
        state.Prisoners.Any(prisoner => prisoner.Holder == seat && MayGoBack(state, prisoner));

    /// <summary>
    /// A prisoner may go home at any time, but one its own team took only once every seat has had a turn
    /// since.
    /// </summary>
    public static bool MayGoBack(GameState state, Prisoner prisoner) =>
        !state.Teams.AreAllied(prisoner.Holder, prisoner.Piece.Owner)
        || !state.TakenByOwnTeam.TryGetValue(prisoner.Piece.Id, out int taken)
        || state.TurnNumber >= taken + state.Seats.Count;

    /// <summary>
    /// On its own turn, with no dice awaited, no offer waiting and no promotion due, a seat with prisoners
    /// may offer.
    /// </summary>
    public static bool MayOffer(GameState state) =>
        state is
        {
            Proposal: null,
            Offer: null,
            AwaitedDice: null,
            ActingFor: null,
            PromotionDue: null,
            Returning: null,
            RollOff.IsEmpty: true,
            DecidingSeat: { } seat,
        }
        && HoldsRansom(state, seat);

    /// <summary>
    /// The offer may be made: the offerer may offer, to a seat that has not retired, its own self included,
    /// gives back at least one prisoner it holds of the receiver's, asks only for prisoners the receiver holds
    /// of the offerer's team, and nothing of itself, each of them prisoners that may go home now, and has not
    /// made the same offer this turn.
    /// </summary>
    public static bool IsValid(GameState state, OfferAction offer)
    {
        ImmutableList<Prisoner> given = Held(state, offer.Given, offer.Actor, owner => owner == offer.Receiver);
        ImmutableList<Prisoner> asked =
            Held(state, offer.Asked, offer.Receiver, owner => state.Teams.AreAllied(owner, offer.Actor));
        return state.DecidingSeat is { } seat
            && offer.Actor == seat
            && MayOffer(state)
            && !state.Retired.Contains(offer.Receiver)
            && !given.IsEmpty
            && given.Count == offer.Given.Count
            && given.All(prisoner => MayGoBack(state, prisoner))
            && asked.Count == offer.Asked.Count
            && asked.All(prisoner => MayGoBack(state, prisoner))
            && (offer.Asked.IsEmpty || offer.Receiver != offer.Actor)
            && !state.OffersMade.Contains(offer.Offer);
    }

    public static Transition Offered(GameState state, OfferAction offer)
    {
        GameState waiting = state with
        {
            Offer = offer.Offer,
            DecidingSeat = offer.Receiver,
            OffersMade = state.OffersMade.Add(offer.Offer),
            OffersDeclined = state.OffersDeclined.RemoveAll(declined =>
                declined.Offer.From == offer.Receiver && declined.Offer.To == offer.Actor
            ),
        };
        return new Transition(waiting, [new RansomOffered(offer.Offer)]);
    }

    /// <summary>The prisoners go home at once, given back to their own team; then the offerer decides again.</summary>
    public Transition Released(GameState state, OfferAction offer)
    {
        ImmutableList<Prisoner> going =
            [.. offer.Given.Select(id => state.Prisoners.First(prisoner => prisoner.Piece.Id == id))];
        Transition released = new(
            state with { OffersMade = state.OffersMade.Add(offer.Offer) },
            [new PrisonersReleased(offer.Offer)]
        );
        return this.SentHome(released, going, offer.Actor);
    }

    public static Transition Declined(GameState state)
    {
        RansomOffer offer = state.Offer!; // only a receiver answers, while its offer waits
        GameState answered = state with
        {
            Offer = null,
            DecidingSeat = offer.From,
            OffersDeclined = state.OffersDeclined.Add(new DeclinedOffer(offer, state.TurnNumber, state.Position)),
        };
        return new Transition(answered, [new RansomDeclined(offer)]);
    }

    /// <summary>
    /// What the receiver scores for accepting: for each prisoner it sends home, those asked for, more for a Raja,
    /// and for none it is given back, nor in a trade with its own team.
    /// </summary>
    public int PointsOf(GameState state, RansomOffer offer) =>
        state.Teams.AreAllied(offer.To, offer.From)
            ? 0
            : state.Prisoners
                .Where(prisoner => offer.Asked.Contains(prisoner.Piece.Id))
                .Sum(prisoner => this._leaders.Contains(prisoner.Piece.Kind)
                    ? this._scoring.RansomRajaBonus
                    : this._scoring.RansomAcceptedBonus
                );

    /// <summary>
    /// The receiver scores (<see cref="PointsOf"/>); the prisoners given go home first, then those asked for, each
    /// to the nearest free square.
    /// </summary>
    public Transition Accepted(GameState state)
    {
        RansomOffer offer = state.Offer!; // only a receiver answers, while its offer waits
        ImmutableList<Prisoner> going =
        [
            .. offer.Given.Concat(offer.Asked).Select(id => state.Prisoners.First(prisoner => prisoner.Piece.Id == id)),
        ];
        int points = this.PointsOf(state, offer);
        GameState scored = state with
        {
            Offer = null,
            Scores = state.Scores.SetItem(offer.To, state.Scores[offer.To] + points),
        };
        Transition answered = new(
            scored,
            [
                new RansomAccepted(offer),
                .. points > 0 ? [new RansomRewarded(offer.To, offer.Asked.Count, points)] : Array.Empty<GameEvent>(),
            ]
        );
        return this.SentHome(answered, going, offer.From);
    }

    /// <summary>
    /// Where the first prisoner waiting may go, its owner's choice, the one a seat out of time would be
    /// given first.
    /// </summary>
    public ImmutableList<PlaceAction> PlacesOf(GameState state)
    {
        Prisoner first = state.Returning!.Prisoners[0]; // asked only while one is due
        return [.. this.PlacesFor(state, first).Select(cell => new PlaceAction(first.Piece.Owner, cell))];
    }

    /// <summary>
    /// Where a prisoner escaping on doubles may go (rules.md §7): its own starting square, taking the piece
    /// there if that is an enemy of its army's; else wherever a piece going home from a ransom may.
    /// </summary>
    public ImmutableList<CellId> EscapesFor(GameState state, Prisoner prisoner)
    {
        CellId? home = this.HomeOf(state, prisoner.Piece.Id);
        return home is { } own
            && this.IsAtHome(prisoner.Piece.Owner, own)
            && state.Position.PieceAt(own) is { } there
            && !state.Teams.AreAllied(there.Owner, prisoner.Piece.Owner)
            ? [own]
            : this.PlacesFor(state, prisoner);
    }

    /// <summary>
    /// Where <paramref name="piece"/> lands should it escape (rules.md §7): where it was placed, if hired
    /// (<see cref="GameState.Billets"/>), else where it started; none, for a piece a scenario set up beyond those a
    /// game starts with, as a prisoner it begins with may be (the user's report of 2026-11-19: every bot's move in the
    /// Mercenaries scenario answered 500).
    /// </summary>
    public CellId? HomeOf(GameState state, PieceId piece) =>
        state.Billets.TryGetValue(piece, out CellId billet) ? billet
        : this.HomesOf(state).Cells.TryGetValue(piece, out CellId home) ? home
        : null;

    /// <summary>The first prisoner waiting goes where its owner chose; the rest follow.</summary>
    public Transition Placed(GameState state, PlaceAction place)
    {
        ReturnsDue due = state.Returning!; // a placement is legal only while one is due
        Transition placed = Returned(new Transition(state, []), due.Prisoners[0], place.To);
        return this.SentHome(placed, due.Prisoners.RemoveAt(0), due.Resume);
    }

    private static ImmutableList<Prisoner> Held(
        GameState state,
        ImmutableList<PieceId> pieces,
        SeatId holder,
        Func<SeatId, bool> isOwner
    ) =>
        [
            .. state.Prisoners.Where(prisoner =>
                pieces.Contains(prisoner.Piece.Id) && prisoner.Holder == holder && isOwner(prisoner.Piece.Owner)
            ),
        ];

    /// <summary>
    /// Each prisoner in turn goes to the one free square nearest its home, until one has a choice of
    /// squares, which the game waits on its owner to make; once all are home, <paramref name="resume"/>
    /// decides again.
    /// </summary>
    private Transition SentHome(Transition transition, ImmutableList<Prisoner> going, SeatId resume)
    {
        GameState state = transition.State;
        ImmutableList<CellId> places = going.IsEmpty ? [] : this.PlacesFor(state, going[0]);
        return (going.IsEmpty, places.Count) switch
        {
            (true, _) => transition with { State = state with { Returning = null, DecidingSeat = resume } },
            (_, 1) => this.SentHome(Returned(transition, going[0], places[0]), going.RemoveAt(0), resume),
            _ => transition with
            {
                State = state with { Returning = new ReturnsDue(going, resume), DecidingSeat = going[0].Piece.Owner },
            },
        };
    }

    private static Transition Returned(Transition transition, Prisoner prisoner, CellId cell)
    {
        GameState state = transition.State;
        GameState returned = state with
        {
            Position = state.Position.Place(cell, prisoner.Piece),
            Prisoners = state.Prisoners.Remove(prisoner),
            TakenByOwnTeam = state.TakenByOwnTeam.Remove(prisoner.Piece.Id),
        };
        return new Transition(returned, transition.Events.Add(new PieceReturned(prisoner.Piece, cell)));
    }

    /// <summary>
    /// The prisoner's own starting square (or, for a mercenary hired, where it was placed), if free; else the free
    /// starting squares of its kind's (none, for a mercenary hired); else the free squares fewest king's steps from its
    /// own, in its palace if it is bound to it, else in its kingdom, else in no other army's kingdom or palace, while
    /// any has room. Nearest its own first; then on its own starting row, then nearest its army's back rank, then
    /// nearest its army's left.
    /// </summary>
    private ImmutableList<CellId> PlacesFor(GameState state, Prisoner prisoner)
    {
        Homes homes = this.HomesOf(state);
        bool isBilleted = state.Billets.TryGetValue(prisoner.Piece.Id, out CellId billet);
        CellId home = isBilleted ? billet : homes.HomeOf(prisoner.Piece);
        Direction forward = state.SeatOf(prisoner.Piece.Owner).Forward;
        ImmutableList<CellId> free = [.. this._grid.Cells.Where(cell => state.Position.PieceAt(cell) is null)];
        ImmutableList<CellId> kins = isBilleted ? [billet] : homes.KinOf(prisoner.Piece);
        ImmutableList<CellId> kin =
            [.. kins.Where(free.Contains).Where(cell => this.IsAtHome(prisoner.Piece.Owner, cell))];
        ImmutableList<CellId> palace = this._palaceBound.Contains(prisoner.Piece.Kind)
                ? state.Palaces?.GetValueOrDefault(prisoner.Piece.Owner) ?? []
                : [];
        ImmutableList<CellId> roomInPalace = [.. free.Where(palace.Contains)];
        bool hasKingdoms = !this._kingdoms.IsEmpty;
        ImmutableHashSet<CellId> KingdomOf(SeatId seat) => this._kingdoms.GetValueOrDefault(seat) ?? [];
        ImmutableList<CellId> roomInKingdom = [.. free.Where(KingdomOf(prisoner.Piece.Owner).Contains)];
        ImmutableHashSet<CellId> others =
        [
            .. state.Seats.Select(seat => seat.Id)
                .Where(seat => seat != prisoner.Piece.Owner)
                .SelectMany(seat => KingdomOf(seat).Union(state.Palaces?.GetValueOrDefault(seat) ?? [])),
        ];
        ImmutableList<CellId> roomOfNoOne = hasKingdoms ? [.. free.Where(cell => !others.Contains(cell))] : [];
        ImmutableList<CellId> room = (roomInPalace.IsEmpty, roomInKingdom.IsEmpty, roomOfNoOne.IsEmpty) switch
        {
            (false, _, _) => roomInPalace,
            (_, false, _) => roomInKingdom,
            (_, _, false) => roomOfNoOne,
            _ => free,
        };
        IEnumerable<CellId> places = (kin.Contains(home), kin.IsEmpty) switch
        {
            (true, _) => [home],
            (_, false) => kin,
            _ => room.Where(cell => this.Distance(home, cell) == room.Min(near => this.Distance(home, near))),
        };
        return
        [
            .. places
                .OrderBy(cell => this.Distance(home, cell))
                .ThenBy(cell => this.RankOf(cell, forward) != this.RankOf(home, forward))
                .ThenBy(cell => this.RankOf(cell, forward))
                .ThenBy(cell => this.FileOf(cell, forward)),
        ];
    }

    /// <summary>
    /// Whether <paramref name="cell"/> may be a piece of <paramref name="seat"/>'s home: in its kingdom (its palace
    /// with it, as a palace stands all within its kingdom), in a game of kingdoms; anywhere, without them.
    /// </summary>
    private bool IsAtHome(SeatId seat, CellId cell) =>
        !this._kingdoms.TryGetValue(seat, out ImmutableHashSet<CellId>? kingdom)
        || kingdom.Contains(cell);

    /// <summary>How far forward the cell is, for an army facing <paramref name="forward"/>.</summary>
    private int RankOf(CellId cell, Direction forward) =>
        (this._grid.ColumnOf(cell) * forward.First) + (this._grid.RowOf(cell) * forward.Second);

    /// <summary>How far to the right the cell is, for an army facing <paramref name="forward"/>.</summary>
    private int FileOf(CellId cell, Direction forward) =>
        (this._grid.ColumnOf(cell) * forward.Second) - (this._grid.RowOf(cell) * forward.First);

    private int Distance(CellId from, CellId to) =>
        Math.Max(
            Math.Abs(this._grid.ColumnOf(from) - this._grid.ColumnOf(to)),
            Math.Abs(this._grid.RowOf(from) - this._grid.RowOf(to))
        );

    /// <summary>
    /// Where each piece of a dealt game started, worked out once a game (by its starting position), not on each call:
    /// the bots ask it of every prisoner of every position they judge (2027-01-01: 4 ms a position with 21 prisoners
    /// on a large board, built afresh each time). Each is let go with the position it was worked out from.
    /// </summary>
    private static readonly ConditionalWeakTable<Position, Homes> DealtHomes = [];

    private Homes HomesOf(GameState state) =>
        state.Start is { } dealt
            ? DealtHomes.GetValue(dealt, start => new Homes(start))
            : this._homes;

    /// <summary>
    /// Where each piece started (<see cref="Cells"/>), and, for each, the starting squares of its army's pieces of
    /// its kind, its own among them (<see cref="Kin"/>).
    /// </summary>
    private sealed class Homes(Position start)
    {
        private readonly Position _start = start;

        public ImmutableDictionary<PieceId, CellId> Cells { get; } =
            start.Occupants.ToImmutableDictionary(occupant => occupant.Value.Id, occupant => occupant.Key);

        // each army's starting squares of each kind, gathered once: each piece's kin are those of its army and kind
        private ImmutableDictionary<PieceId, ImmutableList<CellId>> Kin { get; } =
            start.Occupants
                .GroupBy(occupant => (occupant.Value.Owner, occupant.Value.Kind))
                .SelectMany(kind =>
                {
                    ImmutableList<CellId> cells = [.. kind.Select(occupant => occupant.Key)];
                    return kind.Select(occupant => (occupant.Value.Id, Cells: cells));
                })
                .ToImmutableDictionary(each => each.Id, each => each.Cells);

        /// <summary>
        /// Where <paramref name="piece"/> started; for one that started nowhere, as a scenario may set up, the first
        /// square a piece of its army's of its kind started on, else the first any of its army's did.
        /// </summary>
        public CellId HomeOf(Piece piece) =>
            this.Cells.TryGetValue(piece.Id, out CellId home)
                ? home
                : this.KinOf(piece).Concat(this.ArmyOf(piece)).FirstOrDefault();

        /// <summary>The starting squares of the pieces of <paramref name="piece"/>'s army of its kind.</summary>
        public ImmutableList<CellId> KinOf(Piece piece) =>
            this.Kin.TryGetValue(piece.Id, out ImmutableList<CellId>? kin)
                ? kin
                : [.. this.ArmyOf(piece).Where(cell => this._start.PieceAt(cell)!.Kind == piece.Kind)];

        private IEnumerable<CellId> ArmyOf(Piece piece) =>
            this._start.Occupants
                .Where(occupant => occupant.Value.Owner == piece.Owner)
                .Select(occupant => occupant.Key);
    }
}
