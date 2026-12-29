using System.Text.Json;
using System.Text.Json.Serialization;
using Sofaside.Core.Games;

namespace Sofaside.Infrastructure;

/// <summary>How Sofaside writes its own values as JSON.</summary>
internal static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        IgnoreReadOnlyProperties = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new StoreIdConverter(), new JsonStringEnumConverter() },
    };

    public static T Read<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException("Expected a value but found null.");

    private sealed class StoreIdConverter : JsonConverter<StoreId>
    {
        public override StoreId Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            new(reader.GetString() ?? "");

        public override void Write(Utf8JsonWriter writer, StoreId value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }
}
