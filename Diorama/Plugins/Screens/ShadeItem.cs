using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal sealed class ShadeItem : ScreenItem
{
    private readonly Texture2D _texture;

    public ShadeItem(DioramaEngine engine)
    {
        Color color = engine.Look.Menus.ShadeColor;
        _texture = ShapeTextures.Gradient(engine.GraphicsDevice, 1, color, color);
    }

    internal override void Draw(SpriteBatch spriteBatch, bool isHovered)
    {
        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(_texture, new Rectangle(Point.Zero, DioramaEngine.StageSize), Color.White * Opacity);
        spriteBatch.End();
    }

    internal override void Dispose() => _texture.Dispose();
}
