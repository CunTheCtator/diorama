using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Diorama.Editor;

public sealed partial class ColorField : UserControl
{
    private string _shownColor;
    private double _shownOpacity;

    public event Action<string> ColorChanged;
    public event Action<double> OpacityChanged;

    public ColorField()
    {
        InitializeComponent();
        ColorBox.TextChanged += (_, _) => OnTyped();
        ColorBox.LostFocus += (_, _) => ShowColor();
        ColorPicker.ColorChanged += (_, e) => ChangeColor(ToHex(e.NewColor));
        OpacitySlider.ValueChanged += (_, e) => ChangeOpacity(Math.Round(e.NewValue, 2));
    }

    public void Show(string color)
    {
        if (color == _shownColor)
            return;

        _shownColor = color;
        ShowColor();
    }

    public void Show(string color, double opacity)
    {
        bool hasColor = color is not null;
        Parts.ColumnDefinitions = new ColumnDefinitions(hasColor ? "Auto,100,*,44" : "0,0,*,44");
        ColorButton.IsVisible = hasColor;
        ColorBox.IsVisible = hasColor;
        OpacitySlider.Margin = new Thickness(hasColor ? 14 : 0, -8, 0, -8);
        OpacitySlider.IsVisible = true;
        OpacityText.IsVisible = true;
        OpacityText.Text = $"{Math.Round(opacity * 100)}%";
        _shownOpacity = opacity;
        OpacitySlider.Value = opacity;
        Show(color);
    }

    private void ShowColor()
    {
        ColorBox.Classes.Set("wrong", false);

        if (_shownColor is null)
            return;

        Color color = Color.Parse(_shownColor);
        ColorSwatch.Background = new SolidColorBrush(color);

        if (ToHex(ColorPicker.Color) != _shownColor)
            ColorPicker.Color = color;

        if (!string.Equals(ColorBox.Text, _shownColor, StringComparison.OrdinalIgnoreCase))
            ColorBox.Text = _shownColor;
    }

    private void OnTyped()
    {
        if (_shownColor is null)
            return;

        string text = ColorBox.Text ?? "";
        bool isColor = HexColor.Parse(text) is not null;
        ColorBox.Classes.Set("wrong", !isColor);

        if (isColor)
            ChangeColor(text.ToLowerInvariant());
    }

    private void ChangeColor(string color)
    {
        if (_shownColor is not null && color != _shownColor)
            ColorChanged?.Invoke(color);
    }

    private void ChangeOpacity(double opacity)
    {
        if (Math.Abs(opacity - _shownOpacity) >= 0.005)
            OpacityChanged?.Invoke(opacity);
    }

    public static string ToHex(Microsoft.Xna.Framework.Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    private static string ToHex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";
}
