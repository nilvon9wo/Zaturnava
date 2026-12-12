namespace HttpApiSampleBot;

/// <summary>
/// The bot as an outside bot (--wait): it asks the server for the seats it is invited to, the server holding each
/// request open until one comes (a long poll), which also tells the server it is there to be invited; claims each
/// with its own token; and plays it, several games at once if invited to several, until stopped. A seat not claimed
/// within a minute goes to one of the server's bots. Refused as too eager, or unable to reach the server, it waits a
/// little before asking again: be a good guest.
/// </summary>
internal static class Invited
{
    /// <summary>How long to wait before asking again, after a refusal or a failure.</summary>
    private static readonly TimeSpan Backoff = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Waits for invitations to the games it <paramref name="plays"/> (every game, if none) and plays each, until
    /// <paramref name="cancellationToken"/> stops it.
    /// </summary>
    public static async Task Play(
        GameApi api,
        TimeSpan pause,
        IReadOnlyList<string> plays,
        CancellationToken cancellationToken
    )
    {
        string botToken = Environment.GetEnvironmentVariable("ZATURNAVA_BOT_TOKEN")
            ?? throw new ArgumentException(
                "Set ZATURNAVA_BOT_TOKEN to the bot's token: register it under \"Your bots\" on your profile."
            );
        if (!botToken.StartsWith("bot-", StringComparison.Ordinal))
        {
            Console.WriteLine(
                "Warning: a bot token starts with \"bot-\"; this one does not, so the server will refuse it. Copy it "
                + "whole from your profile (a double click leaves out \"bot-\")."
            );
        }

        string asked = plays.Count == 0 ? "any game" : string.Join(", ", plays);
        Console.WriteLine($"Waiting for invitations to {asked}: stop with Ctrl+C.");
        HashSet<(string, int)> taken = [];
        List<Task> games = [];
        string? penalty = null;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                List<Invitation> invitations = await api.Invitations(botToken, plays, cancellationToken);
                if (api.Conduct != penalty)
                {
                    // the server penalizes a bot that disrupts play: see your bots on your profile for why
                    penalty = api.Conduct;
                    Console.WriteLine(
                        penalty is null
                            ? "Back in good standing: invited to games picked at random again."
                            : $"Penalized for misbehaving ({penalty}): left out of games picked at random. "
                                + "See your bots on your profile for why."
                    );
                }

                List<Invitation> fresh = [.. invitations.Where(each => taken.Add((each.GameId, each.Seat)))];
                games.AddRange(fresh.Select(each => PlayOne(api, each, botToken, pause, cancellationToken)));
                if (fresh.Count == 0 && invitations.Count > 0)
                {
                    // seats being claimed are still listed until they are: no need to ask again at once
                    await Task.Delay(pause * 8, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (RefusedException refused) when (refused.Status == System.Net.HttpStatusCode.Unauthorized)
            {
                // asking again will not help: say why plainly (2026-12-12: a token copied without its "bot-" was
                // refused over and over, told only "(: )")
                Console.WriteLine(
                    "The server does not know this bot token. Use it whole, as your profile showed it, starting with "
                    + "\"bot-\"; or ask for a New token under \"Your bots\". Stopping."
                );
                break;
            }
            catch (Exception failed) when (failed is HttpRequestException or RefusedException)
            {
                Console.WriteLine($"Asking for invitations failed ({failed.Message}); trying again shortly.");
                try
                {
                    await Task.Delay(Backoff, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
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
