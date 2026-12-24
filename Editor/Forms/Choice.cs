using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed record Choice(string Value, string Name)
{
    public override string ToString() => Name;

    public static void Show(ComboBox box, IEnumerable<string> values, string value, string defaultName = null)
    {
        IEnumerable<Choice> defaultChoices = defaultName is null ? Array.Empty<Choice>() : new[] { new Choice(null, defaultName) };
        IEnumerable<string> missingValues = value is null ? Array.Empty<string>() : new[] { value };
        Show(box, defaultChoices.Concat(values.Concat(missingValues).Distinct().Select(item => new Choice(item, item))).ToArray(), value);
    }

    public static void Show(ComboBox box, IReadOnlyList<Choice> choices, string value)
    {
        if (box.ItemsSource is not IEnumerable<Choice> shown || !shown.SequenceEqual(choices))
            box.ItemsSource = choices;

        box.SelectedItem = choices.First(choice => choice.Value == value);
    }
}
