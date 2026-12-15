#!/usr/bin/env python3
"""
GIFTEDS — CLI AI Sprite Strip Generator + Pipeline Wrapper

Reads character and animation definitions from tools/characters.json, calls
Google Gemini image generation (via `google-genai` and GEMINI_API_KEY) with an
optional reference image for visual consistency, saves the raw strip under
raw_assets/<character>/<anim>_raw.png, and immediately processes it through
tools/sprite_pipeline.py into Content/Sprites/<character>_<anim>.png (+ .json).

Usage examples:
  python3 tools/sprite_gen.py --character volt --anim idle --dry-run
  GEMINI_API_KEY=... python3 tools/sprite_gen.py --character volt --anim idle
  GEMINI_API_KEY=... python3 tools/sprite_gen.py --character volt --all
"""

from __future__ import annotations

import argparse
import json
import os
import subprocess
import sys
from pathlib import Path

ROOT_DIR = Path(__file__).resolve().parent.parent
DEFAULT_CONFIG = ROOT_DIR / "tools" / "characters.json"
PIPELINE_SCRIPT = ROOT_DIR / "tools" / "sprite_pipeline.py"


def build_prompt(description: str, action: str, frames: int) -> str:
    return (
        f"2D side-view pixel art game spritesheet strip of {description}. "
        f"Action: {action}. "
        f"Layout: exactly {frames} evenly spaced frames arranged in a single horizontal row "
        f"inside equal-width cells from left to right, consistent character proportions and foot baseline. "
        f"Background: solid flat pure chroma-key green (#00FF00) with zero gradients, zero ground shadows, "
        f"zero particles or VFX effects, zero text or borders. Crisp dark pixel outlines."
    )


def generate_strip(
    prompt: str,
    aspect_ratio: str,
    ref_image_path: Path | None,
    output_raw_path: Path,
    model_name: str,
) -> None:
    try:
        from google import genai
        from google.genai import types
    except ImportError:
        print(
            "Error: google-genai package is not installed.\n"
            "Install it with: pip install google-genai",
            file=sys.stderr,
        )
        sys.exit(2)

    api_key = os.environ.get("GEMINI_API_KEY")
    if not api_key:
        print(
            "Error: GEMINI_API_KEY environment variable is not set.",
            file=sys.stderr,
        )
        sys.exit(2)

    client = genai.Client(api_key=api_key)
    contents: list[object] = [prompt]

    if ref_image_path and ref_image_path.is_file():
        from PIL import Image

        contents.append(Image.open(ref_image_path))
        print(f"Using reference image: {ref_image_path}")

    response = client.models.generate_content(
        model=model_name,
        contents=contents,
        config=types.GenerateContentConfig(
            response_modalities=["IMAGE"],
            image_config=types.ImageConfig(aspect_ratio=aspect_ratio),
        ),
    )

    output_raw_path.parent.mkdir(parents=True, exist_ok=True)
    for part in response.candidates[0].content.parts:
        if getattr(part, "inline_data", None) and part.inline_data.data:
            output_raw_path.write_bytes(part.inline_data.data)
            print(f"Saved raw strip -> {output_raw_path}")
            return

    raise RuntimeError("Gemini response did not contain an image payload.")


def run_pipeline(
    raw_path: Path,
    out_path: Path,
    frames: int,
    size: str,
    tolerance: int,
) -> None:
    cmd = [
        sys.executable,
        str(PIPELINE_SCRIPT),
        "-i",
        str(raw_path),
        "-o",
        str(out_path),
        "--frames",
        str(frames),
        "--size",
        size,
        "--bg-color",
        "#00FF00",
        "--tolerance",
        str(tolerance),
        "--padding",
        "1",
    ]
    print("Running pipeline:", " ".join(cmd))
    subprocess.run(cmd, check=True)


def main() -> int:
    parser = argparse.ArgumentParser(
        description="GIFTEDS AI Sprite Strip Generator + Pipeline Wrapper"
    )
    parser.add_argument("--config", type=Path, default=DEFAULT_CONFIG)
    parser.add_argument("-c", "--character", required=True, help="Character key in characters.json (e.g. volt, kael)")
    parser.add_argument("-a", "--anim", help="Animation name (e.g. idle, run, jump, drain)")
    parser.add_argument("--all", action="store_true", help="Generate all animations for the character")
    parser.add_argument("--model", default="gemini-2.5-flash-image", help="Gemini image model name")
    parser.add_argument("--tolerance", type=int, default=45, help="Chroma-key tolerance passed to sprite_pipeline.py")
    parser.add_argument("--dry-run", action="store_true", help="Print prompt & commands without calling the API")
    args = parser.parse_args()

    if not args.anim and not args.all:
        parser.error("Specify either --anim <name> or --all.")

    data = json.loads(args.config.read_text(encoding="utf-8"))
    if args.character not in data:
        available = ", ".join(sorted(data.keys()))
        parser.error(f"Unknown character '{args.character}'. Available: {available}")

    char_cfg = data[args.character]
    anims = char_cfg["animations"]
    target_anims = list(anims.keys()) if args.all else [args.anim]
    for anim_name in target_anims:
        if anim_name not in anims:
            available = ", ".join(sorted(anims.keys()))
            parser.error(f"Unknown animation '{anim_name}' for '{args.character}'. Available: {available}")

    ref_rel = char_cfg.get("reference_image")
    ref_path = (ROOT_DIR / ref_rel) if ref_rel else None
    size = char_cfg.get("size", "64x64")

    for anim_name in target_anims:
        anim_cfg = anims[anim_name]
        frames = int(anim_cfg["frames"])
        aspect = anim_cfg.get("aspect", f"{frames}:1")
        prompt = build_prompt(char_cfg["description"], anim_cfg["action"], frames)

        raw_path = ROOT_DIR / "raw_assets" / args.character / f"{anim_name}_raw.png"
        out_path = ROOT_DIR / "Content" / "Sprites" / f"{args.character}_{anim_name}.png"

        print(f"\n=== {args.character}:{anim_name} ({frames} frames, aspect {aspect}) ===")
        print(f"Prompt: {prompt}")
        print(f"Ref:    {ref_path} (exists={bool(ref_path and ref_path.is_file())})")
        print(f"Raw:    {raw_path}")
        print(f"Out:    {out_path}")

        if args.dry_run:
            continue

        generate_strip(prompt, aspect, ref_path, raw_path, args.model)
        run_pipeline(raw_path, out_path, frames, size, args.tolerance)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
