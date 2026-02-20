from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path
from typing import Iterable

from PIL import Image


@dataclass(frozen=True)
class RGBA:
    r: int
    g: int
    b: int
    a: int = 255

    def t(self) -> tuple[int, int, int, int]:
        return (self.r, self.g, self.b, self.a)


# Limited palette (<= 16 colors), chosen for high contrast and "top-left" lighting readability.
PAL = {
    "outline": RGBA(5, 6, 8, 255),
    "shadow": RGBA(36, 35, 38, 255),
    "suit_dark": RGBA(16, 32, 64, 255),
    "suit": RGBA(47, 111, 191, 255),
    "suit_hi": RGBA(100, 160, 255, 255),
    "skin": RGBA(194, 135, 82, 255),
    "skin_hi": RGBA(242, 244, 248, 255),
    "visor": RGBA(62, 242, 242, 255),
    "gun": RGBA(110, 111, 115, 255),
    "gun_hi": RGBA(242, 244, 248, 255),
    "accent": RGBA(124, 74, 219, 255),
    "muzzle_y": RGBA(246, 201, 68, 255),
    "muzzle_o": RGBA(213, 97, 42, 255),
    "muzzle_r": RGBA(177, 53, 46, 255),
}

TRANSPARENT = (0, 0, 0, 0)


def _clamp(v: int) -> int:
    return 0 if v < 0 else 255 if v > 255 else v


def put(px: Image.Image, x: int, y: int, c: RGBA | tuple[int, int, int, int]):
    if x < 0 or y < 0 or x >= px.width or y >= px.height:
        return
    if isinstance(c, RGBA):
        px.putpixel((x, y), c.t())
    else:
        px.putpixel((x, y), c)


def rect(px: Image.Image, x: int, y: int, w: int, h: int, c: RGBA):
    for yy in range(y, y + h):
        for xx in range(x, x + w):
            put(px, xx, yy, c)


def outline_rect(px: Image.Image, x: int, y: int, w: int, h: int, c: RGBA):
    for xx in range(x, x + w):
        put(px, xx, y, c)
        put(px, xx, y + h - 1, c)
    for yy in range(y, y + h):
        put(px, x, yy, c)
        put(px, x + w - 1, yy, c)


def line(px: Image.Image, x0: int, y0: int, x1: int, y1: int, c: RGBA):
    # Simple Bresenham for crisp 1px lines.
    dx = abs(x1 - x0)
    sx = 1 if x0 < x1 else -1
    dy = -abs(y1 - y0)
    sy = 1 if y0 < y1 else -1
    err = dx + dy
    x, y = x0, y0
    while True:
        put(px, x, y, c)
        if x == x1 and y == y1:
            break
        e2 = 2 * err
        if e2 >= dy:
            err += dy
            x += sx
        if e2 <= dx:
            err += dx
            y += sy


def blit(dst: Image.Image, src: Image.Image, ox: int, oy: int):
    # Alpha-aware blit.
    for y in range(src.height):
        for x in range(src.width):
            r, g, b, a = src.getpixel((x, y))
            if a == 0:
                continue
            put(dst, ox + x, oy + y, (r, g, b, a))


def draw_player_base(frame: Image.Image, breath: int = 0, sway: int = 0, lean: int = 0):
    """Draws a clean 32x32 side-view shooter facing right.

    Lighting: top-left. 1px outline. Transparent background.
    """
    o = PAL["outline"]

    # Base anchor (top-left of character silhouette)
    base_x = 9 + lean
    base_y = 6 + breath

    # --- Head/helmet ---
    # Helmet block
    rect(frame, base_x + 3, base_y + 0, 9, 7, PAL["suit"])
    outline_rect(frame, base_x + 3, base_y + 0, 9, 7, o)
    # Top-left highlight
    put(frame, base_x + 4, base_y + 1, PAL["suit_hi"])
    put(frame, base_x + 5, base_y + 1, PAL["suit_hi"])

    # Visor
    rect(frame, base_x + 8, base_y + 2, 4, 3, PAL["visor"])
    put(frame, base_x + 8, base_y + 2, PAL["gun_hi"])  # sparkle
    # Neck shadow
    rect(frame, base_x + 5, base_y + 6, 5, 1, PAL["shadow"])

    # --- Torso ---
    rect(frame, base_x + 2, base_y + 7, 10, 9, PAL["suit"])
    outline_rect(frame, base_x + 2, base_y + 7, 10, 9, o)
    # Chest accent stripe
    rect(frame, base_x + 4, base_y + 9, 2, 5, PAL["accent"])
    # Torso shading
    rect(frame, base_x + 9, base_y + 8, 2, 7, PAL["suit_dark"])
    put(frame, base_x + 3, base_y + 8, PAL["suit_hi"])

    # --- Legs (neutral stance) ---
    # Back leg
    rect(frame, base_x + 4, base_y + 16, 3, 7, PAL["suit_dark"])
    outline_rect(frame, base_x + 4, base_y + 16, 3, 7, o)
    # Front leg
    rect(frame, base_x + 7, base_y + 16, 3, 7, PAL["suit"])
    outline_rect(frame, base_x + 7, base_y + 16, 3, 7, o)

    # Boots
    rect(frame, base_x + 3, base_y + 23, 5, 2, PAL["shadow"])
    outline_rect(frame, base_x + 3, base_y + 23, 5, 2, o)
    rect(frame, base_x + 6, base_y + 23, 5, 2, PAL["shadow"])
    outline_rect(frame, base_x + 6, base_y + 23, 5, 2, o)
    put(frame, base_x + 4, base_y + 23, PAL["gun_hi"])  # tiny boot highlight

    # --- Arm + gun ---
    # Arm (holding)
    rect(frame, base_x + 9, base_y + 10, 3, 3, PAL["skin"])
    outline_rect(frame, base_x + 9, base_y + 10, 3, 3, o)
    put(frame, base_x + 9, base_y + 10, PAL["skin_hi"])  # highlight

    # Gun body (slight sway)
    gun_x = base_x + 12 + sway
    gun_y = base_y + 10 + (1 if sway != 0 else 0)
    rect(frame, gun_x, gun_y, 9, 3, PAL["gun"])
    outline_rect(frame, gun_x, gun_y, 9, 3, o)
    # Barrel
    rect(frame, gun_x + 8, gun_y + 1, 3, 1, PAL["gun"])
    put(frame, gun_x + 1, gun_y + 1, PAL["gun_hi"])

    # Shoulder hint
    put(frame, base_x + 10, base_y + 9, PAL["suit_dark"])


def draw_run_variant(frame: Image.Image, phase: int):
    """6-frame run cycle; phase in 0..5."""
    # Forward lean + a tiny bob
    lean = 1
    bob = 0 if phase in (0, 3) else (1 if phase in (1, 2) else 0)
    draw_player_base(frame, breath=bob, sway=0, lean=lean)

    o = PAL["outline"]
    base_x = 9 + lean
    base_y = 6 + bob

    # Clear default legs area by painting transparent (keep outline clean by redrawing).
    # Legs bounding region
    for yy in range(base_y + 16, base_y + 26):
        for xx in range(base_x + 2, base_x + 12):
            put(frame, xx, yy, TRANSPARENT)

    # Phases: alternating stride
    # Front leg positions
    front_dx = [2, 3, 2, 0, -1, 0][phase]
    back_dx = [-1, -2, -1, 1, 2, 1][phase]
    lift = [0, 1, 1, 0, 1, 1][phase]

    # Back leg (darker)
    rect(frame, base_x + 4 + back_dx, base_y + 16 + lift, 3, 7 - lift, PAL["suit_dark"])
    outline_rect(frame, base_x + 4 + back_dx, base_y + 16 + lift, 3, 7 - lift, o)

    # Front leg
    rect(frame, base_x + 7 + front_dx, base_y + 16 + (1 - lift), 3, 7 - (1 - lift), PAL["suit"])
    outline_rect(frame, base_x + 7 + front_dx, base_y + 16 + (1 - lift), 3, 7 - (1 - lift), o)

    # Boots
    rect(frame, base_x + 3 + back_dx, base_y + 23 + lift, 5, 2, PAL["shadow"])
    outline_rect(frame, base_x + 3 + back_dx, base_y + 23 + lift, 5, 2, o)
    rect(frame, base_x + 6 + front_dx, base_y + 23 + (1 - lift), 5, 2, PAL["shadow"])
    outline_rect(frame, base_x + 6 + front_dx, base_y + 23 + (1 - lift), 5, 2, o)

    # Arm swing (subtle while holding gun)
    swing = [0, 0, 1, 0, -1, 0][phase]
    # Recolor a few pixels near elbow to imply movement
    put(frame, base_x + 10, base_y + 12 + swing, PAL["skin"])
    put(frame, base_x + 10, base_y + 12 + swing, PAL["skin"])


def draw_shoot_variant(frame: Image.Image, phase: int):
    """4-frame shoot: aim, fire+flash, recoil, recover."""
    if phase == 0:
        draw_player_base(frame, breath=0, sway=0, lean=0)
    elif phase == 1:
        draw_player_base(frame, breath=0, sway=0, lean=0)
        # Muzzle flash
        # Gun tip is around x=9+12+8+... => approx 29; y ~ 16
        tip_x, tip_y = 30, 17
        put(frame, tip_x + 0, tip_y + 0, PAL["muzzle_y"])
        put(frame, tip_x + 1, tip_y + 0, PAL["muzzle_o"])
        put(frame, tip_x + 0, tip_y + 1, PAL["muzzle_o"])
        put(frame, tip_x - 1, tip_y + 0, PAL["muzzle_r"])
        put(frame, tip_x + 0, tip_y - 1, PAL["muzzle_y"])
        put(frame, tip_x + 0, tip_y + 2, PAL["muzzle_r"])
    elif phase == 2:
        # Recoil: gun shifts back 1px, slight body lean back
        draw_player_base(frame, breath=0, sway=-1, lean=-1)
        # Small recoil spark
        put(frame, 28, 17, PAL["muzzle_o"])
    else:
        # Recover to neutral
        draw_player_base(frame, breath=0, sway=0, lean=0)


def draw_idle_variant(frame: Image.Image, phase: int):
    """4-frame subtle breathing + slight weapon sway."""
    breath = 0 if phase in (0, 3) else 1
    sway = 0
    if phase == 1:
        sway = 0
    elif phase == 2:
        sway = 1
    draw_player_base(frame, breath=breath, sway=sway, lean=0)


def draw_death_variant(frame: Image.Image, phase: int):
    """6-frame stagger + fall to defeated pose."""
    # We'll progressively rotate-ish via shifting blocks; keep silhouette clean.
    # phase: 0 stagger, 1-2 tipping, 3-5 on ground.
    if phase == 0:
        draw_player_base(frame, breath=0, sway=0, lean=-1)
        # hit spark
        put(frame, 12, 9, PAL["muzzle_r"])
        put(frame, 13, 9, PAL["muzzle_o"])
    elif phase == 1:
        draw_player_base(frame, breath=1, sway=-1, lean=-2)
    elif phase == 2:
        draw_player_base(frame, breath=2, sway=-2, lean=-3)
    else:
        # On ground: draw a simplified prone pose manually.
        o = PAL["outline"]
        # Clear frame then draw prone
        for y in range(frame.height):
            for x in range(frame.width):
                put(frame, x, y, TRANSPARENT)

        # Prone body (facing right)
        bx, by = 6 + (phase - 3), 20
        # Torso
        rect(frame, bx + 4, by - 5, 12, 5, PAL["suit"])
        outline_rect(frame, bx + 4, by - 5, 12, 5, o)
        rect(frame, bx + 14, by - 5, 2, 5, PAL["suit_dark"])
        # Head
        rect(frame, bx + 1, by - 7, 5, 4, PAL["suit"])
        outline_rect(frame, bx + 1, by - 7, 5, 4, o)
        rect(frame, bx + 3, by - 6, 2, 2, PAL["visor"])
        put(frame, bx + 2, by - 7, PAL["suit_hi"])
        # Arm/gun dropped
        rect(frame, bx + 12, by - 2, 9, 2, PAL["gun"])
        outline_rect(frame, bx + 12, by - 2, 9, 2, o)
        put(frame, bx + 13, by - 2, PAL["gun_hi"])
        # Legs
        rect(frame, bx + 6, by, 8, 2, PAL["shadow"])
        outline_rect(frame, bx + 6, by, 8, 2, o)


def make_sheet() -> Image.Image:
    frame_w = 32
    frame_h = 32
    cols = 6
    rows = 4
    sheet = Image.new("RGBA", (frame_w * cols, frame_h * rows), TRANSPARENT)

    def draw_into(row: int, col: int, draw_fn):
        frame = Image.new("RGBA", (frame_w, frame_h), TRANSPARENT)
        draw_fn(frame)
        blit(sheet, frame, col * frame_w, row * frame_h)

    # Row 1: Idle (4 frames), cols 0-3
    for i in range(4):
        draw_into(0, i, lambda fr, p=i: draw_idle_variant(fr, p))

    # Row 2: Run (6 frames), cols 0-5
    for i in range(6):
        draw_into(1, i, lambda fr, p=i: draw_run_variant(fr, p))

    # Row 3: Shoot (4 frames), cols 0-3
    for i in range(4):
        draw_into(2, i, lambda fr, p=i: draw_shoot_variant(fr, p))

    # Row 4: Death (6 frames), cols 0-5
    for i in range(6):
        draw_into(3, i, lambda fr, p=i: draw_death_variant(fr, p))

    return sheet


def main() -> None:
    repo_root = Path(__file__).resolve().parents[1]
    out_path = repo_root / "Content" / "Sprites" / "player_shooter_sheet.png"
    out_path.parent.mkdir(parents=True, exist_ok=True)

    sheet = make_sheet()
    sheet.save(out_path, format="PNG", optimize=True)
    print(f"Wrote: {out_path}")


if __name__ == "__main__":
    main()
