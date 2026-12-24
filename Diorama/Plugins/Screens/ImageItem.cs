using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal sealed class ImageItem : ScreenItem
{
    private const byte MinSolidAlpha = 40;
    private const float HoverLight = 0.18f;

    private readonly Texture2D _texture;
    private readonly float _width;
    private readonly float _height;

    private bool[] _solidPixels;

    public bool IsHiddenUntilHovered { get; init; }
    public bool OwnsTexture { get; init; }

    public ImageItem(Texture2D texture, float? width, float? height)
    {
        float shape = texture.Width / (float)texture.Height;

        _texture = texture;
        _width = width ?? height * shape ?? texture.Width;
        _height = height ?? _width / shape;
    }

    internal override bool Contains(Point position)
    {
        int x = (int)MathF.Floor((position.X - X) * _texture.Width / _width);
        int y = (int)MathF.Floor((position.Y - Y) * _texture.Height / _height);

        return x >= 0 && y >= 0 && x < _texture.Width && y < _texture.Height && IsSolid(x, y);
    }

    internal override void Draw(SpriteBatch spriteBatch, bool isHovered)
    {
        if (IsHiddenUntilHovered && !isHovered)
            return;

        Draw(spriteBatch, StageBlend.State, Opacity);

        if (isHovered && !IsHiddenUntilHovered)
            Draw(spriteBatch, BlendState.Additive, Opacity * HoverLight);
    }

    internal override void Dispose()
    {
        if (OwnsTexture)
            _texture.Dispose();
    }

    private void Draw(SpriteBatch spriteBatch, BlendState blend, float opacity)
    {
        var scale = new Vector2(_width / _texture.Width, _height / _texture.Height);

        spriteBatch.Begin(blendState: blend, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(_texture, new Vector2(X, Y), null, new Color(1f, 1f, 1f, opacity), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        spriteBatch.End();
    }

    private bool IsSolid(int x, int y)
    {
        if (_solidPixels is null)
        {
            var pixels = new Color[_texture.Width * _texture.Height];
            _texture.GetData(pixels);
            _solidPixels = pixels.Select(pixel => pixel.A >= MinSolidAlpha).ToArray();
        }

        return _solidPixels[y * _texture.Width + x];
    }
}
