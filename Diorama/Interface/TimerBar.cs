using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class TimerBar : IDisposable
{
    public const int Height = 14;

    private readonly Rectangle _area;
    private readonly Texture2D _track;
    private readonly Texture2D _fill;

    public TimerBar(DioramaEngine engine, Rectangle area)
    {
        Color accentColor = engine.Look.Menus.AccentColor;
        Color trackColor = engine.Look.Menus.ShadeColor * 0.7f;

        _area = area;
        _track = ShapeTextures.RoundedPanel(engine.GraphicsDevice, area.Size, Height / 2f, trackColor, trackColor, trackColor, 1f);
        _fill = ShapeTextures.RoundedPanel(engine.GraphicsDevice, area.Size, Height / 2f, accentColor, accentColor, accentColor, 1f);
    }

    public void Draw(SpriteBatch spriteBatch, float timeLeft)
    {
        var source = new Rectangle(0, 0, (int)MathF.Ceiling(_area.Width * Math.Clamp(timeLeft, 0f, 1f)), _area.Height);

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(_track, _area, Color.White);
        spriteBatch.Draw(_fill, _area.Location.ToVector2(), source, Color.White);
        spriteBatch.End();
    }

    public void Dispose()
    {
        _track.Dispose();
        _fill.Dispose();
    }
}
