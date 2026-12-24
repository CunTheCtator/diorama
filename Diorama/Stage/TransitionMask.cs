using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class TransitionMask
{
    public static readonly Point Size = new(960, 540);

    private const int BlindCount = 9;

    private readonly byte[] _order;

    private TransitionMask(byte[] order)
    {
        _order = order;
    }

    public static TransitionMask FindBuiltIn(string name) => name switch
    {
        "circle" => Create((x, y) => new Vector2((x - 0.5f) * 16f, (y - 0.5f) * 9f).Length() / new Vector2(8f, 4.5f).Length()),
        "blinds" => Create((_, y) => y * BlindCount % 1f),
        _ => null
    };

    public static TransitionMask FindWipe(string side) => side switch
    {
        "left" => Create((x, _) => x),
        "right" => Create((x, _) => 1f - x),
        "top" => Create((_, y) => y),
        "bottom" => Create((_, y) => 1f - y),
        _ => null
    };

    public static TransitionMask FromImage(SpriteBatch spriteBatch, Texture2D image)
    {
        GraphicsDevice graphicsDevice = spriteBatch.GraphicsDevice;
        using var resized = new RenderTarget2D(graphicsDevice, Size.X, Size.Y);

        graphicsDevice.SetRenderTarget(resized);
        graphicsDevice.Clear(Color.White);
        spriteBatch.Begin(blendState: StageBlend.State, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(image, resized.Bounds, Color.White);
        spriteBatch.End();
        graphicsDevice.SetRenderTarget(null);

        var pixels = new Color[Size.X * Size.Y];
        resized.GetData(pixels);

        return new TransitionMask(Array.ConvertAll(pixels, pixel => (byte)(Brightness.Of(pixel) * 255f)));
    }

    public void FillAlpha(Color[] pixels, float progress, float softness)
    {
        var colors = new Color[256];
        float start = progress * (1f + softness) - softness;

        for (int level = 0; level < colors.Length; level++)
            colors[level] = Color.White * Math.Clamp((level / 255f - start) / softness, 0f, 1f);

        for (int index = 0; index < pixels.Length; index++)
            pixels[index] = colors[_order[index]];
    }

    private static TransitionMask Create(Func<float, float, float> getOrder)
    {
        var order = new byte[Size.X * Size.Y];

        for (int y = 0; y < Size.Y; y++)
        {
            for (int x = 0; x < Size.X; x++)
                order[y * Size.X + x] = (byte)(Math.Clamp(getOrder((x + 0.5f) / Size.X, (y + 0.5f) / Size.Y), 0f, 1f) * 255f);
        }

        return new TransitionMask(order);
    }
}
