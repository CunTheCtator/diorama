using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace Diorama.Editor;

public sealed partial class AssetsView : UserControl
{
    private int _line = 1;
    private string _busyText;

    public event Action<string> InsertRequested;
    public event Action<NovelImage> ImageChosen;
    public event Action FilesChanged;

    public AssetsView()
    {
        InitializeComponent();

        ImagesButton.Click += (_, _) => ShowAudio(false);
        AudioButton.Click += (_, _) => ShowAudio(true);
        AddButton.Click += async (_, _) => await (Audio.IsVisible ? Audio.ChooseSounds() : Images.ChooseImages());
        FindBox.TextChanged += (_, _) => Filter();
        Images.InsertRequested += command => InsertRequested?.Invoke(command);
        Images.ImageChosen += image => ImageChosen?.Invoke(image);
        Images.FilesChanged += () => FilesChanged?.Invoke();
        Audio.InsertRequested += command => InsertRequested?.Invoke(command);
        Audio.FilesChanged += () => FilesChanged?.Invoke();
        Audio.BusyChanged += OnBusyChanged;
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        ShowAudio(false);
    }

    public void Open(NovelFolder novel)
    {
        FindBox.Text = "";
        Images.Open(novel);
        Audio.Open(novel);
    }

    public void Refresh()
    {
        Images.Refresh();
        Audio.Refresh();
    }

    public void StopPreview() => Audio.StopPreview();

    public void ShowLine(int line)
    {
        _line = line;
        UpdateHint();
    }

    public void ShowAudio(bool isAudio)
    {
        Images.IsVisible = !isAudio;
        Audio.IsVisible = isAudio;
        ImagesButton.Classes.Set("chosen", !isAudio);
        AudioButton.Classes.Set("chosen", isAudio);
    }

    public async Task Upload(IReadOnlyList<(string FileName, byte[] Content)> files)
    {
        ILookup<bool, (string FileName, byte[] Content)> kinds = files.ToLookup(file => IsSound(file.FileName));

        if (kinds[false].Any())
        {
            ShowAudio(false);
            await Images.Upload(kinds[false].ToArray());
        }

        if (kinds[true].Any())
        {
            ShowAudio(true);
            await Audio.Upload(kinds[true].ToArray());
        }
    }

    private static bool IsSound(string fileName) => SoundFile.Extensions.Contains(Path.GetExtension(fileName).ToLowerInvariant());

    private void Filter()
    {
        string text = FindBox.Text?.Trim() ?? "";
        Images.Filter(text);
        Audio.Filter(text);
    }

    private void OnBusyChanged(string text)
    {
        _busyText = text;
        AddButton.IsEnabled = text is null;
        UpdateHint();
    }

    private void UpdateHint()
    {
        HintText.Text = _busyText ?? $"Double-click to insert at line {_line}. Drop files here to add them.";
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        await Upload(await FileReader.ReadAll(e.DataTransfer.TryGetFiles() ?? Array.Empty<IStorageItem>()));
    }
}
