using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Net.NowhereAtAll.Zaturnava.Application.Bots;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Rulesets;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Moves;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Positions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;
using Net.NowhereAtAll.Zaturnava.Persistence.InMemory;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Players;

public sealed class StandingServiceTest
{
    private static readonly PlayerId Ada = new("ada");
    private static readonly PlayerId Bea = new("bea");
    private static readonly SeatId Black = new(0);
    private static readonly SeatId Yellow = new(1);

    private readonly InMemoryGameStore _games = new();
    private readonly InMemoryPlayerStore _players = new();
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task RateFinished_WhenTwoPlayersBeatTwoBots_RatesEachAgainstTheTeamsMeanAndAddsTheirPoints()
    {
        // Arrange - Ada (5 points, 2 of them kept from her draft, so 3 earned) and Bea (4) beat a bot rated 1700 (3)
        // and one no longer offered, so unrated (0)
        GameState ended = EndedRules.State([Black]) with
        {
            Scores = ImmutableDictionary<SeatId, int>.Empty
                .Add(Black, 5)
                .Add(Yellow, 3)
                .Add(new SeatId(2), 4),
            Unspent = ImmutableDictionary<SeatId, int>.Empty.Add(Black, 2),
        };
        GameRecord game = Record(
            "g",
            new HumanSeat("ada", Ada),
            new BotSeat(FirstChoiceBot.BotId),
            new HumanSeat("bea", Bea),
            new BotSeat("gone")
        );
        await this._games.Add(game, this._cancellation);
        StandingService service = this.Service(new EndedRules(ended), 1700);

        // Act
        int rated = await service.RateFinished(this._cancellation);

        // Assert - expected 1 / (1 + 10^(100 / 400)) against the mean of 1700 and 1500
        double elo = Standing.FirstElo + (StandingService.K * (1 - (1 / (1 + Math.Pow(10, 0.25)))));
        ImmutableDictionary<PlayerId, Standing> standings =
            await this._players.Standings(EndedRules.RulesetId, [Ada, Bea], this._cancellation);
        Assert.Equal(
            (1, 3 + (3 * 3 / 7), 4 + (4 * 4 / 7), 3, 4, 1, 1, 0),
            (
                rated,
                standings[Ada].Experience,
                standings[Bea].Experience,
                standings[Ada].Points,
                standings[Bea].Points,
                standings[Ada].Won,
                standings[Bea].Won,
                (await this._games.Unrated(10, this._cancellation)).Count
            )
        );
        Assert.Equal(elo, standings[Ada].Elo, 9);
        Assert.Equal(elo, standings[Bea].Elo, 9);
    }

    [Fact]
    public async Task RateFinished_WhenAnOutsideBotBeatsTheServersBots_RatesItUnderItsOwnNameAgainstTrustedPlayers()
    {
        // Arrange - Ada's outside bot, Deep, with one of the server's bots, beats two more (the user, 2026-12-09: an
        // outside bot's results kept under its own identity)
        PlayerId deep = new("deep");
        await this._players.Add(new Player(deep, "Deep", []) { Owner = Ada }, this._cancellation);
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("deep", deep, IsAi: true),
                new BotSeat(FirstChoiceBot.BotId),
                new BotSeat("gone"),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        Standing standing =
            (await this._players.Standings(EndedRules.RulesetId, [deep, Ada], this._cancellation)).Values.Single();
        Assert.Equal(
            (deep, 1, true, 1UL, 1),
            (standing.Player, standing.Won, standing.Elo > Standing.FirstElo, standing.RecentTrusted, standing.Recent)
        );
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task RateFinished_WhenAnOutsideBotHeldItsSeatToTheEnd_CreditsItOnlyIfBenched(
        bool isBenched,
        int reliable
    )
    {
        // Arrange - the user's spec of 2026-12-10, point 9: a benched bot let back in after games finished reliably
        PlayerId deep = new("deep");
        await this._players.Add(
            new Player(deep, "Deep", []) { Owner = Ada, Conduct = BotConduct.Clean with { IsBenched = isBenched } },
            this._cancellation
        );
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("deep", deep, IsAi: true),
                new BotSeat(FirstChoiceBot.BotId),
                new BotSeat("gone"),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        Assert.Equal(reliable, (await this._players.ById(deep, this._cancellation))!.Conduct.Reliable);
    }

    [Fact]
    public async Task RateFinished_WhenConfiguredToReturnABenchedBotAfterOneGame_LetsItBackIn()
    {
        // Arrange - the user, 2026-12-12: the numbers changed by configuration, not in the code
        PlayerId deep = new("deep");
        await this._players.Add(
            new Player(deep, "Deep", []) { Owner = Ada, Conduct = BotConduct.Clean with { IsBenched = true } },
            this._cancellation
        );
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("deep", deep, IsAi: true),
                new BotSeat(FirstChoiceBot.BotId),
                new BotSeat("gone"),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = new(
            new RulesetCatalog([new EndedRules(EndedRules.State([Black]))]),
            new BotCatalog([new FirstChoiceBot()], []),
            this._games,
            this._players,
            TimeProvider.System,
            BotConductSettings.Default with { ReliableToReturn = 1 }
        );

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        BotConduct conduct = (await this._players.ById(deep, this._cancellation))!.Conduct;
        Assert.Equal((false, ConductEvent.Returned), (conduct.IsBenched, conduct.Events[0].Kind));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RateFinished_WhenAnOutsideBotPlaysItsOwnerOrTheirOtherBot_CountsTheGameButNeverRatesIt(
        bool isOwnerSeated
    )
    {
        // Arrange - Deep, Ada's bot, against Ada herself or her other bot, Blue (the user, 2026-12-09: "Games against
        // the owner, or bots the owner controls, are never rated")
        PlayerId deep = new("deep");
        PlayerId blue = new("blue");
        await this._players.Add(new Player(deep, "Deep", []) { Owner = Ada }, this._cancellation);
        await this._players.Add(new Player(blue, "Blue", []) { Owner = Ada }, this._cancellation);
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("deep", deep, IsAi: true),
                isOwnerSeated ? new HumanSeat("ada", Ada) : new HumanSeat("blue", blue, IsAi: true),
                new BotSeat(FirstChoiceBot.BotId),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        Standing standing =
            (await this._players.Standings(EndedRules.RulesetId, [deep], this._cancellation))[deep];
        Assert.Equal((1, Standing.FirstElo, 0), (standing.Won, standing.Elo, standing.Recent));
    }

    [Fact]
    public async Task RateFinished_WhenAnOwnersBotsPlayTogetherAgainstOthers_RatesThem()
    {
        // Arrange - Deep and Blue, both Ada's, allies against two of the server's bots (the user, 2026-12-09: unrated
        // only if players on opposite sides may be controlled by the same person or bot)
        PlayerId deep = new("deep");
        PlayerId blue = new("blue");
        await this._players.Add(new Player(deep, "Deep", []) { Owner = Ada }, this._cancellation);
        await this._players.Add(new Player(blue, "Blue", []) { Owner = Ada }, this._cancellation);
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("deep", deep, IsAi: true),
                new BotSeat(FirstChoiceBot.BotId),
                new HumanSeat("blue", blue, IsAi: true),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        ImmutableDictionary<PlayerId, Standing> standings =
            await this._players.Standings(EndedRules.RulesetId, [deep, blue], this._cancellation);
        Assert.Equal((true, true), (standings[deep].Elo > Standing.FirstElo, standings[blue].Elo > Standing.FirstElo));
    }

    [Theory]
    [InlineData(3, 0UL)]
    [InlineData(4, 1UL)]
    public async Task RateFinished_WhenAnOutsideBotPlaysAPerson_TrustsThemOnlyOnceTheyHaveSignedInFourTimes(
        int signIns,
        ulong trusted
    )
    {
        // Arrange - Deep, Bea's bot, against Ada and one of the server's bots (Stated, 2026-12-09: trusted players are
        // the server's bots and people with at least four sign-ins)
        PlayerId deep = new("deep");
        await this._players.Add(new Player(deep, "Deep", []) { Owner = Bea }, this._cancellation);
        await this._players.Add(new Player(Ada, "Ada", []) { SignIns = signIns }, this._cancellation);
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("deep", deep, IsAi: true),
                new HumanSeat("ada", Ada),
                new BotSeat(FirstChoiceBot.BotId),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        Standing standing =
            (await this._players.Standings(EndedRules.RulesetId, [deep], this._cancellation))[deep];
        Assert.Equal((trusted, 1), (standing.RecentTrusted, standing.Recent));
    }

    [Fact]
    public async Task Leaders_WhenAnOutsideBotIsRated_ListsItWithItsOwnersName()
    {
        // Arrange
        PlayerId deep = new("deep");
        await this._players.Add(new Player(Ada, "Ada", []), this._cancellation);
        await this._players.Add(new Player(deep, "Deep", []) { Owner = Ada }, this._cancellation);
        await this._players.Keep(
            [new Standing(deep, "chaturaji-2027") { Won = 1 }, new Standing(Ada, "chaturaji-2027")],
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), null);

        // Act
        ImmutableList<Leader> leaders = await service.Leaders("chaturaji-2027", null, this._cancellation);

        // Assert
        Assert.Equal(
            "Ada , Deep Ada",
            string.Join(", ", leaders.Select(leader => $"{leader.Name} {leader.Owner}").Order(StringComparer.Ordinal))
        );
    }

    [Theory]
    [InlineData(0, 9, 0, 18)]
    [InlineData(1, 9, 1, 17)]
    [InlineData(9, 1, 17, 1)]
    [InlineData(-2, 9, 0, 18)]
    public async Task RateFinished_WhenAllyCarriesTheTeamToAWin_GivesItMoreExperienceThanTheOneCarried(
        int adaPoints,
        int beaPoints,
        int adaExperience,
        int beaExperience
    )
    {
        // Arrange - Ada and Bea win together: each gains their points, and as much again times their share
        GameState ended = EndedRules.State([Black]) with
        {
            Scores = ImmutableDictionary<SeatId, int>.Empty.Add(Black, adaPoints).Add(new SeatId(2), beaPoints),
        };
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("ada", Ada),
                new BotSeat(FirstChoiceBot.BotId),
                new HumanSeat("bea", Bea),
                new BotSeat("gone")
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(ended), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        ImmutableDictionary<PlayerId, Standing> standings =
            await this._players.Standings(EndedRules.RulesetId, [Ada, Bea], this._cancellation);
        Assert.Equal((adaExperience, beaExperience), (standings[Ada].Experience, standings[Bea].Experience));
    }

    [Fact]
    public async Task RateFinished_WhenPeopleBeatBotsAlone_CountsItAgainstPeopleForTheBots()
    {
        // Arrange - Ada and Bea beat the first-choice bot (4 points, 1 kept from its draft) and one no longer offered
        GameState ended = EndedRules.State([Black]) with
        {
            Scores = ImmutableDictionary<SeatId, int>.Empty.Add(Yellow, 4),
            Unspent = ImmutableDictionary<SeatId, int>.Empty.Add(Yellow, 1),
        };
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("ada", Ada),
                new BotSeat(FirstChoiceBot.BotId),
                new HumanSeat("bea", Bea),
                new BotSeat("gone")
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(ended), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        ImmutableDictionary<string, BotStanding> bots =
            await this._players.BotStandings(EndedRules.RulesetId, [FirstChoiceBot.BotId, "gone"], this._cancellation);
        Assert.Equal(
            [
                new BotStanding(FirstChoiceBot.BotId, EndedRules.RulesetId)
                {
                    Points = 3,
                    Lost = 1,
                    LostAgainstPeople = 1,
                },
                new BotStanding("gone", EndedRules.RulesetId) { Lost = 1, LostAgainstPeople = 1 },
            ],
            bots.Values.OrderBy(standing => standing.BotId, StringComparer.Ordinal)
        );
    }

    [Theory]
    [InlineData(false, 1, 0)]
    [InlineData(true, 0, 1)]
    public async Task RateFinished_WhenABotPlaysSeveralSeatsAgainstAnAi_CountsEachSeatButNotAgainstPeople(
        bool isDrawn,
        int lost,
        int drawn
    )
    {
        // Arrange - the first-choice bot, at Yellow and the last seat, against Ada and Bea's AI; it has won before
        await this._players.KeepBots(
            [new BotStanding(FirstChoiceBot.BotId, EndedRules.RulesetId) { Won = 2, WonAgainstPeople = 1 }],
            this._cancellation
        );
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("ada", Ada),
                new BotSeat(FirstChoiceBot.BotId),
                new HumanSeat("bea", Bea, IsAi: true),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State(isDrawn ? [] : [Black])), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        BotStanding standing = (
            await this._players.BotStandings(EndedRules.RulesetId, [FirstChoiceBot.BotId], this._cancellation)
        )[FirstChoiceBot.BotId];
        Standing ada = (await this._players.Standings(EndedRules.RulesetId, [Ada], this._cancellation))[Ada];
        Assert.Equal(
            (2, 2 * lost, 2 * drawn, 1, 0, 1),
            (
                standing.Won,
                standing.Lost,
                standing.Drawn,
                standing.WonAgainstPeople,
                standing.LostAgainstPeople + standing.DrawnAgainstPeople,
                ada.Played
            )
        );
    }

    [Fact]
    public async Task BotLeaders_WhenABotIsRatedAtTheGame_GivesItThatRatingAsItsElo()
    {
        // Arrange - the first-choice bot rated 1700 at the game's one size
        await this._players.KeepBots(
            [new BotStanding(FirstChoiceBot.BotId, EndedRules.RulesetId) { Won = 1 }],
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([])), 1700);

        // Act
        ImmutableList<BotLeader> leaders = await service.BotLeaders(EndedRules.RulesetId, this._cancellation);

        // Assert
        Assert.Equal(1700, Assert.Single(leaders).Elo);
    }

    [Theory]
    [InlineData(true, "first 2450, new 2350")]
    [InlineData(false, "first 2900, new 2800")]
    public async Task BotLeaders_WhenABotIsRatedAtSomeOfTheGamesSizesOnly_RatesItOnTheScaleOfEverySize(
        bool isFirstRatedEverywhere,
        string expected
    )
    {
        // Arrange - the user's report of 2026-12-04: a game of two sizes whose scales differ, the first-choice bot
        // 2000 at the small, if rated everywhere, and 2900 at the large; another rated at the large alone, 2800, a
        // hundred below it there
        await this._players.KeepBots(
            [new BotStanding(FirstChoiceBot.BotId, "g") { Won = 5 }, new BotStanding("new", "g") { Won = 1 }],
            this._cancellation
        );
        ImmutableDictionary<string, int> small = isFirstRatedEverywhere
            ? ImmutableDictionary<string, int>.Empty.Add(FirstChoiceBot.BotId, 2000)
            : [];
        ImmutableDictionary<string, ImmutableDictionary<string, int>> ratings =
            ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty
                .Add("g-small", small)
                .Add(
                    "g-large",
                    ImmutableDictionary<string, int>.Empty.Add(FirstChoiceBot.BotId, 2900).Add("new", 2800)
                );
        StandingService service = new(
            new RulesetCatalog(
                [
                    new EndedRules(EndedRules.State([]), "g-small") { GameId = "g" },
                    new EndedRules(EndedRules.State([]), "g-large") { GameId = "g" },
                ]
            ),
            new BotCatalog([new FirstChoiceBot(), new FirstChoiceBot("new")], ratings),
            this._games,
            this._players,
            TimeProvider.System
        );

        // Act
        ImmutableList<BotLeader> leaders = await service.BotLeaders("g", this._cancellation);

        // Assert - not 2800, above the other's mean of 2450, but a hundred below it; with no bot rated at every size to
        // set the scales by, each as it is rated
        Assert.Equal(expected, string.Join(", ", leaders.Select(l => $"{l.Standing.BotId} {l.Elo}")));
    }

    [Fact]
    public async Task BotLeaders_WhenBotsHaveFinishedGames_NamesThoseStillOfferedMostWinsFirstUnratedAtFirstElo()
    {
        // Arrange - the first-choice bot, one no longer offered, and another game's
        await this._players.KeepBots(
            [
                new BotStanding(FirstChoiceBot.BotId, "chess") { Won = 1, Lost = 4 },
                new BotStanding("gone", "chess") { Won = 7 },
                new BotStanding(FirstChoiceBot.BotId, "shogi") { Won = 9 },
            ],
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([])), null);

        // Act
        ImmutableList<BotLeader> leaders = await service.BotLeaders("chess", this._cancellation);

        // Assert
        Assert.Equal(
            "First choice 1-4 1500",
            string.Join(", ", leaders.Select(l => $"{l.Name} {l.Standing.Won}-{l.Standing.Lost} {l.Elo}"))
        );
    }

    [Fact]
    public async Task BotLeaders_WhenABotThatPlaysTheGameHasFinishedNoGameThere_ListsItByItsRatingAfterThoseThatHave()
    {
        // Arrange - the user, 2026-12-04: "Metis is a brutally hard bot but not even visible on the board"; Metis
        // rated 2600 at the game, with no game finished there; another bot that plays other games alone
        await this._players.KeepBots(
            [new BotStanding(FirstChoiceBot.BotId, EndedRules.RulesetId) { Won = 1 }],
            this._cancellation
        );
        StandingService service = new(
            new RulesetCatalog([new EndedRules(EndedRules.State([]))]),
            new BotCatalog(
                [new FirstChoiceBot(), new FirstChoiceBot("metis"), new FirstChoiceBot("elsewhere", ["other"])],
                ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty.Add(
                    EndedRules.RulesetId,
                    ImmutableDictionary<string, int>.Empty.Add("metis", 2600)
                )
            ),
            this._games,
            this._players,
            TimeProvider.System
        );

        // Act
        ImmutableList<BotLeader> leaders = await service.BotLeaders(EndedRules.RulesetId, this._cancellation);

        // Assert
        Assert.Equal(
            $"{FirstChoiceBot.BotId} 1-0 1500, metis 0-0 2600",
            string.Join(
                ", ",
                leaders.Select(l => $"{l.Standing.BotId} {l.Standing.Won}-{l.Standing.Lost} {l.Elo}")
            )
        );
    }

    [Theory]
    [InlineData("a guest")]
    [InlineData("changed hands")]
    [InlineData("Ada and her AI")]
    [InlineData("two AIs of Ada's")]
    public async Task RateFinished_WhenTheGameMayNotCountTowardElo_CountsTheWinButLeavesTheirEloAsItWas(string why)
    {
        // Arrange - Ada, at Black, wins; anyone of hers sits on the other side, at Yellow
        SeatController other = why switch
        {
            "a guest" => new HumanSeat("guest"),
            "Ada and her AI" or "two AIs of Ada's" => new HumanSeat("hal", Ada, IsAi: true),
            _ => new BotSeat(FirstChoiceBot.BotId),
        };
        bool areAis = why == "two AIs of Ada's";
        SeatController ada = areAis ? new HumanSeat("ada", Ada, IsAi: true) : new HumanSeat("ada", Ada);
        GameRecord game = Record("g", ada, other, new BotSeat("gone"), new BotSeat("gone")) with
        {
            HasChangedHands = why == "changed hands",
        };
        await this._games.Add(game, this._cancellation);
        await this._players.Keep([new Standing(Ada, EndedRules.RulesetId)], this._cancellation);
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), 1700);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        Standing standing = (await this._players.Standings(EndedRules.RulesetId, [Ada], this._cancellation))[Ada];
        Assert.Equal(
            (Standing.FirstElo, areAis ? 0 : 1),
            (standing.Elo, standing.Won)
        );
    }

    [Fact]
    public async Task RateFinished_WhenAPlayersAiIsTheirAlly_RatesThem()
    {
        // Arrange - Ada, at Black, and her AI, at Green, her ally, beat two bots (the user, 2026-12-09)
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("ada", Ada),
                new BotSeat(FirstChoiceBot.BotId),
                new HumanSeat("hal", Ada, IsAi: true),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), 1500);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        Standing standing = (await this._players.Standings(EndedRules.RulesetId, [Ada], this._cancellation))[Ada];
        Assert.True(standing.Elo > Standing.FirstElo);
    }

    [Theory]
    [InlineData(false, 1500 - 16, 0, 1, 0)]
    [InlineData(true, 1500, 0, 0, 1)]
    public async Task RateFinished_WhenAPlayerLosesOrDrawsEvenly_MovesTheirEloByHalfOfKOrNotAtAllAndAddsTheirPoints(
        bool isDrawn,
        double elo,
        int won,
        int lost,
        int drawn
    )
    {
        // Arrange - Ada, who has won before, and a bot no longer offered, against Bea's AI and a bot not rated here
        await this._players.Keep(
            [new Standing(Ada, EndedRules.RulesetId) { Won = 3, Experience = 20, Points = 10 }],
            this._cancellation
        );
        GameState ended = EndedRules.State(isDrawn ? [] : [Yellow]) with
        {
            Scores = ImmutableDictionary<SeatId, int>.Empty.Add(Black, 2),
        };
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("ada", Ada),
                new HumanSeat("bea", Bea, IsAi: true),
                new BotSeat("gone"),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(ended), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert - Glicko-2 and TrueSkill as the next test tells them
        ImmutableDictionary<PlayerId, Standing> standings =
            await this._players.Standings(EndedRules.RulesetId, [Ada, Bea], this._cancellation);
        Assert.Equal(
            [KeyValuePair.Create(Ada, new Standing(Ada, EndedRules.RulesetId)
            {
                Elo = elo,
                Glicko = standings[Ada].Glicko,
                TrueSkill = standings[Ada].TrueSkill,
                Experience = 20,
                Points = 10 + 2,
                Won = 3 + won,
                Lost = lost,
                Drawn = drawn,
                // one rated game, against a bot no longer offered and Bea's AI: not trusted players alone
                Recent = 1,
            })],
            standings
        );
    }

    [Theory]
    [InlineData(false, "1330 275 21.0 7.4")]
    [InlineData(true, "1500 275 25.0 6.8")]
    public async Task RateFinished_WhenANewPlayerLosesOrDrawsEvenly_MovesTheirGlickoAndTrueSkillAndNarrowsThem(
        bool isDrawn,
        string expected
    )
    {
        // Arrange - Ada, new, and a bot no longer offered (taken as new too), against Bea's AI and a bot not rated
        // here: four seats rated alike, so an even game (the user's word of 2026-11-20: all three systems)
        GameState ended = EndedRules.State(isDrawn ? [] : [Yellow]);
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("ada", Ada),
                new HumanSeat("bea", Bea, IsAi: true),
                new BotSeat("gone"),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(ended), null);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert - lost: lower, and surer; drawn: as even as before, and surer
        Standing ada = (await this._players.Standings(EndedRules.RulesetId, [Ada], this._cancellation))[Ada];
        Assert.Equal(
            expected,
            string.Create(
                CultureInfo.InvariantCulture,
                $"{ada.Glicko.Rating:0} {ada.Glicko.Deviation:0} {ada.TrueSkill.Mean:0.0} {ada.TrueSkill.Deviation:0.0}"
            )
        );
    }

    [Theory]
    [InlineData("people", "won", 3, 4500, 3, 4500, 2, 2900)]
    [InlineData("bots", "won", 3, 4600, 3, 4600, 1, 1400)]
    [InlineData("a guest", "won", 3, 4500, 2, 3000, 2, 2900)]
    [InlineData("bots", "lost", 0, 0, 0, 0, 1, 1400)]
    [InlineData("people", "lost", 0, 0, 0, 0, 0, 0)]
    [InlineData("bots", "drawn", 2, 3000, 2, 3000, 1, 1400)]
    public async Task RateFinished_WhenAPlayerOnAStreakFinishes_GoesOnWithEachStreakTheGameCountsIn(
        string against,
        string result,
        int wins,
        double opponentElo,
        int ratedWins,
        double ratedOpponentElo,
        int peopleWins,
        double peopleOpponentElo
    )
    {
        // Arrange - Ada, on a streak of two (against 1500 each) and one against people (1400), with a bot no longer
        // offered, against people (Bea and Cy), against bots (one rated 1700, one unrated), or against a guest and Bea
        await this._players.Keep(
            [
                new Standing(Ada, EndedRules.RulesetId)
                {
                    Won = 2,
                    WinningStreak = new Streak(2, 3000),
                    RatedStreak = new Streak(2, 3000),
                    PeopleStreak = new Streak(1, 1400),
                },
            ],
            this._cancellation
        );
        (SeatController Second, SeatController Fourth) opponents = against switch
        {
            "people" => (new HumanSeat("bea", Bea), new HumanSeat("cy", new PlayerId("cy"))),
            "a guest" => (new HumanSeat("guest"), new HumanSeat("bea", Bea)),
            _ => (new BotSeat(FirstChoiceBot.BotId), new BotSeat("gone")),
        };
        (SeatController second, SeatController fourth) = opponents;
        await this._games.Add(
            Record("g", new HumanSeat("ada", Ada), second, new BotSeat("gone"), fourth),
            this._cancellation
        );
        ImmutableList<SeatId> winners = result switch
        {
            "won" => [Black],
            "lost" => [Yellow],
            _ => [],
        };
        StandingService service = this.Service(new EndedRules(EndedRules.State(winners)), 1700);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        Standing standing = (await this._players.Standings(EndedRules.RulesetId, [Ada], this._cancellation))[Ada];
        Assert.Equal(
            (
                new Streak(wins, opponentElo),
                new Streak(ratedWins, ratedOpponentElo),
                new Streak(peopleWins, peopleOpponentElo)
            ),
            (standing.WinningStreak, standing.RatedStreak, standing.PeopleStreak)
        );
    }

    [Theory]
    [InlineData("retired", true)]
    [InlineData(EndedRules.RulesetId, false)]
    public async Task RateFinished_WhenAGameCannotBeReplayedToItsEnd_CountsItForNoOneButLetsItBe(
        string ruleset,
        bool hasEnded
    )
    {
        // Arrange - a ruleset no longer offered, or a game its rules replay to no outcome
        GameState state = hasEnded ? EndedRules.State([Black]) : EndedRules.State([Black]) with { Outcome = null };
        await this._games.Add(
            Record("g", new HumanSeat("ada", Ada), new HumanSeat("bea", Bea)) with { RulesetId = ruleset },
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(state), null);

        // Act
        int rated = await service.RateFinished(this._cancellation);

        // Assert
        Assert.Equal(
            (1, 0, 0),
            (
                rated,
                (await this._players.Leaders(EndedRules.RulesetId, 10, this._cancellation)).Count,
                (await this._games.Unrated(10, this._cancellation)).Count
            )
        );
    }

    [Fact]
    public async Task RateFinished_WhenCountingAGameFails_LetsItBeSoThatTheGamesAfterItAreCountedNextTime()
    {
        // Arrange - the first game over seats two of the rules' four, which counting it fails on
        HumanSeat ada = new("ada", Ada);
        HumanSeat bea = new("bea", Bea);
        await this._games.Add(Record("a broken one", ada, bea), this._cancellation);
        await this._games.Add(
            Record("b", ada, bea, new HumanSeat("x"), new HumanSeat("y")) with
            {
                LastChanged = DateTimeOffset.UnixEpoch.AddSeconds(1),
            },
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), null);
        _ = await Assert.ThrowsAnyAsync<ArgumentException>(() => service.RateFinished(this._cancellation));

        // Act
        int rated = await service.RateFinished(this._cancellation);

        // Assert
        Assert.Equal(
            (1, 0, 1),
            (
                rated,
                (await this._games.Unrated(10, this._cancellation)).Count,
                (await this._players.Standings(EndedRules.RulesetId, [Ada], this._cancellation))[Ada].Won
            )
        );
    }

    [Fact]
    public async Task Leaders_WhenSomeoneStandingIsNoLongerKnown_NamesTheRestBestFirst()
    {
        // Arrange
        await this._players.Add(new Player(Ada, "Ada", []), this._cancellation);
        await this._players.Add(new Player(Bea, "Bea", []), this._cancellation);
        await this._players.Keep(
            [
                new Standing(Ada, "chess") { Elo = 1450 },
                new Standing(Bea, "chess") { Elo = 1550 },
                new Standing(new PlayerId("ghost"), "chess") { Elo = 1600 },
            ],
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([])), null);

        // Act
        ImmutableList<Leader> leaders = await service.Leaders("chess", [], this._cancellation);

        // Assert
        Assert.Equal("Bea 1550, Ada 1450", string.Join(", ", leaders.Select(l => $"{l.Name} {l.Standing.Elo}")));
    }

    [Fact]
    public async Task Leaders_WhenGamesHaveWaitedADayForAPlayersMove_CountsThemAbandonedByThatPlayerAlone()
    {
        // Arrange - Black to decide in every game of the rules, not over, as each record's summary says; the game of
        // "over" summarized as no one's to decide
        await this._players.Add(new Player(Ada, "Ada", []), this._cancellation);
        await this._players.Add(new Player(Bea, "Bea", []), this._cancellation);
        await this._players.Keep(
            [
                new Standing(Ada, EndedRules.RulesetId) { Elo = 1550 },
                new Standing(Bea, EndedRules.RulesetId) { Elo = 1450 },
                new Standing(Ada, "over") { Elo = 1550 },
            ],
            this._cancellation
        );
        HumanSeat ada = new("ada", Ada);
        GameRecord[] games =
        [
            Waiting("first", ada, new HumanSeat("bea", Bea)),
            Waiting("second", ada, new BotSeat(FirstChoiceBot.BotId)),
            Waiting("lately", ada) with { LastChanged = DateTimeOffset.UtcNow },
            Waiting("with a guest", ada, new HumanSeat("guest")),
            Waiting("by an AI", new HumanSeat("ada", Ada, IsAi: true)),
            Waiting("a bot's move", new BotSeat(FirstChoiceBot.BotId), new HumanSeat("bea", Bea)),
            Waiting("retired", ada) with { RulesetId = "retired" },
            Waiting("ended", ada) with { RulesetId = "over", Deciding = null },
        ];
        foreach (GameRecord game in games)
        {
            await this._games.Add(game, this._cancellation);
        }

        StandingService service = this.Service(
            [
                new EndedRules(EndedRules.State([]) with { Outcome = null, DecidingSeat = Black }),
                new EndedRules(EndedRules.State([]), "over"),
            ],
            null
        );

        StandingCache cache = new(TimeProvider.System);

        // Act - counted in the background, kept, then read by each leaderboard
        cache.KeepAbandoned(await service.CountAbandoned(this._cancellation));
        ImmutableList<Leader> leaders =
            await service.Leaders(EndedRules.RulesetId, cache.AbandonedAt(EndedRules.RulesetId), this._cancellation);
        ImmutableList<Leader> overLeaders =
            await service.Leaders("over", cache.AbandonedAt("over"), this._cancellation);

        // Assert
        Assert.Equal(
            ("Ada 2, Bea 0", "Ada 0", true),
            (
                string.Join(", ", leaders.Select(leader => $"{leader.Name} {leader.Abandoned}")),
                string.Join(", ", overLeaders.Select(leader => $"{leader.Name} {leader.Abandoned}")),
                cache.AbandonedCountedAt is not null
            )
        );
    }

    [Fact]
    public async Task Leaders_WhenGamesWaitForAPlayer_ReadsNoGameButTheAbandonedAsGiven()
    {
        // Arrange - a game waiting on Ada for a day, but the count given says none (the user, 2026-11-26: "loading the
        // leaderboard should not need to replay games"; eventual consistency is fine)
        await this._players.Add(new Player(Ada, "Ada", []), this._cancellation);
        await this._players.Keep([new Standing(Ada, EndedRules.RulesetId) { Elo = 1550 }], this._cancellation);
        await this._games.Add(Waiting("first", new HumanSeat("ada", Ada)), this._cancellation);
        StandingService service = this.Service(new EndedRules(EndedRules.State([])), null);

        // Act
        ImmutableList<Leader> leaders = await service.Leaders(EndedRules.RulesetId, [], this._cancellation);
        ImmutableList<Leader> unknown = await service.Leaders(EndedRules.RulesetId, null, this._cancellation);

        // Assert - and, not yet counted, unknown
        Assert.Equal(
            ("Ada 0", true),
            (
                string.Join(", ", leaders.Select(leader => $"{leader.Name} {leader.Abandoned}")),
                unknown[0].Abandoned is null
            )
        );
    }

    [Fact]
    public async Task RateFinished_WhenTheGameWasPlayedWithoutDice_RatesItsPlayersAndBotsApart()
    {
        // Arrange - Ada and Bea beat the first-choice bot, rated 1700 at the rules, and one no longer offered, in a
        // game without dice
        GameRecord game = Record(
            "g",
            new HumanSeat("ada", Ada),
            new BotSeat(FirstChoiceBot.BotId),
            new HumanSeat("bea", Bea),
            new BotSeat("gone")
        );
        await this._games.Add(game, this._cancellation);
        StandingService service =
            this.Service(new EndedRules(EndedRules.State([Black]) with { AreDiceOff = true }), 1700);
        string apart = EndedRules.RulesetId + StandingService.WithoutDice;

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert - the bot is rated as it is at the rules' sizes, whatever the dice
        ImmutableDictionary<PlayerId, Standing> withDice =
            await this._players.Standings(EndedRules.RulesetId, [Ada], this._cancellation);
        ImmutableDictionary<PlayerId, Standing> without =
            await this._players.Standings(apart, [Ada], this._cancellation);
        ImmutableList<BotLeader> bots = await service.BotLeaders(apart, this._cancellation);
        Assert.Equal(
            (0, 1, 1, 1700.0),
            (withDice.Count, without[Ada].Won, bots.Single().Standing.Lost, bots.Single().Elo)
        );
    }

    [Fact]
    public async Task RateFinished_WhenTheGameIsOfOneSizeOfSeveral_CountsItAtTheGameAndAtTheSize()
    {
        // Arrange - Ada and Bea beat the first-choice bot, rated 1700 at the small size alone, at the small size of a
        // game of two (the user, 2026-12-04: the small, medium and large ratings shown for people, as for bots); and a
        // game at a board its creator set, which counts for the game alone
        GameRecord atSmall = Record(
            "g",
            new HumanSeat("ada", Ada),
            new BotSeat(FirstChoiceBot.BotId),
            new HumanSeat("bea", Bea),
            new BotSeat("gone")
        );
        GameRecord atCustom = Record(
            "custom",
            new HumanSeat("ada", Ada),
            new BotSeat("gone"),
            new HumanSeat("bea", Bea),
            new BotSeat("gone")
        );
        await this._games.Add(atSmall with { RulesetId = "g-small" }, this._cancellation);
        await this._games.Add(atCustom with { RulesetId = "g-custom" }, this._cancellation);
        GameState won = EndedRules.State([Black]);
        StandingService service = new(
            new RulesetCatalog(
                [
                    new EndedRules(won, "g-small") { GameId = "g" },
                    new EndedRules(won, "g-large") { GameId = "g" },
                    new EndedRules(won, "g-custom") { GameId = "g", SizableBoard = new BoardSize(8, 8, 2, 2) },
                ]
            ),
            new BotCatalog(
                [new FirstChoiceBot()],
                ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty.Add(
                    "g-small",
                    ImmutableDictionary<string, int>.Empty.Add(FirstChoiceBot.BotId, 1700)
                )
            ),
            this._games,
            this._players,
            TimeProvider.System
        );

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert - Ada won twice at the game, once at the small size, never at the custom board; the bot lost at the
        // small size, where it is rated 1700
        ImmutableDictionary<PlayerId, Standing> game = await this._players.Standings("g", [Ada], this._cancellation);
        ImmutableDictionary<PlayerId, Standing> small =
            await this._players.Standings("g-small", [Ada], this._cancellation);
        ImmutableDictionary<PlayerId, Standing> custom =
            await this._players.Standings("g-custom", [Ada], this._cancellation);
        BotLeader bot = (await service.BotLeaders("g-small", this._cancellation)).Single();
        Assert.Equal((2, 1, 0, 1, 1700.0), (game[Ada].Won, small[Ada].Won, custom.Count, bot.Standing.Lost, bot.Elo));
    }

    [Theory]
    [InlineData(1700, 0, 0)]
    [InlineData(1600, 100, 5)]
    public async Task RateFinished_WhenBotsAloneFinishAGame_DriftsTheRatedBotByHowItsResultDiffersFromItsRating(
        int driftFrom,
        double drifted,
        int games
    )
    {
        // Arrange - the first-choice bot, rated 1700, at Black and the third seat, beats an unrated bot, taken as
        // 1500; it drifted before, from 1700 or from 1600, a rating it no longer has
        await this._players.KeepBots(
            [
                new BotStanding(FirstChoiceBot.BotId, EndedRules.RulesetId)
                {
                    Drift = drifted,
                    DriftGames = games,
                    DriftFrom = driftFrom,
                },
            ],
            this._cancellation
        );
        await this._games.Add(
            Record(
                "g",
                new BotSeat(FirstChoiceBot.BotId),
                new BotSeat("gone"),
                new BotSeat(FirstChoiceBot.BotId),
                new BotSeat("gone")
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), 1700);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert - from 1700 as it was; from nothing, if its rating has changed since
        double before = driftFrom == 1700 ? drifted : 0;
        double expected = 1 / (1 + Math.Pow(10, (1500 - (1700 + before)) / 400));
        BotStanding standing = (
            await this._players.BotStandings(EndedRules.RulesetId, [FirstChoiceBot.BotId], this._cancellation)
        )[FirstChoiceBot.BotId];
        Assert.Equal(
            ((driftFrom == 1700 ? games : 0) + 1, 1700),
            (standing.DriftGames, standing.DriftFrom)
        );
        Assert.Equal(before + (StandingService.K * (1 - expected)), standing.Drift, 9);
    }

    [Fact]
    public async Task RateFinished_WhenSomeoneNotTrustedPlaysTheBot_LeavesItsDriftAsItWas()
    {
        // Arrange - Ada, never signed in four times, and an unrated bot beat the first-choice bot, rated 1700
        await this._games.Add(
            Record(
                "g",
                new HumanSeat("ada", Ada),
                new BotSeat(FirstChoiceBot.BotId),
                new BotSeat("gone"),
                new BotSeat(FirstChoiceBot.BotId)
            ),
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), 1700);

        // Act
        _ = await service.RateFinished(this._cancellation);

        // Assert
        BotStanding standing = (
            await this._players.BotStandings(EndedRules.RulesetId, [FirstChoiceBot.BotId], this._cancellation)
        )[FirstChoiceBot.BotId];
        Assert.Equal((2, 0.0, 0), (standing.Lost, standing.Drift, standing.DriftGames));
    }

    [Theory]
    [InlineData(201, 30, 1700, true)]
    [InlineData(-201, 30, 1700, true)]
    [InlineData(200, 30, 1700, false)]
    [InlineData(250, 29, 1700, false)]
    [InlineData(250, 30, 1600, false)]
    public async Task Drifted_WhenABotsPlayHasDriftedFromItsRating_NamesItOnlyIfFarEnoughInEnoughGames(
        double drift,
        int games,
        int driftFrom,
        bool isDrifted
    )
    {
        // Arrange - the first-choice bot, rated 1700, its play drifted from 1700, or from 1600, a rating it no longer
        // has (Proposed, 2026-12-10: unconfirmed once more than 200 either way, in 30 games or more)
        await this._players.KeepBots(
            [
                new BotStanding(FirstChoiceBot.BotId, EndedRules.RulesetId)
                {
                    Drift = drift,
                    DriftGames = games,
                    DriftFrom = driftFrom,
                },
            ],
            this._cancellation
        );
        StandingService service = this.Service(new EndedRules(EndedRules.State([Black])), 1700);

        // Act
        ImmutableDictionary<string, ImmutableHashSet<string>> drifted = await service.Drifted(this._cancellation);

        // Assert
        Assert.Equal(
            isDrifted ? $"{EndedRules.RulesetId}: {FirstChoiceBot.BotId}" : string.Empty,
            string.Join("; ", drifted.Select(ruleset => $"{ruleset.Key}: {string.Join(",", ruleset.Value)}"))
        );
    }

    private static GameRecord Record(string id, params SeatController[] seats) =>
        new(new GameId(id), EndedRules.RulesetId, [.. seats], [], 1)
        {
            IsOver = true,
            LastChanged = DateTimeOffset.UnixEpoch,
        };

    /// <summary>A game not over, untouched since long ago.</summary>
    /// <summary>A game not over, summarized as Black to decide, as every game saved since summaries were is.</summary>
    private static GameRecord Waiting(string id, params SeatController[] seats) =>
        Record(id, seats) with { IsOver = null, Deciding = Black };

    /// <summary>The service, the first-choice bot rated <paramref name="botRating"/> at the rules, if at all.</summary>
    private StandingService Service(EndedRules rules, int? botRating) => this.Service([rules], botRating);

    private StandingService Service(ImmutableList<EndedRules> rules, int? botRating) =>
        new(
            new RulesetCatalog([.. rules]),
            new BotCatalog(
                [new FirstChoiceBot()],
                botRating is { } rating
                    ? ImmutableDictionary<string, ImmutableDictionary<string, int>>.Empty.Add(
                        EndedRules.RulesetId,
                        ImmutableDictionary<string, int>.Empty.Add(FirstChoiceBot.BotId, rating)
                    )
                    : []
            ),
            this._games,
            this._players,
            TimeProvider.System
        );
}

/// <summary>
/// Rules of a game of four seats, 0 and 2 against 1 and 3, that is over before it begins: replayed, every game of
/// them is <paramref name="ended"/> (or, despite the name, not over, if it has no outcome); <see cref="RulesetId"/>,
/// unless <paramref name="id"/> says otherwise.
/// </summary>
internal sealed class EndedRules(GameState ended, string id = EndedRules.RulesetId) : IRulesApplying
{
    public const string RulesetId = "ended";

    private readonly GameState _ended = ended;

    public string Id { get; } = id;

    /// <summary>The game it is a size of: its own, unless set.</summary>
    public string GameId { get; init; } = id;

    public string Name => "Ended";

    /// <summary>The board its creator may set to another size: none, unless set.</summary>
    public BoardSize? SizableBoard { get; init; }

    public ICellNavigating Topology => throw new NotSupportedException();

    public ImmutableDictionary<SeatId, CellId> Thrones => throw new NotSupportedException();

    /// <summary>The game over, won by <paramref name="winners"/>; drawn, if by none.</summary>
    public static GameState State(ImmutableList<SeatId> winners) =>
        new(
            Position.Empty,
            [.. Enumerable.Range(0, 4).Select(seat => new Seat(new SeatId(seat), new Direction(0, 1)))],
            TeamGraph.FromTeams([[new SeatId(0), new SeatId(2)], [new SeatId(1), new SeatId(3)]]),
            null,
            1,
            [],
            []
        )
        {
            Outcome = new GameOutcome(winners, "test", "It ended."),
        };

    public GameState CreateInitialState() => this._ended;

    public ImmutableList<GameAction> LegalActions([Required] GameState state) => [];

    public Transition Apply([Required] GameState state, [Required] GameAction action) =>
        throw new NotSupportedException();

    public bool MayOffer([Required] GameState state) => throw new NotSupportedException();

    public bool MayGoBack([Required] GameState state, [Required] Prisoner prisoner) =>
        throw new NotSupportedException();

    public bool MayProposeEnd([Required] GameState state, SeatId seat) => throw new NotSupportedException();

    public bool MayRejoin([Required] GameState state, SeatId seat) => throw new NotSupportedException();

    public bool MayVoteAway([Required] GameState state, SeatId voter, SeatId absent) =>
        throw new NotSupportedException();

    public DecisionTimer? TimerOf([Required] GameState state) => null;

    public GameAction Parse([Required] ActionDescriptor descriptor) => throw new NotSupportedException();

    public string NameOf(PieceKindId kind) => throw new NotSupportedException();

    public string NameOf(SeatId seat) => throw new NotSupportedException();

    public int WorthOf(PieceKindId kind) => throw new NotSupportedException();

    public int RansomPointsOf([Required] GameState state, [Required] RansomOffer offer) =>
        throw new NotSupportedException();

    public ImmutableList<Attack> AttacksOf([Required] GameState state, SeatId seat) =>
        throw new NotSupportedException();

    public bool IsLeader(PieceKindId kind) => throw new NotSupportedException();

    public bool IsHeavy(PieceKindId kind) => throw new NotSupportedException();

    public string NameOfDie(int value) => throw new NotSupportedException();

    public bool MayUseDie([Required] GameState state, int value) => throw new NotSupportedException();
}
