using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class ArrowMark : IDisposable
{
    private const float BobSpeed = 4f;
    private const float BobDistance = 5f;

    public static readonly Point Size = new(26, 16);

    private readonly Texture2D _texture;
    private float _elapsedSeconds;

    public ArrowMark(GraphicsDevice graphicsDevice)
    {
        _texture = ShapeTextures.DownArrow(graphicsDevice, Size);
    }

    public void Update(float deltaSeconds) => _elapsedSeconds += deltaSeconds;

    public void Draw(SpriteBatch spriteBatch, Vector2 position, Color color)
    {
        float bob = MathF.Sin(_elapsedSeconds * BobSpeed) * BobDistance;

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(_texture, position + new Vector2(0f, bob), color * 0.85f);
        spriteBatch.End();
    }

    public void Dispose() => _texture.Dispose();
}
