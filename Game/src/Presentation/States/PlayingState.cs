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
    private PixelFont? _hudFont;
    private Player? _player;
    private int _score;
    private int _lives;
    private int _enemiesKilled;
    private int _enemiesRequired;
    private bool _isGameOver;
    private Vector2 _spawnPoint;
    private ParallaxBackground? _background;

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
        _enemiesKilled = 0;
        _enemiesRequired = GetEnemyKillRequirement(_level);

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(OnEnter), "Level start", new
        {
            levelOrder = _level?.LevelOrder,
            levelName = _level?.LevelName,
            enemiesRequired = _enemiesRequired,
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
        _player = new Player(_playerTexture!, _spawnPoint, _context.InputService, _bulletFactory);

        _player.WorldBounds = _levelWorldBounds;
        _player.UseGroundPlane = _useProceduralFloor;
        _player.GroundLevel = floorY;

        ApplyPlayerEquipment(force: true);
        _player.BulletFired += OnPlayerBulletFired;

        _particleSystem = new ParticleSystem(_pixelTexture!);
        _powerUpSystem = new PowerUpSystem(_powerUpTexture!);
        _enemyFactory = new EnemyFactory(() => _player.Position, _bulletFactory, _enemyVisuals, _enemyFallbackVisual!);
        _enemyFactory.DefaultFloorY = floorY;
        var waveManager = new WaveManager(_enemyFactory);
        waveManager.LoadWaves(CreateWavesFromLevelConfig(_level));

        _hitPause = new HitPauseController();
        _world = new GameWorld(_context.CollisionSystem, _context.AnimationSystem, waveManager, _powerUpSystem, _particleSystem, _hitPause);
        _world.SetWorldBounds(_levelWorldBounds);
        _world.ScoreAwarded += OnScoreAwarded;
        _world.EnemyDefeated += OnEnemyDefeated;
        _world.EnemyDamaged += OnEnemyDamaged;
        _world.PlayerDamaged += OnPlayerDamaged;
        _world.PowerUpApplied += OnPowerUpApplied;
        _world.LoadLevel(_player, staticColliders: _levelSolidColliders);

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
            enemiesKilled = _enemiesKilled,
            enemiesRequired = _enemiesRequired
        }, _player?.Id.ToString());

        // Reset zoom so other states (menus) behave normally.
        _context.Camera.SetZoom(1f);

        if (_world != null)
        {
            _world.ScoreAwarded -= OnScoreAwarded;
            _world.EnemyDefeated -= OnEnemyDefeated;
            _world.EnemyDamaged -= OnEnemyDamaged;
            _world.PlayerDamaged -= OnPlayerDamaged;
            _world.PowerUpApplied -= OnPowerUpApplied;
        }

        if (_player != null)
        {
            _player.BulletFired -= OnPlayerBulletFired;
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
                enemiesKilled = _enemiesKilled,
                enemiesRequired = _enemiesRequired
            }, _world.Player.Id.ToString());
        }

        ApplyPlayerEquipmentIfNeeded();

        _world.Update(gameTime);
        _context.Camera.SetTarget(_world.Player.Position);
        _context.Camera.Update(gameTime);
        _context.Camera.ClampToWorldBounds(_levelWorldBounds);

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

            var progressPercent = 0;
            if (_enemiesRequired > 0)
            {
                var ratio = _enemiesKilled / (float)_enemiesRequired;
                progressPercent = (int)MathHelper.Clamp(ratio * 100f, 0f, 100f);
            }

            _hud.Draw(spriteBatch, _world.Player, _lives, levelName, progressPercent, pauseHint);

            if (_context.Settings.ShowFps && _hudFont != null)
            {
                var viewport = _context.GraphicsDevice.Viewport;
                var p = _world.Player;
                var f = p.Animator?.CurrentFrame ?? Rectangle.Empty;
                var debug = $"Player: {p.DebugState} | Clip: {p.DebugClip} | Grounded: {(p.DebugIsGrounded ? "Y" : "N")} | Tex: {p.Texture.Width}x{p.Texture.Height} | Frame: {f.X},{f.Y},{f.Width},{f.Height}";
                var size = _hudFont.MeasureString(debug, 2);
                var margin = 18f;
                var pos = new Vector2(viewport.Width - size.X - margin, viewport.Height - size.Y - margin);
                _hudFont.DrawString(spriteBatch, debug, pos, Color.Black, 2);
            }

            spriteBatch.End();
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
        _context.SoundManager.PlaySoundEffect("enemy_down");
        _context.Camera.Shake(8f, 0.2f);

        StructuredLog.Info("Gameplay", nameof(PlayingState), nameof(OnEnemyDefeated), "Enemy defeated event", new
        {
            position = new { x = position.X, y = position.Y },
            enemiesKilled = _enemiesKilled,
            enemiesRequired = _enemiesRequired
        }, _player?.Id.ToString());

        if (_enemiesRequired > 0)
        {
            _enemiesKilled = Math.Min(_enemiesKilled + 1, _enemiesRequired);
            if (_enemiesKilled >= _enemiesRequired)
            {
                CompleteLevel();
            }
        }
    }

    private void OnEnemyDamaged(Vector2 position)
    {
        _context.Camera.Shake(4f, 0.08f);
    }

    private void OnPlayerDamaged(Vector2 direction)
    {
        _context.SoundManager.PlaySoundEffect("player_hit");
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
        _context.SoundManager.PlaySoundEffect("player_shoot");

        if (StructuredLog.ShouldLogEveryNFrames("Audio.PlayerShoot", 10))
        {
            StructuredLog.Debug("Audio", nameof(PlayingState), nameof(OnPlayerBulletFired), "Player shoot SFX", new { bulletId = bullet.Id.ToString() }, _player?.Id.ToString());
        }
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
                var spritesDir = FileContentLocator.TryResolveContentPath("Player/Sprites");
                if (spritesDir != null && PlayerSpriteSheetBuilder.TryBuildFromFolder(_context.GraphicsDevice, spritesDir, out var playerTex))
                {
                    _playerTexture = playerTex;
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
        LoadEnemyVisualsForLevel(_level);
        _powerUpTexture = CreateSolidTexture(Color.LightGreen, 16, 16);

        // Bullet sheet exists; we still use small textures for bullets.
        _playerBulletTexture = CreateSolidTexture(Color.Yellow, 8, 3);
        _enemyBulletTexture = CreateSolidTexture(Color.OrangeRed, 7, 3);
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

    private void DisposeLevelPlacedVisuals()
    {
        _levelTiles.Clear();
        _levelObjects.Clear();
        _levelSolidColliders.Clear();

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

    private void LoadEnemyVisualsForLevel(LevelConfig? level)
    {
        var ids = GetEnemyIds(level);
        if (ids.Count == 0)
        {
            ids.Add(1);
        }

        foreach (var enemyId in ids)
        {
            if (_enemyVisuals.ContainsKey(enemyId))
            {
                continue;
            }

            if (EnemyVisualBuilder.TryBuild(_context.GraphicsDevice, enemyId, out var visual) && visual != null)
            {
                _enemyVisuals[enemyId] = visual;
            }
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

    private IEnumerable<WaveDefinition> CreateWavesFromLevelConfig(LevelConfig? level)
    {
        // Convert the JSON requirements into deterministic waves until all required enemies are spawned.
        // If JSON is missing/invalid, default to a small set.
        var remaining = BuildRemainingCounts(level);
        if (remaining.Count == 0)
        {
            remaining[1] = 10;
        }

        var y = _floorSurfaceY - GridSize * WorldRenderScale;
        var spawnPoints = new[]
        {
            new Vector2(520f, y),
            new Vector2(720f, y),
            new Vector2(820f, y),
            new Vector2(400f, y),
            new Vector2(900f, y),
            new Vector2(650f, y)
        };

        var pointIndex = 0;
        const int spawnsPerWave = 3;
        const float delayAfterWave = 3.5f;

        while (TotalRemaining(remaining) > 0)
        {
            var spawns = new List<EnemySpawn>(spawnsPerWave);
            for (var i = 0; i < spawnsPerWave && TotalRemaining(remaining) > 0; i++)
            {
                var enemyId = PickNextEnemyId(remaining);
                if (enemyId <= 0)
                {
                    break;
                }

                remaining[enemyId]--;
                var pos = spawnPoints[pointIndex % spawnPoints.Length];
                pointIndex++;
                spawns.Add(new EnemySpawn(enemyId, pos));
            }

            if (spawns.Count > 0)
            {
                yield return new WaveDefinition(delayAfterWave, spawns);
            }
        }
    }

    private static Dictionary<int, int> BuildRemainingCounts(LevelConfig? level)
    {
        var result = new Dictionary<int, int>();
        if (level?.EnemiesToKill == null)
        {
            return result;
        }

        foreach (var req in level.EnemiesToKill)
        {
            if (req == null)
            {
                continue;
            }

            if (req.EnemyId <= 0 || req.Count <= 0)
            {
                continue;
            }

            if (result.TryGetValue(req.EnemyId, out var existing))
            {
                result[req.EnemyId] = existing + req.Count;
            }
            else
            {
                result[req.EnemyId] = req.Count;
            }
        }

        return result;
    }

    private static int TotalRemaining(Dictionary<int, int> remaining)
    {
        var total = 0;
        foreach (var kvp in remaining)
        {
            if (kvp.Value > 0)
            {
                total += kvp.Value;
            }
        }

        return total;
    }

    private static int PickNextEnemyId(Dictionary<int, int> remaining)
    {
        // Deterministic pick: first id with remaining > 0 in sorted order.
        foreach (var id in remaining.Keys.OrderBy(k => k))
        {
            if (remaining[id] > 0)
            {
                return id;
            }
        }

        return -1;
    }

    private static int GetEnemyKillRequirement(LevelConfig? level)
    {
        if (level?.EnemiesToKill == null || level.EnemiesToKill.Count == 0)
        {
            return 0;
        }

        var total = 0;
        foreach (var req in level.EnemiesToKill)
        {
            if (req == null)
            {
                continue;
            }

            if (req.Count > 0)
            {
                total += req.Count;
            }
        }

        return Math.Max(0, total);
    }

    private static HashSet<int> GetEnemyIds(LevelConfig? level)
    {
        var ids = new HashSet<int>();
        if (level?.EnemiesToKill == null)
        {
            return ids;
        }

        foreach (var req in level.EnemiesToKill)
        {
            if (req != null && req.EnemyId > 0)
            {
                ids.Add(req.EnemyId);
            }
        }

        return ids;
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
            enemiesKilled = _enemiesKilled,
            enemiesRequired = _enemiesRequired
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
