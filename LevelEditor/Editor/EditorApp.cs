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
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Common.Player;

namespace KillTheBrainrot.LevelEditor.Editor;

public sealed class EditorApp : IDisposable
{
    private GameWindow? _window;
    private GraphicsDevice? _gd;

    private readonly InputState _input = new();

    private PrimitiveRenderer? _primitives;
    private TextureCache? _textures;
    private DynamicSpriteFont? _font;
    private EditorSoundPlayer? _soundPlayer;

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

    private static readonly (string Id, string Label)[] InteractionOptions =
    [
        ("None", "None"),
        ("LevelEnd", "Level ending"),
        ("Checkpoint", "Checkpoint"),
        ("InvisibleWall", "Invisible wall"),
        ("EnemyWall", "Enemy wall"),
        ("Heal", "Heal"),
        ("FullHeal", "FullHeal"),
        ("RemoveLifePoint", "Remove Life point"),
        ("RemoveLives", "Remove Lives"),
        ("InstaDeath", "Insta death"),
        ("WeaponPickup", "Weapon pickup"),
    ];

    private static readonly string[] InteractionOptionLabels = InteractionOptions.Select(o => o.Label).ToArray();

    private Rectangle _playerEditorLastWindow;
    private Rectangle _playerEditorLastTuningRect;

    private readonly Dictionary<string, Texture2D> _playerPreviewStripTextureCache = new(StringComparer.OrdinalIgnoreCase);

    private string? _playerEditorSaveInlineMessage;
    private DateTime _playerEditorSaveInlineUntilUtc;

    private LevelModel? _level;
    private string? _loadedLevelKey;

    private IReadOnlyList<AssetItem> _tileAssets = Array.Empty<AssetItem>();
    private IReadOnlyList<AssetItem> _objectAssets = Array.Empty<AssetItem>();
    private IReadOnlyList<AssetItem> _backgroundAssets = Array.Empty<AssetItem>();

    private List<int> _enemyIds = new();
    private int _enemyIndex = -1;
    private int _enemyScroll;
    private int? _activeEnemyId;

    private static readonly string[] EnemyTypeLabels = ["Patrol", "Charger", "Turret"];
    private bool _enemyTypeDropdownOpen;
    private int _enemyTypeDropdownScroll;
    private string _enemyNameBuf = "";
    private string _enemyFireRateBuf = "";
    private string _enemyHealthBuf = "";
    private string _enemyLivesBuf = "";

    private const int TopBarButtonHeight = 32;

    private bool _placingPlayer;
    private bool _playerSelected;
    private bool _draggingPlayer;
    private Vector2 _playerDragOffset;

    private string? _playerIdleSheetPathCached;
    private Rectangle? _playerIdleSourceCached;
    private string? _playerIdleResolvedPathCached;
    private string? _playerIdleResolvedForContentRoot;

    private readonly Dictionary<int, string?> _enemyIdleResolvedPathById = new();
    private readonly Dictionary<int, (string SheetPath, Rectangle Src)> _enemyIdleSourceById = new();

    private int _tileAssetIndex = -1;
    private int _objectAssetIndex = -1;
    private int _tileScroll;
    private int _objectScroll;

    // Objects list has a synthetic first entry ("Blank") that places a transparent object.
    private bool _blankObjectBrushActive;

    private AssetItem? _activeBrush;

    // Inspector interaction dropdown state.
    private bool _interactionDropdownOpen;
    private int _interactionDropdownScroll;
    private bool _weaponDropdownOpen;
    private int _weaponDropdownScroll;

    private readonly Camera2D _camera = new();
    private Point? _panStartScreen;
    private Vector2 _panStartCamera;

    private PlacedEntity? _selectedEntity;
    private bool _draggingEntity;
    private Vector2 _dragOffset;

    private PlacedEnemy? _selectedEnemy;
    private bool _draggingEnemy;
    private Vector2 _enemyDragOffset;

    private string? _toastMessage;
    private DateTime _toastUntilUtc;
    private Color _toastColor = Color.White;

    private bool _hScrollDragging;
    private int _hScrollGrabOffsetX;

    private bool _vScrollDragging;
    private int _vScrollGrabOffsetY;

    // Player editor (global config)
    private bool _playerEditorOpen;
    private PlayerConfigFile? _playerConfig;
    private string? _playerConfigPath;
    private string? _playerConfigLoadError;
    private bool _playerEditorDirty;

    // Help window (documentation)
    private bool _helpOpen;
    private int _helpTabIndex;
    private readonly int[] _helpScrollY = new int[HelpTabCount];

    // When the help overlay is open, we draw the background UI using an input state that never updates.
    // This prevents click-through into buttons underneath the overlay.
    private static readonly InputState ModalBlockedInput = new();

    private const int HelpTabCount = 8;

    private enum HelpTab
    {
        Overview = 0,
        Level = 1,
        Palette = 2,
        Canvas = 3,
        Inspector = 4,
        Player = 5,
        PlayerEditor = 6,
        Settings = 7,
    }

    private static readonly string[] HelpTabLabels =
    [
        "Overview",
        "Level",
        "Palette",
        "Canvas",
        "Inspector",
        "Player",
        "Player Editor",
        "Settings",
    ];

    private int _playerEditorTuningScrollY;

    private readonly List<string> _playerAnimItems = new() { "Idle", "Walk", "Run", "Jump", "Attack", "Dead" };
    private int _playerAnimIndex;
    private bool _playerAnimDropdownOpen;
    private int _playerAnimDropdownScroll;

    private int _playerGunIndex;
    private bool _playerGunDropdownOpen;
    private int _playerGunDropdownScroll;

    private string _lifePointsBuf = "";
    private string _livesBuf = "";
    private string _gunNameBuf = "";
    private string _gunPathBuf = "";
    private string _gunFireRateBuf = "";
    private bool _gunEnabledBuf = true;

    private readonly Dictionary<string, string> _tuningBuffers = new(StringComparer.Ordinal);

    private bool _draggingGunAnchor;
    private Point _gunDragOffset;

    private sealed class AnimStripCache
    {
        public int FrameW;
        public int FrameH;
        public int Cols;
        public Rectangle[] Crops = Array.Empty<Rectangle>();
    }

    private readonly Dictionary<string, AnimStripCache> _animStripCache = new(StringComparer.OrdinalIgnoreCase);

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

        _soundPlayer?.Dispose();
        _soundPlayer = new EditorSoundPlayer();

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
        if (_selectedEnemy is not null && _input.IsKeyPressed(Keys.Delete))
            DeleteSelectedEnemy();

        // When an overlay is open, treat it as modal and don't allow canvas interactions.
        if (!_playerEditorOpen && !_helpOpen)
            UpdateCanvasInteractions();
    }

    public void Draw(GameTime gameTime, SpriteBatch sb)
    {
        if (_gd is null || _primitives is null || _textures is null || _font is null)
            return;

        var ui = new UiContext { Input = _input, Font = _font, Primitives = _primitives, FocusedControl = _focusedControl };

        // When help is open, background UI should not be interactive.
        var uiBackground = _helpOpen
            ? new UiContext { Input = ModalBlockedInput, Font = _font, Primitives = _primitives, FocusedControl = null }
            : ui;

        // Dropdown popups are rendered in an overlay pass so they are never overdrawn by later UI (e.g. Preview panels).
        Widgets.BeginFrame();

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
            DrawCanvas(sb, uiBackground, canvas);
            sb.End();
        }

        // Pass 2: panels (on top of canvas)
        _gd.ScissorRectangle = full;
        sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
        DrawLeftPanel(sb, uiBackground, leftPanel);
        DrawRightPanel(sb, uiBackground, rightPanel);
        sb.End();

        // Pass 3: top bar + toast (drawn last so dropdown overlays everything)
        _gd.ScissorRectangle = full;
        sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
        DrawTopBar(sb, uiBackground, topBar);
        DrawToast(sb, uiBackground, topBar);
        sb.End();

        // Pass 4: modal overlays (player editor)
        // IMPORTANT: MonoGame scissor state is effectively captured at SpriteBatch.Begin().
        // To clip sub-regions (like the tuning box), we must set ScissorRectangle BEFORE Begin() and use separate passes.
        if (_playerEditorOpen)
        {
            var window = ComputePlayerEditorWindow(full);
            _playerEditorLastWindow = window;
            _playerEditorLastTuningRect = Rectangle.Empty;

            // 4a) Dim full screen.
            _gd.ScissorRectangle = full;
            sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
            ui.Primitives.FillRect(sb, full, new Color(0, 0, 0, 180));
            sb.End();

            // 4b) Draw window + all controls except the tuning list (clipped to window).
            if (_playerEditorOpen)
            {
                _gd.ScissorRectangle = window;
                sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
                _playerEditorLastTuningRect = DrawPlayerEditorOverlayWindow(sb, ui, window, gameTime);
                sb.End();
            }

            // 4c) Draw tuning list clipped to tuning rect.
            if (_playerEditorOpen && _playerEditorLastTuningRect.Width > 0 && _playerEditorLastTuningRect.Height > 0)
            {
                var clip = Rectangle.Intersect(window, _playerEditorLastTuningRect);
                if (clip.Width > 0 && clip.Height > 0)
                {
                    _gd.ScissorRectangle = clip;
                    sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
                    DrawPlayerEditorTuningOnly(sb, ui, _playerEditorLastTuningRect);
                    sb.End();
                }
            }
        }

        // Pass 4b: help overlay
        if (_helpOpen)
        {
            var window = ComputeHelpWindow(full);

            // Dim full screen.
            _gd.ScissorRectangle = full;
            sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
            ui.Primitives.FillRect(sb, full, new Color(0, 0, 0, 180));
            sb.End();

            // Draw window (clipped to window).
            _gd.ScissorRectangle = window;
            sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
            DrawHelpOverlayWindow(sb, ui, window);
            sb.End();
        }

        // Pass 5: popup overlays (dropdown lists etc.)
        _gd.ScissorRectangle = full;
        sb.Begin(samplerState: SamplerState.PointClamp, rasterizerState: rasterizer);
        Widgets.FlushPopups(sb, ui);
        sb.End();

        // Persist focus state for next frame.
        _focusedControl = ui.FocusedControl;
    }

    private static Rectangle ComputePlayerEditorWindow(Rectangle full)
    {
        var w = Math.Min(1080, full.Width - 80);
        var h = Math.Min(760, full.Height - 80);
        w = Math.Max(740, w);
        h = Math.Max(520, h);
        return new Rectangle(full.X + (full.Width - w) / 2, full.Y + (full.Height - h) / 2, w, h);
    }

    private static Rectangle ComputeHelpWindow(Rectangle full)
    {
        var w = Math.Min(1160, full.Width - 80);
        var h = Math.Min(820, full.Height - 80);
        w = Math.Max(820, w);
        h = Math.Max(560, h);
        return new Rectangle(full.X + (full.Width - w) / 2, full.Y + (full.Height - h) / 2, w, h);
    }

    private void OpenHelp()
    {
        _helpOpen = true;
        _helpTabIndex = 0;
        Array.Clear(_helpScrollY, 0, _helpScrollY.Length);

        // Close other overlays/popups to avoid interaction confusion.
        _playerEditorOpen = false;
        _draggingGunAnchor = false;

        _levelDropdownOpen = false;
        _enemyTypeDropdownOpen = false;
        _interactionDropdownOpen = false;
        _weaponDropdownOpen = false;
        _playerAnimDropdownOpen = false;
        _playerGunDropdownOpen = false;

        _focusedControl = null;
    }

    private void DrawHelpOverlayWindow(SpriteBatch sb, UiContext ui, Rectangle window)
    {
        ui.Primitives.FillRect(sb, window, new Color(28, 28, 32));
        ui.Primitives.DrawRect(sb, window, new Color(90, 90, 98), 2);

        var pad = 12;
        var x = window.X + pad;
        var y = window.Y + pad;

        Widgets.Label(sb, ui, new Vector2(x, y), "Help");

        var closeRect = new Rectangle(window.Right - pad - 34, window.Y + pad - 2, 34, 26);
        if (Widgets.Button(sb, ui, closeRect, "X", enabled: true))
        {
            _helpOpen = false;
            return;
        }

        y += 36;

        // Tabs
        const int tabHeight = 28;
        const int tabGap = 6;
        var tabCount = HelpTabLabels.Length;
        var tabAreaW = window.Width - pad * 2;
        var tabW = tabCount <= 0 ? 100 : Math.Max(88, (tabAreaW - (tabCount - 1) * tabGap) / tabCount);
        tabW = Math.Min(tabW, 160);

        var tabX = x;
        var clickedTab = -1;
        for (var i = 0; i < tabCount; i++)
        {
            var r = new Rectangle(tabX, (int)y, tabW, tabHeight);
            var active = i == _helpTabIndex;
            if (DrawHelpTabButton(sb, ui, r, HelpTabLabels[i], active))
                clickedTab = i;

            tabX += tabW + tabGap;
        }

        if (clickedTab >= 0)
        {
            _helpTabIndex = clickedTab;
        }

        y += tabHeight + 10;

        // Content
        var contentRect = new Rectangle(window.X + pad, (int)y, window.Width - pad * 2, window.Bottom - (int)y - pad);
        var tab = (HelpTab)Math.Clamp(_helpTabIndex, 0, HelpTabLabels.Length - 1);
        var text = GetHelpText(tab);
        var scrollIndex = Math.Clamp(_helpTabIndex, 0, _helpScrollY.Length - 1);
        Widgets.ScrollTextArea(sb, ui, contentRect, text, ref _helpScrollY[scrollIndex]);
    }

    private static bool DrawHelpTabButton(SpriteBatch sb, UiContext ui, Rectangle rect, string label, bool active)
    {
        var hovered = ui.Input.IsMouseOver(rect);
        var bg = active
            ? new Color(70, 70, 78)
            : (hovered ? new Color(55, 55, 62) : new Color(42, 42, 48));

        ui.Primitives.FillRect(sb, rect, bg);
        ui.Primitives.DrawRect(sb, rect, active ? new Color(170, 170, 185) : new Color(90, 90, 98));

        var size = ui.Measure(label);
        var pos = new Vector2(rect.X + (rect.Width - size.X) / 2f, rect.Y + (rect.Height - size.Y) / 2f);
        sb.DrawString(ui.Font, label, pos, new Color(230, 230, 230));

        return ui.Input.LeftPressed && hovered;
    }

    private string GetHelpText(HelpTab tab)
    {
        var sb = new System.Text.StringBuilder(capacity: 4000);

        void H(string title)
        {
            sb.AppendLine(title);
            sb.AppendLine(new string('-', Math.Min(36, Math.Max(3, title.Length))));
        }

        switch (tab)
        {
            case HelpTab.Overview:
                H("What this editor does");
                sb.AppendLine("This tool edits game levels by letting you place Tiles, Objects, Enemies, and the Player on a fixed world grid.");
                sb.AppendLine("You can select entities, move them, resize their collider rectangles, and configure interactions (like checkpoints or weapon pickups).");
                sb.AppendLine();
                H("Typical workflow");
                sb.AppendLine("1) Set Content Root (Settings tab / right panel).  The editor reads and writes assets under this folder.");
                sb.AppendLine("2) Pick a Level from the top bar dropdown, then click Edit Level.");
                sb.AppendLine("3) Choose a brush in the left panel (Tile/Object) or an Enemy ID, then click in the canvas to place.");
                sb.AppendLine("4) Click an entity/enemy/player to inspect/edit details in the right panel.");
                sb.AppendLine("5) Click Save (or Ctrl+S) to write changes.");
                sb.AppendLine();
                H("Quick shortcuts");
                sb.AppendLine("- Ctrl+S: Save current level");
                sb.AppendLine("- Ctrl+N: New level");
                sb.AppendLine("- F1: Toggle colliders");
                sb.AppendLine("- F2: Toggle grid");
                sb.AppendLine("- Delete: Delete selected tile/object/enemy");
                sb.AppendLine("- Middle mouse drag: Pan camera");
                break;

            case HelpTab.Level:
                H("Top bar: level management");
                sb.AppendLine("Level dropdown: choose which level key to work with.");
                sb.AppendLine("Edit Level: loads the selected level into the canvas for editing.");
                sb.AppendLine("Save (Ctrl+S): writes the current level data.");
                sb.AppendLine("New Level (Ctrl+N): creates a new level entry.");
                sb.AppendLine();
                H("Top-right: asset upload buttons");
                sb.AppendLine("Upload Background: copies a PNG into the selected level’s Background folder and sets the level to use the standard background path.");
                sb.AppendLine("Upload Tile: copies a PNG into the selected level’s Tiles folder so it appears in the Tiles list.");
                sb.AppendLine("Upload Object: copies a PNG into the selected level’s Objects folder so it appears in the Objects list.");
                sb.AppendLine();
                sb.AppendLine("Tip: Uploading affects the currently selected level key (even if you haven’t clicked Edit Level yet).");
                break;

            case HelpTab.Palette:
                H("Left panel: brushes and creation");
                sb.AppendLine("Player section:");
                sb.AppendLine("- Place Player / Move Player: arms a one-time placement mode; click in the canvas to place/move the player.");
                sb.AppendLine("- Edit Player: opens the global Player Editor (player.json) window.");
                sb.AppendLine();
                sb.AppendLine("Tiles list:");
                sb.AppendLine("- Select a tile texture to make it the active brush, then click the canvas to place tiles.");
                sb.AppendLine();
                sb.AppendLine("Objects list:");
                sb.AppendLine("- Select an object texture to place objects.");
                sb.AppendLine("- Object/Blank: places a transparent object (no texture) that still has a collider.");
                sb.AppendLine();
                sb.AppendLine("Enemies list:");
                sb.AppendLine("- Select an Enemy/<id> entry to make that enemy ID the active brush, then click the canvas to place enemies.");
                break;

            case HelpTab.Canvas:
                H("Canvas navigation");
                sb.AppendLine("- Middle mouse drag pans the camera.");
                sb.AppendLine("- The scrollbars (right/bottom) can be dragged or clicked to jump the camera.");
                sb.AppendLine();
                H("Selection / placement");
                sb.AppendLine("- Left click on Player/Enemy/Entity selects it.");
                sb.AppendLine("- Left click empty space places the active brush (Tile/Object/Enemy). If no brush is active, it clears the selection.");
                sb.AppendLine("- Right click selects without placing (useful when a brush is active). Right click empty clears the selection.");
                sb.AppendLine();
                H("Moving things");
                sb.AppendLine("- Drag with left mouse to move the selected tile/object/enemy/player.");
                sb.AppendLine("- Movement is snapped to the grid.");
                sb.AppendLine();
                H("Colliders");
                sb.AppendLine("- When Colliders are enabled (F1), selected entities/enemies show resize handles on the collider corners.");
                sb.AppendLine("- Drag a handle to resize the collider rectangle.");
                break;

            case HelpTab.Inspector:
                H("Right panel: Inspector");
                sb.AppendLine("The Inspector changes based on what you have selected in the canvas.");
                sb.AppendLine();
                sb.AppendLine("When Player is selected:");
                sb.AppendLine("- Pos X / Pos Y: player position.");
                sb.AppendLine("- Collider fields are shown but read-only here.");
                sb.AppendLine();
                sb.AppendLine("When a Tile/Object is selected:");
                sb.AppendLine("- Pos X / Pos Y: entity position.");
                sb.AppendLine("- Col X / Col Y / Col W / Col H: collider rectangle position and size.");
                sb.AppendLine("- Interaction: behavior to apply when the player overlaps/collides in-game.");
                sb.AppendLine("  Interaction options:");
                foreach (var (id, label) in InteractionOptions)
                {
                    sb.AppendLine($"  - {label} ({id})");
                }
                sb.AppendLine("  Notes:");
                sb.AppendLine("  - InvisibleWall becomes solid (not a trigger). Most other interactions behave like triggers.");
                sb.AppendLine("  - WeaponPickup shows an extra Weapon dropdown to choose which player gun to unlock.");
                sb.AppendLine();
                sb.AppendLine("When an Enemy is selected:");
                sb.AppendLine("- Pos/Col fields work like tiles/objects.");
                sb.AppendLine("- Name: display/name field for the enemy instance.");
                sb.AppendLine("- Type: AI type (Patrol / Charger / Turret).");
                sb.AppendLine("- Boss: marks the enemy as a boss.");
                sb.AppendLine("- FireRate: shots per behavior timing (clamped).");
                sb.AppendLine("- Health: hit points.");
                sb.AppendLine("- Lives: extra lives (for multi-phase enemies).");
                sb.AppendLine("- Sounds: buttons preview enemy SFX (Jump/Shoot/Hit/Dead) from the enemy’s SFX folder.");
                sb.AppendLine();
                H("Right panel: Preview + Settings");
                sb.AppendLine("Preview: shows the currently selected Tile/Object brush texture.");
                sb.AppendLine("Settings: toggles for Colliders (F1) and Grid (F2), plus Content Root selection.");
                break;

            case HelpTab.Player:
                H("Player in the level");
                sb.AppendLine("Placing:");
                sb.AppendLine("- Use the left panel button Place Player / Move Player, then click in the canvas.");
                sb.AppendLine("- The player cannot be placed inside any tile collider; the editor will show a toast if placement is invalid.");
                sb.AppendLine();
                sb.AppendLine("Selecting / moving:");
                sb.AppendLine("- Left click the player to select; drag to move.");
                sb.AppendLine("- Position snaps to the grid and is clamped to the level bounds.");
                sb.AppendLine();
                sb.AppendLine("Player config:");
                sb.AppendLine("- The global player configuration (life, lives, guns, tuning) is edited via the Player Editor tab/window.");
                break;

            case HelpTab.PlayerEditor:
                H("Player Editor window");
                sb.AppendLine("Open it from the left panel: Edit Player.");
                sb.AppendLine("This edits the global player config file (player.json) under your Content Root.");
                sb.AppendLine();
                H("Preview section");
                sb.AppendLine("- Animation dropdown: preview Idle/Walk/Run/Jump/Attack/Dead strips.");
                sb.AppendLine("- Gun overlay: shows where the gun will render. Drag the gun rectangle to change GunAnchorX/GunAnchorY.");
                sb.AppendLine();
                H("Progress section");
                sb.AppendLine("- LifePoints: starting life points.");
                sb.AppendLine("- Lives: starting lives.");
                sb.AppendLine();
                H("Guns section");
                sb.AppendLine("- Gun dropdown: selects which gun entry you are editing.");
                sb.AppendLine("- Name: display name.");
                sb.AppendLine("- FireRate: seconds between shots (0.2 = 5 shots/sec).");
                sb.AppendLine("- Enabled: whether the gun is available.");
                sb.AppendLine("- Sprite: path relative to Content Root.");
                sb.AppendLine("- Pick: copies a PNG into ContentRoot/Player/Gun/ and sets Sprite to Player/Gun/<file>." );
                sb.AppendLine();
                H("Sounds section");
                sb.AppendLine("- Preview buttons try to play Player SFX (Jump/Shoot/Hit/Dead) from ContentRoot/SounEffects/Player/." );
                sb.AppendLine();
                H("Tuning section (PlayerTuningConfig)");
                sb.AppendLine("These values control movement, combat feel, animation timing, and sprite sheet layout.");
                sb.AppendLine("All fields here are numeric and saved back into player.json.");
                sb.AppendLine();
                sb.AppendLine("Movement:");
                sb.AppendLine("- WalkMaxSpeed: max walking speed.");
                sb.AppendLine("- RunMaxSpeed: max running speed.");
                sb.AppendLine("- Acceleration: acceleration toward target speed.");
                sb.AppendLine("- Friction: deceleration when no input.");
                sb.AppendLine("- JumpStrength: initial jump impulse.");
                sb.AppendLine("- Gravity: downward acceleration.");
                sb.AppendLine();
                sb.AppendLine("Combat:");
                sb.AppendLine("- DefaultFireIntervalSeconds: base time between shots.");
                sb.AppendLine("- FireBufferWindowSeconds: input buffering window for firing.");
                sb.AppendLine("- FireIntervalClampMinSeconds: minimum allowed fire interval.");
                sb.AppendLine("- FireIntervalClampMaxSeconds: maximum allowed fire interval.");
                sb.AppendLine("- FireIntervalInvalidThresholdSeconds: values below this are considered invalid.");
                sb.AppendLine();
                sb.AppendLine("Powerups:");
                sb.AppendLine("- RapidFireDurationSeconds: rapid-fire powerup duration.");
                sb.AppendLine("- RapidFireIntervalMultiplier: multiplier applied to fire interval during rapid fire.");
                sb.AppendLine("- HealthPowerUpHealAmount: heal amount for health pickups.");
                sb.AppendLine("- ScoreBoostAmount: score granted by score boost pickups.");
                sb.AppendLine();
                sb.AppendLine("Health + feedback:");
                sb.AppendLine("- MaxHealth: maximum health value.");
                sb.AppendLine("- DamageFlashSeconds: flash duration on damage.");
                sb.AppendLine("- KnockbackImpulse: force applied when hit.");
                sb.AppendLine("- KnockbackDurationSeconds: knockback control time.");
                sb.AppendLine("- KnockbackEaseToControlSpeed: easing speed back to normal control.");
                sb.AppendLine();
                sb.AppendLine("Misc / presentation:");
                sb.AppendLine("- DefaultGroundLevel: baseline Y used by gameplay.");
                sb.AppendLine("- RenderScale: render scale for player sprite preview and in-game.");
                sb.AppendLine("- IdleSpeedThreshold: below this speed, player is considered idle.");
                sb.AppendLine();
                sb.AppendLine("Input thresholds:");
                sb.AppendLine("- MovementInputDeadzone: ignore tiny input values.");
                sb.AppendLine();
                sb.AppendLine("World bounds / clamp:");
                sb.AppendLine("- WorldBoundsClampEpsilon: epsilon used by clamp logic.");
                sb.AppendLine();
                sb.AppendLine("Equipment (player-frame pixel coordinates):");
                sb.AppendLine("- GunAnchorX / GunAnchorY: where the gun attaches on the player.");
                sb.AppendLine("- GunNominalWidth / GunNominalHeight: gun rectangle size for overlay.");
                sb.AppendLine("- GunMuzzleYOffsetFactor: muzzle offset factor.");
                sb.AppendLine();
                sb.AppendLine("Animation tuning:");
                sb.AppendLine("- IdleFrameCount / LocomotionFrameCount / JumpFrameCount / ShootFrameCount / DeathFrameCount: frames per animation.");
                sb.AppendLine("- IdleFps / WalkFps / RunFps / JumpFps / ShootFps / DeathFps: playback speed per animation.");
                sb.AppendLine();
                sb.AppendLine("Sprite sheet layout:");
                sb.AppendLine("- SheetColumns / SheetRows: expected sheet grid.");
                sb.AppendLine("- SheetMinRows: minimum rows allowed.");
                sb.AppendLine("- SheetHasJumpRowMinRows: if rows >= this, sheet is treated as having a dedicated Jump row.");
                sb.AppendLine();
                sb.AppendLine("Row mapping (indices in the sheet):");
                sb.AppendLine("- SheetIdleRow / SheetLocomotionRow");
                sb.AppendLine("- SheetJumpRowWhenPresent / SheetShootRowWhenJumpPresent / SheetDeathRowWhenJumpPresent");
                sb.AppendLine("- SheetJumpRowWhenAbsent / SheetShootRowWhenJumpAbsent / SheetDeathRowWhenJumpAbsent");
                sb.AppendLine();
                sb.AppendLine("State timings:");
                sb.AppendLine("- DeathTimerSecondsWithSheetClips");
                sb.AppendLine("- DeathTimerSecondsWithoutSheetClips");
                break;

            case HelpTab.Settings:
                H("Settings section (right panel)");
                sb.AppendLine("- Colliders (F1): shows collider rectangles and resize handles in the canvas.");
                sb.AppendLine("- Grid (F2): shows the placement grid overlay in the canvas.");
                sb.AppendLine();
                H("Content Root");
                sb.AppendLine("Content Root is the folder containing game Content (Levels, Backgrounds, Fonts, etc.).");
                sb.AppendLine("- Click the Content Root box to open the folder picker.");
                sb.AppendLine("- Or click Choose to open the folder picker.");
                sb.AppendLine("If Content Root is wrong, assets won’t show up and saving/loading may fail.");
                break;

            default:
                sb.AppendLine("No help content.");
                break;
        }

        return sb.ToString();
    }

    private void DrawTopBar(SpriteBatch sb, UiContext ui, Rectangle rect)
    {
        ui.Primitives.FillRect(sb, rect, new Color(28, 28, 32));
        ui.Primitives.DrawRect(sb, rect, new Color(60, 60, 66));

        var x = rect.X + 10;
        var y = rect.Y + 8;

        DrawTopRightUploadButtons(sb, ui, rect, y);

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

    private void DrawTopRightUploadButtons(SpriteBatch sb, UiContext ui, Rectangle topBar, int y)
    {
        var enabled = _levelKeys.Count > 0;

        const int padRight = 10;
        const int gap = 8;
        const int w = 160;
        const int helpW = 32;
        var total = w * 3 + gap * 3 + helpW;
        var startX = topBar.Right - padRight - total;

        var bgRect = new Rectangle(startX, y, w, TopBarButtonHeight);
        var tileRect = new Rectangle(bgRect.Right + gap, y, w, TopBarButtonHeight);
        var objRect = new Rectangle(tileRect.Right + gap, y, w, TopBarButtonHeight);
        var helpRect = new Rectangle(objRect.Right + gap, y, helpW, TopBarButtonHeight);

        if (Widgets.Button(sb, ui, bgRect, "Upload Background", enabled: enabled))
        {
            UploadAssetForSelectedLevel(AssetKind.Background);
        }

        if (Widgets.Button(sb, ui, tileRect, "Upload Tile", enabled: enabled))
        {
            UploadAssetForSelectedLevel(AssetKind.Tile);
        }

        if (Widgets.Button(sb, ui, objRect, "Upload Object", enabled: enabled))
        {
            UploadAssetForSelectedLevel(AssetKind.Object);
        }

        if (Widgets.Button(sb, ui, helpRect, "?", enabled: true))
        {
            OpenHelp();
        }
    }

    private void UploadAssetForSelectedLevel(AssetKind kind)
    {
        if (_levelKeys.Count == 0)
        {
            ShowToast("No level selected", new Color(255, 220, 180));
            return;
        }

        var levelKey = _levelKeys[Math.Clamp(_selectedLevelIndex, 0, _levelKeys.Count - 1)];
        var levelRoot = _paths.GetLevelAssetsRoot(levelKey);

        var subdir = kind switch
        {
            AssetKind.Tile => "Tiles",
            AssetKind.Object => "Objects",
            AssetKind.Background => "Background",
            _ => ""
        };

        if (string.IsNullOrWhiteSpace(subdir))
        {
            ShowToast("Unknown asset kind", new Color(255, 200, 200));
            return;
        }

        var destDir = Path.Combine(levelRoot, subdir);
        Directory.CreateDirectory(destDir);

        if (!FilePicker.TryPickPng(destDir, out var sourcePath) || string.IsNullOrWhiteSpace(sourcePath))
        {
            return;
        }

        if (!File.Exists(sourcePath))
        {
            ShowToast("File does not exist", new Color(255, 200, 200));
            return;
        }

        var ext = Path.GetExtension(sourcePath);
        if (!string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase))
        {
            ShowToast("Only PNG files are supported", new Color(255, 220, 180));
            return;
        }

        var destPath = GetUniqueCopyPath(destDir, Path.GetFileName(sourcePath));

        try
        {
            File.Copy(sourcePath, destPath);
        }
        catch (Exception ex)
        {
            ShowToast($"Upload failed: {ex.Message}", new Color(255, 200, 200));
            return;
        }

        // Ensure the level uses the standard background folder path.
        if (kind == AssetKind.Background && _level is not null && string.Equals(_loadedLevelKey, levelKey, StringComparison.OrdinalIgnoreCase))
        {
            _level.LevelBackground = $"Backgrounds/{levelKey}/Background";
        }

        if (_assetDiscovery is not null && string.Equals(_loadedLevelKey, levelKey, StringComparison.OrdinalIgnoreCase))
        {
            var assets = _assetDiscovery.DiscoverAssets(levelKey);
            _tileAssets = assets.Tiles;
            _objectAssets = assets.Objects;
            _backgroundAssets = assets.Backgrounds;
        }

        var kindLabel = kind.ToString();
        ShowToast($"Uploaded {kindLabel}: {Path.GetFileName(destPath)}", new Color(210, 255, 210));
    }

    private static string GetUniqueCopyPath(string directory, string desiredFileName)
    {
        var baseName = Path.GetFileNameWithoutExtension(desiredFileName);
        var ext = Path.GetExtension(desiredFileName);
        if (string.IsNullOrWhiteSpace(ext))
        {
            ext = ".png";
        }

        var candidate = Path.Combine(directory, baseName + ext);
        if (!File.Exists(candidate))
        {
            return candidate;
        }

        for (var i = 1; i < 10_000; i++)
        {
            candidate = Path.Combine(directory, $"{baseName}_{i}{ext}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }

        // Extremely unlikely; fallback to a GUID.
        return Path.Combine(directory, $"{baseName}_{Guid.NewGuid():N}{ext}");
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
            _blankObjectBrushActive = false;
        }

        // New global player editor button (always clickable).
        var editPlayerBtn = new Rectangle(rect.X + pad, y + 32, rect.Width - pad * 2, 28);
        if (Widgets.Button(sb, ui, editPlayerBtn, "Edit Player", enabled: true))
        {
            OpenPlayerEditor();
        }

        y += 38 + 32;

        Widgets.Label(sb, ui, new Vector2(rect.X + pad, y), "Tiles");
        y += 24;

        // Allocate list heights based on remaining space (player section already consumed some of the panel).
        // This prevents the tiles/objects/enemies lists from overflowing past the bottom of the left panel.
        var availableForLists = rect.Bottom - y - pad;
        var reservedBetweenLists = (pad + 24) * 2; // padding + label height for 2 additional sections
        var listHeight = Math.Max(60, (availableForLists - reservedBetweenLists) / 3);
        var tilesRect = new Rectangle(rect.X + pad, y, rect.Width - pad * 2, listHeight);
        var tileNames = _tileAssets.Select(a => a.RelativeTexturePath).ToList();
        var newIndex = Widgets.ListBox(sb, ui, tilesRect, tileNames, _tileAssetIndex, scroll: ref _tileScroll, itemHeight: 22);
        if (newIndex != _tileAssetIndex)
        {
            _tileAssetIndex = newIndex;
            _objectAssetIndex = -1;
            _enemyIndex = -1;
            _activeEnemyId = null;
            _blankObjectBrushActive = false;
            _placingPlayer = false;
            _activeBrush = (_tileAssetIndex >= 0 && _tileAssetIndex < _tileAssets.Count) ? _tileAssets[_tileAssetIndex] : null;
        }

        y = tilesRect.Bottom + pad;
        Widgets.Label(sb, ui, new Vector2(rect.X + pad, y), "Objects");
        y += 24;

        var objectsRect = new Rectangle(rect.X + pad, y, rect.Width - pad * 2, listHeight);
        var objNames = new List<string>(capacity: _objectAssets.Count + 1) { "Object/Blank" };
        objNames.AddRange(_objectAssets.Select(a => a.RelativeTexturePath));
        newIndex = Widgets.ListBox(sb, ui, objectsRect, objNames, _objectAssetIndex, scroll: ref _objectScroll, itemHeight: 22);
        if (newIndex != _objectAssetIndex)
        {
            _objectAssetIndex = newIndex;
            _tileAssetIndex = -1;
            _enemyIndex = -1;
            _activeEnemyId = null;
            _placingPlayer = false;

            // Index 0 is the synthetic "Blank" entry.
            if (_objectAssetIndex == 0)
            {
                _blankObjectBrushActive = true;
                _activeBrush = null;
            }
            else
            {
                _blankObjectBrushActive = false;
                var realIndex = _objectAssetIndex - 1;
                _activeBrush = (realIndex >= 0 && realIndex < _objectAssets.Count) ? _objectAssets[realIndex] : null;
            }
        }

        y = objectsRect.Bottom + pad;
        Widgets.Label(sb, ui, new Vector2(rect.X + pad, y), "Enemies");
        y += 24;

        var enemiesRect = new Rectangle(rect.X + pad, y, rect.Width - pad * 2, rect.Bottom - y - pad);
        var enemyNames = _enemyIds.Select(id => $"Enemy/{id}").ToList();
        newIndex = Widgets.ListBox(sb, ui, enemiesRect, enemyNames, _enemyIndex, scroll: ref _enemyScroll, itemHeight: 22);
        if (newIndex != _enemyIndex)
        {
            _enemyIndex = newIndex;
            _tileAssetIndex = -1;
            _objectAssetIndex = -1;
            _blankObjectBrushActive = false;
            _placingPlayer = false;
            _activeBrush = null;
            _activeEnemyId = (_enemyIndex >= 0 && _enemyIndex < _enemyIds.Count) ? _enemyIds[_enemyIndex] : null;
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

        var inspectorEnabled = _selectedEntity is not null || _selectedEnemy is not null || _playerSelected;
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
            Widgets.Label(sb, ui, new Vector2(x, y + 6), "Interaction");
            var interactionIndex = Array.FindIndex(InteractionOptions, o => string.Equals(o.Id, _selectedEntity!.Interaction, StringComparison.OrdinalIgnoreCase));
            if (interactionIndex < 0) interactionIndex = 0;
            var interactionRect = new Rectangle((int)(x + 90), (int)y, rect.Width - pad * 2 - 90, 26);
            if (Widgets.Dropdown(sb, ui, interactionRect, InteractionOptionLabels, ref interactionIndex, ref _interactionDropdownOpen, ref _interactionDropdownScroll, maxVisible: 9))
            {
                ApplyInteractionToEntity(_selectedEntity!, InteractionOptions[interactionIndex].Id);
            }

            y += 34;
            if (string.Equals(_selectedEntity!.Interaction, "WeaponPickup", StringComparison.OrdinalIgnoreCase))
            {
                Widgets.Label(sb, ui, new Vector2(x, y + 6), "Weapon");
                var weaponItems = GetWeaponUnlockDropdownItems();
                var weaponIndex = 0;
                if (!string.IsNullOrWhiteSpace(_selectedEntity.WeaponToUnlock))
                {
                    var idx = weaponItems.IndexOf(_selectedEntity.WeaponToUnlock);
                    weaponIndex = idx >= 0 ? idx : 0;
                }

                var weaponRect = new Rectangle((int)(x + 90), (int)y, rect.Width - pad * 2 - 90, 26);
                if (Widgets.Dropdown(sb, ui, weaponRect, weaponItems, ref weaponIndex, ref _weaponDropdownOpen, ref _weaponDropdownScroll, maxVisible: 9))
                {
                    _selectedEntity.WeaponToUnlock = weaponIndex <= 0 ? string.Empty : weaponItems[weaponIndex];
                }

                y += 34;
            }

            var tex = string.IsNullOrWhiteSpace(_selectedEntity.TexturePath) ? "(blank)" : _selectedEntity.TexturePath;
            Widgets.Label(sb, ui, new Vector2(x, y), $"Texture: {tex}", new Color(180, 180, 180));
            y += 26;
        }
        else if (_selectedEnemy is not null)
        {
            y = DrawNumberField(sb, ui, x, y, "Pos X", ref _posX, v => SetSelectedEnemyPositionFromInspector(x: v), enabled: true);
            y = DrawNumberField(sb, ui, x, y, "Pos Y", ref _posY, v => SetSelectedEnemyPositionFromInspector(yBottomLeft: v), enabled: true);

            y += 8;
            y = DrawNumberField(sb, ui, x, y, "Col X", ref _colX, v => SetSelectedEnemyColliderFromInspector(x: v), enabled: true);
            y = DrawNumberField(sb, ui, x, y, "Col Y", ref _colY, v => SetSelectedEnemyColliderFromInspector(yBottomLeft: v), enabled: true);
            y = DrawNumberField(sb, ui, x, y, "Col W", ref _colW, v => SetSelectedEnemyColliderFromInspector(w: v), enabled: true);
            y = DrawNumberField(sb, ui, x, y, "Col H", ref _colH, v => SetSelectedEnemyColliderFromInspector(h: v), enabled: true);

            y += 8;
            Widgets.Label(sb, ui, new Vector2(x, y + 6), "Name");
            var nameRect = new Rectangle((int)(x + 90), (int)y, rect.Width - pad * 2 - 90, 26);
            Widgets.TextBox(sb, ui, nameRect, ref _enemyNameBuf, out var committed, enabled: true);
            if (committed)
                _selectedEnemy.Name = _enemyNameBuf;

            y += 34;
            Widgets.Label(sb, ui, new Vector2(x, y + 6), "Type");
            var typeIndex = Array.FindIndex(EnemyTypeLabels, s => string.Equals(s, _selectedEnemy.Type, StringComparison.OrdinalIgnoreCase));
            if (typeIndex < 0) typeIndex = 0;
            var typeRect = new Rectangle((int)(x + 90), (int)y, rect.Width - pad * 2 - 90, 26);
            if (Widgets.Dropdown(sb, ui, typeRect, EnemyTypeLabels, ref typeIndex, ref _enemyTypeDropdownOpen, ref _enemyTypeDropdownScroll, maxVisible: 6))
            {
                _selectedEnemy.Type = EnemyTypeLabels[typeIndex];
            }

            y += 34;
            var bossRect = new Rectangle((int)x, (int)y, rect.Width - pad * 2, 22);
            var newBoss = Widgets.Checkbox(sb, ui, bossRect, "Boss", _selectedEnemy.IsBoss, enabled: true);
            if (newBoss != _selectedEnemy.IsBoss)
            {
                _selectedEnemy.IsBoss = newBoss;
            }
            y += 30;

            // Enemy tuning
            Widgets.Label(sb, ui, new Vector2(x, y + 6), "FireRate");
            var frRect = new Rectangle((int)(x + 90), (int)y, rect.Width - pad * 2 - 90, 26);
            Widgets.TextBox(sb, ui, frRect, ref _enemyFireRateBuf, out var frCommitted, enabled: true);
            if (frCommitted)
            {
                if (float.TryParse(_enemyFireRateBuf, NumberStyles.Float, CultureInfo.InvariantCulture, out var fr)
                    || float.TryParse(_enemyFireRateBuf, out fr))
                {
                    _selectedEnemy.FireRate = Math.Clamp(fr, 0f, 999f);
                    _enemyFireRateBuf = _selectedEnemy.FireRate.ToString(CultureInfo.InvariantCulture);
                }
            }
            y += 34;

            Widgets.Label(sb, ui, new Vector2(x, y + 6), "Health");
            var hpRect = new Rectangle((int)(x + 90), (int)y, rect.Width - pad * 2 - 90, 26);
            Widgets.TextBox(sb, ui, hpRect, ref _enemyHealthBuf, out var hpCommitted, enabled: true);
            if (hpCommitted)
            {
                if (int.TryParse(_enemyHealthBuf, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hp)
                    || int.TryParse(_enemyHealthBuf, out hp))
                {
                    _selectedEnemy.Health = Math.Clamp(hp, 0, 999);
                    _enemyHealthBuf = _selectedEnemy.Health.ToString(CultureInfo.InvariantCulture);
                }
            }
            y += 34;

            Widgets.Label(sb, ui, new Vector2(x, y + 6), "Lives");
            var livesRect = new Rectangle((int)(x + 90), (int)y, rect.Width - pad * 2 - 90, 26);
            Widgets.TextBox(sb, ui, livesRect, ref _enemyLivesBuf, out var livesCommitted, enabled: true);
            if (livesCommitted)
            {
                if (int.TryParse(_enemyLivesBuf, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lives)
                    || int.TryParse(_enemyLivesBuf, out lives))
                {
                    _selectedEnemy.Lives = Math.Clamp(lives, 0, 99);
                    _enemyLivesBuf = _selectedEnemy.Lives.ToString(CultureInfo.InvariantCulture);
                }
            }
            y += 34;

            Widgets.Label(sb, ui, new Vector2(x, y), $"EnemyId: {_selectedEnemy.EnemyId}", new Color(180, 180, 180));
            y += 26;

            // Sounds
            Widgets.Label(sb, ui, new Vector2(x, y), "Sounds", new Color(220, 220, 220));
            y += 24;

            var enemySfxRoot = Path.Combine(_paths.ContentRoot, "SounEffects", "Enemies", _selectedEnemy.EnemyId.ToString(CultureInfo.InvariantCulture));
            y = DrawSfxPreviewButton(sb, ui, rect, x, y, enemySfxRoot, "Jump.wav", "Preview Jump");
            y = DrawSfxPreviewButton(sb, ui, rect, x, y, enemySfxRoot, "Shoot.wav", "Preview Shoot");
            y = DrawSfxPreviewButton(sb, ui, rect, x, y, enemySfxRoot, "Hit.wav", "Preview Hit");
            y = DrawSfxPreviewButton(sb, ui, rect, x, y, enemySfxRoot, "Dead.wav", "Preview Dead");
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
            Widgets.Label(sb, ui, new Vector2(x, y), "Interaction:", new Color(150, 150, 150));
            y += 26;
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
            var label = _blankObjectBrushActive ? "(blank)" : "(none)";
            Widgets.Label(sb, ui, new Vector2(previewRect.X + 8, previewRect.Y + 8), label, new Color(150, 150, 150));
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

    private static void ApplyInteractionToEntity(PlacedEntity entity, string interactionId)
    {
        interactionId = string.IsNullOrWhiteSpace(interactionId) ? "None" : interactionId;
        entity.Interaction = interactionId;

        // Keep legacy trigger state when interaction is "None" (back-compat for old levels).
        if (string.Equals(interactionId, "None", StringComparison.OrdinalIgnoreCase))
            return;

        // InvisibleWall is solid, everything else is trigger-like.
        // EnemyWall is a trigger volume that affects enemies in-game.
        entity.IsTrigger = interactionId is "InvisibleWall" ? false : true;

        if (interactionId != "WeaponPickup")
            entity.WeaponToUnlock = string.Empty;
    }

    private List<string> GetWeaponUnlockDropdownItems()
    {
        // Load player.json lazily so the inspector can offer weapons even if the player editor was never opened.
        if (_playerConfig is null)
        {
            try
            {
                var path = Path.Combine(_paths.ContentRoot, "Player", "player.json");
                if (PlayerConfigStore.TryLoad(path, out var cfg, out _))
                    _playerConfig = cfg;
            }
            catch
            {
                // Ignore. We can still present an empty list.
            }

            _playerConfig ??= new PlayerConfigFile();
        }

        var items = new List<string> { "(none)" };
        if (_playerConfig.Guns is { Count: > 0 } guns)
        {
            foreach (var g in guns)
            {
                var name = g.Name ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(name))
                    items.Add(name);
            }
        }

        return items;
    }

    private void OpenPlayerEditor()
    {
        _playerEditorOpen = true;
        _playerEditorDirty = false;
        _playerEditorTuningScrollY = 0;
        _draggingGunAnchor = false;
        LoadPlayerConfigForEditor();
    }

    private void LoadPlayerConfigForEditor()
    {
        _playerConfigLoadError = null;
        _playerConfigPath = Path.Combine(_paths.ContentRoot, "Player", "player.json");

        if (!PlayerConfigStore.TryLoad(_playerConfigPath, out var cfg, out var error))
        {
            _playerConfig = new PlayerConfigFile();
            _playerConfigLoadError = error ?? "Failed to load player.json";
        }
        else
        {
            _playerConfig = cfg;
            _playerConfigLoadError = error;
        }

        SyncPlayerEditorBuffersFromConfig();
    }

    private void SyncPlayerEditorBuffersFromConfig()
    {
        var cfg = _playerConfig ??= new PlayerConfigFile();
        cfg.Tuning ??= new PlayerTuningConfig();
        cfg.Guns ??= new List<PlayerGunConfig>();

        _lifePointsBuf = cfg.LifePoints.ToString(CultureInfo.InvariantCulture);
        _livesBuf = cfg.Lives.ToString(CultureInfo.InvariantCulture);

        if (_playerGunIndex < 0) _playerGunIndex = 0;
        if (_playerGunIndex >= cfg.Guns.Count) _playerGunIndex = Math.Max(0, cfg.Guns.Count - 1);
        if (cfg.Guns.Count > 0)
        {
            var g = cfg.Guns[_playerGunIndex];
            _gunNameBuf = g.Name ?? string.Empty;
            _gunPathBuf = g.Path ?? string.Empty;
            _gunFireRateBuf = g.FireRate.ToString(CultureInfo.InvariantCulture);
            _gunEnabledBuf = g.Enabled;
        }
        else
        {
            _gunNameBuf = string.Empty;
            _gunPathBuf = string.Empty;
            _gunFireRateBuf = "0.2";
            _gunEnabledBuf = true;
        }

        _tuningBuffers.Clear();
        foreach (var prop in GetTuningEditableProperties())
        {
            var val = prop.GetValue(cfg.Tuning);
            var s = val switch
            {
                float f => f.ToString(CultureInfo.InvariantCulture),
                int i => i.ToString(CultureInfo.InvariantCulture),
                _ => val?.ToString() ?? string.Empty
            };
            _tuningBuffers[prop.Name] = s;
        }
    }

    private static IReadOnlyList<PropertyInfo> GetTuningEditableProperties()
    {
        // Only expose numeric (int/float) properties.
        var props = typeof(PlayerTuningConfig)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && (p.PropertyType == typeof(int) || p.PropertyType == typeof(float)))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToList();
        return props;
    }

    private Rectangle DrawPlayerEditorOverlayWindow(SpriteBatch sb, UiContext ui, Rectangle window, GameTime gameTime)
    {
        if (_primitives is null || _textures is null)
            return Rectangle.Empty;

        ui.Primitives.FillRect(sb, window, new Color(28, 28, 32));
        ui.Primitives.DrawRect(sb, window, new Color(90, 90, 98), 2);

        var pad = 12;
        var x = window.X + pad;
        var y = window.Y + pad;

        Widgets.Label(sb, ui, new Vector2(x, y), "Player Editor");

        var closeRect = new Rectangle(window.Right - pad - 34, window.Y + pad - 2, 34, 26);
        if (Widgets.Button(sb, ui, closeRect, "X", enabled: true))
        {
            _playerEditorOpen = false;
            _draggingGunAnchor = false;
            return Rectangle.Empty;
        }

        var saveRect = new Rectangle(window.Right - pad - 34 - 92, window.Y + pad - 2, 88, 26);

        var now = DateTime.UtcNow;
        if (_playerEditorSaveInlineMessage is not null && now >= _playerEditorSaveInlineUntilUtc)
        {
            _playerEditorSaveInlineMessage = null;
        }

        if (_playerEditorSaveInlineMessage is not null)
        {
            var textSize = ui.Measure(_playerEditorSaveInlineMessage);
            var msgX = saveRect.X - 10 - textSize.X;
            var msgY = saveRect.Y + (saveRect.Height - textSize.Y) / 2f;
            var msgColor = _playerEditorSaveInlineMessage.Contains("OK", StringComparison.OrdinalIgnoreCase)
                ? new Color(180, 255, 190)
                : new Color(255, 200, 200);
            Widgets.Label(sb, ui, new Vector2(msgX, msgY), _playerEditorSaveInlineMessage, msgColor);
        }

        var saveEnabled = now >= _playerEditorSaveInlineUntilUtc;
        if (Widgets.Button(sb, ui, saveRect, _playerEditorDirty ? "Save*" : "Save", enabled: saveEnabled))
        {
            SavePlayerConfigFromEditor();
        }

        y += 34;

        // Config path label
        var pathLabel = _playerConfigPath is null ? "Path: (unknown)" : $"Path: {MakeContentRelative(_playerConfigPath)}";
        Widgets.Label(sb, ui, new Vector2(x, y), pathLabel, new Color(170, 170, 170));
        y += 22;

        if (!string.IsNullOrWhiteSpace(_playerConfigLoadError))
        {
            Widgets.Label(sb, ui, new Vector2(x, y), $"Load warning: {_playerConfigLoadError}", new Color(255, 210, 210));
            y += 22;
        }

        // Two columns: preview (left) + fields (right)
        var inner = new Rectangle(window.X + pad, (int)y, window.Width - pad * 2, window.Bottom - (int)y - pad);
        var previewW = Math.Min(420, inner.Width / 2);
        var previewRect = new Rectangle(inner.X, inner.Y, previewW, inner.Height);
        var fieldsRect = new Rectangle(previewRect.Right + pad, inner.Y, inner.Width - previewW - pad, inner.Height);

        DrawPlayerEditorPreview(sb, ui, previewRect, gameTime);

        return DrawPlayerEditorFieldsNonTuning(sb, ui, fieldsRect);
    }

    private void DrawPlayerEditorTuningOnly(SpriteBatch sb, UiContext ui, Rectangle tuningRect)
    {
        var cfg = _playerConfig;
        if (cfg is null)
            return;

        DrawPlayerEditorTuningScrollable(sb, ui, tuningRect, cfg);
    }

    private void SavePlayerConfigFromEditor()
    {
        // Show a small inline status next to the Save button for 2 seconds.
        void SetInlineStatus(string message)
        {
            _playerEditorSaveInlineMessage = message;
            _playerEditorSaveInlineUntilUtc = DateTime.UtcNow.AddSeconds(2);
        }

        if (_playerConfigPath is null)
        {
            SetInlineStatus("Save Failed");
            return;
        }

        ApplyPlayerEditorBuffersToConfig();

        if (_playerConfig is null)
            _playerConfig = new PlayerConfigFile();

        if (!PlayerConfigStore.TrySave(_playerConfigPath, _playerConfig, out var error))
        {
            SetInlineStatus("Save Failed");
            return;
        }

        _playerEditorDirty = false;
        SetInlineStatus("Save OK");
    }

    private void ApplyPlayerEditorBuffersToConfig()
    {
        var cfg = _playerConfig;
        if (cfg is null)
            return;

        if (int.TryParse(_lifePointsBuf, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lp) || int.TryParse(_lifePointsBuf, out lp))
            cfg.LifePoints = Math.Clamp(lp, 0, 999);

        if (int.TryParse(_livesBuf, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lives) || int.TryParse(_livesBuf, out lives))
            cfg.Lives = Math.Clamp(lives, 0, 999);

        if (cfg.Guns is { Count: > 0 } guns)
        {
            var idx = Math.Clamp(_playerGunIndex, 0, guns.Count - 1);
            var g = guns[idx];

            g.Name = _gunNameBuf ?? string.Empty;
            g.Path = _gunPathBuf ?? string.Empty;

            if (float.TryParse(_gunFireRateBuf, NumberStyles.Float, CultureInfo.InvariantCulture, out var fr) || float.TryParse(_gunFireRateBuf, out fr))
                g.FireRate = fr;

            g.Enabled = _gunEnabledBuf;
        }
    }

    private enum PlayerAnim
    {
        Idle,
        Walk,
        Run,
        Jump,
        Attack,
        Dead
    }

    private void DrawPlayerEditorPreview(SpriteBatch sb, UiContext ui, Rectangle rect, GameTime gameTime)
    {
        if (_textures is null)
            return;

        ui.Primitives.FillRect(sb, rect, new Color(22, 22, 26));
        ui.Primitives.DrawRect(sb, rect, new Color(60, 60, 66));

        var pad = 10;
        var x = rect.X + pad;
        var y = rect.Y + pad;

        Widgets.Label(sb, ui, new Vector2(x, y), "Preview");
        y += 22;

        var ddRect = new Rectangle(x, y, rect.Width - pad * 2, 26);
        y += 36;

        // Draw the frame area first so the dropdown list can render on top.
        var frameRect = new Rectangle(x, y, rect.Width - pad * 2, rect.Bottom - y - pad);
        ui.Primitives.FillRect(sb, frameRect, new Color(34, 34, 38));
        ui.Primitives.DrawRect(sb, frameRect, new Color(90, 90, 98));

        // Dropdown drawn after the frame so its opened list isn't covered.
        Widgets.Dropdown(sb, ui, ddRect, _playerAnimItems, ref _playerAnimIndex, ref _playerAnimDropdownOpen, ref _playerAnimDropdownScroll, maxVisible: 8);

        var cfg = _playerConfig;
        if (cfg?.Tuning is null)
        {
            Widgets.Label(sb, ui, new Vector2(frameRect.X + 8, frameRect.Y + 8), "(no config)", new Color(150, 150, 150));
            return;
        }

        var anim = (PlayerAnim)Math.Clamp(_playerAnimIndex, 0, Enum.GetValues(typeof(PlayerAnim)).Length - 1);
        var stripPath = TryGetPlayerAnimStripPath(anim);
        if (string.IsNullOrWhiteSpace(stripPath) || !File.Exists(stripPath))
        {
            Widgets.Label(sb, ui, new Vector2(frameRect.X + 8, frameRect.Y + 8), "(missing animation strip)", new Color(150, 150, 150));
            return;
        }

        var stripTex = GetOrCreatePlayerPreviewStripTexture(stripPath);
        var (frames, fps) = GetAnimTiming(cfg.Tuning, anim);
        frames = Math.Max(1, frames);
        fps = Math.Max(0.1f, fps);

        var t = (float)gameTime.TotalGameTime.TotalSeconds;
        var frameIndex = (int)(t * fps) % frames;

        var src = GetAnimFrameSourceRect(stripPath, stripTex, frames, frameIndex);

        // Draw player scaled similarly to the game, but ensure it fits in the preview.
        var desiredScale = Math.Max(1f, cfg.Tuning.RenderScale);
        var maxScaleX = (frameRect.Width - 20) / (float)PlayerWidth;
        var maxScaleY = (frameRect.Height - 20) / (float)PlayerHeight;
        var scale = MathF.Min(desiredScale, MathF.Min(maxScaleX, maxScaleY));
        scale = MathF.Max(1f, scale);

        var dw = (int)MathF.Round(PlayerWidth * scale);
        var dh = (int)MathF.Round(PlayerHeight * scale);
        var dx = frameRect.X + (frameRect.Width - dw) / 2;
        var dy = frameRect.Y + (frameRect.Height - dh) / 2;
        var dest = new Rectangle(dx, dy, dw, dh);

        sb.Draw(stripTex, dest, src, Color.White);

        // Gun overlay (rect + sprite when available)
        DrawGunOverlayInPreview(sb, ui, dest, cfg);
    }

    private Texture2D GetOrCreatePlayerPreviewStripTexture(string stripPath)
    {
        if (_textures is null || _gd is null)
            return _textures!.GetOrLoad(stripPath);

        // If we've already created a processed preview texture for this strip, use it.
        if (_playerPreviewStripTextureCache.TryGetValue(stripPath, out var cached))
            return cached;

        var baseTex = _textures.GetOrLoad(stripPath);

        try
        {
            using var img = Image.Load<Rgba32>(stripPath);

            var w = img.Width;
            var h = img.Height;

            if (w <= 0 || h <= 0)
                return baseTex;

            // Border-connected color keying:
            // - pick a background reference from the corners
            // - flood-fill from the image edges
            // - only pixels connected to the border and close to the bg color become transparent
            // This avoids wiping out interior pixels that happen to be similar (e.g. whites in the sprite).
            static int Dist(Rgba32 a, Rgba32 b)
                => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

            var c0 = img[0, 0];
            var c1 = img[w - 1, 0];
            var c2 = img[0, h - 1];
            var c3 = img[w - 1, h - 1];

            // Choose the corner color that best represents the background.
            var bg = c0;
            var best = Dist(c0, c1) + Dist(c0, c2) + Dist(c0, c3);
            var score1 = Dist(c1, c0) + Dist(c1, c2) + Dist(c1, c3);
            if (score1 < best) { best = score1; bg = c1; }
            var score2 = Dist(c2, c0) + Dist(c2, c1) + Dist(c2, c3);
            if (score2 < best) { best = score2; bg = c2; }
            var score3 = Dist(c3, c0) + Dist(c3, c1) + Dist(c3, c2);
            if (score3 < best) { best = score3; bg = c3; }

            // Tolerance in RGB manhattan distance (0..765). 60 is fairly strict but works for slightly off-white.
            const int tol = 60;
            bool CloseTo(Rgba32 p) => Dist(p, bg) <= tol;

            var visited = new bool[w * h];
            var isBg = new bool[w * h];
            var q = new Queue<Point>(capacity: Math.Min(w * h, 4096));

            void EnqueueIfBg(int x, int y)
            {
                if ((uint)x >= (uint)w || (uint)y >= (uint)h)
                    return;
                var idx = y * w + x;
                if (visited[idx])
                    return;
                visited[idx] = true;
                if (!CloseTo(img[x, y]))
                    return;
                isBg[idx] = true;
                q.Enqueue(new Point(x, y));
            }

            // Seed with all border pixels.
            for (var x = 0; x < w; x++)
            {
                EnqueueIfBg(x, 0);
                EnqueueIfBg(x, h - 1);
            }
            for (var y = 0; y < h; y++)
            {
                EnqueueIfBg(0, y);
                EnqueueIfBg(w - 1, y);
            }

            // Flood fill.
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                EnqueueIfBg(p.X - 1, p.Y);
                EnqueueIfBg(p.X + 1, p.Y);
                EnqueueIfBg(p.X, p.Y - 1);
                EnqueueIfBg(p.X, p.Y + 1);
            }

            var total = w * h;
            var data = new Color[total];
            for (var py = 0; py < h; py++)
            {
                for (var px = 0; px < w; px++)
                {
                    var idx = py * w + px;
                    var p = img[px, py];
                    if (isBg[idx])
                    {
                        data[idx] = new Color((byte)0, (byte)0, (byte)0, (byte)0);
                    }
                    else
                    {
                        data[idx] = new Color(p.R, p.G, p.B, p.A);
                    }
                }
            }

            var tex = new Texture2D(_gd, img.Width, img.Height, false, SurfaceFormat.Color);
            tex.SetData(data);
            _playerPreviewStripTextureCache[stripPath] = tex;
            return tex;
        }
        catch
        {
            return baseTex;
        }
    }

    private Rectangle GetAnimFrameSourceRect(string stripPath, Texture2D stripTex, int requiredFrames, int frameIndex)
    {
        if (string.IsNullOrWhiteSpace(stripPath))
            return new Rectangle(0, 0, Math.Max(1, stripTex.Width), Math.Max(1, stripTex.Height));

        if (!_animStripCache.TryGetValue(stripPath, out var cache) || cache.Crops.Length == 0)
        {
            cache = BuildAnimStripCache(stripPath, stripTex, requiredFrames);
            _animStripCache[stripPath] = cache;
        }

        var idx = cache.Crops.Length > 0 ? Math.Abs(frameIndex) % cache.Crops.Length : 0;
        var r = cache.Crops.Length > 0 ? cache.Crops[idx] : new Rectangle(0, 0, stripTex.Width, stripTex.Height);
        if (r.Width <= 0 || r.Height <= 0)
            return new Rectangle(0, 0, Math.Max(1, stripTex.Width), Math.Max(1, stripTex.Height));
        return r;
    }

    private static AnimStripCache BuildAnimStripCache(string stripPath, Texture2D stripTex, int requiredFrames)
    {
        var cache = new AnimStripCache();

        try
        {
            using var img = Image.Load<Rgba32>(stripPath);
            requiredFrames = Math.Max(1, requiredFrames);

            // These sprite strips are authored as 1-row horizontal strips (e.g. 1024x128).
            // Prefer inferring frame width from strip height so slicing is stable regardless of tuning counts.
            var w = img.Width;
            var h = img.Height;
            var frameH = Math.Max(1, h);

            var frameW = (h > 0 && (w % h) == 0)
                ? h
                : ((h % 2 == 0 && (w % (h / 2)) == 0) ? (h / 2) : Math.Max(1, w / requiredFrames));

            frameW = Math.Clamp(frameW, 1, Math.Max(1, w));
            var cols = Math.Max(1, w / frameW);
            var rows = Math.Max(1, h / frameH);
            var totalFrames = Math.Clamp(cols * rows, 1, 256);

            cache.FrameW = frameW;
            cache.FrameH = frameH;
            cache.Cols = cols;

            var crops = new Rectangle[totalFrames];

            for (var i = 0; i < totalFrames; i++)
            {
                var tx = (i % cols) * frameW;
                var ty = (i / cols) * frameH;
                var tw = Math.Min(frameW, img.Width - tx);
                var th = Math.Min(frameH, img.Height - ty);
                if (tw <= 0 || th <= 0)
                {
                    crops[i] = new Rectangle(0, 0, Math.Min(frameW, img.Width), Math.Min(frameH, img.Height));
                    continue;
                }

                crops[i] = new Rectangle(tx, ty, tw, th);
            }

            cache.Crops = crops;
        }
        catch
        {
            cache.FrameW = Math.Max(1, stripTex.Width);
            cache.FrameH = Math.Max(1, stripTex.Height);
            cache.Cols = 1;
            cache.Crops = new[] { new Rectangle(0, 0, Math.Max(1, stripTex.Width), Math.Max(1, stripTex.Height)) };
        }

        return cache;
    }

    private void DrawGunOverlayInPreview(SpriteBatch sb, UiContext ui, Rectangle playerDest, PlayerConfigFile cfg)
    {
        if (cfg.Tuning is null)
            return;

        var scale = Math.Max(1f, cfg.Tuning.RenderScale);
        var maxScaleX = playerDest.Width / (float)PlayerWidth;
        var maxScaleY = playerDest.Height / (float)PlayerHeight;
        scale = MathF.Min(scale, MathF.Min(maxScaleX, maxScaleY));
        scale = MathF.Max(1f, scale);

        var anchorX = Math.Clamp(cfg.Tuning.GunAnchorX, 0, PlayerWidth);
        var anchorY = Math.Clamp(cfg.Tuning.GunAnchorY, 0, PlayerHeight);
        var gunW = Math.Max(1, cfg.Tuning.GunNominalWidth);
        var gunH = Math.Max(1, cfg.Tuning.GunNominalHeight);

        var gunRect = new Rectangle(
            (int)MathF.Round(playerDest.X + anchorX * scale),
            (int)MathF.Round(playerDest.Y + anchorY * scale),
            (int)MathF.Round(gunW * scale),
            (int)MathF.Round(gunH * scale));

        // Drag to move gun anchor.
        if (_input.LeftPressed && gunRect.Contains(_input.MousePosition))
        {
            _draggingGunAnchor = true;
            _gunDragOffset = new Point(_input.MousePosition.X - gunRect.X, _input.MousePosition.Y - gunRect.Y);
            ui.FocusedControl = gunRect;
        }

        if (_draggingGunAnchor)
        {
            if (_input.LeftDown)
            {
                var mx = _input.MousePosition.X - _gunDragOffset.X;
                var my = _input.MousePosition.Y - _gunDragOffset.Y;

                var newAnchorX = (int)MathF.Round((mx - playerDest.X) / scale);
                var newAnchorY = (int)MathF.Round((my - playerDest.Y) / scale);

                newAnchorX = Math.Clamp(newAnchorX, 0, PlayerWidth);
                newAnchorY = Math.Clamp(newAnchorY, 0, PlayerHeight);

                if (newAnchorX != cfg.Tuning.GunAnchorX || newAnchorY != cfg.Tuning.GunAnchorY)
                {
                    cfg.Tuning.GunAnchorX = newAnchorX;
                    cfg.Tuning.GunAnchorY = newAnchorY;
                    _tuningBuffers[nameof(PlayerTuningConfig.GunAnchorX)] = newAnchorX.ToString(CultureInfo.InvariantCulture);
                    _tuningBuffers[nameof(PlayerTuningConfig.GunAnchorY)] = newAnchorY.ToString(CultureInfo.InvariantCulture);
                    _playerEditorDirty = true;
                }
            }

            if (_input.LeftReleased)
                _draggingGunAnchor = false;
        }

        ui.Primitives.DrawRect(sb, gunRect, _draggingGunAnchor ? new Color(255, 230, 120) : new Color(200, 200, 210), 2);

        // Draw gun sprite if configured.
        if (_playerConfig?.Guns is { Count: > 0 } guns)
        {
            var idx = Math.Clamp(_playerGunIndex, 0, guns.Count - 1);
            var gun = guns[idx];
            if (!string.IsNullOrWhiteSpace(gun.Path))
            {
                var gunAbs = ResolveConfiguredContentPath(gun.Path);
                if (!string.IsNullOrWhiteSpace(gunAbs) && File.Exists(gunAbs) && _textures is not null)
                {
                    var gunTex = _textures.GetOrLoad(gunAbs);
                    sb.Draw(gunTex, gunRect, Color.White);
                }
            }
        }
    }

    private Rectangle DrawPlayerEditorFieldsNonTuning(SpriteBatch sb, UiContext ui, Rectangle rect)
    {
        ui.Primitives.FillRect(sb, rect, new Color(22, 22, 26));
        ui.Primitives.DrawRect(sb, rect, new Color(60, 60, 66));

        var pad = 10;
        var x = (float)(rect.X + pad);
        var y = (float)(rect.Y + pad);
        var labelColor = new Color(220, 220, 220);

        var cfg = _playerConfig;
        if (cfg is null)
        {
            Widgets.Label(sb, ui, new Vector2(x, rect.Y + pad), "(no config loaded)", new Color(150, 150, 150));
            return Rectangle.Empty;
        }

        // Basic
        Widgets.Label(sb, ui, new Vector2(x, y), "Progress", labelColor);
        y += 26;

        y = DrawIntField(sb, ui, x, y, "LifePoints", ref _lifePointsBuf, v => { cfg.LifePoints = Math.Clamp(v, 0, 999); _playerEditorDirty = true; });
        y = DrawIntField(sb, ui, x, y, "Lives", ref _livesBuf, v => { cfg.Lives = Math.Clamp(v, 0, 999); _playerEditorDirty = true; });
        y += 10;

        ui.Primitives.FillRect(sb, new Rectangle(rect.X + pad, (int)y, rect.Width - pad * 2, 1), new Color(60, 60, 66));
        y += 14;

        // Guns
        Widgets.Label(sb, ui, new Vector2(x, y), "Guns", labelColor);
        y += 22;

        if (cfg.Guns == null)
            cfg.Guns = new List<PlayerGunConfig>();

        var gunNames = cfg.Guns.Count == 0
            ? new List<string> { "(none)" }
            : cfg.Guns.Select((g, i) => string.IsNullOrWhiteSpace(g.Name) ? $"Gun {i + 1}" : g.Name).ToList();

        var gunDdRect = new Rectangle((int)x, (int)y, rect.Width - pad * 2, 26);
        var wasGunDropdownOpen = _playerGunDropdownOpen;

        // Important: when open, the dropdown list must render on top of the fields below.
        // We therefore draw it at the end of the panel pass when it's open.
        if (!wasGunDropdownOpen)
        {
            var gunIndexLocal = _playerGunIndex;
            Widgets.Dropdown(sb, ui, gunDdRect, gunNames, ref gunIndexLocal, ref _playerGunDropdownOpen, ref _playerGunDropdownScroll, maxVisible: 8);
            if (gunIndexLocal != _playerGunIndex)
            {
                _playerGunIndex = gunIndexLocal;
                SyncPlayerEditorBuffersFromConfig();
            }
        }
        y += 36;

        if (cfg.Guns.Count > 0)
        {
            var g = cfg.Guns[Math.Clamp(_playerGunIndex, 0, cfg.Guns.Count - 1)];

            y = DrawTextField(sb, ui, x, y, "Name", ref _gunNameBuf, s => { g.Name = s; _playerEditorDirty = true; });
            y = DrawFloatField(sb, ui, x, y, "FireRate", ref _gunFireRateBuf, f => { g.FireRate = f; _playerEditorDirty = true; });

            // Enabled checkbox
            var enabledRect = new Rectangle((int)x, (int)y, rect.Width - pad * 2, 24);
            var newEnabled = Widgets.Checkbox(sb, ui, enabledRect, "Enabled", _gunEnabledBuf, enabled: true);
            if (newEnabled != _gunEnabledBuf)
            {
                _gunEnabledBuf = newEnabled;
                g.Enabled = newEnabled;
                _playerEditorDirty = true;
            }
            y += 30;

            // Path + pick button
            Widgets.Label(sb, ui, new Vector2(x, y + 6), "Sprite");
            var pathRect = new Rectangle((int)(x + 70), (int)y, rect.Width - pad * 2 - 70 - 74, 26);
            Widgets.TextBox(sb, ui, pathRect, ref _gunPathBuf, out var committed, enabled: true);
            if (committed)
            {
                g.Path = _gunPathBuf;
                _playerEditorDirty = true;
            }

            var pickRect = new Rectangle(pathRect.Right + 6, pathRect.Y, 68, 26);
            if (Widgets.Button(sb, ui, pickRect, "Pick", enabled: true))
            {
                if (FilePicker.TryPickPng(_paths.ContentRoot, out var picked) && !string.IsNullOrWhiteSpace(picked))
                {
                    try
                    {
                        var destDir = Path.Combine(_paths.ContentRoot, "Player", "Gun");
                        Directory.CreateDirectory(destDir);

                        var fileName = Path.GetFileName(picked);
                        if (string.IsNullOrWhiteSpace(fileName))
                        {
                            ShowToast("Invalid file name", new Color(255, 220, 200));
                        }
                        else
                        {
                            var destAbs = Path.Combine(destDir, fileName);
                            var srcFull = Path.GetFullPath(picked);
                            var dstFull = Path.GetFullPath(destAbs);

                            if (!srcFull.Equals(dstFull, StringComparison.OrdinalIgnoreCase))
                            {
                                File.Copy(srcFull, dstFull, overwrite: true);
                            }

                            var rel = $"Player/Gun/{fileName}";
                            _gunPathBuf = rel;
                            g.Path = rel;
                            _playerEditorDirty = true;
                        }
                    }
                    catch (Exception ex)
                    {
                        ShowToast($"Copy failed: {ex.Message}", new Color(255, 220, 200));
                    }
                }
            }

            y += 34;
        }
        else
        {
            Widgets.Label(sb, ui, new Vector2(x, y), "(No guns in config)", new Color(150, 150, 150));
            y += 24;
        }

        y += 6;
        ui.Primitives.FillRect(sb, new Rectangle(rect.X + pad, (int)y, rect.Width - pad * 2, 1), new Color(60, 60, 66));
        y += 14;

        // Sounds
        Widgets.Label(sb, ui, new Vector2(x, y), "Sounds", labelColor);
        y += 24;

        var sfxRoot = Path.Combine(_paths.ContentRoot, "SounEffects", "Player");
        y = DrawSfxPreviewButton(sb, ui, rect, x, y, sfxRoot, "Jump.wav", "Preview Jump");
        y = DrawSfxPreviewButton(sb, ui, rect, x, y, sfxRoot, "Shoot.wav", "Preview Shoot");
        y = DrawSfxPreviewButton(sb, ui, rect, x, y, sfxRoot, "Hit.wav", "Preview Hit");
        y = DrawSfxPreviewButton(sb, ui, rect, x, y, sfxRoot, "Dead.wav", "Preview Dead");

        y += 6;
        ui.Primitives.FillRect(sb, new Rectangle(rect.X + pad, (int)y, rect.Width - pad * 2, 1), new Color(60, 60, 66));
        y += 14;

        // Tuning
        Widgets.Label(sb, ui, new Vector2(x, y), "Tuning", labelColor);
        y += 26;

        var tuningRect = new Rectangle(rect.X + pad, (int)y, rect.Width - pad * 2, rect.Bottom - (int)y - pad);
        ui.Primitives.FillRect(sb, tuningRect, new Color(34, 34, 38));
        ui.Primitives.DrawRect(sb, tuningRect, new Color(90, 90, 98));

        if (_input.ScrollWheelDelta != 0 && _input.IsMouseOver(tuningRect))
        {
            _playerEditorTuningScrollY -= Math.Sign(_input.ScrollWheelDelta) * 28;
        }

        // If the gun dropdown was already open at the start of this draw, draw it last so its list overlays everything below.
        // (Avoid drawing it twice in the same frame; that can cause it to immediately close.)
        if (wasGunDropdownOpen)
        {
            var gunIndexLocal = _playerGunIndex;
            Widgets.Dropdown(sb, ui, gunDdRect, gunNames, ref gunIndexLocal, ref _playerGunDropdownOpen, ref _playerGunDropdownScroll, maxVisible: 8);
            if (gunIndexLocal != _playerGunIndex)
            {
                _playerGunIndex = gunIndexLocal;
                SyncPlayerEditorBuffersFromConfig();
            }
        }

        return tuningRect;
    }

    private float DrawSfxPreviewButton(SpriteBatch sb, UiContext ui, Rectangle panelRect, float x, float y, string sfxRoot, string fileName, string label)
    {
        var buttonRect = new Rectangle((int)x, (int)y, panelRect.Width - 20, 26);
        if (Widgets.Button(sb, ui, buttonRect, label, enabled: _soundPlayer is not null))
        {
            if (_soundPlayer == null)
            {
                ShowToast("Audio unavailable", new Color(255, 220, 200));
            }
            else
            {
                var path = Path.Combine(sfxRoot, fileName);
                if (!_soundPlayer.TryPlay(path, volume: 1f, out var error))
                {
                    ShowToast($"Play failed: {error}", new Color(255, 220, 200));
                }
            }
        }

        return y + 30;
    }

    private void DrawPlayerEditorTuningScrollable(SpriteBatch sb, UiContext ui, Rectangle tuningRect, PlayerConfigFile cfg)
    {
        var pad = 8;
        var x = (float)(tuningRect.X + pad);
        var y = (float)(tuningRect.Y + pad - _playerEditorTuningScrollY);

        cfg.Tuning ??= new PlayerTuningConfig();
        foreach (var prop in GetTuningEditableProperties())
        {
            if (!_tuningBuffers.TryGetValue(prop.Name, out var buf))
            {
                buf = prop.GetValue(cfg.Tuning)?.ToString() ?? string.Empty;
                _tuningBuffers[prop.Name] = buf;
            }

            var local = buf;

            Widgets.Label(sb, ui, new Vector2(x, y), prop.Name);
            var inputRect = new Rectangle(tuningRect.X + pad, (int)(y + 18), tuningRect.Width - pad * 2, 26);
            Widgets.TextBox(sb, ui, inputRect, ref local, out var committed, enabled: true);

            if (committed)
            {
                if (prop.PropertyType == typeof(int))
                {
                    if (int.TryParse(local, NumberStyles.Integer, CultureInfo.InvariantCulture, out var iv) || int.TryParse(local, out iv))
                    {
                        prop.SetValue(cfg.Tuning, iv);
                        _playerEditorDirty = true;
                    }
                }
                else
                {
                    if (float.TryParse(local, NumberStyles.Float, CultureInfo.InvariantCulture, out var fv) || float.TryParse(local, out fv))
                    {
                        prop.SetValue(cfg.Tuning, fv);
                        _playerEditorDirty = true;
                    }
                }
            }

            _tuningBuffers[prop.Name] = local;
            y += 52;
        }

        var contentHeight = (y + _playerEditorTuningScrollY) - (tuningRect.Y + pad);
        var visibleHeight = tuningRect.Height - pad * 2;
        var maxScroll = (int)Math.Max(0, Math.Ceiling(contentHeight - visibleHeight));
        _playerEditorTuningScrollY = Math.Clamp(_playerEditorTuningScrollY, 0, maxScroll);
    }

    private float DrawIntField(SpriteBatch sb, UiContext ui, float x, float y, string label, ref string buffer, Action<int> onCommit)
    {
        Widgets.Label(sb, ui, new Vector2(x, y + 6), label);
        var rect = new Rectangle((int)(x + 160), (int)y, 140, 26);
        Widgets.TextBox(sb, ui, rect, ref buffer, out var committed, enabled: true);
        if (committed && int.TryParse(buffer, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
            onCommit(v);
        else if (committed && int.TryParse(buffer, out v))
            onCommit(v);
        return y + 32;
    }

    private float DrawFloatField(SpriteBatch sb, UiContext ui, float x, float y, string label, ref string buffer, Action<float> onCommit)
    {
        Widgets.Label(sb, ui, new Vector2(x, y + 6), label);
        var rect = new Rectangle((int)(x + 160), (int)y, 140, 26);
        Widgets.TextBox(sb, ui, rect, ref buffer, out var committed, enabled: true);
        if (committed && float.TryParse(buffer, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            onCommit(v);
        else if (committed && float.TryParse(buffer, out v))
            onCommit(v);
        return y + 32;
    }

    private float DrawTextField(SpriteBatch sb, UiContext ui, float x, float y, string label, ref string buffer, Action<string> onCommit)
    {
        Widgets.Label(sb, ui, new Vector2(x, y + 6), label);
        var rect = new Rectangle((int)(x + 160), (int)y, 240, 26);
        Widgets.TextBox(sb, ui, rect, ref buffer, out var committed, enabled: true);
        if (committed)
            onCommit(buffer);
        return y + 32;
    }

    private (int frames, float fps) GetAnimTiming(PlayerTuningConfig tuning, PlayerAnim anim)
    {
        return anim switch
        {
            PlayerAnim.Idle => (tuning.IdleFrameCount, tuning.IdleFps),
            PlayerAnim.Walk => (tuning.LocomotionFrameCount, tuning.WalkFps),
            PlayerAnim.Run => (tuning.LocomotionFrameCount, tuning.RunFps),
            PlayerAnim.Jump => (tuning.JumpFrameCount, tuning.JumpFps),
            PlayerAnim.Attack => (tuning.ShootFrameCount, tuning.ShootFps),
            PlayerAnim.Dead => (tuning.DeathFrameCount, tuning.DeathFps),
            _ => (4, 8f)
        };
    }

    private string? TryGetPlayerAnimStripPath(PlayerAnim anim)
    {
        var dir = Path.Combine(_paths.ContentRoot, "Player", "Sprites");
        var file = anim switch
        {
            PlayerAnim.Idle => "Idle.png",
            PlayerAnim.Walk => "Walk.png",
            PlayerAnim.Run => "Run.png",
            PlayerAnim.Jump => "Jump.png",
            PlayerAnim.Attack => "Attack.png",
            PlayerAnim.Dead => "Dead.png",
            _ => "Idle.png"
        };
        return Path.Combine(dir, file);
    }

    private static (int frameW, int frameH, int cols) DetectStripLayout(Texture2D tex, int requiredFrames)
    {
        var w = Math.Max(1, tex.Width);
        var h = Math.Max(1, tex.Height);
        requiredFrames = Math.Max(1, requiredFrames);

        // Candidate A: square frames (H x H)
        var frameWA = h;
        var colsA = frameWA > 0 ? Math.Max(1, w / frameWA) : 1;

        // Candidate B: tall frames (H/2 x H)
        var frameWB = Math.Max(1, h / 2);
        var colsB = Math.Max(1, w / frameWB);

        // Candidate C: force requiredFrames columns
        var frameWC = Math.Max(1, w / requiredFrames);
        var colsC = requiredFrames;

        float Score(int frameW, int cols)
        {
            var frames = Math.Max(1, cols);
            var penaltyFrames = MathF.Abs(frames - requiredFrames) * 10f;
            var aspect = frameW / (float)h;
            var penaltyAspect = MathF.Min(MathF.Abs(aspect - 1f), MathF.Abs(aspect - 0.5f));
            return penaltyFrames + penaltyAspect;
        }

        var best = (frameW: frameWA, frameH: h, cols: colsA);
        var bestScore = Score(frameWA, colsA);

        var scoreB = Score(frameWB, colsB);
        if (scoreB < bestScore)
        {
            best = (frameWB, h, colsB);
            bestScore = scoreB;
        }

        var scoreC = Score(frameWC, colsC);
        if (scoreC < bestScore)
        {
            best = (frameWC, h, colsC);
        }

        // Clamp to texture bounds.
        best.frameW = Math.Clamp(best.frameW, 1, w);
        best.frameH = Math.Clamp(best.frameH, 1, h);
        best.cols = Math.Clamp(best.cols, 1, Math.Max(1, w / best.frameW));
        return best;
    }

    private string ResolveConfiguredContentPath(string configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
            return configured;

        if (Path.IsPathRooted(configured))
            return configured;

        var normalized = configured.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        return Path.Combine(_paths.ContentRoot, normalized);
    }

    private bool TryMakePathRelativeToContentRoot(string absolutePath, out string relative)
    {
        relative = string.Empty;
        try
        {
            var root = _paths.ContentRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var abs = Path.GetFullPath(absolutePath);
            if (!abs.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                return false;

            var rel = Path.GetRelativePath(_paths.ContentRoot, abs);
            rel = rel.Replace('\\', '/');
            relative = rel;
            return true;
        }
        catch
        {
            return false;
        }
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
        else if (_selectedEnemy is not null)
        {
            var screenRect = WorldRectToScreen(_selectedEnemy.Collider, rect);
            ui.Primitives.DrawRect(sb, screenRect, new Color(240, 240, 255), 2);

            if (_showColliders)
                DrawColliderHandles(sb, ui, rect, _selectedEnemy.Collider);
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

        foreach (var e in _level.Enemies)
            DrawEnemy(sb, canvas, e);
    }

    private void DrawEnemy(SpriteBatch sb, Rectangle canvas, PlacedEnemy e)
    {
        var screen = WorldRectToScreen(e.Collider, canvas);
        if (_textures is not null)
        {
            var idle = ResolveEnemyIdleTexturePath(e.EnemyId);
            if (!string.IsNullOrWhiteSpace(idle) && File.Exists(idle))
            {
                var tex = _textures.GetOrLoad(idle);
                var src = GetEnemyIdleSourceRect(e.EnemyId, idle, tex);
                sb.Draw(tex, destinationRectangle: screen, sourceRectangle: src, color: Color.White);
                return;
            }
        }

        // Fallback placeholder.
        if (_primitives is null)
            return;

        var fill = new Color(180, 70, 70, 80);
        var stroke = new Color(220, 100, 100, 180);
        _primitives.FillRect(sb, screen, fill);
        _primitives.DrawRect(sb, screen, stroke, 2);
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

        foreach (var e in _level.Enemies)
        {
            var r = WorldRectToScreen(e.Collider, canvas);
            _primitives.DrawRect(sb, r, col, 2);
        }
    }

    private void DrawBrushPreview(SpriteBatch sb, Rectangle canvas)
    {
        if (_activeBrush is null && _activeEnemyId is null)
            return;

        if (_textures is null)
            return;

        if (!canvas.Contains(_input.MousePosition))
            return;

        var mouseWorld = _camera.ScreenToWorld(_input.MousePositionVector2(), canvas);
        var pos = Snap(mouseWorld);

        if (_activeEnemyId.HasValue)
        {
            var preview = new Rectangle((int)pos.X, (int)pos.Y, PlayerWidth, PlayerHeight);
            var screen = WorldRectToScreen(preview, canvas);

            var idle = ResolveEnemyIdleTexturePath(_activeEnemyId.Value);
            if (!string.IsNullOrWhiteSpace(idle) && File.Exists(idle))
            {
                var enemyTex = _textures.GetOrLoad(idle);
                var src = GetEnemyIdleSourceRect(_activeEnemyId.Value, idle, enemyTex);
                sb.Draw(enemyTex, destinationRectangle: screen, sourceRectangle: src, color: Color.White * 0.6f);
                return;
            }

            // Fallback placeholder.
            if (_primitives is not null)
            {
                _primitives.FillRect(sb, screen, new Color(180, 70, 70, 50));
                _primitives.DrawRect(sb, screen, new Color(220, 100, 100, 140));
            }
            return;
        }

        if (_activeBrush is null || _textures is null)
            return;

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

        if (_selectedEnemy is not null && _showColliders)
        {
            var handle = HitTestHandle(_selectedEnemy.Collider, canvas, _input.MousePosition);
            if (_activeHandle == ColliderHandle.None && _input.LeftPressed && handle != ColliderHandle.None)
            {
                _activeHandle = handle;
                _handleStartCollider = _selectedEnemy.Collider;
                _handleStartMouseWorld = mouseWorld;
                _draggingEnemy = false;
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
                    ApplyEnemyHandleDrag(mouseWorld);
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

        // Enemy dragging
        if (_selectedEnemy is not null)
        {
            if (_input.LeftPressed)
            {
                var hit = HitTestEnemy(mouseWorld);
                if (ReferenceEquals(hit, _selectedEnemy))
                {
                    _draggingEnemy = true;
                    _enemyDragOffset = mouseWorld - _selectedEnemy.Position;
                    return;
                }
            }

            if (_draggingEnemy)
            {
                if (!_input.LeftDown)
                {
                    _draggingEnemy = false;
                }
                else
                {
                    var newPos = Snap(mouseWorld - _enemyDragOffset);

                    var bounds = GetLevelWorldBounds();
                    newPos = new Vector2(
                        Math.Clamp(newPos.X, bounds.Left, Math.Max(bounds.Left, bounds.Right - _selectedEnemy.Collider.Width)),
                        Math.Clamp(newPos.Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - _selectedEnemy.Collider.Height)));

                    var delta = newPos - _selectedEnemy.Position;
                    _selectedEnemy.Position = newPos;
                    _selectedEnemy.Collider = new Rectangle(
                        _selectedEnemy.Collider.X + (int)delta.X,
                        _selectedEnemy.Collider.Y + (int)delta.Y,
                        _selectedEnemy.Collider.Width,
                        _selectedEnemy.Collider.Height);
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

            var hitEnemy = HitTestEnemy(mouseWorld);
            if (hitEnemy is not null)
            {
                SelectEnemy(hitEnemy);
                return;
            }

            var hit = HitTestEntity(mouseWorld);
            if (hit is not null)
            {
                SelectEntity(hit);
                return;
            }

            if (_activeEnemyId.HasValue)
            {
                PlaceEnemy(mouseWorld, _activeEnemyId.Value);
            }
            else if (_activeBrush is not null || _blankObjectBrushActive)
            {
                PlaceEntity(mouseWorld);
            }
            else
            {
                _selectedEntity = null;
                _selectedEnemy = null;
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

            var hitEnemy = HitTestEnemy(mouseWorld);
            if (hitEnemy is not null)
            {
                SelectEnemy(hitEnemy);
                return;
            }

            var hit = HitTestEntity(mouseWorld);
            if (hit is not null)
                SelectEntity(hit);
            else
            {
                _selectedEntity = null;
                _selectedEnemy = null;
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
        _selectedEnemy = null;
        _activeHandle = ColliderHandle.None;
        _draggingEntity = false;
        _draggingEnemy = false;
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
        _selectedEnemy = null;
        _draggingPlayer = false;
    }

    private void ApplyEnemyHandleDrag(Vector2 mouseWorld)
    {
        if (_selectedEnemy is null)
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
        _selectedEnemy.Collider = new Rectangle(x, y, w, h);
        _selectedEnemy.Position = new Vector2(x, y);
    }

    private void PlaceEnemy(Vector2 mouseWorld, int enemyId)
    {
        if (_level is null)
            return;

        var pos = Snap(mouseWorld);

        var bounds = GetLevelWorldBounds();
        pos = new Vector2(
            Math.Clamp(pos.X, bounds.Left, Math.Max(bounds.Left, bounds.Right - PlayerWidth)),
            Math.Clamp(pos.Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - PlayerHeight)));

        var collider = new Rectangle((int)pos.X, (int)pos.Y, PlayerWidth, PlayerHeight);
        // Defaults match current runtime behaviors for the three enemy types.
        var enemy = new PlacedEnemy(enemyId, name: string.Empty, type: "Patrol", isBoss: false, position: pos, collider: collider, fireRate: 1.4f, health: 3, lives: 1);
        _level.Enemies.Add(enemy);
        SelectEnemy(enemy);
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
        if (_level is null)
            return;

        // Synthetic blank object brush (no texture).
        if (_blankObjectBrushActive)
        {
            var blankPos = Snap(mouseWorld);
            var levelBounds = GetLevelWorldBounds();
            blankPos = new Vector2(
                Math.Clamp(blankPos.X, levelBounds.Left, Math.Max(levelBounds.Left, levelBounds.Right - GridSize)),
                Math.Clamp(blankPos.Y, levelBounds.Top, Math.Max(levelBounds.Top, levelBounds.Bottom - GridSize)));

            var blankCollider = new Rectangle((int)blankPos.X, (int)blankPos.Y, GridSize, GridSize);
            var blankEntity = new PlacedObject(string.Empty, blankPos, blankCollider, isTrigger: false);
            _level.Objects.Add(blankEntity);
            SelectEntity(blankEntity);
            return;
        }

        if (_activeBrush is null || _textures is null)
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

    private PlacedEnemy? HitTestEnemy(Vector2 mouseWorld)
    {
        if (_level is null)
            return null;

        var p = new Point((int)MathF.Floor(mouseWorld.X), (int)MathF.Floor(mouseWorld.Y));
        for (var i = _level.Enemies.Count - 1; i >= 0; i--)
        {
            if (_level.Enemies[i].Collider.Contains(p))
                return _level.Enemies[i];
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

        _selectedEnemy = null;
        _draggingEnemy = false;

        _posX = entity.Position.X.ToString("0.##");
        _posY = entity.Position.Y.ToString("0.##");
        _colX = entity.Collider.X.ToString();
        _colY = entity.Collider.Y.ToString();
        _colW = entity.Collider.Width.ToString();
        _colH = entity.Collider.Height.ToString();
    }

    private void SelectEnemy(PlacedEnemy enemy)
    {
        _selectedEnemy = enemy;
        _draggingEnemy = false;
        _activeHandle = ColliderHandle.None;
        _playerSelected = false;
        _placingPlayer = false;
        _draggingPlayer = false;

        _selectedEntity = null;
        _draggingEntity = false;

        _posX = enemy.Position.X.ToString("0.##");
        _posY = enemy.Position.Y.ToString("0.##");
        _colX = enemy.Collider.X.ToString();
        _colY = enemy.Collider.Y.ToString();
        _colW = enemy.Collider.Width.ToString();
        _colH = enemy.Collider.Height.ToString();
        _enemyNameBuf = enemy.Name;
        _enemyFireRateBuf = enemy.FireRate.ToString(CultureInfo.InvariantCulture);
        _enemyHealthBuf = enemy.Health.ToString(CultureInfo.InvariantCulture);
        _enemyLivesBuf = enemy.Lives.ToString(CultureInfo.InvariantCulture);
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

    private void DeleteSelectedEnemy()
    {
        if (_level is null || _selectedEnemy is null)
            return;

        _level.Enemies.Remove(_selectedEnemy);
        _selectedEnemy = null;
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
        _selectedEnemy = null;
        _activeHandle = ColliderHandle.None;
        _draggingEntity = false;
        _playerSelected = false;
        _placingPlayer = false;
        _draggingPlayer = false;
        _draggingEnemy = false;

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
        _enemyIndex = -1;
        _activeBrush = null;
        _activeEnemyId = null;

        RefreshEnemyCatalog();

        _camera.Position = Vector2.Zero;
    }

    private void RefreshEnemyCatalog()
    {
        _enemyIds.Clear();
        _enemyIdleResolvedPathById.Clear();
        _enemyIdleSourceById.Clear();

        var enemiesRoot = Path.Combine(_paths.ContentRoot, "Enemies");
        if (!Directory.Exists(enemiesRoot))
        {
            return;
        }

        try
        {
            foreach (var dir in Directory.EnumerateDirectories(enemiesRoot))
            {
                var name = Path.GetFileName(dir);
                if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && id > 0)
                {
                    _enemyIds.Add(id);
                }
            }
        }
        catch
        {
            // ignore
        }

        _enemyIds.Sort();
    }

    private string? ResolveEnemyIdleTexturePath(int enemyId)
    {
        if (enemyId <= 0)
            return null;

        if (_enemyIdleResolvedPathById.TryGetValue(enemyId, out var cached))
            return cached;

        var folder = Path.Combine(_paths.ContentRoot, "Enemies", enemyId.ToString(CultureInfo.InvariantCulture));
        if (!Directory.Exists(folder))
        {
            _enemyIdleResolvedPathById[enemyId] = null;
            return null;
        }

        var idle = Path.Combine(folder, "Idle.png");
        if (File.Exists(idle))
        {
            _enemyIdleResolvedPathById[enemyId] = idle;
            return idle;
        }

        try
        {
            var any = Directory.EnumerateFiles(folder, "*.png", SearchOption.TopDirectoryOnly)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            _enemyIdleResolvedPathById[enemyId] = any;
            return any;
        }
        catch
        {
            _enemyIdleResolvedPathById[enemyId] = null;
            return null;
        }
    }

    private Rectangle GetEnemyIdleSourceRect(int enemyId, string sheetPath, Texture2D tex)
    {
        if (_enemyIdleSourceById.TryGetValue(enemyId, out var entry)
            && string.Equals(entry.SheetPath, sheetPath, StringComparison.OrdinalIgnoreCase))
        {
            return entry.Src;
        }

        var w = Math.Max(1, tex.Width);
        var h = Math.Max(1, tex.Height);

        var frameW = w;
        var frameH = h;

        var frameX = 0;
        var frameY = 0;

        if (w >= h)
        {
            // Horizontal strip.
            // In this repo enemy strips are typically Nx128 (7*128 etc) => square frames.
            if ((w % h) == 0)
            {
                frameW = h;
                frameH = h;
            }
            else if ((h % 2) == 0)
            {
                // Fallback for tall 2:1 frames (e.g., 192x64 => frame 32x64).
                var candidateW = h / 2;
                if (candidateW > 0 && (w % candidateW) == 0)
                {
                    frameW = candidateW;
                    frameH = h;
                }
            }
        }
        else
        {
            // Vertical strip.
            var candidateH = w * 2;
            if (candidateH > 0 && (h % candidateH) == 0)
            {
                frameW = w;
                frameH = candidateH;
            }
            else if ((h % w) == 0)
            {
                frameW = w;
                frameH = w;
            }
        }

        frameW = Math.Clamp(frameW, 1, w);
        frameH = Math.Clamp(frameH, 1, h);

        // First frame is always top-left in our strips.
        var src = new Rectangle(frameX, frameY, frameW, frameH);

        // Tight alpha-crop inside the chosen frame so the sprite reads bigger.
        try
        {
            using var img = Image.Load<Rgba32>(sheetPath);
            if (TryGetAlphaBounds(img, src.X, src.Y, src.Width, src.Height, out var bounds))
            {
                const int pad = 1;
                var bx = Math.Max(src.X, bounds.X - pad);
                var by = Math.Max(src.Y, bounds.Y - pad);
                var br = Math.Min(src.Right, bounds.Right + pad);
                var bb = Math.Min(src.Bottom, bounds.Bottom + pad);
                src = new Rectangle(bx, by, Math.Max(1, br - bx), Math.Max(1, bb - by));
            }
        }
        catch
        {
            // Ignore; keep the coarse frame rectangle.
        }

        _enemyIdleSourceById[enemyId] = (sheetPath, src);
        return src;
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

        // Clear cached audio too (paths are rooted in ContentRoot).
        _soundPlayer?.Dispose();
        _soundPlayer = new EditorSoundPlayer();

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
        if (_selectedEntity is null && _selectedEnemy is null && !(_playerSelected && _level?.Player is not null))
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

        if (_selectedEnemy is not null)
        {
            _posX = _selectedEnemy.Position.X.ToString("0.##");
            _posY = WorldYToBottomLeft(_selectedEnemy.Position.Y).ToString("0.##");
            _colX = _selectedEnemy.Collider.X.ToString();
            _colY = WorldYToBottomLeft(_selectedEnemy.Collider.Y).ToString("0.##");
            _colW = _selectedEnemy.Collider.Width.ToString();
            _colH = _selectedEnemy.Collider.Height.ToString();
            _enemyNameBuf = _selectedEnemy.Name;
            return;
        }

        _posX = _selectedEntity!.Position.X.ToString("0.##");
        _posY = WorldYToBottomLeft(_selectedEntity!.Position.Y).ToString("0.##");
        _colX = _selectedEntity!.Collider.X.ToString();
        _colY = WorldYToBottomLeft(_selectedEntity!.Collider.Y).ToString("0.##");
        _colW = _selectedEntity!.Collider.Width.ToString();
        _colH = _selectedEntity!.Collider.Height.ToString();
    }

    private void SetSelectedEnemyPositionFromInspector(float? x = null, float? yBottomLeft = null)
    {
        if (_selectedEnemy is null)
            return;

        var bounds = GetLevelWorldBounds();
        var collider = _selectedEnemy.Collider;

        var desiredX = x ?? _selectedEnemy.Position.X;
        var desiredY = _selectedEnemy.Position.Y;

        if (yBottomLeft.HasValue)
            desiredY = BottomLeftYToWorld(yBottomLeft.Value);

        desiredX = Math.Clamp(desiredX, bounds.Left, Math.Max(bounds.Left, bounds.Right - collider.Width));
        desiredY = Math.Clamp(desiredY, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - collider.Height));

        var newPos = new Vector2(desiredX, desiredY);
        var delta = newPos - _selectedEnemy.Position;

        _selectedEnemy.Position = newPos;
        _selectedEnemy.Collider = new Rectangle(
            _selectedEnemy.Collider.X + (int)MathF.Round(delta.X),
            _selectedEnemy.Collider.Y + (int)MathF.Round(delta.Y),
            _selectedEnemy.Collider.Width,
            _selectedEnemy.Collider.Height);
    }

    private void SetSelectedEnemyColliderFromInspector(float? x = null, float? yBottomLeft = null, float? w = null, float? h = null)
    {
        if (_selectedEnemy is null)
            return;

        var bounds = GetLevelWorldBounds();
        var c = _selectedEnemy.Collider;

        var newW = w.HasValue ? Math.Max(1, (int)MathF.Round(w.Value)) : c.Width;
        var newH = h.HasValue ? Math.Max(1, (int)MathF.Round(h.Value)) : c.Height;

        var newX = x.HasValue ? (int)MathF.Round(x.Value) : c.X;
        var newY = c.Y;
        if (yBottomLeft.HasValue)
            newY = (int)MathF.Round(BottomLeftYToWorld(yBottomLeft.Value));

        newX = Math.Clamp(newX, bounds.Left, Math.Max(bounds.Left, bounds.Right - newW));
        newY = Math.Clamp(newY, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - newH));

        _selectedEnemy.Collider = new Rectangle(newX, newY, newW, newH);
        _selectedEnemy.Position = new Vector2(newX, newY);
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
        foreach (var kvp in _playerPreviewStripTextureCache)
            kvp.Value.Dispose();
        _playerPreviewStripTextureCache.Clear();

        _textures?.Dispose();
        _primitives?.Dispose();
        _soundPlayer?.Dispose();
    }
}
