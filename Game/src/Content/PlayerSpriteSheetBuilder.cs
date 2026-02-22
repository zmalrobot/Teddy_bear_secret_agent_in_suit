using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlipBlopClone.Core.Player;
using Microsoft.Xna.Framework.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace BlipBlopClone.Content;

public static class PlayerSpriteSheetBuilder
{
    private const int FrameWidth = 32;
    private const int FrameHeight = 64;

    public static bool TryBuildFromFolder(GraphicsDevice graphicsDevice, string spritesFolder, out Texture2D? texture)
    {
        texture = null;

        if (graphicsDevice == null)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(spritesFolder) || !Directory.Exists(spritesFolder))
        {
            return false;
        }

        try
        {
            var tuning = PlayerConfigCatalog.Tuning;
            var columns = Math.Max(1, tuning.SheetColumns);
            var rows = Math.Max(1, tuning.SheetRows);

            using var sheet = new Image<Rgba32>(FrameWidth * columns, FrameHeight * rows);
            // New images default to 0 alpha; no explicit clear needed.

            if (TryBuildFromStrips(spritesFolder, sheet, tuning, columns, rows) || TryBuildFromNumberedFrames(spritesFolder, sheet, tuning, columns, rows))
            {
                texture = ToTexture2D(graphicsDevice, sheet);
                return texture != null;
            }

            return false;
        }
        catch
        {
            texture?.Dispose();
            texture = null;
            return false;
        }
    }

    private static bool TryBuildFromStrips(string spritesFolder, Image<Rgba32> sheet, PlayerTuningConfig tuning, int columns, int rows)
    {
        // Important: do NOT fall back to arbitrary PNGs here.
        // Character packs use numbered names (Idle1.png, Run1.png, ...), and should be handled by the numbered-strip loader.
        var idlePath = PickFirstExisting(spritesFolder, allowAnyPngFallback: false, "Idle.png");
        var walkPath = PickFirstExisting(spritesFolder, allowAnyPngFallback: false, "Walk.png", "Run.png");
        var jumpPath = PickFirstExisting(spritesFolder, allowAnyPngFallback: false, "Jump.png", "Jump_1.png", "Jump_2.png");
        var shootPath = PickFirstExisting(spritesFolder, allowAnyPngFallback: false, "Shoot.png", "Shot_1.png", "Shot_2.png", "Attack.png", "Attack_1.png", "Attack_2.png");
        var deathPath = PickFirstExisting(spritesFolder, allowAnyPngFallback: false, "Dead.png", "Death.png");

        if (idlePath == null || walkPath == null || shootPath == null || deathPath == null)
        {
            return false;
        }

        jumpPath ??= idlePath;

        using var idle = Image.Load<Rgba32>(idlePath);
        using var walk = Image.Load<Rgba32>(walkPath);
        using var jump = Image.Load<Rgba32>(jumpPath);
        using var shoot = Image.Load<Rgba32>(shootPath);
        using var death = Image.Load<Rgba32>(deathPath);

        var hasJumpRow = rows >= tuning.SheetHasJumpRowMinRows;
        var idleRow = ClampRow(tuning.SheetIdleRow, rows);
        var locoRow = ClampRow(tuning.SheetLocomotionRow, rows);
        var shootRow = hasJumpRow ? ClampRow(tuning.SheetShootRowWhenJumpPresent, rows) : ClampRow(tuning.SheetShootRowWhenJumpAbsent, rows);
        var deathRow = hasJumpRow ? ClampRow(tuning.SheetDeathRowWhenJumpPresent, rows) : ClampRow(tuning.SheetDeathRowWhenJumpAbsent, rows);

        var idleFrames = Math.Clamp(tuning.IdleFrameCount, 1, columns);
        var locoFrames = Math.Clamp(tuning.LocomotionFrameCount, 1, columns);
        var jumpFrames = Math.Clamp(tuning.JumpFrameCount, 1, columns);
        var shootFrames = Math.Clamp(tuning.ShootFrameCount, 1, columns);
        var deathFrames = Math.Clamp(tuning.DeathFrameCount, 1, columns);

        BlitRowFromStrip(sheet, idle, rowIndex: idleRow, requiredFrames: idleFrames);
        BlitRowFromStrip(sheet, walk, rowIndex: locoRow, requiredFrames: locoFrames);
        if (hasJumpRow)
        {
            var jumpRow = ClampRow(tuning.SheetJumpRowWhenPresent, rows);
            BlitRowFromStrip(sheet, jump, rowIndex: jumpRow, requiredFrames: jumpFrames);
        }
        BlitRowFromStrip(sheet, shoot, rowIndex: shootRow, requiredFrames: shootFrames);
        BlitRowFromStrip(sheet, death, rowIndex: deathRow, requiredFrames: deathFrames);
        return true;
    }

    private static bool TryBuildFromNumberedFrames(string spritesFolder, Image<Rgba32> sheet, PlayerTuningConfig tuning, int columns, int rows)
    {
        // Supports folders like Content/Player/Characters/1 Biker that contain e.g. Idle1.png, Run2.png...
        // These files are commonly sprite strips (e.g. 192x48 or 288x48) rather than single-frame images.
        // We therefore treat the first match as a strip and slice frames out of it.

        var idleStripPath = PickFirstNumbered(spritesFolder, "Idle");
        var runStripPath = PickFirstNumbered(spritesFolder, "Run");
        var walkStripPath = PickFirstNumbered(spritesFolder, "Walk");
        var jumpStripPath = PickFirstNumbered(spritesFolder, "Jump");
        var shootStripPath = PickFirstNumbered(spritesFolder, "Shoot")
            ?? PickFirstNumbered(spritesFolder, "Shot")
            ?? PickFirstNumbered(spritesFolder, "Attack");
        var deathStripPath = PickFirstNumbered(spritesFolder, "Dead")
            ?? PickFirstNumbered(spritesFolder, "Death")
            ?? PickFirstNumbered(spritesFolder, "Sitdown");

        if (idleStripPath == null)
        {
            return false;
        }

        var locomotionStripPath = runStripPath ?? walkStripPath;
        if (locomotionStripPath == null)
        {
            return false;
        }

        jumpStripPath ??= idleStripPath;
        shootStripPath ??= locomotionStripPath;
        deathStripPath ??= idleStripPath;

        var hasJumpRow = rows >= tuning.SheetHasJumpRowMinRows;
        var idleRow = ClampRow(tuning.SheetIdleRow, rows);
        var locoRow = ClampRow(tuning.SheetLocomotionRow, rows);
        var shootRow = hasJumpRow ? ClampRow(tuning.SheetShootRowWhenJumpPresent, rows) : ClampRow(tuning.SheetShootRowWhenJumpAbsent, rows);
        var deathRow = hasJumpRow ? ClampRow(tuning.SheetDeathRowWhenJumpPresent, rows) : ClampRow(tuning.SheetDeathRowWhenJumpAbsent, rows);

        var idleFrames = Math.Clamp(tuning.IdleFrameCount, 1, columns);
        var locoFrames = Math.Clamp(tuning.LocomotionFrameCount, 1, columns);
        var jumpFrames = Math.Clamp(tuning.JumpFrameCount, 1, columns);
        var shootFrames = Math.Clamp(tuning.ShootFrameCount, 1, columns);
        var deathFrames = Math.Clamp(tuning.DeathFrameCount, 1, columns);

        BlitRowFromStripPath(sheet, idleStripPath, rowIndex: idleRow, requiredFrames: idleFrames);
        BlitRowFromStripPath(sheet, locomotionStripPath, rowIndex: locoRow, requiredFrames: locoFrames);
        if (hasJumpRow)
        {
            var jumpRow = ClampRow(tuning.SheetJumpRowWhenPresent, rows);
            BlitRowFromStripPath(sheet, jumpStripPath, rowIndex: jumpRow, requiredFrames: jumpFrames);
        }
        BlitRowFromStripPath(sheet, shootStripPath, rowIndex: shootRow, requiredFrames: shootFrames);
        BlitRowFromStripPath(sheet, deathStripPath, rowIndex: deathRow, requiredFrames: deathFrames);
        return true;
    }

    private static int ClampRow(int value, int rows)
    {
        if (rows <= 0) return 0;
        return Math.Clamp(value, 0, rows - 1);
    }

    private static void BlitRowFromStrip(Image<Rgba32> destSheet, Image<Rgba32> sourceStrip, int rowIndex, int requiredFrames)
    {
        var (sourceFrameW, sourceFrameH, cols, rows) = DetectStripLayout(sourceStrip, requiredFrames);
        var frames = Math.Max(1, cols * rows);

        for (var i = 0; i < requiredFrames; i++)
        {
            var sourceIndex = frames > 0 ? (i % frames) : 0;
            var sx = (sourceIndex % cols) * sourceFrameW;
            var sy = (sourceIndex / cols) * sourceFrameH;

            using var frame = sourceStrip.Clone(ctx => ctx.Crop(new SixLabors.ImageSharp.Rectangle(sx, sy, sourceFrameW, sourceFrameH)));

            // Resize to the expected runtime frame size for Player.cs.
            using var resized = frame.Clone(ctx => ctx.Resize(new ResizeOptions
            {
                Size = new SixLabors.ImageSharp.Size(FrameWidth, FrameHeight),
                Sampler = KnownResamplers.NearestNeighbor,
                Mode = ResizeMode.Stretch
            }));

            var dx = i * FrameWidth;
            var dy = rowIndex * FrameHeight;
            destSheet.Mutate(ctx => ctx.DrawImage(resized, new SixLabors.ImageSharp.Point(dx, dy), 1f));
        }
    }

    private static void BlitRowFromFrames(Image<Rgba32> destSheet, IReadOnlyList<string> framePaths, int rowIndex, int requiredFrames)
    {
        if (framePaths == null || framePaths.Count == 0)
        {
            return;
        }

        for (var i = 0; i < requiredFrames; i++)
        {
            var sourceIndex = framePaths.Count > 0 ? (i % framePaths.Count) : 0;
            var path = framePaths[sourceIndex];

            using var frame = Image.Load<Rgba32>(path);
            using var resized = frame.Clone(ctx => ctx.Resize(new ResizeOptions
            {
                Size = new SixLabors.ImageSharp.Size(FrameWidth, FrameHeight),
                Sampler = KnownResamplers.NearestNeighbor,
                Mode = ResizeMode.Stretch
            }));

            var dx = i * FrameWidth;
            var dy = rowIndex * FrameHeight;
            destSheet.Mutate(ctx => ctx.DrawImage(resized, new SixLabors.ImageSharp.Point(dx, dy), 1f));
        }
    }

    private static void BlitRowFromStripPath(Image<Rgba32> destSheet, string stripPath, int rowIndex, int requiredFrames)
    {
        using var strip = Image.Load<Rgba32>(stripPath);
        BlitRowFromStrip(destSheet, strip, rowIndex, requiredFrames);
    }

    private static (int frameW, int frameH, int cols, int rows) DetectStripLayout(Image<Rgba32> sourceStrip, int requiredFrames)
    {
        // Many packs are true sprite strips where the frame size can be inferred from the strip height:
        // - Square frames: frame = H x H, cols = W / H (e.g. 1024x128 => 8 frames of 128x128)
        // - Tall frames: frame = (H/2) x H, cols = W / (H/2) (e.g. 192x64 => 6 frames of 32x64)
        //
        // We try plausible layouts and choose the one that best matches the expected aspect and required frame count.
        var w = sourceStrip.Width;
        var h = sourceStrip.Height;

        static (int frameW, int frameH, int cols, int rows) ClampLayout(int frameW, int frameH, int cols, int rows)
        {
            return (Math.Max(1, frameW), Math.Max(1, frameH), Math.Max(1, cols), Math.Max(1, rows));
        }

        static float LayoutPenalty(int frameW, int frameH)
        {
            // Prefer square (1.0) or 2:1 tall (0.5) source frames.
            var aspect = frameH > 0 ? (frameW / (float)frameH) : 999f;
            var pSquare = MathF.Abs(aspect - 1f);
            var pTall = MathF.Abs(aspect - 0.5f);
            return MathF.Min(pSquare, pTall);
        }

        (int frameW, int frameH, int cols, int rows)? best = null;
        var bestScore = float.PositiveInfinity;

        void Consider(int frameW, int frameH, int cols, int rows)
        {
            if (frameW <= 0 || frameH <= 0 || cols <= 0 || rows <= 0)
            {
                return;
            }

            // Ensure the layout fits within the strip bounds.
            if (frameW * cols > w || frameH * rows > h)
            {
                return;
            }

            var penalty = LayoutPenalty(frameW, frameH);
            // Prefer layouts that have at least requiredFrames (so we don't have to modulo too hard).
            // If requiredFrames is unknown/invalid, ignore.
            var frameCount = cols * rows;
            var shortage = requiredFrames > 0 ? MathF.Max(0f, requiredFrames - frameCount) : 0f;
            // Tie-breaker: prefer a frame count closer to requiredFrames.
            var distance = requiredFrames > 0 ? MathF.Abs(frameCount - requiredFrames) : 0f;

            // Weight shortage heavily (wrong slicing), then aspect plausibility, then closeness.
            var score = shortage * 1000f + penalty * 10f + distance;
            if (score < bestScore)
            {
                bestScore = score;
                best = (frameW, frameH, cols, rows);
            }
        }

        // Candidate: square frames (H x H).
        if (h > 0 && (w % h) == 0)
        {
            Consider(frameW: h, frameH: h, cols: w / h, rows: 1);
        }

        // Candidate: tall frames (H/2 x H).
        if (h > 0 && (h % 2) == 0)
        {
            var fw = h / 2;
            if (fw > 0 && (w % fw) == 0)
            {
                Consider(frameW: fw, frameH: h, cols: w / fw, rows: 1);
            }
        }

        // Candidate: exact required frame strip (W/requiredFrames x H).
        if (requiredFrames > 0 && w > 0 && (w % requiredFrames) == 0)
        {
            Consider(frameW: w / requiredFrames, frameH: h, cols: requiredFrames, rows: 1);
        }

        if (best.HasValue)
        {
            var b = best.Value;
            return ClampLayout(b.frameW, b.frameH, b.cols, b.rows);
        }

        // Fallback: attempt square-grid detection (legacy packs or irregular inputs).
        var sourceFrameSize = DetectSourceFrameSize(sourceStrip, requiredFrames);
        var cols = Math.Max(1, sourceStrip.Width / sourceFrameSize);
        var rows = Math.Max(1, sourceStrip.Height / sourceFrameSize);
        return (sourceFrameSize, sourceFrameSize, cols, rows);
    }

    private static int DetectSourceFrameSize(Image<Rgba32> sourceStrip, int requiredFrames)
    {
        // Common case: a horizontal strip where frame size == height and width is a multiple.
        var h = sourceStrip.Height;
        var w = sourceStrip.Width;

        if (h > 0 && w >= h && (w % h) == 0)
        {
            return h;
        }

        // If width divides cleanly by required frames and yields a square frame.
        if (requiredFrames > 0)
        {
            var candidate = w / requiredFrames;
            if (candidate > 0 && w % requiredFrames == 0 && h >= candidate && (h % candidate) == 0)
            {
                return candidate;
            }
        }

        // Fallback: assume square frames based on the smaller dimension.
        return Math.Max(1, Math.Min(w, h));
    }

    private static Texture2D? ToTexture2D(GraphicsDevice graphicsDevice, Image<Rgba32> image)
    {
        var w = image.Width;
        var h = image.Height;

        var pixels = new Rgba32[w * h];
        image.CopyPixelDataTo(pixels);

        var data = new Microsoft.Xna.Framework.Color[pixels.Length];
        for (var i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            data[i] = new Microsoft.Xna.Framework.Color(p.R, p.G, p.B, p.A);
        }

        var tex = new Texture2D(graphicsDevice, w, h);
        tex.SetData(data);
        return tex;
    }

    private static string? PickFirstExisting(string folder, bool allowAnyPngFallback, params string[] fileNames)
    {
        foreach (var name in fileNames)
        {
            var path = Path.Combine(folder, name);
            if (File.Exists(path))
            {
                return path;
            }
        }

        if (!allowAnyPngFallback)
        {
            return null;
        }

        // Fallback: any PNG.
        try
        {
            var any = Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly);
            return any.Length > 0 ? any[0] : null;
        }
        catch
        {
            return null;
        }
    }

    private static string? PickFirstExisting(string folder, params string[] fileNames)
    {
        return PickFirstExisting(folder, allowAnyPngFallback: true, fileNames);
    }

    private static List<string> PickNumberedFrames(string folder, string prefix)
    {
        try
        {
            var files = Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly);
            var matches = new List<(string path, int? index, string name)>(files.Length);

            foreach (var path in files)
            {
                var name = Path.GetFileNameWithoutExtension(path);
                if (name == null)
                {
                    continue;
                }

                if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var rest = name.Substring(prefix.Length);
                // Accept formats like Idle1, Idle_01, Idle-2, Idle 3
                var m = Regex.Match(rest, @"^\s*[_\- ]*(\d+)", RegexOptions.CultureInvariant);
                int? index = null;
                if (m.Success && int.TryParse(m.Groups[1].Value, out var parsed))
                {
                    index = parsed;
                }

                matches.Add((path, index, name));
            }

            return matches
                .OrderBy(m => m.index ?? int.MaxValue)
                .ThenBy(m => m.name, StringComparer.OrdinalIgnoreCase)
                .Select(m => m.path)
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static string? PickFirstNumbered(string folder, string prefix)
    {
        var frames = PickNumberedFrames(folder, prefix);
        return frames.Count > 0 ? frames[0] : null;
    }
}
