using System;
using FontStashSharp;
using FontStashSharp.RichText;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class ErrorScreen : IDisposable
{
    private const int Margin = 160;
    private const float TitleSize = 56f;
    private const float MessageSize = 38f;
    private const int Spacing = 50;

    private readonly FontSystem _fontSystem = FontLoader.LoadDefault();
    private readonly RichTextLayout _message;
    private readonly string _hint;

    public ErrorScreen(Point stageSize, string message, string hint)
    {
        _hint = hint;
        _message = new RichTextLayout
        {
            Font = _fontSystem.GetFont(MessageSize),
            Width = stageSize.X - Margin * 2,
            SupportsCommands = false,
            Text = message
        };
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        SpriteFontBase titleFont = _fontSystem.GetFont(TitleSize);
        var position = new Vector2(Margin, Margin);

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);

        spriteBatch.DrawString(titleFont, "Something is wrong in the game files", position, Color.Salmon);
        position.Y += titleFont.LineHeight + Spacing;

        _message.Draw(spriteBatch, position, Color.White);
        position.Y += _message.Size.Y + Spacing;

        spriteBatch.DrawString(_message.Font, _hint, position, Color.Gray);

        spriteBatch.End();
    }

    public void Dispose() => _fontSystem.Dispose();
}
