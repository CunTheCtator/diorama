using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal sealed class SliderItem : ScreenItem
{
    private const int Height = 40;

    private readonly DioramaEngine _engine;
    private readonly int _width;
    private readonly Action<float> _change;

    private Slider _slider;
    private Rectangle _area;
    private float _value;

    public SliderItem(DioramaEngine engine, int width, float value, Action<float> change)
    {
        _engine = engine;
        _width = width;
        _value = value;
        _change = change;
    }

    internal override void Update(PlayerInput input)
    {
        Slider slider = PlaceSlider();

        if (!slider.Update(input))
            return;

        _value = slider.Value;
        _change(_value);
    }

    internal override void Draw(SpriteBatch spriteBatch, bool isHovered)
    {
        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        PlaceSlider().Draw(spriteBatch, Opacity);
        spriteBatch.End();
    }

    internal override void Dispose() => _slider?.Dispose();

    private Slider PlaceSlider()
    {
        var area = new Rectangle((int)X, (int)Y, _width, Height);

        if (_slider is null || area != _area)
        {
            _slider?.Dispose();
            _slider = new Slider(_engine, area, _value);
            _area = area;
        }

        return _slider;
    }
}
