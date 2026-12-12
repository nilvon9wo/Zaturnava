namespace HttpApiSampleBot;

/// <summary>
/// The bot as an outside bot (--wait): it asks the server, every few seconds, for the seats it is invited to, which
/// also tells the server it is there to be invited; claims each with its own token; and plays it, several games at
/// once if invited to several, until stopped. A seat not claimed within a minute goes to one of the server's bots.
/// </summary>
internal static class Invited
{
    /// <summary>How often to ask for invitations: well within the minute the server waits for an answer.</summary>
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(5);

    /// <summary>Waits for invitations and plays each, until <paramref name="cancellationToken"/> stops it.</summary>
    public static async Task Play(GameApi api, TimeSpan pause, CancellationToken cancellationToken)
    {
        string botToken = Environment.GetEnvironmentVariable("ZATURNAVA_BOT_TOKEN")
            ?? throw new ArgumentException(
                "Set ZATURNAVA_BOT_TOKEN to the bot's token: register it under \"Your outside bots\" on your profile."
            );
        Console.WriteLine("Waiting for invitations: stop with Ctrl+C.");
        HashSet<(string, int)> taken = [];
        List<Task> games = [];
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                foreach (Invitation invitation in await api.Invitations(botToken, cancellationToken))
                {
                    if (taken.Add((invitation.GameId, invitation.Seat)))
                    {
                        games.Add(PlayOne(api, invitation, botToken, pause, cancellationToken));
                    }
                }

                await Task.Delay(Every, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (HttpRequestException failed)
            {
                Console.WriteLine($"The server could not be reached ({failed.Message}); trying again.");
            }
        }

        await Task.WhenAll(games);
    }

    /// <summary>Claims the seat and plays it to the end; says so, if the seat has gone to another meanwhile.</summary>
    private static async Task PlayOne(
        GameApi api,
        Invitation invitation,
        string botToken,
        TimeSpan pause,
        CancellationToken cancellationToken
    )
    {
        (string gameId, int seat) = (invitation.GameId, invitation.Seat);
        try
        {
            string seatToken = SeatKeeper.Kept(gameId, seat)
                ?? await api.Claim(gameId, seat, new ClaimSeat(null, true), botToken, cancellationToken);
            SeatKeeper.Keep(gameId, seat, seatToken);
            Console.WriteLine($"Invited to game {gameId} ({invitation.RulesetId}), seat {seat}: playing.");
            Player player = new(api, new Greedy(new Random()), pause, Console.Out);
            Outcome outcome = await player.Play(gameId, seat, seatToken, cancellationToken);
            SeatKeeper.Forget(gameId, seat);
            Console.WriteLine($"Game {gameId}: {outcome.Text}");
        }
        catch (RefusedException refused)
        {
            Console.WriteLine($"Game {gameId}: {refused.Message}");
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine(
                $"Game {gameId}: stopped; to play on, run again with --join {gameId} and its seat, by name."
            );
        }
    }
}
