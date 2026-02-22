using System;

namespace BlipBlopClone.Core.Player;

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

    // Sprite sheet layout
    public int SheetColumns { get; set; } = 6;
    public int SheetRows { get; set; } = 5;
    public int SheetMinRows { get; set; } = 4;

    // When the detected sheet has at least this many rows, we treat it as having a dedicated Jump row.
    public int SheetHasJumpRowMinRows { get; set; } = 5;

    // Row mapping (indices in the sheet)
    public int SheetIdleRow { get; set; } = 0;
    public int SheetLocomotionRow { get; set; } = 1;

    // v5 style (has jump row)
    public int SheetJumpRowWhenPresent { get; set; } = 2;
    public int SheetShootRowWhenJumpPresent { get; set; } = 3;
    public int SheetDeathRowWhenJumpPresent { get; set; } = 4;

    // v4 style (no jump row; jump reuses locomotion)
    public int SheetJumpRowWhenAbsent { get; set; } = 1;
    public int SheetShootRowWhenJumpAbsent { get; set; } = 2;
    public int SheetDeathRowWhenJumpAbsent { get; set; } = 3;

    // State timings
    public float DeathTimerSecondsWithSheetClips { get; set; } = 0.7f;
    public float DeathTimerSecondsWithoutSheetClips { get; set; } = 0.1f;

    public void Sanitize()
    {
        WalkMaxSpeed = SanitizeFinitePositive(WalkMaxSpeed, 180f);
        RunMaxSpeed = SanitizeFinitePositive(RunMaxSpeed, 280f);
        Acceleration = SanitizeFinitePositive(Acceleration, 1800f);
        Friction = SanitizeFinitePositive(Friction, 2200f);
        JumpStrength = SanitizeFinitePositive(JumpStrength, 420f);
        Gravity = SanitizeFinitePositive(Gravity, 980f);

        DefaultFireIntervalSeconds = SanitizeFinitePositive(DefaultFireIntervalSeconds, 0.2f);
        FireBufferWindowSeconds = SanitizeFinitePositive(FireBufferWindowSeconds, 0.12f);
        FireIntervalClampMinSeconds = SanitizeFinitePositive(FireIntervalClampMinSeconds, 0.05f);
        FireIntervalClampMaxSeconds = SanitizeFinitePositive(FireIntervalClampMaxSeconds, 2.0f);
        if (FireIntervalClampMaxSeconds < FireIntervalClampMinSeconds)
        {
            var tmp = FireIntervalClampMaxSeconds;
            FireIntervalClampMaxSeconds = FireIntervalClampMinSeconds;
            FireIntervalClampMinSeconds = tmp;
        }
        FireIntervalInvalidThresholdSeconds = SanitizeFinitePositive(FireIntervalInvalidThresholdSeconds, 0.01f);

        RapidFireDurationSeconds = SanitizeFinitePositive(RapidFireDurationSeconds, 5f);
        RapidFireIntervalMultiplier = SanitizeFinitePositive(RapidFireIntervalMultiplier, 0.5f);
        HealthPowerUpHealAmount = HealthPowerUpHealAmount <= 0 ? 2 : HealthPowerUpHealAmount;
        ScoreBoostAmount = ScoreBoostAmount <= 0 ? 500 : ScoreBoostAmount;

        MaxHealth = MaxHealth <= 0 ? 5 : MaxHealth;
        DamageFlashSeconds = SanitizeFinitePositive(DamageFlashSeconds, 0.12f);
        KnockbackImpulse = SanitizeFinitePositive(KnockbackImpulse, 220f);
        KnockbackDurationSeconds = SanitizeFinitePositive(KnockbackDurationSeconds, 0.2f);
        KnockbackEaseToControlSpeed = SanitizeFinitePositive(KnockbackEaseToControlSpeed, 8f);

        DefaultGroundLevel = SanitizeFinitePositive(DefaultGroundLevel, 680f);
        RenderScale = SanitizeFinitePositive(RenderScale, 4f);
        IdleSpeedThreshold = SanitizeFinitePositive(IdleSpeedThreshold, 5f);

        MovementInputDeadzone = SanitizeFinitePositive(MovementInputDeadzone, 0.01f);
        WorldBoundsClampEpsilon = SanitizeFinitePositive(WorldBoundsClampEpsilon, 0.001f);

        GunAnchorX = SanitizeNonNegativeInt(GunAnchorX, 12);
        GunAnchorY = SanitizeNonNegativeInt(GunAnchorY, 10);
        GunNominalWidth = SanitizePositiveInt(GunNominalWidth, 9);
        GunNominalHeight = SanitizePositiveInt(GunNominalHeight, 3);
        GunMuzzleYOffsetFactor = SanitizeFinitePositive(GunMuzzleYOffsetFactor, 0.5f);

        IdleFrameCount = SanitizePositiveInt(IdleFrameCount, 4);
        LocomotionFrameCount = SanitizePositiveInt(LocomotionFrameCount, 6);
        JumpFrameCount = SanitizePositiveInt(JumpFrameCount, 6);
        ShootFrameCount = SanitizePositiveInt(ShootFrameCount, 4);
        DeathFrameCount = SanitizePositiveInt(DeathFrameCount, 6);

        IdleFps = SanitizeFinitePositive(IdleFps, 8f);
        WalkFps = SanitizeFinitePositive(WalkFps, 8f);
        RunFps = SanitizeFinitePositive(RunFps, 12f);
        JumpFps = SanitizeFinitePositive(JumpFps, 10f);
        ShootFps = SanitizeFinitePositive(ShootFps, 12f);
        DeathFps = SanitizeFinitePositive(DeathFps, 10f);

        DeathTimerSecondsWithSheetClips = SanitizeFinitePositive(DeathTimerSecondsWithSheetClips, 0.7f);
        DeathTimerSecondsWithoutSheetClips = SanitizeFinitePositive(DeathTimerSecondsWithoutSheetClips, 0.1f);

        SheetColumns = SanitizePositiveInt(SheetColumns, 6);
        SheetMinRows = SanitizePositiveInt(SheetMinRows, 4);
        SheetHasJumpRowMinRows = SanitizePositiveInt(SheetHasJumpRowMinRows, 5);
        if (SheetHasJumpRowMinRows < SheetMinRows)
        {
            SheetHasJumpRowMinRows = SheetMinRows;
        }

        SheetIdleRow = SanitizeNonNegativeInt(SheetIdleRow, 0);
        SheetLocomotionRow = SanitizeNonNegativeInt(SheetLocomotionRow, 1);

        SheetJumpRowWhenPresent = SanitizeNonNegativeInt(SheetJumpRowWhenPresent, 2);
        SheetShootRowWhenJumpPresent = SanitizeNonNegativeInt(SheetShootRowWhenJumpPresent, 3);
        SheetDeathRowWhenJumpPresent = SanitizeNonNegativeInt(SheetDeathRowWhenJumpPresent, 4);

        SheetJumpRowWhenAbsent = SanitizeNonNegativeInt(SheetJumpRowWhenAbsent, 1);
        SheetShootRowWhenJumpAbsent = SanitizeNonNegativeInt(SheetShootRowWhenJumpAbsent, 2);
        SheetDeathRowWhenJumpAbsent = SanitizeNonNegativeInt(SheetDeathRowWhenJumpAbsent, 3);

        SheetRows = SanitizePositiveInt(SheetRows, 5);
        var requiredRows = RequiredSheetRows();
        if (SheetRows < requiredRows)
        {
            SheetRows = requiredRows;
        }
    }

    private int RequiredSheetRows()
    {
        var maxRow = 0;
        maxRow = Math.Max(maxRow, SheetIdleRow);
        maxRow = Math.Max(maxRow, SheetLocomotionRow);
        maxRow = Math.Max(maxRow, SheetJumpRowWhenPresent);
        maxRow = Math.Max(maxRow, SheetShootRowWhenJumpPresent);
        maxRow = Math.Max(maxRow, SheetDeathRowWhenJumpPresent);
        maxRow = Math.Max(maxRow, SheetJumpRowWhenAbsent);
        maxRow = Math.Max(maxRow, SheetShootRowWhenJumpAbsent);
        maxRow = Math.Max(maxRow, SheetDeathRowWhenJumpAbsent);

        var required = Math.Max(SheetMinRows, maxRow + 1);
        return required;
    }

    private static float SanitizeFinitePositive(float value, float fallback)
    {
        if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
        {
            return fallback;
        }

        return value;
    }

    private static int SanitizeNonNegativeInt(int value, int fallback)
    {
        return value < 0 ? fallback : value;
    }

    private static int SanitizePositiveInt(int value, int fallback)
    {
        return value <= 0 ? fallback : value;
    }
}
