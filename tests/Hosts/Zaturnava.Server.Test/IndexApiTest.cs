using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Net.NowhereAtAll.Zaturnava.Application.Bots;
using Net.NowhereAtAll.Zaturnava.Application.Ports;

namespace Net.NowhereAtAll.Zaturnava.Server.Test;

/// <summary>What someone finds at the server's own address, and the API described as OpenAPI.</summary>
public sealed class IndexApiTest(ZaturnavaServer server) : IClassFixture<ZaturnavaServer>
{
    private readonly HttpClient _client = server.CreateClient();
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/")]
    [InlineData("/api")]
    public async Task Get_WhenAtTheServersAddressOrApi_SaysWhatItIsAndWhereToGo(string path)
    {
        // Arrange - nothing beyond the server

        // Act
        string body = await this._client.GetStringAsync(new Uri(path, UriKind.Relative), this._cancellation);

        // Assert
        JsonElement index = JsonElement.Parse(body);
        Assert.Equal(
            ("Zaturnava", "api/catalog", "openapi/v1.json"),
            (
                index.GetProperty("name").GetString(),
                index.GetProperty("catalog").GetString(),
                index.GetProperty("openApi").GetString()
            )
        );
    }

    [Fact]
    public async Task Get_WhenAskedForPrivacy_SendsThemToThePrivacyStatement()
    {
        // Arrange - the address the index points to, followed by hand
        string body = await this._client.GetStringAsync(new Uri("/api", UriKind.Relative), this._cancellation);
        string privacy = JsonElement.Parse(body).GetProperty("privacy").GetString()!;
        using HttpClient client = server.CreateClient(new() { AllowAutoRedirect = false });

        // Act
        using HttpResponseMessage response =
            await client.GetAsync(new Uri("/" + privacy, UriKind.Relative), this._cancellation);

        // Assert
        Assert.Equal(
            (HttpStatusCode.Redirect, "https://github.com/nilvon9wo/Zaturnava/blob/main/docs/privacy.md"),
            (response.StatusCode, response.Headers.Location?.ToString())
        );
    }

    [Fact]
    public async Task Get_WhenAskedForTheOpenApiDocument_DescribesTheRoutes()
    {
        // Arrange - nothing beyond the server

        // Act
        string body = await this._client.GetStringAsync(
            new Uri("/openapi/v1.json", UriKind.Relative),
            this._cancellation
        );

        // Assert
        JsonElement paths = JsonElement.Parse(body).GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/catalog", out _), body);
    }

    [Fact]
    public async Task Get_WhenAskedForTheStatus_SaysWhenTheProcessStartedAndWhatItHasUsed()
    {
        // Arrange - nothing beyond the server, whose process is the test's

        // Act
        string body = await this._client.GetStringAsync(new Uri("/api/status", UriKind.Relative), this._cancellation);

        // Assert - started before now; some CPU used; the peak never below the memory now
        JsonElement status = JsonElement.Parse(body);
        Assert.Equal(
            (true, true, true),
            (
                status.GetProperty("started").GetDateTimeOffset() < status.GetProperty("at").GetDateTimeOffset(),
                status.GetProperty("cpuSeconds").GetDouble() > 0,
                status.GetProperty("peakWorkingSet").GetInt64() >= status.GetProperty("workingSet").GetInt64()
            )
        );
    }

    [Fact]
    public async Task Get_WhenAskedForTheBotMatchups_GivesEachPairingKeptAndHowItWent()
    {
        // Arrange - a pairing kept at a ruleset of this test's own, the store shared with the fixture's other tests
        IBotMatchupPersisting store = server.Services.GetRequiredService<IBotMatchupPersisting>();
        await store.Add(
            new BotMatchup("matchup-test-ruleset", "argus", "sage") { Won = 3, Lost = 5, Drawn = 1 },
            this._cancellation
        );

        // Act
        string body = await this._client.GetStringAsync(
            new Uri("/api/bot-matchups", UriKind.Relative),
            this._cancellation
        );

        // Assert
        JsonElement kept = JsonElement.Parse(body).EnumerateArray()
            .Single(each => each.GetProperty("ruleset").GetString() == "matchup-test-ruleset");
        Assert.Equal(
            ("argus", "sage", 3, 5, 1),
            (
                kept.GetProperty("first").GetString(),
                kept.GetProperty("second").GetString(),
                kept.GetProperty("won").GetInt32(),
                kept.GetProperty("lost").GetInt32(),
                kept.GetProperty("drawn").GetInt32()
            )
        );
    }

    [Fact]
    public async Task Get_WhenAskedForTheReference_ServesAPageToBrowseTheApi()
    {
        // Arrange - the page the index points to
        string body = await this._client.GetStringAsync(new Uri("/api", UriKind.Relative), this._cancellation);
        string reference = JsonElement.Parse(body).GetProperty("reference").GetString()!;

        // Act
        using HttpResponseMessage response = await this._client.GetAsync(
            new Uri("/" + reference, UriKind.Relative),
            this._cancellation
        );

        // Assert
        Assert.Equal(
            (HttpStatusCode.OK, "text/html"),
            (response.StatusCode, response.Content.Headers.ContentType?.MediaType)
        );
    }
}
