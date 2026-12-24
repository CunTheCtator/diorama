using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class Slider : IDisposable
{
    private const int TrackHeight = 10;
    private const int KnobSize = 34;

    private readonly Rectangle _area;
    private readonly Texture2D _track;
    private readonly Texture2D _knob;

    private bool _isDragging;

    public float Value { get; private set; }

    public Slider(DioramaEngine engine, Rectangle area, float value)
    {
        Color trackColor = engine.Look.Menus.TextColor * 0.35f;
        Color knobColor = engine.Look.HoveredButtons.Panel.Color;

        _area = area;
        Value = Math.Clamp(value, 0f, 1f);
        _track = ShapeTextures.RoundedPanel(engine.GraphicsDevice, new Point(area.Width, TrackHeight), TrackHeight / 2f,
            trackColor, trackColor, trackColor, 1f);
        _knob = ShapeTextures.RoundedPanel(engine.GraphicsDevice, new Point(KnobSize), KnobSize / 2f,
            Color.Lerp(knobColor, Color.White, 0.4f), knobColor, Color.White, 2f);
    }

    public bool Update(PlayerInput input)
    {
        Rectangle clickArea = _area;
        clickArea.Inflate(KnobSize / 2, 0);

        if (input.IsClicked && clickArea.Contains(input.MousePosition))
            _isDragging = true;
        else if (!input.IsMouseDown)
            _isDragging = false;

        if (!_isDragging)
            return false;

        float value = Math.Clamp((input.MousePosition.X - _area.X) / (float)_area.Width, 0f, 1f);
        bool isChanged = value != Value;
        Value = value;
        return isChanged;
    }

    public void Draw(SpriteBatch spriteBatch, float opacity = 1f)
    {
        var knobPosition = new Vector2(
            _area.X + _area.Width * Value - KnobSize / 2f,
            _area.Center.Y - KnobSize / 2f
        );

        spriteBatch.Draw(_track, new Vector2(_area.X, _area.Center.Y - TrackHeight / 2f), Color.White * opacity);
        spriteBatch.Draw(_knob, knobPosition, Color.White * opacity);
    }

    public void Dispose()
    {
        _track.Dispose();
        _knob.Dispose();
    }
}
