using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Diorama.ReleaseBuilder;

namespace Diorama.Editor;

public sealed partial class ReleaseNotesWindow : Window
{
    private const int ThumbnailWidth = 96;
    private const int ThumbnailHeight = 54;

    private readonly List<Bitmap> _thumbnails = new();

    public ReleaseNotesWindow()
    {
        InitializeComponent();
        GalleryButton.Click += (_, _) => Close(true);
        CloseButton.Click += (_, _) => Close(false);
        Closed += (_, _) => _thumbnails.ForEach(thumbnail => thumbnail.Dispose());
    }

    public ReleaseNotesWindow(string gameDirectory, ReleaseNotes notes) : this()
    {
        IReadOnlyList<string> images = notes.UnusedImages;
        IReadOnlyList<string> labels = notes.UnusedLabels;
        bool hasImages = images.Count > 0;
        bool isOne = images.Count == 1;
        string them = isOne ? "it" : "them";
        HeadingText.Text = !hasImages ? DescribeLabels(labels.Count) : isOne ? "1 gallery image isn't used" : $"{images.Count} gallery images aren't used";
        DescriptionText.Text = hasImages
            ? $"No script shows {them}, so players can never unlock {them}. You can hide {them} in the gallery editor. The release is still being built."
            : "The release is still being built.";
        LabelText.Text = hasImages
            ? $"{DescribeLabels(labels.Count)}, so players never reach {(labels.Count == 1 ? "it" : "them")}: {string.Join(", ", labels)}"
            : string.Join('\n', labels);
        ImageScroll.IsVisible = hasImages;
        LabelScroll.IsVisible = labels.Count > 0;
        GalleryButton.IsVisible = hasImages;

        foreach (string image in images)
            ImageList.Children.Add(CreateRow(Path.Combine(gameDirectory, image), image));
    }

    private static string DescribeLabels(int count) => count == 1 ? "Nothing jumps to 1 label" : $"Nothing jumps to {count} labels";

    private StackPanel CreateRow(string path, string image)
    {
        var name = new TextBlock { Text = Path.GetFileNameWithoutExtension(image), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(name, image);

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 14,
            Children =
            {
                new Border
                {
                    Width = ThumbnailWidth,
                    Height = ThumbnailHeight,
                    CornerRadius = new CornerRadius(4),
                    ClipToBounds = true,
                    Child = new Image { Source = LoadThumbnail(path), Stretch = Stretch.UniformToFill }
                },
                name
            }
        };
    }

    private Bitmap LoadThumbnail(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            Bitmap thumbnail = Bitmap.DecodeToWidth(stream, ThumbnailWidth * 2);
            _thumbnails.Add(thumbnail);
            return thumbnail;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
