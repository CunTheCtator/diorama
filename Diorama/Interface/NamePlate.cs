using System;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class NamePlate : IDisposable
{
    private const int HorizontalPadding = 36;
    private const int VerticalPadding = 10;
    private const float BrightColorThreshold = 0.55f;

    private readonly SpriteFontBase _font;
    private readonly string _name;
    private readonly Color _textColor;
    private readonly Panel _panel;

    public Point Size => _panel.Size;

    public NamePlate(DioramaEngine engine, SpriteFontBase font, CharacterProfile character)
    {
        NamePlateLook look = engine.Look.NamePlate;
        PanelLook panelLook = look.GetPanel(character.NameColor);

        _font = font;
        _name = character.DisplayName;
        _textColor = look.TextColor ?? (look.ColorsText ? character.NameColor : GetReadableColor(panelLook.Color));
        _panel = new Panel(engine, panelLook, new Point(
            (int)font.MeasureString(_name).X + HorizontalPadding * 2,
            font.LineHeight + VerticalPadding * 2
        ));
    }

    public void Draw(SpriteBatch spriteBatch, Point position)
    {
        _panel.Draw(spriteBatch, position, Color.White);
        spriteBatch.DrawString(
            _font,
            _name,
            position.ToVector2() + new Vector2(HorizontalPadding, VerticalPadding),
            _textColor
        );
    }

    public void Dispose() => _panel.Dispose();

    private static Color GetReadableColor(Color background)
    {
        return Brightness.Of(background) > BrightColorThreshold ? new Color(24, 22, 32) : Color.White;
    }
}
