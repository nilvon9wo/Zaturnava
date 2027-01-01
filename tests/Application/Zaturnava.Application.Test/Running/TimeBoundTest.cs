using System.ComponentModel.DataAnnotations;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Running;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;
using Net.NowhereAtAll.Zaturnava.Engine.Actions;
using Net.NowhereAtAll.Zaturnava.Engine.Decisions;
using Net.NowhereAtAll.Zaturnava.Engine.Rules;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Running;

public sealed class TimeBoundTest
{
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Decide_WhenTheBotAnswersInTime_PlaysItsChoiceAndToldItTheTimeItHad()
    {
        // Arrange - a bot taking the last legal action at once
        DecisionRequest request = Asked();
        Thinking bot = new(TimeSpan.Zero);

        // Act
        GameAction action =
            await new TimeBound(bot, TimeSpan.FromSeconds(7), new GameGate()).Decide(request, this._cancellation);

        // Assert - and the time given it is the decision's own, not left set after
        Assert.Equal((request.LegalActions[^1], TimeSpan.FromSeconds(7)), (action, bot.Given));
        Assert.Null(DecisionTime.Limit);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decide_WhenTheBotThinksPastItsTime_StopsItAndPassesForIt(bool mayPass)
    {
        // Arrange - a bot that would think a minute, given a tenth of a second; passing among its choices, or not
        DecisionRequest asked = Asked();
        GameAction proposing = new ProposeEndAction(asked.Seat, false);
        GameAction passing = new PassAction(asked.Seat);
        DecisionRequest request = asked with { LegalActions = mayPass ? [proposing, passing] : [proposing] };
        Thinking bot = new(TimeSpan.FromMinutes(1));

        // Act
        GameAction action =
            await new TimeBound(bot, TimeSpan.FromMilliseconds(100), new GameGate()).Decide(
                request,
                this._cancellation
            );

        // Assert - a pass, if it may, else the first action it may take; and the bot asked to stop
        Assert.Equal(mayPass ? passing : proposing, action);
        Assert.True(await bot.Stopped.Task.WaitAsync(TimeSpan.FromSeconds(10), this._cancellation));
    }

    [Fact]
    public async Task Decide_WhenTheBotIsLateButAnswersOnceAskedToStop_PlaysItsOwnChoiceNotAPass()
    {
        // Arrange - the user, 2027-01-01: "Only a pass should be a pass". A bot that, asked to stop, plays the best
        // it found so far: the last legal action, not the pass first among them
        DecisionRequest request = Asked();
        Stopping bot = new();

        // Act
        GameAction action =
            await new TimeBound(bot, TimeSpan.FromMilliseconds(100), new GameGate()).Decide(
                request,
                this._cancellation
            );

        // Assert
        Assert.Equal(request.LegalActions[^1], action);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(300, true)]
    public async Task Decide_WhenTheBotIsOfAGame_KeepsItsTimeAndWhetherItWasLate(int thinking, bool isLate)
    {
        // Arrange - the user, 2027-01-01: "the server should keep a record if bots are late to move". A bot of a game,
        // quick or over its tenth of a second, answering once asked to stop
        DecisionRequest request = Asked();
        GameGate gate = new();
        GameId game = new("late");
        TimeBound bound = new(
            thinking == 0 ? new Thinking(TimeSpan.Zero) : new Stopping(),
            TimeSpan.FromMilliseconds(thinking == 0 ? 1000 : 100),
            gate,
            game,
            "slow"
        );

        // Act
        _ = await bound.Decide(request, this._cancellation);

        // Assert - kept, and among those late if it was
        Assert.Equal(isLate, gate.Lateness.Late().Any(late => late.Game == game));
        Assert.Contains(isLate ? "slow: 1 of 1 late" : "HIGH PRIORITY", gate.Lateness.Take(game, isOver: true));
    }

    [Fact]
    public async Task Seize_WhenAsked_AsksTheBotWithTheTimeItHas()
    {
        // Arrange
        DecisionRequest request = Asked();
        Thinking bot = new(TimeSpan.Zero);

        // Act
        GameAction? taken =
            await new TimeBound(bot, TimeSpan.FromSeconds(3), new GameGate()).Seize(request, this._cancellation);

        // Assert
        Assert.Null(taken);
        Assert.Equal(TimeSpan.FromSeconds(3), bot.Given);
    }

    [Fact]
    public async Task Decide_WhenAnotherBotOnTheHostIsThinking_WaitsForItToBeDone()
    {
        // Arrange - MonsterASP, 2026-12-30: bots thinking in many games at once overloaded the shared server. A bot
        // thinking a third of a second, and a second bot asked meanwhile, in another game, on the same host
        DecisionRequest request = Asked();
        GameGate gate = new();
        Thinking first = new(TimeSpan.FromMilliseconds(300));
        Thinking second = new(TimeSpan.Zero);
        Task<GameAction> thinking = new TimeBound(first, TimeSpan.FromSeconds(7), gate).Decide(
            request,
            this._cancellation
        );

        // Act
        Task<GameAction> waiting = new TimeBound(second, TimeSpan.FromSeconds(7), gate).Decide(
            request,
            this._cancellation
        );
        await Task.Delay(TimeSpan.FromMilliseconds(100), this._cancellation);
        bool hadBegun = second.Given is not null;
        _ = await Task.WhenAll(thinking, waiting);

        // Assert - the second began only once the first was done
        Assert.Equal((false, (TimeSpan?)TimeSpan.FromSeconds(7)), (hadBegun, second.Given));
    }

    [Fact]
    public async Task Decide_WhenABotThinksPastItsTimeAndWillNotStop_KeepsTheNextWaitingUntilItDoes()
    {
        // Arrange - the load test, 2026-12-31: a search past its time, heeding no request to stop, went on beside the
        // next bot's. A bot that thinks until let go, given a tenth of a second (and a second more, at most, to answer,
        // then to stop)
        DecisionRequest request = Asked();
        GameGate gate = new();
        Stubborn first = new();
        Thinking second = new(TimeSpan.Zero);
        GameAction played = await new TimeBound(
            first,
            TimeSpan.FromMilliseconds(100),
            gate,
            held: TimeSpan.FromSeconds(1)
        ).Decide(request, this._cancellation);

        // Act
        Task<GameAction> waiting = new TimeBound(second, TimeSpan.FromMinutes(1), gate).Decide(
            request,
            this._cancellation
        );
        await Task.Delay(TimeSpan.FromMilliseconds(300), this._cancellation);
        bool hadBegun = second.Given is not null;
        first.Release.SetResult();
        _ = await waiting;

        // Assert - the first's turn was played for it, and the second began only once the first had stopped
        GameAction fallback = request.LegalActions.FirstOrDefault(action => action is PassAction)
            ?? request.LegalActions[0];
        Assert.Equal((fallback, false, (TimeSpan?)TimeSpan.FromMinutes(1)), (played, hadBegun, second.Given));
    }

    private static DecisionRequest Asked()
    {
        TinyRules rules = new(5);
        GameState state = rules.CreateInitialState();
        return new DecisionRequest(rules, state, new SeatId(0), rules.LegalActions(state));
    }

    /// <summary>A bot that thinks until let go, asked to stop or not, then takes the last legal action.</summary>
    private sealed class Stubborn : IDeciding
    {
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken)
        {
            await this.Release.Task;
            return request.LegalActions[^1];
        }

        public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
            Task.FromResult<GameAction?>(null);
    }

    /// <summary>A bot that thinks until asked to stop, then takes the last legal action.</summary>
    private sealed class Stopping : IDeciding
    {
        public async Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // the best found so far
            }

            return request.LegalActions[^1];
        }

        public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken) =>
            Task.FromResult<GameAction?>(null);
    }

    /// <summary>A bot that thinks so long, unless asked to stop, then takes the last legal action.</summary>
    private sealed class Thinking(TimeSpan thinking) : IDeciding
    {
        public TimeSpan? Given { get; private set; }

        public TaskCompletionSource<bool> Stopped { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<GameAction> Decide([Required] DecisionRequest request, CancellationToken cancellationToken)
        {
            this.Given = DecisionTime.Limit;
            try
            {
                await Task.Delay(thinking, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                _ = this.Stopped.TrySetResult(true);
                throw;
            }

            return request.LegalActions[^1];
        }

        public Task<GameAction?> Seize([Required] DecisionRequest request, CancellationToken cancellationToken)
        {
            this.Given = DecisionTime.Limit;
            return Task.FromResult<GameAction?>(null);
        }
    }
}
