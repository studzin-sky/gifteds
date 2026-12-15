using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Gifteds.Core.Rendering;

/// <summary>
/// Zero-dependency 5x7 bitmap pixel font renderer using a 1x1 white pixel texture.
/// Guarantees crisp HUD, damage numbers, and M.I.M.I.R. radio text on DesktopGL and WindowsDX12
/// without SpriteFont / .xnb Content Pipeline dependencies.
/// </summary>
public static class PixelFont
{
    public const int GlyphWidth = 5;
    public const int GlyphHeight = 7;
    public const int GlyphAdvance = 6;

    // Each glyph is 7 rows of 5-bit masks (MSB = leftmost pixel).
    private static readonly Dictionary<char, byte[]> Glyphs = new()
    {
        [' '] = [0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000],
        ['A'] = [0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
        ['B'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110],
        ['C'] = [0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110],
        ['D'] = [0b11100, 0b10010, 0b10001, 0b10001, 0b10001, 0b10010, 0b11100],
        ['E'] = [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b11111],
        ['F'] = [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b10000],
        ['G'] = [0b01110, 0b10001, 0b10000, 0b10111, 0b10001, 0b10001, 0b01111],
        ['H'] = [0b10001, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
        ['I'] = [0b01110, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
        ['J'] = [0b00111, 0b00010, 0b00010, 0b00010, 0b10010, 0b10010, 0b01100],
        ['K'] = [0b10001, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010, 0b10001],
        ['L'] = [0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b11111],
        ['M'] = [0b10001, 0b11011, 0b10101, 0b10101, 0b10001, 0b10001, 0b10001],
        ['N'] = [0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001],
        ['O'] = [0b01110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
        ['P'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10000, 0b10000, 0b10000],
        ['Q'] = [0b01110, 0b10001, 0b10001, 0b10001, 0b10101, 0b10010, 0b01101],
        ['R'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001],
        ['S'] = [0b01111, 0b10000, 0b10000, 0b01110, 0b00001, 0b00001, 0b11110],
        ['T'] = [0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100],
        ['U'] = [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
        ['V'] = [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100],
        ['W'] = [0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b11011, 0b10001],
        ['X'] = [0b10001, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001, 0b10001],
        ['Y'] = [0b10001, 0b10001, 0b01010, 0b00100, 0b00100, 0b00100, 0b00100],
        ['Z'] = [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b10000, 0b11111],
        ['0'] = [0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110],
        ['1'] = [0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
        ['2'] = [0b01110, 0b10001, 0b00001, 0b00110, 0b01000, 0b10000, 0b11111],
        ['3'] = [0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110],
        ['4'] = [0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010],
        ['5'] = [0b11111, 0b10000, 0b10000, 0b11110, 0b00001, 0b00001, 0b11110],
        ['6'] = [0b01110, 0b10000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110],
        ['7'] = [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000],
        ['8'] = [0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110],
        ['9'] = [0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00001, 0b01110],
        ['.'] = [0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b01100, 0b01100],
        [','] = [0b00000, 0b00000, 0b00000, 0b00000, 0b00100, 0b00100, 0b01000],
        [':'] = [0b00000, 0b01100, 0b01100, 0b00000, 0b01100, 0b01100, 0b00000],
        [';'] = [0b00000, 0b00100, 0b00100, 0b00000, 0b00100, 0b00100, 0b01000],
        ['!'] = [0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00000, 0b00100],
        ['?'] = [0b01110, 0b10001, 0b00001, 0b00110, 0b00100, 0b00000, 0b00100],
        ['-'] = [0b00000, 0b00000, 0b00000, 0b11111, 0b00000, 0b00000, 0b00000],
        ['+'] = [0b00000, 0b00100, 0b00100, 0b11111, 0b00100, 0b00100, 0b00000],
        ['/'] = [0b00001, 0b00010, 0b00010, 0b00100, 0b01000, 0b01000, 0b10000],
        ['('] = [0b00010, 0b00100, 0b01000, 0b01000, 0b01000, 0b00100, 0b00010],
        [')'] = [0b01000, 0b00100, 0b00010, 0b00010, 0b00010, 0b00100, 0b01000],
        ['['] = [0b01110, 0b01000, 0b01000, 0b01000, 0b01000, 0b01000, 0b01110],
        [']'] = [0b01110, 0b00010, 0b00010, 0b00010, 0b00010, 0b00010, 0b01110],
        ['\''] = [0b00100, 0b00100, 0b01000, 0b00000, 0b00000, 0b00000, 0b00000],
        ['"'] = [0b01010, 0b01010, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000],
        ['%'] = [0b11001, 0b11010, 0b00010, 0b00100, 0b01000, 0b01011, 0b10011],
        ['*'] = [0b00100, 0b10101, 0b01110, 0b11111, 0b01110, 0b10101, 0b00100],
        ['_'] = [0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b11111],
        ['='] = [0b00000, 0b00000, 0b11111, 0b00000, 0b11111, 0b00000, 0b00000],
        ['#'] = [0b01010, 0b11111, 0b01010, 0b01010, 0b11111, 0b01010, 0b00000],
        ['&'] = [0b01100, 0b10010, 0b10100, 0b01000, 0b10101, 0b10010, 0b01101],
    };

    private static char NormalizeChar(char c) => c switch
    {
        'ą' or 'Ą' => 'A',
        'ć' or 'Ć' => 'C',
        'ę' or 'Ę' => 'E',
        'ł' or 'Ł' => 'L',
        'ń' or 'Ń' => 'N',
        'ó' or 'Ó' => 'O',
        'ś' or 'Ś' => 'S',
        'ź' or 'Ź' or 'ż' or 'Ż' => 'Z',
        _ => char.ToUpperInvariant(c)
    };

    public static int MeasureWidth(string? text, int scale = 1)
    {
        if (string.IsNullOrEmpty(text))
            return 0;
        return (text.Length * GlyphAdvance - 1) * scale;
    }

    public static int LineHeight(int scale = 1) => GlyphHeight * scale;

    public static void DrawString(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        string? text,
        Vector2 position,
        Color color,
        int scale = 1,
        bool shadow = true)
    {
        if (string.IsNullOrEmpty(text))
            return;

        if (shadow)
        {
            var shadowColor = new Color(0, 0, 0, (int)(color.A * 0.78f));
            DrawStringCore(spriteBatch, pixel, text, position + new Vector2(scale, scale), shadowColor, scale);
        }

        DrawStringCore(spriteBatch, pixel, text, position, color, scale);
    }

    public static void DrawStringCentered(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        string? text,
        Vector2 center,
        Color color,
        int scale = 1,
        bool shadow = true)
    {
        if (string.IsNullOrEmpty(text))
            return;
        float w = MeasureWidth(text, scale);
        float h = LineHeight(scale);
        var pos = new Vector2(MathF.Round(center.X - w * 0.5f), MathF.Round(center.Y - h * 0.5f));
        DrawString(spriteBatch, pixel, text, pos, color, scale, shadow);
    }

    public static void DrawStringRight(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        string? text,
        Vector2 topRight,
        Color color,
        int scale = 1,
        bool shadow = true)
    {
        if (string.IsNullOrEmpty(text))
            return;
        float w = MeasureWidth(text, scale);
        var pos = new Vector2(MathF.Round(topRight.X - w), MathF.Round(topRight.Y));
        DrawString(spriteBatch, pixel, text, pos, color, scale, shadow);
    }

    private static void DrawStringCore(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        string text,
        Vector2 position,
        Color color,
        int scale)
    {
        int baseX = (int)MathF.Round(position.X);
        int baseY = (int)MathF.Round(position.Y);

        for (int i = 0; i < text.Length; i++)
        {
            char ch = NormalizeChar(text[i]);
            if (!Glyphs.TryGetValue(ch, out byte[]? rows))
                rows = Glyphs['?'];

            int charX = baseX + i * GlyphAdvance * scale;
            for (int row = 0; row < GlyphHeight; row++)
            {
                byte mask = rows[row];
                if (mask == 0)
                    continue;
                int py = baseY + row * scale;
                for (int col = 0; col < GlyphWidth; col++)
                {
                    if ((mask & (1 << (GlyphWidth - 1 - col))) != 0)
                    {
                        spriteBatch.Draw(
                            pixel,
                            new Rectangle(charX + col * scale, py, scale, scale),
                            color);
                    }
                }
            }
        }
    }
}
