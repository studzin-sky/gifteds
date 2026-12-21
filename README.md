# GIFTEDS — A Nordic-Industrial Roguelike

**GIFTEDS** is a 2D pixel-art action-platformer roguelike with 1–4 player couch co-op, built code-first in **C# / .NET 10** with **MonoGame**, **LDtk**, and an **AI-native CLI sprite pipeline**.

> Ordinary people from around the world who awakened elemental Gifts are recruited into an isolated Svalbard arctic bunker—guided by **M.I.M.I.R. ("Mimor")**, an air-gapped rogue AI—to fight rogue Omniks and their cyborg Puppeteers.

---

## Current Status (Vertical Slice v0.1)

- **Svalbard Bunker Main Menu & Select Hero Screen:** Animated floating **Mimor** hologram, custom metallic banner & button graphics, riveted-steel 3×2 roster picker (`KAEL`, `VOLT`, `MAGMA`, 2× `LOCKED`), `START GAME`, `PRACTICE`, `SETTINGS` (placeholder), and in-game Pause menu.
- **Procedural Biomes & Playable Arenas:**
  - **Valparaíso Port (`START GAME`):** Dead Cells–style seeded procedural biome generator (`BiomeGenerator`) combining an upgradable JSON ruleset (`Content/Biomes/valparaiso.ruleset.json`), extensible `IBiomeRule` validation, and a 10-room LDtk 1.5.3 template pool (`Content/Maps/valparaiso_biome.ldtk`) stitched into a unified `TileMap` with a top-right **Minimap HUD** and live `F5` seed reroll. Rendered with a Pacific dusk parallax backdrop, auto-tiled `16×16` Valparaíso tileset (`Content/Tilesets/valparaiso_tileset.png`), and sprite-animated **Vektor** (Puppeteer boss), **Strider** & **Bastion** Omniks, and **GeneratorNodes**.
  - **Svalbard Practice Range (`PRACTICE`):** Enemy-free movement, jump, drop-through, and combat sandbox for testing any unlocked hero.
- **Playable Heroes & Combat:**
  - **Kael (Water):** *Hydro-Cięcie* (cuts Puppeteer tethers), *Wodny Zryw*, *Gejzer*, *Wir Pływu*, Ultimate *Przypływ* — full pixel-art sprite set (`idle`, `run`, `jump`, `attack`).
  - **Magma — Lucia Greco (Fire / Sicily, Etna):** Glass-cannon rushdown with *Ciśnienie Termiczne* (Thermal Pressure passive: consecutive attacks/dashes boost damage up to +40% and speed +20%, leaving scorching ash at max heat at the cost of +25% incoming damage), *Ognista Iskra*, *Zapłon*, *Wybuch Magmy*, *Płonąca Tarcza*, Ultimate *Inferno* — full pixel-art sprite set (`idle`, `run`, `jump`, `attack`).
  - **Volt / Hanka (Electricity):** *Drenaż Mocy*, *Przeskok / Fade*, *Spięcie*, Ultimate *Przeciążenie (EMP)* — full pixel-art sprite set (`idle`, `run`, `jump`, `attack`), selectable on the **Select Hero** screen or joins as P2 with a 2nd gamepad / `F2`.
  - **Assist System (`LB`/`RB`)**, **7 Elemental Reactions**, **Capacitor Mods**, and **1–4 player co-op** (dynamic zoom camera, 2 s revive, 2 s catch-up teleport).

---

## Quick Start

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/) (`sudo pacman -S dotnet-sdk` on Arch/Omarchy)
- Python 3 + Pillow (`pip install pillow`) for the optional sprite CLI tools

### Build, Test & Run
```bash
# Restore, build, and run unit tests
dotnet restore Gifteds.sln
dotnet build Gifteds.sln --no-restore
dotnet test tests/Gifteds.Tests/Gifteds.Tests.csproj --no-restore

# Launch Linux DesktopGL build
dotnet run --project src/Gifteds.DesktopGL
```

---

## Controls

| Action | Gamepad (1–4) | Keyboard P1 | Keyboard P2 (`F2` to toggle) |
| :--- | :--- | :--- | :--- |
| Move | Left Stick / D-Pad | `A` / `D` (`W` / `S` menu) | `Left` / `Right` |
| Jump / Drop-through | `A` / Down or Down + `A` | `Space` / `S` or `S` + `Space` (hold `S` to dive) | `RShift` / `Down` |
| Primary Attack | `X` | `J` | `Numpad 1` / `O` |
| Dash / Fade | `B` | `K` | `Numpad 2` / `P` |
| Special 1 / Special 2 | `Y` / `RT` | `L` / `U` | `Numpad 3` / `Numpad 4` |
| Ultimate | `LT + RT` or `R3` | `I` | `Numpad 5` |
| Assists (Left / Right) | `LB` / `RB` | `Q` / `E` | `Numpad 6` / `Numpad 0` |
| Reroll Biome Seed | — | `F5` (in-run) | — |
| Pause / Back | `Start` / `B` | `Esc` | `Esc` |

---

## AI-Native Sprite Pipeline

Raw chroma-key (`#00FF00`) sprite strips and pixel-art portraits are converted into clean, bottom-center aligned MonoGame spritesheets + JSON manifests with zero `.xnb` Content Pipeline friction. The game renders at **`960×540`** virtual resolution (`2.0×` world camera zoom, integer-snapped) so every asset draws at exact **`1:1`** or **`2:1`** integer scale:

- **Portraits & Mimor mascot:** `128×128` (exact integer block-grid downsample from `1024×1024`)
- **Heroes, Strider Omniks & Generators:** `64×64` (`32` world units × `2×` zoom = `64×64` `1:1`)
- **Bastion Omniks & Vektor Boss:** `96×96` (`48` world units × `2×` zoom = `96×96` `1:1`)
- **Menu & Biome Backdrops:** `960×540` (`1:1`)

```bash
# Slice a 4-frame hero strip, remove #00FF00 + green spill, align feet, and pack
python3 tools/sprite_pipeline.py \
  -i raw_assets/kael/kael_run.jpeg \
  -o Content/Sprites/kael_run.png \
  --frames 4 --size 64x64 --bg-color "#00FF00" --tolerance 45 --padding 1 --resample lanczos

# Exact integer pixel-grid downsample for 1024x1024 -> 128x128 portraits (zero mixels)
python3 tools/sprite_pipeline.py \
  -i raw_assets/portraits/portrait_kael.png \
  -o Content/Sprites/portrait_kael.png \
  --size 128x128 --resample grid

# Self-test the sprite pipeline
python3 tools/sprite_pipeline.py --self-test

# Optional Gemini CLI generator wrapper (requires GEMINI_API_KEY + google-genai)
python3 tools/sprite_gen.py --character volt --anim idle --dry-run
```

Drop any `<hero>_<anim>.png` into `Content/Sprites/` and `GameRenderer` loads it automatically at startup.

---

## Project Structure

```text
├── src/
│   ├── Gifteds.Core/          # Shared NativeAOT-ready engine, physics, combat, LDtk loader, renderer
│   ├── Gifteds.DesktopGL/     # Linux / Omarchy launcher
│   └── Gifteds.WindowsDX12/   # Windows / Xbox GDK launcher (PublishAot-ready)
├── tests/Gifteds.Tests/       # xUnit tests (LDtk loader, physics, elemental reactions, boss AI)
├── Content/
│   ├── Biomes/                # Upgradable biome ruleset JSONs (valparaiso.ruleset.json)
│   ├── Maps/                  # LDtk 1.5.3 room pools & arenas (valparaiso_biome.ldtk)
│   ├── Sprites/               # Processed PNG spritesheets, backdrops, portraits & manifests
│   └── Tilesets/              # Pixel-perfect 16x16 biome tilesets (valparaiso_tileset.png)
├── tools/                     # CLI sprite_pipeline.py, sprite_gen.py, build_valparaiso_tileset.py, characters.json
└── .github/workflows/ci.yml   # Linux DesktopGL + Windows DX12 / NativeAOT CI
```

---

## Roadmap
- [x] NativeAOT-ready MonoGame solution (`Core`, `DesktopGL`, `WindowsDX12`, `Tests`, CI)
- [x] Valparaíso LDtk arena, physics solver, 1–4 player input, co-op camera
- [x] Playable Kael & Volt movesets, 7 elemental reactions, Vektor Puppeteer boss AI
- [x] Svalbard Main Menu with animated Mimor + Practice Range
- [x] Kael, Volt, and Magma full 4-anim spritesheets + `128×128` portraits & `SELECT HERO` screen
- [x] Dead Cells–style procedural biome generator (`BiomeGenerator`, JSON rulesets, `IBiomeRule`, Minimap HUD, `F5` seed reroll)
- [x] Valparaíso `16×16` auto-tiled tileset, parallax dusk harbor backdrop, Omnik & Vektor sprites, platform dive-down
- [x] `960×540` HD pixel-art virtual resolution, integer-snapped `2.0×` camera, and grid-aware `1:1` sprite pipeline
- [ ] Playable **Erda** (Earth) and **Vind** (Air) movesets & sprites (unlock remaining 2 roster slots)
- [ ] Svalbard Hub (M.I.M.I.R. upgrades & Earth holomap biome selector)
- [ ] **Sektor Śląsk** procedural biome + Xbox GDK packaging
