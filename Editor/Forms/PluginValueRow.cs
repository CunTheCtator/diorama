using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public sealed class PluginValueRow : Grid
{
    private const double LabelWidth = 150;

    private static readonly IBrush ProblemBrush = (IBrush)Application.Current.FindResource("ProblemBrush");
    private static readonly IBrush NoteBrush = (IBrush)Application.Current.FindResource("SecondaryTextBrush");

    private readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox _list;

    private bool _isShowing;

    public PluginValue Value { get; private set; }
    public string Text { get; private set; }
    public TextBox TextBox { get; }

    public event Action<string> Changed;
    public event Action AddImagesRequested;

    public PluginValueRow(PluginValue value)
    {
        Value = value;
        ColumnDefinitions.Add(new ColumnDefinition(LabelWidth, GridUnitType.Pixel));
        ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        ColumnSpacing = 20;

        Control field;

        if (!value.IsList && value.Kind is PluginValueKind.Choice or PluginValueKind.Switch)
        {
            _list = new ComboBox { Classes = { "field" } };
            _list.SelectionChanged += (_, _) => OnChosen();
            field = value.Directory?.StartsWith("images") == true ? AddImageButton(_list) : _list;
        }
        else
        {
            TextBox = new TextBox { Classes = { "field" } };
            field = TextBox;
        }

        var label = new TextBlock
        {
            Text = NameText.ToTitle(value.Name),
            Classes = { "secondary" },
            Margin = new Thickness(0, 9, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            TextWrapping = TextWrapping.Wrap
        };
        var content = new StackPanel { Spacing = 6, Children = { field, _note } };
        SetColumn(content, 1);
        Children.Add(label);
        Children.Add(content);
    }

    public void Show(PluginValue value, string text)
    {
        bool isTyping = TextBox is { IsFocused: true } && TextBox.Classes.Contains("wrong") && text == Text;
        Value = value;
        Text = text;

        if (isTyping)
            return;

        _isShowing = true;

        if (TextBox is null)
        {
            ShowChoices();
        }
        else if (TextBox.Text != (text ?? ""))
        {
            TextBox.Text = text ?? "";
        }

        if (TextBox is not null)
            TextBox.PlaceholderText = value.IsOptional ? value.DefaultText ?? "Not set" : null;

        _isShowing = false;
        ShowCurrentProblem();
    }

    public void ChangeText(string text)
    {
        if (text == (Text ?? ""))
        {
            ShowCurrentProblem();
            return;
        }

        string changed = text.Length == 0 && Value.IsOptional ? null : text;
        string problem = changed is null ? null : Value.FindProblem(changed);
        ShowProblem(problem, isMissing: false);

        if (problem is null && changed != Text)
            Changed?.Invoke(changed);
    }

    private void OnChosen()
    {
        if (!_isShowing && _list.SelectedItem is Choice choice && choice.Value != Text)
            Changed?.Invoke(choice.Value);
    }

    private void ShowChoices()
    {
        IEnumerable<string> names = Value.Choices;

        if (!string.IsNullOrEmpty(Text) && !names.Contains(Text))
            names = names.Append(Text);

        IEnumerable<Choice> choices = names.Select(name => new Choice(name, Describe(name)));

        if (Value.IsOptional)
            choices = choices.Prepend(new Choice(null, Value.DefaultText is null ? "Not set" : $"Default ({Describe(Value.DefaultText)})"));

        Choice[] items = choices.ToArray();

        if (_list.ItemsSource is not IEnumerable<Choice> shown || !shown.SequenceEqual(items))
            _list.ItemsSource = items;

        _list.PlaceholderText = "Choose one";
        _list.SelectedItem = items.FirstOrDefault(choice => choice.Value == Text);
    }

    private void ShowCurrentProblem()
    {
        string problem = Text is not null ? Value.FindProblem(Text) : Value.IsOptional ? null : "This is missing";
        ShowProblem(problem, isMissing: Text is null);
    }

    private void ShowProblem(string problem, bool isMissing)
    {
        TextBox?.Classes.Set("wrong", problem is not null && !isMissing);
        _note.Text = problem ?? DescribeLimits();
        _note.Foreground = problem is null ? NoteBrush : ProblemBrush;
        _note.IsVisible = _note.Text is not null;
    }

    private string DescribeLimits()
    {
        string limits = Value.Minimum is double minimum && Value.Maximum is double maximum
            ? $"From {NumberText.Format(minimum)} to {NumberText.Format(maximum)}"
            : null;

        if (!Value.IsList)
            return limits;

        return limits is null ? "Separate them with spaces" : $"{limits}, separated with spaces";
    }

    private string Describe(string name) => Value.Kind == PluginValueKind.Switch ? name == "true" ? "On" : "Off" : name;

    private DockPanel AddImageButton(ComboBox list)
    {
        var button = new Button { Content = "Add image", Classes = { "field" }, Margin = new Thickness(10, 0, 0, 0) };
        button.Click += (_, _) => AddImagesRequested?.Invoke();
        DockPanel.SetDock(button, Dock.Right);
        return new DockPanel { Children = { button, list } };
    }
}
