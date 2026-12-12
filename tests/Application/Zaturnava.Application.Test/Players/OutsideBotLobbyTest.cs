using System.Collections.Immutable;
using Net.NowhereAtAll.Zaturnava.Application.Games;
using Net.NowhereAtAll.Zaturnava.Application.Players;
using Net.NowhereAtAll.Zaturnava.Application.Test.Fakes;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Application.Test.Players;

/// <summary>
/// Outside bots waiting for invitations by long polls, and the limits that keep many bots from wearing the server out
/// (the user, 2026-12-12).
/// </summary>
public sealed class OutsideBotLobbyTest
{
    private static readonly PlayerId Deep = new("deep");
    private static readonly Invitation Seat = new(new GameId("g"), new SeatId(1), "tiny");

    private readonly SteppedTime _time = new();
    private readonly OutsideBotLobby _lobby;
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    public OutsideBotLobbyTest() => this._lobby = new OutsideBotLobby(this._time);

    [Fact]
    public async Task Wait_WhenInvitedWhileWaiting_AnswersAtOnceAndTheBotIsAvailable()
    {
        // Arrange
        Task<ImmutableList<Invitation>?> waiting =
            this._lobby.Wait(Deep, OutsideBotLobby.LongestWait, this._cancellation);
        bool wasAvailable = this._lobby.IsAvailable(Deep);

        // Act
        this._lobby.Invite(Deep, Seat);

        // Assert
        ImmutableList<Invitation>? invitations = await waiting.WaitAsync(TimeSpan.FromSeconds(10), this._cancellation);
        Assert.Equal((true, Seat), (wasAvailable, invitations?.Single()));
    }

    [Fact]
    public async Task Wait_WhenTheBotWaitsAlready_IsRefusedAndCountedAgainstIt()
    {
        // Arrange
        Task<ImmutableList<Invitation>?> waiting =
            this._lobby.Wait(Deep, OutsideBotLobby.LongestWait, this._cancellation);

        // Act
        ImmutableList<Invitation>? again = await this._lobby.Wait(Deep, TimeSpan.Zero, this._cancellation);

        // Assert
        this._lobby.Invite(Deep, Seat);
        _ = await waiting.WaitAsync(TimeSpan.FromSeconds(10), this._cancellation);
        Assert.Equal((true, 1), (again is null, this._lobby.RefusalsOf(Deep)));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(10, false)]
    public async Task Wait_WhenAskedAgainWithoutWaiting_IsRefusedSoonerThanTheShortestGap(int seconds, bool isRefused)
    {
        // Arrange
        _ = await this._lobby.Wait(Deep, TimeSpan.Zero, this._cancellation);
        this._time.Pass(TimeSpan.FromSeconds(seconds));

        // Act
        ImmutableList<Invitation>? again = await this._lobby.Wait(Deep, TimeSpan.Zero, this._cancellation);

        // Assert
        Assert.Equal(isRefused, again is null);
    }

    [Fact]
    public async Task Wait_WhenInvitedAlready_AnswersAtOnceHoweverSoonItAsksAgain()
    {
        // Arrange
        _ = await this._lobby.Wait(Deep, TimeSpan.Zero, this._cancellation);
        this._lobby.Invite(Deep, Seat);

        // Act
        ImmutableList<Invitation>? again = await this._lobby.Wait(Deep, TimeSpan.Zero, this._cancellation);

        // Assert
        Assert.Equal<Invitation?>(Seat, again?.Single());
    }

    [Fact]
    public async Task Wait_WhenTooManyWaitAlready_IsRefused()
    {
        // Arrange
        ImmutableList<Task<ImmutableList<Invitation>?>> waiting =
        [
            .. Enumerable.Range(0, OutsideBotLobby.MostWaiting)
                .Select(bot =>
                    this._lobby.Wait(new PlayerId($"bot{bot}"), OutsideBotLobby.LongestWait, this._cancellation)
                ),
        ];

        // Act
        ImmutableList<Invitation>? refused =
            await this._lobby.Wait(Deep, OutsideBotLobby.LongestWait, this._cancellation);

        // Assert
        foreach (int bot in Enumerable.Range(0, OutsideBotLobby.MostWaiting))
        {
            this._lobby.Invite(new PlayerId($"bot{bot}"), Seat);
        }

        _ = await Task.WhenAll(waiting).WaitAsync(TimeSpan.FromSeconds(10), this._cancellation);
        Assert.Null(refused);
    }

    [Fact]
    public async Task Withdraw_WhenTheSeatIsTaken_ListsItNoMore()
    {
        // Arrange
        this._lobby.Invite(Deep, Seat);
        this._lobby.Withdraw(Seat.Game, Seat.Seat);

        // Act
        ImmutableList<Invitation>? invitations = await this._lobby.Wait(Deep, TimeSpan.Zero, this._cancellation);

        // Assert
        Assert.Equal(0, invitations?.Count);
    }

    [Fact]
    public void RefusalsOf_WhenTheBotNeverAsked_IsNone()
    {
        // Arrange - nothing beyond the lobby

        // Act
        int refusals = this._lobby.RefusalsOf(Deep);

        // Assert
        Assert.Equal(0, refusals);
    }

    [Fact]
    public async Task Wait_WhenTheWaitIsNegative_AnswersAtOnceAsWithoutWaiting()
    {
        // Arrange - nothing beyond the lobby

        // Act
        ImmutableList<Invitation>? invitations =
            await this._lobby.Wait(Deep, TimeSpan.FromSeconds(-5), this._cancellation);

        // Assert
        Assert.Equal(0, invitations?.Count);
    }

    [Fact]
    public async Task Wait_WhenItWaitsAgainAfterAnInvitationWithdrawn_WaitsForTheNext()
    {
        // Arrange - invited while waiting, then the seat taken by another
        Task<ImmutableList<Invitation>?> first =
            this._lobby.Wait(Deep, OutsideBotLobby.LongestWait, this._cancellation);
        this._lobby.Invite(Deep, Seat);
        _ = await first.WaitAsync(TimeSpan.FromSeconds(10), this._cancellation);
        this._lobby.Withdraw(Seat.Game, Seat.Seat);
        Task<ImmutableList<Invitation>?> again =
            this._lobby.Wait(Deep, OutsideBotLobby.LongestWait, this._cancellation);
        bool wasAnswered = again.IsCompleted;

        // Act
        this._lobby.Invite(Deep, Seat);

        // Assert
        ImmutableList<Invitation>? invitations = await again.WaitAsync(TimeSpan.FromSeconds(10), this._cancellation);
        Assert.Equal((false, Seat), (wasAnswered, invitations?.Single()));
    }

    [Fact]
    public async Task IsAvailable_WhenAMinuteHasPassedSinceItWasAnswered_IsNot()
    {
        // Arrange
        _ = await this._lobby.Wait(Deep, TimeSpan.Zero, this._cancellation);
        bool before = this._lobby.IsAvailable(Deep);

        // Act
        this._time.Pass(OutsideBotLobby.AvailableFor + TimeSpan.FromSeconds(1));

        // Assert
        Assert.Equal((true, false, 0), (before, this._lobby.IsAvailable(Deep), this._lobby.Available.Count));
    }
}
