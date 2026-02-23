# Teddy Bear Secret Agent In Suit

## Game mechanics and info

**What it is**

A small 2D action/platform shooter built on MonoGame. Assets are loaded at runtime (no MGCB pipeline): the `Content/` folder is expected next to the executable.

**Core loop**

- Pick a level (or Continue) → play → clear enemies → reach the exit.
- Progress is level-based: completing a level unlocks the next one and marks it as the current Continue target.

**Controls**

- Move: `A/D` or `Left/Right`
- Run (hold): `Shift`
- Jump (press): `W` or `Up`
- Fire: `Space` / `LeftCtrl` / `Z` / `LeftAlt`
- Pause / Back: `Esc`

Menu navigation:

- Up/Down/Left/Right (in Options)
- Select: `Enter`
- Back: `Esc`

**Progress, settings, and save locations**

- The game persists player progress + options in a per-user JSON file.
- Windows (new): `%LOCALAPPDATA%\TeddyBearSecretAgentInSuit\player.json`
- Legacy (older builds): `%LOCALAPPDATA%\KillTheBrainrot\player.json`

What’s stored there (high level):

- Lives / HP defaults
- Level availability and the current Continue level
- Options (renderer backend, resolution/window mode, VSync/max framerate, audio volumes, language/locale, selected gun)

**Player tuning and weapons (shipped config)**

`Game/Content/Player/player.json` is the shipped, read-only gameplay config loaded from `Content/` at runtime:

- `Tuning`: movement, jump, gravity, fire rate clamps, animation FPS, etc.
- `Guns`: list of weapons with `Name`, `Path` (texture path under `Content/`), `FireRate`, `Enabled`

In-level weapon pickups can switch the selected gun by writing the chosen gun path into the persisted settings.

**Levels and data-driven content**

Levels are JSON files in `Content/Levels/*.json` and are loaded at runtime.

Key points:

- `LevelBackground` is used to derive the “level key”. Preferred format: `Backgrounds/<LevelKey>/Background`.
- Placed `Tiles` / `Objects` use `TexturePath` relative to `Content/Backgrounds/<LevelKey>/`.
  - Example: `"Tiles/Floor01"` resolves to `Content/Backgrounds/<LevelKey>/Tiles/Floor01.png`.
- Enemies reference `EnemyId`, which maps to `Content/Enemies/<id>/...`.

Minimal level example:

```json
{
  "LevelOrder": 1,
  "LevelName": "Battleground 01",
  "LevelBackground": "Backgrounds/Battleground01/Background",
  "LevelMusic": "Music/Battleground01.ogg",
  "Player": { "Position": { "X": 96, "Y": 616 }, "Movement": "Idle" },
  "Tiles": [
    {
      "TexturePath": "Tiles/Floor01",
      "Position": { "X": 0, "Y": 680 },
      "Collider": { "X": 0, "Y": 680, "Width": 320, "Height": 32 },
      "IsTrigger": false,
      "Interaction": "None"
    }
  ],
  "Objects": [],
  "Enemies": [
    {
      "EnemyId": 1,
      "Name": "Guard",
      "Type": "Patrol",
      "IsBoss": false,
      "FireRate": 1.4,
      "Health": 3,
      "Lives": 1,
      "Position": { "X": 420, "Y": 616 },
      "Collider": { "X": 420, "Y": 616, "Width": 32, "Height": 64 }
    }
  ]
}
```

Interaction volumes are authored as placed Tiles/Objects with an `Interaction` value. Supported interaction IDs include:

- `LevelEnd` (exit; only works when all active enemies are defeated)
- `Checkpoint` (updates respawn)
- `Heal`, `FullHeal`, `RemoveLifePoint`, `RemoveLives`, `InstaDeath`
- `WeaponPickup` (uses `WeaponToUnlock` to match a gun `Name` from `Content/Player/player.json`)
- `InvisibleWall` (treated as a solid collider)
- `EnemyWall` (pushes enemies back from a volume)

## Level editor and info

The level editor is a separate MonoGame app that edits the same runtime JSON format the game loads.

**What it edits**

- Levels: `Content/Levels/<LevelKey>.json`
- Level-specific art: `Content/Backgrounds/<LevelKey>/(Tiles|Objects|Background)`
- Enemy placement/overrides: type (`Patrol`/`Charger`/`Turret`), boss flag, fire rate, health, lives
- Interaction volumes (via Tiles/Objects): `Interaction` + optional `WeaponToUnlock`
- Player spawn position and starting movement
- Player config editor (global): edits the JSON at `Content/Player/player.json` (tuning + guns)

**Content root selection**

The editor does not copy the game’s `Content/` folder into its build output during normal builds. Instead it points at a content root:

- Default: `<editor exe folder>/Content`
- Auto-detect: will try to find `Game/Content` in parent folders on first run
- Manual: choose a folder path in the editor UI and it is persisted in:
  - `%APPDATA%\TeddyBearSecretAgentInSuit\LevelEditor\settings.json` (legacy: `%APPDATA%\KillTheBrainrot\LevelEditor\settings.json`)

**Editor controls**

- `Ctrl+S`: Save
- `Ctrl+N`: New level
- `Delete`: Delete selected entity
- `F1`: Toggle collider overlay
- `F2`: Toggle grid
- Middle mouse drag: Pan camera

**Coordinate system / grid**

- Authoring uses a 32x32 grid with positions stored in “pixel-art units”.
- The runtime scales authored pixels by a constant world scale so the game and editor share the same coordinate system.

## Compiling and script info

### Build and run (dev)

Prerequisites:

- Install .NET SDK 8
- OpenGL-capable GPU/driver (DesktopGL)

Common commands:

```powershell
# Build everything
dotnet build .\Game.sln

# Run the OpenGL game build
dotnet run --project .\Game\Game.csproj

# Hot loop
dotnet watch run --project .\Game.sln
```

### Linux notes

This repo supports Linux via the DesktopGL (OpenGL) build only.

- **Run on Linux (dev):** `dotnet run --project ./Game/Game.csproj`
- **Build/publish on Linux:** `./build.sh`
  - Publishes to `./publish/linux`
  - Outputs a runnable game binary at `./publish/linux/Game`
  - Also publishes `./publish/linux/Launcher`

Important:

- Building `Game.sln` on Linux is not expected to work because it includes Windows-only projects:
  - `GameDx` (`net8.0-windows`, WindowsDX)
  - `LevelEditor` (`net8.0-windows`, WinForms)
- On Linux, build/publish **only** the DesktopGL game project (`Game/Game.csproj`) and optionally the cross-platform launcher.

#### Rendering + software fallback

- Linux uses **OpenGL (DesktopGL)**.
- If the game cannot create a hardware-accelerated OpenGL context, it will relaunch once with Mesa software rendering forced.
- You can also explicitly select the **Software** renderer in settings; on Linux this forces software OpenGL via:
  - `LIBGL_ALWAYS_SOFTWARE=1`
  - `MESA_LOADER_DRIVER_OVERRIDE=llvmpipe`

### Projects overview

- `Game` (DesktopGL, `net8.0`): main OpenGL build.
- `GameDx` (WindowsDX, `net8.0-windows`): Windows-only DirectX build. It links the shared source files from `Game/src` and compiles with `RENDERER_DIRECTX`.
- `Launcher` (console app): starts the preferred renderer build from `OpenGL/` or `DirectX/` based on the saved `Renderer` setting in the user’s `player.json`.
- `LevelEditor` (DesktopGL, `net8.0-windows`): Windows editor app.

### Packaging/build scripts

- `build.cmd`: CMD wrapper that runs `build.ps1`.
- `build.ps1`:
  - Interactively bumps versions (Editor + Game)
  - Runs `dotnet publish` for:
    - `LevelEditor` → `Build/Editor/<version>`
    - `Launcher` + `Game` (OpenGL) + `GameDx` (DirectX) → `Build/Game/<version>`
  - Mirrors chosen versions to `Build/Latest/Editor` and `Build/Latest/Game`
  - Prunes older builds (keeps the most recent 5)
  - Optionally runs `createInstaller.ps1`

- `createInstaller.ps1`:
  - Requires Inno Setup compiler at `Tools/InnoSetup/ISCC.exe`
  - Generates a temporary `.iss` file and compiles an installer
  - Outputs into `Build/Latest/Installer` and deletes older installer artifacts there
