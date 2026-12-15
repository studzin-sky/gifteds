# GIFTEDS — AI-Native Sprite Asset Pipeline (`tools/`)

CLI tooling for transforming raw AI-generated sprite frames, tiles, and props into clean, pixel-grid-aligned assets for **MonoGame** and **LDtk** (see GDD Section 7).

## Requirements

- **Python 3.10+**
- **Pillow** (`pip install pillow`)

## `sprite_pipeline.py`

### Features
- **Chroma-key / Solid Background Removal** (`--bg-color`, `--tolerance`): Removes solid backgrounds (`auto` samples the top-left pixel, or pass `#RRGGBB` / `R,G,B` / `none`).
- **Nearest-Neighbor Downscaling** (`--size WxH`): Crops tight to the subject and scales with `NEAREST` resampling to preserve crisp pixel edges (e.g., `64x64` for characters, `32x32` or `16x16` for tiles).
- **Bottom-Center Foot Alignment** (`--align bottom-center`): Anchors every frame's bounding box to the exact same bottom-center baseline so character feet never jitter between animation frames.
- **Palette Quantization** (`--palette`): Snaps colors to a cohesive palette (`kael`, `volt`, `valparaiso` built-in presets, comma-separated hex list, or `.txt`/`.gpl`/`.json` palette file).
- **Horizontal Spritesheet Packing** (`--pack-sheet`): Packs a directory of frames into a single horizontal PNG sheet and emits a companion `.json` frame manifest.

### Examples

Run the built-in synthetic self-test:
```bash
python3 tools/sprite_pipeline.py --self-test
```

Process a single raw character frame into a `64x64` bottom-aligned sprite:
```bash
python3 tools/sprite_pipeline.py -i raw_kael.png -o kael_idle.png --size 64x64 --bg-color auto --tolerance 24
```

Process a directory of animation frames, enforce the `volt` palette, and pack into a spritesheet + JSON manifest:
```bash
python3 tools/sprite_pipeline.py -i raw_volt_run/ -o Content/Sprites/volt_run.png --size 64x64 --bg-color "#00ff00" --palette volt --pack-sheet
```
