using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class ChoiceList : IDisposable
{
    public const int DefaultMinWidth = 760;
    public const int Spacing = 22;

    private const int MaxTextWidth = 1200;
    private const float DetailScale = 0.65f;
    private const float DisabledOpacity = 0.85f;
    private const float DisabledTextOpacity = 0.45f;

    private readonly DioramaEngine _engine;
    private readonly int _minWidth;
    private readonly List<Button> _buttons = new();

    private IReadOnlyList<ChoiceText> _choices;
    private TimerBar _timer;

    public bool IsOpen => _buttons.Count > 0;
    public int HoveredIndex { get; private set; } = -1;
    public float TimeLeft { get; set; } = 1f;

    public ChoiceList(DioramaEngine engine, int minWidth = DefaultMinWidth)
    {
        _engine = engine;
        _minWidth = minWidth;
    }

    public static Point GetSize(DioramaEngine engine, StyledText text) => Button.GetSize(CreateLayout(engine, text));

    public void Open(IEnumerable<StyledText> choices, Rectangle availableArea)
    {
        Open(choices.Select(text => new ChoiceText(text)).ToArray(), availableArea);
    }

    public void Open(IReadOnlyList<ChoiceText> choices, Rectangle availableArea, bool hasTimer = false)
    {
        Close();
        _choices = choices;

        TextLayout[] layouts = choices.Select(choice => CreateLayout(_engine, choice.Text)).ToArray();
        TextLayout[] details = choices.Select(CreateDetail).ToArray();
        Point[] sizes = layouts.Zip(details, Button.GetSize).ToArray();
        int timerHeight = hasTimer ? TimerBar.Height + Spacing : 0;

        int width = Math.Max(_minWidth, sizes.Max(size => size.X));
        int totalHeight = sizes.Sum(size => size.Y) + Spacing * (sizes.Length - 1) + timerHeight;
        int y = Math.Max(availableArea.Y, availableArea.Center.Y - totalHeight / 2);

        if (hasTimer)
            _timer = new TimerBar(_engine, new Rectangle(availableArea.Center.X - width / 2, y, width, TimerBar.Height));

        y += timerHeight;

        for (int index = 0; index < layouts.Length; index++)
        {
            var area = new Rectangle(availableArea.Center.X - width / 2, y, width, sizes[index].Y);
            _buttons.Add(new Button(_engine, layouts[index], area, details[index]));
            y += area.Height + Spacing;
        }
    }

    public void Close()
    {
        foreach (Button button in _buttons)
            button.Dispose();

        _buttons.Clear();
        _timer?.Dispose();
        _timer = null;
        TimeLeft = 1f;
        HoveredIndex = -1;
    }

    public void Update(Point mousePosition)
    {
        int index = _buttons.FindIndex(button => button.Area.Contains(mousePosition));
        HoveredIndex = index >= 0 && _choices[index].IsDisabled ? -1 : index;
    }

    public void Hover(int index) => HoveredIndex = index;

    public void Draw(SpriteBatch spriteBatch)
    {
        for (int index = 0; index < _buttons.Count; index++)
        {
            bool isDisabled = _choices[index].IsDisabled;
            _buttons[index].Draw(spriteBatch, index == HoveredIndex, isDisabled ? DisabledOpacity : 1f, isDisabled ? DisabledTextOpacity : 1f);
        }

        _timer?.Draw(spriteBatch, TimeLeft);
    }

    public void Dispose() => Close();

    private TextLayout CreateDetail(ChoiceText choice)
    {
        return choice.Detail is null
            ? null
            : new TextLayout(_engine.Fonts, _engine.Config.FontSize * DetailScale, choice.Detail, MaxTextWidth);
    }

    private static TextLayout CreateLayout(DioramaEngine engine, StyledText text)
    {
        return new TextLayout(engine.Fonts, engine.Config.FontSize, text, MaxTextWidth);
    }
}
