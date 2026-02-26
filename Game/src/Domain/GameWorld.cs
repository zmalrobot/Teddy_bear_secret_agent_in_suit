using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core.Animation;
using BlipBlopClone.Core.Timing;
using BlipBlopClone.Domain.Entities;
using BlipBlopClone.Domain.Particles;
using BlipBlopClone.Domain.PowerUps;
using BlipBlopClone.Domain.Systems;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Domain;

/// <summary>
/// Coordinates entities, spawners, particles, and collisions.
/// </summary>
public sealed class GameWorld
{
    private readonly List<Entity> _entities = new();
    private readonly List<Enemy> _enemies = new();
    private readonly List<Bullet> _bullets = new();
    private readonly List<PowerUp> _powerUps = new();
    private readonly List<Rectangle> _staticColliders = new();
    private Rectangle? _worldBounds;
    private readonly CollisionSystem _collisionSystem;
    private readonly AnimationSystem _animationSystem;
    private readonly WaveManager _waveManager;
    private readonly PowerUpSystem _powerUpSystem;
    private readonly ParticleSystem _particleSystem;
    private readonly HitPauseController _hitPause;

    public event Action<int>? ScoreAwarded;
    public event Action<Vector2>? EnemyDefeated;
    public event Action<Vector2>? EnemyDamaged;
    public event Action<Vector2>? PlayerDamaged;
    public event Action<PowerUpType>? PowerUpApplied;

    public event Action<Enemy>? EnemyAdded;

    public GameWorld(
        CollisionSystem collisionSystem,
        AnimationSystem animationSystem,
        WaveManager waveManager,
        PowerUpSystem powerUpSystem,
        ParticleSystem particleSystem,
        HitPauseController hitPause)
    {
        _collisionSystem = collisionSystem;
        _animationSystem = animationSystem;
        _waveManager = waveManager;
        _powerUpSystem = powerUpSystem;
        _particleSystem = particleSystem;
        _hitPause = hitPause;
    }

    public Player Player { get; private set; } = null!;
    public WaveManager WaveManager => _waveManager;
    public HitPauseController HitPause => _hitPause;

    public IReadOnlyList<Enemy> Enemies => _enemies;

    public int BulletCount => _bullets.Count;

    public void SetWorldBounds(Rectangle? worldBounds)
    {
        _worldBounds = worldBounds;

        StructuredLog.Info("Gameplay", nameof(GameWorld), nameof(SetWorldBounds), "World bounds set", new
        {
            hasBounds = worldBounds.HasValue,
            bounds = worldBounds.HasValue ? new { x = worldBounds.Value.X, y = worldBounds.Value.Y, w = worldBounds.Value.Width, h = worldBounds.Value.Height } : null
        });
    }

    public void LoadLevel(Player player, IEnumerable<Enemy>? bootstrapEnemies = null, IReadOnlyList<Rectangle>? staticColliders = null)
    {
        var bootstrapCount = bootstrapEnemies is ICollection<Enemy> c ? c.Count : (bootstrapEnemies?.Count() ?? 0);
        StructuredLog.Info("Gameplay", nameof(GameWorld), nameof(LoadLevel), "Load level into world", new
        {
            playerId = player.Id.ToString(),
            playerPosition = new { x = player.Position.X, y = player.Position.Y },
            bootstrapEnemies = bootstrapCount,
            staticColliders = staticColliders?.Count ?? 0
        }, player.Id.ToString());

        _entities.Clear();
        _enemies.Clear();
        _bullets.Clear();
        _powerUps.Clear();
        _staticColliders.Clear();

        if (staticColliders != null && staticColliders.Count > 0)
        {
            _staticColliders.AddRange(staticColliders);
        }

        AddEntity(player);
        Player = player;

        if (bootstrapEnemies != null)
        {
            foreach (var enemy in bootstrapEnemies)
            {
                AddEntity(enemy);
            }
        }
    }

    public void AddEntity(Entity entity)
    {
        _entities.Add(entity);

        switch (entity)
        {
            case Player player:
                player.BulletFired += OnPlayerBulletFired;
                player.ScoreBonusAwarded += amount => ScoreAwarded?.Invoke(amount);
                break;
            case Enemy enemy:
                _enemies.Add(enemy);
                enemy.BulletFired += OnEnemyBulletFired;
                EnemyAdded?.Invoke(enemy);
                break;
            case Bullet bullet:
                if (_worldBounds.HasValue)
                {
                    bullet.WorldBounds = _worldBounds;
                }
                _bullets.Add(bullet);
                break;
            case PowerUp powerUp:
                _powerUps.Add(powerUp);
                break;
        }
    }

    public void Update(GameTime gameTime)
    {
        if (Player is null)
        {
            StructuredLog.Warn("Gameplay", nameof(GameWorld), nameof(Update), "Update called before Player was initialized");
            return;
        }

        if (_hitPause.Consume(gameTime))
        {
            _particleSystem.Update(gameTime);
            return;
        }

        SpawnWaveIfReady(gameTime);
        SpawnPowerUps(gameTime);

        foreach (var entity in _entities.ToArray())
        {
            if (entity.IsActive)
            {
                entity.Update(gameTime);
            }
        }

        _animationSystem.Update(_entities, gameTime);
        _collisionSystem.Resolve(
            Player,
            _enemies,
            _bullets,
            _powerUps,
            _staticColliders,
            HandleEnemyKilled,
            HandleEnemyDamaged,
            HandlePlayerHit,
            HandleBulletImpact,
            HandlePowerUpCollected);

        _particleSystem.Update(gameTime);
        Cleanup();

        if (StructuredLog.ShouldLogEveryNFrames("Gameplay.World.Counters", 120))
        {
            StructuredLog.Debug("Gameplay", nameof(GameWorld), nameof(Update), "World counters", new
            {
                entities = _entities.Count,
                activeEnemies = ActiveEnemyCount,
                bullets = _bullets.Count,
                powerUps = _powerUps.Count,
                currentWave = _waveManager.CurrentWave,
                remainingWaves = _waveManager.RemainingWaves,
                waveCountdown = _waveManager.GetCountdown()
            }, Player?.Id.ToString());
        }
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        foreach (var entity in _entities)
        {
            if (entity.IsActive)
            {
                entity.Draw(spriteBatch);
            }
        }

        _particleSystem.Draw(spriteBatch);
    }

    public int ActiveEnemyCount => _enemies.Count(e => e.IsActive);

    private void SpawnWaveIfReady(GameTime gameTime)
    {
        var newEnemies = _waveManager.Update(gameTime, ActiveEnemyCount);
        foreach (var enemy in newEnemies)
        {
            AddEntity(enemy);
        }
    }

    private void SpawnPowerUps(GameTime gameTime)
    {
        var newPowerUps = _powerUpSystem.Update(gameTime);
        foreach (var powerUp in newPowerUps)
        {
            AddEntity(powerUp);
        }
    }

    private void Cleanup()
    {
        _entities.RemoveAll(e => !e.IsActive && e != Player);
        _bullets.RemoveAll(b => !b.IsActive);
        _enemies.RemoveAll(e => !e.IsActive);
        _powerUps.RemoveAll(p => !p.IsActive);
    }

    private void HandleEnemyKilled(Enemy enemy)
    {
        var points = ScoreForEnemy(enemy);
        ScoreAwarded?.Invoke(points);
        EnemyDefeated?.Invoke(enemy.Position);

        StructuredLog.Info("Gameplay", nameof(GameWorld), nameof(HandleEnemyKilled), "Enemy killed; score awarded", new
        {
            enemyId = enemy.Id.ToString(),
            enemyType = enemy.GetType().Name,
            points,
            position = new { x = enemy.Position.X, y = enemy.Position.Y }
        }, Player?.Id.ToString());

        _particleSystem.SpawnBurst(enemy.Position, Color.OrangeRed, 18);
        _hitPause.Trigger(0.07f);
    }

    private void HandleEnemyDamaged(Enemy enemy, Vector2 direction)
    {
        _particleSystem.SpawnImpact(enemy.Position, Color.Yellow);
        EnemyDamaged?.Invoke(enemy.Position);

        StructuredLog.Debug("Gameplay", nameof(GameWorld), nameof(HandleEnemyDamaged), "Enemy damaged", new
        {
            enemyId = enemy.Id.ToString(),
            enemyType = enemy.GetType().Name,
            position = new { x = enemy.Position.X, y = enemy.Position.Y },
            dir = new { x = direction.X, y = direction.Y }
        }, Player?.Id.ToString());

        _hitPause.Trigger(0.035f);
    }

    private void HandlePlayerHit(Vector2 direction)
    {
        PlayerDamaged?.Invoke(direction);

        StructuredLog.Warn("Gameplay", nameof(GameWorld), nameof(HandlePlayerHit), "Player damaged", new
        {
            playerId = Player.Id.ToString(),
            position = new { x = Player.Position.X, y = Player.Position.Y },
            dir = new { x = direction.X, y = direction.Y },
            health = Player.Health,
            maxHealth = Player.MaxHitPoints
        }, Player.Id.ToString());

        _particleSystem.SpawnBurst(Player.Position, Color.Red, 8);
        _hitPause.Trigger(0.1f);
    }

    private void HandlePowerUpCollected(PowerUp powerUp)
    {
        StructuredLog.Info("Gameplay", nameof(GameWorld), nameof(HandlePowerUpCollected), "PowerUp collected; applying", new
        {
            powerUpId = powerUp.Id.ToString(),
            type = powerUp.Type.ToString(),
            position = new { x = powerUp.Position.X, y = powerUp.Position.Y },
            playerId = Player.Id.ToString()
        }, Player.Id.ToString());

        Player.ApplyPowerUp(powerUp.Type);
        PowerUpApplied?.Invoke(powerUp.Type);
        _particleSystem.SpawnBurst(powerUp.Position, Color.LightGreen, 10);
    }

    private void OnPlayerBulletFired(Bullet bullet)
    {
        AddEntity(bullet);
        SpawnMuzzleFlash(bullet);
    }

    private void OnEnemyBulletFired(Bullet bullet)
    {
        AddEntity(bullet);
        SpawnMuzzleFlash(bullet);
    }

    private void HandleBulletImpact(Bullet bullet, Vector2 impactPosition)
    {
        // Impact particles at the collision point (walls / player / enemy). Keep it small so it reads but doesn't obscure.
        var color = bullet.IsPlayerOwned ? Color.LightGoldenrodYellow : Color.OrangeRed;
        _particleSystem.SpawnImpact(impactPosition, color, count: 10);
    }

    private void SpawnMuzzleFlash(Bullet bullet)
    {
        var dir = bullet.Velocity;
        if (dir == Vector2.Zero)
        {
            dir = Vector2.UnitX;
        }
        var color = bullet.IsPlayerOwned ? Color.LightGoldenrodYellow : Color.OrangeRed;
        _particleSystem.SpawnMuzzleFlash(bullet.Position, dir, color);
    }

    private static int ScoreForEnemy(Enemy enemy)
    {
        return enemy switch
        {
            ChargerEnemy => 150,
            TurretEnemy => 200,
            _ => 100
        };
    }
}
