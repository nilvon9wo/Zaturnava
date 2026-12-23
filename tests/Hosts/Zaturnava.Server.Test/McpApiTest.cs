using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Net.NowhereAtAll.Zaturnava.Client;
using Net.NowhereAtAll.Zaturnava.Contracts;

namespace Net.NowhereAtAll.Zaturnava.Server.Test;

/// <summary>The MCP server hosted at <c>mcp</c>, as an AI's client reaches it over HTTP.</summary>
public sealed class McpApiTest(ZaturnavaServer server) : IClassFixture<ZaturnavaServer>
{
    private readonly ZaturnavaServer _server = server;
    private readonly CancellationToken _cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ListTools_WhenConnected_OffersTheGameTools()
    {
        // Arrange
        await using McpClient client = await this.Connected();

        // Act
        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: this._cancellation);

        // Assert
        Assert.Contains("submit_action", tools.Select(tool => tool.Name));
    }

    [Fact]
    public async Task ListTools_WhenConnected_DescribesEveryArgument()
    {
        // Arrange
        await using McpClient client = await this.Connected();

        // Act
        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: this._cancellation);

        // Assert - every argument has a useful description
        foreach (McpClientTool tool in tools)
        {
            JsonElement properties = tool.JsonSchema.GetProperty("properties");

            foreach (JsonProperty property in properties.EnumerateObject())
            {
                Assert.True(
                    property.Value.TryGetProperty("description", out JsonElement description)
                        && !string.IsNullOrWhiteSpace(description.GetString()),
                    $"{tool.Name}.{property.Name} must have a non-empty description."
                );
            }
        }
    }

    [Fact]
    public async Task CallTool_WhenAskedForTheCatalog_AnswersWithThisServersCatalog()
    {
        // Arrange
        await using McpClient client = await this.Connected();

        // Act
        CallToolResult result = await client.CallToolAsync("catalog", cancellationToken: this._cancellation);

        // Assert
        string text = string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));
        Assert.Equal(
            (false, ZaturnavaServer.Chaturaji2027),
            (
                result.IsError == true,
                JsonElement.Parse(text).GetProperty("rulesets")[0].GetProperty("id").GetString()
            )
        );
    }

    [Fact]
    public async Task CallTool_WhenAnActionChosenInAnOlderVersionIsRefused_SaysItIsStaleAndWhatItMayDoNow()
    {
        // Arrange - issue 769: an AI told its view is out of date, and what it may do now, in the tool's error
        HttpGameClient games = this._server.GameClient();
        GameCreatedDto created = await games.Create(
            new CreateGameRequest(ZaturnavaServer.Chaturaji2027, ZaturnavaServer.OneOpenSeat),
            this._cancellation
        );
        SeatClaimedDto claimed = await games.Claim(created.GameId, 0, null, null, this._cancellation);
        GameViewDto view = await games.Get(created.GameId, this._cancellation);
        await using McpClient client = await this.Connected();
        Dictionary<string, object?> leap = new()
        {
            ["gameId"] = created.GameId,
            ["token"] = claimed.Token,
            ["kind"] = "move",
            ["arguments"] = new Dictionary<string, string> { ["actor"] = "0", ["from"] = "0", ["to"] = "63" },
            ["version"] = view.Version - 1,
        };

        // Act
        CallToolResult result =
            await client.CallToolAsync("submit_action", leap, cancellationToken: this._cancellation);

        // Assert
        string text = string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));
        Assert.Equal(
            (true, true, true),
            (
                result.IsError == true,
                text.Contains("Refused (Illegal, stale)", StringComparison.Ordinal),
                text.Contains($"The game is at version {view.Version} now. You may now: ", StringComparison.Ordinal)
            )
        );
    }

    private Task<McpClient> Connected() =>
        McpClient.CreateAsync(
            new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint = new Uri(this._server.Server.BaseAddress, "mcp"),
                    TransportMode = HttpTransportMode.StreamableHttp,
                },
                this._server.CreateClient(),
                ownsHttpClient: true
            ),
            cancellationToken: this._cancellation
        );
}
