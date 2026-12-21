# GIFTEDS — AI-Native Sprite Asset Pipeline (`tools/`)

CLI tooling for transforming raw AI-generated sprite frames, tiles, and props into clean, pixel-grid-aligned assets for **MonoGame** and **LDtk** (see GDD Section 7).

## Requirements

- **Python 3.10+**
- **Pillow** (`pip install pillow`)

## `sprite_pipeline.py`

### Features
- **Chroma-key / Solid Background Removal** (`--bg-color`, `--tolerance`): Removes solid backgrounds (`auto` samples the top-left pixel, or pass `#RRGGBB` / `R,G,B` / `none`).
- **Grid-Aware & Clean Downscaling** (`--size WxH`, `--resample {auto,grid,box,lanczos,nearest}`, `--alpha-threshold`):
  - `grid` (and `auto` when the source divides evenly into the target, e.g., `1024×1024 → 128×128` portraits or `4096×1024 → 512×128` Mimor): performs exact integer block-core median sampling with zero mixels.
  - `lanczos` / `box` (default fallback for non-integer downscales like `1024–1440px` raw frames → `64×64` heroes or `96×96` bosses): downscales cleanly with faint-alpha cleanup and binary alpha thresholding so outlines stay sharp instead of being shredded by blind nearest-neighbor sampling.
  - `nearest`: available explicitly when raw nearest-neighbor scaling is desired.
- **Bottom-Center Foot Alignment** (`--align bottom-center`): Anchors every frame's bounding box to the exact same bottom-center baseline so character feet never jitter between animation frames.
- **Palette Quantization** (`--palette`): Snaps colors to a cohesive palette (`kael`, `volt`, `valparaiso` built-in presets, comma-separated hex list, or `.txt`/`.gpl`/`.json` palette file).
- **Horizontal Spritesheet Packing** (`--pack-sheet`): Packs a directory of frames into a single horizontal PNG sheet and emits a companion `.json` frame manifest.

### Examples

Run the built-in synthetic self-test:
```bash
python3 tools/sprite_pipeline.py --self-test
```

Process a `1024×1024` pixel-art portrait into an exact `128×128` native grid PNG (zero mixels):
```bash
python3 tools/sprite_pipeline.py -i raw_assets/portraits/portrait_kael.png -o Content/Sprites/portrait_kael.png --size 128x128 --resample grid
```

Process a multi-frame horizontal enemy strip into a `96×96`/frame spritesheet + JSON manifest:
```bash
python3 tools/sprite_pipeline.py -i raw_assets/enemies/vektor_idle_raw.jpg -o Content/Sprites/vektor_idle.png --frames 4 --size 96x96 --align bottom-center --padding 1 --resample lanczos
```

Process a single raw character frame into a `64x64` bottom-aligned sprite:
```bash
python3 tools/sprite_pipeline.py -i raw_kael.png -o kael_idle.png --size 64x64 --bg-color auto --tolerance 24 --resample lanczos
```

Process a directory of animation frames, enforce the `volt` palette, and pack into a spritesheet + JSON manifest:
```bash
python3 tools/sprite_pipeline.py -i raw_volt_run/ -o Content/Sprites/volt_run.png --size 64x64 --bg-color "#00ff00" --palette volt --pack-sheet
```
