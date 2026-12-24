using Avalonia.Controls;

namespace Diorama.Editor;

public sealed partial class RenameWindow : Window
{
    private readonly NameChange _rename;
    private readonly TextBlock _folderText = new();

    public RenameWindow()
    {
        InitializeComponent();
        _folderText.Classes.Add("secondary");
        CancelButton.Click += (_, _) => Close();
        RenameButton.Click += (_, _) => Close(NameBox.Text);
        NameBox.TextChanged += (_, _) => Update();
        Opened += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    public RenameWindow(NameChange rename) : this()
    {
        _rename = rename;
        HeadingText.Text = $"Rename {rename.OldName} in scripts";

        foreach (NameUses uses in rename.Uses)
            AddChange(uses.File.Name, new TextBlock { Text = uses.Description, Classes = { "secondary" } });

        if (rename.Folder is not null)
            AddChange(rename.Folder, _folderText);

        NoteText.Text = $"{rename.Note} All files are saved when you rename, and it can't be undone.";
        PluginPanel.IsVisible = rename.PluginUses.Count > 0;
        PluginText.Text = string.Join('\n', rename.PluginUses);
        NameBox.Text = rename.OldName;
        Update();
    }

    private void AddChange(string name, Control description)
    {
        int row = ChangeGrid.RowDefinitions.Count;
        var nameText = new TextBlock { Text = name };
        ChangeGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Grid.SetRow(nameText, row);
        Grid.SetRow(description, row);
        Grid.SetColumn(description, 1);
        ChangeGrid.Children.Add(nameText);
        ChangeGrid.Children.Add(description);
    }

    private void Update()
    {
        if (_rename is null)
            return;

        string name = NameBox.Text ?? "";
        bool isSame = name == _rename.OldName;
        string problem = isSame ? null : _rename.FindProblem(name);
        ProblemText.Text = problem;
        ProblemText.IsVisible = problem is not null;
        WarningText.Text = isSame || problem is not null ? null : _rename.FindWarning(name);
        WarningText.IsVisible = WarningText.Text is not null;
        RenameButton.IsEnabled = !isSame && problem is null;
        _folderText.Text = RenameButton.IsEnabled ? $"folder becomes {name}" : "folder gets the new name";
    }
}
