using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class MenuScreen : Screen
{
    private const int MaxTitleWidth = 1400;
    private const int TitleSpacing = 44;
    private const int Margin = 70;
    private const int ArrowSpacing = 18;
    private const int BackWidth = 360;
    private const int BackSpacing = 72;

    private readonly IReadOnlyList<string> _items;
    private readonly Action<int> _pick;
    private readonly int[] _heights;
    private readonly int _lastStart;
    private readonly TextLayout _title;
    private readonly ChoiceList _buttons;
    private readonly Button _back;
    private readonly Rectangle _area;
    private readonly Texture2D _shade;
    private readonly Texture2D _arrow;
    private readonly Color _textColor;

    private Point _mousePosition;
    private int _start;
    private int _visibleCount;
    private int _selected = -1;

    private bool IsBackHovered => _back is not null && _selected < 0 && _back.Area.Contains(_mousePosition);

    public override bool IsOverlay => true;
    public override bool CanPause => _back is null;

    public MenuScreen(DioramaEngine engine, string title, IReadOnlyList<string> items, Action<int> pick, bool canClose = false)
    {
        _items = items;
        _pick = pick;

        Point stage = DioramaEngine.StageSize;
        MenuLook look = engine.Look.Menus;
        _textColor = look.ShadeTextColor;
        _shade = ShapeTextures.Gradient(engine.GraphicsDevice, 1, look.ShadeColor * 0.6f, look.ShadeColor * 0.6f);
        _arrow = ShapeTextures.DownArrow(engine.GraphicsDevice, ArrowMark.Size);
        _title = new TextLayout(engine.Fonts, engine.Config.FontSize, StyledText.Plain(title), MaxTitleWidth);

        Point[] sizes = items.Select(item => ChoiceList.GetSize(engine, StyledText.Plain(item))).ToArray();
        _heights = sizes.Select(size => size.Y).ToArray();
        _buttons = new ChoiceList(engine, Math.Max(ChoiceList.DefaultMinWidth, sizes.Max(size => size.X)));

        TextLayout backLayout = canClose ? new TextLayout(engine.Fonts, engine.Config.FontSize, StyledText.Plain("Back"), BackWidth) : null;
        int backHeight = canClose ? Button.GetSize(backLayout).Y : 0;
        int footerHeight = canClose ? BackSpacing + backHeight : 0;
        int titleHeight = _title.Size.Y + TitleSpacing;
        int listHeight = Math.Min(_heights.Sum() + ChoiceList.Spacing * (_heights.Length - 1), stage.Y - Margin * 2 - titleHeight - footerHeight);
        _area = new Rectangle(0, (stage.Y - titleHeight - listHeight - footerHeight) / 2 + titleHeight, stage.X, listHeight);

        if (canClose)
            _back = new Button(engine, backLayout, new Rectangle((stage.X - BackWidth) / 2, _area.Bottom + BackSpacing, BackWidth, backHeight));

        while (_lastStart < items.Count - 1 && CountFitting(_lastStart) < items.Count - _lastStart)
            _lastStart++;

        ShowFrom(0);
    }

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        if (input.MousePosition != _mousePosition || input.IsClicked)
        {
            _mousePosition = input.MousePosition;
            SelectAtMouse();
        }

        if (_back is not null && (input.IsPressed(Keys.Escape) || input.IsClicked && IsBackHovered))
        {
            Finish();
            return;
        }

        if (input.ScrollDirection != 0 && _lastStart > 0)
        {
            ShowFrom(Math.Clamp(_start - input.ScrollDirection, 0, _lastStart));
            SelectAtMouse();
        }

        if (input.IsPressed(Keys.Down))
            Select(_selected + 1);
        else if (input.IsPressed(Keys.Up))
            Select(_selected < 0 ? _items.Count - 1 : _selected - 1);

        bool isPicked = input.IsPressed(Keys.Enter) || input.IsClicked && _buttons.HoveredIndex >= 0;

        if (_selected < 0 || !isPicked)
            return;

        Finish();
        _pick(_selected);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        Point stage = DioramaEngine.StageSize;

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(_shade, new Rectangle(Point.Zero, stage), Color.White);

        if (_start > 0)
            DrawArrow(spriteBatch, _area.Y - ArrowSpacing - ArrowMark.Size.Y, SpriteEffects.FlipVertically);

        if (_start < _lastStart)
            DrawArrow(spriteBatch, _area.Bottom + ArrowSpacing, SpriteEffects.None);

        spriteBatch.End();

        _title.Draw(spriteBatch, new Vector2(stage.X / 2f, _area.Y - TitleSpacing - _title.Size.Y), _textColor, isCentered: true);
        _buttons.Draw(spriteBatch);
        _back?.Draw(spriteBatch, IsBackHovered);
    }

    public override void Dispose()
    {
        _buttons.Dispose();
        _back?.Dispose();
        _shade.Dispose();
        _arrow.Dispose();
    }

    private void DrawArrow(SpriteBatch spriteBatch, int y, SpriteEffects effects)
    {
        var area = new Rectangle(new Point((DioramaEngine.StageSize.X - ArrowMark.Size.X) / 2, y), ArrowMark.Size);
        spriteBatch.Draw(_arrow, area, null, _textColor * 0.85f, 0f, Vector2.Zero, effects, 0f);
    }

    private void Select(int index)
    {
        _selected = (index + _items.Count) % _items.Count;

        if (_selected < _start)
            ShowFrom(_selected);

        while (_selected >= _start + _visibleCount)
            ShowFrom(_start + 1);

        _buttons.Hover(_selected - _start);
    }

    private void SelectAtMouse()
    {
        _buttons.Update(_mousePosition);
        _selected = _buttons.HoveredIndex < 0 ? -1 : _start + _buttons.HoveredIndex;
    }

    private void ShowFrom(int start)
    {
        _start = start;
        _visibleCount = CountFitting(start);
        _buttons.Open(_items.Skip(start).Take(_visibleCount).Select(StyledText.Plain), _area);
    }

    private int CountFitting(int start)
    {
        int count = 1;
        int height = _heights[start];

        while (start + count < _heights.Length && height + ChoiceList.Spacing + _heights[start + count] <= _area.Height)
        {
            height += ChoiceList.Spacing + _heights[start + count];
            count++;
        }

        return count;
    }
}
