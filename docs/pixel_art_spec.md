# Pixel Art Production Brief

## Palette

| Name        | Hex     | Usage Notes                                  |
|-------------|---------|----------------------------------------------|
| Void Black  | #050608 | Deep outlines, gaps, backgrounds              |
| Navy Night  | #102040 | Background mid-tones, shadows                 |
| Steel Blue  | #2F6FBF | Player armor plates                           |
| Sky Tint    | #64A0FF | Player highlights, muzzle flashes             |
| Ember Red   | #B1352E | Enemy armor, warning indicators               |
| Rust Orange | #D5612A | Charger glow, explosion inner cores           |
| Plasma Gold | #F6C944 | Bullets, UI emphasis, explosion mid tones     |
| Neon Lime   | #A8E046 | Power-up cores, health pickups                |
| Slate Gray  | #6E6F73 | Weapons, mechanical parts                     |
| Mist White  | #F2F4F8 | HUD text, highlight trims                     |
| Charcoal    | #242326 | HUD panels background                         |
| Teal Smoke  | #3A7E8C | Background parallax clouds                    |
| Violet Pulse| #7C4ADB | Turret energy veins                           |
| Crimson Fog | #7E1F2A | Explosion smoke falloff                       |
| Bronze Dust | #C28752 | Environment details                           |
| Circuit Cyan| #3EF2F2 | Shield FX, score popups                       |

All sheets authored at 1:1 pixel resolution; scale in-engine with nearest filtering.

## Sprite Sheet Layouts & Animations

### Player Sheet

- Canvas: 128×64 px (4 columns × 2 rows, each frame 32×32 px).
- Row 1: Idle (col0), Run A (col1), Run B (col2), Jump apex (col3).
- Row 2: Crouch, Fire, Melee wind-up, Hurt recoil.
- Timing: Idle holds 200 ms per frame; run alternates every 90 ms; jump single frame; crouch/fire/melee triggered contextually for 120 ms.
- Notes: Keep silhouette wide at the shoulders, legs 12 px wide with brighter Sky Tint knees.

### Enemy Sheets

1. **Patrol Grunt**
   - Sheet: 96×48 px (3 cols × 1 row, 32×48 frames).
   - Frames: Walk A, Walk B, Aim.
   - Loop: Walk frames 100 ms each; aim used when firing.

2. **Charger Bruiser**
   - Sheet: 96×64 px (3 cols × 1 row, 32×64 frames).
   - Frames: Idle snarl, Charge prep, Dash blur.
   - Timing: Idle 160 ms, prep 200 ms, dash loops every 60 ms while lunging.

3. **Turret Sentry**
   - Sheet: 64×64 px (2 cols × 1 row, 32×64 frames).
   - Frames: Closed idle, Open fire.
   - Timing: Swap to fire frame during attack (150 ms bursts).

### Bullet & Projectile Sheet

- Canvas: 64×16 px (8×8 frames).
- Layout: Player slug (frames 0-1), spread pellet (2-3), enemy bolt (4-5), rocket (6-7).
- Timing: Animated glows at 30 ms flips for frames with two states.

### Explosion Sheet

- Canvas: 256×64 px (8 cols × 1 row, 32×32 frames).
- Sequence: Core ignition → bloom → smoke. Each frame ~70 ms.
- Use additive blending on first four frames, alpha for smoke tail.

## Background Layers

Resolution target per layer: 512×256 px.

1. **Sky Gradient Layer**: Vertical gradient from Navy Night to Steel Blue, sparse Circuit Cyan stars.
2. **Parallax Clouds**: Teal Smoke blotches with alpha 0.7; move at 30% camera speed.
3. **City Silhouette**: Charcoal blocks with Bronze Dust windows; 50% height of canvas.
4. **Foreground Pipes**: Slate Gray lines with Mist White highlights; scroll at 120% camera speed for depth.

## UI Elements

- HUD Panel: 256×64 px rounded rectangle (Charcoal base, Mist White stroke, Plasma Gold accent bar for health).
- Icon Set: 32×32 px for heart, bullet, life badge; uses Neon Lime for power-ups.
- Combo Meter: 128×24 px, segmented bars with Circuit Cyan fill.

## Animation Timing Summary

| Asset             | Frame Duration | Notes                                |
|-------------------|----------------|--------------------------------------|
| Player idle/run   | 200 ms / 90 ms | Looping                               |
| Player jump       | 1 static frame | Held for jump duration                |
| Patrol walk       | 100 ms         | Loop                                  |
| Charger dash      | 60 ms          | Looped while moving                   |
| Turret fire       | 150 ms burst   | Swap during attack                    |
| Bullets glow      | 30 ms          | Ping-pong                              |
| Explosion         | 70 ms          | Plays once, fades                     |

## Procedural Placeholder Strategy

- Generate textures at runtime with simple geometric primitives that mimic the palette and silhouette.
- Each sprite sheet uses blocks/stripes to hint pose variety; explosion sheet uses radial gradients translated into color bands.
- Background layers created via vertical gradients plus noise stripes for parallax depth.
- UI elements produced as rectangles with inset borders so the HUD layout can be tested before final art.

Integrate via `ProceduralSpriteBuilder` (see [`src/Content/ProceduralSpriteBuilder.cs`](../src/Content/ProceduralSpriteBuilder.cs)) to keep runtime assets centralized until production art replaces them.
