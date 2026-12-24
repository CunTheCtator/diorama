using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace Diorama.Editor;

public sealed partial class AudioView : UserControl
{
    private static readonly FilePickerFileType SoundFiles = new("Sounds")
    {
        Patterns = new[] { "*.ogg", "*.mp3", "*.wav" },
        MimeTypes = new[] { "audio/ogg", "audio/mpeg", "audio/wav" },
        AppleUniformTypeIdentifiers = new[] { "org.xiph.ogg-audio", "org.xiph.ogg", "public.mp3", "com.microsoft.waveform-audio" }
    };

    private readonly SoundPreview _preview = new();
    private readonly List<AssetGroup> _groups = new();

    private SoundLibrary _library;
    private string _gameDirectory;
    private string _shownState;
    private string _filter = "";
    private bool _isUploading;

    private Window Owner => (Window)TopLevel.GetTopLevel(this);

    public event Action<string> InsertRequested;
    public event Action FilesChanged;
    public event Action<string> BusyChanged;

    public AudioView()
    {
        InitializeComponent();
    }

    public void Open(NovelFolder novel)
    {
        _preview.Stop();
        _gameDirectory = novel.GameDirectory;
        _library = new SoundLibrary(novel.GameDirectory);
        _shownState = null;
        Refresh();
    }

    public void StopPreview() => _preview.Stop();

    public void Refresh()
    {
        IReadOnlyList<NovelSound> sounds = _library.GetSounds();
        string state = string.Join('|', sounds.Select(sound => $"{sound.Path}:{File.GetLastWriteTimeUtc(sound.Path).Ticks}"));

        if (state == _shownState)
            return;

        _shownState = state;
        Sections.Children.Clear();

        _groups.Clear();
        _groups.AddRange(sounds.GroupBy(sound => sound.Section).Select(section => CreateGroup(section.Key, section)));
        Sections.Children.AddRange(_groups.Select(group => group.View));
        Filter(_filter);
    }

    public void Filter(string text)
    {
        _filter = text;
        int shownCount = _groups.Count(group => group.Filter(text));
        EmptyText.IsVisible = shownCount == 0;
        EmptyText.Text = _groups.Count == 0 ? "No sounds yet. Ogg, MP3 and WAV all work." : "No sound has that name.";
    }

    public async Task Upload(IReadOnlyList<(string FileName, byte[] Content)> files)
    {
        if (_isUploading)
            return;

        _isUploading = true;

        try
        {
            for (int index = 0; index < files.Count; index++)
            {
                string title = files.Count > 1 ? $"Sound {index + 1} of {files.Count}" : "Add sound";
                await Upload(files[index].FileName, files[index].Content, title);
            }
        }
        finally
        {
            _isUploading = false;
            BusyChanged?.Invoke(null);
        }
    }

    private async Task Upload(string fileName, byte[] content, string title)
    {
        try
        {
            BusyChanged?.Invoke($"Reading '{fileName}'...");

            SoundImport sound = await Task.Run(() => SoundImport.Read(content, fileName));
            await new SoundWindow(_library, _gameDirectory, fileName, sound, title).ShowDialog(Owner);
        }
        catch (GameFileException exception)
        {
            await Dialogs.Tell(Owner, exception.Message);
            return;
        }

        _preview.Stop();
        Refresh();
        FilesChanged?.Invoke();
    }

    private AssetGroup CreateGroup(string title, IEnumerable<NovelSound> sounds)
    {
        (string Name, Control View)[] rows = sounds.Select(sound => (sound.Name, CreateRow(sound))).ToArray();
        var heading = new TextBlock { Text = title, Margin = new Thickness(8, 0, 8, 6) };
        heading.Classes.Add("group");

        var panel = new StackPanel { Children = { heading } };
        panel.Children.AddRange(rows.Select(row => row.View));
        return new AssetGroup(title, panel, rows);
    }

    private Control CreateRow(NovelSound sound)
    {
        var listen = new ListenButton(_preview, sound, _gameDirectory);
        TimeSpan? duration = listen.Duration;

        var length = new TextBlock
        {
            Text = duration is TimeSpan time ? FormatDuration(time) : "Can't be played",
            VerticalAlignment = VerticalAlignment.Center
        };
        length.Classes.Add("secondary");

        if (duration is null)
            length.Foreground = Brushes.Salmon;

        var name = new TextBlock { Text = sound.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(name, 1);
        Grid.SetColumn(length, 2);

        var menu = new List<MenuItem>();
        var row = new Border
        {
            Height = 38,
            Padding = new Thickness(8, 0),
            CornerRadius = new CornerRadius(6),
            Background = Brushes.Transparent,
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 12,
                Children = { listen, name, length }
            }
        };
        row.Classes.Add("row");

        if (sound.Command is string command)
        {
            row.DoubleTapped += (_, _) =>
            {
                if (!listen.IsPointerOver)
                    InsertRequested?.Invoke(command);
            };
            ToolTip.SetTip(name, $"Double-click inserts {command}");
            menu.Add(CreateMenuItem("Insert", () => InsertRequested?.Invoke(command)));
        }

        menu.Add(CreateMenuItem("Delete...", async () => await Delete(sound)));
        row.ContextMenu = new ContextMenu { ItemsSource = menu };
        return row;
    }

    private static MenuItem CreateMenuItem(string text, Action action)
    {
        var item = new MenuItem { Header = text };
        item.Click += (_, _) => action();
        return item;
    }

    public static string FormatDuration(TimeSpan duration)
    {
        return duration.TotalSeconds < 10 ? $"{duration.TotalSeconds:0.0} s" : $"{(int)duration.TotalMinutes}:{duration.Seconds:00}";
    }

    private async Task Delete(NovelSound sound)
    {
        string path = Path.GetRelativePath(_gameDirectory, sound.Path);

        if (!await Dialogs.Confirm(Owner, $"Delete '{path}'? This can't be undone.", "Delete"))
            return;

        try
        {
            _preview.Stop();
            File.Delete(sound.Path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await Dialogs.Tell(Owner, exception.Message);
        }

        Refresh();
        FilesChanged?.Invoke();
    }

    public async Task ChooseSounds()
    {
        IReadOnlyList<IStorageFile> files = await TopLevel.GetTopLevel(this).StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose sounds",
            AllowMultiple = true,
            FileTypeFilter = new[] { SoundFiles }
        });

        await Upload(await FileReader.ReadAll(files));
    }
}
