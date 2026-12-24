using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public sealed class ListenButton : Button
{
    private static readonly Geometry ListenShape = Geometry.Parse("M0 0 8 5 0 10Z");
    private static readonly Geometry StopShape = Geometry.Parse("M0 0H8V8H0Z");

    private readonly SoundPreview _preview;
    private readonly NovelSound _sound;
    private readonly string _gameDirectory;

    protected override Type StyleKeyOverride => typeof(Button);

    public TimeSpan? Duration { get; }

    public ListenButton(SoundPreview preview, NovelSound sound, string gameDirectory)
    {
        _preview = preview;
        _sound = sound;
        _gameDirectory = gameDirectory;
        Duration = ReadDuration();
        IsEnabled = Duration is not null;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        Classes.Add("listen");
        Click += async (_, _) => await Toggle();
        Update();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _preview.Changed += Update;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _preview.Changed -= Update;
    }

    private async Task Toggle()
    {
        if (_preview.Sound == _sound)
        {
            _preview.Stop();
            return;
        }

        try
        {
            _preview.Play(new FolderGameFiles(_gameDirectory), Path.GetRelativePath(_gameDirectory, _sound.Path), _sound, Duration.Value);
        }
        catch (Exception exception) when (exception is GameFileException or IOException or UnauthorizedAccessException)
        {
            await Dialogs.Tell((Window)TopLevel.GetTopLevel(this), exception.Message);
        }
    }

    private void Update()
    {
        bool isPlaying = _preview.Sound == _sound;
        string action = isPlaying ? "Stop" : "Listen";
        Content = new Avalonia.Controls.Shapes.Path
        {
            Data = isPlaying ? StopShape : ListenShape,
            Fill = Foreground,
            Margin = isPlaying ? default : new Thickness(2, 0, 0, 0)
        };
        Tag = action;
        ToolTip.SetTip(this, action);
        AutomationProperties.SetName(this, action);
    }

    private TimeSpan? ReadDuration()
    {
        try
        {
            using SoundFile file = SoundFile.Read(File.ReadAllBytes(_sound.Path), _sound.Name);
            return file.Duration;
        }
        catch (Exception exception) when (exception is GameFileException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
