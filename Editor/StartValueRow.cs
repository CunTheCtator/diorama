using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Diorama.Editor;

public sealed class StartValueRow : Grid
{
    private static readonly string[] Answers = { "true", "false" };

    private readonly object _startingValue;
    private readonly ComboBox _answerBox;
    private readonly TextBox _valueBox;
    private readonly TextBlock _nameText;

    public string VariableName { get; }
    public bool IsChanged => Value is object value && !value.Equals(_startingValue);
    public object Value => _startingValue switch
    {
        bool => _answerBox.SelectedIndex == 0,
        string => _valueBox.Text ?? "",
        _ => NumberText.Parse(_valueBox.Text, canBeNegative: true)
    };

    public event System.Action Changed;

    public StartValueRow(StartingValue variable, object value)
    {
        VariableName = variable.Name;
        _startingValue = variable.Value;
        ColumnDefinitions = new ColumnDefinitions("*,200");
        ColumnSpacing = 12;

        _nameText = new TextBlock
        {
            Text = "$" + variable.Name,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        ToolTip.SetTip(_nameText, _nameText.Text);
        Children.Add(_nameText);

        Control box;

        if (_startingValue is bool)
        {
            _answerBox = new ComboBox { ItemsSource = Answers, Classes = { "field" } };
            _answerBox.SelectionChanged += (_, _) => Refresh();
            box = _answerBox;
        }
        else
        {
            _valueBox = new TextBox { Classes = { "field" } };
            _valueBox.TextChanged += (_, _) => Refresh();
            box = _valueBox;
        }

        SetColumn(box, 1);
        Children.Add(box);
        Show(value);
    }

    public void Reset() => Show(_startingValue);

    private void Show(object value)
    {
        if (value is bool answer)
            _answerBox.SelectedIndex = answer ? 0 : 1;
        else
            _valueBox.Text = value is double number ? number.ToString(CultureInfo.InvariantCulture) : (string)value;

        Refresh();
    }

    private void Refresh()
    {
        _valueBox?.Classes.Set("wrong", Value is null);
        _nameText.Classes.Set("changed", IsChanged);
        Changed?.Invoke();
    }
}
