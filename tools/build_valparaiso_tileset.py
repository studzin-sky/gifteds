#!/usr/bin/env python3
"""Build Content/Tilesets/valparaiso_tileset.png (128x96, 8x6 tiles of 16x16)
and Content/Tilesets/valparaiso_full_sheet.png (256x144, 16x9 tiles of 16x16)
directly from raw_assets/valparaiso/valparaiso_tiles.jpeg.
"""

from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
RAW_PATH = ROOT / "raw_assets" / "valparaiso" / "valparaiso_tiles.jpeg"
OUT_TILESET = ROOT / "Content" / "Tilesets" / "valparaiso_tileset.png"
OUT_FULL = ROOT / "Content" / "Tilesets" / "valparaiso_full_sheet.png"

CELL_W = 168
CELL_H = 168
INSET = 7  # trims the ~10px bright green gutter cleanly
TILE = 16


def remove_green_chroma(img: Image.Image) -> Image.Image:
    """Remove #00FF00 chroma-key background and suppress green edge halo."""
    rgba = img.convert("RGBA")
    px = rgba.load()
    w, h = rgba.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            # Strong green screen key (accounts for JPEG compression around #00FF00)
            if g > 140 and (g - max(r, b)) > 55:
                px[x, y] = (0, 0, 0, 0)
            elif g > 110 and (g - max(r, b)) > 35:
                # Despill green fringe on semi-edge pixels
                new_g = max(r, b)
                px[x, y] = (r, new_g, b, a)
    return rgba


def extract_tile(src: Image.Image, col: int, row: int, opaque: bool = True) -> Image.Image:
    x0 = col * CELL_W + INSET
    y0 = row * CELL_H + INSET
    x1 = min(src.width, (col + 1) * CELL_W - INSET)
    y1 = min(src.height, (row + 1) * CELL_H - INSET)
    crop = src.crop((x0, y0, x1, y1))
    cleaned = remove_green_chroma(crop)
    resized = cleaned.resize((TILE, TILE), Image.Resampling.BOX)

    # Crisp alpha threshold so pixel-art edges never look blurry
    px = resized.load()
    for y in range(TILE):
        for x in range(TILE):
            r, g, b, a = px[x, y]
            if opaque:
                if a < 100:
                    px[x, y] = (26, 34, 48, 255)
                else:
                    px[x, y] = (r, g, b, 255)
            else:
                if a < 110:
                    px[x, y] = (0, 0, 0, 0)
                else:
                    px[x, y] = (r, g, b, 255)
    return resized


def add_electric_arc(tile: Image.Image, frame_b: bool) -> Image.Image:
    out = tile.copy()
    d = ImageDraw.Draw(out)
    cyan = (66, 227, 255, 255)
    bright = (180, 250, 255, 255)
    amber = (245, 190, 70, 255)
    if not frame_b:
        d.line([(1, 4), (5, 2), (9, 6), (14, 3)], fill=cyan, width=1)
        d.point([(5, 2), (9, 6), (13, 3)], fill=bright)
        d.line([(2, 12), (7, 10), (12, 13)], fill=cyan, width=1)
    else:
        d.line([(1, 7), (6, 4), (10, 8), (14, 5)], fill=cyan, width=1)
        d.point([(6, 4), (10, 8)], fill=bright)
        d.point([(3, 3), (12, 11)], fill=amber)
        d.line([(3, 13), (8, 11), (13, 12)], fill=bright, width=1)
    return out


def main() -> None:
    if not RAW_PATH.exists():
        raise FileNotFoundError(f"Missing raw tileset image: {RAW_PATH}")

    src = Image.open(RAW_PATH).convert("RGBA")
    OUT_TILESET.parent.mkdir(parents=True, exist_ok=True)

    # 1. Export full 16x9 transparent sheet (256x144) for LDtk level painting & props
    full = Image.new("RGBA", (16 * TILE, 9 * TILE), (0, 0, 0, 0))
    for r in range(9):
        for c in range(16):
            t = extract_tile(src, c, r, opaque=False)
            full.paste(t, (c * TILE, r * TILE))
    full.save(OUT_FULL)

    # 2. Build 8x6 (128x96) autotile sheet matching GameRenderer & valparaiso_biome.ldtk
    sheet = Image.new("RGBA", (8 * TILE, 6 * TILE), (0, 0, 0, 0))

    def put(dest_col: int, dest_row: int, tile_img: Image.Image) -> None:
        sheet.paste(tile_img, (dest_col * TILE, dest_row * TILE))

    # Row 0: Solid Dock Concrete, Cobblestone Tops & Industrial Steel Walls
    put(0, 0, extract_tile(src, 0, 1, opaque=True))   # Top-Left cobble dock
    put(1, 0, extract_tile(src, 1, 1, opaque=True))   # Top-Mid cobble dock
    put(2, 0, extract_tile(src, 3, 1, opaque=True))   # Top-Right cobble dock
    put(3, 0, extract_tile(src, 13, 2, opaque=True))  # Mid-Left steel wall
    put(4, 0, extract_tile(src, 13, 3, opaque=True))  # Interior fill A (steel plate)
    put(5, 0, extract_tile(src, 14, 2, opaque=True))  # Mid-Right steel wall
    put(6, 0, extract_tile(src, 14, 3, opaque=True))  # Bottom-Mid ceiling steel
    put(7, 0, extract_tile(src, 2, 1, opaque=True))   # Narrow pillar cobble top

    # Row 1: Corrugated Shipping Containers, Valparaiso Plaster & Interior Variants
    put(0, 1, extract_tile(src, 7, 2, opaque=True))   # Rust-red corrugated top
    put(1, 1, extract_tile(src, 7, 3, opaque=True))   # Rust-red corrugated interior
    put(2, 1, extract_tile(src, 10, 2, opaque=True))  # Harbor-teal corrugated top
    put(3, 1, extract_tile(src, 10, 3, opaque=True))  # Harbor-teal corrugated interior
    put(4, 1, extract_tile(src, 5, 2, opaque=True))   # Valparaiso terracotta + roof trim top
    put(5, 1, extract_tile(src, 0, 2, opaque=True))   # Valparaiso terracotta plaster interior
    put(6, 1, extract_tile(src, 11, 7, opaque=True))  # Interior fill B (industrial vent)
    put(7, 1, extract_tile(src, 12, 3, opaque=True))  # Interior fill C (riveted steel plate)

    # Row 2: One-Way Wooden Dock Platforms (transparent lower gaps)
    put(0, 2, extract_tile(src, 0, 5, opaque=False))  # Platform left cap
    put(1, 2, extract_tile(src, 1, 5, opaque=False))  # Platform mid span
    put(2, 2, extract_tile(src, 3, 5, opaque=False))  # Platform right cap
    put(3, 2, extract_tile(src, 2, 5, opaque=False))  # Single-tile platform

    # Row 3: Electrified Hazard Grates (2-frame animation) & Caution Trim
    put(0, 3, add_electric_arc(extract_tile(src, 0, 6, opaque=True), frame_b=False))
    put(1, 3, add_electric_arc(extract_tile(src, 1, 6, opaque=True), frame_b=True))
    put(2, 3, extract_tile(src, 12, 7, opaque=True))  # Caution stripe
    put(3, 3, extract_tile(src, 10, 7, opaque=True))  # Solid hazard vent base

    # Row 4-5: Bonus Valparaiso props & details directly usable in LDtk
    put(0, 4, extract_tile(src, 1, 8, opaque=False))  # Wooden crate A
    put(1, 4, extract_tile(src, 2, 8, opaque=False))  # Wooden crate B
    put(2, 4, extract_tile(src, 3, 8, opaque=False))  # Barrel
    put(3, 4, extract_tile(src, 4, 8, opaque=False))  # Dock cleat
    put(4, 4, extract_tile(src, 5, 8, opaque=False))  # Bollard
    put(5, 4, extract_tile(src, 7, 8, opaque=False))  # Power meter
    put(6, 4, extract_tile(src, 12, 4, opaque=False)) # Ladder
    put(7, 4, extract_tile(src, 0, 8, opaque=False))  # Potted cactus

    sheet.save(OUT_TILESET)
    print(f"Saved {OUT_TILESET} ({sheet.size}) and {OUT_FULL} ({full.size})")


if __name__ == "__main__":
    main()
