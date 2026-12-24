using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class Transition : IDisposable
{
    private const float MaskSoftness = 0.08f;

    private static readonly BlendState AlphaOnly = new()
    {
        ColorWriteChannels = ColorWriteChannels.Alpha,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.One,
        AlphaDestinationBlend = Blend.Zero
    };

    private readonly GraphicsDevice _graphicsDevice;
    private readonly SpriteBatch _spriteBatch;
    private readonly Point _stageSize;
    private readonly Tween _progress = new(1f);

    private RenderTarget2D _snapshot;
    private RenderTarget2D _spare;
    private TransitionMask _mask;
    private Texture2D _maskTexture;
    private Color[] _maskPixels;

    public bool IsActive => _progress.IsActive;

    public Transition(SpriteBatch spriteBatch, Point stageSize)
    {
        _graphicsDevice = spriteBatch.GraphicsDevice;
        _spriteBatch = spriteBatch;
        _stageSize = stageSize;
        _snapshot = CreateTarget();
        _spare = CreateTarget();
    }

    public void Start(Action drawOldImage, float seconds, TransitionMask mask = null)
    {
        _graphicsDevice.SetRenderTarget(_spare);
        _graphicsDevice.Clear(Color.Black);

        try
        {
            drawOldImage();
            Draw();
        }
        finally
        {
            _graphicsDevice.SetRenderTarget(null);
        }

        (_snapshot, _spare) = (_spare, _snapshot);

        _mask = mask;
        _progress.Start(0f, 0f);
        _progress.Start(1f, seconds);
    }

    public void Update(float deltaSeconds)
    {
        if (!IsActive)
            return;

        _progress.Update(deltaSeconds);

        if (IsActive && _mask is not null)
            ApplyMask();
    }

    public void Draw()
    {
        if (!IsActive)
            return;

        float opacity = _mask is null ? 1f - _progress.Value : 1f;

        _spriteBatch.Begin(blendState: StageBlend.State, samplerState: SamplerState.LinearClamp);
        _spriteBatch.Draw(_snapshot, new Rectangle(Point.Zero, _stageSize), new Color(1f, 1f, 1f, opacity));
        _spriteBatch.End();
    }

    public void Stop() => _progress.Start(1f, 0f);

    public void Dispose()
    {
        _snapshot.Dispose();
        _spare.Dispose();
        _maskTexture?.Dispose();
    }

    private void ApplyMask()
    {
        _maskTexture ??= new Texture2D(_graphicsDevice, TransitionMask.Size.X, TransitionMask.Size.Y);
        _maskPixels ??= new Color[TransitionMask.Size.X * TransitionMask.Size.Y];
        _mask.FillAlpha(_maskPixels, _progress.Value, MaskSoftness);
        _maskTexture.SetData(_maskPixels);

        _graphicsDevice.SetRenderTarget(_snapshot);
        _spriteBatch.Begin(blendState: AlphaOnly, samplerState: SamplerState.LinearClamp);
        _spriteBatch.Draw(_maskTexture, _snapshot.Bounds, Color.White);
        _spriteBatch.End();
        _graphicsDevice.SetRenderTarget(null);
    }

    private RenderTarget2D CreateTarget()
    {
        return new RenderTarget2D(
            _graphicsDevice, _stageSize.X, _stageSize.Y, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
    }
}
