using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal sealed class ButtonItem : ScreenItem
{
    private const int MaxTextWidth = 1200;

    private readonly DioramaEngine _engine;
    private readonly TextLayout _layout;
    private readonly Point _size;

    private Button _button;

    private Rectangle Area => new(new Point((int)X, (int)Y), _size);

    public ButtonItem(DioramaEngine engine, string text, int? width)
    {
        _engine = engine;
        _layout = new TextLayout(engine.Fonts, engine.Config.FontSize, StyledText.Plain(text), width ?? MaxTextWidth);
        Point size = Button.GetSize(_layout);
        _size = new Point(width ?? size.X, size.Y);
    }

    internal override bool Contains(Point position) => Area.Contains(position);

    internal override void Draw(SpriteBatch spriteBatch, bool isHovered)
    {
        if (_button?.Area != Area)
        {
            _button?.Dispose();
            _button = new Button(_engine, _layout, Area);
        }

        _button.Draw(spriteBatch, isHovered, Opacity);
    }

    internal override void Dispose() => _button?.Dispose();
}
