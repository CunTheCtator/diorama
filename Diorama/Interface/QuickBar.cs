using System;
using System.Collections.Generic;
using System.Linq;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class QuickBar : IDisposable
{
    private const float FontSize = 24f;
    private const int Spacing = 10;
    private const int Top = 5;
    private const int HorizontalPadding = 18;
    private const int VerticalPadding = 3;
    private const int RightMargin = 30;

    private readonly InterfaceLook _look;
    private readonly int _right;
    private readonly SpriteFontBase _font;
    private readonly List<Entry> _entries = new();

    private Point _mousePosition;

    public QuickBar(DioramaEngine engine, Rectangle dialogueArea, params QuickBarItem[] items)
    {
        _look = engine.Look;
        _font = engine.Fonts.GetFont(FontSize);
        _right = dialogueArea.Right - RightMargin;

        foreach (QuickBarItem item in items)
        {
            var size = new Point(
                (int)_font.MeasureString(item.Text).X + HorizontalPadding * 2,
                _font.LineHeight + VerticalPadding * 2
            );
            var area = new Rectangle(new Point(0, Math.Min(dialogueArea.Bottom, DioramaEngine.StageSize.Y - size.Y - Top * 2) + Top), size);

            _entries.Add(new Entry(
                item,
                new Panel(engine, Shrink(_look.Buttons.Panel), size),
                new Panel(engine, Shrink(_look.HoveredButtons.Panel), size)
            ) { Area = area });
        }

        Arrange();
    }

    public bool HandleInput(PlayerInput input)
    {
        _mousePosition = input.MousePosition;
        Arrange();

        if (!input.IsClicked || _entries.Find(IsHovered) is not Entry clicked)
            return false;

        clicked.Item.Click();
        return true;
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        Arrange();
        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);

        foreach (Entry entry in _entries.Where(entry => entry.IsVisible))
        {
            bool isHovered = IsHovered(entry);
            Color color = entry.Item.IsActive() ? _look.Menus.AccentColor
                : isHovered ? _look.HoveredButtons.TextColor
                : _look.Buttons.TextColor * 0.8f;
            Vector2 position = entry.Area.Location.ToVector2() + new Vector2(HorizontalPadding, VerticalPadding);

            (isHovered ? entry.HoveredPanel : entry.Panel).Draw(
                spriteBatch, entry.Area.Location, _look.Buttons.GetTint(isHovered, _look.HoveredButtons));
            spriteBatch.DrawString(_font, entry.Item.Text, position, color);
        }

        spriteBatch.End();
    }

    public void Dispose()
    {
        foreach (Entry entry in _entries)
        {
            entry.Panel.Dispose();
            entry.HoveredPanel.Dispose();
        }
    }

    private static PanelLook Shrink(PanelLook look) => look with { BorderWidth = Math.Min(look.BorderWidth, 1f) };

    private bool IsHovered(Entry entry) => entry.IsVisible && entry.Area.Contains(_mousePosition);

    private void Arrange()
    {
        int right = _right;

        foreach (Entry entry in Enumerable.Reverse(_entries))
        {
            entry.IsVisible = entry.Item.IsVisible();

            if (!entry.IsVisible)
                continue;

            entry.Area = entry.Area with { X = right - entry.Area.Width };
            right -= entry.Area.Width + Spacing;
        }
    }

    private sealed record Entry(QuickBarItem Item, Panel Panel, Panel HoveredPanel)
    {
        public Rectangle Area { get; set; }
        public bool IsVisible { get; set; }
    }
}
