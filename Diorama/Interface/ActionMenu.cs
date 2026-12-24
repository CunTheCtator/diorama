using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class ActionMenu : IDisposable
{
    public const int MinWidth = 480;

    private readonly ChoiceList _buttons;
    private readonly Action[] _actions;

    public ActionMenu(DioramaEngine engine, Rectangle area, params (string Text, Action Action)[] items)
    {
        _actions = items.Select(item => item.Action).ToArray();
        _buttons = new ChoiceList(engine, MinWidth);
        _buttons.Open(items.Select(item => StyledText.Plain(item.Text)), area);
    }

    public static int GetHeight(DioramaEngine engine, int itemCount)
    {
        var layout = new TextLayout(engine.Fonts, engine.Config.FontSize, StyledText.Plain("A"), MinWidth);
        return Button.GetSize(layout).Y * itemCount + ChoiceList.Spacing * (itemCount - 1);
    }

    public void Update(PlayerInput input)
    {
        _buttons.Update(input.MousePosition);

        if (input.IsClicked && _buttons.HoveredIndex >= 0)
            _actions[_buttons.HoveredIndex]();
    }

    public void Draw(SpriteBatch spriteBatch) => _buttons.Draw(spriteBatch);

    public void Dispose() => _buttons.Dispose();
}
