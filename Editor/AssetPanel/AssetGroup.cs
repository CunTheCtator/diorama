using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed record AssetGroup(string Title, Control View, IReadOnlyList<(string Name, Control View)> Items)
{
    public bool Filter(string text)
    {
        bool isWholeGroup = Contains(Title, text);

        foreach ((string name, Control view) in Items)
            view.IsVisible = isWholeGroup || Contains(name, text);

        View.IsVisible = Items.Any(item => item.View.IsVisible);
        return View.IsVisible;
    }

    private static bool Contains(string name, string text) => name.Contains(text, StringComparison.OrdinalIgnoreCase);
}
