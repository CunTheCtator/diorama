using System;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public abstract class TextPanel : IDisposable
{
    private TextReveal _reveal = new(StyledText.Empty);

    public float TextSpeed { get; set; }
    public bool ShowsArrow { get; set; } = true;
    public abstract bool IsVisible { get; }
    public int UnreadCount => _reveal.UnreadCount;
    public bool IsRevealing => _reveal.IsRevealing;
    public bool IsWaitingForClick => _reveal.IsWaitingForClick;

    protected int RevealedCount => _reveal.Count;
    protected bool IsArrowShown => ShowsArrow && (!IsRevealing || IsWaitingForClick);
    protected ArrowMark Arrow { get; }

    protected TextPanel(GraphicsDevice graphicsDevice)
    {
        Arrow = new ArrowMark(graphicsDevice);
    }

    public void Hurry() => _reveal.Hurry();

    public void RevealAll() => _reveal.Finish();

    public virtual void Update(float deltaSeconds)
    {
        Arrow.Update(deltaSeconds);
        _reveal.Update(deltaSeconds, TextSpeed);
    }

    public abstract void Draw(SpriteBatch spriteBatch);

    public virtual void Dispose() => Arrow.Dispose();

    protected void StartReveal(StyledText text, int start = 0)
    {
        _reveal = new TextReveal(text, start);
        _reveal.Update(0f, TextSpeed);
    }
}
