using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Common.Player;

public sealed class PlayerGunConfig
{
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Path relative to the Content root (e.g. "Player/Guns/1_1.png").
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// Seconds between shots (e.g. 0.2 = 5 shots/sec).
    /// </summary>
    [JsonConverter(typeof(ForcedFloatJsonConverter))]
    public float FireRate { get; set; } = 0.2f;

    public bool Enabled { get; set; } = true;
}

internal sealed class ForcedFloatJsonConverter : JsonConverter<float>
{
    // Always emits at least one decimal digit, while still being a JSON number (not a string).
    private const string Format = "0.0################";

    public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
            return reader.GetSingle();

        if (reader.TokenType == JsonTokenType.String)
        {
            var s = reader.GetString();
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || float.TryParse(s, out v))
                return v;
        }

        return 0.2f;
    }

    public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            writer.WriteNullValue();
            return;
        }

        var raw = value.ToString(Format, CultureInfo.InvariantCulture);
        writer.WriteRawValue(raw, skipInputValidation: true);
    }
}
