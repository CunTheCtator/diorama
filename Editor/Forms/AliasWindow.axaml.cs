using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace Diorama.Editor;

public sealed partial class AliasWindow : Window
{
    private readonly Thumbnails _thumbnails = new();
    private readonly SoundPreview _soundPreview = new();
    private readonly AliasFile[] _files;
    private readonly AliasNames _names;
    private readonly string _gameDirectory;
    private readonly bool _isNew;

    private AliasFile _chosen;

    public AliasWindow()
    {
        InitializeComponent();
        FileList.ItemTemplate = new FuncDataTemplate<AliasFile>((file, _) => file is null ? null : CreateRow(file));
        FileList.SelectionChanged += (_, _) => OnChosen();
        FindBox.TextChanged += (_, _) => ShowFiles();
        NameBox.TextChanged += (_, _) => Update();
        CancelButton.Click += (_, _) => Close();
        ConfirmButton.Click += (_, _) => Close(new AliasChoice(NameBox.Text, _chosen.Path));
        Opened += (_, _) => FindBox.Focus();
        Closed += (_, _) =>
        {
            _soundPreview.Stop();
            _thumbnails.Clear();
        };
    }

    public AliasWindow(NovelFolder novel, string name = null, string path = null) : this()
    {
        _gameDirectory = novel.GameDirectory;
        _isNew = name is null;
        _names = new AliasNames(novel);
        _files = new ImageLibrary(_gameDirectory).GetImages().Select(image => new AliasFile(GetRelativePath(image.Path), image, null))
            .Concat(new SoundLibrary(_gameDirectory).GetSounds().Select(sound => new AliasFile(GetRelativePath(sound.Path), null, sound)))
            .ToArray();
        _chosen = _files.FirstOrDefault(file => file.Path == path);

        HeadingText.Text = _isNew ? "Add an alias" : $"Change the file of {name}";
        ConfirmButton.Content = _isNew ? "Add" : "Change";
        NamePanel.IsVisible = _isNew;
        NameBox.Text = name;
        ShowFiles();
        Update();

        if (_chosen is not null)
            FileList.ScrollIntoView(_chosen);
    }

    private void ShowFiles()
    {
        string text = FindBox.Text?.Trim() ?? "";
        AliasFile[] files = _files.Where(file => file.Path.Contains(text, StringComparison.OrdinalIgnoreCase)).ToArray();
        FileList.ItemsSource = files;
        FileList.SelectedItem = files.Contains(_chosen) ? _chosen : null;
        EmptyText.IsVisible = files.Length == 0;
        EmptyText.Text = _files.Length == 0 ? "The novel has no images or sounds yet." : "No file has that name.";
    }

    private void OnChosen()
    {
        if (FileList.SelectedItem is AliasFile file)
            _chosen = file;

        Update();
    }

    private void Update()
    {
        if (_names is null)
            return;

        string name = NameBox.Text ?? "";
        string problem = _isNew && name.Length > 0 ? _names.FindProblem(name) : null;
        string warning = _isNew && name.Length > 0 && problem is null
            ? _names.FindWarning(name, _chosen is null ? null : (_chosen.Image?.Path ?? _chosen.Sound.Path))
            : null;

        NoteText.Text = problem ?? warning ?? "Only letters, digits and _";
        NoteText.Foreground = this.FindResource(problem is not null ? "ProblemBrush" : warning is not null ? "AccentBrush" : "SecondaryTextBrush") as IBrush;
        ConfirmButton.IsEnabled = _chosen is not null && FileList.SelectedItem is not null && (!_isNew || name.Length > 0 && problem is null);
    }

    private Control CreateRow(AliasFile file)
    {
        var path = new TextBlock { Text = file.Path, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.PrefixCharacterEllipsis };
        ToolTip.SetTip(path, file.Path);
        Grid.SetColumn(path, 1);

        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("64,*"),
            ColumnSpacing = 14,
            Children =
            {
                new Border
                {
                    Height = 36,
                    CornerRadius = new CornerRadius(4),
                    ClipToBounds = true,
                    Background = new SolidColorBrush(Color.FromRgb(52, 52, 52)),
                    Child = file.Image is not null
                        ? _thumbnails.Create(file.Image.Path)
                        : new ListenButton(_soundPreview, file.Sound, _gameDirectory) { HorizontalAlignment = HorizontalAlignment.Center }
                },
                path
            }
        };
    }

    private string GetRelativePath(string path) => Path.GetRelativePath(_gameDirectory, path).Replace('\\', '/');
}
