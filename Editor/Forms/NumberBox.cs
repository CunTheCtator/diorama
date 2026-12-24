using System;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed class NumberBox : TextBox
{
    private const int Decimals = 4;

    private float _value;

    public bool CanBeZero { get; set; } = true;
    public double Maximum { get; set; } = double.MaxValue;

    protected override Type StyleKeyOverride => typeof(TextBox);

    public event Action<double> ValueChanged;

    public NumberBox()
    {
        TextChanged += (_, _) => OnTyped();
        LostFocus += (_, _) =>
        {
            Text = NumberText.Format(_value);
            Classes.Set("wrong", false);
        };
    }

    public void Show(float value)
    {
        _value = value;

        if ((float?)NumberText.Parse(Text) != value)
            Text = NumberText.Format(value);

        Classes.Set("wrong", false);
    }

    private void OnTyped()
    {
        double? number = NumberText.Parse(Text) is double typed ? Math.Round(typed, Decimals) : null;
        bool isAllowed = number >= 0 && number <= Maximum && (CanBeZero || number > 0) || (float?)number == _value;
        Classes.Set("wrong", !isAllowed);

        if (isAllowed && (float)number.Value != _value)
            ValueChanged?.Invoke(number.Value);
    }
}
