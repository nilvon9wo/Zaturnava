using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Web;

/// <summary>How a page starts a game and sits the player at it: as planned, or at once, at random.</summary>
internal static class GameStarter
{
    /// <summary>A seat's level, played by a person rather than a bot of some strength.</summary>
    public const int PersonLevel = -1;

    /// <summary>
    /// A seat's level, left open for an AI of the player's own to take, by MCP or the HTTP API (Proposed); as a
    /// person's, no bot of ours is seated there.
    /// </summary>
    public const int OwnAiLevel = -2;

    /// <summary>
    /// A seat's level, played by an outside bot, one named or any waiting for invitations (the user's spec of
    /// 2026-12-09): offered only if the player includes outside bots.
    /// </summary>
    public const int OutsideLevel = -3;

    private static readonly string[] StrengthNames = ["Easy", "Medium", "Hard"];

    /// <summary>
    /// The strength a seat starts at, by name, not by its place in the list, which grows: "Medium" (the user,
    /// 2026-12-29: "we want to stick with 'Medium' as the default").
    /// </summary>
    public const string DefaultStrength = "Medium";

    /// <summary>
    /// The strength seating any bot at all, whatever its rating (the user, 2026-12-29: "it should be possible to just
    /// randomly select any bot without limiting the choice").
    /// </summary>
    public const string AnyStrength = "Any";

    /// <summary>
    /// The place in <paramref name="strengths"/> of <see cref="DefaultStrength"/>; else the middle of the graded ones,
    /// should medium offer no bot.
    /// </summary>
    public static int DefaultLevel(ImmutableList<Strength> strengths)
    {
        int medium = strengths.FindIndex(strength => strength.Name == DefaultStrength);
        int graded = strengths.Count(strength => strength.Name != AnyStrength);
        return medium >= 0 ? medium : graded / 2;
    }

    /// <summary>
    /// Whether the strength at <paramref name="level"/> has a bot left for one more seat, beside the strengths
    /// <paramref name="taken"/> by the other seats played by bots: <see cref="AnyStrength"/>, beside every seat of a
    /// bot, whatever its strength, as it may seat any of theirs.
    /// </summary>
    public static bool HasRoom(ImmutableList<Strength> strengths, IEnumerable<int> taken, int level) =>
        taken.Count(other => other == level || (strengths[level].Name == AnyStrength && other >= 0))
            < strengths[level].Bots.Count;

    /// <summary>
    /// The strength nearest <paramref name="wanted"/> (the easier, of two as near) with a bot left beside those
    /// <paramref name="taken"/>; <see cref="PersonLevel"/>, if none has. Never <see cref="AnyStrength"/>, which a
    /// person chooses, or not.
    /// </summary>
    public static int LevelWithRoom(ImmutableList<Strength> strengths, IEnumerable<int> taken, int wanted)
    {
        ImmutableList<int> others = [.. taken];
        return Enumerable.Range(0, strengths.Count)
            .Where(level => strengths[level].Name != AnyStrength && HasRoom(strengths, others, level))
            .OrderBy(level => Math.Abs(level - wanted))
            .ThenBy(level => level)
            .DefaultIfEmpty(PersonLevel)
            .First();
    }

    /// <summary>
    /// The player at <paramref name="person"/>, and the bots, in the order given, in the other seats -
    /// each at most once; a seat with no bot left is for a person (an empty plan).
    /// </summary>
    public static List<string> Plans(int seatCount, int person, IEnumerable<string> bots)
    {
        Queue<string> left = new(bots);
        return [.. Enumerable.Range(0, seatCount)
            .Select(seat => seat == person || left.Count == 0 ? string.Empty : left.Dequeue())];
    }

    /// <summary>A bot's id for each seat planned for one; null for each seat left to a person.</summary>
    public static ImmutableList<string?> BotsOf(IEnumerable<string> plans) =>
        [.. plans.Select(plan => plan.Length == 0 ? null : plan)];

    /// <summary>
    /// The bots a quick game seats, <paramref name="count"/> of them, shuffled: those of the strength asked for
    /// (<see cref="Strengths"/>), at random; should it have too few, rated medium ones, at random, so that not every
    /// game fills the seat left with the same bot (the user's report of 2026-12-21, 81b4666a: "it is always the same 4
    /// hard bots"); then the easiest of the rest, by their ratings, for an easy game, the hardest, for a hard one, any,
    /// for a medium one; and only if too few are rated, any of those not yet rated, whose strength no one knows
    /// (Proposed; the user's report of 2026-11-12, of new bots offered as easy at Elo 0). Never one paid for each use;
    /// nor, unless each army is <paramref name="isOwnArmy"/> its seat's own,
    /// dealt for it, one that plays its own family's pieces, whatever its rating, as in a scenario, whose armies are
    /// set (the user's word of 2026-11-20: such bots "should not be selected at random" where they cannot have their
    /// armies). Those whose ratings are unknown or unconfirmed, as <paramref name="unconfirmed"/> says.
    /// </summary>
    public static IEnumerable<string> QuickBots(
        CatalogDto catalog,
        string rulesetId,
        Difficulty difficulty,
        int count,
        bool isOwnArmy = true,
        UnconfirmedBots unconfirmed = UnconfirmedBots.AsMedium
    )
    {
        (ImmutableList<BotDto> rated, ImmutableList<BotDto> unrated) =
            Ranked(isOwnArmy ? catalog : Familyless(catalog), rulesetId, unconfirmed);
        ImmutableList<Strength> strengths = Strengths(catalog, rulesetId, !isOwnArmy, unconfirmed: unconfirmed);
        IEnumerable<BotDto> asked = Graded(difficulty);
        IEnumerable<BotDto> nearest = difficulty == Difficulty.Medium
            ? []
            : Graded(Difficulty.Medium).Where(bot => rated.Any(sure => sure.Id == bot.Id));
        IEnumerable<BotDto> ranked = difficulty switch
        {
            Difficulty.Easy => rated,
            Difficulty.Hard => Enumerable.Reverse(rated),
            _ => rated.OrderBy(_ => Random.Shared.Next()),
        };
        return asked
            .Concat(nearest)
            .Concat(ranked)
            .Concat(unconfirmed != UnconfirmedBots.LeftOut ? unrated.OrderBy(_ => Random.Shared.Next()) : [])
            .Select(bot => bot.Id)
            .Distinct(StringComparer.Ordinal)
            .Take(count)
            .OrderBy(_ => Random.Shared.Next());

        // the bots of that strength, in any order
        IEnumerable<BotDto> Graded(Difficulty grade) =>
            strengths
                .Where(strength => strength.Name == StrengthNames[(int)grade])
                .SelectMany(strength => strength.Bots)
                .OrderBy(_ => Random.Shared.Next());
    }

    /// <summary>
    /// The bot at each seat of a quick game but the <paramref name="person"/>'s (null): its enemies as hard as asked
    /// (<see cref="QuickBots"/>), but its allies the other way about, the strongest in an easy game and the weakest in
    /// a hard one (the user's word of 2026-11-26: "on an easy game, my ally should be a strong bot; on a hard game, my
    /// ally might be a weak bot"); never one bot at two seats, while there are others. Those whose ratings are unknown
    /// or unconfirmed, as <paramref name="unconfirmed"/> says.
    /// </summary>
    public static ImmutableList<string?> QuickSeats(
        CatalogDto catalog,
        RulesetDto ruleset,
        Difficulty difficulty,
        int person,
        UnconfirmedBots unconfirmed = UnconfirmedBots.AsMedium
    )
    {
        ImmutableList<int> seats = [.. Enumerable.Range(0, ruleset.SeatCount).Where(seat => seat != person)];
        ImmutableList<int> allies = [.. seats.Where(seat => IsAlly(ruleset, seat, person))];
        ImmutableList<int> enemies = [.. seats.Except(allies)];
        ImmutableList<string> foes =
            [.. QuickBots(catalog, ruleset.Id, difficulty, enemies.Count, unconfirmed: unconfirmed)];
        CatalogDto others = catalog with { Bots = [.. catalog.Bots.Where(bot => !foes.Contains(bot.Id))] };
        Difficulty opposite = Opposite(difficulty);
        ImmutableList<string> friends =
        [
            .. QuickBots(others, ruleset.Id, opposite, allies.Count, unconfirmed: unconfirmed)
                .Concat(QuickBots(catalog, ruleset.Id, opposite, allies.Count, unconfirmed: unconfirmed))
                .Take(allies.Count),
        ];
        return
        [
            .. Enumerable.Range(0, ruleset.SeatCount).Select(seat =>
                enemies.IndexOf(seat) is var enemy and >= 0 && enemy < foes.Count ? foes[enemy]
                : allies.IndexOf(seat) is var ally and >= 0 && ally < friends.Count ? friends[ally]
                : null
            ),
        ];
    }

    /// <summary>Whether <paramref name="seat"/> is on <paramref name="person"/>'s team, as the ruleset says.</summary>
    private static bool IsAlly(RulesetDto ruleset, int seat, int person) =>
        ruleset.SeatTeams.Count == ruleset.SeatCount && ruleset.SeatTeams[seat] == ruleset.SeatTeams[person];

    /// <summary>How hard an ally is for a game as hard as <paramref name="difficulty"/>: the other way about.</summary>
    private static Difficulty Opposite(Difficulty difficulty) =>
        difficulty switch
        {
            Difficulty.Easy => Difficulty.Hard,
            Difficulty.Hard => Difficulty.Easy,
            _ => Difficulty.Medium,
        };

    /// <summary>
    /// The ruleset whose bot ratings stand for a game of <paramref name="rulesetId"/> on <paramref name="board"/>: for
    /// a board its creator set, as best guess, the same game's at the size nearest it, by its width and height
    /// together, then by kingdom (Stated, 2026-11-13: "make a best guess as to Elo from the board with the closest
    /// dimension"), as one size set is rated with every other; else the ruleset itself.
    /// </summary>
    public static string RatedAs(CatalogDto catalog, string rulesetId, BoardSizeDto? board) =>
        catalog.Rulesets.FirstOrDefault(offered => offered.Id == rulesetId) is { SizableBoard: { } own } ruleset
            ? NearestTo(catalog, ruleset, board ?? own)
            : rulesetId;

    /// <summary>The ruleset of the same game, at a size of its own, nearest <paramref name="size"/>.</summary>
    private static string NearestTo(CatalogDto catalog, RulesetDto ruleset, BoardSizeDto size) =>
        catalog.Rulesets
            .Where(offered => offered.Game == ruleset.Game)
            .Select(offered => (offered.Id, Board: offered.SizableBoard is null ? offered.Board : null))
            .Where(offered => offered.Board is not null)
            .OrderBy(offered =>
                Math.Abs(offered.Board!.Width - size.Width) + Math.Abs(offered.Board!.Height - size.Height)
            )
            .ThenBy(offered => Math.Abs(CellsOf(offered.Board!) - CellsOf(size)))
            .Select(offered => offered.Id)
            .FirstOrDefault(ruleset.Id);

    private static int CellsOf(BoardSizeDto board) => board.KingdomWidth * board.KingdomDepth;

    /// <summary>
    /// The bots at the ruleset, never one paid for each use, in three strengths, easiest first, each strength's bots
    /// easiest first: each bot at the grade the server says its rating there bears out (<see cref="BotDto.GradeAt"/>):
    /// as built, only if rated so; a bot built for no grade, at whichever it is rated (the user, 2026-12-04: "It's not
    /// enough that a hard bot is built for hard, but also it must be tested as hard and rated as hard"). No grade is
    /// set by the bots built for another (the user's report of 2026-12-04, e5e84868: "medium bots should be by
    /// implication and not implying anything - EVER!"). Those whose ratings there are unknown or unconfirmed, after the
    /// rest, as <paramref name="unconfirmed"/> says: medium, by default; at the grade their ratings bear out, as if
    /// confirmed; or not offered (the user, 2026-12-04: "it should be optional whether they are included as medium
    /// (default), included according to speculative ratings, or not included at all"). None that plays its own
    /// family's pieces where <paramref name="areArmiesAlike"/> (the user's word of 2026-11-20: their armies would not
    /// be alike). Their ratings shown by the <paramref name="system"/> chosen on the leaderboard.
    /// </summary>
    public static ImmutableList<Strength> Strengths(
        CatalogDto catalog,
        string rulesetId,
        bool areArmiesAlike = false,
        RatingSystem system = RatingSystem.Elo,
        UnconfirmedBots unconfirmed = UnconfirmedBots.AsMedium
    )
    {
        (ImmutableList<BotDto> sure, ImmutableList<BotDto> unsure) =
            Ranked(areArmiesAlike ? Familyless(catalog) : catalog, rulesetId, unconfirmed);
        ImmutableList<BotDto> offered = unconfirmed == UnconfirmedBots.LeftOut ? sure : sure.AddRange(unsure);
        return
        [
            .. new[] { BotGrades.Easy, BotGrades.Medium, BotGrades.Hard }
                .Select((grade, level) =>
                    new Strength(StrengthNames[level], rulesetId, [.. offered.Where(bot => GradeOf(bot) == grade)])
                )
                .Where(strength => !strength.Bots.IsEmpty)
                .Select(strength => strength with { System = system }),
        ];

        // hard or easy, as rated there, if that rating counts; any other grade, or none, medium
        string GradeOf(BotDto bot) =>
            (bot.IsConfirmedAt(rulesetId) || unconfirmed == UnconfirmedBots.ByRating)
            && bot.GradeAt(rulesetId) is BotGrades.Hard or BotGrades.Easy
                ? bot.GradeAt(rulesetId)
                : BotGrades.Medium;
    }

    /// <summary>
    /// The strengths a seat may be played at: those <see cref="Strengths"/> grades, then <see cref="AnyStrength"/>,
    /// any of their bots at all, whatever its rating, if there are two grades or more to choose among.
    /// </summary>
    public static ImmutableList<Strength> Offered(ImmutableList<Strength> graded) =>
        graded.Count < 2
            ? graded
            : graded.Add(
                new Strength(AnyStrength, graded[0].RulesetId, [.. graded.SelectMany(strength => strength.Bots)])
                {
                    System = graded[0].System,
                }
            );

    /// <summary>The catalog, but for the bots that play their own family's pieces.</summary>
    private static CatalogDto Familyless(CatalogDto catalog) =>
        catalog with { Bots = [.. catalog.Bots.Where(bot => bot.Family is null)] };

    /// <summary>
    /// The bots never paid for each use that know the ruleset (D1): those whose ratings there count, easiest first,
    /// those confirmed, or, <see cref="UnconfirmedBots.ByRating"/>, any; and the rest, as they come.
    /// </summary>
    private static (ImmutableList<BotDto> Sure, ImmutableList<BotDto> Unsure) Ranked(
        CatalogDto catalog,
        string rulesetId,
        UnconfirmedBots unconfirmed
    )
    {
        ImmutableList<BotDto> unpaid = [.. catalog.Bots.Where(bot => !bot.IsPaid && bot.Plays(rulesetId))];
        bool Counts(BotDto bot) =>
            unconfirmed == UnconfirmedBots.ByRating ? bot.Ratings.ContainsKey(rulesetId) : bot.IsConfirmedAt(rulesetId);
        return (
            [.. unpaid.Where(Counts).OrderBy(bot => bot.Ratings[rulesetId])],
            [.. unpaid.Where(bot => !Counts(bot))]
        );
    }

    /// <summary>
    /// A bot for each seat: the one the player chose for it, if they chose one; else, for a seat played at a
    /// strength, one of its strength's, at random, never one already seated or chosen (<see cref="Pick"/>); for a
    /// seat without a strength, or whose strength has no bot left, none, for a person. Seats of
    /// <see cref="AnyStrength"/> last, so that they never take the bot a graded seat needs.
    /// </summary>
    public static ImmutableList<string?> ByStrength(IEnumerable<SeatChoice> seats)
    {
        ImmutableList<SeatChoice> choices = [.. seats];
        ImmutableList<string?> bots = [.. choices.Select(choice => choice.Bot)];
        ImmutableList<int> order =
            [.. Enumerable.Range(0, choices.Count).OrderBy(seat => choices[seat].Strength is { Name: AnyStrength })];
        foreach (int seat in order)
        {
            SeatChoice choice = choices[seat];
            bots = choice.Bot is null && choice.Strength is { } strength
                ? bots.SetItem(seat, Pick(strength, bots))
                : bots;
        }

        return bots;
    }

    /// <summary>
    /// A game of the <paramref name="ruleset"/> at once, as hard as asked (<see cref="QuickSeats"/>): the player at a
    /// seat chosen at random, the bots at the others, its allies the other way about. The seat is the
    /// <paramref name="claimant"/>'s. On a board of <paramref name="board"/>'s size, if set. Promotions at the side
    /// on, where the game offers them (the user's report of 2026-11-29: on by default). Bots whose ratings are unknown
    /// or unconfirmed, as <paramref name="unconfirmed"/> says.
    /// </summary>
    public static Task<Seating> Quick(
        IGameServing games,
        CatalogDto catalog,
        RulesetDto ruleset,
        Difficulty difficulty,
        Claimant claimant,
        BoardSizeDto? board = null,
        UnconfirmedBots unconfirmed = UnconfirmedBots.AsMedium
    )
    {
        int person = Random.Shared.Next(ruleset.SeatCount);
        return Start(
            games,
            ruleset.Id,
            QuickSeats(catalog, ruleset, difficulty, person, unconfirmed),
            person,
            null,
            claimant,
            armies: new ArmyDeal(false) { Board = board, PromotesAtSide = ruleset.MayPromoteAtSide }
        );
    }

    /// <summary>
    /// A game of the <paramref name="ruleset"/> at once with bots at every seat, of the strength asked
    /// (<see cref="QuickBots"/>), for the <paramref name="claimant"/> to watch (the user, 2026-12-20: a "just watch"
    /// choice "which a new user can use to just see how the game is played"). Rated as any game of the server's bots
    /// alone, unless and until someone takes a seat over from its bot, which anyone watching may. On a board of
    /// <paramref name="board"/>'s size, if set; promotions at the side on, where offered, as a quick game's.
    /// </summary>
    public static Task<Seating> Watch(
        IGameServing games,
        CatalogDto catalog,
        RulesetDto ruleset,
        Difficulty difficulty,
        Claimant claimant,
        BoardSizeDto? board = null,
        UnconfirmedBots unconfirmed = UnconfirmedBots.AsMedium
    ) =>
        Start(
            games,
            ruleset.Id,
            BotsOf(
                Plans(
                    ruleset.SeatCount,
                    PersonLevel,
                    QuickBots(catalog, ruleset.Id, difficulty, ruleset.SeatCount, unconfirmed: unconfirmed)
                )
            ),
            PersonLevel,
            null,
            claimant,
            armies: new ArmyDeal(false) { Board = board, PromotesAtSide = ruleset.MayPromoteAtSide }
        );

    /// <summary>
    /// The <paramref name="scenario"/> at once, at its own ruleset and size, the player at the seat to move, bots of
    /// medium strength at the others (Proposed). A scenario that cannot be read, of no ruleset, is asked for at the
    /// <paramref name="chosen"/> one, for the server to say what is wrong with it.
    /// </summary>
    public static Task<Seating> TryOut(
        IGameServing games,
        CatalogDto catalog,
        ScenarioDto scenario,
        RulesetDto chosen,
        Claimant claimant
    )
    {
        RulesetDto ruleset = catalog.Rulesets.FirstOrDefault(offered => offered.Id == scenario.RulesetId) ?? chosen;
        int person = Math.Max(
            0,
            ruleset.SeatNames.FindIndex(name => string.Equals(name, scenario.Turn, StringComparison.OrdinalIgnoreCase))
        );
        IEnumerable<string> bots =
            QuickBots(catalog, ruleset.Id, Difficulty.Medium, ruleset.SeatCount - 1, isOwnArmy: false);
        return Start(games, ruleset.Id, BotsOf(Plans(ruleset.SeatCount, person, bots)), person, scenario.Id, claimant);
    }

    /// <summary>
    /// Starts a game of the ruleset with <paramref name="bots"/> in their seats, from the start or the
    /// <paramref name="scenario"/>, and sits the <paramref name="claimant"/> at <paramref name="person"/>; or has
    /// them watch, if that is no seat. A game played again after another (<paramref name="continuing"/>) is at its
    /// table. A game whose armies are dealt is dealt them as <paramref name="armies"/> asks: each its own, unless
    /// asked. Its open seats are for players signed in only, if <paramref name="isForPlayers"/>.
    /// </summary>
    public static async Task<Seating> Start(
        IGameServing games,
        string rulesetId,
        ImmutableList<string?> bots,
        int person,
        string? scenario,
        Claimant claimant,
        string? continuing = null,
        ArmyDeal? armies = null,
        bool isForPlayers = false
    )
    {
        CreateGameRequest request = new(rulesetId, bots)
        {
            Scenario = scenario,
            Continuing = continuing,
            AreArmiesAlike = armies?.AreAlike ?? false,
            ArmiesOf = armies?.Of,
            IsDrafted = armies?.IsDrafted ?? false,
            DraftBudget = armies?.Budget,
            Surplus = armies?.Surplus,
            MostStartingPoints = armies?.MostStartingPoints,
            Drafter = armies?.Drafter,
            IsDraftSecret = armies?.IsSecret ?? false,
            IsDraftHiddenFromAllies = armies?.IsHiddenFromAllies ?? false,
            Board = armies?.Board,
            PromotesAtSide = armies?.PromotesAtSide ?? false,
            AreDiceOff = armies?.AreDiceOff ?? false,
            IdleRounds = armies?.IdleRounds,
            Opener = armies?.Opener,
            IsLostWithoutLeaders = armies?.IsLostWithoutLeaders ?? false,
            IdleSeconds = armies?.IdleSeconds,
            BotSeconds = armies?.BotSeconds,
            StartRows = armies?.StartRows,
            FaceOffPause = armies?.FaceOffPause,
            TerrainMask = armies?.TerrainMask ?? 0,
            TerrainValue = armies?.TerrainValue ?? 0,
            IsForPlayers = isForPlayers,
        };
        GameCreatedDto created = await games.Create(request, CancellationToken.None);
        return person >= 0
            ? await Claim(games, created.GameId, person, claimant)
            : Seating.Watching(created.GameId);
    }

    /// <summary>
    /// Claims the seat: as the player signed in, by their token, if one is; else as a guest, by their nickname, if
    /// they gave one.
    /// </summary>
    public static async Task<Seating> Claim(IGameServing games, string gameId, int seat, Claimant claimant)
    {
        SeatClaimedDto claimed =
            await games.Claim(
                gameId,
                seat,
                claimant.PlayerToken,
                claimant.Claim,
                CancellationToken.None
            );
        return new Seating(gameId, new SeatClaim(seat, claimed.Token));
    }

    /// <summary>
    /// Goes back to a seat held: first saying anew who holds it, the <paramref name="claimant"/> as they are now (the
    /// player signed in since, say, or the nickname chosen since). Should that fail (the player's token no longer
    /// standing for anyone, say), the seat is still held, as it was.
    /// </summary>
    public static async Task<Seating> Resume(IGameServing games, string gameId, SeatClaim claim, Claimant claimant)
    {
        IdentifySeatRequest request = new(claim.Token, claimant.Nickname, claimant.AliasToken);
        _ = await Requests.Attempt(
            () => games.Identify(gameId, claim.Seat, claimant.PlayerToken, request, CancellationToken.None)
        );
        return new Seating(gameId, claim);
    }

    /// <summary>
    /// One of the strength's bots, at random, not yet seated; none, for a person, should every one be: never one bot
    /// twice, nor a bot of another strength, so that a seat asked to be hard is played by a hard bot (the user's word
    /// of 2026-12-02); the lobby offers a strength no seat more than it has bots for (<see cref="HasRoom"/>).
    /// </summary>
    private static string? Pick(Strength strength, ImmutableList<string?> seated) =>
        strength.Bots
            .Select(bot => bot.Id)
            .OrderBy(_ => Random.Shared.Next())
            .FirstOrDefault(bot => !seated.Contains(bot));
}
