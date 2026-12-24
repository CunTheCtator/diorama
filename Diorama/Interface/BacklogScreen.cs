using System;
using System.Collections.Generic;
using System.Linq;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class BacklogScreen : Screen
{
    private const float HeadingSize = 48f;
    private const float HintSize = 26f;
    private const float TextSize = 32f;
    private const int SideMargin = 160;
    private const int HeadingTop = 40;
    private const int ListTop = 130;
    private const int ListBottom = 950;
    private const int NameWidth = 320;
    private const int EntryPadding = 14;
    private const int BackWidth = 300;
    private const int BackTop = 975;

    private readonly DioramaEngine _engine;
    private readonly SpriteFontBase _headingFont;
    private readonly SpriteFontBase _hintFont;
    private readonly SpriteFontBase _font;
    private readonly Texture2D _shade;
    private readonly Texture2D _highlight;
    private readonly Button _back;
    private readonly Entry[] _entries;
    private readonly int _firstBottomIndex;

    private int _bottomIndex;
    private Point _mousePosition;

    private Color TextColor => _engine.Look.Menus.ShadeTextColor;

    public override bool IsOverlay => true;
    public override bool CanPause => false;

    public BacklogScreen(DioramaEngine engine, IReadOnlyList<SceneSnapshot> backlog)
    {
        _engine = engine;
        _headingFont = engine.Fonts.GetFont(HeadingSize);
        _hintFont = engine.Fonts.GetFont(HintSize);
        _font = engine.Fonts.GetFont(TextSize);
        _shade = ShapeTextures.Gradient(engine.GraphicsDevice, 1, engine.Look.Menus.ShadeColor * 0.85f, engine.Look.Menus.ShadeColor * 0.85f);
        _highlight = ShapeTextures.Gradient(engine.GraphicsDevice, 1, TextColor * 0.14f, TextColor * 0.14f);

        var backLayout = new TextLayout(engine.Fonts, TextSize, StyledText.Plain("Back"), BackWidth);
        _back = new Button(engine, backLayout, new Rectangle(
            (DioramaEngine.StageSize.X - BackWidth) / 2, BackTop, BackWidth, Button.GetSize(backLayout).Y));

        _entries = backlog.Select(snapshot => CreateEntry(snapshot.Line)).ToArray();
        _bottomIndex = _entries.Length - 1;
        _firstBottomIndex = FindFirstBottomIndex();
    }

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        _mousePosition = input.MousePosition;

        if (input.IsPressed(Keys.Escape) || input.IsClicked && _back.Area.Contains(_mousePosition))
            Finish();
        else if (input.ScrollDirection > 0)
            _bottomIndex = Math.Max(_bottomIndex - 1, _firstBottomIndex);
        else if (input.ScrollDirection < 0 && _bottomIndex == _entries.Length - 1)
            Finish();
        else if (input.ScrollDirection < 0)
            _bottomIndex++;
        else if (input.IsClicked && FindHovered() is int index)
        {
            Finish();
            _engine.LookBack(index);
        }
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        const string hint = "Click a line to go back to it";
        int right = DioramaEngine.StageSize.X - SideMargin;
        var hintPosition = new Vector2(right - _hintFont.MeasureString(hint).X, HeadingTop + 18);
        int? hoveredIndex = FindHovered();

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(_shade, new Rectangle(Point.Zero, DioramaEngine.StageSize), Color.White);
        spriteBatch.DrawString(_headingFont, "Backlog", new Vector2(SideMargin, HeadingTop), TextColor);
        spriteBatch.DrawString(_hintFont, hint, hintPosition, TextColor * 0.6f);

        if (hoveredIndex is not null)
            spriteBatch.Draw(_highlight, GetVisibleAreas().First(visible => visible.Index == hoveredIndex).Area, Color.White);

        foreach ((int index, Rectangle area) in GetVisibleAreas())
            spriteBatch.DrawString(_font, _entries[index].Name, GetTextPosition(area), _entries[index].NameColor);

        spriteBatch.End();

        foreach ((int index, Rectangle area) in GetVisibleAreas())
        {
            Entry entry = _entries[index];
            entry.Text.Draw(spriteBatch, GetTextPosition(area) + new Vector2(NameWidth, 0f), entry.TextColor);
        }

        _back.Draw(spriteBatch, _back.Area.Contains(_mousePosition));
    }

    public override void Dispose()
    {
        _shade.Dispose();
        _highlight.Dispose();
        _back.Dispose();
    }

    private Entry CreateEntry(SavedLine line)
    {
        CharacterProfile speaker = line.Speaker is null ? null : _engine.Characters.GetValueOrDefault(line.Speaker);
        int textWidth = DioramaEngine.StageSize.X - SideMargin * 2 - NameWidth - EntryPadding * 2;

        return new Entry(
            speaker?.DisplayName ?? "",
            speaker?.NameColor ?? TextColor,
            new TextLayout(_engine.Fonts, TextSize, line.GetStyledText(), textWidth),
            line.IsThought ? TextColor * 0.7f : TextColor
        );
    }

    private static Vector2 GetTextPosition(Rectangle area) => new(area.X + EntryPadding, area.Y + EntryPadding);

    private int GetHeight(int index) => Math.Max(_entries[index].Text.Size.Y, _font.LineHeight) + EntryPadding * 2;

    private int FindFirstBottomIndex()
    {
        int height = 0;

        for (int index = 0; index < _entries.Length; index++)
        {
            height += GetHeight(index);

            if (height > ListBottom - ListTop)
                return Math.Max(index - 1, 0);
        }

        return _entries.Length - 1;
    }

    private IEnumerable<(int Index, Rectangle Area)> GetVisibleAreas()
    {
        int bottom = ListBottom;

        for (int index = _bottomIndex; index >= 0; index--)
        {
            int height = GetHeight(index);

            if (bottom - height < ListTop && index != _bottomIndex)
                yield break;

            bottom -= height;
            yield return (index, new Rectangle(SideMargin, bottom, DioramaEngine.StageSize.X - SideMargin * 2, height));
        }
    }

    private int? FindHovered()
    {
        foreach ((int index, Rectangle area) in GetVisibleAreas())
        {
            if (area.Contains(_mousePosition))
                return index;
        }

        return null;
    }

    private sealed record Entry(string Name, Color NameColor, TextLayout Text, Color TextColor);
}
