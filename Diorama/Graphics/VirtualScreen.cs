using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class VirtualScreen : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly RenderTarget2D _renderTarget;

    public Point Size { get; }

    public VirtualScreen(GraphicsDevice graphicsDevice, Point size)
    {
        _graphicsDevice = graphicsDevice;
        _renderTarget = new RenderTarget2D(graphicsDevice, size.X, size.Y);
        Size = size;
    }

    public void Begin()
    {
        _graphicsDevice.SetRenderTarget(_renderTarget);
        _graphicsDevice.Clear(Color.Black);
    }

    public void Present(SpriteBatch spriteBatch)
    {
        _graphicsDevice.SetRenderTarget(null);
        _graphicsDevice.Clear(Color.Black);

        spriteBatch.Begin(
            blendState: BlendState.Opaque,
            samplerState: SamplerState.LinearClamp
        );
        spriteBatch.Draw(_renderTarget, FitTo(_graphicsDevice.Viewport), Color.White);
        spriteBatch.End();
    }

    public Point ToStage(Point windowPosition)
    {
        Rectangle area = FitTo(_graphicsDevice.Viewport);

        return new Point(
            (windowPosition.X - area.X) * Size.X / Math.Max(area.Width, 1),
            (windowPosition.Y - area.Y) * Size.Y / Math.Max(area.Height, 1)
        );
    }

    public void Dispose() => _renderTarget.Dispose();

    private Rectangle FitTo(Viewport viewport)
    {
        float scale = Math.Min(
            viewport.Width / (float)Size.X,
            viewport.Height / (float)Size.Y
        );

        int width = (int)(Size.X * scale);
        int height = (int)(Size.Y * scale);

        return new Rectangle(
            (viewport.Width - width) / 2,
            (viewport.Height - height) / 2,
            width,
            height
        );
    }
}
