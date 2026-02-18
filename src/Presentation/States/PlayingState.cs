using System.Collections.Generic;
using System.IO;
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

namespace BlipBlopClone.Presentation.States;

public sealed class PlayingState : IGameState
{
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
    private Texture2D? _patrolTexture;
    private Texture2D? _chargerTexture;
    private Texture2D? _turretTexture;
    private Texture2D? _powerUpTexture;
    private Texture2D? _playerBulletTexture;
    private Texture2D? _enemyBulletTexture;
    private Texture2D? _pixelTexture;
    private PixelFont? _hudFont;
    private Player? _player;
    private int _score;
    private int _lives;
    private bool _isGameOver;
    private readonly Vector2 _spawnPoint = new(96f, 620f);
    private ParallaxBackground? _background;

    public PlayingState(GameContext context, GameStateManager stateManager, LevelConfig? level)
    {
        _context = context;
        _stateManager = stateManager;
        _level = level;
    }

    public void OnEnter()
    {
        _score = 0;
        // Lives are shared across all levels and persisted.
        _lives = Math.Clamp(PlayerProgressCatalog.Current.Lives, 0, 99);
        _isGameOver = false;

        TryPlayLevelMusic();

        CreateRuntimeTextures();
        _hudFont?.Dispose();
        _hudFont = new PixelFont(_context.GraphicsDevice);
        _hud = new HudRenderer(_hudFont, _context.Localization);

        _bulletFactory = new BulletFactory(_playerBulletTexture!, _enemyBulletTexture!);
        _player = new Player(_playerTexture!, _spawnPoint, _context.InputService, _bulletFactory);
        ApplyPlayerEquipment(force: true);
        _player.BulletFired += OnPlayerBulletFired;

        _particleSystem = new ParticleSystem(_pixelTexture!);
        _powerUpSystem = new PowerUpSystem(_powerUpTexture!);
        _enemyFactory = new EnemyFactory(() => _player.Position, _bulletFactory, _patrolTexture!, _chargerTexture!, _turretTexture!);
        var waveManager = new WaveManager(_enemyFactory);
        waveManager.LoadWaves(CreateWaves());

        _hitPause = new HitPauseController();
        _world = new GameWorld(_context.CollisionSystem, _context.AnimationSystem, waveManager, _powerUpSystem, _particleSystem, _hitPause);
        _world.ScoreAwarded += OnScoreAwarded;
        _world.EnemyDefeated += OnEnemyDefeated;
        _world.EnemyDamaged += OnEnemyDamaged;
        _world.PlayerDamaged += OnPlayerDamaged;
        _world.PowerUpApplied += OnPowerUpApplied;
        _world.LoadLevel(_player);
    }

    public void OnExit()
    {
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
        DisposeTexture(ref _patrolTexture);
        DisposeTexture(ref _chargerTexture);
        DisposeTexture(ref _turretTexture);
        DisposeTexture(ref _powerUpTexture);
        DisposeTexture(ref _playerBulletTexture);
        DisposeTexture(ref _enemyBulletTexture);
        DisposeTexture(ref _pixelTexture);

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

        ApplyPlayerEquipmentIfNeeded();

        _world.Update(gameTime);
        _context.Camera.SetTarget(_world.Player.Position);
        _context.Camera.Update(gameTime);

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
            _background.Draw(spriteBatch, _context.Camera.Position);
            spriteBatch.End();
        }

        spriteBatch.Begin(transformMatrix: _context.Camera.GetViewMatrix(), samplerState: SamplerState.PointClamp);
        _world.Draw(spriteBatch);
        spriteBatch.End();

        if (_hud != null)
        {
            spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            var levelName = _level?.LevelName;
            if (string.IsNullOrWhiteSpace(levelName))
            {
                levelName = _context.Localization.T("level.unknown", "Level");
            }

            var pauseHint = _context.Localization.T("hud.pauseHint", "PAUSE: ESC");

            var totalWaves = _world.WaveManager.TotalWaves;
            var progressPercent = 0;
            if (totalWaves > 0)
            {
                var ratio = _world.WaveManager.CurrentWave / (float)totalWaves;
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

        _lives--;
        PlayerProgressCatalog.TrySetLives(_lives);
        if (_lives > 0)
        {
            _world.Player.Respawn(_spawnPoint);
            _context.Camera.Shake(6f, 0.2f);
            _hitPause?.Reset();
        }
        else
        {
            _isGameOver = true;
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
        _score += points;
    }

    private void OnEnemyDefeated(Vector2 position)
    {
        _context.SoundManager.PlaySoundEffect("enemy_down");
        _context.Camera.Shake(8f, 0.2f);
    }

    private void OnEnemyDamaged(Vector2 position)
    {
        _context.Camera.Shake(4f, 0.08f);
    }

    private void OnPlayerDamaged(Vector2 direction)
    {
        _context.SoundManager.PlaySoundEffect("player_hit");
        _context.Camera.Shake(6f, 0.18f);
    }

    private void OnPowerUpApplied(PowerUpType type)
    {
        _context.SoundManager.PlaySoundEffect("power_up");
    }

    private void OnPlayerBulletFired(Bullet bullet)
    {
        _context.SoundManager.PlaySoundEffect("player_shoot");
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
        catch
        {
            _playerTexture?.Dispose();
            _playerTexture = null;
        }

        _playerTexture ??= ProceduralSpriteBuilder.CreatePlayerSheet(_context.GraphicsDevice);

        // Keep enemies/powerups/bullets procedural for now.
        // Enemy sheet exists, but enemies currently treat their texture size as their sprite; keep simple sized textures.
        _patrolTexture = CreateSolidTexture(Color.DarkRed, 24, 32);
        _chargerTexture = CreateSolidTexture(Color.Firebrick, 26, 34);
        _turretTexture = CreateSolidTexture(Color.DarkSlateBlue, 28, 28);
        _powerUpTexture = CreateSolidTexture(Color.LightGreen, 16, 16);

        // Bullet sheet exists; we still use small textures for bullets.
        _playerBulletTexture = CreateSolidTexture(Color.Yellow, 8, 3);
        _enemyBulletTexture = CreateSolidTexture(Color.OrangeRed, 7, 3);
        _pixelTexture = CreateSolidTexture(Color.White, 1, 1);

        BuildBackground();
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

    private IEnumerable<WaveDefinition> CreateWaves()
    {
        yield return new WaveDefinition(3f, new[]
        {
            new EnemySpawn(EnemyType.Patrol, new Vector2(520f, 620f)),
            new EnemySpawn(EnemyType.Patrol, new Vector2(720f, 620f))
        });

        yield return new WaveDefinition(4f, new[]
        {
            new EnemySpawn(EnemyType.Charger, new Vector2(600f, 620f)),
            new EnemySpawn(EnemyType.Patrol, new Vector2(820f, 620f)),
            new EnemySpawn(EnemyType.Patrol, new Vector2(400f, 620f))
        });

        yield return new WaveDefinition(5f, new[]
        {
            new EnemySpawn(EnemyType.Turret, new Vector2(900f, 580f)),
            new EnemySpawn(EnemyType.Charger, new Vector2(500f, 620f)),
            new EnemySpawn(EnemyType.Patrol, new Vector2(650f, 620f))
        });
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
