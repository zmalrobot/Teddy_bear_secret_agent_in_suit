using FontStashSharp;
using KillTheBrainrot.LevelEditor.Editor.Ui;
using KillTheBrainrot.LevelEditor.Models;
using KillTheBrainrot.LevelEditor.Rendering;
using KillTheBrainrot.LevelEditor.Serialization;
using KillTheBrainrot.LevelEditor.Services;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System.Text.RegularExpressions;

namespace KillTheBrainrot.LevelEditor.Editor;

public sealed class EditorApp : IDisposable
{
    private GameWindow? _window;
    private GraphicsDevice? _gd;

    private readonly InputState _input = new();

    private PrimitiveRenderer? _primitives;
    private TextureCache? _textures;
    private DynamicSpriteFont? _font;

    private object? _focusedControl;

    private bool _chooseContentRootRequested;

    private readonly EditorUserSettingsStore _settingsStore = new();
    private readonly EditorUserSettings _settings;
    private EditorPaths _paths;
    private string _contentRootBuffer;
    private readonly LevelJsonSerializer _serializer = new();
    private LevelDiscoveryService? _levelDiscovery;
    private AssetDiscoveryService? _assetDiscovery;
    private LevelCreationService? _levelCreation;

    private bool _autoContentRootAttempted;

    private List<string> _levelKeys = new();
    private int _selectedLevelIndex = 0;
    private bool _levelDropdownOpen;
    private int _levelDropdownScroll;

    private bool _showColliders = true;
    private bool _showGrid = true;
    private const int GridSize = 32;
    private const int LevelGridTilesWide = 350;
    private const int LevelGridTilesHigh = 30;
    private const int PlayerFrameSize = 128;
    private const int PlayerWidth = 32;
    private const int PlayerHeight = 64;

    private LevelModel? _level;
    private string? _loadedLevelKey;

    private IReadOnlyList<AssetItem> _tileAssets = Array.Empty<AssetItem>();
    private IReadOnlyList<AssetItem> _objectAssets = Array.Empty<AssetItem>();
    private IReadOnlyList<AssetItem> _backgroundAssets = Array.Empty<AssetItem>();

    private bool _placingPlayer;
    private bool _playerSelected;
    private bool _draggingPlayer;
    private Vector2 _playerDragOffset;

    private string? _playerIdleSheetPathCached;
    private Rectangle? _playerIdleSourceCached;
    private string? _playerIdleResolvedPathCached;
    private string? _playerIdleResolvedForContentRoot;

    private int _tileAssetIndex = -1;
    private int _objectAssetIndex = -1;
    private int _tileScroll;
    private int _objectScroll;

    private AssetItem? _activeBrush;

    private readonly Camera2D _camera = new();
    private Point? _panStartScreen;
    private Vector2 _panStartCamera;

    private PlacedEntity? _selectedEntity;
    private bool _draggingEntity;
    private Vector2 _dragOffset;

    private string? _toastMessage;
    private DateTime _toastUntilUtc;
    private Color _toastColor = Color.White;

    private bool _hScrollDragging;
    private int _hScrollGrabOffsetX;

    private bool _vScrollDragging;
    private int _vScrollGrabOffsetY;

    public EditorApp()
    {
        _settings = _settingsStore.Load();
        _paths = new EditorPaths(_settings.ContentRoot);
        _contentRootBuffer = _settings.ContentRoot ?? _paths.ContentRoot;
    }

    private enum ColliderHandle
    {
        None,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight
    }

    private ColliderHandle _activeHandle = ColliderHandle.None;
    private Rectangle _handleStartCollider;
    private Vector2 _handleStartMouseWorld;

    // Inspector text buffers
    private string _posX = "";
    private string _posY = "";
    private string _colX = "";
    private string _colY = "";
    private string _colW = "";
    private string _colH = "";

    public void Initialize(GameWindow window)
    {
        _window = window;
        RecreateServicesForPaths();

        RefreshLevels();
    }

    public void LoadContent(GraphicsDevice gd, ContentManager content)
    {
        _gd = gd;
        _primitives = new PrimitiveRenderer(gd);
        _textures = new TextureCache();
        _textures.Initialize(gd);

        // Runtime font (no MGCB). Uses Content/Fonts/*.ttf
        var fontPath = Path.Combine(_paths.ContentRoot, "Fonts", "PixelifySans-Regular.ttf");
        if (!File.Exists(fontPath) && !_autoContentRootAttempted)
        {
            _autoContentRootAttempted = true;
            if (TryAutoDetectGameContentRoot(out var detectedRoot))
            {
                _settings.ContentRoot = detectedRoot;
                _settingsStore.Save(_settings);
                _paths = new EditorPaths(detectedRoot);
                _contentRootBuffer = detectedRoot;
                RecreateServicesForPaths();
                RefreshLevels();

                fontPath = Path.Combine(_paths.ContentRoot, "Fonts", "PixelifySans-Regular.ttf");
            }
        }

        if (!File.Exists(fontPath))
            throw new FileNotFoundException("Editor font not found", fontPath);

        var fontSystem = new FontSystem(new FontSystemSettings
        {
            FontResolutionFactor = 2,
            KernelWidth = 2,
            KernelHeight = 2
        });

        fontSystem.AddFont(File.ReadAllBytes(fontPath));
        _font = fontSystem.GetFont(18);
    }

    private static bool TryAutoDetectGameContentRoot(out string contentRoot)
    {
        // This supports local dev where Content isn't copied to the editor output on build.
        static bool LooksLikeContentRoot(string root)
        {
            return Directory.Exists(Path.Combine(root, "Levels"))
                && Directory.Exists(Path.Combine(root, "Backgrounds"))
                && Directory.Exists(Path.Combine(root, "Fonts"))
                && File.Exists(Path.Combine(root, "Fonts", "PixelifySans-Regular.ttf"));
        }

        try
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 10 && dir is not null; i++)
            {
                var candidate1 = Path.Combine(dir.FullName, "Game", "Content");
                if (LooksLikeContentRoot(candidate1))
                {
                    contentRoot = candidate1;
                    return true;
                }

                var candidate2 = Path.Combine(dir.FullName, "Content");
                if (LooksLikeContentRoot(candidate2))
                {
                    contentRoot = candidate2;
                    return true;
                }

                dir = dir.Parent;
            }
        }
        catch
        {
            // Ignore and fail.
        }

        contentRoot = string.Empty;
        return false;
    }

    public void Update(GameTime gameTime)
    {
        _input.Update();

        if (_chooseContentRootRequested)
        {
            _chooseContentRootRequested = false;
            ChooseContentRootWithDialog();
        }

        if (_input.IsKeyPressed(Keys.F1))
            _showColliders = !_showColliders;
        if (_input.IsKeyPressed(Keys.F2))
            _showGrid = !_showGrid;

        if (_input.Ctrl && _input.IsKeyPressed(Keys.S))
            Save();
        if (_input.Ctrl && _input.IsKeyPressed(Keys.N))
            CreateNewLevel();

        if (_selectedEntity is not null && _input.IsKeyPressed(Keys.Delete))
            DeleteSelectedEntity();

        UpdateCanvasInteractions();
    }

    public void Draw(GameTime gameTime, SpriteBatch sb)
    {
        if (_gd is null || _primitives is null || _textures is null || _font is null)
            return;

        var ui = new UiContext { Input = _input, Font = _font, Primitives = _primitives, FocusedControl = _focusedControl };

        var w = _gd.Viewport.Width;
        var h = _gd.Viewport.Height;

        var topBar = new Rectangle(0, 0, w, 48);
        var leftPanel = new Rectangle(0, topBar.Bottom, 300, h - topBar.Height);
        var rightPanel = new Rectangle(w - 340, topBar.Bottom, 340, h - topBar.Height);
        var canvas = new Rectangle(leftPanel.Right, topBar.Bottom, w - leftPanel.Width - rightPanel.Width, h - topBar.Height);

        // Keep camera inside the fixed level grid bounds.
        if (canvas.Width > 0 && canvas.Height > 0)
            ClampCameraToLevelBounds(canvas);

        // MonoGame scissor state can behave like it's captured at Begin(),
        // so we use separate passes with the scissor rectangle set BEFORE Begin().
        // Order matters: draw canvas FIRST, then panels on top, then top bar last (dropdown overlay).
        var rasterizer = new RasterizerState { ScissorTestEnable = true };
        var full = new Rectangle(0, 0, w, h);

        // Pass 1: canvas (clipped)
        if (canvas.Width > 0 && canvas.Height > 0)
        {
            _gd.ScissorRectangle = canvas;
            sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
            DrawCanvas(sb, ui, canvas);
            sb.End();
        }

        // Pass 2: panels (on top of canvas)
        _gd.ScissorRectangle = full;
        sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
        DrawLeftPanel(sb, ui, leftPanel);
        DrawRightPanel(sb, ui, rightPanel);
        sb.End();

        // Pass 3: top bar + toast (drawn last so dropdown overlays everything)
        _gd.ScissorRectangle = full;
        sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
        DrawTopBar(sb, ui, topBar);
        DrawToast(sb, ui, topBar);

        // Persist focus state for next frame.
        _focusedControl = ui.FocusedControl;
        sb.End();
    }

    private void DrawTopBar(SpriteBatch sb, UiContext ui, Rectangle rect)
    {
        ui.Primitives.FillRect(sb, rect, new Color(28, 28, 32));
        ui.Primitives.DrawRect(sb, rect, new Color(60, 60, 66));

        var x = rect.X + 10;
        var y = rect.Y + 8;

        Widgets.Label(sb, ui, new Vector2(x, y + 6), "Level:");
        x += 60;

        var ddRect = new Rectangle(x, y, 220, 32);
        Widgets.Dropdown(sb, ui, ddRect, _levelKeys, ref _selectedLevelIndex, ref _levelDropdownOpen, ref _levelDropdownScroll, maxVisible: 12);
        x += 230;

        var editRect = new Rectangle(x, y, 110, 32);
        if (Widgets.Button(sb, ui, editRect, "Edit Level", enabled: _levelKeys.Count > 0))
            LoadSelectedLevel();
        x += 120;

        var saveRect = new Rectangle(x, y, 90, 32);
        if (Widgets.Button(sb, ui, saveRect, "Save", enabled: _level is not null))
            Save();
        x += 100;

        var newRect = new Rectangle(x, y, 120, 32);
        if (Widgets.Button(sb, ui, newRect, "New Level"))
            CreateNewLevel();

        if (_level is null)
        {
            Widgets.Label(sb, ui, new Vector2(newRect.Right + 20, y + 6), "No level loaded", new Color(200, 180, 180));
        }
        else
        {
            Widgets.Label(sb, ui, new Vector2(newRect.Right + 20, y + 6), $"Editing: {_loadedLevelKey}");
        }
    }

    private void DrawToast(SpriteBatch sb, UiContext ui, Rectangle topBar)
    {
        if (string.IsNullOrWhiteSpace(_toastMessage))
            return;

        var now = DateTime.UtcNow;
        if (now >= _toastUntilUtc)
        {
            _toastMessage = null;
            return;
        }

        // Small centered popup below the top bar.
        var padding = 12;
        var textSize = ui.Measure(_toastMessage);
        var width = (int)Math.Clamp(textSize.X + padding * 2, 240, 640);
        var height = 36;

        var x = (topBar.Width - width) / 2;
        var y = topBar.Bottom + 10;
        var rect = new Rectangle(x, y, width, height);

        // Fade out in the last 30% of lifetime.
        var totalMs = Math.Max(1.0, (_toastUntilUtc - now).TotalMilliseconds);
        var alpha = (float)Math.Clamp(totalMs / 450.0, 0.0, 1.0);

        var bg = new Color(30, 30, 36) * (0.92f * alpha);
        ui.Primitives.FillRect(sb, rect, bg);
        ui.Primitives.DrawRect(sb, rect, new Color(90, 90, 98) * alpha);

        var textPos = new Vector2(rect.X + (rect.Width - textSize.X) / 2f, rect.Y + (rect.Height - textSize.Y) / 2f);
        sb.DrawString(ui.Font, _toastMessage, textPos, _toastColor * alpha);
    }

    private void DrawLeftPanel(SpriteBatch sb, UiContext ui, Rectangle rect)
    {
        ui.Primitives.FillRect(sb, rect, new Color(24, 24, 28));
        ui.Primitives.DrawRect(sb, rect, new Color(60, 60, 66));

        var pad = 10;
        var y = rect.Y + pad;

        Widgets.Label(sb, ui, new Vector2(rect.X + pad, y), "Player");
        y += 24;

        var playerBtn = new Rectangle(rect.X + pad, y, rect.Width - pad * 2, 28);
        var hasPlayer = _level?.Player is not null;
        var playerLabel = hasPlayer ? "Move Player" : "Place Player";
        if (Widgets.Button(sb, ui, playerBtn, playerLabel, enabled: _level is not null))
        {
            _placingPlayer = true;
            _activeBrush = null;
            _tileAssetIndex = -1;
            _objectAssetIndex = -1;
        }

        y += 38;

        Widgets.Label(sb, ui, new Vector2(rect.X + pad, y), "Tiles");
        y += 24;

        var tilesRect = new Rectangle(rect.X + pad, y, rect.Width - pad * 2, (rect.Height - pad * 3) / 2 - 20);
        var tileNames = _tileAssets.Select(a => a.RelativeTexturePath).ToList();
        var newIndex = Widgets.ListBox(sb, ui, tilesRect, tileNames, _tileAssetIndex, scroll: ref _tileScroll, itemHeight: 22);
        if (newIndex != _tileAssetIndex)
        {
            _tileAssetIndex = newIndex;
            _objectAssetIndex = -1;
            _activeBrush = (_tileAssetIndex >= 0 && _tileAssetIndex < _tileAssets.Count) ? _tileAssets[_tileAssetIndex] : null;
        }

        y = tilesRect.Bottom + pad;
        Widgets.Label(sb, ui, new Vector2(rect.X + pad, y), "Objects");
        y += 24;

        var objectsRect = new Rectangle(rect.X + pad, y, rect.Width - pad * 2, rect.Bottom - y - pad);
        var objNames = _objectAssets.Select(a => a.RelativeTexturePath).ToList();
        newIndex = Widgets.ListBox(sb, ui, objectsRect, objNames, _objectAssetIndex, scroll: ref _objectScroll, itemHeight: 22);
        if (newIndex != _objectAssetIndex)
        {
            _objectAssetIndex = newIndex;
            _tileAssetIndex = -1;
            _activeBrush = (_objectAssetIndex >= 0 && _objectAssetIndex < _objectAssets.Count) ? _objectAssets[_objectAssetIndex] : null;
        }
    }

    private void DrawRightPanel(SpriteBatch sb, UiContext ui, Rectangle rect)
    {
        ui.Primitives.FillRect(sb, rect, new Color(24, 24, 28));
        ui.Primitives.DrawRect(sb, rect, new Color(60, 60, 66));

        var pad = 10;
        var x = (float)(rect.X + pad);
        var y = (float)(rect.Y + pad);

        // Inspector
        Widgets.Label(sb, ui, new Vector2(x, y), "Inspector");
        y += 28;

        var inspectorEnabled = _selectedEntity is not null || _playerSelected;
        if (inspectorEnabled)
            SyncInspectorBuffersIfNeeded(ui);

        if (_playerSelected && _level?.Player is not null)
        {
            y = DrawNumberField(sb, ui, x, y, "Pos X", ref _posX, v => SetPlayerPositionFromInspector(x: v), enabled: true);
            y = DrawNumberField(sb, ui, x, y, "Pos Y", ref _posY, v => SetPlayerPositionFromInspector(yBottomLeft: v), enabled: true);

            y += 8;
            var empty = string.Empty;
            y = DrawNumberField(sb, ui, x, y, "Col X", ref empty, _ => { }, enabled: false);
            y = DrawNumberField(sb, ui, x, y, "Col Y", ref empty, _ => { }, enabled: false);
            y = DrawNumberField(sb, ui, x, y, "Col W", ref empty, _ => { }, enabled: false);
            y = DrawNumberField(sb, ui, x, y, "Col H", ref empty, _ => { }, enabled: false);

            y += 8;
            var trigger = false;
            _ = Widgets.Checkbox(sb, ui, new Rectangle((int)x, (int)y, rect.Width - pad * 2, 24), "IsTrigger", trigger, enabled: false);

            y += 34;
            var texLabel = _playerIdleResolvedPathCached is null
                ? "Texture: (missing)"
                : $"Texture: {MakeContentRelative(_playerIdleResolvedPathCached)}";
            Widgets.Label(sb, ui, new Vector2(x, y), texLabel, new Color(180, 180, 180));
            y += 26;
        }
        else if (_selectedEntity is not null)
        {
            y = DrawNumberField(sb, ui, x, y, "Pos X", ref _posX, v => SetSelectedPositionFromInspector(x: v), enabled: true);
            y = DrawNumberField(sb, ui, x, y, "Pos Y", ref _posY, v => SetSelectedPositionFromInspector(yBottomLeft: v), enabled: true);

            y += 8;
            y = DrawNumberField(sb, ui, x, y, "Col X", ref _colX, v => SetSelectedColliderFromInspector(x: v), enabled: true);
            y = DrawNumberField(sb, ui, x, y, "Col Y", ref _colY, v => SetSelectedColliderFromInspector(yBottomLeft: v), enabled: true);
            y = DrawNumberField(sb, ui, x, y, "Col W", ref _colW, v => SetSelectedColliderFromInspector(w: v), enabled: true);
            y = DrawNumberField(sb, ui, x, y, "Col H", ref _colH, v => SetSelectedColliderFromInspector(h: v), enabled: true);

            y += 8;
            var isTrigger = _selectedEntity!.IsTrigger;
            var newTrigger = Widgets.Checkbox(sb, ui, new Rectangle((int)x, (int)y, rect.Width - pad * 2, 24), "IsTrigger", isTrigger, enabled: true);
            if (newTrigger != isTrigger)
                _selectedEntity.IsTrigger = newTrigger;

            y += 34;
            Widgets.Label(sb, ui, new Vector2(x, y), $"Texture: {_selectedEntity.TexturePath}", new Color(180, 180, 180));
            y += 26;
        }
        else
        {
            var empty = string.Empty;
            y = DrawNumberField(sb, ui, x, y, "Pos X", ref empty, _ => { }, enabled: false);
            y = DrawNumberField(sb, ui, x, y, "Pos Y", ref empty, _ => { }, enabled: false);

            y += 8;
            y = DrawNumberField(sb, ui, x, y, "Col X", ref empty, _ => { }, enabled: false);
            y = DrawNumberField(sb, ui, x, y, "Col Y", ref empty, _ => { }, enabled: false);
            y = DrawNumberField(sb, ui, x, y, "Col W", ref empty, _ => { }, enabled: false);
            y = DrawNumberField(sb, ui, x, y, "Col H", ref empty, _ => { }, enabled: false);

            y += 8;
            Widgets.Checkbox(sb, ui, new Rectangle((int)x, (int)y, rect.Width - pad * 2, 24), "IsTrigger", value: false, enabled: false);
            y += 34;
            Widgets.Label(sb, ui, new Vector2(x, y), "Texture:", new Color(150, 150, 150));
            y += 26;
        }

        // Separator line (Inspector -> Preview)
        ui.Primitives.FillRect(sb, new Rectangle(rect.X + pad, (int)y, rect.Width - pad * 2, 1), new Color(60, 60, 66));
        y += 12;

        // Preview (selected tile/object from the left panel)
        Widgets.Label(sb, ui, new Vector2(x, y), "Preview");
        y += 22;

        var previewRect = new Rectangle((int)x, (int)y, rect.Width - pad * 2, 120);
        ui.Primitives.FillRect(sb, previewRect, new Color(34, 34, 38));
        ui.Primitives.DrawRect(sb, previewRect, new Color(90, 90, 98));

        if (_textures is not null && _activeBrush is not null)
        {
            var tex = _textures.GetOrLoad(_activeBrush.AbsoluteFilePath);
            var inner = new Rectangle(previewRect.X + 6, previewRect.Y + 6, previewRect.Width - 12, previewRect.Height - 12);

            var scale = MathF.Min(inner.Width / (float)tex.Width, inner.Height / (float)tex.Height);
            scale = MathF.Max(0.01f, scale);

            var dw = (int)MathF.Round(tex.Width * scale);
            var dh = (int)MathF.Round(tex.Height * scale);
            var dx = inner.X + (inner.Width - dw) / 2;
            var dy = inner.Y + (inner.Height - dh) / 2;
            sb.Draw(tex, new Rectangle(dx, dy, dw, dh), Color.White);
        }
        else
        {
            Widgets.Label(sb, ui, new Vector2(previewRect.X + 8, previewRect.Y + 8), "(none)", new Color(150, 150, 150));
        }

        y += previewRect.Height + 12;

        // Separator line
        ui.Primitives.FillRect(sb, new Rectangle(rect.X + pad, (int)y, rect.Width - pad * 2, 1), new Color(60, 60, 66));
        y += 12;

        // Settings (under inspector)
        Widgets.Label(sb, ui, new Vector2(x, y), "Settings");
        y += 30;

        _showColliders = Widgets.Checkbox(sb, ui, new Rectangle((int)x, (int)y, rect.Width - pad * 2, 24), "Colliders (F1)", _showColliders);
        y += 26;
        _showGrid = Widgets.Checkbox(sb, ui, new Rectangle((int)x, (int)y, rect.Width - pad * 2, 24), "Grid (F2)", _showGrid);
        y += 34;

        Widgets.Label(sb, ui, new Vector2(x, y), "Content Root");
        y += 22;

        var pathRect = new Rectangle((int)x, (int)y, rect.Width - pad * 2, 58);
        if (Widgets.MultiLineTextBox(sb, ui, pathRect, _paths.ContentRoot))
            _chooseContentRootRequested = true;
        y += 66;

        var chooseRect = new Rectangle((int)x, (int)y, 110, 26);
        if (Widgets.Button(sb, ui, chooseRect, "Choose"))
            _chooseContentRootRequested = true;
    }

    private float DrawNumberField(SpriteBatch sb, UiContext ui, float x, float y, string label, ref string buffer, Action<float> onCommit, bool enabled = true)
    {
        Widgets.Label(sb, ui, new Vector2(x, y + 6), label);
        var rect = new Rectangle((int)(x + 70), (int)y, 140, 26);
        Widgets.TextBox(sb, ui, rect, ref buffer, out var committed, enabled: enabled);
        if (enabled && committed && float.TryParse(buffer, out var v))
            onCommit(v);
        return y + 32;
    }

    private void DrawCanvas(SpriteBatch sb, UiContext ui, Rectangle rect)
    {
        ui.Primitives.FillRect(sb, rect, new Color(20, 20, 24));
        ui.Primitives.DrawRect(sb, rect, new Color(60, 60, 66));

        if (_level is null || _textures is null)
        {
            Widgets.Label(sb, ui, new Vector2(rect.X + 12, rect.Y + 12), "Select a level and click Edit Level.");
            return;
        }

        DrawLevelBackground(sb, rect);

        DrawLevelBounds(sb, ui, rect);

        if (_showGrid)
            DrawGrid(sb, rect);

        // Entities
        DrawEntities(sb, rect);

        DrawPlayer(sb, rect);

        if (_showColliders)
            DrawColliders(sb, rect);

        // Brush preview
        DrawBrushPreview(sb, rect);

        // Selection outline
        if (_selectedEntity is not null)
        {
            var screenRect = WorldRectToScreen(_selectedEntity.Collider, rect);
            ui.Primitives.DrawRect(sb, screenRect, new Color(240, 240, 255), 2);

            if (_showColliders)
                DrawColliderHandles(sb, ui, rect, _selectedEntity.Collider);
        }
        else if (_playerSelected && _level?.Player is not null)
        {
            var screenRect = WorldRectToScreen(GetPlayerWorldRect(_level.Player.Position), rect);
            ui.Primitives.DrawRect(sb, screenRect, new Color(240, 240, 255), 2);
        }

        // Status
        var mouseWorld = _camera.ScreenToWorld(_input.MousePositionVector2(), rect);
        var snap = Snap(mouseWorld);
        var tile = WorldToTileBottomLeft(snap);

        var statusY = rect.Bottom - 24;
        if (TryGetHorizontalScrollbarRects(rect, out var barRect, out _))
            statusY = barRect.Y - 24 - 6;
        Widgets.Label(sb, ui, new Vector2(rect.X + 8, statusY), $"Tile: {tile.X},{tile.Y}  Cam: {_camera.Position.X:0},{_camera.Position.Y:0}", new Color(170, 170, 170));

        DrawHorizontalScrollbar(sb, ui, rect);
        DrawVerticalScrollbar(sb, ui, rect);
    }

    private void DrawHorizontalScrollbar(SpriteBatch sb, UiContext ui, Rectangle canvas)
    {
        if (!TryGetHorizontalScrollbarRects(canvas, out var bar, out var thumb))
            return;

        ui.Primitives.FillRect(sb, bar, new Color(16, 16, 18));
        ui.Primitives.DrawRect(sb, bar, new Color(60, 60, 66));

        var thumbColor = _hScrollDragging ? new Color(130, 130, 140) : new Color(100, 100, 110);
        ui.Primitives.FillRect(sb, thumb, thumbColor);
        ui.Primitives.DrawRect(sb, thumb, new Color(60, 60, 66));
    }

    private void DrawVerticalScrollbar(SpriteBatch sb, UiContext ui, Rectangle canvas)
    {
        if (!TryGetVerticalScrollbarRects(canvas, out var bar, out var thumb))
            return;

        ui.Primitives.FillRect(sb, bar, new Color(16, 16, 18));
        ui.Primitives.DrawRect(sb, bar, new Color(60, 60, 66));

        var thumbColor = _vScrollDragging ? new Color(130, 130, 140) : new Color(100, 100, 110);
        ui.Primitives.FillRect(sb, thumb, thumbColor);
        ui.Primitives.DrawRect(sb, thumb, new Color(60, 60, 66));
    }

    private bool TryGetHorizontalScrollbarRects(Rectangle canvas, out Rectangle bar, out Rectangle thumb)
    {
        var bounds = GetLevelWorldBounds();
        var worldWidth = bounds.Width;
        var viewWidth = canvas.Width;
        var worldHeight = bounds.Height;
        var viewHeight = canvas.Height;

        var showV = viewHeight > 0 && worldHeight > viewHeight;

        // No overflow => no scrollbar.
        if (viewWidth <= 0 || worldWidth <= viewWidth)
        {
            bar = default;
            thumb = default;
            return false;
        }

        const int padding = 8;
        const int height = 12;
        const int marginBottom = 6;
        const int vWidth = 12;
        const int gap = 4;
        const int minThumb = 28;

        var reservedRight = showV ? (vWidth + gap) : 0;

        bar = new Rectangle(
            x: canvas.X + padding,
            y: canvas.Bottom - height - marginBottom,
            width: Math.Max(1, canvas.Width - padding * 2 - reservedRight),
            height: height);

        var maxScrollX = worldWidth - viewWidth;
        var t = maxScrollX <= 0 ? 0f : Math.Clamp(_camera.Position.X / maxScrollX, 0f, 1f);

        var thumbW = (int)Math.Clamp(bar.Width * (viewWidth / (float)worldWidth), minThumb, bar.Width);
        var thumbX = bar.X + (int)MathF.Round((bar.Width - thumbW) * t);
        thumb = new Rectangle(thumbX, bar.Y, thumbW, bar.Height);
        return true;
    }

    private bool TryGetVerticalScrollbarRects(Rectangle canvas, out Rectangle bar, out Rectangle thumb)
    {
        var bounds = GetLevelWorldBounds();
        var worldHeight = bounds.Height;
        var viewHeight = canvas.Height;
        var worldWidth = bounds.Width;
        var viewWidth = canvas.Width;

        var showH = viewWidth > 0 && worldWidth > viewWidth;

        // No overflow => no scrollbar.
        if (viewHeight <= 0 || worldHeight <= viewHeight)
        {
            bar = default;
            thumb = default;
            return false;
        }

        const int padding = 8;
        const int width = 12;
        const int marginRight = 6;
        const int hHeight = 12;
        const int gap = 4;
        const int minThumb = 28;

        var reservedBottom = showH ? (hHeight + gap) : 0;

        bar = new Rectangle(
            x: canvas.Right - width - marginRight,
            y: canvas.Y + padding,
            width: width,
            height: Math.Max(1, canvas.Height - padding * 2 - reservedBottom));

        var maxScrollY = worldHeight - viewHeight;
        var t = maxScrollY <= 0 ? 0f : Math.Clamp(_camera.Position.Y / maxScrollY, 0f, 1f);

        var thumbH = (int)Math.Clamp(bar.Height * (viewHeight / (float)worldHeight), minThumb, bar.Height);
        var thumbY = bar.Y + (int)MathF.Round((bar.Height - thumbH) * t);
        thumb = new Rectangle(bar.X, thumbY, bar.Width, thumbH);
        return true;
    }

    private void DrawLevelBackground(SpriteBatch sb, Rectangle canvas)
    {
        if (_textures is null || _backgroundAssets.Count == 0)
            return;

        // Match the game's ordering heuristic (RandomBackgroundAssembler).
        var ordered = _backgroundAssets
            .OrderBy(a => GetLayerPriority(a.AbsoluteFilePath))
            .ThenBy(a => Path.GetFileName(a.AbsoluteFilePath), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var count = ordered.Length;
        for (var i = 0; i < count; i++)
        {
            var item = ordered[i];
            var tex = _textures.GetOrLoad(item.AbsoluteFilePath);

            var t = count == 1 ? 0f : i / (float)(count - 1);
            var scroll = MathHelper.Lerp(0.02f, 0.26f, t);

            DrawParallaxLayerTiled(sb, canvas, tex, scrollFactor: scroll, baseOffset: Vector2.Zero);
        }
    }

    private void DrawParallaxLayerTiled(SpriteBatch sb, Rectangle canvas, Texture2D tex, float scrollFactor, Vector2 baseOffset)
    {
        if (tex.Width <= 0 || tex.Height <= 0)
            return;

        // Scale up to fill canvas height (like the game scales to viewport height).
        var scale = tex.Height > 0 && tex.Height < canvas.Height
            ? canvas.Height / (float)tex.Height
            : 1f;

        var scaledW = tex.Width * scale;
        var scaledH = tex.Height * scale;
        if (scaledW <= 0.01f || scaledH <= 0.01f)
            return;

        // Parallax offset is based on camera top-left.
        var offset = baseOffset - _camera.Position * scrollFactor;

        // Tile horizontally in canvas local space, do not tile vertically.
        var startX = (int)MathF.Floor((0 - offset.X) / scaledW) - 1;
        var endX = (int)MathF.Floor((canvas.Width - offset.X) / scaledW) + 1;

        for (var x = startX; x <= endX; x++)
        {
            var pos = new Vector2(x * scaledW + offset.X, offset.Y);
            var dest = new Rectangle(
                canvas.X + (int)MathF.Round(pos.X),
                canvas.Y + (int)MathF.Round(pos.Y),
                (int)MathF.Ceiling(scaledW),
                (int)MathF.Ceiling(scaledH));

            sb.Draw(tex, dest, null, Color.White);
        }
    }

    private static int GetLayerPriority(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path) ?? string.Empty;
        name = name.ToLowerInvariant();

        var match = Regex.Match(name, "^(?<n>\\d{1,3})[ _-]");
        if (match.Success && int.TryParse(match.Groups["n"].Value, out var n))
            return n;

        if (name.Contains("sky")) return 0;
        if (name == "bg" || name.EndsWith("_bg") || name.Contains("background") || name.Contains("back")) return 1;
        if (name.Contains("mount") || name.Contains("mountain")) return 2;
        if (name.Contains("hill") || name.Contains("tree") || name.Contains("cloud")) return 3;
        if (name.Contains("ruins_bg")) return 4;
        if (name.Contains("ruins")) return 5;
        if (name.Contains("city") || name.Contains("build")) return 6;
        if (name.Contains("wall") || name.Contains("column")) return 7;
        if (name.Contains("floor") || name.Contains("stone") || name.Contains("grass") || name.Contains("ground")) return 8;
        if (name.Contains("fg") || name.Contains("front")) return 90;
        return 50;
    }

    private void DrawGrid(SpriteBatch sb, Rectangle canvas)
    {
        if (_primitives is null)
            return;

        var bounds = GetLevelWorldBounds();

        var topLeftWorld = _camera.ScreenToWorld(new Vector2(canvas.X, canvas.Y), canvas);
        var bottomRightWorld = _camera.ScreenToWorld(new Vector2(canvas.Right, canvas.Bottom), canvas);

        var visibleLeft = Math.Max(bounds.Left, topLeftWorld.X);
        var visibleTop = Math.Max(bounds.Top, topLeftWorld.Y);
        var visibleRight = Math.Min(bounds.Right, bottomRightWorld.X);
        var visibleBottom = Math.Min(bounds.Bottom, bottomRightWorld.Y);

        var startX = (int)MathF.Floor(visibleLeft / GridSize) * GridSize;
        var startY = (int)MathF.Floor(visibleTop / GridSize) * GridSize;

        // Clamp the grid to the fixed level bounds (0..350 tiles wide, 0..30 tiles high).
        startX = Math.Max(bounds.Left, startX);
        startY = Math.Max(bounds.Top, startY);

        var endX = (int)MathF.Ceiling(visibleRight / GridSize) * GridSize;
        var endY = (int)MathF.Ceiling(visibleBottom / GridSize) * GridSize;
        endX = Math.Min(bounds.Right, endX);
        endY = Math.Min(bounds.Bottom, endY);

        var color = new Color(40, 40, 46);
        for (var x = startX; x <= endX; x += GridSize)
        {
            var a = _camera.WorldToScreen(new Vector2(x, visibleTop), canvas);
            var b = _camera.WorldToScreen(new Vector2(x, visibleBottom), canvas);
            _primitives.DrawLine(sb, a, b, color, 1f);
        }

        for (var y = startY; y <= endY; y += GridSize)
        {
            var a = _camera.WorldToScreen(new Vector2(visibleLeft, y), canvas);
            var b = _camera.WorldToScreen(new Vector2(visibleRight, y), canvas);
            _primitives.DrawLine(sb, a, b, color, 1f);
        }
    }

    private void DrawLevelBounds(SpriteBatch sb, UiContext ui, Rectangle canvas)
    {
        var bounds = GetLevelWorldBounds();
        var screen = WorldRectToScreen(bounds, canvas);

        // Slightly brighter than the grid, to make the 350x30 limit obvious.
        ui.Primitives.DrawRect(sb, screen, new Color(90, 90, 98), 2);
    }

    private void DrawEntities(SpriteBatch sb, Rectangle canvas)
    {
        if (_textures is null || _level is null)
            return;

        foreach (var t in _level.Tiles)
            DrawEntity(sb, canvas, t);
        foreach (var o in _level.Objects)
            DrawEntity(sb, canvas, o);
    }

    private void DrawEntity(SpriteBatch sb, Rectangle canvas, PlacedEntity e)
    {
        if (_textures is null || _loadedLevelKey is null)
            return;

        var absolute = ResolveTextureAbsolutePath(_loadedLevelKey, e.TexturePath);
        if (!File.Exists(absolute))
            return;

        var tex = _textures.GetOrLoad(absolute);
        var screenPos = _camera.WorldToScreen(e.Position, canvas);
        sb.Draw(tex, screenPos, Color.White);
    }

    private void DrawPlayer(SpriteBatch sb, Rectangle canvas)
    {
        if (_level?.Player is null)
            return;

        var texPath = ResolvePlayerIdleTexturePath();
        var screenPos = _camera.WorldToScreen(_level.Player.Position, canvas);

        var dest = new Rectangle((int)screenPos.X, (int)screenPos.Y, PlayerWidth, PlayerHeight);

        if (_textures is null)
        {
            DrawMissingPlayerMarker(sb, dest);
            return;
        }

        if (string.IsNullOrWhiteSpace(texPath) || !File.Exists(texPath))
        {
            DrawMissingPlayerMarker(sb, dest);
            return;
        }

        var tex = _textures.GetOrLoad(texPath);
        var src = GetPlayerIdleSourceRect(texPath, tex);
        // Draw sprite scaled to fill 32x64. No background fill (transparent stays transparent).
        sb.Draw(tex, destinationRectangle: dest, sourceRectangle: src, color: Color.White);
    }

    private void DrawMissingPlayerMarker(SpriteBatch sb, Rectangle dest)
    {
        if (_primitives is null)
            return;

        // No fill: keep the canvas fully visible (transparent background requirement).
        _primitives.DrawRect(sb, dest, new Color(255, 255, 255, 220), 2);
        _primitives.DrawLine(sb, new Vector2(dest.Left, dest.Top), new Vector2(dest.Right, dest.Bottom), new Color(255, 255, 255, 180), 2f);
        _primitives.DrawLine(sb, new Vector2(dest.Right, dest.Top), new Vector2(dest.Left, dest.Bottom), new Color(255, 255, 255, 180), 2f);
    }

    private Rectangle GetPlayerIdleSourceRect(string sheetPath, Texture2D tex)
    {
        if (_playerIdleSourceCached.HasValue && string.Equals(_playerIdleSheetPathCached, sheetPath, StringComparison.OrdinalIgnoreCase))
            return _playerIdleSourceCached.Value;

        // Scan the sprite sheet in frame tiles and pick the first tile that contains any non-transparent pixel.
        // Then crop to the tight alpha bounds so the sprite fills the 32x64 footprint.
        try
        {
            using var img = Image.Load<Rgba32>(sheetPath);
            var fw = Math.Min(PlayerFrameSize, img.Width);
            var fh = Math.Min(PlayerFrameSize, img.Height);
            var maxX = img.Width - fw;
            var maxY = img.Height - fh;

            for (var y = 0; y <= maxY; y += fh)
            {
                for (var x = 0; x <= maxX; x += fw)
                {
                    if (TileHasAnyAlpha(img, x, y, fw, fh))
                    {
                        _playerIdleSheetPathCached = sheetPath;

                        if (TryGetAlphaBounds(img, x, y, fw, fh, out var bounds))
                        {
                            // Add a tiny padding to avoid trimming antialiased edges.
                            const int pad = 1;
                            var bx = Math.Max(x, bounds.X - pad);
                            var by = Math.Max(y, bounds.Y - pad);
                            var br = Math.Min(x + fw, bounds.Right + pad);
                            var bb = Math.Min(y + fh, bounds.Bottom + pad);
                            _playerIdleSourceCached = new Rectangle(bx, by, Math.Max(1, br - bx), Math.Max(1, bb - by));
                        }
                        else
                        {
                            _playerIdleSourceCached = new Rectangle(x, y, fw, fh);
                        }

                        return _playerIdleSourceCached.Value;
                    }
                }
            }
        }
        catch
        {
            // Ignore and fall back.
        }

        _playerIdleSheetPathCached = sheetPath;
        _playerIdleSourceCached = new Rectangle(0, 0, Math.Min(PlayerFrameSize, tex.Width), Math.Min(PlayerFrameSize, tex.Height));
        return _playerIdleSourceCached.Value;
    }

    private string? ResolvePlayerIdleTexturePath()
    {
        // Cache per content root to avoid Directory I/O each frame.
        if (string.Equals(_playerIdleResolvedForContentRoot, _paths.ContentRoot, StringComparison.OrdinalIgnoreCase))
            return _playerIdleResolvedPathCached;

        _playerIdleResolvedForContentRoot = _paths.ContentRoot;
        _playerIdleResolvedPathCached = null;
        _playerIdleSheetPathCached = null;
        _playerIdleSourceCached = null;

        var root = _paths.ContentRoot;

        // Preferred layout (used in the Game project): Content/Player/Sprites/Idle.png
        var spritesIdle = Path.Combine(root, "Player", "Sprites", "Idle.png");
        if (File.Exists(spritesIdle))
        {
            _playerIdleResolvedPathCached = spritesIdle;
            return _playerIdleResolvedPathCached;
        }

        // Editor output content layout: Content/Player/Characters/<name>/Idle1.png etc.
        var charsRoot = Path.Combine(root, "Player", "Characters");
        if (Directory.Exists(charsRoot))
        {
            try
            {
                var candidates = Directory.EnumerateFiles(charsRoot, "Idle*.png", SearchOption.AllDirectories)
                    .Where(p => Path.GetFileName(p).StartsWith("Idle", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var pick = candidates.FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(pick) && File.Exists(pick))
                {
                    _playerIdleResolvedPathCached = pick;
                    return _playerIdleResolvedPathCached;
                }
            }
            catch
            {
                // Ignore and fall back.
            }
        }

        // Last resort: try to find ANY Idle.png under Player.
        var playerRoot = Path.Combine(root, "Player");
        if (Directory.Exists(playerRoot))
        {
            try
            {
                var any = Directory.EnumerateFiles(playerRoot, "Idle*.png", SearchOption.AllDirectories)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(any) && File.Exists(any))
                {
                    _playerIdleResolvedPathCached = any;
                    return _playerIdleResolvedPathCached;
                }
            }
            catch
            {
                // Ignore.
            }
        }

        return null;
    }

    private string MakeContentRelative(string absolutePath)
    {
        try
        {
            var root = _paths.ContentRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (absolutePath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                var rel = absolutePath.Substring(root.Length);
                return rel.Replace(Path.DirectorySeparatorChar, '/');
            }
        }
        catch
        {
            // Ignore.
        }

        return absolutePath;
    }

    private static bool TileHasAnyAlpha(Image<Rgba32> img, int x, int y, int w, int h)
    {
        for (var yy = y; yy < y + h; yy++)
        {
            for (var xx = x; xx < x + w; xx++)
            {
                if (img[xx, yy].A != 0)
                    return true;
            }
        }

        return false;
    }

    private static bool TryGetAlphaBounds(Image<Rgba32> img, int x, int y, int w, int h, out Rectangle bounds)
    {
        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = int.MinValue;
        var maxY = int.MinValue;

        for (var yy = y; yy < y + h; yy++)
        {
            for (var xx = x; xx < x + w; xx++)
            {
                if (img[xx, yy].A == 0)
                    continue;

                if (xx < minX) minX = xx;
                if (yy < minY) minY = yy;
                if (xx > maxX) maxX = xx;
                if (yy > maxY) maxY = yy;
            }
        }

        if (minX == int.MaxValue)
        {
            bounds = default;
            return false;
        }

        bounds = new Rectangle(minX, minY, (maxX - minX) + 1, (maxY - minY) + 1);
        return true;
    }

    private void DrawColliders(SpriteBatch sb, Rectangle canvas)
    {
        if (_level is null || _primitives is null)
            return;

        var col = new Color(255, 200, 80, 140);
        foreach (var e in _level.Tiles.Cast<PlacedEntity>().Concat(_level.Objects))
        {
            var r = WorldRectToScreen(e.Collider, canvas);
            _primitives.DrawRect(sb, r, col, 2);
        }
    }

    private void DrawBrushPreview(SpriteBatch sb, Rectangle canvas)
    {
        if (_activeBrush is null || _textures is null)
            return;

        if (!canvas.Contains(_input.MousePosition))
            return;

        var mouseWorld = _camera.ScreenToWorld(_input.MousePositionVector2(), canvas);
        var pos = Snap(mouseWorld);

        var tex = _textures.GetOrLoad(_activeBrush.AbsoluteFilePath);
        var screenPos = _camera.WorldToScreen(pos, canvas);
        sb.Draw(tex, screenPos, Color.White * 0.6f);
    }

    private void DrawColliderHandles(SpriteBatch sb, UiContext ui, Rectangle canvas, Rectangle collider)
    {
        var r = WorldRectToScreen(collider, canvas);
        foreach (var h in GetHandleRects(r))
        {
            ui.Primitives.FillRect(sb, h, new Color(240, 240, 255));
            ui.Primitives.DrawRect(sb, h, new Color(40, 40, 48));
        }
    }

    private void UpdateCanvasInteractions()
    {
        if (_gd is null)
            return;

        var w = _gd.Viewport.Width;
        var h = _gd.Viewport.Height;
        var topBar = new Rectangle(0, 0, w, 48);
        var leftPanel = new Rectangle(0, topBar.Bottom, 300, h - topBar.Height);
        var rightPanel = new Rectangle(w - 340, topBar.Bottom, 340, h - topBar.Height);
        var canvas = new Rectangle(leftPanel.Right, topBar.Bottom, w - leftPanel.Width - rightPanel.Width, h - topBar.Height);

        // Camera panning (middle mouse drag)
        if (_input.MiddlePressed && canvas.Contains(_input.MousePosition))
        {
            _panStartScreen = _input.MousePosition;
            _panStartCamera = _camera.Position;
        }
        if (!_input.MiddleDown)
        {
            _panStartScreen = null;
        }
        if (_panStartScreen.HasValue && _input.MiddleDown)
        {
            var delta = _input.MousePosition - _panStartScreen.Value;
            _camera.Position = _panStartCamera - new Vector2(delta.X, delta.Y);
            ClampCameraToLevelBounds(canvas);
            return;
        }

        if (_level is null)
            return;

        // Allow scrollbar drags to continue even if the mouse leaves the canvas.
        if (!_hScrollDragging && !_vScrollDragging && !canvas.Contains(_input.MousePosition))
            return;

        // Vertical scrollbar (right of the view)
        if (TryGetVerticalScrollbarRects(canvas, out var vBar, out var vThumb))
        {
            var mouse = _input.MousePosition;
            var overBar = vBar.Contains(mouse);

            if (_vScrollDragging)
            {
                if (!_input.LeftDown)
                {
                    _vScrollDragging = false;
                }
                else
                {
                    var thumbH = vThumb.Height;
                    var minY = vBar.Y;
                    var maxY = vBar.Bottom - thumbH;
                    var newThumbY = Math.Clamp(mouse.Y - _vScrollGrabOffsetY, minY, maxY);

                    var ratio = (vBar.Height - thumbH) <= 0 ? 0f : (newThumbY - vBar.Y) / (float)(vBar.Height - thumbH);
                    var maxScrollY = GetLevelWorldBounds().Height - canvas.Height;
                    _camera.Position = new Vector2(_camera.Position.X, ratio * maxScrollY);
                    ClampCameraToLevelBounds(canvas);
                }

                return;
            }

            if (overBar && _input.LeftPressed)
            {
                if (vThumb.Contains(mouse))
                {
                    _vScrollDragging = true;
                    _vScrollGrabOffsetY = mouse.Y - vThumb.Y;
                }
                else
                {
                    // Click-to-jump: center thumb on click.
                    var thumbH = vThumb.Height;
                    var minY = vBar.Y;
                    var maxY = vBar.Bottom - thumbH;
                    var newThumbY = Math.Clamp(mouse.Y - thumbH / 2, minY, maxY);

                    var ratio = (vBar.Height - thumbH) <= 0 ? 0f : (newThumbY - vBar.Y) / (float)(vBar.Height - thumbH);
                    var maxScrollY = GetLevelWorldBounds().Height - canvas.Height;
                    _camera.Position = new Vector2(_camera.Position.X, ratio * maxScrollY);
                    ClampCameraToLevelBounds(canvas);
                }

                return;
            }
        }

        // Horizontal scrollbar (bottom of the view)
        if (TryGetHorizontalScrollbarRects(canvas, out var bar, out var thumb))
        {
            var mouse = _input.MousePosition;
            var overBar = bar.Contains(mouse);

            if (_hScrollDragging)
            {
                if (!_input.LeftDown)
                {
                    _hScrollDragging = false;
                }
                else
                {
                    var thumbW = thumb.Width;
                    var minX = bar.X;
                    var maxX = bar.Right - thumbW;
                    var newThumbX = Math.Clamp(mouse.X - _hScrollGrabOffsetX, minX, maxX);

                    var ratio = (bar.Width - thumbW) <= 0 ? 0f : (newThumbX - bar.X) / (float)(bar.Width - thumbW);
                    var maxScrollX = GetLevelWorldBounds().Width - canvas.Width;
                    _camera.Position = new Vector2(ratio * maxScrollX, _camera.Position.Y);
                    ClampCameraToLevelBounds(canvas);
                }

                return;
            }

            if (overBar && _input.LeftPressed)
            {
                if (thumb.Contains(mouse))
                {
                    _hScrollDragging = true;
                    _hScrollGrabOffsetX = mouse.X - thumb.X;
                }
                else
                {
                    // Click-to-jump: center thumb on click.
                    var thumbW = thumb.Width;
                    var minX = bar.X;
                    var maxX = bar.Right - thumbW;
                    var newThumbX = Math.Clamp(mouse.X - thumbW / 2, minX, maxX);

                    var ratio = (bar.Width - thumbW) <= 0 ? 0f : (newThumbX - bar.X) / (float)(bar.Width - thumbW);
                    var maxScrollX = GetLevelWorldBounds().Width - canvas.Width;
                    _camera.Position = new Vector2(ratio * maxScrollX, _camera.Position.Y);
                    ClampCameraToLevelBounds(canvas);
                }

                return;
            }
        }

        if (!canvas.Contains(_input.MousePosition))
            return;

        var mouseWorld = _camera.ScreenToWorld(_input.MousePositionVector2(), canvas);

        if (_placingPlayer && _input.LeftPressed)
        {
            TryPlaceOrMovePlayer(mouseWorld);
            _placingPlayer = false;
            return;
        }

        // Collider handle dragging
        if (_selectedEntity is not null && _showColliders)
        {
            var handle = HitTestHandle(_selectedEntity.Collider, canvas, _input.MousePosition);
            if (_activeHandle == ColliderHandle.None && _input.LeftPressed && handle != ColliderHandle.None)
            {
                _activeHandle = handle;
                _handleStartCollider = _selectedEntity.Collider;
                _handleStartMouseWorld = mouseWorld;
                _draggingEntity = false;
                return;
            }

            if (_activeHandle != ColliderHandle.None)
            {
                if (!_input.LeftDown)
                {
                    _activeHandle = ColliderHandle.None;
                }
                else
                {
                    ApplyHandleDrag(mouseWorld);
                }

                return;
            }
        }

        // Entity dragging
        if (_selectedEntity is not null)
        {
            if (_input.LeftPressed)
            {
                var hit = HitTestEntity(mouseWorld);
                if (ReferenceEquals(hit, _selectedEntity))
                {
                    _draggingEntity = true;
                    _dragOffset = mouseWorld - _selectedEntity.Position;
                    return;
                }
            }

            if (_draggingEntity)
            {
                if (!_input.LeftDown)
                {
                    _draggingEntity = false;
                }
                else
                {
                    var newPos = Snap(mouseWorld - _dragOffset);

                    var bounds = GetLevelWorldBounds();
                    newPos = new Vector2(
                        Math.Clamp(newPos.X, bounds.Left, Math.Max(bounds.Left, bounds.Right - _selectedEntity.Collider.Width)),
                        Math.Clamp(newPos.Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - _selectedEntity.Collider.Height)));

                    var delta = newPos - _selectedEntity.Position;
                    _selectedEntity.Position = newPos;
                    _selectedEntity.Collider = new Rectangle(
                        _selectedEntity.Collider.X + (int)delta.X,
                        _selectedEntity.Collider.Y + (int)delta.Y,
                        _selectedEntity.Collider.Width,
                        _selectedEntity.Collider.Height);
                }

                return;
            }
        }

        // Player dragging
        if (_playerSelected && _level?.Player is not null)
        {
            if (_input.LeftPressed && HitTestPlayer(mouseWorld))
            {
                _draggingPlayer = true;
                _playerDragOffset = mouseWorld - _level.Player.Position;
                return;
            }

            if (_draggingPlayer)
            {
                if (!_input.LeftDown)
                {
                    _draggingPlayer = false;
                }
                else
                {
                    var newPos = Snap(mouseWorld - _playerDragOffset);
                    newPos = ClampPlayerToBounds(newPos);
                    if (CanPlacePlayerAt(newPos))
                        _level.Player.Position = newPos;
                }

                return;
            }
        }

        // Selection / placement
        if (_input.LeftPressed)
        {
            if (HitTestPlayer(mouseWorld))
            {
                SelectPlayer();
                return;
            }

            var hit = HitTestEntity(mouseWorld);
            if (hit is not null)
            {
                SelectEntity(hit);
                return;
            }

            if (_activeBrush is not null)
            {
                PlaceEntity(mouseWorld);
            }
            else
            {
                _selectedEntity = null;
                _playerSelected = false;
            }
        }

        if (_input.RightPressed)
        {
            if (HitTestPlayer(mouseWorld))
            {
                SelectPlayer();
                return;
            }

            var hit = HitTestEntity(mouseWorld);
            if (hit is not null)
                SelectEntity(hit);
            else
            {
                _selectedEntity = null;
                _playerSelected = false;
            }
        }
    }

    private static Rectangle GetPlayerWorldRect(Vector2 pos)
    {
        return new Rectangle((int)pos.X, (int)pos.Y, PlayerWidth, PlayerHeight);
    }

    private bool HitTestPlayer(Vector2 mouseWorld)
    {
        if (_level?.Player is null)
            return false;

        var p = new Point((int)MathF.Floor(mouseWorld.X), (int)MathF.Floor(mouseWorld.Y));
        return GetPlayerWorldRect(_level.Player.Position).Contains(p);
    }

    private void SelectPlayer()
    {
        _selectedEntity = null;
        _activeHandle = ColliderHandle.None;
        _draggingEntity = false;
        _playerSelected = true;
        _draggingPlayer = false;
    }

    private Vector2 ClampPlayerToBounds(Vector2 pos)
    {
        var bounds = GetLevelWorldBounds();
        return new Vector2(
            Math.Clamp(pos.X, bounds.Left, Math.Max(bounds.Left, bounds.Right - PlayerWidth)),
            Math.Clamp(pos.Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - PlayerHeight)));
    }

    private bool CanPlacePlayerAt(Vector2 pos)
    {
        if (_level is null)
            return false;

        var r = GetPlayerWorldRect(ClampPlayerToBounds(pos));
        foreach (var t in _level.Tiles)
        {
            if (r.Intersects(t.Collider))
                return false;
        }

        return true;
    }

    private void TryPlaceOrMovePlayer(Vector2 mouseWorld)
    {
        if (_level is null)
            return;

        var pos = ClampPlayerToBounds(Snap(mouseWorld));
        if (!CanPlacePlayerAt(pos))
        {
            ShowToast("Player cannot be placed on a tile", new Color(255, 200, 200));
            return;
        }

        _level.Player ??= new LevelPlayer { Movement = "Idle" };
        if (string.IsNullOrWhiteSpace(_level.Player.Movement))
            _level.Player.Movement = "Idle";

        _level.Player.Position = pos;
        _playerSelected = true;
        _selectedEntity = null;
        _draggingPlayer = false;
    }

    private void ApplyHandleDrag(Vector2 mouseWorld)
    {
        if (_selectedEntity is null)
            return;

        var start = _handleStartCollider;
        var dx = (int)MathF.Round(mouseWorld.X - _handleStartMouseWorld.X);
        var dy = (int)MathF.Round(mouseWorld.Y - _handleStartMouseWorld.Y);

        var x = start.X;
        var y = start.Y;
        var w = start.Width;
        var h = start.Height;

        switch (_activeHandle)
        {
            case ColliderHandle.TopLeft:
                x = start.X + dx;
                y = start.Y + dy;
                w = start.Width - dx;
                h = start.Height - dy;
                break;
            case ColliderHandle.TopRight:
                y = start.Y + dy;
                w = start.Width + dx;
                h = start.Height - dy;
                break;
            case ColliderHandle.BottomLeft:
                x = start.X + dx;
                w = start.Width - dx;
                h = start.Height + dy;
                break;
            case ColliderHandle.BottomRight:
                w = start.Width + dx;
                h = start.Height + dy;
                break;
        }

        w = Math.Max(1, w);
        h = Math.Max(1, h);
        _selectedEntity.Collider = new Rectangle(x, y, w, h);
    }

    private void PlaceEntity(Vector2 mouseWorld)
    {
        if (_level is null || _activeBrush is null || _textures is null)
            return;

        var pos = Snap(mouseWorld);
        var tex = _textures.GetOrLoad(_activeBrush.AbsoluteFilePath);

        var bounds = GetLevelWorldBounds();
        pos = new Vector2(
            Math.Clamp(pos.X, bounds.Left, Math.Max(bounds.Left, bounds.Right - tex.Width)),
            Math.Clamp(pos.Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - tex.Height)));
        var collider = new Rectangle((int)pos.X, (int)pos.Y, tex.Width, tex.Height);

        PlacedEntity entity = _activeBrush.Kind switch
        {
            AssetKind.Tile => new PlacedTile(_activeBrush.RelativeTexturePath, pos, collider, false),
            AssetKind.Object => new PlacedObject(_activeBrush.RelativeTexturePath, pos, collider, false),
            _ => new PlacedObject(_activeBrush.RelativeTexturePath, pos, collider, false)
        };

        if (entity is PlacedTile tile)
            _level.Tiles.Add(tile);
        else if (entity is PlacedObject obj)
            _level.Objects.Add(obj);

        SelectEntity(entity);
    }

    private PlacedEntity? HitTestEntity(Vector2 mouseWorld)
    {
        if (_level is null)
            return null;

        var p = new Point((int)MathF.Floor(mouseWorld.X), (int)MathF.Floor(mouseWorld.Y));

        // Objects on top of tiles.
        for (var i = _level.Objects.Count - 1; i >= 0; i--)
        {
            if (_level.Objects[i].Collider.Contains(p))
                return _level.Objects[i];
        }

        for (var i = _level.Tiles.Count - 1; i >= 0; i--)
        {
            if (_level.Tiles[i].Collider.Contains(p))
                return _level.Tiles[i];
        }

        return null;
    }

    private ColliderHandle HitTestHandle(Rectangle colliderWorld, Rectangle canvas, Point mouseScreen)
    {
        var r = WorldRectToScreen(colliderWorld, canvas);
        var handles = GetHandleRects(r);
        if (handles[0].Contains(mouseScreen)) return ColliderHandle.TopLeft;
        if (handles[1].Contains(mouseScreen)) return ColliderHandle.TopRight;
        if (handles[2].Contains(mouseScreen)) return ColliderHandle.BottomLeft;
        if (handles[3].Contains(mouseScreen)) return ColliderHandle.BottomRight;
        return ColliderHandle.None;
    }

    private static Rectangle[] GetHandleRects(Rectangle screenRect)
    {
        const int s = 10;
        return
        [
            new Rectangle(screenRect.Left - s / 2, screenRect.Top - s / 2, s, s),
            new Rectangle(screenRect.Right - s / 2, screenRect.Top - s / 2, s, s),
            new Rectangle(screenRect.Left - s / 2, screenRect.Bottom - s / 2, s, s),
            new Rectangle(screenRect.Right - s / 2, screenRect.Bottom - s / 2, s, s),
        ];
    }

    private void SelectEntity(PlacedEntity entity)
    {
        _selectedEntity = entity;
        _draggingEntity = false;
        _activeHandle = ColliderHandle.None;
        _playerSelected = false;
        _placingPlayer = false;
        _draggingPlayer = false;

        _posX = entity.Position.X.ToString("0.##");
        _posY = entity.Position.Y.ToString("0.##");
        _colX = entity.Collider.X.ToString();
        _colY = entity.Collider.Y.ToString();
        _colW = entity.Collider.Width.ToString();
        _colH = entity.Collider.Height.ToString();
    }

    private void DeleteSelectedEntity()
    {
        if (_level is null || _selectedEntity is null)
            return;

        if (_selectedEntity is PlacedTile tile)
            _level.Tiles.Remove(tile);
        else if (_selectedEntity is PlacedObject obj)
            _level.Objects.Remove(obj);

        _selectedEntity = null;
    }

    private void Save()
    {
        if (_level is null || _loadedLevelKey is null)
            return;

        if (_level.Player is null)
        {
            ShowToast("Level must have a player", new Color(255, 200, 200));
            return;
        }

        try
        {
            var path = _paths.GetLevelJsonPath(_loadedLevelKey);
            _serializer.SaveToFile(_level, path);
            ShowToast($"Saved {_loadedLevelKey} successfully", new Color(210, 255, 210));
        }
        catch (Exception ex)
        {
            ShowToast($"Save failed: {ex.Message}", new Color(255, 200, 200));
        }
    }

    private void ShowToast(string message, Color color)
    {
        _toastMessage = message;
        _toastColor = color;
        _toastUntilUtc = DateTime.UtcNow.AddSeconds(1.8);
    }

    private void CreateNewLevel()
    {
        if (_levelCreation is null)
            return;

        var newKey = _levelCreation.CreateNextBattlegroundLevel();
        RefreshLevels();

        _selectedLevelIndex = Math.Max(0, _levelKeys.FindIndex(k => string.Equals(k, newKey, StringComparison.OrdinalIgnoreCase)));
        LoadSelectedLevel();
    }

    private void RefreshLevels()
    {
        _levelKeys = _levelDiscovery?.DiscoverLevelKeys().ToList() ?? new List<string>();
        if (_selectedLevelIndex >= _levelKeys.Count)
            _selectedLevelIndex = Math.Max(0, _levelKeys.Count - 1);
    }

    private void LoadSelectedLevel()
    {
        if (_assetDiscovery is null || _levelKeys.Count == 0)
            return;

        _selectedEntity = null;
        _activeHandle = ColliderHandle.None;
        _draggingEntity = false;
        _playerSelected = false;
        _placingPlayer = false;
        _draggingPlayer = false;

        var levelKey = _levelKeys[Math.Clamp(_selectedLevelIndex, 0, _levelKeys.Count - 1)];
        var jsonPath = _paths.GetLevelJsonPath(levelKey);
        try
        {
            _level = _serializer.LoadFromFile(jsonPath);
            _loadedLevelKey = levelKey;

            if (_level.Player is not null && string.IsNullOrWhiteSpace(_level.Player.Movement))
                _level.Player.Movement = "Idle";
        }
        catch (Exception ex)
        {
            _level = null;
            _loadedLevelKey = null;
            ShowToast($"Failed to load level: {ex.Message}", new Color(255, 200, 200));
            return;
        }

        var assets = _assetDiscovery.DiscoverAssets(levelKey);
        _tileAssets = assets.Tiles;
        _objectAssets = assets.Objects;
        _backgroundAssets = assets.Backgrounds;

        _tileAssetIndex = -1;
        _objectAssetIndex = -1;
        _activeBrush = null;

        _camera.Position = Vector2.Zero;
    }

    private void RecreateServicesForPaths()
    {
        _levelDiscovery = new LevelDiscoveryService(_paths);
        _assetDiscovery = new AssetDiscoveryService(_paths);
        _levelCreation = new LevelCreationService(_paths, _serializer);
    }

    private void ChooseContentRootWithDialog()
    {
        var initial = Directory.Exists(_paths.ContentRoot) ? _paths.ContentRoot : AppContext.BaseDirectory;
        if (!FolderPicker.TryPickContentRoot(initial, out var selected) || string.IsNullOrWhiteSpace(selected))
            return;

        _contentRootBuffer = selected;
        var newSetting = selected;

        var newPaths = new EditorPaths(newSetting);
        if (!Directory.Exists(newPaths.ContentRoot))
        {
            ShowToast("Content root folder does not exist", new Color(255, 200, 200));
            return;
        }

        // Basic sanity check: it should look like the game's Content folder.
        if (!Directory.Exists(Path.Combine(newPaths.ContentRoot, "Levels")) || !Directory.Exists(Path.Combine(newPaths.ContentRoot, "Backgrounds")))
        {
            ShowToast("Selected folder doesn't look like Content (missing Levels/Backgrounds)", new Color(255, 220, 180));
            // Still allow setting it anyway, to keep behavior flexible.
        }

        _settings.ContentRoot = newSetting;
        _settingsStore.Save(_settings);

        // Swap paths + services.
        _paths = newPaths;
        RecreateServicesForPaths();

        // Clear cached textures so paths can change safely.
        if (_textures is not null)
        {
            _textures.Dispose();
            _textures = new TextureCache();
            if (_gd is not null)
                _textures.Initialize(_gd);
        }

        _playerIdleSheetPathCached = null;
        _playerIdleSourceCached = null;
        _playerIdleResolvedPathCached = null;
        _playerIdleResolvedForContentRoot = null;

        RefreshLevels();

        // Keep editing the same key if it exists in the new root.
        if (!string.IsNullOrWhiteSpace(_loadedLevelKey))
        {
            var idx = _levelKeys.FindIndex(k => string.Equals(k, _loadedLevelKey, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                _selectedLevelIndex = idx;
                LoadSelectedLevel();
            }
            else
            {
                _level = null;
                _loadedLevelKey = null;
                _tileAssets = Array.Empty<AssetItem>();
                _objectAssets = Array.Empty<AssetItem>();
                _backgroundAssets = Array.Empty<AssetItem>();
            }
        }

        ShowToast("Content root updated", new Color(210, 255, 210));
    }

    private string ResolveTextureAbsolutePath(string levelKey, string texturePath)
    {
        // texturePath is relative to the level asset folder, example: "Tiles/Grass"
        var levelRoot = _paths.GetLevelAssetsRoot(levelKey);

        var rel = texturePath.Replace('/', Path.DirectorySeparatorChar);
        var basePath = Path.Combine(levelRoot, rel);

        // Try common extensions.
        foreach (var ext in new[] { ".png", ".jpg", ".jpeg", ".bmp" })
        {
            var p = basePath + ext;
            if (File.Exists(p))
                return p;
        }

        return basePath + ".png";
    }

    private static Vector2 Snap(Vector2 world)
    {
        var x = (float)Math.Floor(world.X / GridSize) * GridSize;
        var y = (float)Math.Floor(world.Y / GridSize) * GridSize;
        return new Vector2(x, y);
    }

    private static Point WorldToTileBottomLeft(Vector2 worldSnapped)
    {
        // World space is top-left origin (X right, Y down) for runtime compatibility.
        // We display tile coords with (0,0) at the bottom-left of the fixed 350x30 grid.
        var bounds = GetLevelWorldBounds();

        var clampedX = Math.Clamp(worldSnapped.X, bounds.Left, Math.Max(bounds.Left, bounds.Right - GridSize));
        var clampedY = Math.Clamp(worldSnapped.Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - GridSize));

        var tx = (int)MathF.Floor(clampedX / GridSize);
        var tyFromTop = (int)MathF.Floor(clampedY / GridSize);
        var ty = (LevelGridTilesHigh - 1) - tyFromTop;

        tx = Math.Clamp(tx, 0, LevelGridTilesWide - 1);
        ty = Math.Clamp(ty, 0, LevelGridTilesHigh - 1);
        return new Point(tx, ty);
    }

    private static float WorldYToBottomLeft(float worldY)
    {
        // Bottom-left Y uses the bottom row as 0, so the top row becomes (Height - GridSize).
        // With 30 tiles at 32px: Height=960 => top row = 928.
        var bounds = GetLevelWorldBounds();
        return (bounds.Height - GridSize) - worldY;
    }

    private static float WorldYToBottomLeft(int worldY)
    {
        var bounds = GetLevelWorldBounds();
        return (bounds.Height - GridSize) - worldY;
    }

    private static float BottomLeftYToWorld(float bottomLeftY)
    {
        var bounds = GetLevelWorldBounds();
        return (bounds.Height - GridSize) - bottomLeftY;
    }

    private void SetSelectedPositionFromInspector(float? x = null, float? yBottomLeft = null)
    {
        if (_selectedEntity is null)
            return;

        var bounds = GetLevelWorldBounds();
        var collider = _selectedEntity.Collider;

        var desiredX = x ?? _selectedEntity.Position.X;
        var desiredY = _selectedEntity.Position.Y;

        if (yBottomLeft.HasValue)
            desiredY = BottomLeftYToWorld(yBottomLeft.Value);

        desiredX = Math.Clamp(desiredX, bounds.Left, Math.Max(bounds.Left, bounds.Right - collider.Width));
        desiredY = Math.Clamp(desiredY, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - collider.Height));

        var newPos = new Vector2(desiredX, desiredY);
        var delta = newPos - _selectedEntity.Position;

        _selectedEntity.Position = newPos;
        _selectedEntity.Collider = new Rectangle(
            _selectedEntity.Collider.X + (int)MathF.Round(delta.X),
            _selectedEntity.Collider.Y + (int)MathF.Round(delta.Y),
            _selectedEntity.Collider.Width,
            _selectedEntity.Collider.Height);
    }

    private void SetSelectedColliderFromInspector(float? x = null, float? yBottomLeft = null, float? w = null, float? h = null)
    {
        if (_selectedEntity is null)
            return;

        var bounds = GetLevelWorldBounds();
        var c = _selectedEntity.Collider;

        var newW = w.HasValue ? Math.Max(1, (int)MathF.Round(w.Value)) : c.Width;
        var newH = h.HasValue ? Math.Max(1, (int)MathF.Round(h.Value)) : c.Height;

        var newX = x.HasValue ? (int)MathF.Round(x.Value) : c.X;
        var newY = c.Y;
        if (yBottomLeft.HasValue)
            newY = (int)MathF.Round(BottomLeftYToWorld(yBottomLeft.Value));

        newX = Math.Clamp(newX, bounds.Left, Math.Max(bounds.Left, bounds.Right - newW));
        newY = Math.Clamp(newY, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - newH));

        SetSelectedCollider(x: newX, y: newY, w: newW, h: newH);
    }

    private static Rectangle GetLevelWorldBounds()
    {
        return new Rectangle(
            x: 0,
            y: 0,
            width: LevelGridTilesWide * GridSize,
            height: LevelGridTilesHigh * GridSize);
    }

    private void ClampCameraToLevelBounds(Rectangle canvas)
    {
        var bounds = GetLevelWorldBounds();

        // Camera.Position is the world coordinate shown at canvas top-left.
        var maxX = Math.Max(bounds.Left, bounds.Right - canvas.Width);
        var maxY = Math.Max(bounds.Top, bounds.Bottom - canvas.Height);

        _camera.Position = new Vector2(
            Math.Clamp(_camera.Position.X, bounds.Left, maxX),
            Math.Clamp(_camera.Position.Y, bounds.Top, maxY));
    }

    private Rectangle WorldRectToScreen(Rectangle worldRect, Rectangle canvas)
    {
        var topLeft = _camera.WorldToScreen(new Vector2(worldRect.X, worldRect.Y), canvas);
        return new Rectangle((int)topLeft.X, (int)topLeft.Y, worldRect.Width, worldRect.Height);
    }

    private void SyncInspectorBuffersIfNeeded(UiContext ui)
    {
        if (_selectedEntity is null && !(_playerSelected && _level?.Player is not null))
            return;

        // If a textbox is focused we avoid overwriting its text mid-edit.
        if (ui.FocusedControl is not null)
            return;

        if (_playerSelected && _level?.Player is not null)
        {
            _posX = _level.Player.Position.X.ToString("0.##");
            _posY = WorldYToBottomLeft(_level.Player.Position.Y).ToString("0.##");
            _colX = string.Empty;
            _colY = string.Empty;
            _colW = string.Empty;
            _colH = string.Empty;
            return;
        }

        _posX = _selectedEntity!.Position.X.ToString("0.##");
        _posY = WorldYToBottomLeft(_selectedEntity!.Position.Y).ToString("0.##");
        _colX = _selectedEntity!.Collider.X.ToString();
        _colY = WorldYToBottomLeft(_selectedEntity!.Collider.Y).ToString("0.##");
        _colW = _selectedEntity!.Collider.Width.ToString();
        _colH = _selectedEntity!.Collider.Height.ToString();
    }

    private void SetPlayerPositionFromInspector(float? x = null, float? yBottomLeft = null)
    {
        if (_level?.Player is null)
            return;

        var bounds = GetLevelWorldBounds();

        var desiredX = x ?? _level.Player.Position.X;
        var desiredY = _level.Player.Position.Y;
        if (yBottomLeft.HasValue)
            desiredY = BottomLeftYToWorld(yBottomLeft.Value);

        var clamped = new Vector2(
            Math.Clamp(desiredX, bounds.Left, Math.Max(bounds.Left, bounds.Right - PlayerWidth)),
            Math.Clamp(desiredY, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - PlayerHeight)));

        if (!CanPlacePlayerAt(clamped))
        {
            ShowToast("Player cannot be placed on a tile", new Color(255, 200, 200));
            return;
        }

        _level.Player.Position = clamped;
    }

    private void SetSelectedPosition(float? x = null, float? y = null)
    {
        if (_selectedEntity is null)
            return;

        var newPos = new Vector2(x ?? _selectedEntity.Position.X, y ?? _selectedEntity.Position.Y);
        var delta = newPos - _selectedEntity.Position;

        _selectedEntity.Position = newPos;
        _selectedEntity.Collider = new Rectangle(
            _selectedEntity.Collider.X + (int)MathF.Round(delta.X),
            _selectedEntity.Collider.Y + (int)MathF.Round(delta.Y),
            _selectedEntity.Collider.Width,
            _selectedEntity.Collider.Height);
    }

    private void SetSelectedCollider(int? x = null, int? y = null, int? w = null, int? h = null)
    {
        if (_selectedEntity is null)
            return;

        var c = _selectedEntity.Collider;
        _selectedEntity.Collider = new Rectangle(x ?? c.X, y ?? c.Y, w ?? c.Width, h ?? c.Height);
    }

    public void Dispose()
    {
        _textures?.Dispose();
        _primitives?.Dispose();
    }
}
