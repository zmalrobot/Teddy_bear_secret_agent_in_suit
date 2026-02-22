using System.Text.Encodings.Web;
using System.Text.Json;
using KillTheBrainrot.LevelEditor.Models;
using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor.Serialization;

public sealed class LevelJsonSerializer
{
    private readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = null
    };

    public LevelModel LoadFromFile(string jsonPath)
    {
        var json = File.ReadAllText(jsonPath);
        var dto = JsonSerializer.Deserialize<LevelFileDto>(json, _options)
            ?? throw new InvalidOperationException($"Failed to parse level JSON: {jsonPath}");

        var model = new LevelModel
        {
            LevelOrder = dto.LevelOrder,
            LevelName = dto.LevelName,
            LevelBackground = dto.LevelBackground,
            LevelMusic = dto.LevelMusic,
        };

        if (dto.Player is not null)
        {
            model.Player = new LevelPlayer
            {
                Position = new Vector2(dto.Player.Position.X, dto.Player.Position.Y),
                Movement = string.IsNullOrWhiteSpace(dto.Player.Movement) ? "Idle" : dto.Player.Movement
            };
        }

        if (dto.Tiles is not null)
        {
            foreach (var e in dto.Tiles)
                model.Tiles.Add(ToTile(e));
        }

        if (dto.Objects is not null)
        {
            foreach (var e in dto.Objects)
                model.Objects.Add(ToObject(e));
        }

        if (dto.Enemies is not null)
        {
            foreach (var e in dto.Enemies)
                model.Enemies.Add(ToEnemy(e));
        }

        return model;
    }

    public void SaveToFile(LevelModel level, string jsonPath)
    {
        var dto = new LevelFileDto
        {
            LevelOrder = level.LevelOrder,
            LevelName = level.LevelName,
            LevelBackground = level.LevelBackground,
            LevelMusic = level.LevelMusic,
            Player = level.Player is null
                ? null
                : new PlayerDto
                {
                    Position = new PositionDto { X = level.Player.Position.X, Y = level.Player.Position.Y },
                    Movement = string.IsNullOrWhiteSpace(level.Player.Movement) ? "Idle" : level.Player.Movement
                },
            Tiles = level.Tiles.Select(ToDto).ToList(),
            Objects = level.Objects.Select(ToDto).ToList(),
            Enemies = level.Enemies.Select(ToDto).ToList(),
        };

        var json = JsonSerializer.Serialize(dto, _options);
        Directory.CreateDirectory(Path.GetDirectoryName(jsonPath) ?? ".");
        File.WriteAllText(jsonPath, json);
    }

    private static PlacedTile ToTile(PlacedEntityDto dto)
    {
        var pos = new Vector2(dto.Position.X, dto.Position.Y);
        var col = new Microsoft.Xna.Framework.Rectangle(dto.Collider.X, dto.Collider.Y, dto.Collider.Width, dto.Collider.Height);
        var interaction = string.IsNullOrWhiteSpace(dto.Interaction) ? "None" : dto.Interaction;
        var weapon = dto.WeaponToUnlock ?? string.Empty;
        var isTrigger = ShouldBeTrigger(interaction, fallback: dto.IsTrigger);
        return new PlacedTile(dto.TexturePath, pos, col, isTrigger, interaction, weapon);
    }

    private static PlacedObject ToObject(PlacedEntityDto dto)
    {
        var pos = new Vector2(dto.Position.X, dto.Position.Y);
        var col = new Microsoft.Xna.Framework.Rectangle(dto.Collider.X, dto.Collider.Y, dto.Collider.Width, dto.Collider.Height);
        var interaction = string.IsNullOrWhiteSpace(dto.Interaction) ? "None" : dto.Interaction;
        var weapon = dto.WeaponToUnlock ?? string.Empty;
        var isTrigger = ShouldBeTrigger(interaction, fallback: dto.IsTrigger);
        return new PlacedObject(dto.TexturePath, pos, col, isTrigger, interaction, weapon);
    }

    private static PlacedEnemy ToEnemy(PlacedEnemyDto dto)
    {
        var pos = new Vector2(dto.Position.X, dto.Position.Y);
        var col = new Microsoft.Xna.Framework.Rectangle(dto.Collider.X, dto.Collider.Y, dto.Collider.Width, dto.Collider.Height);
        var type = string.IsNullOrWhiteSpace(dto.Type) ? "Patrol" : dto.Type;

        // Back-compat: old files won't have these. Keep 0 as "use runtime defaults".
        // But for the editor UX, populate defaults if missing so the inspector shows meaningful values.
        var fireRate = dto.FireRate;
        var health = dto.Health;
        var lives = dto.Lives;

        if (fireRate <= 0f)
            fireRate = GetDefaultEnemyFireRate(type);
        if (health <= 0)
            health = GetDefaultEnemyHealth(type);
        if (lives <= 0)
            lives = 1;

        return new PlacedEnemy(dto.EnemyId, pos, col, dto.Name ?? string.Empty, type, dto.IsBoss, fireRate, health, lives);
    }

    private static PlacedEntityDto ToDto(PlacedEntity e)
    {
        var interaction = string.IsNullOrWhiteSpace(e.Interaction) ? "None" : e.Interaction;
        return new PlacedEntityDto
        {
            TexturePath = e.TexturePath,
            Position = new PositionDto { X = e.Position.X, Y = e.Position.Y },
            Collider = new ColliderDto { X = e.Collider.X, Y = e.Collider.Y, Width = e.Collider.Width, Height = e.Collider.Height },
            // Derive trigger-ness from interaction type so gameplay rules are consistent.
            IsTrigger = ShouldBeTrigger(interaction, fallback: e.IsTrigger),
            Interaction = interaction,
            WeaponToUnlock = string.IsNullOrWhiteSpace(e.WeaponToUnlock) ? null : e.WeaponToUnlock
        };
    }

    private static PlacedEnemyDto ToDto(PlacedEnemy e)
    {
        return new PlacedEnemyDto
        {
            EnemyId = e.EnemyId,
            Name = e.Name ?? string.Empty,
            Type = string.IsNullOrWhiteSpace(e.Type) ? "Patrol" : e.Type,
            IsBoss = e.IsBoss,
            FireRate = e.FireRate,
            Health = e.Health,
            Lives = e.Lives,
            Position = new PositionDto { X = e.Position.X, Y = e.Position.Y },
            Collider = new ColliderDto { X = e.Collider.X, Y = e.Collider.Y, Width = e.Collider.Width, Height = e.Collider.Height },
        };
    }

    private static int GetDefaultEnemyHealth(string type)
    {
        if (string.Equals(type, "Turret", StringComparison.OrdinalIgnoreCase)) return 6;
        if (string.Equals(type, "Charger", StringComparison.OrdinalIgnoreCase)) return 4;
        return 3; // Patrol
    }

    private static float GetDefaultEnemyFireRate(string type)
    {
        // Interpreted as seconds between attacks/shots.
        if (string.Equals(type, "Turret", StringComparison.OrdinalIgnoreCase)) return 1.8f;
        if (string.Equals(type, "Charger", StringComparison.OrdinalIgnoreCase)) return 2.5f;
        return 1.4f; // Patrol
    }

    private static bool ShouldBeTrigger(string interaction, bool fallback)
    {
        // Solid colliders: invisible walls.
        // Everything else is treated as a trigger volume.
        if (string.Equals(interaction, "InvisibleWall", StringComparison.OrdinalIgnoreCase)) return false;

        // None => fallback to preserve old authored intent (back-compat).
        if (string.IsNullOrWhiteSpace(interaction) || string.Equals(interaction, "None", StringComparison.OrdinalIgnoreCase))
            return fallback;

        return true;
    }
}
