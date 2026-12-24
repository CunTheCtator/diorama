using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class MenuBackground : IDisposable
{
    private readonly Texture2D _image;
    private readonly Texture2D _gradient;

    public MenuBackground(DioramaEngine engine)
    {
        MenuLook look = engine.Look.Menus;

        if (look.Image is not null)
            _image = engine.Textures.Get(InterfaceLook.GetImagePath(engine.Aliases, look.Image));
        else
            _gradient = ShapeTextures.Gradient(engine.GraphicsDevice, DioramaEngine.StageSize.Y, look.Color, look.BottomColor);
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        spriteBatch.Draw(_image ?? _gradient, new Rectangle(Point.Zero, DioramaEngine.StageSize), Color.White);
    }

    public void Dispose() => _gradient?.Dispose();
}
