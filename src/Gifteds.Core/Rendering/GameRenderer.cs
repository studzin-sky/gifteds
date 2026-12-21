using Gifteds.Core.Camera;
using Gifteds.Core.Common;
using Gifteds.Core.Entities;
using Gifteds.Core.World;
using Gifteds.Core.World.Generation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Gifteds.Core.Rendering;

/// <summary>
/// 100% code-first MonoGame renderer for GIFTEDS (960x540 virtual resolution).
/// Uses a runtime-generated 1x1 white pixel texture and <see cref="PixelFont"/> so
/// DesktopGL and WindowsDX12 boot with zero .xnb Content Pipeline dependencies.
/// </summary>
public sealed class GameRenderer : IDisposable
{
    private readonly record struct SpriteStrip(Texture2D Texture, int FrameWidth, int FrameHeight, int FrameCount);

    private readonly Texture2D _pixel;
    private readonly Dictionary<string, SpriteStrip> _sprites = new(StringComparer.OrdinalIgnoreCase);
    private Texture2D? _valparaisoTileset;
    private float _animTime;
    private bool _disposed;

    public GameRenderer(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        _pixel = new Texture2D(graphicsDevice, 1, 1);
        _pixel.SetData([Color.White]);
        Particles = new ParticleSystem();
        LoadSpriteStrips(graphicsDevice);
        LoadTilesets(graphicsDevice);
    }

    private void LoadTilesets(GraphicsDevice graphicsDevice)
    {
        string tilesetPath = Path.Combine(AppContext.BaseDirectory, "Content", "Tilesets", "valparaiso_tileset.png");
        if (!File.Exists(tilesetPath))
            return;

        try
        {
            using FileStream stream = File.OpenRead(tilesetPath);
            _valparaisoTileset = Texture2D.FromStream(graphicsDevice, stream);
        }
        catch
        {
            // Ignore corrupt or missing tileset; procedural tile fallback remains active.
            _valparaisoTileset = null;
        }
    }

    private void LoadSpriteStrips(GraphicsDevice graphicsDevice)
    {
        string spritesDir = Path.Combine(AppContext.BaseDirectory, "Content", "Sprites");
        if (!Directory.Exists(spritesDir))
            return;

        foreach (string pngPath in Directory.EnumerateFiles(spritesDir, "*.png"))
        {
            try
            {
                using FileStream stream = File.OpenRead(pngPath);
                Texture2D tex = Texture2D.FromStream(graphicsDevice, stream);
                int frameH = tex.Height;
                int frameW = frameH > 0 && tex.Width >= frameH && tex.Width % frameH == 0
                    ? frameH
                    : tex.Width;
                int frameCount = Math.Max(1, tex.Width / Math.Max(1, frameW));
                string key = Path.GetFileNameWithoutExtension(pngPath);
                _sprites[key] = new SpriteStrip(tex, frameW, frameH, frameCount);
            }
            catch
            {
                // Ignore corrupt or unsupported files; procedural silhouette fallback remains active.
            }
        }
    }

    private bool TryDrawHeroSprite(SpriteBatch sb, HeroEntity hero, Rectangle bounds, float flash)
    {
        string heroKey = hero.HeroId.ToString().ToLowerInvariant();
        bool isMoving = MathF.Abs(hero.Body.Velocity.X) > 10f;
        bool isAirborne = !hero.Body.IsGrounded;
        bool isAttacking = hero.ActionState is HeroActionState.Attack
            or HeroActionState.Special1
            or HeroActionState.Special2
            or HeroActionState.Ultimate;

        string preferredAnim = hero.IsDraining
            ? "drain"
            : isAttacking
                ? "attack"
                : isAirborne
                    ? "jump"
                    : isMoving
                        ? "run"
                        : "idle";

        SpriteStrip strip;
        bool isRunFallback = false;
        if (!_sprites.TryGetValue($"{heroKey}_{preferredAnim}", out strip))
        {
            if (preferredAnim == "drain" && _sprites.TryGetValue($"{heroKey}_attack", out strip))
            {
                // Use attack/channeling strip when dedicated drain strip is not present
            }
            else if (!_sprites.TryGetValue($"{heroKey}_idle", out strip))
            {
                if (!_sprites.TryGetValue($"{heroKey}_run", out strip))
                    return false;
                isRunFallback = true;
            }
        }

        int frameIndex;
        if (isRunFallback && !isMoving && !isAirborne)
        {
            frameIndex = 0;
        }
        else if (preferredAnim == "jump" && strip.FrameCount >= 2)
        {
            frameIndex = hero.Body.Velocity.Y < 0f ? 0 : 1;
        }
        else
        {
            float fps = preferredAnim switch
            {
                "attack" => 14f,
                "run" => 10f,
                "idle" => 3.5f,
                _ => 6f
            };
            frameIndex = (int)(_animTime * fps) % strip.FrameCount;
        }

        var src = new Rectangle(frameIndex * strip.FrameWidth, 0, strip.FrameWidth, strip.FrameHeight);
        // Draw 64x64 pixel-art frame at 32x32 world units (x2.0 camera zoom = exact 64x64 virtual px = 1:1), anchored bottom-center to feet
        const int drawSize = 32;
        var dest = new Rectangle(
            bounds.Center.X - drawSize / 2,
            bounds.Bottom - drawSize + 1,
            drawSize,
            drawSize);

        SpriteEffects fx = hero.FacingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        sb.Draw(strip.Texture, dest, src, Color.White * flash, 0f, Vector2.Zero, fx, 0f);
        return true;
    }

    public ParticleSystem Particles { get; }

    public void UpdateMenu(float dt)
    {
        _animTime += dt;
    }

    public void DrawMainMenu(SpriteBatch spriteBatch, int selectedIndex, bool showSettings)
    {
        const int w = GameConstants.VirtualWidth;
        const int h = GameConstants.VirtualHeight;

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        // 1. Svalbard bunker background
        if (_sprites.TryGetValue("menu_bg", out SpriteStrip bg))
        {
            spriteBatch.Draw(bg.Texture, new Rectangle(0, 0, w, h), Color.White);
        }
        else
        {
            spriteBatch.Draw(_pixel, new Rectangle(0, 0, w, h), new Color(14, 20, 32));
        }

        // 2. Animated Mimor hologram inside the glass cooling tube (tube center ~368, 114)
        DrawMenuMimorTube(spriteBatch);

        // 3. Left dark translucent panel
        const int panelW = 384;
        const int footerH = 32;
        spriteBatch.Draw(_pixel, new Rectangle(0, 0, panelW, h - footerH), new Color(10, 14, 22, 180));
        spriteBatch.Draw(_pixel, new Rectangle(panelW - 2, 0, 2, h - footerH), new Color(68, 112, 136, 90));

        // 4. GIFTEDS banner graphic (from Content/Sprites/menu_logo.png, exact 2x = 344x108)
        int logoCenterX = panelW / 2;
        if (_sprites.TryGetValue("menu_logo", out SpriteStrip logo))
        {
            int lw = logo.Texture.Width * 2;
            int lh = logo.Texture.Height * 2;
            spriteBatch.Draw(
                logo.Texture,
                new Rectangle(logoCenterX - lw / 2, 48, lw, lh),
                Color.White);
        }
        else
        {
            PixelFont.DrawStringCentered(spriteBatch, _pixel, "GIFTEDS", new Vector2(logoCenterX, 84), new Color(228, 242, 250), 6);
        }

        // 5. Menu buttons (START GAME, PRACTICE, SETTINGS) using menu_btn_selected / menu_btn_normal at exact 2x (304x80 / 304x72)
        string[] items = ["START GAME", "PRACTICE", "SETTINGS"];
        int startY = 212;
        int spacing = 88;

        bool hasSelectedTex = _sprites.TryGetValue("menu_btn_selected", out SpriteStrip selectedBtn);
        bool hasNormalTex = _sprites.TryGetValue("menu_btn_normal", out SpriteStrip normalBtn);

        for (int i = 0; i < items.Length; i++)
        {
            int centerY = startY + i * spacing;
            bool isSelected = i == selectedIndex && !showSettings;

            if (isSelected && hasSelectedTex)
            {
                int bw = selectedBtn.Texture.Width * 2;
                int bh = selectedBtn.Texture.Height * 2;
                spriteBatch.Draw(
                    selectedBtn.Texture,
                    new Rectangle(logoCenterX - bw / 2, centerY - bh / 2, bw, bh),
                    Color.White);
            }
            else if (!isSelected && hasNormalTex)
            {
                int bw = normalBtn.Texture.Width * 2;
                int bh = normalBtn.Texture.Height * 2;
                spriteBatch.Draw(
                    normalBtn.Texture,
                    new Rectangle(logoCenterX - bw / 2, centerY - bh / 2, bw, bh),
                    Color.White);
            }

            Color textColor = isSelected ? new Color(110, 242, 255) : new Color(172, 188, 200);
            int textY = centerY - PixelFont.LineHeight(4) / 2;
            PixelFont.DrawStringCentered(spriteBatch, _pixel, items[i], new Vector2(logoCenterX, textY + 2), new Color(8, 12, 18), 4);
            PixelFont.DrawStringCentered(spriteBatch, _pixel, items[i], new Vector2(logoCenterX, textY), textColor, 4);
        }

        // 6. Settings placeholder modal
        if (showSettings)
        {
            spriteBatch.Draw(_pixel, new Rectangle(0, 0, w, h - footerH), new Color(6, 10, 16, 165));
            int modalW = 488;
            int modalH = 224;
            int mx = (w - modalW) / 2;
            int my = (h - footerH - modalH) / 2;
            spriteBatch.Draw(_pixel, new Rectangle(mx, my, modalW, modalH), new Color(14, 22, 34, 242));
            DrawBracketCorners(spriteBatch, mx, my, modalW, modalH, new Color(76, 224, 255));

            PixelFont.DrawStringCentered(spriteBatch, _pixel, "SETTINGS", new Vector2(w / 2, my + 24), new Color(76, 224, 255), 4);
            spriteBatch.Draw(_pixel, new Rectangle(mx + 32, my + 60, modalW - 64, 2), new Color(64, 112, 136, 150));
            PixelFont.DrawStringCentered(spriteBatch, _pixel, "AUDIO / VIDEO / CONTROLS", new Vector2(w / 2, my + 88), new Color(195, 212, 224), 2);
            PixelFont.DrawStringCentered(spriteBatch, _pixel, "COMING SOON (PLACEHOLDER)", new Vector2(w / 2, my + 116), new Color(138, 162, 178), 2);
            PixelFont.DrawStringCentered(spriteBatch, _pixel, "PRESS [B] OR [ESC] TO RETURN", new Vector2(w / 2, my + 172), new Color(255, 198, 86), 2);
        }

        // 7. Bottom footer bar
        int fy = h - footerH;
        spriteBatch.Draw(_pixel, new Rectangle(0, fy, w, footerH), new Color(8, 12, 18, 224));
        spriteBatch.Draw(_pixel, new Rectangle(0, fy, w, 2), new Color(72, 108, 128, 140));
        PixelFont.DrawString(spriteBatch, _pixel, "[A] SELECT   [B] BACK", new Vector2(20, fy + 10), new Color(172, 192, 206), 2);
        PixelFont.DrawStringRight(spriteBatch, _pixel, "V0.1", new Vector2(w - 20, fy + 10), new Color(148, 170, 186), 2);

        spriteBatch.End();
    }

    public void DrawHeroSelect(SpriteBatch spriteBatch, int selectedSlot, bool isPractice, bool p2Active)
    {
        const int w = GameConstants.VirtualWidth;
        const int h = GameConstants.VirtualHeight;
        const int footerH = 32;

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        // 1. Darkened Svalbard bunker background (960x540 1:1)
        if (_sprites.TryGetValue("menu_bg", out SpriteStrip bg))
        {
            spriteBatch.Draw(bg.Texture, new Rectangle(0, 0, w, h), Color.White);
        }
        else
        {
            spriteBatch.Draw(_pixel, new Rectangle(0, 0, w, h), new Color(14, 20, 30));
        }
        spriteBatch.Draw(_pixel, new Rectangle(0, 0, w, h - footerH), new Color(10, 16, 26, 178));

        // 2. Top header: SELECT HERO + [P1] [P2] badge
        PixelFont.DrawString(spriteBatch, _pixel, "SELECT HERO", new Vector2(34, 26), new Color(10, 16, 24), 4);
        PixelFont.DrawString(spriteBatch, _pixel, "SELECT HERO", new Vector2(32, 24), new Color(218, 236, 248), 4);
        if (isPractice)
        {
            PixelFont.DrawString(spriteBatch, _pixel, "PRACTICE RANGE", new Vector2(316, 34), new Color(110, 232, 255), 2);
        }

        // Top-right [P1] [P2] PRESS START badge
        int pBadgeW = 248;
        int pBadgeH = 36;
        int pBadgeX = w - 32 - pBadgeW;
        int pBadgeY = 20;
        DrawRivetedPanel(spriteBatch, pBadgeX, pBadgeY, pBadgeW, pBadgeH);
        PixelFont.DrawString(spriteBatch, _pixel, "[P1]", new Vector2(pBadgeX + 12, pBadgeY + 11), new Color(92, 236, 255), 2);
        Color p2Color = p2Active ? new Color(255, 194, 72) : new Color(128, 144, 158);
        string p2Text = p2Active ? "[P2] READY" : "[P2] PRESS F2";
        PixelFont.DrawString(spriteBatch, _pixel, p2Text, new Vector2(pBadgeX + 74, pBadgeY + 11), p2Color, 2);

        // 3. Left roster grid panel (3 columns x 2 rows, exact 128x128 1:1 portraits)
        const int cardW = 132;
        const int cardH = 162;
        const int gapX = 18;
        const int gapY = 18;
        const int padX = 18;
        const int padY = 18;
        const int gridPanelX = 32;
        const int gridPanelY = 92;
        const int gridPanelW = padX * 2 + cardW * 3 + gapX * 2; // 468
        const int gridPanelH = padY * 2 + cardH * 2 + gapY;     // 378
        DrawRivetedPanel(spriteBatch, gridPanelX, gridPanelY, gridPanelW, gridPanelH);

        (HeroId? heroId, string name, string portraitKey, Color accent)[] slots =
        [
            (HeroId.Kael,  "KAEL",   "portrait_kael",  new Color(72, 224, 255)),
            (HeroId.Volt,  "VOLT",   "portrait_volt",  new Color(92, 236, 255)),
            (HeroId.Magma, "MAGMA",  "portrait_magma", new Color(255, 128, 48)),
            (null,         "LOCKED", "",               new Color(96, 110, 124)),
            (null,         "LOCKED", "",               new Color(96, 110, 124))
        ];

        const int startX = gridPanelX + padX;
        const int startY = gridPanelY + padY;

        for (int idx = 0; idx < 6; idx++)
        {
            int col = idx % 3;
            int row = idx / 3;
            int cx = startX + col * (cardW + gapX);
            int cy = startY + row * (cardH + gapY);

            if (idx == 5)
            {
                // Slot 6: industrial perforated metal vent matching mockup
                spriteBatch.Draw(_pixel, new Rectangle(cx, cy, cardW, cardH), new Color(18, 24, 32));
                DrawBoxOutline(spriteBatch, cx, cy, cardW, cardH, new Color(56, 68, 82));
                for (int gy = cy + 12; gy < cy + cardH - 10; gy += 12)
                {
                    for (int gx = cx + 12; gx < cx + cardW - 10; gx += 12)
                    {
                        spriteBatch.Draw(_pixel, new Rectangle(gx, gy, 6, 6), new Color(10, 14, 20));
                    }
                }
                continue;
            }

            var slot = slots[idx];
            bool isSelected = idx == selectedSlot;
            bool isLocked = slot.heroId is null;

            // Card background
            spriteBatch.Draw(_pixel, new Rectangle(cx, cy, cardW, cardH), isLocked ? new Color(18, 24, 34) : new Color(22, 34, 48));
            // Portrait area (exact 128x128 1:1)
            const int portSize = 128;
            const int portAreaH = portSize + 2;
            if (!isLocked && _sprites.TryGetValue(slot.portraitKey, out SpriteStrip pTex))
            {
                spriteBatch.Draw(pTex.Texture, new Rectangle(cx + 2, cy + 2, portSize, portSize), Color.White);
            }
            else
            {
                // Locked silhouette + ?
                spriteBatch.Draw(_pixel, new Rectangle(cx + 44, cy + 24, 44, 44), new Color(12, 16, 24));
                spriteBatch.Draw(_pixel, new Rectangle(cx + 28, cy + 68, 76, 56), new Color(12, 16, 24));
                PixelFont.DrawStringCentered(spriteBatch, _pixel, "?", new Vector2(cx + cardW / 2, cy + 56), new Color(120, 136, 152), 4);
            }

            // Name bar at bottom of card
            int barY = cy + portAreaH;
            int barH = cardH - portAreaH;
            Color barFill = isSelected
                ? new Color(24, 72, 92)
                : slot.heroId == HeroId.Magma
                    ? new Color(54, 34, 26)
                    : new Color(26, 36, 48);
            spriteBatch.Draw(_pixel, new Rectangle(cx + 2, barY, cardW - 4, barH - 2), barFill);
            spriteBatch.Draw(_pixel, new Rectangle(cx + 2, barY, cardW - 4, 2), isSelected ? new Color(92, 236, 255) : slot.accent * 0.7f);

            Color nameColor = isSelected ? new Color(156, 248, 255) : isLocked ? new Color(118, 132, 146) : new Color(210, 224, 236);
            PixelFont.DrawStringCentered(spriteBatch, _pixel, slot.name, new Vector2(cx + cardW / 2, barY + barH / 2), nameColor, 2);

            // Card border + [P1] selection brackets
            Color borderColor = isSelected ? new Color(92, 236, 255) : slot.accent * 0.75f;
            DrawBoxOutline(spriteBatch, cx, cy, cardW, cardH, borderColor);
            if (isSelected)
            {
                DrawBracketCorners(spriteBatch, cx - 6, cy - 6, cardW + 12, cardH + 12, new Color(92, 236, 255));
                spriteBatch.Draw(_pixel, new Rectangle(cx + 6, cy - 10, 48, 18), new Color(14, 24, 36));
                PixelFont.DrawString(spriteBatch, _pixel, "[P1]", new Vector2(cx + 8, cy - 8), new Color(118, 246, 255), 2);
            }
        }

        // 4. Right detail showcase panel
        const int detailX = 532;
        const int detailY = 80;
        const int detailW = 396;
        const int detailH = 400;
        DrawRivetedPanel(spriteBatch, detailX, detailY, detailW, detailH);

        var activeSlot = slots[Math.Clamp(selectedSlot, 0, slots.Length - 1)];
        int previewBoxX = detailX + 16;
        int previewBoxY = detailY + 16;
        int previewBoxW = detailW - 32;
        int previewBoxH = 148;
        spriteBatch.Draw(_pixel, new Rectangle(previewBoxX, previewBoxY, previewBoxW, previewBoxH), new Color(18, 28, 40));
        DrawBoxOutline(spriteBatch, previewBoxX, previewBoxY, previewBoxW, previewBoxH, new Color(56, 74, 92));

        if (activeSlot.heroId is HeroId hero)
        {
            if (_sprites.TryGetValue(activeSlot.portraitKey, out SpriteStrip bigPortrait))
            {
                // Exact 128x128 (1:1) native pixel-art portrait
                const int pSize = 128;
                spriteBatch.Draw(
                    bigPortrait.Texture,
                    new Rectangle(
                        previewBoxX + (previewBoxW - pSize) / 2,
                        previewBoxY + (previewBoxH - pSize) / 2,
                        pSize,
                        pSize),
                    Color.White);
            }

            (string elementLabel, int hpBars, int mpBars, int spdBars, string s1, string s2, string s3) = hero switch
            {
                HeroId.Kael => ("WATER", 8, 8, 7, "HYDRO-CUT (PIERCE/CUT)", "WAVE DASH (I-FRAMES)", "TIDAL WAVE (ULTIMATE)"),
                HeroId.Volt => ("ELECTRICITY", 7, 9, 7, "DRAIN (HP/MP LEECH)", "FADE (DASH / INVULN)", "OVERLOAD (ULTIMATE EMP)"),
                HeroId.Magma => ("FIRE", 6, 8, 9, "MAGMA SPARK (BURN)", "HEAT DASH (ASH TRAIL)", "INFERNO (ULTIMATE)"),
                _ => ("GIFTED", 7, 7, 7, "PRIMARY", "DASH", "ULTIMATE")
            };

            int infoX = detailX + 20;
            int infoY = previewBoxY + previewBoxH + 14;
            PixelFont.DrawString(spriteBatch, _pixel, activeSlot.name, new Vector2(infoX, infoY), activeSlot.accent, 4);
            PixelFont.DrawString(spriteBatch, _pixel, $"ELEMENT: {elementLabel}", new Vector2(infoX, infoY + 34), new Color(186, 206, 222), 2);

            DrawStatBarRow(spriteBatch, infoX, infoY + 60, "HP", hpBars, new Color(92, 228, 108));
            DrawStatBarRow(spriteBatch, infoX, infoY + 80, "MP", mpBars, new Color(76, 214, 255));
            DrawStatBarRow(spriteBatch, infoX, infoY + 100, "SPD", spdBars, new Color(255, 206, 68));

            PixelFont.DrawString(spriteBatch, _pixel, "SKILLS:", new Vector2(infoX, infoY + 128), new Color(176, 194, 210), 2);
            PixelFont.DrawString(spriteBatch, _pixel, $"- {s1}", new Vector2(infoX, infoY + 148), new Color(216, 228, 238), 2);
            PixelFont.DrawString(spriteBatch, _pixel, $"- {s2}", new Vector2(infoX, infoY + 166), new Color(216, 228, 238), 2);
            PixelFont.DrawString(spriteBatch, _pixel, $"- {s3}", new Vector2(infoX, infoY + 184), new Color(216, 228, 238), 2);
        }
        else
        {
            PixelFont.DrawStringCentered(spriteBatch, _pixel, "?", new Vector2(previewBoxX + previewBoxW / 2, previewBoxY + previewBoxH / 2), new Color(120, 136, 152), 6);
            int infoX = detailX + 20;
            int infoY = previewBoxY + previewBoxH + 20;
            PixelFont.DrawString(spriteBatch, _pixel, "LOCKED", new Vector2(infoX, infoY), new Color(138, 152, 166), 4);
            string lockedHint = selectedSlot == 3 ? "RESCUE ERDA IN ALPS" : "RESCUE VIND IN LAPLAND";
            PixelFont.DrawString(spriteBatch, _pixel, lockedHint, new Vector2(infoX, infoY + 44), new Color(156, 172, 188), 2);
            PixelFont.DrawString(spriteBatch, _pixel, "COMING SOON", new Vector2(infoX, infoY + 72), new Color(110, 126, 142), 2);
        }

        // 5. Bottom footer bar
        int fy = h - footerH;
        spriteBatch.Draw(_pixel, new Rectangle(0, fy, w, footerH), new Color(8, 12, 18, 228));
        spriteBatch.Draw(_pixel, new Rectangle(0, fy, w, 2), new Color(72, 108, 128, 140));
        PixelFont.DrawString(spriteBatch, _pixel, "[A] CONFIRM   [B] BACK   [F2] P2", new Vector2(20, fy + 10), new Color(172, 192, 206), 2);
        PixelFont.DrawStringRight(spriteBatch, _pixel, "V0.1", new Vector2(w - 20, fy + 10), new Color(148, 170, 186), 2);

        spriteBatch.End();
    }

    private void DrawRivetedPanel(SpriteBatch sb, int x, int y, int w, int h)
    {
        sb.Draw(_pixel, new Rectangle(x, y, w, h), new Color(24, 34, 46, 238));
        DrawBoxOutline(sb, x, y, w, h, new Color(78, 94, 112), 2);
        DrawBoxOutline(sb, x + 2, y + 2, w - 4, h - 4, new Color(14, 20, 28), 2);
        // Corner rivets
        Color rivet = new Color(112, 130, 148);
        sb.Draw(_pixel, new Rectangle(x + 6, y + 6, 4, 4), rivet);
        sb.Draw(_pixel, new Rectangle(x + w - 10, y + 6, 4, 4), rivet);
        sb.Draw(_pixel, new Rectangle(x + 6, y + h - 10, 4, 4), rivet);
        sb.Draw(_pixel, new Rectangle(x + w - 10, y + h - 10, 4, 4), rivet);
    }

    private void DrawBoxOutline(SpriteBatch sb, int x, int y, int w, int h, Color color, int thickness = 2)
    {
        sb.Draw(_pixel, new Rectangle(x, y, w, thickness), color);
        sb.Draw(_pixel, new Rectangle(x, y + h - thickness, w, thickness), color);
        sb.Draw(_pixel, new Rectangle(x, y, thickness, h), color);
        sb.Draw(_pixel, new Rectangle(x + w - thickness, y, thickness, h), color);
    }

    private void DrawStatBarRow(SpriteBatch sb, int x, int y, string label, int filledBlocks, Color fillColor)
    {
        PixelFont.DrawString(sb, _pixel, label, new Vector2(x, y), new Color(188, 204, 218), 2);
        int barStartX = x + 56;
        for (int b = 0; b < 10; b++)
        {
            int bx = barStartX + b * 14;
            bool filled = b < filledBlocks;
            sb.Draw(_pixel, new Rectangle(bx, y, 10, 12), filled ? fillColor : new Color(36, 46, 58));
            if (!filled)
            {
                DrawBoxOutline(sb, bx, y, 10, 12, new Color(72, 86, 102), 2);
            }
        }
    }

    private void DrawMenuMimorTube(SpriteBatch sb)
    {
        const int tubeCenterX = 736;
        const int tubeCenterY = 224;

        // Clean animated Mimor floating inside the glass tube (exact 128x128 1:1)
        if (_sprites.TryGetValue("mimor_idle", out SpriteStrip mimor))
        {
            // Natural cadence: hold neutral longer, quick ear twitch, aloof half-blink, float down
            int[] cadence = [0, 0, 0, 1, 0, 2, 2, 3];
            int frameIdx = cadence[(int)(_animTime * 2.6f) % cadence.Length] % mimor.FrameCount;
            float bobY = MathF.Sin(_animTime * 2.4f) * 4.0f;

            const int drawSize = 128;
            var src = new Rectangle(frameIdx * mimor.FrameWidth, 0, mimor.FrameWidth, mimor.FrameHeight);
            var dest = new Rectangle(
                tubeCenterX - drawSize / 2,
                (int)MathF.Round(tubeCenterY - drawSize / 2 + bobY),
                drawSize,
                drawSize);

            sb.Draw(mimor.Texture, dest, src, Color.White);
        }
    }

    public void DrawPauseOverlay(SpriteBatch spriteBatch, int selectedIndex)
    {
        const int w = GameConstants.VirtualWidth;
        const int h = GameConstants.VirtualHeight;

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        spriteBatch.Draw(_pixel, new Rectangle(0, 0, w, h), new Color(8, 12, 20, 175));

        int boxW = 320;
        int boxH = 172;
        int bx = (w - boxW) / 2;
        int by = (h - boxH) / 2;
        spriteBatch.Draw(_pixel, new Rectangle(bx, by, boxW, boxH), new Color(14, 22, 34, 242));
        DrawBracketCorners(spriteBatch, bx, by, boxW, boxH, new Color(76, 224, 255));

        PixelFont.DrawStringCentered(spriteBatch, _pixel, "PAUSED", new Vector2(w / 2, by + 28), new Color(220, 238, 248), 4);
        string[] items = ["RESUME", "MAIN MENU"];
        for (int i = 0; i < items.Length; i++)
        {
            int y = by + 84 + i * 40;
            bool selected = i == selectedIndex;
            string label = selected ? $"> {items[i]} <" : items[i];
            Color color = selected ? new Color(76, 224, 255) : new Color(156, 174, 188);
            PixelFont.DrawStringCentered(spriteBatch, _pixel, label, new Vector2(w / 2, y), color, 2);
        }

        spriteBatch.End();
    }

    private void DrawBracketCorners(SpriteBatch sb, int x, int y, int w, int h, Color color)
    {
        const int len = 14;
        const int t = 2;
        // Top-left
        sb.Draw(_pixel, new Rectangle(x, y, len, t), color);
        sb.Draw(_pixel, new Rectangle(x, y, t, len), color);
        // Top-right
        sb.Draw(_pixel, new Rectangle(x + w - len, y, len, t), color);
        sb.Draw(_pixel, new Rectangle(x + w - t, y, t, len), color);
        // Bottom-left
        sb.Draw(_pixel, new Rectangle(x, y + h - t, len, t), color);
        sb.Draw(_pixel, new Rectangle(x, y + h - len, t, len), color);
        // Bottom-right
        sb.Draw(_pixel, new Rectangle(x + w - len, y + h - t, len, t), color);
        sb.Draw(_pixel, new Rectangle(x + w - t, y + h - len, t, len), color);
    }

    public void Update(GameSession session, CoopCamera camera, float dt)
    {
        _animTime += dt;

        if (session.PendingVfx.Count > 0)
        {
            for (int i = 0; i < session.PendingVfx.Count; i++)
            {
                VfxEvent evt = session.PendingVfx[i];
                Particles.Emit(in evt);
            }
            session.ClearPendingVfx();
        }

        Particles.Update(dt);

        float sessionShake = session.ConsumeCameraShake();
        float vfxShake = Particles.ConsumeScreenShake();
        float totalShake = MathF.Max(sessionShake, vfxShake);
        if (totalShake > 0f)
        {
            camera.AddShake(totalShake);
        }
    }

    public void Draw(SpriteBatch spriteBatch, GameSession session, CoopCamera camera)
    {
        // 1. Parallax Background (virtual screen space 960x540)
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        DrawBackground(spriteBatch, session, camera);
        spriteBatch.End();

        // 2. World Space (Tiles, Generators, Hazards, Tethers, Entities, Projectiles, VFX)
        Matrix view = camera.GetViewMatrix(GameConstants.VirtualWidth, GameConstants.VirtualHeight);
        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            effect: null,
            transformMatrix: view);

        DrawTileMap(spriteBatch, session.Map, session.IsPractice);
        DrawGenerators(spriteBatch, session.Generators);
        DrawHazards(spriteBatch, session.Hazards);

        if (session.Boss is { IsAlive: true } boss)
        {
            DrawTethers(spriteBatch, boss);
        }

        DrawOmniks(spriteBatch, session.Omniks);

        if (session.Boss is { IsAlive: true } aliveBoss)
        {
            DrawBoss(spriteBatch, aliveBoss);
        }

        DrawAssistGhosts(spriteBatch, session.AssistGhosts);
        DrawHeroes(spriteBatch, session.Heroes);
        DrawProjectiles(spriteBatch, session.Projectiles);
        Particles.DrawWorld(spriteBatch, _pixel);
        spriteBatch.End();

        // 3. HUD & M.I.M.I.R. Radio Overlay (virtual screen space 960x540)
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        DrawHud(spriteBatch, session);
        spriteBatch.End();
    }

    private void DrawBackground(SpriteBatch sb, GameSession session, CoopCamera camera)
    {
        const int w = GameConstants.VirtualWidth;
        const int h = GameConstants.VirtualHeight;

        if (session.IsPractice)
        {
            DrawSvalbardPracticeBackground(sb, camera);
            return;
        }

        // Valparaíso dusk harbor parallax backdrop (mirrored wrap for seamless horizontal scroll)
        if (_sprites.TryGetValue("valparaiso_bg", out SpriteStrip bg))
        {
            float scroll = -camera.Position.X * 0.15f;
            int tileIdx = (int)MathF.Floor(scroll / w);
            int offsetX = (int)MathF.Round(scroll - tileIdx * w);
            if (offsetX > 0)
            {
                offsetX -= w;
                tileIdx--;
            }

            Color tint = new Color(172, 184, 206);
            for (int i = 0; i < 2; i++)
            {
                int drawX = offsetX + i * w;
                SpriteEffects fx = ((tileIdx + i) & 1) != 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                sb.Draw(bg.Texture, new Rectangle(drawX, 0, w, h), null, tint, 0f, Vector2.Zero, fx, 0f);
            }

            // Subtle dark atmospheric veil so foreground silhouettes and combat VFX pop cleanly
            sb.Draw(_pixel, new Rectangle(0, 0, w, h), new Color(10, 14, 24, 58));
            return;
        }

        DrawValparaisoProceduralBackground(sb, camera);
    }

    private void DrawSvalbardPracticeBackground(SpriteBatch sb, CoopCamera camera)
    {
        const int w = GameConstants.VirtualWidth;
        const int h = GameConstants.VirtualHeight;

        // Clean Nordic-industrial Svalbard training facility backdrop
        sb.Draw(_pixel, new Rectangle(0, 0, w, h), new Color(16, 22, 34));
        sb.Draw(_pixel, new Rectangle(0, 0, w, 64), new Color(20, 28, 42));
        sb.Draw(_pixel, new Rectangle(0, 64, w, 2), new Color(46, 72, 94));

        // Subtle structural bulkhead ribs with light parallax
        int ribOffset = (int)(-camera.Position.X * 0.12f) % 96;
        for (int x = ribOffset - 96; x < w + 96; x += 96)
        {
            sb.Draw(_pixel, new Rectangle(x, 0, 12, h), new Color(22, 30, 44));
            sb.Draw(_pixel, new Rectangle(x + 12, 0, 1, h), new Color(36, 52, 70));
            // Cool overhead fluorescent strip
            sb.Draw(_pixel, new Rectangle(x + 28, 18, 40, 2), new Color(110, 210, 235, 110));
        }

        // Subtle horizontal calibration grid lines
        for (int y = 96; y < h; y += 48)
        {
            sb.Draw(_pixel, new Rectangle(0, y, w, 1), new Color(30, 44, 62, 120));
        }
    }

    private void DrawValparaisoProceduralBackground(SpriteBatch sb, CoopCamera camera)
    {
        const int w = GameConstants.VirtualWidth;
        const int h = GameConstants.VirtualHeight;

        // Dusk sky gradient bands
        Color[] skyBands =
        [
            new Color(14, 20, 40),
            new Color(24, 32, 62),
            new Color(44, 46, 82),
            new Color(78, 56, 94),
            new Color(138, 76, 108),
            new Color(196, 104, 122),
            new Color(235, 148, 134)
        ];

        int horizonY = 392;
        int bandHeight = horizonY / skyBands.Length + 2;
        for (int i = 0; i < skyBands.Length; i++)
        {
            sb.Draw(_pixel, new Rectangle(0, i * bandHeight, w, bandHeight + 2), skyBands[i]);
        }

        // Low dusk sun glow
        int sunX = (int)(w * 0.72f - camera.Position.X * 0.06f);
        sb.Draw(_pixel, new Rectangle(sunX - 36, 292, 72, 72), new Color(255, 190, 140, 60));
        sb.Draw(_pixel, new Rectangle(sunX - 20, 308, 40, 40), new Color(255, 220, 170, 110));

        // Distant terraced Valparaiso hills (parallax 0.16 in 960x540)
        int hillOffset = (int)(-camera.Position.X * 0.16f) % 320;
        for (int x = hillOffset - 320; x < w + 320; x += 320)
        {
            sb.Draw(_pixel, new Rectangle(x, 284, 148, 108), new Color(28, 30, 52));
            sb.Draw(_pixel, new Rectangle(x + 128, 304, 196, 88), new Color(34, 36, 60));
            // Tiny hillside house windows
            sb.Draw(_pixel, new Rectangle(x + 28, 304, 6, 6), new Color(255, 205, 110, 180));
            sb.Draw(_pixel, new Rectangle(x + 56, 320, 6, 6), new Color(110, 225, 255, 160));
            sb.Draw(_pixel, new Rectangle(x + 176, 328, 6, 6), new Color(255, 180, 100, 180));
            sb.Draw(_pixel, new Rectangle(x + 224, 316, 6, 6), new Color(255, 205, 110, 170));
        }

        // Distant port gantry cranes (parallax 0.32 in 960x540)
        int craneOffset = (int)(-camera.Position.X * 0.32f) % 440;
        var craneColor = new Color(20, 24, 40);
        for (int x = craneOffset - 440; x < w + 440; x += 440)
        {
            sb.Draw(_pixel, new Rectangle(x + 60, 208, 12, 184), craneColor);
            sb.Draw(_pixel, new Rectangle(x + 24, 208, 108, 10), craneColor);
            sb.Draw(_pixel, new Rectangle(x + 112, 218, 4, 52), craneColor);
            sb.Draw(_pixel, new Rectangle(x + 290, 232, 10, 160), craneColor);
            sb.Draw(_pixel, new Rectangle(x + 252, 232, 96, 8), craneColor);
        }

        // Ocean horizon & shimmer
        sb.Draw(_pixel, new Rectangle(0, horizonY, w, h - horizonY), new Color(18, 34, 58));
        sb.Draw(_pixel, new Rectangle(0, horizonY, w, 4), new Color(92, 138, 172));
        for (int i = 0; i < 14; i++)
        {
            float shimmer = MathF.Sin(_animTime * 2.2f + i * 0.9f);
            int sx = (i * 76 + (int)(shimmer * 12f)) % w;
            int sy = horizonY + 16 + (i % 5) * 22;
            sb.Draw(_pixel, new Rectangle(sx, sy, 28, 2), new Color(140, 195, 225, 95));
        }
    }

    private void DrawTileMap(SpriteBatch sb, TileMap map, bool isPractice)
    {
        int ts = map.TileSize;
        bool useValparaisoTileset = !isPractice && _valparaisoTileset is not null;
        int hazardFrameCol = ((int)(_animTime * 6f) & 1); // 0 = frame A (0,3), 1 = frame B (1,3)

        for (int ty = 0; ty < map.Height; ty++)
        {
            for (int tx = 0; tx < map.Width; tx++)
            {
                TileKind kind = map.GetTile(tx, ty);
                if (kind == TileKind.Empty)
                    continue;

                int px = tx * ts;
                int py = ty * ts;

                if (useValparaisoTileset)
                {
                    Rectangle src = kind switch
                    {
                        TileKind.Solid => GetSolidTileSource(map, tx, ty),
                        TileKind.OneWayPlatform => GetOneWayTileSource(map, tx, ty),
                        TileKind.Hazard => new Rectangle(hazardFrameCol * 16, 3 * 16, 16, 16),
                        _ => new Rectangle(4 * 16, 0, 16, 16)
                    };
                    sb.Draw(_valparaisoTileset!, new Rectangle(px, py, ts, ts), src, Color.White);
                    continue;
                }

                switch (kind)
                {
                    case TileKind.Solid:
                        sb.Draw(_pixel, new Rectangle(px, py, ts, ts), new Color(42, 48, 62));
                        if (map.GetTile(tx, ty - 1) != TileKind.Solid)
                        {
                            // Top industrial steel trim
                            sb.Draw(_pixel, new Rectangle(px, py, ts, 3), new Color(88, 102, 126));
                            sb.Draw(_pixel, new Rectangle(px, py, ts, 1), new Color(132, 150, 178));
                        }
                        // Subtle panel rivet
                        sb.Draw(_pixel, new Rectangle(px + 3, py + 6, 2, 2), new Color(28, 32, 44));
                        sb.Draw(_pixel, new Rectangle(px + ts - 5, py + ts - 5, 2, 2), new Color(28, 32, 44));
                        break;

                    case TileKind.OneWayPlatform:
                        // Crane catwalk girder
                        sb.Draw(_pixel, new Rectangle(px, py, ts, 4), new Color(108, 120, 142));
                        sb.Draw(_pixel, new Rectangle(px, py, ts, 1), new Color(185, 198, 218));
                        // Yellow/dark hazard accent on catwalk edge
                        sb.Draw(_pixel, new Rectangle(px + 2, py + 2, 4, 2), new Color(230, 168, 42));
                        sb.Draw(_pixel, new Rectangle(px + 10, py + 2, 4, 2), new Color(230, 168, 42));
                        // Lattice truss underneath
                        sb.Draw(_pixel, new Rectangle(px + 2, py + 4, 1, 3), new Color(56, 64, 82));
                        sb.Draw(_pixel, new Rectangle(px + ts - 3, py + 4, 1, 3), new Color(56, 64, 82));
                        break;

                    case TileKind.Hazard:
                        sb.Draw(_pixel, new Rectangle(px, py + 8, ts, ts - 8), new Color(64, 24, 24));
                        for (int s = 0; s < ts; s += 4)
                        {
                            Color stripe = ((s / 4 + tx) % 2 == 0)
                                ? new Color(255, 168, 38)
                                : new Color(36, 24, 28);
                            sb.Draw(_pixel, new Rectangle(px + s, py + 6, 4, 3), stripe);
                        }
                        break;
                }
            }
        }
    }

    private static bool IsSolidOrOutOfBounds(TileMap map, int tx, int ty)
    {
        if (tx < 0 || tx >= map.Width || ty < 0 || ty >= map.Height)
            return true;
        return map.GetTile(tx, ty) == TileKind.Solid;
    }

    private static uint HashCoords(int x, int y)
    {
        uint h = unchecked((uint)(x * 73856093) ^ (uint)(y * 19349663));
        h ^= h >> 13;
        h *= 0x5bd1e995u;
        h ^= h >> 15;
        return h;
    }

    private static Rectangle GetSolidTileSource(TileMap map, int tx, int ty)
    {
        bool top = IsSolidOrOutOfBounds(map, tx, ty - 1);
        bool bottom = IsSolidOrOutOfBounds(map, tx, ty + 1);
        bool left = IsSolidOrOutOfBounds(map, tx - 1, ty);
        bool right = IsSolidOrOutOfBounds(map, tx + 1, ty);

        int col;
        int row = 0;

        if (!top)
        {
            if (!left && !right)
            {
                col = 7; // (7,0) Narrow pillar top
            }
            else if (!left)
            {
                col = 0; // (0,0) Top-Left corner
            }
            else if (!right)
            {
                col = 2; // (2,0) Top-Right corner
            }
            else
            {
                // Top-Middle surface, with occasional corrugated container top accents on raised blocks
                uint cluster = HashCoords(tx / 4, ty / 3) % 16;
                if (cluster == 0 && bottom)
                {
                    col = 0; row = 1; // Rust-red container top
                }
                else if (cluster == 1 && bottom)
                {
                    col = 2; row = 1; // Harbor-teal container top
                }
                else if (cluster == 2 && bottom)
                {
                    col = 4; row = 1; // Ochre-yellow container top
                }
                else
                {
                    col = 1; // (1,0) Top-Middle dock concrete
                }
            }
        }
        else if (!bottom && left && right)
        {
            col = 6; // (6,0) Bottom-Middle ceiling beam
        }
        else if (!left && right)
        {
            col = 3; // (3,0) Mid-Left wall edge
        }
        else if (left && !right)
        {
            col = 5; // (5,0) Mid-Right wall edge
        }
        else
        {
            // Interior fill: deterministic mix of riveted steel, vented panel, cross-brace, and container clusters
            uint tileHash = HashCoords(tx, ty) % 100;
            if (tileHash < 50)
            {
                col = 4; row = 0; // (4,0) Interior fill A (riveted steel)
            }
            else if (tileHash < 70)
            {
                col = 6; row = 1; // (6,1) Interior fill B (vented steel panel)
            }
            else if (tileHash < 85)
            {
                col = 7; row = 1; // (7,1) Interior fill C (bolted cross-brace)
            }
            else
            {
                // Cohesive shipping container accent color by 3x2 cluster
                uint containerColor = HashCoords(tx / 3, ty / 2) % 3;
                col = containerColor switch
                {
                    0 => 1, // (1,1) Rust-red container interior
                    1 => 3, // (3,1) Harbor-teal container interior
                    _ => 5  // (5,1) Ochre-yellow container interior
                };
                row = 1;
            }
        }

        return new Rectangle(col * 16, row * 16, 16, 16);
    }

    private static Rectangle GetOneWayTileSource(TileMap map, int tx, int ty)
    {
        bool left = map.GetTile(tx - 1, ty) == TileKind.OneWayPlatform;
        bool right = map.GetTile(tx + 1, ty) == TileKind.OneWayPlatform;

        int col = (left, right) switch
        {
            (false, false) => 3, // (3,2) Single-tile catwalk
            (false, true) => 0,  // (0,2) Left cap
            (true, false) => 2,  // (2,2) Right cap
            (true, true) => 1    // (1,2) Middle span
        };
        return new Rectangle(col * 16, 2 * 16, 16, 16);
    }

    private void DrawGenerators(SpriteBatch sb, IReadOnlyList<GeneratorNode> generators)
    {
        bool hasSprite = _sprites.TryGetValue("valparaiso_generator", out SpriteStrip genStrip);

        for (int i = 0; i < generators.Count; i++)
        {
            GeneratorNode gen = generators[i];
            Rectangle r = gen.Bounds.ToRectangle();
            float ratio = Math.Clamp(gen.Energy / gen.MaxEnergy, 0f, 1f);

            if (hasSprite)
            {
                const int drawSize = 32;
                var dest = new Rectangle(
                    r.Center.X - drawSize / 2,
                    r.Bottom - drawSize + 1,
                    drawSize,
                    drawSize);

                Color tint;
                if (gen.HasEnergy)
                {
                    float pulse = 0.85f + 0.15f * MathF.Sin(_animTime * 6f + i);
                    tint = new Color(
                        (int)MathF.Round(235 * pulse),
                        (int)MathF.Round(248 * pulse),
                        255);
                }
                else
                {
                    // Dimmed when overloaded/drained
                    tint = new Color(108, 118, 134);
                }

                sb.Draw(genStrip.Texture, dest, tint);

                // Compact charge gauge beneath top coil so Volt players can read remaining energy clearly
                int gaugeW = 14;
                int gaugeX = r.Center.X - gaugeW / 2;
                int gaugeY = r.Y - 4;
                sb.Draw(_pixel, new Rectangle(gaugeX, gaugeY, gaugeW, 2), new Color(14, 18, 26, 210));
                int fillW = (int)MathF.Round(gaugeW * ratio);
                if (fillW > 0)
                {
                    Color fillColor = gen.HasEnergy ? new Color(76, 224, 255) : new Color(255, 110, 60);
                    sb.Draw(_pixel, new Rectangle(gaugeX, gaugeY, fillW, 2), fillColor);
                }
                continue;
            }

            // Procedural fallback pylon
            sb.Draw(_pixel, r, new Color(34, 40, 54));
            sb.Draw(_pixel, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), new Color(20, 24, 34));

            int fillH = (int)MathF.Round((r.Height - 8) * ratio);
            if (fillH > 0)
            {
                float pulse = 0.8f + 0.2f * MathF.Sin(_animTime * 6f + i);
                Color coreColor = gen.HasEnergy
                    ? new Color(76, 214, 255) * pulse
                    : new Color(255, 110, 60);
                sb.Draw(_pixel, new Rectangle(r.X + 4, r.Bottom - 4 - fillH, r.Width - 8, fillH), coreColor);
            }

            sb.Draw(_pixel, new Rectangle(r.X - 1, r.Y, r.Width + 2, 3), new Color(255, 180, 60));
        }
    }

    private void DrawHazards(SpriteBatch sb, IReadOnlyList<HazardZone> hazards)
    {
        for (int i = 0; i < hazards.Count; i++)
        {
            HazardZone hz = hazards[i];
            if (!hz.IsAlive)
                continue;

            Rectangle r = hz.Bounds.ToRectangle();
            Color fill = hz.Element switch
            {
                ElementType.Earth => new Color(118, 128, 72),
                ElementType.Fire => new Color(255, 96, 36, 175),
                ElementType.Water => new Color(64, 200, 240, 140),
                ElementType.Electricity => new Color(110, 230, 255, 150),
                _ => new Color(160, 180, 200, 130)
            };

            sb.Draw(_pixel, r, fill);
            if (hz.BlocksProjectiles)
            {
                // Erda stone wall runes
                sb.Draw(_pixel, new Rectangle(r.X, r.Y, r.Width, 2), new Color(218, 186, 88));
                sb.Draw(_pixel, new Rectangle(r.X + 2, r.Y + 5, r.Width - 4, 2), new Color(195, 224, 110));
            }
        }
    }

    private void DrawTethers(SpriteBatch sb, PuppeteerBoss boss)
    {
        for (int i = 0; i < boss.Tethers.Count; i++)
        {
            Tether tether = boss.Tethers[i];
            if (!tether.Target.IsAlive)
                continue;

            if (tether.IsActive)
            {
                // Phase 1: pulsing amber energy beam
                float pulse = 0.72f + 0.28f * MathF.Sin(_animTime * 8f + i * 1.4f);
                Color amber = new Color(255, 182, 38) * pulse;
                ParticleSystem.DrawJaggedBeam(
                    sb,
                    _pixel,
                    boss.Center,
                    tether.Target.Center,
                    amber,
                    2f,
                    (int)(_animTime * 16f) + i * 31);

                // Data packet node sliding along tether
                float packetT = (_animTime * 0.9f + i * 0.37f) % 1f;
                Vector2 packetPos = Vector2.Lerp(boss.Center, tether.Target.Center, packetT);
                sb.Draw(_pixel, new Rectangle((int)packetPos.X - 2, (int)packetPos.Y - 2, 4, 4), new Color(255, 240, 170));
            }
            else
            {
                // Phase 2: severed crackling red stubs
                Vector2 dir = tether.Target.Center - boss.Center;
                if (dir.LengthSquared() > 1f)
                {
                    dir.Normalize();
                    Color redSpark = new Color(255, 68, 68, 210);
                    ParticleSystem.DrawJaggedBeam(
                        sb,
                        _pixel,
                        boss.Center,
                        boss.Center + dir * 16f,
                        redSpark,
                        1.5f,
                        (int)(_animTime * 24f) + i * 17);
                    ParticleSystem.DrawJaggedBeam(
                        sb,
                        _pixel,
                        tether.Target.Center,
                        tether.Target.Center - dir * 12f,
                        redSpark,
                        1.5f,
                        (int)(_animTime * 24f) + i * 29);
                }
            }
        }
    }

    private void DrawHeroes(SpriteBatch sb, IReadOnlyList<HeroEntity> heroes)
    {
        for (int i = 0; i < heroes.Count; i++)
        {
            HeroEntity hero = heroes[i];
            Rectangle b = hero.Body.Bounds.ToRectangle();
            Color pColor = GetPlayerColor(hero.PlayerIndex);

            // P1-P4 underfoot ring + label
            sb.Draw(_pixel, new Rectangle(b.X - 2, b.Bottom - 2, b.Width + 4, 3), pColor * 0.85f);
            PixelFont.DrawStringCentered(sb, _pixel, $"P{hero.PlayerIndex + 1}", new Vector2(b.Center.X, b.Top - 7), pColor, 1);

            if (hero.IsDowned)
            {
                // Slumped silhouette
                sb.Draw(_pixel, new Rectangle(b.X - 2, b.Bottom - 10, b.Width + 4, 10), new Color(70, 32, 38));
                sb.Draw(_pixel, new Rectangle(b.X, b.Bottom - 8, 6, 5), pColor);
                if (hero.ReviveProgress > 0f)
                {
                    int rw = (int)MathF.Round(18f * Math.Clamp(hero.ReviveProgress / GameConstants.ReviveDuration, 0f, 1f));
                    sb.Draw(_pixel, new Rectangle(b.Center.X - 9, b.Top - 14, 18, 3), new Color(20, 20, 28));
                    sb.Draw(_pixel, new Rectangle(b.Center.X - 9, b.Top - 14, rw, 3), new Color(90, 255, 140));
                }
                continue;
            }

            float flash = hero.IsInvulnerable && ((int)(_animTime * 24f) % 2 == 0) ? 0.55f : 1f;
            int dir = hero.FacingRight ? 1 : -1;

            // Use processed PNG spritesheet if present in Content/Sprites/, else procedural silhouette
            if (!TryDrawHeroSprite(sb, hero, b, flash))
            {
                // Stylized AoT-inspired silhouette
                switch (hero.HeroId)
                {
                    case HeroId.Kael:
                        // Dark tactical cloak + cyan belt capacitors
                        sb.Draw(_pixel, new Rectangle(b.X + 1, b.Y + 7, b.Width - 2, b.Height - 10), new Color(24, 34, 58) * flash);
                        sb.Draw(_pixel, new Rectangle(b.X + (dir > 0 ? 0 : 3), b.Y + 8, b.Width - 3, 12), new Color(36, 52, 84) * flash);
                        // Head + dark hair
                        sb.Draw(_pixel, new Rectangle(b.X + 3, b.Y + 1, 8, 7), new Color(230, 210, 195) * flash);
                        sb.Draw(_pixel, new Rectangle(b.X + 2, b.Y, 10, 3), new Color(18, 22, 34) * flash);
                        // Cyan belt capacitor & glyphs
                        sb.Draw(_pixel, new Rectangle(b.X + 1, b.Y + 16, b.Width - 2, 3), new Color(0, 245, 212) * flash);
                        // Boots
                        sb.Draw(_pixel, new Rectangle(b.X + 2, b.Bottom - 5, 4, 5), new Color(14, 18, 28) * flash);
                        sb.Draw(_pixel, new Rectangle(b.Right - 6, b.Bottom - 5, 4, 5), new Color(14, 18, 28) * flash);
                        break;

                    case HeroId.Volt:
                        // Dark mining work coat + orange safety stripes + headlamp + boxy batteries
                        sb.Draw(_pixel, new Rectangle(b.X + 1, b.Y + 7, b.Width - 2, b.Height - 10), new Color(34, 36, 46) * flash);
                        // Orange safety stripe across coat
                        sb.Draw(_pixel, new Rectangle(b.X + 1, b.Y + 11, b.Width - 2, 2), new Color(255, 123, 0) * flash);
                        // Head + headlamp goggles
                        sb.Draw(_pixel, new Rectangle(b.X + 3, b.Y + 1, 8, 7), new Color(235, 212, 196) * flash);
                        sb.Draw(_pixel, new Rectangle(b.X + 2, b.Y, 10, 3), new Color(68, 48, 38) * flash);
                        int lampX = dir > 0 ? b.Right - 4 : b.X;
                        sb.Draw(_pixel, new Rectangle(lampX, b.Y + 2, 4, 3), new Color(255, 215, 90) * flash);
                        // Boxy belt batteries
                        sb.Draw(_pixel, new Rectangle(b.X, b.Y + 15, 4, 5), new Color(76, 201, 240) * flash);
                        sb.Draw(_pixel, new Rectangle(b.Right - 4, b.Y + 15, 4, 5), new Color(76, 201, 240) * flash);
                        // Boots
                        sb.Draw(_pixel, new Rectangle(b.X + 2, b.Bottom - 5, 4, 5), new Color(18, 20, 26) * flash);
                        sb.Draw(_pixel, new Rectangle(b.Right - 6, b.Bottom - 5, 4, 5), new Color(18, 20, 26) * flash);
                        break;

                    default:
                        Color accent = GetElementColor(hero.Element);
                        sb.Draw(_pixel, new Rectangle(b.X + 1, b.Y + 7, b.Width - 2, b.Height - 10), new Color(34, 38, 52) * flash);
                        sb.Draw(_pixel, new Rectangle(b.X + 3, b.Y + 1, 8, 7), new Color(232, 210, 192) * flash);
                        sb.Draw(_pixel, new Rectangle(b.X + 1, b.Y + 15, b.Width - 2, 3), accent * flash);
                        sb.Draw(_pixel, new Rectangle(b.X + 2, b.Bottom - 5, 4, 5), new Color(18, 20, 28) * flash);
                        sb.Draw(_pixel, new Rectangle(b.Right - 6, b.Bottom - 5, 4, 5), new Color(18, 20, 28) * flash);
                        break;
                }
            }

            // Active Volt Drain Beam
            if (hero.IsDraining && hero.DrainTargetPoint is Vector2 drainTarget)
            {
                ParticleSystem.DrawJaggedBeam(
                    sb,
                    _pixel,
                    hero.Center,
                    drainTarget,
                    new Color(255, 214, 96),
                    2f,
                    (int)(_animTime * 30f));
            }

            // Active Volt EMP Charge Aura
            if (hero.IsChargingEmp)
            {
                float r = 18f + hero.EmpChargeProgress * 22f;
                ParticleSystem.DrawCircleOutline(sb, _pixel, hero.Center, r, new Color(110, 230, 255, 190), 1.5f);
            }

            // Active Kael Whirlpool Ring
            if (hero.IsWhirlpoolActive)
            {
                ParticleSystem.DrawCircleOutline(sb, _pixel, hero.Center, 22f, new Color(90, 235, 255, 200), 2f);
            }
        }
    }

    private bool TryDrawOmnikSprite(SpriteBatch sb, OmnikEntity o, Rectangle bounds, int index)
    {
        string? spriteKey = o.Kind switch
        {
            OmnikKind.Strider => "omnik_strider_run",
            OmnikKind.Bastion => "omnik_bastion_idle",
            _ => null
        };

        if (spriteKey is null || !_sprites.TryGetValue(spriteKey, out SpriteStrip strip))
            return false;

        int frameIndex;
        int drawSize;
        if (o.Kind == OmnikKind.Strider)
        {
            bool moving = MathF.Abs(o.Body.Velocity.X) > 6f || o.DashAttackTimer > 0f;
            frameIndex = moving ? (int)(_animTime * 9.5f + index) % strip.FrameCount : 0;
            drawSize = 32;
        }
        else
        {
            frameIndex = (int)(_animTime * 3.5f + index) % strip.FrameCount;
            drawSize = 48;
        }

        var src = new Rectangle(frameIndex * strip.FrameWidth, 0, strip.FrameWidth, strip.FrameHeight);
        var dest = new Rectangle(
            bounds.Center.X - drawSize / 2,
            bounds.Bottom - drawSize + 1,
            drawSize,
            drawSize);

        // Hit/stun flash tinting
        Color tint = Color.White;
        if (o.IsStunned && ((int)(_animTime * 20f) & 1) == 0)
        {
            tint = new Color(255, 236, 160);
        }
        else if (o.Status.ActiveElement != ElementType.None && ((int)(_animTime * 10f) & 1) == 0)
        {
            tint = Color.Lerp(Color.White, GetElementColor(o.Status.ActiveElement), 0.35f);
        }

        SpriteEffects fx = o.FacingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        sb.Draw(strip.Texture, dest, src, tint, 0f, Vector2.Zero, fx, 0f);

        // Keep Bastion directional energy shield overlay readable over the sprite
        if (o.Kind == OmnikKind.Bastion && o.IsShielded)
        {
            int shieldX = o.FacingRight ? bounds.Right + 1 : bounds.X - 4;
            sb.Draw(_pixel, new Rectangle(shieldX, bounds.Y + 2, 3, bounds.Height - 4), new Color(76, 205, 255, 220));
        }

        return true;
    }

    private void DrawOmniks(SpriteBatch sb, IReadOnlyList<OmnikEntity> omniks)
    {
        for (int i = 0; i < omniks.Count; i++)
        {
            OmnikEntity o = omniks[i];
            if (!o.IsAlive)
                continue;

            Rectangle b = o.Body.Bounds.ToRectangle();
            Color visor = o.Mode == OmnikMode.Connected ? new Color(255, 182, 48) : new Color(255, 64, 64);

            if (!TryDrawOmnikSprite(sb, o, b, i))
            {
                switch (o.Kind)
                {
                    case OmnikKind.Strider:
                        // Sleek crimson/gunmetal blade bot
                        sb.Draw(_pixel, new Rectangle(b.X + 2, b.Y + 4, b.Width - 4, b.Height - 8), new Color(54, 58, 72));
                        sb.Draw(_pixel, new Rectangle(b.X + 3, b.Y, b.Width - 6, 6), new Color(168, 38, 56));
                        sb.Draw(_pixel, new Rectangle(b.X + 4, b.Y + 2, b.Width - 8, 2), visor);
                        // Arm blades
                        int bladeX = o.FacingRight ? b.Right - 2 : b.X - 5;
                        sb.Draw(_pixel, new Rectangle(bladeX, b.Y + 9, 7, 3), new Color(210, 220, 235));
                        sb.Draw(_pixel, new Rectangle(b.X + 2, b.Bottom - 5, 3, 5), new Color(32, 34, 42));
                        sb.Draw(_pixel, new Rectangle(b.Right - 5, b.Bottom - 5, 3, 5), new Color(32, 34, 42));
                        break;

                    case OmnikKind.Bastion:
                        // Bulky shielded mech
                        sb.Draw(_pixel, b, new Color(46, 54, 70));
                        sb.Draw(_pixel, new Rectangle(b.X - 2, b.Y + 3, b.Width + 4, 8), new Color(82, 94, 114));
                        sb.Draw(_pixel, new Rectangle(b.X + 6, b.Y + 5, b.Width - 12, 3), visor);
                        if (o.IsShielded)
                        {
                            int shieldX = o.FacingRight ? b.Right + 1 : b.X - 4;
                            sb.Draw(_pixel, new Rectangle(shieldX, b.Y + 2, 3, b.Height - 4), new Color(76, 205, 255, 220));
                        }
                        break;

                    case OmnikKind.Viper:
                        // Hovering ranged drone
                        sb.Draw(_pixel, new Rectangle(b.X, b.Y + 3, b.Width, b.Height - 6), new Color(64, 70, 88));
                        sb.Draw(_pixel, new Rectangle(b.X + 4, b.Y + 5, b.Width - 8, 4), visor);
                        sb.Draw(_pixel, new Rectangle(b.Center.X - 2, b.Bottom - 3, 4, 3), new Color(255, 140, 40));
                        break;
                }
            }

            // Overhead HP + Shield bar
            int barW = Math.Max(16, b.Width);
            int barX = b.Center.X - barW / 2;
            int barY = b.Y - 6;
            sb.Draw(_pixel, new Rectangle(barX, barY, barW, 3), new Color(16, 18, 24));
            int hpW = (int)MathF.Round(barW * Math.Clamp(o.Hp / o.MaxHp, 0f, 1f));
            sb.Draw(_pixel, new Rectangle(barX, barY, hpW, 3), new Color(225, 68, 78));

            if (o.MaxShieldHp > 0f && o.IsShielded)
            {
                int shW = (int)MathF.Round(barW * Math.Clamp(o.ShieldHp / o.MaxShieldHp, 0f, 1f));
                sb.Draw(_pixel, new Rectangle(barX, barY - 3, shW, 2), new Color(76, 205, 255));
            }

            if (o.Status.ActiveElement != ElementType.None)
            {
                sb.Draw(_pixel, new Rectangle(b.Center.X - 2, barY - 6, 4, 4), GetElementColor(o.Status.ActiveElement));
            }

            if (o.IsStunned)
            {
                PixelFont.DrawStringCentered(sb, _pixel, "STUN", new Vector2(b.Center.X, barY - 9), Color.Yellow, 1);
            }
        }
    }

    private void DrawBoss(SpriteBatch sb, PuppeteerBoss boss)
    {
        Rectangle b = boss.Body.Bounds.ToRectangle();
        Color aura = boss.Phase == OmnikMode.Connected
            ? new Color(255, 182, 38)
            : new Color(255, 72, 72);
        bool isShielded = boss.Phase == OmnikMode.Connected && boss.Tethers.Any(t => t.IsActive && t.Target.IsAlive);

        if (_sprites.TryGetValue("vektor_idle", out SpriteStrip strip))
        {
            int frameIndex = (int)(_animTime * 4.5f) % strip.FrameCount;
            var src = new Rectangle(frameIndex * strip.FrameWidth, 0, strip.FrameWidth, strip.FrameHeight);
            const int drawSize = 48;
            var dest = new Rectangle(
                b.Center.X - drawSize / 2,
                b.Bottom - drawSize + 1,
                drawSize,
                drawSize);

            Color tint = boss.IsStunned && ((int)(_animTime * 20f) & 1) == 0
                ? new Color(255, 232, 150)
                : Color.White;
            SpriteEffects fx = boss.FacingRight ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            sb.Draw(strip.Texture, dest, src, tint, 0f, Vector2.Zero, fx, 0f);
        }
        else
        {
            // Tall trenchcoat cyborg silhouette (Fullmetal Alchemist Puppeteer vibe)
            sb.Draw(_pixel, new Rectangle(b.X, b.Y + 8, b.Width, b.Height - 8), new Color(28, 26, 42));
            sb.Draw(_pixel, new Rectangle(b.X - 2, b.Y + 18, b.Width + 4, b.Height - 18), new Color(46, 30, 56));
            // Head + cybernetic visor
            sb.Draw(_pixel, new Rectangle(b.X + 4, b.Y, b.Width - 8, 9), new Color(190, 196, 212));
            sb.Draw(_pixel, new Rectangle(b.X + 5, b.Y + 3, b.Width - 10, 3), aura);

            // Glowing data tendrils from shoulders
            for (int t = -1; t <= 1; t += 2)
            {
                Vector2 root = new(b.Center.X + t * 8, b.Y + 14);
                float sway = MathF.Sin(_animTime * 5f + t) * 5f;
                Vector2 tip = root + new Vector2(t * 10f + sway, -10f);
                ParticleSystem.DrawLine(sb, _pixel, root, tip, aura * 0.85f, 1.5f);
            }
        }

        // Protective shield ring overlay while connected to active Omnik tethers
        if (isShielded)
        {
            float shieldPulse = 0.65f + 0.35f * MathF.Sin(_animTime * 6f);
            ParticleSystem.DrawCircleOutline(sb, _pixel, boss.Center, 22f, new Color(255, 196, 68) * shieldPulse, 1.5f);
        }

        if (boss.IsTelegraphingEmp)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(_animTime * 22f);
            ParticleSystem.DrawCircleOutline(sb, _pixel, boss.Center, PuppeteerBoss.EmpRadius, new Color(255, 72, 72) * pulse, 2f);
        }

        if (boss.IsStunned)
        {
            PixelFont.DrawStringCentered(sb, _pixel, "ZWARCIE!", new Vector2(b.Center.X, b.Y - 10), new Color(255, 220, 80), 1);
        }
    }

    private void DrawProjectiles(SpriteBatch sb, IReadOnlyList<Projectile> projectiles)
    {
        for (int i = 0; i < projectiles.Count; i++)
        {
            Projectile p = projectiles[i];
            if (!p.IsAlive)
                continue;

            Color c = p.IsPlayerOwned ? GetElementColor(p.Element) : new Color(255, 78, 78);
            int size = Math.Max(4, (int)MathF.Round(p.Radius * 2f));
            int x = (int)MathF.Round(p.Position.X - size * 0.5f);
            int y = (int)MathF.Round(p.Position.Y - size * 0.5f);

            if (p.CutsTethers)
            {
                // Flat spinning Hydro-Slash disc
                sb.Draw(_pixel, new Rectangle(x - 2, y + size / 2 - 2, size + 4, 4), c);
                sb.Draw(_pixel, new Rectangle(x, y + size / 2 - 1, size, 2), Color.White);
            }
            else
            {
                sb.Draw(_pixel, new Rectangle(x, y, size, size), c);
                sb.Draw(_pixel, new Rectangle(x + 1, y + 1, Math.Max(1, size - 2), Math.Max(1, size - 2)), Color.White * 0.7f);
            }
        }
    }

    private void DrawAssistGhosts(SpriteBatch sb, IReadOnlyList<AssistGhost> ghosts)
    {
        for (int i = 0; i < ghosts.Count; i++)
        {
            AssistGhost g = ghosts[i];
            if (!g.IsAlive)
                continue;

            Color c = GetHeroColor(g.HeroId) * 0.75f;
            int x = (int)MathF.Round(g.Position.X - 7f);
            int y = (int)MathF.Round(g.Position.Y - 26f);
            sb.Draw(_pixel, new Rectangle(x, y, 14, 26), c);
            PixelFont.DrawStringCentered(sb, _pixel, g.MoveName, new Vector2(g.Position.X, y - 7), Color.White, 1);
        }
    }

    private void DrawHud(SpriteBatch sb, GameSession session)
    {
        // Top-left: P1..P4 Hero Cards (960x540 HUD space)
        for (int i = 0; i < session.Heroes.Count; i++)
        {
            HeroEntity h = session.Heroes[i];
            int cardX = 16 + i * 228;
            int cardY = 12;
            Color pColor = GetPlayerColor(h.PlayerIndex);

            sb.Draw(_pixel, new Rectangle(cardX, cardY, 216, 68), new Color(10, 14, 24, 200));
            sb.Draw(_pixel, new Rectangle(cardX, cardY, 216, 2), pColor);

            string title = $"P{h.PlayerIndex + 1} {h.Codename.ToUpperInvariant()}";
            PixelFont.DrawString(sb, _pixel, title, new Vector2(cardX + 8, cardY + 6), pColor, 2);

            // HP bar
            DrawBar(sb, cardX + 8, cardY + 24, 128, 8, h.Hp / h.MaxHp, new Color(68, 214, 118));
            // MP bar
            DrawBar(sb, cardX + 8, cardY + 36, 128, 6, h.Mp / h.MaxMp, new Color(76, 201, 240));
            // Ultimate bar
            DrawBar(sb, cardX + 8, cardY + 46, 128, 6, h.UltimateCharge / 100f, new Color(255, 209, 102));

            // LB / RB Assist badges
            string lbText = h.LeftAssistCooldown > 0f ? $"LB:{(int)MathF.Ceiling(h.LeftAssistCooldown)}" : $"LB:{h.LeftAssistHero.ToString()[..2].ToUpperInvariant()}";
            string rbText = h.RightAssistCooldown > 0f ? $"RB:{(int)MathF.Ceiling(h.RightAssistCooldown)}" : $"RB:{h.RightAssistHero.ToString()[..2].ToUpperInvariant()}";
            Color lbColor = h.LeftAssistCooldown > 0f ? new Color(130, 140, 155) : new Color(190, 245, 255);
            Color rbColor = h.RightAssistCooldown > 0f ? new Color(130, 140, 155) : new Color(190, 245, 255);
            PixelFont.DrawString(sb, _pixel, lbText, new Vector2(cardX + 144, cardY + 24), lbColor, 2);
            PixelFont.DrawString(sb, _pixel, rbText, new Vector2(cardX + 144, cardY + 42), rbColor, 2);
        }

        // Top-right: Boss HP + Stagger ("ZWARCIE") + Phase banner
        if (session.Boss is { IsAlive: true } boss)
        {
            const int bx = 528;
            const int by = 12;
            const int bw = 416;
            sb.Draw(_pixel, new Rectangle(bx, by, bw, 64), new Color(12, 14, 24, 210));
            Color phaseColor = boss.Phase == OmnikMode.Connected
                ? new Color(255, 182, 38)
                : new Color(255, 72, 72);
            sb.Draw(_pixel, new Rectangle(bx, by, bw, 2), phaseColor);

            string phaseLabel = boss.Phase == OmnikMode.Connected
                ? "CONNECTED"
                : $"AUTOPILOT {boss.AutopilotTimer:0.0}S";
            PixelFont.DrawString(sb, _pixel, "VEKTOR", new Vector2(bx + 10, by + 6), Color.White, 2);
            PixelFont.DrawStringRight(sb, _pixel, phaseLabel, new Vector2(bx + bw - 10, by + 6), phaseColor, 2);

            DrawBar(sb, bx + 10, by + 26, bw - 20, 10, boss.Hp / boss.MaxHp, new Color(220, 58, 72));
            PixelFont.DrawString(sb, _pixel, "ZWARCIE", new Vector2(bx + 10, by + 42), new Color(255, 215, 100), 2);
            DrawBar(sb, bx + 104, by + 44, bw - 114, 8, boss.Stagger / boss.MaxStagger, new Color(255, 215, 90));
        }

        // Top-right: Procedural Biome Minimap + Active Seed
        if (session.Map.Rooms.Count > 0)
        {
            int minimapTopY = session.Boss is { IsAlive: true } ? 42 : 6;
            DrawMinimap(sb, session, minimapTopY);
        }

        // Bottom-left: M.I.M.I.R. ("Mimor") glass-tube cat hologram portrait + dry radio dialogue box
        if (!string.IsNullOrWhiteSpace(session.MimorRadioMessage) && session.MimorRadioTimer > 0f)
        {
            DrawMimorRadioBox(sb, session.MimorRadioMessage);
        }

        // Victory / Defeat Banner
        if (session.IsVictory || session.IsDefeat)
        {
            sb.Draw(_pixel, new Rectangle(220, 216, 520, 92), new Color(8, 12, 22, 230));
            Color border = session.IsVictory ? new Color(90, 245, 170) : new Color(255, 75, 75);
            sb.Draw(_pixel, new Rectangle(220, 216, 520, 4), border);
            sb.Draw(_pixel, new Rectangle(220, 304, 520, 4), border);
            string banner = session.IsVictory ? "SECTOR CLEARED" : "SQUAD DOWN";
            PixelFont.DrawStringCentered(sb, _pixel, banner, new Vector2(480, 252), border, 4);
            PixelFont.DrawStringCentered(sb, _pixel, "M.I.M.I.R. STANDING BY", new Vector2(480, 284), Color.LightGray, 2);
        }
    }

    private void DrawMinimap(SpriteBatch sb, GameSession session, int topY)
    {
        IReadOnlyList<PlacedRoom> rooms = session.Map.Rooms;
        if (rooms.Count == 0)
        {
            return;
        }

        int minGx = int.MaxValue;
        int maxGx = int.MinValue;
        int minGy = int.MaxValue;
        int maxGy = int.MinValue;

        for (int i = 0; i < rooms.Count; i++)
        {
            PlacedRoom r = rooms[i];
            if (r.GridX < minGx) minGx = r.GridX;
            if (r.GridX > maxGx) maxGx = r.GridX;
            if (r.GridY < minGy) minGy = r.GridY;
            if (r.GridY > maxGy) maxGy = r.GridY;
        }

        int cols = maxGx - minGx + 1;
        int rows = maxGy - minGy + 1;

        const int pad = 5;
        const int gap = 2;
        const int maxGridW = 104;
        const int maxGridH = 56;

        int cellW = Math.Clamp((maxGridW - Math.Max(0, cols - 1) * gap) / Math.Max(1, cols), 6, 12);
        int cellH = Math.Clamp((maxGridH - Math.Max(0, rows - 1) * gap) / Math.Max(1, rows), 4, 8);

        int gridW = cols * cellW + Math.Max(0, cols - 1) * gap;
        int gridH = rows * cellH + Math.Max(0, rows - 1) * gap;

        int panelW = Math.Max(gridW + pad * 2, 48);
        int panelH = gridH + pad * 2;
        int panelX = GameConstants.VirtualWidth - 8 - panelW;
        int panelY = topY;

        // Nordic-industrial translucent backdrop & bracket corners
        sb.Draw(_pixel, new Rectangle(panelX, panelY, panelW, panelH), new Color(10, 14, 24, 205));
        DrawBracketCorners(sb, panelX, panelY, panelW, panelH, new Color(76, 168, 204, 195));

        int originX = panelX + (panelW - gridW) / 2;
        int originY = panelY + pad;

        HeroEntity? p1 = session.Heroes.Count > 0 ? session.Heroes[0] : null;
        int tileSize = session.Map.TileSize;

        // 1. Draw doorway connectors between adjacent rooms
        Color connectorColor = new Color(140, 174, 196, 180);
        for (int i = 0; i < rooms.Count; i++)
        {
            PlacedRoom room = rooms[i];
            int rx = originX + (room.GridX - minGx) * (cellW + gap);
            int ry = originY + (room.GridY - minGy) * (cellH + gap);

            if (room.ConnectedDoors.HasFlag(DoorDirection.Right))
            {
                sb.Draw(_pixel, new Rectangle(rx + cellW, ry + cellH / 2 - 1, gap, 2), connectorColor);
            }

            if (room.ConnectedDoors.HasFlag(DoorDirection.Bottom))
            {
                sb.Draw(_pixel, new Rectangle(rx + cellW / 2 - 1, ry + cellH, 2, gap), connectorColor);
            }
        }

        // 2. Draw room rectangles + highlight P1's active room + player dot
        for (int i = 0; i < rooms.Count; i++)
        {
            PlacedRoom room = rooms[i];
            int rx = originX + (room.GridX - minGx) * (cellW + gap);
            int ry = originY + (room.GridY - minGy) * (cellH + gap);

            bool hasPlayer = p1 is not null && room.ContainsWorldPoint(p1.Center, tileSize);
            Color fill = GetMinimapRoomColor(room.Type);
            sb.Draw(_pixel, new Rectangle(rx, ry, cellW, cellH), hasPlayer ? fill : fill * 0.78f);

            if (hasPlayer && p1 is not null)
            {
                Color hi = new Color(235, 250, 255);
                sb.Draw(_pixel, new Rectangle(rx - 1, ry - 1, cellW + 2, 1), hi);
                sb.Draw(_pixel, new Rectangle(rx - 1, ry + cellH, cellW + 2, 1), hi);
                sb.Draw(_pixel, new Rectangle(rx - 1, ry, 1, cellH), hi);
                sb.Draw(_pixel, new Rectangle(rx + cellW, ry, 1, cellH), hi);

                Rectangle worldBounds = room.GetWorldBounds(tileSize);
                float normX = Math.Clamp((p1.Center.X - worldBounds.X) / Math.Max(1f, worldBounds.Width), 0f, 1f);
                float normY = Math.Clamp((p1.Center.Y - worldBounds.Y) / Math.Max(1f, worldBounds.Height), 0f, 1f);
                int dotX = rx + (int)MathF.Round(normX * Math.Max(0, cellW - 2));
                int dotY = ry + (int)MathF.Round(normY * Math.Max(0, cellH - 2));
                sb.Draw(_pixel, new Rectangle(dotX, dotY, 2, 2), Color.White);
            }
        }

        // 3. Active seed + live reroll hint beneath minimap
        string seedLabel = $"SEED {session.Map.Seed}  [F5]";
        PixelFont.DrawStringRight(
            sb,
            _pixel,
            seedLabel,
            new Vector2(GameConstants.VirtualWidth - 8, panelY + panelH + 3),
            new Color(168, 198, 218),
            1);
    }

    private static Color GetMinimapRoomColor(RoomType type) => type switch
    {
        RoomType.Start => new Color(64, 228, 255),
        RoomType.Treasure => new Color(255, 198, 72),
        RoomType.Shrine => new Color(92, 232, 178),
        RoomType.Boss => new Color(230, 62, 78),
        RoomType.Exit => new Color(195, 240, 255),
        RoomType.Vertical => new Color(112, 134, 162),
        RoomType.Corridor => new Color(82, 100, 124),
        _ => new Color(98, 118, 146)
    };

    private void DrawMimorRadioBox(SpriteBatch sb, string message)
    {
        const int boxX = 16;
        const int boxY = 448;
        const int boxW = 928;
        const int boxH = 76;

        sb.Draw(_pixel, new Rectangle(boxX, boxY, boxW, boxH), new Color(10, 16, 26, 224));
        sb.Draw(_pixel, new Rectangle(boxX, boxY, boxW, 2), new Color(110, 235, 175));
        sb.Draw(_pixel, new Rectangle(boxX, boxY + boxH - 2, boxW, 2), new Color(64, 130, 104));

        // Glass-tube cooling frame (copper + frosted glass + cat hologram)
        const int tubeX = boxX + 12;
        const int tubeY = boxY + 8;
        sb.Draw(_pixel, new Rectangle(tubeX, tubeY, 52, 60), new Color(148, 92, 54)); // copper frame
        sb.Draw(_pixel, new Rectangle(tubeX + 4, tubeY + 4, 44, 52), new Color(20, 42, 52)); // frosted glass interior
        sb.Draw(_pixel, new Rectangle(tubeX + 6, tubeY + 6, 4, 48), new Color(140, 220, 210, 80)); // glass highlight

        // Cat hologram (black & white cat, asymmetric white nose mark, black chin patch, light-green eyes)
        int bob = (int)MathF.Round(MathF.Sin(_animTime * 3.5f)) * 2;
        int catX = tubeX + 12;
        int catY = tubeY + 16 + bob;
        // Ears
        sb.Draw(_pixel, new Rectangle(catX + 2, catY, 6, 6), new Color(28, 30, 36));
        sb.Draw(_pixel, new Rectangle(catX + 20, catY, 6, 6), new Color(28, 30, 36));
        // Head
        sb.Draw(_pixel, new Rectangle(catX + 2, catY + 6, 24, 20), new Color(30, 32, 38));
        // White muzzle + asymmetric white nose mark
        sb.Draw(_pixel, new Rectangle(catX + 8, catY + 16, 12, 8), new Color(236, 242, 245));
        sb.Draw(_pixel, new Rectangle(catX + 10, catY + 12, 6, 4), new Color(236, 242, 245));
        // Black chin patch
        sb.Draw(_pixel, new Rectangle(catX + 12, catY + 24, 6, 4), new Color(20, 22, 26));
        // Cool light-green eyes
        sb.Draw(_pixel, new Rectangle(catX + 6, catY + 12, 4, 4), new Color(132, 255, 178));
        sb.Draw(_pixel, new Rectangle(catX + 18, catY + 12, 4, 4), new Color(132, 255, 178));

        // Radio text
        PixelFont.DrawString(sb, _pixel, "M.I.M.I.R. // SVALBARD", new Vector2(boxX + 76, boxY + 10), new Color(132, 255, 178), 2);
        string trimmed = message.Length > 68 ? message[..65] + "..." : message;
        PixelFont.DrawString(sb, _pixel, trimmed, new Vector2(boxX + 76, boxY + 34), new Color(230, 238, 245), 2);
    }

    private void DrawBar(SpriteBatch sb, int x, int y, int width, int height, float ratio, Color fill)
    {
        sb.Draw(_pixel, new Rectangle(x, y, width, height), new Color(24, 28, 38));
        int fillW = (int)MathF.Round(width * Math.Clamp(ratio, 0f, 1f));
        if (fillW > 0)
        {
            sb.Draw(_pixel, new Rectangle(x, y, fillW, height), fill);
        }
    }

    private static Color GetPlayerColor(int playerIndex) => playerIndex switch
    {
        0 => new Color(64, 228, 255),
        1 => new Color(255, 182, 56),
        2 => new Color(255, 102, 102),
        _ => new Color(110, 245, 145)
    };

    private static Color GetElementColor(ElementType element) => element switch
    {
        ElementType.Water => new Color(72, 224, 255),
        ElementType.Fire => new Color(255, 108, 56),
        ElementType.Earth => new Color(180, 205, 88),
        ElementType.Air => new Color(220, 245, 255),
        ElementType.Electricity => new Color(255, 214, 82),
        _ => Color.White
    };

    private static Color GetHeroColor(HeroId heroId) => heroId switch
    {
        HeroId.Kael => new Color(72, 224, 255),
        HeroId.Magma => new Color(255, 108, 42),
        HeroId.Fia => new Color(255, 108, 56),
        HeroId.Erda => new Color(180, 205, 88),
        HeroId.Vind => new Color(220, 245, 255),
        HeroId.Volt => new Color(255, 214, 82),
        _ => Color.White
    };

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _valparaisoTileset?.Dispose();
        _valparaisoTileset = null;
        foreach (SpriteStrip strip in _sprites.Values)
        {
            strip.Texture.Dispose();
        }
        _sprites.Clear();
        _pixel.Dispose();
    }
}
