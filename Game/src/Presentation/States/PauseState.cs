using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BlipBlopClone.Core;
using BlipBlopClone.Core.States;
using BlipBlopClone.Presentation.UI;
using BlipBlopClone.Core.Levels;
using BlipBlopClone.Content;
using BlipBlopClone.Core.Player;
using BlipBlopClone.Services.Diagnostics;
using System;
using Common.Graphics;
using Common.Player;

namespace BlipBlopClone.Presentation.States;

/// <summary>
/// Simple pause overlay rendered on top of the playing state. Pops itself when pause is pressed again.
/// </summary>
public sealed class PauseState : IGameState
{
    private readonly GameContext _context;
    private readonly GameStateManager _stateManager;
    private readonly LevelConfig? _level;
    private Texture2D? _overlayTexture;
    private PixelFont? _font;
    private AnimatedGifTexture? _saveGif;
    private SaveFeedbackPhase _saveFeedbackPhase;
    private double _saveFeedbackTimeRemaining;
    private string? _pendingStatusText;
    private int _selectedIndex;
    private bool _suppressInputOnce;
    private string? _statusText;
    private const int OptionCount = 5;
    private PlayerGunConfig[] _guns = System.Array.Empty<PlayerGunConfig>();
    private int _gunIndex;

    private enum SaveFeedbackPhase
    {
        None,
        ShowingGif,
        ShowingLabel,
        Cooldown
    }

    public PauseState(GameContext context, GameStateManager stateManager, LevelConfig? level)
    {
        _context = context;
        _stateManager = stateManager;
        _level = level;
    }

    public void OnEnter()
    {
        StructuredLog.Info("UI", nameof(PauseState), nameof(OnEnter), "Enter PauseState", new
        {
            levelOrder = _level?.LevelOrder,
            levelName = _level?.LevelName
        });

        _overlayTexture = new Texture2D(_context.GraphicsDevice, 1, 1);
        _overlayTexture.SetData(new[] { new Color(0, 0, 0, 200) });
        _font = new PixelFont(_context.GraphicsDevice);
        _saveGif?.Dispose();
        _saveGif = null;
        _saveFeedbackPhase = SaveFeedbackPhase.None;
        _saveFeedbackTimeRemaining = 0;
        _pendingStatusText = null;

        TryLoadSaveGif();

        _selectedIndex = 0;
        _suppressInputOnce = true;
        _statusText = null;

        _guns = PlayerEquipmentCatalog.GetConfiguredGuns(enabledOnly: true).ToArray();
        _gunIndex = GetInitialGunIndex(_guns, _context.Settings.PlayerGun);

        // If nothing selected yet but guns exist, pick the first one so the label isn't empty.
        if (_guns.Length > 0 && string.IsNullOrWhiteSpace(_context.Settings.PlayerGun))
        {
            _context.Settings.PlayerGun = _guns[_gunIndex].Path;
            PlayerProgressCatalog.TrySaveSettings(_context.Settings);

            StructuredLog.Info("UI", nameof(PauseState), nameof(OnEnter), "Default gun selected", new
            {
                gunPath = _context.Settings.PlayerGun
            });
        }
    }

    public void OnExit()
    {
        StructuredLog.Info("UI", nameof(PauseState), nameof(OnExit), "Exit PauseState");
        _overlayTexture?.Dispose();
        _overlayTexture = null;

        _saveGif?.Dispose();
        _saveGif = null;

        _font?.Dispose();
        _font = null;
    }

    public void Update(GameTime gameTime)
    {
        var dt = gameTime.ElapsedGameTime.TotalSeconds;

        UpdateSaveFeedback(dt);

        if (_suppressInputOnce)
        {
            // Avoid immediately closing the pause menu from the same ESC keypress that opened it.
            _suppressInputOnce = false;
            return;
        }

        if (_context.InputService.IsMenuUpPressed())
        {
            _selectedIndex = (_selectedIndex - 1 + OptionCount) % OptionCount;
            StructuredLog.Debug("UI", nameof(PauseState), nameof(Update), "Menu selection changed", new { selectedIndex = _selectedIndex, label = GetOptionLabel(_selectedIndex) });
        }

        if (_context.InputService.IsMenuDownPressed())
        {
            _selectedIndex = (_selectedIndex + 1) % OptionCount;
            StructuredLog.Debug("UI", nameof(PauseState), nameof(Update), "Menu selection changed", new { selectedIndex = _selectedIndex, label = GetOptionLabel(_selectedIndex) });
        }

        if (_context.InputService.IsMenuSelectPressed())
        {
            StructuredLog.Info("UI", nameof(PauseState), nameof(Update), "Menu select", new { selectedIndex = _selectedIndex, label = GetOptionLabel(_selectedIndex) });
            switch (_selectedIndex)
            {
                case 0:
                    _stateManager.Pop();
                    break;
                case 1:
                    CycleGun();
                    break;
                case 2:
                    {
                        // Save is disabled while we show the GIF/label and during cooldown.
                        if (IsSaveDisabled())
                        {
                            StructuredLog.Warn("UI", nameof(PauseState), nameof(Update), "Save selected but disabled", new { phase = _saveFeedbackPhase.ToString() });
                            break;
                        }

                        var ok = LevelCatalog.TrySetCurrentLevel(_level);

                        StructuredLog.Info("Persistence", nameof(PauseState), nameof(Update), "Save checkpoint", new
                        {
                            success = ok,
                            levelOrder = _level?.LevelOrder,
                            levelName = _level?.LevelName
                        });

                        _pendingStatusText = ok
                            ? _context.Localization.T("pause.saved")
                            : _context.Localization.T("pause.saveFailed");

                        // Sequence:
                        // 1) GIF for >=2s
                        // 2) Label for 1s
                        // 3) Save stays disabled for 1s more
                        _statusText = null;
                        _saveFeedbackPhase = SaveFeedbackPhase.ShowingGif;
                        _saveFeedbackTimeRemaining = 2.0;
                        break;
                    }
                case 3:
                    // Remove pause, then replace gameplay with the intro menu.
                    _stateManager.Pop();
                    _stateManager.Change(new IntroMenuState(_context, _stateManager));

                    StructuredLog.Info("UI", nameof(PauseState), nameof(Update), "Exit to main menu");
                    break;
                case 4:
                    StructuredLog.Warn("UI", nameof(PauseState), nameof(Update), "Exit game requested");
                    _context.ExitGame();
                    break;
            }
        }

        // ESC resumes (or acts as "back").
        if (_context.InputService.IsMenuBackPressed())
        {
            StructuredLog.Info("UI", nameof(PauseState), nameof(Update), "Back/Resume", new { selectedIndex = _selectedIndex });
            _stateManager.Pop();
        }
    }

    public void Draw(GameTime gameTime)
    {
        var spriteBatch = _context.SpriteBatch;
        spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        spriteBatch.Draw(_overlayTexture!, destinationRectangle: new Rectangle(0, 0, _context.GraphicsDevice.Viewport.Width, _context.GraphicsDevice.Viewport.Height), color: Color.White);

        if (_font != null)
        {
            var viewport = _context.GraphicsDevice.Viewport;
            var title = _context.Localization.T("pause.title");
            var titleScale = 4;
            var titleSize = _font.MeasureString(title, titleScale);
            _font.DrawString(spriteBatch, title, new Vector2((viewport.Width - titleSize.X) / 2f, 120f), Color.White, titleScale);

            var hint = _context.Localization.T("hint.upDownEnterEscResume");
            _font.DrawString(spriteBatch, hint, new Vector2(18f, viewport.Height - 40f), Color.LightGray, 2);

            if (!string.IsNullOrWhiteSpace(_statusText))
            {
                const int pad = 16;
                const int scale = 2;
                var size = _font.MeasureString(_statusText, scale);
                var pos = new Vector2(viewport.Width - size.X - pad, viewport.Height - size.Y - pad);
                _font.DrawString(spriteBatch, _statusText, pos, Color.LightGray, scale);
            }

            var baseY = 260f;
            for (var i = 0; i < OptionCount; i++)
            {
                var option = GetOptionLabel(i);
                var scale = 3;
                var isSave = i == 2;
                var isSaveDisabled = isSave && IsSaveDisabled();
                var color = isSaveDisabled
                    ? (i == _selectedIndex ? Color.DarkGray : Color.Gray)
                    : (i == _selectedIndex ? Color.Yellow : Color.White);
                var size = _font.MeasureString(option, scale);
                var pos = new Vector2((viewport.Width - size.X) / 2f, baseY + i * 52f);
                _font.DrawString(spriteBatch, option, pos, color, scale);
            }
        }

        if (_saveGif != null && _saveFeedbackPhase == SaveFeedbackPhase.ShowingGif)
        {
            var viewport = _context.GraphicsDevice.Viewport;
            const int pad = 16;
            const float scale = 2f;
            var w = _saveGif.Width * scale;
            var h = _saveGif.Height * scale;
            var pos = new Vector2(viewport.Width - w - pad, viewport.Height - h - pad);
            spriteBatch.Draw(_saveGif.CurrentFrame, pos, null, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        spriteBatch.End();
    }

    private void TryLoadSaveGif()
    {
        try
        {
            var dir = FileContentLocator.TryResolveContentPath("Loading");
            if (dir == null || !Directory.Exists(dir))
            {
                return;
            }

            var gifs = Directory.GetFiles(dir, "*.gif", SearchOption.TopDirectoryOnly);
            if (gifs.Length == 0)
            {
                return;
            }

            _saveGif = AnimatedGifTexture.LoadFromFile(_context.GraphicsDevice, gifs[0]);
        }
        catch (Exception ex)
        {
            StructuredLog.Error("Content", nameof(PauseState), nameof(TryLoadSaveGif), "Failed to load save GIF", ex);
            _saveGif?.Dispose();
            _saveGif = null;
        }
    }

    private bool IsSaveDisabled()
    {
        return _saveFeedbackPhase != SaveFeedbackPhase.None;
    }

    private void UpdateSaveFeedback(double dt)
    {
        if (_saveFeedbackPhase == SaveFeedbackPhase.None)
        {
            return;
        }

        _saveFeedbackTimeRemaining -= dt;
        if (_saveFeedbackTimeRemaining > 0)
        {
            if (_saveFeedbackPhase == SaveFeedbackPhase.ShowingGif)
            {
                _saveGif?.Update((float)dt);
            }
            return;
        }

        // Phase transition.
        switch (_saveFeedbackPhase)
        {
            case SaveFeedbackPhase.ShowingGif:
                _saveFeedbackPhase = SaveFeedbackPhase.ShowingLabel;
                _saveFeedbackTimeRemaining = 1.0;
                _statusText = _pendingStatusText;
                _pendingStatusText = null;
                break;

            case SaveFeedbackPhase.ShowingLabel:
                _saveFeedbackPhase = SaveFeedbackPhase.Cooldown;
                _saveFeedbackTimeRemaining = 1.0;
                _statusText = null;
                break;

            case SaveFeedbackPhase.Cooldown:
                _saveFeedbackPhase = SaveFeedbackPhase.None;
                _saveFeedbackTimeRemaining = 0;
                _statusText = null;
                _pendingStatusText = null;
                break;

            default:
                _saveFeedbackPhase = SaveFeedbackPhase.None;
                _saveFeedbackTimeRemaining = 0;
                _statusText = null;
                _pendingStatusText = null;
                break;
        }
    }

    private string GetOptionLabel(int index)
    {
        return index switch
        {
            0 => _context.Localization.T("pause.resume"),
            1 => FormatGunLine(),
            2 => _context.Localization.T("pause.save"),
            3 => _context.Localization.T("pause.mainMenu"),
            4 => _context.Localization.T("pause.quit"),
            _ => string.Empty
        };
    }

    private string FormatGunLine()
    {
        var label = _context.Localization.T("pause.gun");
        var selectedPath = _context.Settings.PlayerGun;
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return $"{label}: -";
        }

        if (PlayerEquipmentCatalog.TryGetGunByPath(selectedPath, out var gun) && gun != null)
        {
            return $"{label}: {gun.Name}";
        }

        // If settings reference a gun that is no longer enabled, show a fallback label.
        var fallback = System.IO.Path.GetFileNameWithoutExtension(selectedPath) ?? selectedPath;
        return $"{label}: {fallback}";
    }

    private void CycleGun()
    {
        if (_guns.Length == 0)
        {
            _statusText = _context.Localization.T("pause.noGuns");
            return;
        }

        _gunIndex = (_gunIndex + 1) % _guns.Length;
        _context.Settings.PlayerGun = _guns[_gunIndex].Path;
        PlayerProgressCatalog.TrySaveSettings(_context.Settings);
        _statusText = null;
    }

    private static int GetInitialGunIndex(PlayerGunConfig[] guns, string? selected)
    {
        if (guns.Length == 0)
        {
            return 0;
        }

        if (string.IsNullOrWhiteSpace(selected))
        {
            return 0;
        }

        for (var i = 0; i < guns.Length; i++)
        {
            if (string.Equals(guns[i].Path, selected, System.StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return 0;
    }
}
