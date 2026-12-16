# GIFTEDS — A Nordic-Industrial Roguelike

**GIFTEDS** is a 2D pixel-art action-platformer roguelike with 1–4 player couch co-op, built code-first in **C# / .NET 10** with **MonoGame**, **LDtk**, and an **AI-native CLI sprite pipeline**.

> Ordinary people from around the world who awakened elemental Gifts are recruited into an isolated Svalbard arctic bunker—guided by **M.I.M.I.R. ("Mimor")**, an air-gapped rogue AI—to fight rogue Omniks and their cyborg Puppeteers.

---

## Current Status (Vertical Slice v0.1)

- **Svalbard Bunker Main Menu:** Animated floating **Mimor** hologram, custom metallic banner & button graphics, `START GAME`, `PRACTICE`, `SETTINGS` (placeholder), and in-game Pause menu.
- **Playable Arenas:**
  - **Valparaíso Port (`START GAME`):** Loaded from LDtk JSON (`Content/Maps/valparaiso_arena.ldtk`) via NativeAOT-safe `System.Text.Json` Source Generators. Features Puppeteer boss **Vektor** (2-phase amber `Connected` / 5 s red `Autopilot` tether system + Stagger/*Zwarcie*), **Strider** & **Bastion** Omniks, and **GeneratorNodes**.
  - **Svalbard Practice Range (`PRACTICE`):** Enemy-free movement, jump, drop-through, and combat sandbox starting solo as **Kael**.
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
| Jump / Drop-through | `A` / Down + `A` | `Space` / `S` + `Space` | `RShift` |
| Primary Attack | `X` | `J` | `Numpad 1` / `O` |
| Dash / Fade | `B` | `K` | `Numpad 2` / `P` |
| Special 1 / Special 2 | `Y` / `RT` | `L` / `U` | `Numpad 3` / `Numpad 4` |
| Ultimate | `LT + RT` or `R3` | `I` | `Numpad 5` |
| Assists (Left / Right) | `LB` / `RB` | `Q` / `E` | `Numpad 6` / `Numpad 0` |
| Pause / Back | `Start` / `B` | `Esc` | `Esc` |

---

## AI-Native Sprite Pipeline

Raw chroma-key (`#00FF00`) sprite strips are converted into clean, bottom-center aligned `64×64` MonoGame spritesheets + JSON manifests with zero `.xnb` Content Pipeline friction:

```bash
# Slice a 4-frame strip, remove #00FF00 + green spill, align feet, and pack
python3 tools/sprite_pipeline.py \
  -i raw_assets/kael/kael_run.jpeg \
  -o Content/Sprites/kael_run.png \
  --frames 4 --size 64x64 --bg-color "#00FF00" --tolerance 45 --padding 1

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
│   ├── Maps/                  # LDtk arenas (valparaiso_arena.ldtk)
│   └── Sprites/               # Processed PNG spritesheets & manifests
├── tools/                     # CLI sprite_pipeline.py, sprite_gen.py, characters.json
└── .github/workflows/ci.yml   # Linux DesktopGL + Windows DX12 / NativeAOT CI
```

---

## Roadmap
- [x] NativeAOT-ready MonoGame solution (`Core`, `DesktopGL`, `WindowsDX12`, `Tests`, CI)
- [x] Valparaíso LDtk arena, physics solver, 1–4 player input, co-op camera
- [x] Playable Kael & Volt movesets, 7 elemental reactions, Vektor Puppeteer boss AI
- [x] Svalbard Main Menu with animated Mimor + Practice Range
- [x] Kael full spritesheet set + Volt run strip + CLI sprite pipeline
- [ ] Remaining Volt (`idle`, `jump`, `drain`), Omnik, and Vektor sprites
- [ ] Playable **Fia** (Fire), **Erda** (Earth), and **Vind** (Air) movesets & sprites
- [ ] Svalbard Hub (M.I.M.I.R. upgrades & Earth holomap biome selector)
- [ ] Full **Valparaíso** & **Sektor Śląsk** biomes + Xbox GDK packaging
