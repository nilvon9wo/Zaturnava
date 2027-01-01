using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Net.NowhereAtAll.Zaturnava.Engine.Boards;
using Net.NowhereAtAll.Zaturnava.Engine.Pieces;
using Net.NowhereAtAll.Zaturnava.Engine.Seats;

namespace Net.NowhereAtAll.Zaturnava.Engine.Rules;

/// <summary>
/// A game's state as JSON, to be saved with the game and read back as it was, so that the host never replays a game
/// to show or play it, only to debug it (the user, 2027-01-01: "Why ... do you need to replay it rather than just have
/// a way to see the current status of the game without replaying it?").
/// </summary>
public static class GameStateJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new IdConverter<SeatId>(id => id.Value, value => new SeatId(value)),
            new IdConverter<PieceId>(id => id.Value, value => new PieceId(value)),
            new IdConverter<CellId>(id => id.Value, value => new CellId(value)),
            new KindConverter(),
            new TeamsConverter(),
        },
    };

    /// <summary>The state as JSON.</summary>
    public static string Write([Required] GameState state) => JsonSerializer.Serialize(state, Options);

    /// <summary>The state the JSON was written from (<see cref="Write"/>).</summary>
    public static GameState Read([Required] string json) =>
        JsonSerializer.Deserialize<GameState>(json, Options)
        ?? throw new JsonException("A game's state was saved as null.");

    /// <summary>A number's id, as the number, a dictionary's key too.</summary>
    private sealed class IdConverter<TId>(Func<TId, int> valueOf, Func<int, TId> idOf) : JsonConverter<TId>
    {
        public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            idOf(reader.GetInt32());

        public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(valueOf(value));

        public override TId ReadAsPropertyName(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options
        ) =>
            idOf(int.Parse(reader.GetString()!, CultureInfo.InvariantCulture));

        public override void WriteAsPropertyName(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
            writer.WritePropertyName(valueOf(value).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>A kind of piece, as its name.</summary>
    private sealed class KindConverter : JsonConverter<PieceKindId>
    {
        public override PieceKindId Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options
        ) =>
            new(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, PieceKindId value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }

    /// <summary>The teams, as the team of each seat.</summary>
    private sealed class TeamsConverter : JsonConverter<TeamGraph>
    {
        public override TeamGraph Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(JsonSerializer.Deserialize<System.Collections.Immutable.ImmutableDictionary<SeatId, int>>(
                ref reader,
                options
            )!);

        public override void Write(Utf8JsonWriter writer, TeamGraph value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value.TeamOfSeat, options);
    }
}
