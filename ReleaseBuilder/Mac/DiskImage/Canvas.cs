using System;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using StbTrueTypeSharp;

namespace Diorama.ReleaseBuilder;

public sealed class Canvas
{
    private const float UnknownGlyphWidth = 0.8f;

    private readonly Vector3[] _pixels;

    public int Width { get; }
    public int Height { get; }

    public Canvas(int width, int height)
    {
        Width = width;
        Height = height;
        _pixels = new Vector3[width * height];
    }

    public void FillGradient(Color top, Color bottom)
    {
        Draw(new Rectangle(0, 0, Width, Height), (_, y) => Vector4.Lerp(top.ToVector4(), bottom.ToVector4(), y / Height));
    }

    public void DrawPicture(Picture picture)
    {
        float scale = Math.Min((float)picture.Width / Width, (float)picture.Height / Height);
        float left = (picture.Width - Width * scale) / 2f;
        float top = (picture.Height - Height * scale) / 2f;

        Draw(new Rectangle(0, 0, Width, Height), (x, y) => Average(
            picture, left + (x - 0.5f) * scale, top + (y - 0.5f) * scale, Math.Max(scale, 1f)));
    }

    public void DrawPanel(Rectangle area, PanelLook look, float scale)
    {
        float radius = Math.Min(look.Corner * scale, Math.Min(area.Width, area.Height) / 2f);
        float borderWidth = look.BorderWidth * scale;
        Vector4 top = new(look.Color.ToVector3(), look.Opacity);
        Vector4 bottom = new(look.BottomColor.ToVector3(), look.BottomOpacity);
        Vector4 border = new(look.BorderColor.ToVector3(), look.BorderOpacity);

        Draw(area, (x, y) =>
        {
            float distance = GetDistanceToEdge(area, radius, x, y);
            float edge = borderWidth > 0f ? Math.Clamp(distance + borderWidth + 0.5f, 0f, 1f) : 0f;
            Vector4 color = Vector4.Lerp(Vector4.Lerp(top, bottom, (y - area.Y) / area.Height), border, edge);

            return color with { W = color.W * Math.Clamp(0.5f - distance, 0f, 1f) };
        });
    }

    public void DrawRightArrow(Rectangle area, Color color, float opacity)
    {
        Draw(area, (x, y) =>
        {
            float halfHeight = area.Height / 2f * (1f - (x - area.X) / area.Width);
            float distance = Math.Abs(y - area.Y - area.Height / 2f) - halfHeight;
            return new Vector4(color.ToVector3(), opacity * Math.Clamp(0.5f - distance, 0f, 1f));
        });
    }

    public unsafe void DrawCenteredText(string text, byte[] font, float size, int centerX, int baseline, Color color)
    {
        StbTrueType.stbtt_fontinfo information = StbTrueType.CreateFont(font, 0);
        float scale = StbTrueType.stbtt_ScaleForPixelHeight(information, size);
        float x = centerX - MeasureText(text, font, size) / 2f;

        foreach (char character in text)
        {
            int glyphWidth, glyphHeight, offsetX, offsetY;
            byte* glyph = StbTrueType.stbtt_GetCodepointBitmapSubpixel(
                information, scale, scale, x - MathF.Floor(x), 0f, character, &glyphWidth, &glyphHeight, &offsetX, &offsetY);

            for (int row = 0; row < glyphHeight; row++)
            {
                for (int column = 0; column < glyphWidth; column++)
                {
                    Blend(
                        (int)MathF.Floor(x) + offsetX + column,
                        baseline + offsetY + row,
                        new Vector4(color.ToVector3(), glyph[row * glyphWidth + column] / 255f)
                    );
                }
            }

            if (glyph != null)
                StbTrueType.stbtt_FreeBitmap(glyph, null);

            x += GetAdvance(information, character) * scale;
        }
    }

    public static float MeasureText(string text, byte[] font, float size)
    {
        StbTrueType.stbtt_fontinfo information = StbTrueType.CreateFont(font, 0);
        float scale = StbTrueType.stbtt_ScaleForPixelHeight(information, size);
        float width = 0f;

        foreach (char character in text)
        {
            bool isKnown = StbTrueType.stbtt_FindGlyphIndex(information, character) != 0;
            width += isKnown ? GetAdvance(information, character) * scale : size * UnknownGlyphWidth;
        }

        return width;
    }

    public byte[] GetRgb()
    {
        var content = new byte[_pixels.Length * 3];

        for (int index = 0; index < _pixels.Length; index++)
        {
            content[index * 3] = ToByte(_pixels[index].X);
            content[index * 3 + 1] = ToByte(_pixels[index].Y);
            content[index * 3 + 2] = ToByte(_pixels[index].Z);
        }

        return content;
    }

    private void Draw(Rectangle area, Func<float, float, Vector4> getColor)
    {
        Parallel.For(area.Top, area.Bottom, y =>
        {
            for (int x = area.Left; x < area.Right; x++)
                Blend(x, y, getColor(x + 0.5f, y + 0.5f));
        });
    }

    private void Blend(int x, int y, Vector4 color)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return;

        ref Vector3 pixel = ref _pixels[y * Width + x];
        pixel = Vector3.Lerp(pixel, new Vector3(color.X, color.Y, color.Z), color.W);
    }

    private static Vector4 Average(Picture picture, float left, float top, float size)
    {
        Vector4 total = Vector4.Zero;
        float weight = 0f;

        for (int y = (int)top; y < top + size && y < picture.Height; y++)
        {
            float height = Math.Min(y + 1f, top + size) - Math.Max(y, top);

            for (int x = (int)left; x < left + size && x < picture.Width; x++)
            {
                float share = height * (Math.Min(x + 1f, left + size) - Math.Max(x, left));
                total += picture.Pixels[y * picture.Width + x].ToVector4() * share;
                weight += share;
            }
        }

        return weight > 0f ? total / weight : Vector4.Zero;
    }

    private static float GetDistanceToEdge(Rectangle area, float radius, float x, float y)
    {
        float offsetX = Math.Abs(x - area.X - area.Width / 2f) - area.Width / 2f + radius;
        float offsetY = Math.Abs(y - area.Y - area.Height / 2f) - area.Height / 2f + radius;
        float outside = new Vector2(Math.Max(offsetX, 0f), Math.Max(offsetY, 0f)).Length();

        return outside + Math.Min(Math.Max(offsetX, offsetY), 0f) - radius;
    }

    private static unsafe int GetAdvance(StbTrueType.stbtt_fontinfo font, char character)
    {
        int advance, leftBearing;
        StbTrueType.stbtt_GetCodepointHMetrics(font, character, &advance, &leftBearing);
        return advance;
    }

    private static byte ToByte(float value) => (byte)Math.Clamp(value * 255f + 0.5f, 0f, 255f);
}
