using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KillTheBrainrot.LevelEditor.Models;

public sealed class PlayerConfigFile
{
    public int LifePoints { get; set; } = 5;

    public int Lives { get; set; } = 5;

    public string LogLevel { get; set; } = "Info";

    public bool DisableLog { get; set; } = false;

    public PlayerTuningConfig Tuning { get; set; } = new();

    public List<PlayerGunConfig> Guns { get; set; } = new();

    public List<PlayerLevelProgress> Levels { get; set; } = new();

    // Preserve any fields we don't explicitly model.
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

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

public sealed class PlayerLevelProgress
{
    public int LevelOrder { get; set; }

    // NOTE: These names intentionally match the existing JSON naming/spelling.
    public bool LevelAvaiable { get; set; }

    public bool LevelCurrent { get; set; }
}

public sealed class PlayerTuningConfig
{
    // Movement
    public float WalkMaxSpeed { get; set; } = 180f;
    public float RunMaxSpeed { get; set; } = 280f;
    public float Acceleration { get; set; } = 1800f;
    public float Friction { get; set; } = 2200f;
    public float JumpStrength { get; set; } = 420f;
    public float Gravity { get; set; } = 980f;

    // Combat
    public float DefaultFireIntervalSeconds { get; set; } = 0.2f;
    public float FireBufferWindowSeconds { get; set; } = 0.12f;
    public float FireIntervalClampMinSeconds { get; set; } = 0.05f;
    public float FireIntervalClampMaxSeconds { get; set; } = 2.0f;
    public float FireIntervalInvalidThresholdSeconds { get; set; } = 0.01f;

    // Powerups
    public float RapidFireDurationSeconds { get; set; } = 5f;
    public float RapidFireIntervalMultiplier { get; set; } = 0.5f;
    public int HealthPowerUpHealAmount { get; set; } = 2;
    public int ScoreBoostAmount { get; set; } = 500;

    // Health + feedback
    public int MaxHealth { get; set; } = 5;
    public float DamageFlashSeconds { get; set; } = 0.12f;
    public float KnockbackImpulse { get; set; } = 220f;
    public float KnockbackDurationSeconds { get; set; } = 0.2f;
    public float KnockbackEaseToControlSpeed { get; set; } = 8f;

    // Misc / presentation
    public float DefaultGroundLevel { get; set; } = 680f;
    public float RenderScale { get; set; } = 4f;
    public float IdleSpeedThreshold { get; set; } = 5f;

    // Input thresholds
    public float MovementInputDeadzone { get; set; } = 0.01f;

    // World bounds / clamp
    public float WorldBoundsClampEpsilon { get; set; } = 0.001f;

    // Equipment (in player-frame pixel coordinates)
    public int GunAnchorX { get; set; } = 12;
    public int GunAnchorY { get; set; } = 10;
    public int GunNominalWidth { get; set; } = 9;
    public int GunNominalHeight { get; set; } = 3;
    public float GunMuzzleYOffsetFactor { get; set; } = 0.5f;

    // Animation tuning
    public int IdleFrameCount { get; set; } = 4;
    public int LocomotionFrameCount { get; set; } = 6;
    public int JumpFrameCount { get; set; } = 6;
    public int ShootFrameCount { get; set; } = 4;
    public int DeathFrameCount { get; set; } = 6;

    public float IdleFps { get; set; } = 8f;
    public float WalkFps { get; set; } = 8f;
    public float RunFps { get; set; } = 12f;
    public float JumpFps { get; set; } = 10f;
    public float ShootFps { get; set; } = 12f;
    public float DeathFps { get; set; } = 10f;

    // State timings
    public float DeathTimerSecondsWithSheetClips { get; set; } = 0.7f;
    public float DeathTimerSecondsWithoutSheetClips { get; set; } = 0.1f;

    // Sprite sheet layout
    public int SheetColumns { get; set; } = 6;
    public int SheetRows { get; set; } = 5;
    public int SheetMinRows { get; set; } = 4;
    public int SheetHasJumpRowMinRows { get; set; } = 5;

    public int SheetIdleRow { get; set; } = 0;
    public int SheetLocomotionRow { get; set; } = 1;

    public int SheetJumpRowWhenPresent { get; set; } = 2;
    public int SheetShootRowWhenJumpPresent { get; set; } = 3;
    public int SheetDeathRowWhenJumpPresent { get; set; } = 4;

    public int SheetJumpRowWhenAbsent { get; set; } = 1;
    public int SheetShootRowWhenJumpAbsent { get; set; } = 2;
    public int SheetDeathRowWhenJumpAbsent { get; set; } = 3;
}
