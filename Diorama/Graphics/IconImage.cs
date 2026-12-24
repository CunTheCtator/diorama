using System;
using Microsoft.Xna.Framework;

namespace Diorama;

public static class IconImage
{
    public static Color[] FitToSquare(Color[] source, int sourceWidth, int sourceHeight, int size)
    {
        float scale = Math.Max(sourceWidth, sourceHeight) / (float)size;
        int width = Math.Clamp((int)MathF.Round(sourceWidth / scale), 1, size);
        int height = Math.Clamp((int)MathF.Round(sourceHeight / scale), 1, size);
        int left = (size - width) / 2;
        int top = (size - height) / 2;
        var icon = new Color[size * size];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int sourceLeft = x * sourceWidth / width;
                int sourceTop = y * sourceHeight / height;
                int sourceRight = Math.Max(sourceLeft + 1, (x + 1) * sourceWidth / width);
                int sourceBottom = Math.Max(sourceTop + 1, (y + 1) * sourceHeight / height);

                icon[(top + y) * size + left + x] =
                    Average(source, sourceWidth, sourceLeft, sourceTop, sourceRight, sourceBottom);
            }
        }

        return icon;
    }

    private static Color Average(Color[] pixels, int stride, int left, int top, int right, int bottom)
    {
        long red = 0, green = 0, blue = 0, alpha = 0;

        for (int y = top; y < bottom; y++)
        {
            for (int x = left; x < right; x++)
            {
                Color pixel = pixels[y * stride + x];
                red += pixel.R * pixel.A;
                green += pixel.G * pixel.A;
                blue += pixel.B * pixel.A;
                alpha += pixel.A;
            }
        }

        if (alpha == 0)
            return Color.Transparent;

        int count = (right - left) * (bottom - top);
        return new Color((int)(red / alpha), (int)(green / alpha), (int)(blue / alpha), (int)(alpha / count));
    }
}
