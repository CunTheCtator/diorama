using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal sealed class TextItem : ScreenItem
{
    private readonly TextLayout _layout;
    private readonly Color _color;
    private readonly bool _isCentered;

    public TextItem(TextLayout layout, Color color, bool isCentered)
    {
        _layout = layout;
        _color = color;
        _isCentered = isCentered;
    }

    internal override void Draw(SpriteBatch spriteBatch, bool isHovered)
    {
        _layout.Draw(spriteBatch, new Vector2(X, Y), _color * Opacity, hasShadow: Brightness.Of(_color) > 0.5f, isCentered: _isCentered);
    }
}
