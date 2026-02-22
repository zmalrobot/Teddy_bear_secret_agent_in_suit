# Teddy bear secret agent in suit

A small 2D action game built with **MonoGame (DesktopGL)** on **.NET 8**.

- Runtime-loaded assets (no MGCB content pipeline) — everything under `Content/` is copied next to the build output.
- Levels, translations, and some player equipment are data-driven via JSON.

## Tech stack

- .NET 8 (`net8.0`)
- MonoGame DesktopGL (`MonoGame.Framework.DesktopGL`)
- Font rendering: `FontStashSharp.MonoGame`
- Image loading: `SixLabors.ImageSharp`

## Getting started

### Prerequisites

- Install **.NET SDK 8**
- A GPU/driver that supports OpenGL (MonoGame DesktopGL)

### Build

```bash
dotnet build .\Game.sln
```

### Run

```bash
dotnet run --project .\Game\Game.csproj
```

### Watch (dev loop)

```bash
dotnet watch run --project .\Game.sln
```

## Controls

### In-game

- Move: `A/D` or `Left/Right`
- Run (hold): `Shift`
- Jump (press): `W` or `Up`
- Fire: `Space` / `LeftCtrl` / `Z` / `LeftAlt`
- Pause: `Esc`

### Menus

- Navigate: `Up/Down` (and `Left/Right` in Options)
- Select: `Enter`
- Back: `Esc`

## Content & data

All game data ships in the `Content/` folder and is copied to the output directory on build.

### Levels

Level definitions live in `Content/Levels/*.json` and are loaded at runtime.

Minimum required fields:

```json
{
  "LevelOrder": 1,
  "LevelName": "Battleground 01",
  "LevelBackground": "Backgrounds/Battleground01/Background",
  "LevelMusic": "Music/Battleground01.ogg",
  "EnemiesToKill": [
    { "EnemyId": 1, "Count": 10 },
    { "EnemyId": 2, "Count": 5 }
  ]
}
```

Notes:

- `LevelBackground` is a folder path *relative to* `Content/`.
- `LevelMusic` is a file path *relative to* `Content/`.
- `EnemiesToKill` entries point at subfolders under `Content/Enemies/` (e.g. `Content/Enemies/1`, `Content/Enemies/2`, …).

### Translations

Translations live in `Content/Translations/*.json`.

Schema (high level):

- `LanguageName`: display name in Options
- `DefalutLanguage`: whether it’s considered the default
- `CurrentLanguage`: which language is currently marked current
- `Strings`: key/value map (e.g. `"menu.options"`, `"hud.score"`)

The game loads a startup translation on boot and you can switch languages in **Options → Language**.

### Player equipment (guns)

`Content/Player/player.json` contains the **read-only equipment config** (guns list, fire rate, enabled flag).

Important distinction:

- `Content/Player/player.json`: shipped config bundled with the game.
- Save/progress file: stored in your user profile (see below).

## Saves & settings

Progress/settings are saved to your local user profile:

- Windows: `%LOCALAPPDATA%\TeddyBearSecretAgentInSuit\player.json` (new)
- Legacy (older builds): `%LOCALAPPDATA%\KillTheBrainrot\player.json`

What’s persisted there:

- Current/available levels
- Lives/HP
- Options (resolution, window mode, audio, language, selected gun, etc.)

To hard-reset progress you can either:

- Use **Start New Game** from the main menu, or
- Delete the save file above (the game will recreate it on next launch)

## Project structure

- `src/Core`: engine-like services (camera, input, timing, localization, settings)
- `src/Domain`: gameplay entities/systems (player, enemies, bullets, collisions, waves)
- `src/Presentation`: game states and UI rendering (menus, pause, HUD)
- `src/Content`: runtime asset loading and procedural placeholders
- `Content/`: shipped assets and data
- `docs/`: internal docs (see pixel art brief)
- `tools/`: helper scripts

## Tools

- `tools/generate_player_spritesheet.py`: generates placeholder sprite sheets (requires Python + Pillow).

## Troubleshooting

- **No music / music won’t play**: DesktopGL commonly works best with `ogg`/`wav`. `mp3` may fail depending on platform/codec support.
- **Missing content**: ensure the `Content/` folder is present next to the built executable output (it should be copied automatically by the project file).

---

If you’d like, I can also add badges, screenshots, and a short “Contributing” section once you tell me whether this repo is public/open-source or private/internal.
