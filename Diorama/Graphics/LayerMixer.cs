using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public static class LayerMixer
{
    public static Texture2D Combine(GraphicsDevice graphicsDevice, IReadOnlyList<Texture2D> layers)
    {
        Texture2D bottom = layers[0];
        var pixels = new Color[bottom.Width * bottom.Height];
        var layerPixels = new Color[pixels.Length];
        bottom.GetData(pixels);

        for (int index = 1; index < layers.Count; index++)
        {
            layers[index].GetData(layerPixels);
            AddLayer(pixels, layerPixels);
        }

        var texture = new Texture2D(graphicsDevice, bottom.Width, bottom.Height);
        texture.SetData(pixels);
        return texture;
    }

    private static void AddLayer(Color[] pixels, Color[] layer)
    {
        for (int index = 0; index < pixels.Length; index++)
        {
            Color top = layer[index];

            if (top.A == 255)
                pixels[index] = top;
            else if (top.A > 0)
                pixels[index] = Mix(pixels[index], top);
        }
    }

    private static Color Mix(Color below, Color top)
    {
        int topWeight = top.A * 255;
        int belowWeight = below.A * (255 - top.A);
        int total = topWeight + belowWeight;

        return new Color(
            MixChannel(below.R, belowWeight, top.R, topWeight, total),
            MixChannel(below.G, belowWeight, top.G, topWeight, total),
            MixChannel(below.B, belowWeight, top.B, topWeight, total),
            (total + 127) / 255
        );
    }

    private static int MixChannel(int below, int belowWeight, int top, int topWeight, int total)
    {
        return (below * belowWeight + top * topWeight + total / 2) / total;
    }
}
