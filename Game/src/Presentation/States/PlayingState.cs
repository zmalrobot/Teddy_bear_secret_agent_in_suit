using System.Collections.Generic;
using System.IO;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Core.Timing;
using BlipBlopClone.Content;
using BlipBlopClone.Core.Levels;
using BlipBlopClone.Domain;
using BlipBlopClone.Domain.Entities;
using BlipBlopClone.Domain.Factories;
using BlipBlopClone.Domain.Particles;
using BlipBlopClone.Domain.PowerUps;
using BlipBlopClone.Domain.Systems;
using BlipBlopClone.Presentation.UI;
using BlipBlopClone.Core.Player;
using BlipBlopClone.Services.Diagnostics;

namespace BlipBlopClone.Presentation.States;

public sealed class PlayingState : IGameState
{
    // LevelEditor world: 350x30 tiles on a 32px grid. Runtime uses a single scale so
    // player + tiles + objects share the same coordinate system.
    private const float WorldRenderScale = 4f;
    private const int GridSize = 32;
    private const int LevelGridTilesWide = 350;
    private const int LevelGridTilesHigh = 30;
    private const int PlayerAuthorHeight = 64;

    private sealed class LevelPlacedVisual
    {
        public LevelPlacedVisual(Texture2D texture, Rectangle destination)
        {
            Texture = texture;
            Destination = destination;
        }

        public Texture2D Texture { get; }
        public Rectangle Destination { get; }
    }

    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private readonly LevelConfig? _level;

    public LevelConfig? Level => _level;
    private GameWorld? _world;
    private HitPauseController? _hitPause;
    private IBulletFactory? _bulletFactory;
    private EnemyFactory? _enemyFactory;
    private PowerUpSystem? _powerUpSystem;
    private ParticleSystem? _particleSystem;
    private HudRenderer? _hud;
    private Texture2D? _playerTexture;
    private Texture2D? _playerGunTexture;
    private Texture2D? _playerHandTexture;
    private string _appliedGunFile = string.Empty;
    private PlayerCharacter _appliedCharacter;
    private readonly Dictionary<int, EnemyVisualDefinition> _enemyVisuals = new();
    private EnemyVisualDefinition? _enemyFallbackVisual;
    private Texture2D? _powerUpTexture;
    private Texture2D? _playerBulletTexture;
    private Texture2D? _enemyBulletTexture;
    private Texture2D? _pixelTexture;
    private Texture2D? _floorTileTexture;
    private float _floorSurfaceY;
    private float _floorTileScale;
    private Rectangle _levelWorldBounds;
    private bool _useProceduralFloor = true;
    private readonly Dictionary<string, Texture2D> _levelPlacedTextureCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<LevelPlacedVisual> _levelTiles = new();
    private readonly List<LevelPlacedVisual> _levelObjects = new();
    private readonly List<Rectangle> _levelSolidColliders = new();

    private sealed class LevelInteractionVolume
    {
        public required int Id { get; init; }
        public required string Interaction { get; init; }
        public string WeaponToUnlock { get; init; } = string.Empty;
        public required Rectangle WorldRect { get; init; }
        public bool OneShot { get; init; }
        public bool Consumed { get; set; }
    }

    private readonly List<LevelInteractionVolume> _interactionVolumes = new();
    private readonly HashSet<int> _playerOverlappingVolumes = new();
    private readonly HashSet<int> _playerOverlappingVolumesNext = new();

    private string? _interactionMessage;
    private float _interactionMessageTimer;
    private PixelFont? _hudFont;
    private Player? _player;
    private int _score;
    private int _lives;
    private bool _isGameOver;
    private Vector2 _spawnPoint;
    private ParallaxBackground? _background;

    private readonly Dictionary<Guid, Enemy> _enemySfxSubscriptions = new();

    public PlayingState(GameContext context, GameStateManager stateManager, LevelConfig? level)
    {
        _context = context;
        _stateManager = stateManager;
        _level = level;
    }

    public void OnEnter()
    {
        StructuredLog.SetScene(nameof(PlayingState), _level?.LevelName ?? _level?.LevelName);
        using var _ = StructuredLog.Measure("State", nameof(PlayingState), nameof(OnEnter), "OnEnter", new
        {
            levelOrder = _level?.LevelOrder,
            levelName = _level?.LevelName,
            levelBackground = _level?.LevelBackground
        });

        _score = 0;
        // Lives are shared across all levels and persisted.
        _lives = Math.Clamp(PlayerProgressCatalog.Current.Lives, 0, 99);
        _isGameOver = false;

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(OnEnter), "Level start", new
        {
            levelOrder = _level?.LevelOrder,
            levelName = _level?.LevelName,
            lives = _lives
        });

        TryPlayLevelMusic();

        CreateRuntimeTextures();

        _levelWorldBounds = ComputeLevelWorldBounds();

        // Match LevelEditor rendering: authoring pixels are treated as 1:1 on screen.
        // The runtime world uses a uniform scale (WorldRenderScale) so we zoom out accordingly.
        _context.Camera.SetZoom(1f / WorldRenderScale);

        _hudFont?.Dispose();
        _hudFont = new PixelFont(_context.GraphicsDevice);
        _hud = new HudRenderer(_hudFont, _context.Localization);

        _bulletFactory = new BulletFactory(_playerBulletTexture!, _enemyBulletTexture!);

        var floorY = GetFloorSurfaceY();
        _floorSurfaceY = floorY;

        _spawnPoint = ResolvePlayerSpawnPoint(_level, floorY);
        _player = new Player(_playerTexture!, _spawnPoint, _context.InputService, _bulletFactory, PlayerConfigCatalog.Tuning);

        _player.WorldBounds = _levelWorldBounds;
        _player.UseGroundPlane = _useProceduralFloor;
        _player.GroundLevel = floorY;

        ApplyPlayerEquipment(force: true);
        _player.BulletFired += OnPlayerBulletFired;
        _player.Jumped += OnPlayerJumped;
        _player.Died += OnPlayerDied;

        _particleSystem = new ParticleSystem(_pixelTexture!);
        _powerUpSystem = new PowerUpSystem(_powerUpTexture!);
        _enemyFactory = new EnemyFactory(() => _player.Position, _bulletFactory, _enemyVisuals, _enemyFallbackVisual!);
        _enemyFactory.DefaultFloorY = floorY;
        var waveManager = new WaveManager(_enemyFactory);
        waveManager.LoadWaves(Array.Empty<WaveDefinition>());

        _hitPause = new HitPauseController();
        _world = new GameWorld(_context.CollisionSystem, _context.AnimationSystem, waveManager, _powerUpSystem, _particleSystem, _hitPause);
        _world.SetWorldBounds(_levelWorldBounds);
        _world.ScoreAwarded += OnScoreAwarded;
        _world.EnemyDefeated += OnEnemyDefeated;
        _world.EnemyDamaged += OnEnemyDamaged;
        _world.EnemyAdded += OnEnemyAdded;
        _world.PlayerDamaged += OnPlayerDamaged;
        _world.PowerUpApplied += OnPowerUpApplied;
        var bootstrapEnemies = BuildBootstrapEnemies(_level);
        _world.LoadLevel(_player, bootstrapEnemies: bootstrapEnemies, staticColliders: _levelSolidColliders);

        foreach (var enemy in _world.Enemies)
        {
            HookEnemySfx(enemy);
        }

        _context.Camera.ClampToWorldBounds(_levelWorldBounds);

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(OnEnter), "Level ready", new
        {
            playerId = _player.Id.ToString(),
            spawn = new { x = _spawnPoint.X, y = _spawnPoint.Y },
            worldBounds = new { x = _levelWorldBounds.X, y = _levelWorldBounds.Y, w = _levelWorldBounds.Width, h = _levelWorldBounds.Height },
            staticColliders = _levelSolidColliders.Count
        }, _player.Id.ToString());
    }

    private static Vector2 ResolvePlayerSpawnPoint(LevelConfig? level, float floorY)
    {
        // Back-compat default.
        var fallback = new Vector2(96f, floorY - PlayerAuthorHeight * WorldRenderScale);

        var p = level?.Player;
        if (p?.Position == null)
        {
            return fallback;
        }

        // Level is authored in pixel-art units; runtime uses scaled pixels.
        var author = new Vector2(p.Position.X, p.Position.Y);
        var world = author * WorldRenderScale;
        return world;
    }

    public void OnExit()
    {
        StructuredLog.Info("State", nameof(PlayingState), nameof(OnExit), "Exit PlayingState", new
        {
            levelOrder = _level?.LevelOrder,
            levelName = _level?.LevelName,
            score = _score,
            lives = _lives,
            enemiesKilled = _world?.ActiveEnemyCount
        }, _player?.Id.ToString());

        // Reset zoom so other states (menus) behave normally.
        _context.Camera.SetZoom(1f);

        if (_world != null)
        {
            _world.ScoreAwarded -= OnScoreAwarded;
            _world.EnemyDefeated -= OnEnemyDefeated;
            _world.EnemyDamaged -= OnEnemyDamaged;
            _world.EnemyAdded -= OnEnemyAdded;
            _world.PlayerDamaged -= OnPlayerDamaged;
            _world.PowerUpApplied -= OnPowerUpApplied;
        }

        UnhookAllEnemySfx();

        if (_player != null)
        {
            _player.BulletFired -= OnPlayerBulletFired;
            _player.Jumped -= OnPlayerJumped;
            _player.Died -= OnPlayerDied;
        }

        DisposeTexture(ref _playerTexture);
        DisposeTexture(ref _playerGunTexture);
        DisposeTexture(ref _playerHandTexture);
        DisposeEnemyVisuals();
        _enemyFallbackVisual?.Texture.Dispose();
        _enemyFallbackVisual = null;
        DisposeTexture(ref _powerUpTexture);
        DisposeTexture(ref _playerBulletTexture);
        DisposeTexture(ref _enemyBulletTexture);
        DisposeTexture(ref _pixelTexture);
        DisposeTexture(ref _floorTileTexture);
        DisposeLevelPlacedVisuals();

        if (_background != null)
        {
            _background.Dispose();
            _background = null;
        }

        _hudFont?.Dispose();
        _hudFont = null;
    }

    public void Update(GameTime gameTime)
    {
        if (_world == null || _isGameOver)
        {
            return;
        }

        if (StructuredLog.ShouldLogEveryNFrames("Gameplay.PlayingState.Update", 180))
        {
            StructuredLog.Debug("Gameplay", nameof(PlayingState), nameof(Update), "Update tick", new
            {
                dtMs = gameTime.ElapsedGameTime.TotalMilliseconds,
                score = _score,
                lives = _lives,
                activeEnemies = _world.ActiveEnemyCount
            }, _world.Player.Id.ToString());
        }

        ApplyPlayerEquipmentIfNeeded();

        _world.Update(gameTime);
        _context.Camera.SetTarget(_world.Player.Position);
        _context.Camera.Update(gameTime);
        _context.Camera.ClampToWorldBounds(_levelWorldBounds);

        UpdateInteractions(gameTime);

        if (!_world.Player.IsActive)
        {
            HandlePlayerDeath();
        }
    }

    private void ApplyPlayerEquipmentIfNeeded()
    {
        if (_player == null)
        {
            return;
        }

        var settings = _context.Settings;
        var desiredGun = settings.PlayerGun ?? string.Empty;
        var desiredCharacter = settings.PlayerCharacter;

        if (!string.Equals(desiredGun, _appliedGunFile, System.StringComparison.OrdinalIgnoreCase) || desiredCharacter != _appliedCharacter)
        {
            ApplyPlayerEquipment(force: true);
        }
    }

    private void ApplyPlayerEquipment(bool force)
    {
        if (_player == null)
        {
            return;
        }

        var settings = _context.Settings;

        // If no gun selected yet (or selected gun is no longer enabled), pick a deterministic default.
        if (string.IsNullOrWhiteSpace(settings.PlayerGun) || !PlayerEquipmentCatalog.TryGetGunByPath(settings.PlayerGun, out _))
        {
            if (PlayerEquipmentCatalog.TryGetDefaultGun(out var defGun) && defGun != null)
            {
                settings.PlayerGun = defGun.Path;
                PlayerProgressCatalog.TrySaveSettings(settings);
            }
        }

        var desiredGun = settings.PlayerGun ?? string.Empty;
        var desiredCharacter = settings.PlayerCharacter;

        if (!force && string.Equals(desiredGun, _appliedGunFile, System.StringComparison.OrdinalIgnoreCase) && desiredCharacter == _appliedCharacter)
        {
            return;
        }

        _appliedGunFile = desiredGun;
        _appliedCharacter = desiredCharacter;

        // Load gun texture.
        DisposeTexture(ref _playerGunTexture);
        if (!string.IsNullOrWhiteSpace(desiredGun))
        {
            PlayerEquipmentCatalog.TryLoadGunTexture(_context.GraphicsDevice, desiredGun, out _playerGunTexture);
        }

        // Apply fire rate from selected gun config.
        if (PlayerEquipmentCatalog.TryGetGunByPath(desiredGun, out var gun) && gun != null)
        {
            _player.SetGunFireIntervalSeconds(gun.FireRate);
        }
        else
        {
            _player.SetGunFireIntervalSeconds(0f);
        }

        // Load matching hand texture based on gun prefix.
        DisposeTexture(ref _playerHandTexture);
        if (PlayerEquipmentCatalog.TryGetHandIndexFromGunFile(desiredGun, out var handIndex))
        {
            PlayerEquipmentCatalog.TryLoadHandTexture(_context.GraphicsDevice, desiredCharacter, handIndex, out _playerHandTexture);
        }

        _player.GunTexture = _playerGunTexture;
        _player.HandTexture = _playerHandTexture;
    }

    public void Draw(GameTime gameTime)
    {
        if (_world == null)
        {
            return;
        }

        var spriteBatch = _context.SpriteBatch;
        // Background: draw in screen space (no camera transform), but parallax offsets use camera position.
        if (_background != null)
        {
            spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            // Convert runtime world units -> authoring pixels for parallax offsets.
            _background.Draw(spriteBatch, _context.Camera.Position * _context.Camera.Zoom);
            spriteBatch.End();
        }

        spriteBatch.Begin(transformMatrix: _context.Camera.GetViewMatrix(), samplerState: SamplerState.PointClamp);
        DrawFloor(spriteBatch);
        DrawLevelPlacedTiles(spriteBatch);
        DrawLevelPlacedObjects(spriteBatch);
        _world.Draw(spriteBatch);
        DrawBossNames(spriteBatch);
        spriteBatch.End();

        if (_hud != null)
        {
            spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            var levelName = _level?.LevelName;
            if (string.IsNullOrWhiteSpace(levelName))
            {
                levelName = _context.Localization.T("level.unknown");
            }

            var pauseHint = _context.Localization.T("hud.pauseHint");

            _hud.Draw(spriteBatch, _world.Player, _lives, levelName, 0, pauseHint);

            DrawInteractionMessage(spriteBatch);

            if (_context.Settings.ShowFps && _hudFont != null)
            {
                var viewport = _context.GraphicsDevice.Viewport;
                var p = _world.Player;
                var f = p.Animator?.CurrentFrame ?? Rectangle.Empty;
                var input = _context.InputService;
                var debug = $"Player: {p.DebugState} | Clip: {p.DebugClip} | Grounded: {(p.DebugIsGrounded ? "Y" : "N")} | FireDown: {(input.IsFireDown() ? "Y" : "N")} | FirePressed: {(input.IsFirePressed() ? "Y" : "N")} | Cooldown: {p.DebugFireCooldown:0.00} | Bullets: {_world.BulletCount} | Tex: {p.Texture.Width}x{p.Texture.Height} | Frame: {f.X},{f.Y},{f.Width},{f.Height}";
                var size = _hudFont.MeasureString(debug, 2);
                var margin = 18f;
                var pos = new Vector2(viewport.Width - size.X - margin, viewport.Height - size.Y - margin);
                _hudFont.DrawString(spriteBatch, debug, pos, Color.Black, 2);
            }

            spriteBatch.End();
        }
    }

    private List<Enemy> BuildBootstrapEnemies(LevelConfig? level)
    {
        var enemies = new List<Enemy>();

        if (level?.Enemies == null || level.Enemies.Count == 0 || _enemyFactory == null)
        {
            return enemies;
        }

        foreach (var cfg in level.Enemies)
        {
            if (cfg == null || cfg.EnemyId <= 0)
            {
                continue;
            }

            // Level is authored in pixel-art units; runtime uses scaled pixels.
            // Prefer the authored collider top-left as spawn (it is kept in sync with Position by the editor).
            var spawnAuthor = new Vector2(cfg.Position.X, cfg.Position.Y);
            if (cfg.Collider != null && cfg.Collider.Width > 0 && cfg.Collider.Height > 0)
            {
                spawnAuthor = new Vector2(cfg.Collider.X, cfg.Collider.Y);
            }

            var worldPos = spawnAuthor * WorldRenderScale;
            var enemy = _enemyFactory.Create(cfg.EnemyId, worldPos, cfg.Type, cfg.Name, cfg.IsBoss, cfg.FireRate, cfg.Health, cfg.Lives);

            // Apply authored collider as enemy hitbox override (scaled into world pixels).
            // This makes runtime collisions/damage reflect LevelEditor configuration.
            if (cfg.Collider != null && cfg.Collider.Width > 0 && cfg.Collider.Height > 0)
            {
                var c = cfg.Collider;
                var worldRect = new Rectangle(
                    (int)MathF.Round(c.X * WorldRenderScale),
                    (int)MathF.Round(c.Y * WorldRenderScale),
                    (int)MathF.Round(c.Width * WorldRenderScale),
                    (int)MathF.Round(c.Height * WorldRenderScale));

                if (worldRect.Width > 0 && worldRect.Height > 0)
                {
                    enemy.SetAuthoredHitbox(worldRect);
                }
            }
            enemies.Add(enemy);
        }

        return enemies;
    }

    private void DrawBossNames(SpriteBatch spriteBatch)
    {
        if (_world == null || _hudFont == null)
        {
            return;
        }

        var scale = Math.Max(1, (int)(2 * WorldRenderScale));
        var yOffset = 8f * WorldRenderScale;
        var shadowOffset = new Vector2(2f * WorldRenderScale, 2f * WorldRenderScale);

        foreach (var enemy in _world.Enemies)
        {
            if (enemy == null || !enemy.IsActive || !enemy.IsBoss)
            {
                continue;
            }

            var name = enemy.DisplayName ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var box = enemy.BoundingBox;
            var size = _hudFont.MeasureString(name, scale);
            var pos = new Vector2(box.Center.X - size.X / 2f, box.Top - size.Y - yOffset);

            _hudFont.DrawString(spriteBatch, name, pos + shadowOffset, Color.Black, scale);
            _hudFont.DrawString(spriteBatch, name, pos, Color.White, scale);
        }
    }

    private void HandlePlayerDeath()
    {
        if (_world == null)
        {
            return;
        }

        var livesBefore = _lives;

        _lives--;
        PlayerProgressCatalog.TrySetLives(_lives);
        if (_lives > 0)
        {
            StructuredLog.Warn("Gameplay", nameof(PlayingState), nameof(HandlePlayerDeath), "Player died; respawning", new
            {
                livesBefore,
                livesAfter = _lives,
                spawn = new { x = _spawnPoint.X, y = _spawnPoint.Y }
            }, _world.Player.Id.ToString());

            _world.Player.Respawn(_spawnPoint);
            _context.Camera.Shake(6f, 0.2f);
            _hitPause?.Reset();
        }
        else
        {
            _isGameOver = true;

            StructuredLog.Warn("Gameplay", nameof(PlayingState), nameof(HandlePlayerDeath), "Game over", new
            {
                livesBefore,
                livesAfter = _lives,
                score = _score,
                levelOrder = _level?.LevelOrder,
                levelName = _level?.LevelName
            }, _world.Player.Id.ToString());

            // When lives end, reset all progress and clear current level.
            LevelCatalog.ResetAllProgress();
            LevelCatalog.TryClearCurrentLevel();

            // Pause/stop music while on the game over overlay.
            _context.SoundManager.StopSong();

            // Push the overlay so gameplay remains visible but paused (no Update).
            _stateManager.Push(new GameOverState(_context, _stateManager));
        }
    }

    private void OnScoreAwarded(int points)
    {
        var before = _score;
        _score += points;

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(OnScoreAwarded), "Score awarded", new
        {
            points,
            scoreBefore = before,
            scoreAfter = _score
        }, _player?.Id.ToString());
    }

    private void OnEnemyDefeated(Vector2 position)
    {
        _context.Camera.Shake(8f, 0.2f);

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(OnEnemyDefeated), "Enemy defeated event", new
        {
            position = new { x = position.X, y = position.Y }
        }, _player?.Id.ToString());
    }

    private void OnEnemyDamaged(Vector2 position)
    {
        _context.Camera.Shake(4f, 0.08f);
    }

    private void OnEnemyAdded(Enemy enemy)
    {
        HookEnemySfx(enemy);
    }

    private void HookEnemySfx(Enemy enemy)
    {
        if (enemy == null)
        {
            return;
        }

        if (_enemySfxSubscriptions.ContainsKey(enemy.Id))
        {
            return;
        }

        _enemySfxSubscriptions[enemy.Id] = enemy;

        enemy.Jumped += OnEnemyJumped;
        enemy.Shot += OnEnemyShot;
        enemy.Hit += OnEnemyHit;
        enemy.Died += OnEnemyDied;
    }

    private void UnhookAllEnemySfx()
    {
        foreach (var kvp in _enemySfxSubscriptions)
        {
            var enemy = kvp.Value;
            enemy.Jumped -= OnEnemyJumped;
            enemy.Shot -= OnEnemyShot;
            enemy.Hit -= OnEnemyHit;
            enemy.Died -= OnEnemyDied;
        }

        _enemySfxSubscriptions.Clear();
    }

    private void OnEnemyJumped(Enemy enemy)
    {
        _context.SoundManager.PlaySoundEffect(EnemySoundEffectCatalog.KeyJump(enemy));
    }

    private void OnEnemyShot(Enemy enemy)
    {
        _context.SoundManager.PlaySoundEffect(EnemySoundEffectCatalog.KeyShoot(enemy));
    }

    private void OnEnemyHit(Enemy enemy)
    {
        _context.SoundManager.PlaySoundEffect(EnemySoundEffectCatalog.KeyHit(enemy));
    }

    private void OnEnemyDied(Enemy enemy)
    {
        _context.SoundManager.PlaySoundEffect(EnemySoundEffectCatalog.KeyDead(enemy));
    }

    private void OnPlayerDamaged(Vector2 direction)
    {
        _context.SoundManager.PlaySoundEffect(PlayerSoundEffectCatalog.KeyHit);
        _context.Camera.Shake(6f, 0.18f);

        StructuredLog.Warn("Gameplay", nameof(PlayingState), nameof(OnPlayerDamaged), "Player damaged event", new
        {
            dir = new { x = direction.X, y = direction.Y },
            health = _player?.Health,
            maxHealth = _player?.MaxHitPoints
        }, _player?.Id.ToString());
    }

    private void OnPowerUpApplied(PowerUpType type)
    {
        _context.SoundManager.PlaySoundEffect("power_up");

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(OnPowerUpApplied), "PowerUp applied event", new
        {
            type = type.ToString(),
            health = _player?.Health,
            score = _score
        }, _player?.Id.ToString());
    }

    private void OnPlayerBulletFired(Bullet bullet)
    {
        _context.SoundManager.PlaySoundEffect(PlayerSoundEffectCatalog.KeyShoot);

        if (StructuredLog.ShouldLogEveryNFrames("Audio.PlayerShoot", 10))
        {
            StructuredLog.Debug("Audio", nameof(PlayingState), nameof(OnPlayerBulletFired), "Player shoot SFX", new { bulletId = bullet.Id.ToString() }, _player?.Id.ToString());
        }
    }

    private void OnPlayerJumped()
    {
        _context.SoundManager.PlaySoundEffect(PlayerSoundEffectCatalog.KeyJump);
    }

    private void OnPlayerDied()
    {
        _context.SoundManager.PlaySoundEffect(PlayerSoundEffectCatalog.KeyDead);
    }

    private void CreateRuntimeTextures()
    {
        // Fully procedural placeholder art (no MGCB pipeline, no external assets required).
        _playerTexture = null;
        try
        {
            var selected = TryResolvePlayerCharacterFolder(_context.Settings.PlayerCharacter);
            if (selected != null && PlayerSpriteSheetBuilder.TryBuildFromFolder(_context.GraphicsDevice, selected, out var selectedTex))
            {
                _playerTexture = selectedTex;
            }
            else
            {
                // Back-compat / content layout variations.
                // Current repo content uses Content/Player/Sprites (Idle.png, Walk.png, Jump.png, Attack.png, Dead.png).
                foreach (var candidateRel in new[] { "Player/Sprites" })
                {
                    var spritesDir = FileContentLocator.TryResolveContentPath(candidateRel);
                    if (spritesDir != null && PlayerSpriteSheetBuilder.TryBuildFromFolder(_context.GraphicsDevice, spritesDir, out var playerTex))
                    {
                        _playerTexture = playerTex;
                        break;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Content", nameof(PlayingState), nameof(CreateRuntimeTextures), "Failed to load/build player spritesheet; falling back to procedural", ex, new
            {
                selectedCharacter = _context.Settings.PlayerCharacter.ToString()
            });
            _playerTexture?.Dispose();
            _playerTexture = null;
        }

        _playerTexture ??= ProceduralSpriteBuilder.CreatePlayerSheet(_context.GraphicsDevice);

        // Enemies: load from Content/Enemies/<id> (fallback to procedural blocks).
        DisposeEnemyVisuals();
        _enemyFallbackVisual?.Texture.Dispose();
        _enemyFallbackVisual = null;
        // Keep fallback enemy visuals consistent with the player sprite dimensions (32x64).
        var fallbackTexture = CreateSolidTexture(Color.DarkRed, 32, 64);
        _enemyFallbackVisual = new EnemyVisualDefinition(fallbackTexture, new List<EnemyClipDefinition>());

        // Build visuals for enemy IDs referenced by the level.
        if (_level?.Enemies != null && _level.Enemies.Count > 0)
        {
            var ids = _level.Enemies
                .Select(e => e?.EnemyId ?? 0)
                .Where(id => id > 0)
                .Distinct()
                .ToArray();

            foreach (var id in ids)
            {
                if (EnemyVisualBuilder.TryBuild(_context.GraphicsDevice, id, out var visual) && visual != null)
                {
                    _enemyVisuals[id] = visual;
                }
            }
        }
        _powerUpTexture = CreateSolidTexture(Color.LightGreen, 16, 16);

        // Bullet sheet exists; we still use small textures for bullets.
        // Important: the runtime world is scaled (WorldRenderScale), so bullets must be scaled too.
        // Otherwise they become nearly invisible and can look like they only work in certain situations.
        var bulletH = Math.Max(1, (int)MathF.Round(3 * WorldRenderScale));
        _playerBulletTexture = CreateSolidTexture(Color.Yellow, Math.Max(1, (int)MathF.Round(8 * WorldRenderScale)), bulletH);
        _enemyBulletTexture = CreateSolidTexture(Color.OrangeRed, Math.Max(1, (int)MathF.Round(7 * WorldRenderScale)), bulletH);
        _pixelTexture = CreateSolidTexture(Color.White, 1, 1);

        _useProceduralFloor = _level?.Tiles == null || _level.Tiles.Count == 0;
        if (_useProceduralFloor)
        {
            BuildFloor();
        }
        else
        {
            DisposeTexture(ref _floorTileTexture);
            _floorTileTexture = null;
        }

        BuildBackground();
        BuildLevelPlacedVisuals();
    }

    private void BuildLevelPlacedVisuals()
    {
        DisposeLevelPlacedVisuals();

        if (_level == null)
        {
            return;
        }

        var levelKey = TryGetLevelKey(_level);
        if (string.IsNullOrWhiteSpace(levelKey))
        {
            return;
        }

        if (_level.Tiles != null)
        {
            foreach (var e in _level.Tiles)
            {
                TryRegisterInteractionVolume(e);
                TryAddSolidCollider(e);

                if (TryBuildPlacedVisual(levelKey, e, out var visual) && visual != null)
                {
                    _levelTiles.Add(visual);
                }
            }
        }

        if (_level.Objects != null)
        {
            foreach (var e in _level.Objects)
            {
                TryRegisterInteractionVolume(e);
                TryAddSolidCollider(e);

                if (TryBuildPlacedVisual(levelKey, e, out var visual) && visual != null)
                {
                    _levelObjects.Add(visual);
                }
            }
        }
    }

    private void TryAddSolidCollider(PlacedEntityConfig e)
    {
        if (e == null || e.Collider == null)
        {
            return;
        }

        if (e.IsTrigger)
        {
            return;
        }

        var c = e.Collider;
        if (c.Width <= 0 || c.Height <= 0)
        {
            return;
        }

        // Editor values are authored in pixel-art units; runtime world uses scaled pixels.
        var r = new Rectangle(
            (int)MathF.Round(c.X * WorldRenderScale),
            (int)MathF.Round(c.Y * WorldRenderScale),
            (int)MathF.Round(c.Width * WorldRenderScale),
            (int)MathF.Round(c.Height * WorldRenderScale));

        if (r.Width <= 0 || r.Height <= 0)
        {
            return;
        }

        _levelSolidColliders.Add(r);
    }

    private void TryRegisterInteractionVolume(PlacedEntityConfig e)
    {
        if (e == null || e.Collider == null)
        {
            return;
        }

        var interaction = e.Interaction ?? string.Empty;
        if (string.IsNullOrWhiteSpace(interaction) || string.Equals(interaction, "None", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // InvisibleWall is a solid collider (not an interaction trigger).
        if (string.Equals(interaction, "InvisibleWall", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var c = e.Collider;
        if (c.Width <= 0 || c.Height <= 0)
        {
            return;
        }

        var worldRect = new Rectangle(
            (int)MathF.Round(c.X * WorldRenderScale),
            (int)MathF.Round(c.Y * WorldRenderScale),
            (int)MathF.Round(c.Width * WorldRenderScale),
            (int)MathF.Round(c.Height * WorldRenderScale));

        if (worldRect.Width <= 0 || worldRect.Height <= 0)
        {
            return;
        }

        var oneShot = interaction is "Heal" or "FullHeal" or "RemoveLifePoint" or "RemoveLives" or "InstaDeath" or "WeaponPickup";

        _interactionVolumes.Add(new LevelInteractionVolume
        {
            Id = _interactionVolumes.Count,
            Interaction = interaction,
            WeaponToUnlock = e.WeaponToUnlock ?? string.Empty,
            WorldRect = worldRect,
            OneShot = oneShot,
            Consumed = false
        });
    }

    private void UpdateInteractions(GameTime gameTime)
    {
        if (_world == null)
        {
            return;
        }

        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_interactionMessageTimer > 0f)
        {
            _interactionMessageTimer = MathF.Max(0f, _interactionMessageTimer - dt);
            if (_interactionMessageTimer <= 0f)
            {
                _interactionMessage = null;
            }
        }

        if (_interactionVolumes.Count == 0)
        {
            return;
        }

        // EnemyWall acts on enemies (not the player) and can be applied continuously.
        foreach (var v in _interactionVolumes)
        {
            if (string.Equals(v.Interaction, "EnemyWall", StringComparison.OrdinalIgnoreCase))
            {
                ApplyEnemyWall(v);
            }
        }

        var playerBox = _world.Player.BoundingBox;
        _playerOverlappingVolumesNext.Clear();

        foreach (var v in _interactionVolumes)
        {
            if (v.OneShot && v.Consumed)
            {
                continue;
            }

            if (!playerBox.Intersects(v.WorldRect))
            {
                continue;
            }

            _playerOverlappingVolumesNext.Add(v.Id);
            if (!_playerOverlappingVolumes.Contains(v.Id))
            {
                HandlePlayerEnteredInteraction(v);
            }
        }

        _playerOverlappingVolumes.Clear();
        foreach (var id in _playerOverlappingVolumesNext)
        {
            _playerOverlappingVolumes.Add(id);
        }
    }

    private void ApplyEnemyWall(LevelInteractionVolume v)
    {
        if (_world == null)
        {
            return;
        }

        // Push enemies away from the wall volume so they don't cross it.
        // This is a simple approximation that doesn't require changes to collision resolution.
        foreach (var enemy in _world.Enemies)
        {
            if (!enemy.IsActive)
            {
                continue;
            }

            if (!enemy.BoundingBox.Intersects(v.WorldRect))
            {
                continue;
            }

            var dx = enemy.BoundingBox.Center.X < v.WorldRect.Center.X ? -1f : 1f;
            enemy.ApplyImpulse(new Vector2(dx * 220f, 0f));
        }
    }

    private void HandlePlayerEnteredInteraction(LevelInteractionVolume v)
    {
        if (_world == null)
        {
            return;
        }

        var player = _world.Player;
        var interaction = v.Interaction;

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(HandlePlayerEnteredInteraction), "Interaction entered", new
        {
            interaction,
            weapon = v.WeaponToUnlock,
            rect = new { x = v.WorldRect.X, y = v.WorldRect.Y, w = v.WorldRect.Width, h = v.WorldRect.Height }
        }, player.Id.ToString());

        switch (interaction)
        {
            case "Checkpoint":
                _spawnPoint = player.Position;
                v.Consumed = v.OneShot;
                break;

            case "Heal":
                player.Heal(1);
                v.Consumed = true;
                break;

            case "FullHeal":
                player.Heal(int.MaxValue);
                v.Consumed = true;
                break;

            case "RemoveLifePoint":
                player.TakeDamage(1);
                _context.SoundManager.PlaySoundEffect(PlayerSoundEffectCatalog.KeyHit);
                v.Consumed = true;
                break;

            case "RemoveLives":
                ApplyLivesDelta(-1);
                v.Consumed = true;
                break;

            case "InstaDeath":
                player.TakeDamage(int.MaxValue);
                v.Consumed = true;
                break;

            case "WeaponPickup":
                TryApplyWeaponPickup(v);
                v.Consumed = true;
                break;

            case "LevelEnd":
                TryCompleteLevelFromExit(v);
                break;
        }
    }

    private void ApplyLivesDelta(int delta)
    {
        if (_world == null)
        {
            return;
        }

        var before = _lives;
        _lives = Math.Clamp(_lives + delta, 0, 99);
        PlayerProgressCatalog.TrySetLives(_lives);

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(ApplyLivesDelta), "Lives updated", new
        {
            livesBefore = before,
            livesAfter = _lives,
            delta
        }, _world.Player.Id.ToString());

        if (_lives <= 0)
        {
            // Mirror the existing game-over flow.
            _isGameOver = true;
            LevelCatalog.ResetAllProgress();
            LevelCatalog.TryClearCurrentLevel();
            _context.SoundManager.StopSong();
            _stateManager.Push(new GameOverState(_context, _stateManager));
        }
    }

    private void TryApplyWeaponPickup(LevelInteractionVolume v)
    {
        if (string.IsNullOrWhiteSpace(v.WeaponToUnlock))
        {
            return;
        }

        // Find gun by name in Content/Player/player.json.
        var gun = PlayerConfigCatalog.Guns.FirstOrDefault(g => string.Equals(g.Name, v.WeaponToUnlock, StringComparison.OrdinalIgnoreCase));
        if (gun == null || string.IsNullOrWhiteSpace(gun.Path))
        {
            StructuredLog.Warn("Gameplay", nameof(PlayingState), nameof(TryApplyWeaponPickup), "Weapon pickup gun not found", new { name = v.WeaponToUnlock });
            return;
        }

        // Persist unlock.
        PlayerProgressCatalog.TryUnlockGun(gun.Name);

        _context.Settings.PlayerGun = gun.Path;
        PlayerProgressCatalog.TrySaveSettings(_context.Settings);
        ApplyPlayerEquipment(force: true);
    }

    private void TryCompleteLevelFromExit(LevelInteractionVolume v)
    {
        if (_world == null)
        {
            return;
        }

        if (_world.ActiveEnemyCount > 0)
        {
            var key = "level.exit.killAllEnemies";
            var msg = _context.Localization.T(key, "YOU MUST KILL ALL THE BASTARDS BEFORE PROCEED");
            ShowInteractionMessage(msg, seconds: 2.4f);
            StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(TryCompleteLevelFromExit), "Exit blocked; enemies remain", new
            {
                activeEnemies = _world.ActiveEnemyCount
            }, _world.Player.Id.ToString());
            return;
        }

        CompleteLevel();
    }

    private void ShowInteractionMessage(string message, float seconds)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        _interactionMessage = message;
        _interactionMessageTimer = MathF.Max(_interactionMessageTimer, seconds);
    }

    private bool TryBuildPlacedVisual(string levelKey, PlacedEntityConfig e, out LevelPlacedVisual? visual)
    {
        visual = null;

        if (e == null)
        {
            return false;
        }

        var textureAbs = TryResolveLevelBackgroundAssetPath(levelKey, e.TexturePath);
        if (textureAbs == null)
        {
            return false;
        }

        if (!_levelPlacedTextureCache.TryGetValue(textureAbs, out var tex))
        {
            try
            {
                using var stream = File.OpenRead(textureAbs);
                tex = Texture2D.FromStream(_context.GraphicsDevice, stream);
                _levelPlacedTextureCache[textureAbs] = tex;
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Content", nameof(PlayingState), nameof(TryBuildPlacedVisual), "Failed to load placed visual texture", ex, new { textureAbs });
                return false;
            }
        }

        var pos = new Vector2(e.Position?.X ?? 0f, e.Position?.Y ?? 0f);
        var worldPos = pos * WorldRenderScale;

        var w = tex.Width * WorldRenderScale;
        var h = tex.Height * WorldRenderScale;
        var dest = new Rectangle(
            (int)MathF.Round(worldPos.X),
            (int)MathF.Round(worldPos.Y),
            (int)MathF.Round(w),
            (int)MathF.Round(h));

        visual = new LevelPlacedVisual(tex, dest);
        return true;
    }

    private static string? TryGetLevelKey(LevelConfig level)
    {
        // Prefer parsing from LevelBackground: Backgrounds/<LevelKey>/Background
        var levelBackground = level.LevelBackground ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(levelBackground))
        {
            var normalized = levelBackground.Replace('\\', '/');
            var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && string.Equals(parts[0], "Backgrounds", StringComparison.OrdinalIgnoreCase))
            {
                return parts[1];
            }
        }

        // Fallback: filename without extension.
        if (!string.IsNullOrWhiteSpace(level.SourceFilePath))
        {
            try
            {
                return Path.GetFileNameWithoutExtension(level.SourceFilePath);
            }
            catch (Exception ex)
            {
                StructuredLog.Error("Content", nameof(PlayingState), nameof(TryGetLevelKey), "Failed to compute level key from SourceFilePath", ex, new { level.SourceFilePath });
                return null;
            }
        }

        return null;
    }

    private static string? TryResolveLevelBackgroundAssetPath(string levelKey, string texturePath)
    {
        if (string.IsNullOrWhiteSpace(levelKey) || string.IsNullOrWhiteSpace(texturePath))
        {
            return null;
        }

        var normalized = texturePath.Replace('\\', '/').TrimStart('/');

        // Editor writes TexturePath without an extension (e.g. "Tiles/Floor01"), but tolerate extensions too.
        if (Path.HasExtension(normalized))
        {
            return FileContentLocator.TryResolveContentPath($"Backgrounds/{levelKey}/{normalized}");
        }

        // Prefer png, but allow jpg/jpeg as fallback.
        var png = FileContentLocator.TryResolveContentPath($"Backgrounds/{levelKey}/{normalized}.png");
        if (png != null && File.Exists(png))
        {
            return png;
        }

        var jpg = FileContentLocator.TryResolveContentPath($"Backgrounds/{levelKey}/{normalized}.jpg");
        if (jpg != null && File.Exists(jpg))
        {
            return jpg;
        }

        var jpeg = FileContentLocator.TryResolveContentPath($"Backgrounds/{levelKey}/{normalized}.jpeg");
        if (jpeg != null && File.Exists(jpeg))
        {
            return jpeg;
        }

        // If content is missing in output, still return the png candidate for consistent error behavior.
        return png;
    }

    private void DrawLevelPlacedTiles(SpriteBatch spriteBatch)
    {
        foreach (var v in _levelTiles)
        {
            spriteBatch.Draw(v.Texture, v.Destination, null, Color.White);
        }
    }

    private void DrawLevelPlacedObjects(SpriteBatch spriteBatch)
    {
        foreach (var v in _levelObjects)
        {
            spriteBatch.Draw(v.Texture, v.Destination, null, Color.White);
        }
    }

    private void DrawInteractionMessage(SpriteBatch spriteBatch)
    {
        if (_hudFont == null || _interactionMessageTimer <= 0f || string.IsNullOrWhiteSpace(_interactionMessage))
        {
            return;
        }

        var viewport = spriteBatch.GraphicsDevice.Viewport;
        const int scale = 2;
        var text = _interactionMessage;
        var size = _hudFont.MeasureString(text, scale);

        var x = (viewport.Width - size.X) / 2f;
        var y = 64f;

        // Simple shadow for readability.
        _hudFont.DrawString(spriteBatch, text, new Vector2(x + 2, y + 2), Color.Black, scale);
        _hudFont.DrawString(spriteBatch, text, new Vector2(x, y), Color.White, scale);
    }

    private void DisposeLevelPlacedVisuals()
    {
        _levelTiles.Clear();
        _levelObjects.Clear();
        _levelSolidColliders.Clear();
        _interactionVolumes.Clear();
        _playerOverlappingVolumes.Clear();

        foreach (var kvp in _levelPlacedTextureCache)
        {
            kvp.Value.Dispose();
        }

        _levelPlacedTextureCache.Clear();
    }

    private Rectangle ComputeLevelWorldBounds()
    {
        var authorW = LevelGridTilesWide * GridSize;
        var authorH = LevelGridTilesHigh * GridSize;
        return new Rectangle(
            x: 0,
            y: 0,
            width: (int)MathF.Round(authorW * WorldRenderScale),
            height: (int)MathF.Round(authorH * WorldRenderScale));
    }

    private float GetFloorSurfaceY()
    {
        if (!_useProceduralFloor)
        {
            // Align to top of the bottom tile row.
            return _levelWorldBounds.Bottom - GridSize * WorldRenderScale;
        }

        // Back-compat: fixed floor.
        return 680f;
    }

    private void BuildFloor()
    {
        DisposeTexture(ref _floorTileTexture);
        _floorTileScale = WorldRenderScale;

        var tilePath = TryPickFloorTilePath(_level);
        if (tilePath == null)
        {
            return;
        }

        try
        {
            using var stream = File.OpenRead(tilePath);
            _floorTileTexture = Texture2D.FromStream(_context.GraphicsDevice, stream);
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Content", nameof(PlayingState), nameof(BuildFloor), "Failed to load floor tile texture", ex, new { tilePath });
            _floorTileTexture?.Dispose();
            _floorTileTexture = null;
        }
    }

    private string? TryPickFloorTilePath(LevelConfig? level)
    {
        // Infer tiles folder from LevelBackground, which looks like: Backgrounds/Battleground01/Background
        var levelBackground = level?.LevelBackground ?? string.Empty;
        if (string.IsNullOrWhiteSpace(levelBackground))
        {
            return null;
        }

        var normalized = levelBackground.Replace('\\', '/');
        var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return null;
        }

        // Take first two segments: Backgrounds/<LevelName>
        var baseFolder = string.Join('/', parts.Take(2));
        var tilesRel = $"{baseFolder}/Tiles";
        var tilesDir = FileContentLocator.TryResolveContentPath(tilesRel);
        if (tilesDir == null || !Directory.Exists(tilesDir))
        {
            return null;
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(tilesDir, "*.png", SearchOption.TopDirectoryOnly);
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Content", nameof(PlayingState), nameof(TryPickFloorTilePath), "Failed to enumerate floor tile candidates", ex, new { tilesDir });
            return null;
        }

        if (files.Length == 0)
        {
            return null;
        }

        // Prefer anything that looks like floor/ground, otherwise pick the lowest numeric suffix, otherwise alphabetical.
        var floorLike = files.FirstOrDefault(f =>
        {
            var n = Path.GetFileNameWithoutExtension(f)?.ToLowerInvariant() ?? string.Empty;
            return n.Contains("floor") || n.Contains("ground") || n.Contains("grass") || n.Contains("stone");
        });
        if (floorLike != null)
        {
            return floorLike;
        }

        static int ExtractNumber(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path) ?? string.Empty;
            var m = Regex.Match(name, "(?<n>\\d+)$");
            return m.Success && int.TryParse(m.Groups["n"].Value, out var n) ? n : int.MaxValue;
        }

        return files
            .OrderBy(ExtractNumber)
            .ThenBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
            .First();
    }

    private void DrawFloor(SpriteBatch spriteBatch)
    {
        if (!_useProceduralFloor || _floorTileTexture == null)
        {
            return;
        }

        var viewport = _context.GraphicsDevice.Viewport;
        var cam = _context.Camera.Position;
        var zoom = _context.Camera.Zoom <= 0f ? 1f : _context.Camera.Zoom;

        var texW = _floorTileTexture.Width;
        var texH = _floorTileTexture.Height;
        if (texW <= 0 || texH <= 0)
        {
            return;
        }

        var scaledW = texW * _floorTileScale;
        var scaledH = texH * _floorTileScale;
        if (scaledW <= 0f || scaledH <= 0f)
        {
            return;
        }

        // Surface Y is where feet land; tile texture is drawn with its bottom aligned to the surface.
        var tileTopY = _floorSurfaceY - scaledH;

        var startX = (int)MathF.Floor((cam.X - 0f) / scaledW) - 2;
        // Viewport size is in screen pixels; convert to world units under camera zoom.
        var visibleWorldWidth = viewport.Width / zoom;
        var endX = (int)MathF.Floor((cam.X + visibleWorldWidth) / scaledW) + 2;

        for (var x = startX; x <= endX; x++)
        {
            var worldX = x * scaledW;
            spriteBatch.Draw(
                _floorTileTexture,
                destinationRectangle: new Rectangle((int)MathF.Round(worldX), (int)MathF.Round(tileTopY), (int)MathF.Ceiling(scaledW), (int)MathF.Ceiling(scaledH)),
                sourceRectangle: null,
                color: Color.White);
        }
    }

    private void DisposeEnemyVisuals()
    {
        foreach (var kvp in _enemyVisuals)
        {
            kvp.Value.Texture.Dispose();
        }

        _enemyVisuals.Clear();
    }

    private static string? TryResolvePlayerCharacterFolder(PlayerCharacter character)
    {
        var folderName = character switch
        {
            PlayerCharacter.Biker => "1 Biker",
            PlayerCharacter.Punk => "2 Punk",
            PlayerCharacter.Cyborg => "3 Cyborg",
            _ => "1 Biker"
        };

        return FileContentLocator.TryResolveContentPath($"Player/Characters/{folderName}");
    }

    private void BuildBackground()
    {
        _background?.Dispose();

        if (_level != null && RandomBackgroundAssembler.TryBuildFromBackgroundPath(_context.GraphicsDevice, _level.LevelBackground, out var levelBg))
        {
            _background = levelBg;
            return;
        }

        if (RandomBackgroundAssembler.TryBuild(_context.GraphicsDevice, out var bg))
        {
            _background = bg;
            return;
        }

        _background = new ParallaxBackground();

        var gradient = ProceduralSpriteBuilder.CreateGradientBackground(_context.GraphicsDevice);
        var clouds = ProceduralSpriteBuilder.CreateParallaxClouds(_context.GraphicsDevice);
        var city = ProceduralSpriteBuilder.CreateCityLayer(_context.GraphicsDevice);
        var pipes = ProceduralSpriteBuilder.CreateForegroundPipes(_context.GraphicsDevice);

        _background.AddLayer(gradient, scrollFactor: 0.02f, baseOffset: Vector2.Zero, tint: Color.White);
        _background.AddLayer(clouds, scrollFactor: 0.08f, baseOffset: new Vector2(0f, -10f), tint: Color.White);
        _background.AddLayer(city, scrollFactor: 0.18f, baseOffset: new Vector2(0f, 0f), tint: Color.White, alignToBottom: true);
        _background.AddLayer(pipes, scrollFactor: 0.30f, baseOffset: new Vector2(0f, 0f), tint: Color.White, alignToBottom: true);
    }

    private void TryPlayLevelMusic()
    {
        if (_level == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_level.LevelMusic))
        {
            return;
        }

        var resolved = FileContentLocator.TryResolveContentPath(_level.LevelMusic);
        if (resolved != null)
        {
            _context.SoundManager.PlaySongFromFile(resolved, loop: true);
        }
    }

    private Texture2D CreateSolidTexture(Color color, int width, int height)
    {
        var texture = new Texture2D(_context.GraphicsDevice, width, height);
        var data = new Color[width * height];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = color;
        }

        texture.SetData(data);
        return texture;
    }

    private void CompleteLevel()
    {
        if (_world == null)
        {
            return;
        }

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(CompleteLevel), "Level complete", new
        {
            levelOrder = _level?.LevelOrder,
            levelName = _level?.LevelName,
            score = _score,
            lives = _lives,
            enemiesKilled = _world.ActiveEnemyCount
        }, _world.Player.Id.ToString());

        // Unlock the next level (if any) and set it as the new current "Continue" target.
        var levels = LevelCatalog.LoadAllLevels();
        LevelConfig? next = null;
        if (_level != null)
        {
            next = levels.FirstOrDefault(l => l.LevelOrder == _level.LevelOrder + 1);
        }

        if (next != null)
        {
            LevelCatalog.TrySetLevelAvaiable(next, true);
            LevelCatalog.TrySetCurrentLevel(next);

            StructuredLog.Info("Persistence", nameof(PlayingState), nameof(CompleteLevel), "Next level unlocked and set current", new
            {
                nextOrder = next.LevelOrder,
                nextName = next.LevelName
            }, _world.Player.Id.ToString());
        }
        else
        {
            // No next level: clear current so Continue doesn't point to a non-existent progression.
            LevelCatalog.TryClearCurrentLevel();

            StructuredLog.Info("Persistence", nameof(PlayingState), nameof(CompleteLevel), "No next level; cleared current", new
            {
                levelOrder = _level?.LevelOrder,
                levelName = _level?.LevelName
            }, _world.Player.Id.ToString());
        }

        // Stop level music and return to level select.
        _context.SoundManager.StopSong();
        StructuredLog.Info("UI", nameof(PlayingState), nameof(CompleteLevel), "Transition to LevelSelectState", null, _world.Player.Id.ToString());
        _stateManager.Change(new LevelSelectState(_context, _stateManager));
    }

    private void DisposeTexture(ref Texture2D? texture)
    {
        if (texture != null)
        {
            texture.Dispose();
            texture = null;
        }
    }

    // Note: Gameplay HUD uses PixelFont so it works without the MonoGame content pipeline.
}
