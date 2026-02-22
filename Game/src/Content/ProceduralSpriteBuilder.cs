using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BlipBlopClone.Content;

/// <summary>
/// Generates placeholder pixel art directly in code so the MonoGame prototype can run without external content.
/// Replace with imported textures once real art lands.
/// </summary>
public static class ProceduralSpriteBuilder
{
    // Palette swatches lifted from docs/pixel_art_spec.md for consistency.
    private static readonly Color VoidBlack = new(5, 6, 8);
    private static readonly Color NavyNight = new(16, 32, 64);
    private static readonly Color SteelBlue = new(47, 111, 191);
    private static readonly Color SkyTint = new(100, 160, 255);
    private static readonly Color EmberRed = new(177, 53, 46);
    private static readonly Color RustOrange = new(213, 97, 42);
    private static readonly Color PlasmaGold = new(246, 201, 68);
    private static readonly Color NeonLime = new(168, 224, 70);
    private static readonly Color SlateGray = new(110, 111, 115);
    private static readonly Color MistWhite = new(242, 244, 248);
    private static readonly Color Charcoal = new(36, 35, 38);
    private static readonly Color VioletPulse = new(124, 74, 219);
    private static readonly Color TealSmoke = new(58, 126, 140);
    private static readonly Color CrimsonFog = new(126, 31, 42);
    private static readonly Color BronzeDust = new(194, 135, 82);
    private static readonly Color CircuitCyan = new(62, 242, 242);

    public static Texture2D CreatePlayerSheet(GraphicsDevice device)
    {
        const int frameWidth = 32;
        const int frameHeight = 32;
        var tuning = PlayerConfigCatalog.Tuning;
        var columns = Math.Max(1, tuning.SheetColumns);
        var rows = Math.Max(1, tuning.SheetRows);
        var texture = new Texture2D(device, frameWidth * columns, frameHeight * rows);
        var data = CreateFilledArray(texture.Width, texture.Height, Color.Transparent);

        var hasJumpRow = rows >= tuning.SheetHasJumpRowMinRows;

        var idleRow = ClampRow(tuning.SheetIdleRow, rows);
        var locoRow = ClampRow(tuning.SheetLocomotionRow, rows);
        var shootRow = hasJumpRow ? ClampRow(tuning.SheetShootRowWhenJumpPresent, rows) : ClampRow(tuning.SheetShootRowWhenJumpAbsent, rows);
        var deathRow = hasJumpRow ? ClampRow(tuning.SheetDeathRowWhenJumpPresent, rows) : ClampRow(tuning.SheetDeathRowWhenJumpAbsent, rows);
        var jumpRow = hasJumpRow ? ClampRow(tuning.SheetJumpRowWhenPresent, rows) : -1;

        var idleFrames = Math.Clamp(tuning.IdleFrameCount, 1, columns);
        var locoFrames = Math.Clamp(tuning.LocomotionFrameCount, 1, columns);
        var jumpFrames = Math.Clamp(tuning.JumpFrameCount, 1, columns);
        var shootFrames = Math.Clamp(tuning.ShootFrameCount, 1, columns);
        var deathFrames = Math.Clamp(tuning.DeathFrameCount, 1, columns);

        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < columns; col++)
            {
                var frameRect = new Rectangle(col * frameWidth, row * frameHeight, frameWidth, frameHeight);

                var logicalRow = -1;
                var allowedFrames = 0;

                if (row == idleRow)
                {
                    logicalRow = 0;
                    allowedFrames = idleFrames;
                }
                else if (row == locoRow)
                {
                    logicalRow = 1;
                    allowedFrames = locoFrames;
                }
                else if (hasJumpRow && row == jumpRow)
                {
                    logicalRow = 2;
                    allowedFrames = jumpFrames;
                }
                else if (row == shootRow)
                {
                    logicalRow = 3;
                    allowedFrames = shootFrames;
                }
                else if (row == deathRow)
                {
                    logicalRow = 4;
                    allowedFrames = deathFrames;
                }

                if (logicalRow < 0 || col >= allowedFrames)
                {
                    continue;
                }

                DrawPlayerPose(data, texture.Width, frameRect, logicalRow, col);
            }
        }

        texture.SetData(data);
        return texture;
    }

    private static int ClampRow(int value, int rows)
    {
        if (rows <= 0) return 0;
        return Math.Clamp(value, 0, rows - 1);
    }

    public static Texture2D CreateEnemySheet(GraphicsDevice device)
    {
        const int frameWidth = 32;
        const int frameHeight = 48;
        const int columns = 3;
        const int rows = 3; // Patrol, Charger, Turret rows
        var texture = new Texture2D(device, frameWidth * columns, frameHeight * rows);
        var data = CreateFilledArray(texture.Width, texture.Height, VoidBlack);

        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < columns; col++)
            {
                var frameRect = new Rectangle(col * frameWidth, row * frameHeight, frameWidth, frameHeight);
                DrawEnemyPose(data, texture.Width, frameRect, row, col);
            }
        }

        texture.SetData(data);
        return texture;
    }

    public static Texture2D CreateBulletSheet(GraphicsDevice device)
    {
        const int frameWidth = 8;
        const int frameHeight = 8;
        const int columns = 8;
        var texture = new Texture2D(device, frameWidth * columns, frameHeight);
        var data = CreateFilledArray(texture.Width, texture.Height, Color.Transparent);

        for (var col = 0; col < columns; col++)
        {
            var rect = new Rectangle(col * frameWidth, 0, frameWidth, frameHeight);
            DrawBullet(data, texture.Width, rect, col);
        }

        texture.SetData(data);
        return texture;
    }

    public static Texture2D CreateExplosionSheet(GraphicsDevice device)
    {
        const int frameWidth = 32;
        const int frameHeight = 32;
        const int columns = 8;
        var texture = new Texture2D(device, frameWidth * columns, frameHeight);
        var data = CreateFilledArray(texture.Width, texture.Height, Color.Transparent);

        for (var col = 0; col < columns; col++)
        {
            var rect = new Rectangle(col * frameWidth, 0, frameWidth, frameHeight);
            DrawExplosionFrame(data, texture.Width, rect, col / (float)(columns - 1));
        }

        texture.SetData(data);
        return texture;
    }

    public static Texture2D CreateGradientBackground(GraphicsDevice device, int width = 512, int height = 256)
    {
        var texture = new Texture2D(device, width, height);
        var data = new Color[width * height];
        for (var y = 0; y < height; y++)
        {
            var t = y / (float)(height - 1);
            var color = Color.Lerp(NavyNight, SteelBlue, t);
            for (var x = 0; x < width; x++)
            {
                data[y * width + x] = color;
            }
        }

        // Sprinkle stars
        var random = new Random(42);
        for (var i = 0; i < 60; i++)
        {
            var x = random.Next(width);
            var y = random.Next(height / 2);
            data[y * width + x] = CircuitCyan;
        }

        texture.SetData(data);
        return texture;
    }

    public static Texture2D CreateCityLayer(GraphicsDevice device, int width = 512, int height = 256)
    {
        var texture = new Texture2D(device, width, height);
        var data = CreateFilledArray(width, height, Color.Transparent);
        var random = new Random(84);
        for (var i = 0; i < 20; i++)
        {
            var buildingWidth = random.Next(24, 64);
            var buildingHeight = random.Next(height / 4, height / 2);
            var x = random.Next(width - buildingWidth);
            var rect = new Rectangle(x, height - buildingHeight, buildingWidth, buildingHeight);
            FillRect(data, width, rect, Charcoal);
            for (var w = rect.Left + 4; w < rect.Right - 4; w += 6)
            {
                for (var h = rect.Top + 6; h < rect.Bottom - 6; h += 8)
                {
                    if (random.NextDouble() > 0.6)
                    {
                        data[h * width + w] = BronzeDust;
                    }
                }
            }
        }

        texture.SetData(data);
        return texture;
    }

    public static Texture2D CreateParallaxClouds(GraphicsDevice device, int width = 512, int height = 256)
    {
        var texture = new Texture2D(device, width, height);
        var data = CreateFilledArray(width, height, Color.Transparent);
        var random = new Random(1337);
        for (var i = 0; i < 6; i++)
        {
            var center = new Vector2(random.Next(width), random.Next(height));
            var radius = random.Next(40, 90);
            DrawSoftCircle(data, width, new Rectangle(0, 0, width, height), center, radius, TealSmoke * 0.7f);
        }

        texture.SetData(data);
        return texture;
    }

    public static Texture2D CreateForegroundPipes(GraphicsDevice device, int width = 512, int height = 256)
    {
        var texture = new Texture2D(device, width, height);
        var data = CreateFilledArray(width, height, Color.Transparent);
        for (var y = height - 40; y < height; y += 20)
        {
            FillRect(data, width, new Rectangle(0, y, width, 6), SlateGray);
            FillRect(data, width, new Rectangle(0, y + 6, width, 2), MistWhite * 0.3f);
        }

        texture.SetData(data);
        return texture;
    }

    public static Texture2D CreateHudPanel(GraphicsDevice device, int width = 256, int height = 64)
    {
        var texture = new Texture2D(device, width, height);
        var data = CreateFilledArray(width, height, Charcoal);
        DrawBorder(data, width, new Rectangle(0, 0, width, height), MistWhite);
        FillRect(data, width, new Rectangle(8, height - 12, width - 16, 6), PlasmaGold);
        texture.SetData(data);
        return texture;
    }

    public static Texture2D CreateIconSheet(GraphicsDevice device)
    {
        const int iconSize = 32;
        const int columns = 3;
        var texture = new Texture2D(device, iconSize * columns, iconSize);
        var data = CreateFilledArray(texture.Width, texture.Height, Color.Transparent);
        DrawHeartIcon(data, texture.Width, new Rectangle(0, 0, iconSize, iconSize));
        DrawAmmoIcon(data, texture.Width, new Rectangle(iconSize, 0, iconSize, iconSize));
        DrawLifeBadge(data, texture.Width, new Rectangle(iconSize * 2, 0, iconSize, iconSize));
        texture.SetData(data);
        return texture;
    }

    // --- Drawing helpers ---
    private static Color[] CreateFilledArray(int width, int height, Color color)
    {
        var data = new Color[width * height];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = color;
        }

        return data;
    }

    private static void FillRect(Color[] data, int texWidth, Rectangle rect, Color color)
    {
        for (var y = rect.Top; y < rect.Bottom; y++)
        {
            for (var x = rect.Left; x < rect.Right; x++)
            {
                if (x < 0 || x >= texWidth)
                {
                    continue;
                }

                var index = y * texWidth + x;
                if (index >= 0 && index < data.Length)
                {
                    data[index] = color;
                }
            }
        }
    }

    private static void DrawBorder(Color[] data, int texWidth, Rectangle rect, Color color)
    {
        for (var x = rect.Left; x < rect.Right; x++)
        {
            Plot(data, texWidth, x, rect.Top, color);
            Plot(data, texWidth, x, rect.Bottom - 1, color);
        }

        for (var y = rect.Top; y < rect.Bottom; y++)
        {
            Plot(data, texWidth, rect.Left, y, color);
            Plot(data, texWidth, rect.Right - 1, y, color);
        }
    }

    private static void Plot(Color[] data, int texWidth, int x, int y, Color color)
    {
        if (x < 0 || y < 0)
        {
            return;
        }

        var index = y * texWidth + x;
        if (index >= 0 && index < data.Length)
        {
            data[index] = color;
        }
    }

    private static void DrawPlayerPose(Color[] data, int texWidth, Rectangle frame, int row, int column)
    {
        // Rows:
        // 0: Idle  (4 frames, cols 0-3)
        // 1: Walk/Run (6 frames, cols 0-5)
        // 2: Jump (6 frames, cols 0-5)
        // 3: Shoot (4 frames, cols 0-3)
        // 4: Death (6 frames, cols 0-5)

        var outline = VoidBlack;
        var suit = SteelBlue;
        var suitDark = NavyNight;
        var suitHi = SkyTint;
        var visor = CircuitCyan;
        var gun = SlateGray;
        var gunHi = MistWhite;

        // Pose parameters (small pixel shifts to create animation).
        var breath = 0;
        var swayX = 0;
        var swayY = 0;
        var lean = 0;

        if (row == 0)
        {
            // Idle: subtle breathing + slight weapon sway.
            breath = column switch
            {
                1 or 2 => 1,
                _ => 0
            };
            swayX = column == 2 ? 1 : 0;
            swayY = column == 2 ? 1 : 0;
        }
        else if (row == 1)
        {
            // Walk/Run: forward lean and bob.
            lean = 1;
            breath = column is 1 or 2 ? 1 : 0;
        }
        else if (row == 2)
        {
            // Jump: lift, less lean.
            lean = 0;
            breath = -1;
            swayY = column is 1 or 2 ? -1 : 0;
        }
        else if (row == 3)
        {
            // Shoot: 0 aim, 1 fire, 2 recoil, 3 recover.
            if (column == 2)
            {
                lean = -1;
                swayX = -1;
            }
        }

        // Death: frame 3+ draws a prone pose instead of the standing template.
        if (row == 4 && column >= 3)
        {
            var proneShift = column - 3;
            var baseX = frame.X + 6 + proneShift;
            var baseY = frame.Y + 22;

            // Torso
            var torso = new Rectangle(baseX + 4, baseY - 6, 14, 6);
            FillRect(data, texWidth, torso, suit);
            DrawBorder(data, texWidth, torso, outline);
            FillRect(data, texWidth, new Rectangle(torso.Right - 2, torso.Top + 1, 2, torso.Height - 2), suitDark);

            // Head
            var head = new Rectangle(baseX + 1, baseY - 8, 6, 5);
            FillRect(data, texWidth, head, suit);
            DrawBorder(data, texWidth, head, outline);
            FillRect(data, texWidth, new Rectangle(head.X + 3, head.Y + 2, 2, 2), visor);
            Plot(data, texWidth, head.X + 2, head.Y + 1, suitHi);

            // Gun (dropped)
            var gunRect = new Rectangle(baseX + 14, baseY - 2, 10, 3);
            FillRect(data, texWidth, gunRect, gun);
            DrawBorder(data, texWidth, gunRect, outline);
            Plot(data, texWidth, gunRect.X + 2, gunRect.Y + 1, gunHi);

            // Legs
            var legs = new Rectangle(baseX + 7, baseY + 1, 10, 3);
            FillRect(data, texWidth, legs, suitDark);
            DrawBorder(data, texWidth, legs, outline);
            return;
        }

        if (row == 4)
        {
            // Death stagger frames 0..2
            lean = -1 - column;
            breath = column;
            swayX = -column;
        }

        var originX = frame.X + 9 + lean;
        var originY = frame.Y + 6 + breath;

        // --- Head ---
        var headRect = new Rectangle(originX + 3, originY + 0, 9, 7);
        FillRect(data, texWidth, headRect, suit);
        DrawBorder(data, texWidth, headRect, outline);
        Plot(data, texWidth, headRect.X + 1, headRect.Y + 1, suitHi);
        Plot(data, texWidth, headRect.X + 2, headRect.Y + 1, suitHi);

        // Visor
        FillRect(data, texWidth, new Rectangle(headRect.X + 5, headRect.Y + 2, 4, 3), visor);
        Plot(data, texWidth, headRect.X + 5, headRect.Y + 2, gunHi);

        // --- Torso ---
        var torsoRect = new Rectangle(originX + 2, originY + 7, 10, 9);
        FillRect(data, texWidth, torsoRect, suit);
        DrawBorder(data, texWidth, torsoRect, outline);
        FillRect(data, texWidth, new Rectangle(torsoRect.Right - 2, torsoRect.Y + 1, 2, torsoRect.Height - 2), suitDark);
        Plot(data, texWidth, torsoRect.X + 1, torsoRect.Y + 1, suitHi);

        // --- Legs ---
        // Default (idle/aim) legs.
        var backLegX = originX + 4;
        var frontLegX = originX + 7;
        var backLegY = originY + 16;
        var frontLegY = originY + 16;
        var backLift = 0;
        var frontLift = 0;
        var frontDX = 0;
        var backDX = 0;

        if (row == 1)
        {
            // Run leg cycle (6 frames).
            frontDX = column switch { 0 => 2, 1 => 3, 2 => 2, 3 => 0, 4 => -1, _ => 0 };
            backDX = column switch { 0 => -1, 1 => -2, 2 => -1, 3 => 1, 4 => 2, _ => 1 };
            var lift = column switch { 1 or 2 or 4 or 5 => 1, _ => 0 };
            frontLift = 1 - lift;
            backLift = lift;
        }

        var backLegRect = new Rectangle(backLegX + backDX, backLegY + backLift, 3, 7 - backLift);
        FillRect(data, texWidth, backLegRect, suitDark);
        DrawBorder(data, texWidth, backLegRect, outline);

        var frontLegRect = new Rectangle(frontLegX + frontDX, frontLegY + frontLift, 3, 7 - frontLift);
        FillRect(data, texWidth, frontLegRect, suit);
        DrawBorder(data, texWidth, frontLegRect, outline);

        // Boots
        var backBoot = new Rectangle(originX + 3 + backDX, originY + 23 + backLift, 5, 2);
        FillRect(data, texWidth, backBoot, Charcoal);
        DrawBorder(data, texWidth, backBoot, outline);
        var frontBoot = new Rectangle(originX + 6 + frontDX, originY + 23 + frontLift, 5, 2);
        FillRect(data, texWidth, frontBoot, Charcoal);
        DrawBorder(data, texWidth, frontBoot, outline);
        Plot(data, texWidth, frontBoot.X + 1, frontBoot.Y, gunHi);

        // --- Arm + gun ---
        var arm = new Rectangle(originX + 9, originY + 10, 3, 3);
        FillRect(data, texWidth, arm, BronzeDust);
        DrawBorder(data, texWidth, arm, outline);
        Plot(data, texWidth, arm.X, arm.Y, MistWhite);

        var gunX = originX + 12 + swayX;
        var gunY = originY + 10 + swayY;
        var gunBody = new Rectangle(gunX, gunY, 9, 3);
        FillRect(data, texWidth, gunBody, gun);
        DrawBorder(data, texWidth, gunBody, outline);
        FillRect(data, texWidth, new Rectangle(gunBody.X + 8, gunBody.Y + 1, 3, 1), gun);
        Plot(data, texWidth, gunBody.X + 1, gunBody.Y + 1, gunHi);

        // Muzzle flash for shoot frame 1.
        if (row == 2 && column == 1)
        {
            Plot(data, texWidth, gunBody.Right + 1, gunBody.Y + 1, PlasmaGold);
            Plot(data, texWidth, gunBody.Right + 0, gunBody.Y + 0, PlasmaGold);
            Plot(data, texWidth, gunBody.Right + 0, gunBody.Y + 2, RustOrange);
            Plot(data, texWidth, gunBody.Right + 2, gunBody.Y + 1, RustOrange);
            Plot(data, texWidth, gunBody.Right + 1, gunBody.Y + 0, MistWhite);
            Plot(data, texWidth, gunBody.Right + 1, gunBody.Y + 2, EmberRed);
        }
    }

    private static void DrawEnemyPose(Color[] data, int texWidth, Rectangle frame, int row, int column)
    {
        var baseColor = row switch
        {
            0 => EmberRed,
            1 => RustOrange,
            _ => VioletPulse
        };
        var outline = VoidBlack;
        FillRect(data, texWidth, new Rectangle(frame.X + 8, frame.Y + 6, 16, frame.Height - 12), baseColor);
        DrawBorder(data, texWidth, new Rectangle(frame.X + 8, frame.Y + 6, 16, frame.Height - 12), outline);

        if (row == 1 && column == 1)
        {
            FillRect(data, texWidth, new Rectangle(frame.X + 10, frame.Y + 2, 12, 6), RustOrange);
        }
        else if (row == 2)
        {
            FillRect(data, texWidth, new Rectangle(frame.X + 4, frame.Y + 20, 24, 12), SlateGray);
            FillRect(data, texWidth, new Rectangle(frame.X + 10, frame.Y + 8, 12, 10), baseColor);
        }
    }

    private static void DrawBullet(Color[] data, int texWidth, Rectangle rect, int variant)
    {
        var bodyColor = variant switch
        {
            0 or 1 => PlasmaGold,
            2 or 3 => NeonLime,
            4 or 5 => VioletPulse,
            _ => RustOrange
        };
        FillRect(data, texWidth, rect, bodyColor);
        FillRect(data, texWidth, new Rectangle(rect.X, rect.Y, rect.Width, 2), MistWhite);
    }

    private static void DrawExplosionFrame(Color[] data, int texWidth, Rectangle frame, float normalizedIndex)
    {
        var center = new Vector2(frame.X + frame.Width / 2f, frame.Y + frame.Height / 2f);
        var maxRadius = frame.Width / 2f;
        for (var y = frame.Top; y < frame.Bottom; y++)
        {
            for (var x = frame.Left; x < frame.Right; x++)
            {
                var distance = Vector2.Distance(new Vector2(x, y), center);
                var t = distance / maxRadius;
                Color color;
                if (t < 0.3f)
                {
                    color = Color.Lerp(PlasmaGold, MistWhite, normalizedIndex);
                }
                else if (t < 0.6f)
                {
                    color = Color.Lerp(RustOrange, PlasmaGold, 1f - normalizedIndex);
                }
                else if (t < 0.9f)
                {
                    color = Color.Lerp(EmberRed, CrimsonFog, normalizedIndex);
                }
                else
                {
                    color = Color.Transparent;
                }

                if (color.A > 0)
                {
                    Plot(data, texWidth, x, y, color);
                }
            }
        }
    }

    private static void DrawSoftCircle(Color[] data, int texWidth, Rectangle bounds, Vector2 center, float radius, Color color)
    {
        var radiusSq = radius * radius;
        for (var y = (int)(center.Y - radius); y < center.Y + radius; y++)
        {
            for (var x = (int)(center.X - radius); x < center.X + radius; x++)
            {
                if (!bounds.Contains(x, y))
                {
                    continue;
                }

                var distSq = (x - center.X) * (x - center.X) + (y - center.Y) * (y - center.Y);
                if (distSq <= radiusSq)
                {
                    var falloff = 1f - (float)Math.Sqrt(distSq) / radius;
                    Plot(data, texWidth, x, y, color * falloff);
                }
            }
        }
    }

    private static void DrawHeartIcon(Color[] data, int texWidth, Rectangle rect)
    {
        for (var y = 0; y < rect.Height; y++)
        {
            for (var x = 0; x < rect.Width; x++)
            {
                var nx = (x - rect.Width / 2f) / (rect.Width / 2f);
                var ny = (y - rect.Height / 2f) / (rect.Height / 2f);
                var value = (nx * nx + ny * ny - 0.3f);
                if (value < 0f)
                {
                    Plot(data, texWidth, rect.X + x, rect.Y + y, NeonLime);
                }
            }
        }
    }

    private static void DrawAmmoIcon(Color[] data, int texWidth, Rectangle rect)
    {
        FillRect(data, texWidth, new Rectangle(rect.X + 4, rect.Y + 8, rect.Width - 8, rect.Height - 16), SlateGray);
        FillRect(data, texWidth, new Rectangle(rect.X + 6, rect.Y + 6, rect.Width - 12, rect.Height - 12), PlasmaGold);
    }

    private static void DrawLifeBadge(Color[] data, int texWidth, Rectangle rect)
    {
        FillRect(data, texWidth, new Rectangle(rect.X + 6, rect.Y + 6, rect.Width - 12, rect.Height - 12), CircuitCyan);
        FillRect(data, texWidth, new Rectangle(rect.X + rect.Width / 2 - 2, rect.Y + 6, 4, rect.Height - 12), MistWhite);
        FillRect(data, texWidth, new Rectangle(rect.X + 6, rect.Y + rect.Height / 2 - 2, rect.Width - 12, 4), MistWhite);
    }
}
