using System;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed partial class GalleryTile : UserControl
{
    public string File { get; }

    public event Action HideRequested;

    public GalleryTile()
    {
        InitializeComponent();
        HideButton.Click += (_, _) => HideRequested?.Invoke();
    }

    public GalleryTile(string file, string name, Control image) : this()
    {
        File = file;
        ImageHost.Content = image;
        NameText.Text = name;
        ToolTip.SetTip(NameText, file);

        bool canBeStored = !file.Contains('"');
        TitleBox.IsEnabled = canBeStored;
        HideButton.IsEnabled = canBeStored;
        Picture.IsEnabled = canBeStored;
    }

    public void Show(string title, bool isUnused)
    {
        UnusedMark.IsVisible = isUnused;

        if ((TitleBox.Text ?? "") != title)
            TitleBox.Text = title;
    }
}
