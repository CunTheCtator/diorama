using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class Button : IDisposable
{
    private const int HorizontalPadding = 56;
    private const int VerticalPadding = 18;
    private const float DetailOpacity = 0.75f;

    private readonly TextLayout _layout;
    private readonly TextLayout _detail;
    private readonly ButtonLook _look;
    private readonly ButtonLook _hoveredLook;
    private readonly Panel _panel;
    private readonly Panel _hoveredPanel;

    public Rectangle Area { get; }

    public Button(DioramaEngine engine, TextLayout layout, Rectangle area, TextLayout detail = null)
    {
        _detail = detail;
        _layout = layout;
        _look = engine.Look.Buttons;
        _hoveredLook = engine.Look.HoveredButtons;
        _panel = new Panel(engine, _look.Panel, area.Size);
        _hoveredPanel = new Panel(engine, _hoveredLook.Panel, area.Size);
        Area = area;
    }

    public static Point GetSize(TextLayout layout, TextLayout detail = null)
    {
        int width = Math.Max(layout.Size.X, detail?.Size.X ?? 0);
        return new Point(width + HorizontalPadding * 2, GetTextHeight(layout, detail) + VerticalPadding * 2);
    }

    public void Draw(SpriteBatch spriteBatch, bool isHovered, float opacity = 1f, float textOpacity = 1f)
    {
        var textPosition = new Vector2(Area.Center.X, Area.Y + (Area.Height - GetTextHeight(_layout, _detail)) / 2);
        Color textColor = isHovered ? _hoveredLook.TextColor : _look.TextColor;

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        (isHovered ? _hoveredPanel : _panel).Draw(spriteBatch, Area.Location, _look.GetTint(isHovered, _hoveredLook) * opacity);
        spriteBatch.End();

        _layout.Draw(spriteBatch, textPosition, textColor * (opacity * textOpacity), isCentered: true);
        _detail?.Draw(spriteBatch, textPosition + new Vector2(0f, _layout.Size.Y), textColor * (opacity * DetailOpacity), isCentered: true);
    }

    private static int GetTextHeight(TextLayout layout, TextLayout detail) => layout.Size.Y + (detail?.Size.Y ?? 0);

    public void Dispose()
    {
        _panel.Dispose();
        _hoveredPanel.Dispose();
    }
}
