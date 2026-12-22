using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// A piece of the catalogue (pieces.md): its key, its name for people, its class and tradition, its value (its
/// price in the draft, and what capturing it scores), and how it moves, with its restrictions as they stand
/// before any is lifted, and what it may be promoted into by its own promotion.
/// </summary>
public sealed record GrandPiece(
    PieceKindId Id,
    string Name,
    PieceClass Class,
    Tradition Tradition,
    int Value,
    ImmutableList<MovementRule> Movement
)
{
    public IReadOnlyList<Restriction> Restrictions { get; init; } = [];

    public IReadOnlyList<PieceKindId> PromotesTo { get; init; } = [];

    /// <summary>
    /// Whether it is a mercenary (specification §6.5): every Shogi piece, leaders too, which whoever takes it may hire.
    /// </summary>
    public bool IsMercenary => this.Tradition == Tradition.Shogi;

    /// <summary>
    /// The edition of the catalogue it came with: 0, the first; 1, the Checkers and Tafl pieces (2026-11-13); 4, the
    /// Berolina Pawn, the Manchu Chariot and the Courier (the same day); 11, the Evangelist (2026-11-19); 24, its kin
    /// (2026-12-17). A game
    /// dealt from an edition before it never holds it, so that it replays as it was dealt.
    /// </summary>
    public int Edition { get; init; }

    /// <summary>
    /// Whether it is one of its class's core pieces in dealing, as the catalogue of a game's edition has it
    /// (<see cref="BoardPrices.Catalogue"/>, by <see cref="QuickArmy.CoreAt"/>); none, as the bare catalogue gives it.
    /// </summary>
    public bool? IsCore { get; init; }

    /// <summary>
    /// How often it is dealt among its class's pieces, as the catalogue of a game's edition has it
    /// (<see cref="BoardPrices.Catalogue"/>, by <see cref="QuickArmy.TierAt"/>); none before
    /// <see cref="QuickArmy.TieredEdition"/>, nor as the bare catalogue gives it.
    /// </summary>
    public DealingTier? Tier { get; init; }

    /// <summary>
    /// What it was worth before a repricing: by the edition it was repriced in, its value in a game of an edition
    /// before that; so that a game stored before scores and buys it as it did.
    /// </summary>
    public ImmutableSortedDictionary<int, int> EarlierValues { get; init; } = ImmutableSortedDictionary<int, int>.Empty;

    /// <summary>
    /// The class it was of before a change of class: by the edition it changed in, its class in a game of an edition
    /// before that (the Man, artillery till 26); so that a game stored before moves, deals and prices it as it did.
    /// </summary>
    public ImmutableSortedDictionary<int, PieceClass> EarlierClasses { get; init; } =
        ImmutableSortedDictionary<int, PieceClass>.Empty;

    /// <summary>Its class in a game of <paramref name="edition"/>: its earlier class, if it changed since.</summary>
    public PieceClass ClassAt(int edition) =>
        this.EarlierClasses.Where(earlier => edition < earlier.Key).Select(earlier => earlier.Value)
            .Append(this.Class)
            .First();

    /// <summary>
    /// The same piece, of <paramref name="earlier"/>'s class in a game of an edition before <paramref name="edition"/>.
    /// </summary>
    public GrandPiece ClassedBefore(int edition, PieceClass earlier) =>
        this with { EarlierClasses = this.EarlierClasses.SetItem(edition, earlier) };

    public PieceKind Kind => new(this.Id, this.Movement);

    /// <summary>
    /// How it moved before a change of its moves: by the edition it changed in, its moves in a game of an edition
    /// before that (the Man, jumping only forward till 35); so that a game stored before replays as it was played.
    /// </summary>
    public ImmutableSortedDictionary<int, ImmutableList<MovementRule>> EarlierMovements { get; init; } =
        ImmutableSortedDictionary<int, ImmutableList<MovementRule>>.Empty;

    /// <summary>
    /// The same piece, moving as <paramref name="earlier"/> says in a game of an edition before
    /// <paramref name="edition"/>.
    /// </summary>
    public GrandPiece MovedBefore(int edition, params MovementRule[] earlier) =>
        this with { EarlierMovements = this.EarlierMovements.SetItem(edition, [.. earlier]) };

    /// <summary>
    /// How it moves in a game of <paramref name="edition"/>, if its moves changed since; none, if it moves as it does
    /// now.
    /// </summary>
    public ImmutableList<MovementRule>? MovementBefore(int edition) =>
        this.EarlierMovements.Where(earlier => edition < earlier.Key).Select(earlier => earlier.Value).FirstOrDefault();

    /// <summary>
    /// What it is worth in a game of <paramref name="edition"/>: its earlier value, if it was repriced since.
    /// </summary>
    public int ValueAt(int edition) =>
        this.EarlierValues.Where(earlier => edition < earlier.Key).Select(earlier => (int?)earlier.Value)
            .FirstOrDefault() ?? this.Value;

    /// <summary>
    /// The same piece, worth <paramref name="value"/> in a game of an edition before <paramref name="edition"/>.
    /// </summary>
    public GrandPiece ValuedBefore(int edition, int value) =>
        this with { EarlierValues = this.EarlierValues.SetItem(edition, value) };

    /// <summary>
    /// Whether its own promotion is on the last row, as a Western or a Checkers piece's is, or the Berolina Pawn's,
    /// a Western Pawn's turned about (<see cref="PromotingOnLastRow"/>).
    /// </summary>
    public bool PromotesOnLastRow =>
        this.Tradition is Tradition.Western or Tradition.Checkers || this.IsLastRowPromoting;

    /// <summary>Whether it promotes on the last row whatever its tradition (<see cref="PromotesOnLastRow"/>).</summary>
    private bool IsLastRowPromoting { get; init; }

    /// <summary>The same piece, promoting on the last row, as a Western piece does.</summary>
    public GrandPiece PromotingOnLastRow() => this with { IsLastRowPromoting = true };

    /// <summary>
    /// The edition from which it is a piece of its own <see cref="Tradition"/>'s game; before it, of another's
    /// (<see cref="FairySince"/>). The first, for most.
    /// </summary>
    public int TraditionSince { get; init; }

    /// <summary>
    /// The same piece, a Fairy piece from <paramref name="edition"/>, <paramref name="earlier"/>'s before it: so that a
    /// game dealt before replays as it was dealt.
    /// </summary>
    public GrandPiece FairySince(int edition, Tradition earlier) =>
        this with { TraditionSince = edition, AlsoInBefore = this.AlsoInBefore.SetItem(earlier, edition) };

    /// <summary>The same piece, held back by <paramref name="restrictions"/>.</summary>
    public GrandPiece Restricted(params Restriction[] restrictions) => this with { Restrictions = [.. restrictions] };

    /// <summary>The same piece, which its own promotion may make any one of <paramref name="into"/>.</summary>
    public GrandPiece Promoting(params PieceKindId[] into) => this with { PromotesTo = [.. into] };

    /// <summary>The same piece, come with the catalogue's <paramref name="edition"/>.</summary>
    public GrandPiece Since(int edition) => this with { Edition = edition };

    /// <summary>
    /// The other games that play it too, under their own names, as Makruk's Ruea is the Western Rook: the catalogue
    /// holds it once, as its own <see cref="Tradition"/>'s (the user's word of 2026-11-20: pieces left out as
    /// redundant). None, for most.
    /// </summary>
    public IReadOnlyList<Tradition> AlsoIn { get; init; } = [];

    /// <summary>The same piece, played in <paramref name="games"/> too (<see cref="AlsoIn"/>).</summary>
    public GrandPiece Also(params Tradition[] games) => this with { AlsoIn = [.. games] };

    /// <summary>
    /// The games it was counted a piece of till an edition, by game: so that a game dealt before replays as it was
    /// dealt (the Evangelist, a Fairy piece too till 18). None, for most.
    /// </summary>
    public ImmutableDictionary<Tradition, int> AlsoInBefore { get; init; } = [];

    /// <summary>The same piece, a piece of <paramref name="game"/> too before <paramref name="edition"/>.</summary>
    public GrandPiece AlsoBefore(int edition, Tradition game) =>
        this with { AlsoInBefore = this.AlsoInBefore.SetItem(game, edition) };

    /// <summary>Whether it is a piece of <paramref name="family"/>'s game: its own, or one also playing it.</summary>
    public bool IsOf(string family) =>
        this.Tradition.ToString() == family || this.AlsoIn.Any(game => game.ToString() == family);

    /// <summary>
    /// Whether it is a piece of <paramref name="family"/>'s game in a game of <paramref name="edition"/>: now, or
    /// then (<see cref="AlsoInBefore"/>).
    /// </summary>
    public bool IsOf(string family, int edition) =>
        (this.Tradition.ToString() == family && edition >= this.TraditionSince)
        || this.AlsoIn.Any(game => game.ToString() == family)
        || this.AlsoInBefore.Any(earlier => earlier.Key.ToString() == family && edition < earlier.Value);
}
