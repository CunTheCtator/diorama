using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed partial class SoundWindow : Window
{
    private static readonly TimeSpan ShortestMusic = TimeSpan.FromSeconds(20);
    private static readonly string[] KindNames = { "Music", "Sound effect", "Voice line" };

    private readonly SoundLibrary _library;
    private readonly string _gameDirectory;
    private readonly SoundImport _sound;

    public SoundWindow()
    {
        InitializeComponent();
    }

    public SoundWindow(SoundLibrary library, string gameDirectory, string fileName, SoundImport sound, string title)
        : this()
    {
        _library = library;
        _gameDirectory = gameDirectory;
        _sound = sound;

        Title = title;
        FileText.Text = $"{fileName}, {AudioView.FormatDuration(sound.Duration)}";
        KindBox.ItemsSource = KindNames;
        KindBox.SelectedIndex = (int)(sound.Duration >= ShortestMusic ? SoundKind.Music : SoundKind.Effect);
        NameBox.Text = FileReader.SuggestName(fileName);

        KindBox.SelectionChanged += (_, _) => UpdateForm();
        NameBox.TextChanged += (_, _) => UpdateForm();
        SkipButton.Click += (_, _) => Close();
        AddButton.Click += async (_, _) => await Add();
        UpdateForm();
    }

    private SoundKind Kind => (SoundKind)KindBox.SelectedIndex;

    private string GetPath() => _library.GetPath(Kind, NameBox.Text, _sound.Extension);

    private void UpdateForm()
    {
        AddButton.IsEnabled = Dialogs.IsName(NameBox.Text);
        ResultText.Text = AddButton.IsEnabled
            ? $"Saved as {Path.GetRelativePath(_gameDirectory, GetPath())}"
            : "The name can only have letters, digits and _.";
    }

    private async Task Add()
    {
        string path = GetPath();

        if (_library.FindNamed(Kind, NameBox.Text).Count > 0 &&
            !await Dialogs.Confirm(this, $"There is already a sound named '{NameBox.Text}' there. Replace it?", "Replace"))
        {
            return;
        }

        try
        {
            _library.Import(_sound.Content, path);
            Close();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await Dialogs.Tell(this, exception.Message);
        }
    }
}
