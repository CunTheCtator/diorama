using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal sealed class AreaItem : ScreenItem
{
    private readonly float _width;
    private readonly float _height;

    public AreaItem(float width, float height)
    {
        _width = width;
        _height = height;
    }

    internal override bool Contains(Point position)
    {
        return position.X >= X && position.X < X + _width && position.Y >= Y && position.Y < Y + _height;
    }

    internal override void Draw(SpriteBatch spriteBatch, bool isHovered)
    {
    }
}
