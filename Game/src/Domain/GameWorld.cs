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

    public void SetWorldBounds(Rectangle? worldBounds)
    {
        _worldBounds = worldBounds;
    }

    public void LoadLevel(Player player, IEnumerable<Enemy>? bootstrapEnemies = null, IReadOnlyList<Rectangle>? staticColliders = null)
    {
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
            HandlePowerUpCollected);

        _particleSystem.Update(gameTime);
        Cleanup();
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
        _particleSystem.SpawnBurst(enemy.Position, Color.OrangeRed, 18);
        _hitPause.Trigger(0.07f);
    }

    private void HandleEnemyDamaged(Enemy enemy, Vector2 direction)
    {
        _particleSystem.SpawnImpact(enemy.Position, Color.Yellow);
        EnemyDamaged?.Invoke(enemy.Position);
        _hitPause.Trigger(0.035f);
    }

    private void HandlePlayerHit(Vector2 direction)
    {
        PlayerDamaged?.Invoke(direction);
        _particleSystem.SpawnBurst(Player.Position, Color.Red, 8);
        _hitPause.Trigger(0.1f);
    }

    private void HandlePowerUpCollected(PowerUp powerUp)
    {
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
