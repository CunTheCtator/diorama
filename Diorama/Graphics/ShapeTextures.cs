using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public static class ShapeTextures
{
    public static Texture2D RoundedPanel(
        GraphicsDevice graphicsDevice,
        Point size,
        float radius,
        Color top,
        Color bottom,
        Color border,
        float borderWidth)
    {
        return Create(graphicsDevice, size, (x, y) =>
        {
            float distance = DistanceToRoundedEdge(x, y, size, radius);
            float shape = MathHelper.Clamp(0.5f - distance, 0f, 1f);
            float edge = MathHelper.Clamp(distance + borderWidth + 0.5f, 0f, 1f);

            Color fill = Color.Lerp(top, bottom, y / size.Y);
            return Color.Lerp(fill, border, edge) * shape;
        });
    }

    public static Texture2D DownArrow(GraphicsDevice graphicsDevice, Point size)
    {
        return Create(graphicsDevice, size, (x, y) =>
        {
            float halfWidth = size.X / 2f * (1f - y / size.Y);
            float distance = Math.Abs(x - size.X / 2f) - halfWidth;
            return Color.White * MathHelper.Clamp(0.5f - distance, 0f, 1f);
        });
    }

    public static Texture2D Gradient(GraphicsDevice graphicsDevice, int height, Color top, Color bottom)
    {
        return Create(graphicsDevice, new Point(1, height), (_, y) => Color.Lerp(top, bottom, y / height));
    }

    private static Texture2D Create(GraphicsDevice graphicsDevice, Point size, Func<float, float, Color> getColor)
    {
        var pixels = new Color[size.X * size.Y];

        for (int y = 0; y < size.Y; y++)
        {
            for (int x = 0; x < size.X; x++)
                pixels[y * size.X + x] = getColor(x + 0.5f, y + 0.5f);
        }

        var texture = new Texture2D(graphicsDevice, size.X, size.Y);
        texture.SetData(pixels);
        return texture;
    }

    private static float DistanceToRoundedEdge(float x, float y, Point size, float radius)
    {
        float offsetX = Math.Abs(x - size.X / 2f) - size.X / 2f + radius;
        float offsetY = Math.Abs(y - size.Y / 2f) - size.Y / 2f + radius;
        float outside = new Vector2(Math.Max(offsetX, 0f), Math.Max(offsetY, 0f)).Length();

        return outside + Math.Min(Math.Max(offsetX, offsetY), 0f) - radius;
    }
}
