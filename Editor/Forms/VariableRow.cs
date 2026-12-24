using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public sealed class VariableRow : Grid
{
    private static readonly string[] KindNames = { "Number", "Yes or no", "Text" };
    private static readonly string[] Answers = { "true", "false" };

    private readonly ComboBox _kindBox = new() { ItemsSource = KindNames, Classes = { "field" } };
    private readonly ComboBox _answerBox = new() { ItemsSource = Answers, Classes = { "field" } };

    private bool _isRefreshing;

    public string VariableName { get; }
    public TextBox ValueBox { get; } = new() { Classes = { "field" } };
    public VariableKind Kind => (VariableKind)_kindBox.SelectedIndex;

    public event Action<string, bool> Changed;
    public event Action RemoveRequested;

    public VariableRow(string name)
    {
        VariableName = name;
        ColumnDefinitions = new ColumnDefinitions("150,130,*,Auto");
        ColumnSpacing = 10;

        var nameText = new TextBlock
        {
            Text = "$" + name,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var removeButton = new Button { Content = "Remove", Classes = { "plain" }, Padding = new Thickness(10, 0), Height = 36 };
        ToolTip.SetTip(nameText, nameText.Text);
        Add(nameText, 0);
        Add(_kindBox, 1);
        Add(ValueBox, 2);
        Add(_answerBox, 2);
        Add(removeButton, 3);

        removeButton.Click += (_, _) => RemoveRequested?.Invoke();
        _kindBox.SelectionChanged += (_, _) => ChangeKind();
        _answerBox.SelectionChanged += (_, _) =>
        {
            if (!_isRefreshing && _answerBox.SelectedItem is string answer)
                Changed?.Invoke(answer, false);
        };
    }

    public static VariableKind GetKind(object value) => value switch
    {
        bool => VariableKind.YesOrNo,
        string => VariableKind.Text,
        _ => VariableKind.Number
    };

    public void Show(object value)
    {
        _isRefreshing = true;
        VariableKind kind = GetKind(value);
        _kindBox.SelectedIndex = (int)kind;
        ValueBox.IsVisible = kind != VariableKind.YesOrNo;
        _answerBox.IsVisible = kind == VariableKind.YesOrNo;

        if (value is bool answer)
            _answerBox.SelectedItem = answer ? "true" : "false";
        else if (value is string text && ValueBox.Text != text)
            ValueBox.Text = text;
        else if (value is double number && ParseNumber(ValueBox.Text) != number)
            ValueBox.Text = number.ToString(CultureInfo.InvariantCulture);

        ValueBox.Classes.Set("wrong", false);
        _isRefreshing = false;
    }

    public void ChangeValue(string text)
    {
        if (Kind == VariableKind.YesOrNo)
            return;

        bool isText = Kind == VariableKind.Text;
        bool isAllowed = isText || ParseNumber(text) is not null;
        ValueBox.Classes.Set("wrong", !isAllowed);

        if (isAllowed)
            Changed?.Invoke(isText ? text : NumberText.Clean(text), isText);
    }

    private static double? ParseNumber(string text) => NumberText.Parse(text, canBeNegative: true);

    private void ChangeKind()
    {
        if (_isRefreshing)
            return;

        (string value, bool isQuoted) = Kind switch
        {
            VariableKind.Number => ("0", false),
            VariableKind.YesOrNo => ("false", false),
            _ => ("", true)
        };
        Changed?.Invoke(value, isQuoted);
    }

    private void Add(Control control, int column)
    {
        SetColumn(control, column);
        Children.Add(control);
    }
}
