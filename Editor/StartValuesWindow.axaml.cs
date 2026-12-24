using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed partial class StartValuesWindow : Window
{
    private readonly IReadOnlyList<StartValueRow> _rows = Array.Empty<StartValueRow>();

    public StartValuesWindow()
    {
        InitializeComponent();
        CancelButton.Click += (_, _) => Close(null);
        PlayButton.Click += (_, _) => Close(_rows.Where(row => row.IsChanged).ToDictionary(row => row.VariableName, row => row.Value));
        ResetButton.Click += (_, _) =>
        {
            foreach (StartValueRow row in _rows)
                row.Reset();
        };
    }

    public StartValuesWindow(string label, IReadOnlyList<StartingValue> variables, IReadOnlyDictionary<string, object> values) : this()
    {
        HeadingText.Text = $"Play from {label}";
        _rows = variables.Select(variable => new StartValueRow(variable, values.GetValueOrDefault(variable.Name) ?? variable.Value)).ToArray();

        foreach ((StartingValue variable, StartValueRow row) in variables.Zip(_rows))
        {
            (variable.IsGlobal ? GlobalRows : VariableRows).Children.Add(row);
            row.Changed += Refresh;
        }

        GlobalPanel.IsVisible = GlobalRows.Children.Count > 0;
        Refresh();
    }

    private void Refresh()
    {
        PlayButton.IsEnabled = _rows.All(row => row.Value is not null);
        ResetButton.IsEnabled = _rows.Any(row => row.IsChanged || row.Value is null);
    }
}
