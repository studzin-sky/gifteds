#!/usr/bin/env python3
"""Generate the 16x16 Valparaíso port pixel-art tileset for Gifteds.

Outputs:
    Content/Tilesets/valparaiso_tileset.png (128x96 px, 8 cols x 6 rows, RGBA)

Tile layout (col, row) where pixel rect is (col*16, row*16, 16, 16):
    Row 0 - Solid Dock Concrete & Steel Autotiles:
        (0,0) Top-Left corner (concrete curb + yellow hazard bevel)
        (1,0) Top-Middle surface (weathered dock slab + rivets + top highlight)
        (2,0) Top-Right corner (concrete curb + yellow hazard bevel)
        (3,0) Mid-Left wall edge
        (4,0) Solid interior fill A (steel plate + recessed rivets)
        (5,0) Mid-Right wall edge
        (6,0) Bottom-Middle ceiling edge (heavy underside beam)
        (7,0) Single/narrow pillar top
    Row 1 - Solid Corrugated Shipping Container Accents & Fill Variants:
        (0,1) Rust-red corrugated container top
        (1,1) Rust-red corrugated container interior
        (2,1) Harbor-teal corrugated container top
        (3,1) Harbor-teal corrugated container interior
        (4,1) Ochre-yellow corrugated container top
        (5,1) Ochre-yellow corrugated container interior
        (6,1) Solid interior fill B (vented steel panel)
        (7,1) Solid interior fill C (bolted cross-brace)
    Row 2 - One-Way Steel Crane Catwalk Platforms (transparent bottom half):
        (0,2) Catwalk left cap (steel grate + yellow end bolt)
        (1,2) Catwalk middle span (industrial truss + perforated deck)
        (2,2) Catwalk right cap (steel grate + yellow end bolt)
        (3,2) Single-tile catwalk
    Row 3 - Electrified Hazard Grates (2-frame animation):
        (0,3) Hazard grate frame A (dark metal grate + cyan-white electric arc)
        (1,3) Hazard grate frame B (shifted electric arc + amber caution spark)
        (2,3) Caution stripe trim
        (3,3) Solid hazard base
"""

from pathlib import Path
from PIL import Image

TILE = 16
COLS = 8
ROWS = 6
WIDTH = COLS * TILE
HEIGHT = ROWS * TILE


def hex_rgba(hex_str: str, alpha: int = 255) -> tuple[int, int, int, int]:
    h = hex_str.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), alpha)


# Moody Pacific dusk Nordic-industrial Valparaíso port palette
T = (0, 0, 0, 0)

# Deep navy-slate steel
STEEL_VOID = hex_rgba("#101620")
STEEL_DARK = hex_rgba("#1A2230")
STEEL_MID = hex_rgba("#263244")
STEEL_LIGHT = hex_rgba("#3B4C63")
STEEL_HI = hex_rgba("#526780")

# Weathered dock concrete
CONC_SHADOW = hex_rgba("#36414F")
CONC_DARK = hex_rgba("#4E5B6B")
CONC_MID = hex_rgba("#6E7C8C")
CONC_HI = hex_rgba("#8E9DAC")

# Rust-red shipping container
RUST_SHADOW = hex_rgba("#5E241E")
RUST_DARK = hex_rgba("#8C3A32")
RUST_LIGHT = hex_rgba("#B85244")
RUST_HI = hex_rgba("#D16D5E")

# Harbor-teal shipping container
TEAL_SHADOW = hex_rgba("#19404A")
TEAL_DARK = hex_rgba("#275E6B")
TEAL_LIGHT = hex_rgba("#3C8794")
TEAL_HI = hex_rgba("#5AA6B3")

# Ochre-yellow container & hazard trim
OCHRE_SHADOW = hex_rgba("#7A5518")
OCHRE_DARK = hex_rgba("#B5842A")
OCHRE_LIGHT = hex_rgba("#E0AE42")
OCHRE_HI = hex_rgba("#F4CF6D")

# Electric cyan hazard glow & sparks
CYAN_GLOW = hex_rgba("#1A7E99", 180)
CYAN_MID = hex_rgba("#42E3FF")
CYAN_HI = hex_rgba("#A6F6FF")
CYAN_CORE = hex_rgba("#E8FDFF")
SPARK_AMBER = hex_rgba("#FFB833")
SPARK_HOT = hex_rgba("#FFE799")


class TileCanvas:
    def __init__(self, img: Image.Image, col: int, row: int):
        self.img = img
        self.ox = col * TILE
        self.oy = row * TILE

    def px(self, x: int, y: int, color: tuple[int, int, int, int]) -> None:
        if 0 <= x < TILE and 0 <= y < TILE:
            self.img.putpixel((self.ox + x, self.oy + y), color)

    def rect(self, x0: int, y0: int, x1: int, y1: int, color: tuple[int, int, int, int]) -> None:
        for y in range(y0, y1):
            for x in range(x0, x1):
                self.px(x, y, color)

    def hline(self, x0: int, x1: int, y: int, color: tuple[int, int, int, int]) -> None:
        for x in range(x0, x1):
            self.px(x, y, color)

    def vline(self, x: int, y0: int, y1: int, color: tuple[int, int, int, int]) -> None:
        for y in range(y0, y1):
            self.px(x, y, color)

    def rivet(self, x: int, y: int, bg_hi=STEEL_LIGHT, bg_lo=STEEL_VOID) -> None:
        self.px(x, y, bg_hi)
        self.px(x + 1, y, STEEL_MID)
        self.px(x, y + 1, STEEL_MID)
        self.px(x + 1, y + 1, bg_lo)

    def mirror_from(self, src_col: int, src_row: int) -> None:
        sox = src_col * TILE
        soy = src_row * TILE
        for y in range(TILE):
            for x in range(TILE):
                c = self.img.getpixel((sox + (TILE - 1 - x), soy + y))
                self.px(x, y, c)


def draw_steel_body(t: TileCanvas, y_start: int = 0) -> None:
    """Base deep navy-slate steel plate texture."""
    t.rect(0, y_start, TILE, TILE, STEEL_DARK)
    t.rect(1, max(1, y_start), TILE - 1, TILE - 1, STEEL_MID)
    # Subtle horizontal brushed steel grain
    for y in range(max(2, y_start + 1), TILE - 1, 3):
        for x in range(2, TILE - 2):
            if (x + y) % 5 == 0:
                t.px(x, y, STEEL_DARK)
            elif (x * 3 + y) % 11 == 0:
                t.px(x, y, STEEL_LIGHT)


def draw_dock_top_middle(t: TileCanvas) -> None:
    """(1,0) Weathered concrete dock slab + top highlight + steel substructure."""
    # Steel substructure below curb
    draw_steel_body(t, y_start=6)
    t.hline(0, TILE, 6, STEEL_VOID)
    t.hline(0, TILE, 7, STEEL_DARK)
    # Recessed rivets on steel apron
    t.rivet(2, 9)
    t.rivet(12, 9)
    t.hline(0, TILE, 14, STEEL_DARK)
    t.hline(0, TILE, 15, STEEL_VOID)

    # Concrete dock slab (rows 0..5)
    t.hline(0, TILE, 0, CONC_HI)
    t.rect(0, 1, TILE, 4, CONC_MID)
    t.hline(0, TILE, 4, CONC_DARK)
    t.hline(0, TILE, 5, CONC_SHADOW)

    # Weathering, slab joint & concrete speckles
    t.vline(7, 0, 5, CONC_DARK)
    t.vline(8, 1, 5, CONC_HI)
    for x, y in [(2, 2), (4, 1), (11, 2), (14, 1)]:
        t.px(x, y, CONC_DARK)
    for x, y in [(1, 1), (5, 2), (10, 1), (13, 3)]:
        t.px(x, y, CONC_HI)
    # Dark lip shadow right under slab
    for x in (3, 12):
        t.px(x, 5, STEEL_VOID)


def draw_dock_top_left(t: TileCanvas) -> None:
    """(0,0) Top-Left corner: concrete curb + yellow hazard bevel + left steel edge."""
    draw_dock_top_middle(t)
    # Left steel edge trim
    t.vline(0, 6, TILE, STEEL_VOID)
    t.vline(1, 6, TILE, STEEL_LIGHT)
    t.vline(2, 7, TILE, STEEL_MID)
    # Concrete left bevel + ochre-yellow hazard corner cap
    t.px(0, 0, STEEL_VOID)
    t.px(1, 0, OCHRE_HI)
    t.px(2, 0, OCHRE_HI)
    t.px(3, 0, OCHRE_LIGHT)
    t.px(4, 0, CONC_HI)

    t.px(0, 1, OCHRE_LIGHT)
    t.px(1, 1, OCHRE_LIGHT)
    t.px(2, 1, OCHRE_DARK)
    t.px(3, 1, OCHRE_SHADOW)

    t.px(0, 2, OCHRE_DARK)
    t.px(1, 2, OCHRE_DARK)
    t.px(2, 2, OCHRE_SHADOW)

    t.px(0, 3, CONC_SHADOW)
    t.px(1, 3, CONC_DARK)
    t.px(0, 4, STEEL_VOID)
    t.px(1, 4, CONC_SHADOW)
    t.px(0, 5, STEEL_VOID)
    t.px(1, 5, STEEL_LIGHT)
    # Corner bolt
    t.rivet(3, 9)


def draw_dock_mid_left(t: TileCanvas) -> None:
    """(3,0) Mid-Left wall edge."""
    draw_steel_body(t, y_start=0)
    # Outer left wall edge + bevel
    t.vline(0, 0, TILE, STEEL_VOID)
    t.vline(1, 0, TILE, STEEL_HI)
    t.vline(2, 0, TILE, STEEL_LIGHT)
    t.vline(3, 0, TILE, STEEL_DARK)
    # Horizontal panel seam
    t.hline(4, TILE, 7, STEEL_VOID)
    t.hline(4, TILE, 8, STEEL_LIGHT)
    # Rivets along wall flange
    t.rivet(4, 2)
    t.rivet(4, 11)
    t.rivet(12, 2)
    t.rivet(12, 11)


def draw_solid_interior_a(t: TileCanvas) -> None:
    """(4,0) Solid interior fill A: steel plate + recessed rivets."""
    t.rect(0, 0, TILE, TILE, STEEL_MID)
    # Subtle outer panel seam
    t.hline(0, TILE, 0, STEEL_LIGHT)
    t.vline(0, 0, TILE, STEEL_LIGHT)
    t.hline(0, TILE, 15, STEEL_VOID)
    t.vline(15, 0, TILE, STEEL_VOID)
    t.hline(1, TILE - 1, 14, STEEL_DARK)
    t.vline(14, 1, TILE - 1, STEEL_DARK)
    # Subtle center plate texture
    t.rect(2, 2, TILE - 2, TILE - 2, STEEL_DARK)
    t.rect(3, 3, TILE - 3, TILE - 3, STEEL_MID)
    # 4 corner recessed rivets
    t.rivet(2, 2)
    t.rivet(12, 2)
    t.rivet(2, 12)
    t.rivet(12, 12)


def draw_dock_bottom_middle(t: TileCanvas) -> None:
    """(6,0) Bottom-Middle ceiling edge: heavy underside I-beam."""
    draw_steel_body(t, y_start=0)
    # Heavy underside flange beam (rows 11..15)
    t.hline(0, TILE, 10, STEEL_DARK)
    t.hline(0, TILE, 11, STEEL_LIGHT)
    t.hline(0, TILE, 12, STEEL_MID)
    t.hline(0, TILE, 13, STEEL_DARK)
    t.hline(0, TILE, 14, STEEL_VOID)
    t.hline(0, TILE, 15, STEEL_VOID)
    # Underside gusset brackets
    for bx in (2, 7, 12):
        t.rect(bx, 11, bx + 2, 15, STEEL_DARK)
        t.px(bx, 11, STEEL_HI)
        t.px(bx + 1, 14, STEEL_MID)
    t.rivet(4, 6)
    t.rivet(10, 6)


def draw_pillar_top(t: TileCanvas) -> None:
    """(7,0) Single/narrow pillar top: concrete cap with both corners beveled."""
    draw_steel_body(t, y_start=6)
    # Left & right vertical edges
    t.vline(0, 5, TILE, STEEL_VOID)
    t.vline(1, 6, TILE, STEEL_LIGHT)
    t.vline(14, 6, TILE, STEEL_DARK)
    t.vline(15, 5, TILE, STEEL_VOID)
    # Concrete cap
    t.hline(1, 15, 0, CONC_HI)
    t.rect(0, 1, TILE, 4, CONC_MID)
    t.hline(0, TILE, 4, CONC_DARK)
    t.hline(1, 15, 5, CONC_SHADOW)
    t.hline(1, 15, 6, STEEL_VOID)
    # Yellow hazard accents on both top corners
    for x in (1, 2, 13, 14):
        t.px(x, 0, OCHRE_HI)
        t.px(x, 1, OCHRE_LIGHT)
    t.px(0, 0, STEEL_VOID)
    t.px(15, 0, STEEL_VOID)
    t.px(0, 1, OCHRE_DARK)
    t.px(15, 1, OCHRE_DARK)
    # Central vertical steel rib
    t.vline(7, 7, TILE, STEEL_LIGHT)
    t.vline(8, 7, TILE, STEEL_VOID)
    t.rivet(3, 10)
    t.rivet(11, 10)


def draw_container_tile(
    t: TileCanvas,
    is_top: bool,
    shadow: tuple[int, int, int, int],
    dark: tuple[int, int, int, int],
    light: tuple[int, int, int, int],
    hi: tuple[int, int, int, int],
) -> None:
    """Corrugated shipping container tile (top rail or interior ribs)."""
    y_rib_start = 4 if is_top else 0
    if is_top:
        # Heavy top structural steel beam / corner casting
        t.hline(0, TILE, 0, hi)
        t.hline(0, TILE, 1, light)
        t.hline(0, TILE, 2, dark)
        t.hline(0, TILE, 3, shadow)
        # Corner casting recesses
        t.rect(0, 0, 3, 3, dark)
        t.px(1, 1, STEEL_VOID)
        t.rect(13, 0, 16, 3, dark)
        t.px(14, 1, STEEL_VOID)
        t.px(0, 0, hi)
        t.px(15, 0, shadow)

    # Vertical corrugated ribs (4px cycle: shadow, dark, light, hi/light)
    for x in range(TILE):
        phase = x % 4
        if phase == 0:
            col = shadow
        elif phase == 1:
            col = light
        elif phase == 2:
            col = hi if is_top else light
        else:
            col = dark
        t.vline(x, y_rib_start, TILE, col)

    # Subtle horizontal weld seam & weathering
    if is_top:
        t.hline(0, TILE, 4, shadow)
        for x in range(1, TILE, 4):
            t.px(x, 5, hi)
    else:
        # Mid horizontal weld seam
        t.hline(0, TILE, 7, shadow)
        for x in range(1, TILE, 4):
            t.px(x, 8, hi)
        # Subtle paint scuff / salt weathering
        for x, y in [(2, 3), (6, 11), (10, 4), (14, 12)]:
            t.px(x, y, dark)
        for x, y in [(1, 13), (9, 2)]:
            t.px(x, y, hi)


def draw_interior_vented(t: TileCanvas) -> None:
    """(6,1) Solid interior fill B: vented steel panel."""
    draw_solid_interior_a(t)
    # Recessed vent frame
    t.rect(3, 3, 13, 13, STEEL_VOID)
    t.rect(4, 4, 12, 12, STEEL_DARK)
    # Horizontal louver slats
    for y in (4, 6, 8, 10):
        t.hline(4, 12, y, STEEL_LIGHT)
        t.hline(4, 12, y + 1, STEEL_VOID)
    # Vertical side clips
    t.vline(3, 4, 12, STEEL_DARK)
    t.vline(12, 4, 12, STEEL_LIGHT)


def draw_interior_crossbrace(t: TileCanvas) -> None:
    """(7,1) Solid interior fill C: bolted cross-brace."""
    draw_solid_interior_a(t)
    t.rect(2, 2, 14, 14, STEEL_DARK)
    # Diagonal X-brace beams
    for i in range(2, 14):
        # Main diagonal
        t.px(i, i, STEEL_LIGHT)
        if i + 1 < 14:
            t.px(i + 1, i, STEEL_MID)
            t.px(i, i + 1, STEEL_VOID)
        # Anti-diagonal
        j = 15 - i
        t.px(i, j, STEEL_LIGHT)
        if i + 1 < 14 and j < 14:
            t.px(i + 1, j, STEEL_VOID)
        if i > 2 and j - 1 >= 2:
            t.px(i, j - 1, STEEL_MID)
    # Center bolted hub
    t.rect(6, 6, 10, 10, STEEL_MID)
    t.hline(6, 10, 6, STEEL_HI)
    t.hline(6, 10, 9, STEEL_VOID)
    t.rivet(7, 7)


def draw_catwalk_middle(t: TileCanvas) -> None:
    """(1,2) One-way catwalk middle span: perforated deck + truss, transparent bottom half."""
    # Top perforated grate deck (rows 0..2)
    t.hline(0, TILE, 0, CONC_HI)
    t.hline(0, TILE, 1, STEEL_LIGHT)
    t.hline(0, TILE, 2, STEEL_VOID)
    # Deck grate perforations
    for x in range(1, TILE, 3):
        t.px(x, 0, CONC_MID)
        t.px(x, 1, STEEL_DARK)

    # Industrial truss lattice (rows 3..6), open spaces transparent
    t.hline(0, TILE, 6, STEEL_MID)
    t.hline(0, TILE, 7, STEEL_VOID)
    # Vertical & diagonal truss struts
    for x in (0, 7, 8, 15):
        t.vline(x, 3, 7, STEEL_MID)
    # Diagonal X struts between 1..6 and 9..14
    for step in range(4):
        # Left bay
        t.px(1 + step, 3 + step, STEEL_LIGHT)
        t.px(6 - step, 3 + step, STEEL_DARK)
        # Right bay
        t.px(9 + step, 3 + step, STEEL_LIGHT)
        t.px(14 - step, 3 + step, STEEL_DARK)
    # Rows 8..15 stay fully transparent!


def draw_catwalk_left(t: TileCanvas) -> None:
    """(0,2) Catwalk left cap: steel grate + yellow end bolt."""
    draw_catwalk_middle(t)
    # Solid steel end bumper + ochre-yellow bolt cap on left (cols 0..3)
    t.rect(0, 0, 3, 8, STEEL_DARK)
    t.vline(0, 0, 8, STEEL_VOID)
    t.px(1, 0, OCHRE_HI)
    t.px(2, 0, OCHRE_LIGHT)
    t.px(1, 1, OCHRE_LIGHT)
    t.px(2, 1, OCHRE_DARK)
    t.px(1, 2, OCHRE_DARK)
    t.px(2, 2, OCHRE_SHADOW)
    # End bolt & bracket
    t.px(1, 4, OCHRE_HI)
    t.px(2, 4, OCHRE_DARK)
    t.px(1, 5, OCHRE_SHADOW)
    t.px(2, 5, STEEL_VOID)
    t.px(1, 7, STEEL_VOID)
    t.px(2, 7, STEEL_VOID)
    # Small underside mounting lug at row 8
    t.px(1, 8, STEEL_VOID)
    t.px(2, 8, STEEL_DARK)


def draw_catwalk_single(t: TileCanvas) -> None:
    """(3,2) Single-tile catwalk with both left & right yellow end bolts."""
    draw_catwalk_left(t)
    # Mirror left cap onto right side (cols 13..15)
    for y in range(9):
        for x in range(3):
            c = t.img.getpixel((t.ox + x, t.oy + y))
            t.px(TILE - 1 - x, y, c)


def draw_hazard_grate_base(t: TileCanvas) -> None:
    """Shared dark industrial metal grate housing for hazard frames."""
    t.rect(0, 0, TILE, TILE, STEEL_VOID)
    # Top/bottom dark rails
    t.hline(0, TILE, 0, STEEL_DARK)
    t.hline(0, TILE, 1, STEEL_MID)
    t.hline(0, TILE, 14, STEEL_MID)
    t.hline(0, TILE, 15, STEEL_VOID)
    # Vertical grate bars
    for x in range(2, TILE, 3):
        t.vline(x, 2, 14, STEEL_DARK)
        t.vline(x + 1, 2, 14, STEEL_MID)
    # Side copper/steel electrode clamps
    t.rect(0, 4, 2, 12, OCHRE_DARK)
    t.px(1, 5, OCHRE_HI)
    t.px(1, 10, OCHRE_HI)
    t.rect(14, 4, 16, 12, OCHRE_DARK)
    t.px(14, 5, OCHRE_HI)
    t.px(14, 10, OCHRE_HI)


def draw_arc_points(t: TileCanvas, pts: list[tuple[int, int]]) -> None:
    """Draw a glowing cyan-white electric arc along pixel coordinates."""
    # Outer glow halo
    for x, y in pts:
        for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            nx, ny = x + dx, y + dy
            if 1 <= nx < TILE - 1 and 1 <= ny < TILE - 1:
                t.px(nx, ny, CYAN_MID)
    # Bright inner core
    for idx, (x, y) in enumerate(pts):
        t.px(x, y, CYAN_CORE if idx % 2 == 0 else CYAN_HI)


def draw_hazard_frame_a(t: TileCanvas) -> None:
    """(0,3) Hazard grate frame A: dark metal grate + bright cyan-white electric arc."""
    draw_hazard_grate_base(t)
    arc1 = [
        (2, 6), (3, 5), (4, 4), (5, 5), (6, 7),
        (7, 8), (8, 6), (9, 5), (10, 6), (11, 8),
        (12, 7), (13, 6),
    ]
    arc2 = [(4, 11), (5, 10), (6, 11), (7, 12), (8, 11), (9, 10), (10, 11)]
    draw_arc_points(t, arc1)
    draw_arc_points(t, arc2)
    # Electrode discharge glints
    t.px(2, 5, CYAN_CORE)
    t.px(13, 6, CYAN_CORE)


def draw_hazard_frame_b(t: TileCanvas) -> None:
    """(1,3) Hazard grate frame B: shifted electric arc + amber caution spark."""
    draw_hazard_grate_base(t)
    arc1 = [
        (2, 9), (3, 10), (4, 9), (5, 7), (6, 6),
        (7, 5), (8, 7), (9, 9), (10, 8), (11, 6),
        (12, 7), (13, 9),
    ]
    arc2 = [(5, 3), (6, 4), (7, 3), (8, 4)]
    draw_arc_points(t, arc1)
    draw_arc_points(t, arc2)
    # Amber caution sparks
    for sx, sy in [(3, 4), (4, 3), (11, 11), (12, 12)]:
        t.px(sx, sy, SPARK_AMBER)
    t.px(3, 3, SPARK_HOT)
    t.px(12, 11, SPARK_HOT)


def draw_caution_stripe(t: TileCanvas) -> None:
    """(2,3) Caution stripe trim: 45-degree ochre-yellow & dark steel chevrons."""
    t.rect(0, 0, TILE, TILE, STEEL_DARK)
    # Metallic top & bottom borders
    t.hline(0, TILE, 0, STEEL_HI)
    t.hline(0, TILE, 1, STEEL_MID)
    t.hline(0, TILE, 14, STEEL_DARK)
    t.hline(0, TILE, 15, STEEL_VOID)
    # Diagonal stripes across rows 2..13
    for y in range(2, 14):
        for x in range(TILE):
            band = (x + y) % 8
            if band == 0:
                t.px(x, y, OCHRE_HI if y < 6 else OCHRE_LIGHT)
            elif band in (1, 2):
                t.px(x, y, OCHRE_LIGHT if y < 10 else OCHRE_DARK)
            elif band == 3:
                t.px(x, y, OCHRE_SHADOW)
            else:
                t.px(x, y, STEEL_VOID if band == 4 else STEEL_DARK)


def draw_hazard_base(t: TileCanvas) -> None:
    """(3,3) Solid hazard base: insulated dark metal housing with status LEDs."""
    t.rect(0, 0, TILE, TILE, STEEL_DARK)
    t.hline(0, TILE, 0, STEEL_LIGHT)
    t.hline(0, TILE, 15, STEEL_VOID)
    t.vline(0, 0, TILE, STEEL_LIGHT)
    t.vline(15, 0, TILE, STEEL_VOID)
    # Recessed hazard core plate
    t.rect(2, 2, 14, 14, STEEL_VOID)
    t.rect(3, 3, 13, 13, STEEL_MID)
    # Top caution accent bar
    for x in range(3, 13):
        t.px(x, 3, OCHRE_LIGHT if (x // 2) % 2 == 0 else STEEL_VOID)
    # Insulated cooling fins
    for y in (6, 8, 10):
        t.hline(4, 12, y, STEEL_DARK)
        t.hline(4, 12, y + 1, STEEL_VOID)
    # Glowing cyan & amber status indicators
    t.px(4, 12, CYAN_MID)
    t.px(5, 12, CYAN_HI)
    t.px(10, 12, SPARK_AMBER)
    t.px(11, 12, OCHRE_DARK)


def build_tileset(out_path: Path) -> None:
    img = Image.new("RGBA", (WIDTH, HEIGHT), T)

    # Row 0: Solid Dock Concrete & Steel Autotiles
    draw_dock_top_left(TileCanvas(img, 0, 0))
    draw_dock_top_middle(TileCanvas(img, 1, 0))
    TileCanvas(img, 2, 0).mirror_from(0, 0)  # Top-Right corner
    draw_dock_mid_left(TileCanvas(img, 3, 0))
    draw_solid_interior_a(TileCanvas(img, 4, 0))
    TileCanvas(img, 5, 0).mirror_from(3, 0)  # Mid-Right wall edge
    draw_dock_bottom_middle(TileCanvas(img, 6, 0))
    draw_pillar_top(TileCanvas(img, 7, 0))

    # Row 1: Solid Corrugated Shipping Container Accents & Fill Variants
    draw_container_tile(TileCanvas(img, 0, 1), True, RUST_SHADOW, RUST_DARK, RUST_LIGHT, RUST_HI)
    draw_container_tile(TileCanvas(img, 1, 1), False, RUST_SHADOW, RUST_DARK, RUST_LIGHT, RUST_HI)
    draw_container_tile(TileCanvas(img, 2, 1), True, TEAL_SHADOW, TEAL_DARK, TEAL_LIGHT, TEAL_HI)
    draw_container_tile(TileCanvas(img, 3, 1), False, TEAL_SHADOW, TEAL_DARK, TEAL_LIGHT, TEAL_HI)
    draw_container_tile(TileCanvas(img, 4, 1), True, OCHRE_SHADOW, OCHRE_DARK, OCHRE_LIGHT, OCHRE_HI)
    draw_container_tile(TileCanvas(img, 5, 1), False, OCHRE_SHADOW, OCHRE_DARK, OCHRE_LIGHT, OCHRE_HI)
    draw_interior_vented(TileCanvas(img, 6, 1))
    draw_interior_crossbrace(TileCanvas(img, 7, 1))

    # Row 2: One-Way Steel Crane Catwalk Platforms
    draw_catwalk_left(TileCanvas(img, 0, 2))
    draw_catwalk_middle(TileCanvas(img, 1, 2))
    TileCanvas(img, 2, 2).mirror_from(0, 2)  # Catwalk right cap
    draw_catwalk_single(TileCanvas(img, 3, 2))

    # Row 3: Electrified Hazard Grates (2-frame animation)
    draw_hazard_frame_a(TileCanvas(img, 0, 3))
    draw_hazard_frame_b(TileCanvas(img, 1, 3))
    draw_caution_stripe(TileCanvas(img, 2, 3))
    draw_hazard_base(TileCanvas(img, 3, 3))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    img.save(out_path, format="PNG")
    print(f"Generated {out_path} ({img.width}x{img.height}, mode={img.mode})")


def main() -> None:
    repo_root = Path(__file__).resolve().parent.parent
    out_path = repo_root / "Content" / "Tilesets" / "valparaiso_tileset.png"
    build_tileset(out_path)


if __name__ == "__main__":
    main()
