#!/usr/bin/env python3
"""
GIFTEDS — AI-Native Pixel Art Sprite Pipeline CLI

Transforms raw AI-generated character frames, tiles, or props into clean,
engine-ready pixel-art assets for MonoGame + LDtk:
  1. Chroma-key / solid background removal with configurable tolerance
  2. Tight bounding-box crop & pixel-art-aware downscale (grid block sampling, BOX, or LANCZOS)
  3. Anchor alignment (default: bottom-center foot baseline for characters)
  4. Crisp alpha thresholding & optional palette quantization (hex list, palette file, or built-in preset)
  5. Optional horizontal spritesheet packing + JSON metadata manifest

Usage examples:
  python3 tools/sprite_pipeline.py --self-test
  python3 tools/sprite_pipeline.py -i raw_kael.png -o kael_idle.png --size 64x64 --bg-color auto
  python3 tools/sprite_pipeline.py -i raw_frames/ -o kael_sheet.png --size 64x64 --pack-sheet --palette kael
"""

from __future__ import annotations

import argparse
import json
import math
import sys
import tempfile
from pathlib import Path
from typing import Iterable

try:
    from PIL import Image, ImageDraw
except ImportError:
    Image = None  # type: ignore[assignment]
    ImageDraw = None  # type: ignore[assignment]


BUILTIN_PALETTES: dict[str, list[str]] = {
    "kael": [
        "#0b132b", "#1c2541", "#3a506b", "#5bc0be", "#00f5d4",
        "#e0fbfc", "#1f2421", "#d4a373", "#faedcd", "#080c18",
    ],
    "volt": [
        "#141418", "#23252d", "#3d404d", "#ff7b00", "#ffb703",
        "#ffd166", "#4cc9f0", "#f8f9fa", "#8d99ae", "#0b0b0e",
    ],
    "valparaiso": [
        "#10182b", "#1e2a47", "#314366", "#4f6d7a", "#c06c84",
        "#f67280", "#f8b195", "#2b2d42", "#8d99ae", "#edf2f4",
        "#e09f3e", "#540b0e",
    ],
}


def require_pillow() -> None:
    if Image is None:
        print(
            "Error: Pillow is required to run sprite_pipeline.py.\n"
            "Install it with: pip install pillow",
            file=sys.stderr,
        )
        sys.exit(2)


def parse_size(size_str: str) -> tuple[int, int]:
    parts = size_str.lower().replace("×", "x").split("x")
    if len(parts) != 2:
        raise argparse.ArgumentTypeError(
            f"Invalid size '{size_str}'. Expected WxH, e.g. 64x64 or 32x32."
        )
    try:
        w, h = int(parts[0]), int(parts[1])
    except ValueError as exc:
        raise argparse.ArgumentTypeError(f"Invalid size '{size_str}': {exc}") from exc
    if w <= 0 or h <= 0:
        raise argparse.ArgumentTypeError("Width and height must be positive integers.")
    return w, h


def parse_hex_color(value: str) -> tuple[int, int, int]:
    s = value.strip().lstrip("#")
    if len(s) == 3:
        s = "".join(ch * 2 for ch in s)
    if len(s) != 6:
        raise ValueError(f"Invalid hex color '{value}'. Expected #RRGGBB.")
    return int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16)


def parse_bg_color(value: str, img: "Image.Image") -> tuple[int, int, int] | None:
    lowered = value.strip().lower()
    if lowered in ("none", "off", ""):
        return None
    if lowered == "auto":
        rgba = img.convert("RGBA")
        px = rgba.getpixel((0, 0))
        if px[3] == 0:
            return None
        return (px[0], px[1], px[2])
    if "," in lowered:
        parts = [int(p.strip()) for p in lowered.split(",")]
        if len(parts) != 3:
            raise ValueError(f"Invalid RGB color '{value}'. Expected R,G,B.")
        return (parts[0], parts[1], parts[2])
    return parse_hex_color(value)


def load_palette(spec: str) -> list[tuple[int, int, int]]:
    lowered = spec.strip().lower()
    if lowered in BUILTIN_PALETTES:
        return [parse_hex_color(c) for c in BUILTIN_PALETTES[lowered]]

    path = Path(spec)
    if path.is_file():
        colors: list[tuple[int, int, int]] = []
        text = path.read_text(encoding="utf-8")
        if path.suffix.lower() == ".json":
            data = json.loads(text)
            if isinstance(data, list):
                for item in data:
                    colors.append(parse_hex_color(str(item)))
        else:
            for line in text.splitlines():
                line = line.strip()
                if not line or line.startswith("#") and len(line) not in (4, 7):
                    continue
                if line.startswith("//") or line.startswith("GIMP"):
                    continue
                token = line.split()[0]
                if token.startswith("#") or len(token) in (6, 3):
                    try:
                        colors.append(parse_hex_color(token))
                    except ValueError:
                        continue
        if not colors:
            raise ValueError(f"No valid hex colors found in palette file '{path}'.")
        return colors

    raw_items = [item.strip() for item in spec.split(",") if item.strip()]
    if not raw_items:
        raise ValueError("Empty palette specification.")
    return [parse_hex_color(item) for item in raw_items]


def slice_strip(image: "Image.Image", frame_count: int) -> list["Image.Image"]:
    """Splits a horizontal spritesheet strip into an equal number of frames."""
    if frame_count <= 1:
        return [image]
    w, h = image.size
    frame_w = w // frame_count
    if frame_w <= 0:
        raise ValueError(f"Image width {w} is too small to slice into {frame_count} frames.")
    return [
        image.crop((i * frame_w, 0, (i + 1) * frame_w, h))
        for i in range(frame_count)
    ]


def remove_background(
    img: "Image.Image",
    bg_color: tuple[int, int, int] | None,
    tolerance: int,
    despill: bool = True,
) -> "Image.Image":
    rgba = img.convert("RGBA")
    if bg_color is None:
        return rgba

    br, bg, bb = bg_color
    tol_sq = tolerance * tolerance * 3
    is_green_key = bg > 200 and br < 60 and bb < 60
    pixels = rgba.load()
    width, height = rgba.size

    for y in range(height):
        for x in range(width):
            r, g, b, a = pixels[x, y]
            if a == 0:
                continue
            dr = r - br
            dg = g - bg
            db = b - bb
            if (dr * dr + dg * dg + db * db) <= tol_sq:
                pixels[x, y] = (0, 0, 0, 0)
            elif is_green_key and g > 130 and (g - max(r, b)) > 55:
                # Key out JPEG-compressed neon-green fringe pixels around outlines
                pixels[x, y] = (0, 0, 0, 0)
            elif despill and is_green_key and g > max(r, b) + 18:
                # Suppress green spill on surviving outline pixels
                pixels[x, y] = (r, max(r, b), b, a)
    return rgba


def quantize_to_palette(
    img: "Image.Image",
    palette: list[tuple[int, int, int]],
) -> "Image.Image":
    rgba = img.convert("RGBA")
    pixels = rgba.load()
    width, height = rgba.size
    cache: dict[tuple[int, int, int], tuple[int, int, int]] = {}

    for y in range(height):
        for x in range(width):
            r, g, b, a = pixels[x, y]
            if a < 128:
                pixels[x, y] = (0, 0, 0, 0)
                continue
            key = (r, g, b)
            mapped = cache.get(key)
            if mapped is None:
                best_color = palette[0]
                best_dist = math.inf
                for pr, pg, pb in palette:
                    dist = (r - pr) ** 2 + (g - pg) ** 2 + (b - pb) ** 2
                    if dist < best_dist:
                        best_dist = dist
                        best_color = (pr, pg, pb)
                cache[key] = best_color
                mapped = best_color
            pixels[x, y] = (mapped[0], mapped[1], mapped[2], 255)
    return rgba


def clean_faint_alpha(img: "Image.Image", min_alpha: int = 16) -> "Image.Image":
    """Zero out near-invisible alpha noise (e.g. AI PNG fringe with alpha 1..15)."""
    rgba = img.convert("RGBA")
    pixels = rgba.load()
    width, height = rgba.size
    for y in range(height):
        for x in range(width):
            r, g, b, a = pixels[x, y]
            if a < min_alpha:
                pixels[x, y] = (0, 0, 0, 0)
    return rgba


def threshold_alpha(img: "Image.Image", threshold: int = 128) -> "Image.Image":
    """Snap semi-transparent sprite edges to crisp binary alpha (0 or 255)."""
    if threshold <= 0:
        return img
    rgba = img.convert("RGBA")
    pixels = rgba.load()
    width, height = rgba.size
    for y in range(height):
        for x in range(width):
            r, g, b, a = pixels[x, y]
            if a < threshold:
                pixels[x, y] = (0, 0, 0, 0)
            else:
                pixels[x, y] = (r, g, b, 255)
    return rgba


def downsample_pixel_grid(img: "Image.Image", block_size: int) -> "Image.Image":
    """Downscale an upscaled pixel-art image by an exact integer block factor.

    Samples the inner core of each block (avoiding 1px compression/anti-aliasing
    artifacts at block borders) and picks the median opaque color when at least
    half the core pixels are opaque, preserving crisp 1:1 native pixel art with
    zero mixels.
    """
    rgba = img.convert("RGBA")
    w, h = rgba.size
    out_w = w // block_size
    out_h = h // block_size
    out = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    src_px = rgba.load()
    dst_px = out.load()

    # Use inner core of each block to avoid border JPEG/AA bleed
    margin = block_size // 4 if block_size >= 4 else 0
    offsets = range(margin, block_size - margin) if block_size - 2 * margin > 0 else range(block_size)
    core_count = len(offsets) * len(offsets)

    for oy in range(out_h):
        by = oy * block_size
        for ox in range(out_w):
            bx = ox * block_size
            rs: list[int] = []
            gs: list[int] = []
            bs: list[int] = []
            for dy in offsets:
                for dx in offsets:
                    r, g, b, a = src_px[bx + dx, by + dy]
                    if a >= 128:
                        rs.append(r)
                        gs.append(g)
                        bs.append(b)
            if len(rs) * 2 >= core_count and rs:
                rs.sort()
                gs.sort()
                bs.sort()
                mid = len(rs) // 2
                dst_px[ox, oy] = (rs[mid], gs[mid], bs[mid], 255)
            else:
                dst_px[ox, oy] = (0, 0, 0, 0)
    return out


def resample_image(
    img: "Image.Image",
    target_size: tuple[int, int],
    resample_mode: str = "auto",
) -> "Image.Image":
    """Resize using pixel-art-aware grid sampling or clean area/Lanczos filtering."""
    src_w, src_h = img.size
    dst_w, dst_h = target_size
    if (src_w, src_h) == (dst_w, dst_h):
        return img.copy()

    is_exact_grid = (
        src_w > dst_w
        and src_h > dst_h
        and src_w % dst_w == 0
        and src_h % dst_h == 0
        and (src_w // dst_w) == (src_h // dst_h)
    )

    if resample_mode == "grid":
        if is_exact_grid:
            return downsample_pixel_grid(img, src_w // dst_w)
        return img.resize((dst_w, dst_h), Image.Resampling.BOX)
    if resample_mode == "nearest":
        return img.resize((dst_w, dst_h), Image.Resampling.NEAREST)
    if resample_mode == "box":
        return img.resize((dst_w, dst_h), Image.Resampling.BOX)
    if resample_mode == "lanczos":
        return img.resize((dst_w, dst_h), Image.Resampling.LANCZOS)

    # "auto": exact integer block downsample when dimensions match a grid,
    # otherwise clean LANCZOS downscaling (avoids NEAREST aliasing / dropped outlines).
    if is_exact_grid:
        return downsample_pixel_grid(img, src_w // dst_w)
    return img.resize((dst_w, dst_h), Image.Resampling.LANCZOS)


def process_sprite(
    img: "Image.Image",
    target_size: tuple[int, int],
    bg_spec: str,
    tolerance: int,
    align: str,
    palette: list[tuple[int, int, int]] | None,
    padding: int = 0,
    resample_mode: str = "auto",
    alpha_threshold: int = 128,
) -> "Image.Image":
    bg_color = parse_bg_color(bg_spec, img)
    cleaned = remove_background(img, bg_color, tolerance)
    if bg_spec.strip().lower() not in ("none", "off", "") or cleaned.getchannel("A").getextrema()[0] < 255:
        cleaned = clean_faint_alpha(cleaned)

    target_w, target_h = target_size
    has_transparency = cleaned.getchannel("A").getextrema()[0] < 255

    if align == "none":
        resized = resample_image(cleaned, (target_w, target_h), resample_mode)
        if has_transparency and alpha_threshold > 0:
            resized = threshold_alpha(resized, alpha_threshold)
        if palette:
            resized = quantize_to_palette(resized, palette)
        return resized

    # In explicit "grid" mode, if the full frame is an exact integer multiple of
    # target_size, downsample on the native pixel grid first so 1:1 native pixel
    # art is preserved before integer-pixel alignment (no fractional rescaling!).
    src_w, src_h = cleaned.size
    is_exact_grid = (
        resample_mode == "grid"
        and src_w > target_w
        and src_h > target_h
        and src_w % target_w == 0
        and src_h % target_h == 0
        and (src_w // target_w) == (src_h // target_h)
    )
    if is_exact_grid:
        grid_img = downsample_pixel_grid(cleaned, src_w // target_w)
        bbox = grid_img.getbbox()
        canvas = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
        if bbox is None:
            return canvas
        cropped = grid_img.crop(bbox)
        cw, ch = cropped.size
        avail_w = max(1, target_w - padding * 2)
        avail_h = max(1, target_h - padding * 2)
        if cw <= avail_w and ch <= avail_h:
            resized = cropped
            new_w, new_h = cw, ch
        else:
            scale = min(avail_w / cw, avail_h / ch)
            new_w = max(1, int(round(cw * scale)))
            new_h = max(1, int(round(ch * scale)))
            resized = cropped.resize((new_w, new_h), Image.Resampling.BOX)
            if alpha_threshold > 0:
                resized = threshold_alpha(resized, alpha_threshold)
    else:
        bbox = cleaned.getbbox()
        canvas = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
        if bbox is None:
            return canvas

        cropped = cleaned.crop(bbox)
        cw, ch = cropped.size
        avail_w = max(1, target_w - padding * 2)
        avail_h = max(1, target_h - padding * 2)

        scale = min(avail_w / cw, avail_h / ch)
        new_w = max(1, int(round(cw * scale)))
        new_h = max(1, int(round(ch * scale)))

        resized = resample_image(cropped, (new_w, new_h), resample_mode)
        if has_transparency and alpha_threshold > 0:
            resized = threshold_alpha(resized, alpha_threshold)

    if palette:
        resized = quantize_to_palette(resized, palette)

    if align == "bottom-center":
        paste_x = (target_w - new_w) // 2
        paste_y = target_h - padding - new_h
    elif align == "center":
        paste_x = (target_w - new_w) // 2
        paste_y = (target_h - new_h) // 2
    else:
        raise ValueError(f"Unsupported align mode: {align}")

    canvas.paste(resized, (paste_x, paste_y), resized)
    return canvas


def pack_spritesheet(
    frames: list[tuple[str, "Image.Image"]],
    target_size: tuple[int, int],
) -> tuple["Image.Image", dict[str, object]]:
    frame_w, frame_h = target_size
    count = len(frames)
    sheet = Image.new("RGBA", (frame_w * count, frame_h), (0, 0, 0, 0))
    manifest_frames: list[dict[str, object]] = []

    for idx, (name, frame_img) in enumerate(frames):
        x = idx * frame_w
        sheet.paste(frame_img, (x, 0), frame_img)
        manifest_frames.append(
            {
                "name": name,
                "index": idx,
                "x": x,
                "y": 0,
                "width": frame_w,
                "height": frame_h,
            }
        )

    manifest: dict[str, object] = {
        "frameWidth": frame_w,
        "frameHeight": frame_h,
        "frameCount": count,
        "align": "bottom-center",
        "frames": manifest_frames,
    }
    return sheet, manifest


def collect_input_files(input_path: Path) -> list[Path]:
    exts = {".png", ".jpg", ".jpeg", ".webp", ".bmp"}
    if input_path.is_file():
        return [input_path]
    if input_path.is_dir():
        files = sorted(
            p for p in input_path.iterdir()
            if p.is_file() and p.suffix.lower() in exts
        )
        if not files:
            raise FileNotFoundError(f"No image files found in '{input_path}'.")
        return files
    raise FileNotFoundError(f"Input path does not exist: '{input_path}'.")


def run_self_test() -> int:
    require_pillow()
    with tempfile.TemporaryDirectory(prefix="gifteds_sprite_test_") as tmp:
        tmp_dir = Path(tmp)
        raw_dir = tmp_dir / "raw"
        raw_dir.mkdir(parents=True, exist_ok=True)

        # Generate two synthetic 256x256 character frames on a magenta chroma background
        for frame_idx, arm_offset in enumerate((0, 12)):
            img = Image.new("RGBA", (256, 256), (255, 0, 255, 255))
            draw = ImageDraw.Draw(img)
            # Cloak/body
            draw.rectangle([96, 60, 160, 190], fill=(28, 37, 65, 255))
            # Cyan capacitor glow
            draw.rectangle([108, 125, 148, 140], fill=(0, 245, 212, 255))
            # Head
            draw.ellipse([108, 24, 148, 64], fill=(224, 251, 252, 255))
            # Legs (feet at y=228)
            draw.rectangle([104, 190, 120, 228], fill=(11, 19, 43, 255))
            draw.rectangle([136, 190, 152, 228], fill=(11, 19, 43, 255))
            # Animated arm
            draw.rectangle(
                [160, 80 + arm_offset, 188, 100 + arm_offset],
                fill=(91, 192, 190, 255),
            )
            img.save(raw_dir / f"kael_idle_{frame_idx}.png")

        palette = load_palette("kael")
        files = collect_input_files(raw_dir)
        processed: list[tuple[str, Image.Image]] = []
        for f in files:
            with Image.open(f) as src:
                out = process_sprite(
                    src,
                    target_size=(64, 64),
                    bg_spec="#ff00ff",
                    tolerance=18,
                    align="bottom-center",
                    palette=palette,
                    padding=2,
                )
                processed.append((f.stem, out))

        sheet, manifest = pack_spritesheet(processed, (64, 64))
        sheet_path = tmp_dir / "kael_sheet.png"
        manifest_path = tmp_dir / "kael_sheet.json"
        sheet.save(sheet_path)
        manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")

        # Validate outputs
        assert sheet.size == (128, 64), f"Expected 128x64 sheet, got {sheet.size}"
        assert manifest["frameCount"] == 2
        # Verify background was keyed out (top-left pixel must be transparent)
        assert sheet.getpixel((0, 0))[3] == 0, "Top-left background pixel was not keyed out!"
        # Verify bottom-center alignment (feet should sit near y = 64 - 2 - 1 = 61)
        frame0_bbox = processed[0][1].getbbox()
        assert frame0_bbox is not None and frame0_bbox[3] == 62, (
            f"Expected bottom-aligned foot y2=62, got {frame0_bbox}"
        )

        print(
            "SELF-TEST PASSED: generated 2 synthetic 256x256 frames -> "
            "keyed #ff00ff -> downscaled Nearest-Neighbor to 64x64 -> "
            "bottom-center aligned -> quantized to 'kael' palette -> "
            f"packed 128x64 sheet + manifest ({manifest['frameCount']} frames)."
        )
    return 0


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="GIFTEDS AI-Native Pixel Art Sprite Pipeline CLI"
    )
    parser.add_argument(
        "-i", "--input",
        type=Path,
        help="Input image file or directory of frames.",
    )
    parser.add_argument(
        "-o", "--output",
        type=Path,
        help="Output image file (or directory when processing multiple frames without --pack-sheet).",
    )
    parser.add_argument(
        "--size",
        type=parse_size,
        default=(64, 64),
        help="Target pixel grid WxH (default: 64x64). Example: 32x32 or 64x64.",
    )
    parser.add_argument(
        "--bg-color",
        default="auto",
        help="Background color to key out: 'auto' (top-left pixel), '#RRGGBB', 'R,G,B', or 'none' (default: auto).",
    )
    parser.add_argument(
        "--tolerance",
        type=int,
        default=24,
        help="Color distance tolerance per channel for background removal (default: 24).",
    )
    parser.add_argument(
        "--align",
        choices=("bottom-center", "center", "none"),
        default="bottom-center",
        help="Sprite anchor alignment inside target grid (default: bottom-center).",
    )
    parser.add_argument(
        "--padding",
        type=int,
        default=0,
        help="Inner pixel padding around aligned sprite (default: 0).",
    )
    parser.add_argument(
        "--palette",
        default=None,
        help="Optional palette preset ('kael', 'volt', 'valparaiso'), comma-separated hex colors, or palette file.",
    )
    parser.add_argument(
        "--frames",
        type=int,
        default=1,
        help="Slice each input image horizontally into N equal frames before processing (default: 1).",
    )
    parser.add_argument(
        "--resample",
        choices=("auto", "grid", "box", "lanczos", "nearest"),
        default="auto",
        help="Resampling filter: 'auto' (exact integer grid block-sampling when divisible, else LANCZOS), 'grid', 'box', 'lanczos', or 'nearest' (default: auto).",
    )
    parser.add_argument(
        "--alpha-threshold",
        type=int,
        default=128,
        help="Binary alpha threshold (0-255) for crisp sprite edges after resampling; 0 disables (default: 128).",
    )
    parser.add_argument(
        "--pack-sheet",
        action="store_true",
        help="Pack all processed frames horizontally into a single spritesheet PNG + JSON manifest.",
    )
    parser.add_argument(
        "--self-test",
        action="store_true",
        help="Generate synthetic test frames and validate the full pipeline.",
    )
    return parser


def main(argv: Iterable[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(list(argv) if argv is not None else None)

    if args.self_test:
        return run_self_test()

    require_pillow()

    if not args.input or not args.output:
        parser.error("--input and --output are required unless --self-test is used.")

    palette = load_palette(args.palette) if args.palette else None
    input_files = collect_input_files(args.input)

    processed_frames: list[tuple[str, Image.Image]] = []
    for path in input_files:
        with Image.open(path) as src:
            sliced = slice_strip(src, args.frames)
            for idx, frame_src in enumerate(sliced):
                out_img = process_sprite(
                    frame_src,
                    target_size=args.size,
                    bg_spec=args.bg_color,
                    tolerance=args.tolerance,
                    align=args.align,
                    palette=palette,
                    padding=args.padding,
                    resample_mode=args.resample,
                    alpha_threshold=args.alpha_threshold,
                )
                frame_name = f"{path.stem}_{idx}" if len(sliced) > 1 else path.stem
                processed_frames.append((frame_name, out_img))

    should_pack = args.pack_sheet or (
        len(processed_frames) > 1 and args.output.suffix.lower() in (".png", ".webp", ".bmp")
    )

    if should_pack:
        sheet, manifest = pack_spritesheet(processed_frames, args.size)
        args.output.parent.mkdir(parents=True, exist_ok=True)
        sheet.save(args.output)
        manifest_path = args.output.with_suffix(".json")
        manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
        print(f"Packed {len(processed_frames)} frames -> {args.output} (+ {manifest_path.name})")
        return 0

    if len(processed_frames) == 1 and args.output.suffix.lower() in (".png", ".webp", ".bmp"):
        args.output.parent.mkdir(parents=True, exist_ok=True)
        processed_frames[0][1].save(args.output)
        print(f"Saved {args.output}")
        return 0

    args.output.mkdir(parents=True, exist_ok=True)
    for name, frame_img in processed_frames:
        out_file = args.output / f"{name}.png"
        frame_img.save(out_file)
    print(f"Saved {len(processed_frames)} frames -> {args.output}/")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
