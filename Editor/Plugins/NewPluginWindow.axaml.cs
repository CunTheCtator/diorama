using System.IO;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed partial class NewPluginWindow : Window
{
    private readonly NovelFolder _novel;

    private PluginKind Kind => ScreenButton.IsChecked == true ? PluginKind.Screen
        : AlwaysButton.IsChecked == true ? PluginKind.AlwaysOnScreen
        : PluginKind.Command;

    public NewPluginWindow()
    {
        InitializeComponent();
        CancelButton.Click += (_, _) => Close(null);
        CreateButton.Click += (_, _) => Close(new NewPlugin(NameBox.Text, Kind));
        NameBox.TextChanged += (_, _) => Refresh();
        Opened += (_, _) => NameBox.Focus();

        foreach (RadioButton button in new[] { CommandButton, ScreenButton, AlwaysButton })
            button.IsCheckedChanged += (_, _) => Refresh();
    }

    public NewPluginWindow(NovelFolder novel) : this()
    {
        _novel = novel;
        Refresh();
    }

    private void Refresh()
    {
        if (_novel is null)
            return;

        string name = NameBox.Text;
        bool isName = Dialogs.IsName(name);
        string problem = isName ? FindProblem(name) : null;

        CreateButton.IsEnabled = isName && problem is null;
        ResultText.Text = problem ?? (isName
            ? $"Creates plugins/{PluginTemplate.GetClassName(name)}.cs. In a script: {PluginTemplate.GetExample(name, Kind)}"
            : "Only letters, digits and _");
    }

    private string FindProblem(string name)
    {
        string fileName = PluginTemplate.GetClassName(name) + ".cs";

        return File.Exists(Path.Combine(_novel.PluginDirectory, fileName))
            ? $"'{fileName}' already exists"
            : PluginTemplate.FindProblem(name, _novel.PluginCatalog);
    }
}
