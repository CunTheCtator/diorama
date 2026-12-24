using Avalonia;
using Avalonia.Controls;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public sealed class EndingRow : Grid
{
    public string EndingName { get; }
    public TextBox TitleBox { get; } = new() { Classes = { "field" } };
    public Button RenameButton { get; } = new() { Content = "Rename", Classes = { "field" } };
    public Button RemoveButton { get; } = new() { Content = "Remove", Classes = { "field", "plain" }, Padding = new Thickness(10, 0) };

    public EndingRow(string name)
    {
        EndingName = name;
        ColumnDefinitions = new ColumnDefinitions("200,*,Auto,Auto");
        ColumnSpacing = 10;

        var nameBox = new TextBox { Text = name, IsReadOnly = true, Classes = { "field" }, Opacity = 0.75 };

        foreach (Control control in new Control[] { nameBox, TitleBox, RenameButton, RemoveButton })
        {
            SetColumn(control, Children.Count);
            Children.Add(control);
        }
    }
}
