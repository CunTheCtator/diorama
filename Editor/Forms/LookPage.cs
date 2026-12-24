using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;
using Slider = Avalonia.Controls.Slider;

public sealed class LookPage : StackPanel
{
    private const double LabelWidth = 150;
    private const double ColorWidth = 162;
    private const double MaxPixels = 4000;

    private static readonly IBrush LineBrush = (IBrush)Application.Current.FindResource("LineBrush");

    private readonly List<Action> _updates = new();
    private readonly List<(StackPanel Group, List<(Control Row, Func<bool> IsShown)> Rows)> _groups = new();

    private IReadOnlyDictionary<string, string> _values = new Dictionary<string, string>();
    private IReadOnlyList<string> _images = Array.Empty<string>();
    private bool _isShowing;

    public string Block { get; }
    public string PageName { get; }

    public event Action<IReadOnlyList<(string Key, string Value)>> Changed;
    public event Action<string> FieldChosen;
    public event Action AddImageRequested;

    public LookPage(string block, string name)
    {
        Block = block;
        PageName = name;
        Spacing = 18;
    }

    public override string ToString() => PageName;

    public string Get(string key) => _values.GetValueOrDefault(key);

    public void Show(IReadOnlyDictionary<string, string> values, IReadOnlyList<string> images)
    {
        _values = values;
        _images = images;
        _isShowing = true;

        foreach (Action update in _updates)
            update();

        foreach ((StackPanel group, List<(Control Row, Func<bool> IsShown)> rows) in _groups)
        {
            foreach ((Control row, Func<bool> isShown) in rows)
                row.IsVisible = isShown is null || isShown();

            group.IsVisible = rows.Exists(item => item.Row.IsVisible);
        }

        _isShowing = false;
    }

    public void AddGroup(string title)
    {
        var group = new StackPanel { Spacing = 10 };

        if (_groups.Count > 0)
            group.Children.Add(new Border { Height = 1, Background = LineBrush, Margin = new Thickness(0, 0, 0, 8) });

        group.Children.Add(new TextBlock { Text = title, Classes = { "group" }, Margin = new Thickness(0, 0, 0, 2) });
        _groups.Add((group, new List<(Control, Func<bool>)>()));
        Children.Add(group);
    }

    public void AddColor(string label, string key, string opacityKey = null, Func<bool> isShown = null)
    {
        var field = new ColorField { Tag = key };
        field.ColorChanged += color => Change(key, color);
        field.OpacityChanged += opacity => Change(opacityKey, NumberText.Format(opacity));
        _updates.Add(() =>
        {
            string color = Get(key) == LookValues.CharacterColor ? null : Get(key);

            if (opacityKey is null)
                field.Show(color);
            else
                field.Show(color, GetNumber(opacityKey));
        });

        if (opacityKey is null)
        {
            field.Width = ColorWidth;
            field.HorizontalAlignment = HorizontalAlignment.Left;
        }

        AddRow(label, field, key, isShown);
    }

    public void AddOpacity(string label, string key, Func<bool> isShown = null)
    {
        var field = new ColorField { Tag = key };
        field.OpacityChanged += opacity => Change(key, NumberText.Format(opacity));
        _updates.Add(() => field.Show(null, GetNumber(key)));
        AddRow(label, field, key, isShown);
    }

    public void AddSlider(string label, string key, double minimum, double maximum, Func<bool> isShown = null, double step = 1, double? fullValue = null)
    {
        var slider = new Slider { Tag = key, Minimum = minimum, Maximum = maximum, SmallChange = step, LargeChange = step * 5, Margin = new Thickness(0, -8) };
        var text = new TextBlock { Width = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(text, Dock.Right);

        slider.ValueChanged += (_, e) =>
        {
            double value = Math.Round(Math.Round(e.NewValue / step) * step, 2);
            Change(key, NumberText.Format(value >= maximum && fullValue is double full ? full : value));
        };
        _updates.Add(() =>
        {
            double value = GetNumber(key);
            slider.Minimum = Math.Min(minimum, value);
            slider.Maximum = fullValue is null ? Math.Max(maximum, value) : maximum;
            slider.Value = Math.Min(value, slider.Maximum);
            text.Text = value >= fullValue ? "Full" : maximum == 1 ? $"{Math.Round(value * 100)}%" : NumberText.Format(value);
        });
        AddRow(label, new DockPanel { Children = { text, slider } }, key, isShown);
    }

    public void AddSwitch(string label, string key)
    {
        var toggle = new ToggleSwitch { Tag = key, OnContent = "On", OffContent = "Off", MinWidth = 0, Margin = new Thickness(0, -4) };
        toggle.IsCheckedChanged += (_, _) => Change(key, toggle.IsChecked == true ? "true" : "false");
        _updates.Add(() => toggle.IsChecked = Get(key) == "true");
        AddRow(label, toggle, key, null);
    }

    public void AddPosition(string label, string key)
    {
        AddChoice(label, key, () => Get(key), value => Change(key, value), null, new Choice("left", "Left"), new Choice("center", "Center"), new Choice("right", "Right"));
    }

    public void AddChoice(string label, string key, Func<string> getValue, Action<string> choose, Func<bool> isShown, params Choice[] choices)
    {
        ComboBox box = CreateList(key + "Choice", getValue, choose);
        _updates.Add(() => Choice.Show(box, choices, getValue()));
        AddRow(label, box, key, isShown);
    }

    public void AddImage(string label)
    {
        ComboBox box = CreateList("image", () => Get("image"), value => Change("image", value));
        var addButton = new Button { Content = "Add image", Classes = { "field" }, Margin = new Thickness(10, 0, 0, 0) };
        addButton.Click += (_, _) => AddImageRequested?.Invoke();
        DockPanel.SetDock(addButton, Dock.Right);
        _updates.Add(() => Choice.Show(box, _images, Get("image"), "None"));
        AddRow(label, new DockPanel { Children = { addButton, box } }, "image", null);
    }

    public void AddSlice(string label, string note)
    {
        NumberBox box = CreateNumberBox("slice");
        box.Classes.Add("short");
        var text = new TextBlock { Text = note, Classes = { "secondary" }, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        DockPanel.SetDock(box, Dock.Left);
        AddRow(label, new DockPanel { Children = { box, text } }, "slice", HasImage);
    }

    public void AddNumbers(params (string Label, string Key)[] fields)
    {
        var grid = new Grid { ColumnSpacing = 12 };

        foreach ((string label, string key) in fields)
        {
            var field = new StackPanel
            {
                Spacing = 6,
                Children = { new TextBlock { Text = label, Classes = { "secondary" } }, CreateNumberBox(key) }
            };
            Grid.SetColumn(field, grid.Children.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            grid.Children.Add(field);
        }

        Add(grid, fields[0].Key, null);
    }

    public bool HasImage() => Get("image") is not null;

    public bool HasNoImage() => !HasImage();

    public void Change(params (string Key, string Value)[] changes)
    {
        if (_isShowing || changes.All(change => change.Value == Get(change.Key)))
            return;

        Changed?.Invoke(changes);
    }

    private void Change(string key, string value) => Change((key, value));

    private double GetNumber(string key) => double.Parse(Get(key), CultureInfo.InvariantCulture);

    private ComboBox CreateList(string tag, Func<string> getValue, Action<string> choose)
    {
        var box = new ComboBox { Tag = tag, Classes = { "field" } };
        box.SelectionChanged += (_, _) =>
        {
            if (!_isShowing && box.SelectedItem is Choice choice && choice.Value != getValue())
                choose(choice.Value);
        };
        return box;
    }

    private NumberBox CreateNumberBox(string key)
    {
        var box = new NumberBox { Tag = key, Maximum = MaxPixels, Classes = { "field" } };
        box.ValueChanged += number => Change(key, NumberText.Format(number));
        _updates.Add(() => box.Show((float)GetNumber(key)));
        return box;
    }

    private void AddRow(string label, Control field, string key, Func<bool> isShown)
    {
        var text = new TextBlock { Text = label, Classes = { "secondary" }, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(field, 1);
        Add(new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(LabelWidth, GridUnitType.Pixel), new ColumnDefinition(1, GridUnitType.Star) },
            ColumnSpacing = 20,
            MinHeight = 36,
            Children = { text, field }
        }, key, isShown);
    }

    private void Add(Control row, string key, Func<bool> isShown)
    {
        row.GotFocus += (_, _) => FieldChosen?.Invoke(key);
        _groups[^1].Group.Children.Add(row);
        _groups[^1].Rows.Add((row, isShown));
    }
}
