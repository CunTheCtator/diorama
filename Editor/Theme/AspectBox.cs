using System;
using Avalonia;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed class AspectBox : Decorator
{
    public static readonly StyledProperty<double> RatioProperty = AvaloniaProperty.Register<AspectBox, double>(nameof(Ratio), 16.0 / 9.0);

    public double Ratio
    {
        get => GetValue(RatioProperty);
        set => SetValue(RatioProperty, value);
    }

    static AspectBox()
    {
        AffectsMeasure<AspectBox>(RatioProperty);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        var size = new Size(width, Math.Round(width / Ratio));
        Child?.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = new Size(finalSize.Width, Math.Round(finalSize.Width / Ratio));
        Child?.Arrange(new Rect(size));
        return size;
    }
}
