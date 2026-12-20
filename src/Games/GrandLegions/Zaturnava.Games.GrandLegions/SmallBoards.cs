using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Games.Chaturaji2027;
using Net.NowhereAtAll.Zaturnava.Topology.SquareGrid;

namespace Net.NowhereAtAll.Zaturnava.Games.GrandLegions;

/// <summary>
/// What is never dealt at random on a small board, nor where (the designer's conjectures of 2026-12-03, on why small
/// games play out otherwise; Stated). A few pieces do not average out, so one whose movement is overly restricted
/// cripples its army ("can't leave palace, can't cross river": any with a palace or river restriction,
/// <see cref="IsHemmed"/>). A leaper that can land in an enemy kingdom on its first move makes the game more luck than
/// strategy ("e.g. Giraffe": <see cref="Reaches"/>): it starts only where it cannot, and is not dealt if no square of
/// the kingdom is such. Only dealing, and filling an army at random, leave them out; a player may still draft them.
/// </summary>
public static class SmallBoards
{
    /// <summary>
    /// How deep, at most, a small board's kingdoms are (Proposed: two ranks, the small and the medium game's, where a
    /// piece has nowhere behind the front to stand).
    /// </summary>
    public const int SmallKingdomDepth = 2;

    private static readonly Direction North = new(0, 1);

    public static bool IsSmall([Required] QuickGame game) => game.KingdomDepth <= SmallKingdomDepth;

    /// <summary>
    /// <paramref name="eligible"/>, but on a small board none <see cref="IsHemmed"/>, unless
    /// <paramref name="keepsHemmed"/>, and none that <see cref="Reaches"/> an enemy kingdom from every square of its
    /// own; save a class that would have none left, which keeps its own, as no army may lack a class it must have.
    /// </summary>
    public static ImmutableList<GrandPiece> Dealable(
        [Required] QuickGame game,
        [Required] ImmutableList<GrandPiece> eligible,
        bool keepsHemmed = false
    )
    {
        if (!IsSmall(game))
        {
            return eligible;
        }

        ImmutableHashSet<GrandPiece> kept =
        [
            .. eligible.Where(piece =>
                (keepsHemmed || !IsHemmed(piece)) && game.Kingdom.Any(square => !Reaches(game, piece, square))
            ),
        ];
        return [.. eligible.Where(piece => kept.Contains(piece) || kept.All(other => other.Class != piece.Class))];
    }

    /// <summary>Whether a palace or a river restricts where the piece may go, keeping it in or holding it.</summary>
    public static bool IsHemmed([Required] GrandPiece piece) =>
        piece.Restrictions.Any(restriction => restriction.Terrain is Terrain.Palace or Terrain.River);

    /// <summary>
    /// Whether one leap of the piece from <paramref name="square"/> of the first seat's kingdom lands in an enemy's
    /// kingdom (the seats either side; the one across is its ally), whatever stands between.
    /// </summary>
    public static bool Reaches([Required] QuickGame game, [Required] GrandPiece piece, ArmySquare square)
    {
        SquareGridTopology grid = new(game.Width, game.Height);
        ImmutableList<Kingdom> kingdoms = game.Board.Kingdoms;
        ImmutableList<Kingdom> enemies = [kingdoms[1], kingdoms[3]];
        return piece.Movement
            .Where(rule => rule is { IsLeaping: true, IsJumping: false })
            .SelectMany(rule => grid.Resolve(rule.Directions, North)
                .Select(step => (step.First * rule.MinimumDistance, step.Second * rule.MinimumDistance))
            )
            .Any(leap => enemies.Any(enemy =>
                enemy.Contains(square.Column + leap.Item1, square.Row + leap.Item2)
            ));
    }

    /// <summary>
    /// <paramref name="army"/>, laid out, on a small board each piece that <see cref="Reaches"/> an enemy kingdom from
    /// its square swapped with another that may stand there, if one stands where the first may; else exchanged for a
    /// piece of its class among <paramref name="dealable"/> that does not, costing no more than it and what
    /// <paramref name="budget"/> still leaves, a core piece if any, the nearest its price (the designer: such pieces
    /// are never dealt "from their starting position"). Then what the budget leaves is spent as before
    /// (<see cref="Respent"/>), before <see cref="QuickArmy.WeightedEdition"/>. Leaders, on the throne, and the pieces
    /// a palace holds stay put.
    /// </summary>
    public static ImmutableList<ArmyPiece> Placed(
        [Required] QuickGame game,
        [Required] ImmutableList<ArmyPiece> army,
        [Required] ImmutableList<GrandPiece> dealable,
        int budget
    )
    {
        if (!IsSmall(game) || !army.Any(piece => !IsFixed(piece) && ReachesFrom(game, piece)))
        {
            return army;
        }

        ImmutableList<ArmyPiece> placed = Enumerable.Range(0, army.Count)
            .Aggregate(army, (laid, at) => Moved(game, laid, at, dealable, budget));
        // from WeightedEdition on, what the exchanges free goes to lifts, or starts as score, as any other points left
        // (issue 668: pieces are not raised "simply because money remains")
        return game.Edition >= QuickArmy.WeightedEdition ? placed : Respent(game, placed, dealable, budget);
    }

    /// <summary>
    /// <paramref name="army"/>, while <paramref name="budget"/> leaves enough, a piece raised a step to the next dearer
    /// of its class that may stand where it does, a core piece only to a core piece; leaders and the pieces a palace
    /// holds as they are.
    /// </summary>
    private static ImmutableList<ArmyPiece> Respent(
        QuickGame game,
        ImmutableList<ArmyPiece> army,
        ImmutableList<GrandPiece> dealable,
        int budget
    )
    {
        int left = budget - army.Sum(piece => PieceOf(piece).Value);
        bool isAbove = QuickArmy.IsAboveRecommended(game with { Budget = budget });
        // a core piece to a core piece, an outlier to an outlier (as QuickArmy.Upgraded), unless the budget is above
        // the recommended one, when either rises to either; across, and then to another
        // class but a leader's, only past a few points, rather than leave them unspent (the user, 2026-12-04: "STRIVE
        // TO EXHAUST THE ENTIRE BUDGET")
        (int At, GrandPiece Piece)? step = army
            .Select((piece, at) => (At: at, Held: PieceOf(piece), Piece: piece))
            .Where(each => !IsFixed(each.Piece))
            .SelectMany(each => dealable
                .Where(other =>
                    other.Value > each.Held.Value
                    && other.Value - each.Held.Value <= left
                    && !PalaceConfinement.Confined.Contains(other.Id)
                    && !Reaches(game, other, SquareOf(each.Piece))
                )
                .Select(other => (
                    each.At,
                    Piece: other,
                    Step: other.Value - each.Held.Value,
                    Stage: (
                            other.Class == each.Held.Class,
                            isAbove || QuickArmy.IsWithin(CoreMarked(game, each.Held), other),
                            other.Class
                        ) switch
                    {
                        (true, true, _) => 0,
                        (true, false, _) => 1,
                        (_, _, PieceClass.Leader) => 3,
                        _ => 2,
                    }
                ))
            )
            .Where(each => each.Stage == 0 || left > QuickArmy.FewLeft)
            .OrderBy(each => each.Stage)
            .ThenBy(each => each.Step)
            .ThenBy(each => each.At)
            .Select(each => ((int, GrandPiece)?)(each.At, each.Piece))
            .FirstOrDefault();
        if (step is { } found)
        {
            return Respent(
                game,
                army.SetItem(found.At, army[found.At] with { Kind = found.Piece.Id }),
                dealable,
                budget
            );
        }

        // no one piece can rise by so little: two at once, each where it may stand
        ImmutableList<GrandPiece> pieces = [.. army.Select(PieceOf)];
        ImmutableList<GrandPiece>? paired = left > QuickArmy.FewLeft
            ? QuickArmy.Paired(
                dealable,
                pieces,
                left,
                QuickArmy.TargetOf(game, army.Count),
                new Random(left),
                (at, piece) => !IsFixed(army[at])
                    && !PalaceConfinement.Confined.Contains(piece.Id)
                    && !Reaches(game, piece, SquareOf(army[at]))
            )
            : null;
        return paired is null
            ? army
            : Respent(
                game,
                [.. army.Select((piece, at) => piece with { Kind = paired[at].Id })],
                dealable,
                budget
            );
    }

    /// <summary>
    /// Those of <paramref name="squares"/> the piece may start on: on a small board, those it does not
    /// <see cref="Reaches"/> an enemy kingdom from, but <paramref name="throne"/>, kept for a leader, if there are any;
    /// else all of them.
    /// </summary>
    public static ImmutableList<ArmySquare> SafeFor(
        [Required] QuickGame game,
        [Required] GrandPiece piece,
        [Required] ImmutableList<ArmySquare> squares,
        ArmySquare throne
    )
    {
        ImmutableList<ArmySquare> safe = IsSmall(game) && piece.Class != PieceClass.Leader
            ? [.. squares.Where(square => square != throne && !Reaches(game, piece, square))]
            : [];
        return safe.IsEmpty ? squares : safe;
    }

    private static bool IsFixed(ArmyPiece piece) =>
        PieceOf(piece).Class == PieceClass.Leader || PalaceConfinement.Confined.Contains(piece.Kind);

    /// <summary>Whether <paramref name="piece"/>, where it stands, <see cref="Reaches"/> an enemy kingdom.</summary>
    public static bool ReachesFrom([Required] QuickGame game, [Required] ArmyPiece piece) =>
        Reaches(game, GrandLegionsPieces.ById[piece.Kind], SquareOf(piece));

    private static GrandPiece PieceOf(ArmyPiece piece) => GrandLegionsPieces.ById[piece.Kind];

    /// <summary>
    /// <paramref name="piece"/>, core or not and of its tier as <paramref name="game"/>'s edition has it
    /// (<see cref="QuickArmy.CoreAt"/>, <see cref="QuickArmy.TierAt"/>): a piece of the bare catalogue says neither,
    /// and would be taken as core as the core is now, so that a game of an earlier edition would be dealt otherwise
    /// once the core changed (<see cref="QuickArmy.TieredEdition"/>).
    /// </summary>
    private static GrandPiece CoreMarked(QuickGame game, GrandPiece piece) =>
        piece with
        {
            IsCore = QuickArmy.CoreAt(game.Edition).Contains(piece.Id),
            Tier = QuickArmy.TierAt(game.Edition, piece.Id),
        };

    private static ImmutableList<ArmyPiece> Moved(
        QuickGame game,
        ImmutableList<ArmyPiece> army,
        int at,
        ImmutableList<GrandPiece> dealable,
        int budget
    )
    {
        Func<ArmyPiece, GrandPiece> pieceOf = PieceOf;
        ArmyPiece piece = army[at];
        if (IsFixed(piece) || !Reaches(game, pieceOf(piece), SquareOf(piece)))
        {
            return army;
        }

        int? other = Enumerable.Range(0, army.Count)
            .Where(index =>
                index != at
                && !IsFixed(army[index])
                && !Reaches(game, pieceOf(piece), SquareOf(army[index]))
                && !Reaches(game, pieceOf(army[index]), SquareOf(piece))
            )
            .Select(index => (int?)index)
            .FirstOrDefault();
        if (other is { } swap)
        {
            return army
                .SetItem(at, piece with { Column = army[swap].Column, Row = army[swap].Row })
                .SetItem(swap, army[swap] with { Column = piece.Column, Row = piece.Row });
        }

        // exchanged for a piece of its group if any may stand here, or on the square of another piece that may stand
        // here, the two swapped; of the other group only if none of its own may (the designer, 2026-12-03: 80% core in
        // each class, the small board's cavalry included)
        GrandPiece held = pieceOf(piece);
        int most = held.Value + Math.Max(0, budget - army.Sum(each => pieceOf(each).Value));
        ImmutableList<int> places =
        [
            at,
            .. Enumerable.Range(0, army.Count)
                .Where(index =>
                    index != at && !IsFixed(army[index]) && !Reaches(game, pieceOf(army[index]), SquareOf(piece))
                ),
        ];
        // none at all, and it stays as it is
        (GrandPiece instead, int place) = dealable
            .Where(each =>
                each.Class == held.Class && each.Value <= most && !PalaceConfinement.Confined.Contains(each.Id)
            )
            .SelectMany(each => places
                .Where(place => !Reaches(game, each, SquareOf(army[place])))
                .Select(place => (Piece: each, Place: place))
            )
            .OrderByDescending(each => QuickArmy.IsWithin(CoreMarked(game, held), each.Piece))
            .ThenBy(each => Math.Abs(each.Piece.Value - held.Value))
            .ThenBy(each => each.Place != at)
            .DefaultIfEmpty((held, at))
            .First();
        ArmyPiece exchanged = piece with { Kind = instead.Id };
        return place == at
            ? army.SetItem(at, exchanged)
            : army
                .SetItem(at, army[place] with { Column = piece.Column, Row = piece.Row })
                .SetItem(place, exchanged with { Column = army[place].Column, Row = army[place].Row });
    }

    private static ArmySquare SquareOf(ArmyPiece piece) => new(piece.Column, piece.Row);
}
