using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class Notice : IDisposable
{
    private const int Top = 40;
    private const int MaxWidth = 1200;
    private const float FontSize = 28f;
    private const float VisibleSeconds = 2.5f;
    private const float FadeSeconds = 0.4f;

    private readonly DioramaEngine _engine;

    private Button _panel;
    private float _remainingSeconds;

    public Notice(DioramaEngine engine)
    {
        _engine = engine;
    }

    public void Show(string text)
    {
        _panel?.Dispose();

        var layout = new TextLayout(_engine.Fonts, FontSize, StyledText.Plain(text), MaxWidth);
        Point size = Button.GetSize(layout);
        var position = new Point((DioramaEngine.StageSize.X - size.X) / 2, Top);
        _panel = new Button(_engine, layout, new Rectangle(position, size));
        _remainingSeconds = VisibleSeconds;
    }

    public void Update(float deltaSeconds) => _remainingSeconds = Math.Max(_remainingSeconds - deltaSeconds, 0f);

    public void Draw(SpriteBatch spriteBatch)
    {
        if (_remainingSeconds <= 0f)
            return;

        _panel.Draw(spriteBatch, isHovered: false, Math.Min(_remainingSeconds / FadeSeconds, 1f));
    }

    public void Dispose() => _panel?.Dispose();
}
