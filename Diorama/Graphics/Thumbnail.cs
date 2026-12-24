using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public static class Thumbnail
{
    private const int HalvingCount = 2;

    public static Texture2D Load(GraphicsDevice graphicsDevice, string path)
    {
        try
        {
            return File.Exists(path) ? Texture2D.FromFile(graphicsDevice, path) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static byte[] Capture(SpriteBatch spriteBatch, Point stageSize, Action draw)
    {
        using RenderTarget2D image = Draw(spriteBatch, stageSize, draw, HalvingCount);
        using var stream = new MemoryStream();
        image.SaveAsPng(stream, image.Width, image.Height);
        return stream.ToArray();
    }

    public static PreviewPicture CapturePreview(SpriteBatch spriteBatch, Point stageSize, Action draw)
    {
        using RenderTarget2D image = Draw(spriteBatch, stageSize, draw, halvingCount: 1);
        var pixels = new byte[image.Width * image.Height * PreviewReply.BytesPerPixel];
        image.GetData(pixels);
        return new PreviewPicture(new Point(image.Width, image.Height), pixels);
    }

    private static RenderTarget2D Draw(SpriteBatch spriteBatch, Point stageSize, Action draw, int halvingCount)
    {
        GraphicsDevice graphicsDevice = spriteBatch.GraphicsDevice;
        var image = new RenderTarget2D(graphicsDevice, stageSize.X, stageSize.Y);

        graphicsDevice.SetRenderTarget(image);
        graphicsDevice.Clear(Color.Black);

        try
        {
            draw();
        }
        catch (GameFileException)
        {
            graphicsDevice.SetRenderTarget(null);
            image.Dispose();
            throw;
        }

        for (int count = 0; count < halvingCount; count++)
            image = Halve(spriteBatch, image);

        graphicsDevice.SetRenderTarget(null);
        return image;
    }

    private static RenderTarget2D Halve(SpriteBatch spriteBatch, RenderTarget2D image)
    {
        var half = new RenderTarget2D(spriteBatch.GraphicsDevice, image.Width / 2, image.Height / 2);

        spriteBatch.GraphicsDevice.SetRenderTarget(half);
        spriteBatch.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(image, half.Bounds, Color.White);
        spriteBatch.End();
        image.Dispose();

        return half;
    }
}
