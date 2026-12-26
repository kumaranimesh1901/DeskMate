using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeskMate.Core;

/// <summary>One JSON format for both apps: camelCase names, enums as text, colours as "#RRGGBB".</summary>
public static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        IgnoreReadOnlyProperties = true,
        MaxDepth = 16,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false), new RgbConverter() },
    };

    internal static string CamelCase(string s) => JsonNamingPolicy.CamelCase.ConvertName(s);

    private sealed class RgbConverter : JsonConverter<Rgb>
    {
        public override Rgb Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Rgb.Parse(r.GetString()) ?? throw new JsonException("Not a hex colour");
        public override void Write(Utf8JsonWriter w, Rgb v, JsonSerializerOptions o) => w.WriteStringValue(v.Hex);
    }
}
