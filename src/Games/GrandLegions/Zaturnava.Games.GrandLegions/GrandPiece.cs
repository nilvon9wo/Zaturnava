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
    /// Whether it is one of its class's core pieces in dealing (<see cref="BoardPrices.Catalogue"/>, by
    /// <see cref="QuickArmy.Core"/>); none, as the bare catalogue gives it.
    /// </summary>
    public bool? IsCore { get; init; }

    /// <summary>
    /// How often it is dealt among its class's pieces (<see cref="BoardPrices.Catalogue"/>, by
    /// <see cref="QuickArmy.TierOf"/>); none, as the bare catalogue gives it.
    /// </summary>
    public DealingTier? Tier { get; init; }

    public PieceKind Kind => new(this.Id, this.Movement);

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

    /// <summary>The same piece, held back by <paramref name="restrictions"/>.</summary>
    public GrandPiece Restricted(params Restriction[] restrictions) => this with { Restrictions = [.. restrictions] };

    /// <summary>The same piece, which its own promotion may make any one of <paramref name="into"/>.</summary>
    public GrandPiece Promoting(params PieceKindId[] into) => this with { PromotesTo = [.. into] };

    /// <summary>
    /// The other games that play it too, under their own names, as Makruk's Ruea is the Western Rook: the catalogue
    /// holds it once, as its own <see cref="Tradition"/>'s (the user's word of 2026-11-20: pieces left out as
    /// redundant). None, for most.
    /// </summary>
    public IReadOnlyList<Tradition> AlsoIn { get; init; } = [];

    /// <summary>The same piece, played in <paramref name="games"/> too (<see cref="AlsoIn"/>).</summary>
    public GrandPiece Also(params Tradition[] games) => this with { AlsoIn = [.. games] };

    /// <summary>
    /// The families it belongs to beyond its games, gathered by what it is rather than where it comes from: Equus's,
    /// the horses (<see cref="GrandLegionsPieces.Equus"/>). None, for most.
    /// </summary>
    public IReadOnlyList<string> Themes { get; init; } = [];

    /// <summary>The same piece, of the families <paramref name="themes"/> too (<see cref="Themes"/>).</summary>
    public GrandPiece Themed(params string[] themes) => this with { Themes = [.. themes] };

    /// <summary>
    /// Whether it is a piece of <paramref name="family"/>: of its game, its own or one also playing it, or of a
    /// family it belongs to beyond its games (<see cref="Themes"/>).
    /// </summary>
    public bool IsOf(string family) =>
        this.Tradition.ToString() == family
        || this.AlsoIn.Any(game => game.ToString() == family)
        || this.Themes.Contains(family);
}
