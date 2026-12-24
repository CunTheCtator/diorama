using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;
using Panel = Avalonia.Controls.Panel;

public sealed class Thumbnails
{
    private const int DecodedWidth = 360;

    private readonly Dictionary<string, Bitmap> _bitmaps = new();

    private CancellationTokenSource _loading = new();

    public Button CreateTile(NovelImage image, double ratio, params NovelImage[] layersBelow)
    {
        var picture = new Panel();
        picture.Children.AddRange(layersBelow.Append(image).Select(layer => CreateLater(layer.Path)));

        var tile = new Button
        {
            Content = new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new AspectBox
                    {
                        Ratio = ratio,
                        Child = new Border
                        {
                            CornerRadius = new CornerRadius(4),
                            ClipToBounds = true,
                            Background = new SolidColorBrush(Color.FromRgb(52, 52, 52)),
                            Child = picture
                        }
                    },
                    new TextBlock { Text = image.Name, Margin = new Thickness(2, 0), TextTrimming = TextTrimming.CharacterEllipsis }
                }
            }
        };

        tile.Classes.Add("tile");
        return tile;
    }

    public Border CreateLater(string path)
    {
        var picture = new Border();
        _ = Fill(picture, path, _loading.Token);
        return picture;
    }

    public void Clear()
    {
        _loading.Cancel();
        _loading = new CancellationTokenSource();

        foreach (Bitmap bitmap in _bitmaps.Values)
            bitmap.Dispose();

        _bitmaps.Clear();
    }

    public Control Create(string path)
    {
        try
        {
            return new Border { Background = CreateBrush(Load(path)) };
        }
        catch (Exception)
        {
            return new TextBlock
            {
                Text = "Can't be read",
                Foreground = Brushes.Salmon,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }

    private async Task Fill(Border picture, string path, CancellationToken cancellation)
    {
        try
        {
            if (!_bitmaps.ContainsKey(path))
            {
                Bitmap bitmap = await Task.Run(() => Decode(path), cancellation);

                if (cancellation.IsCancellationRequested || !_bitmaps.TryAdd(path, bitmap))
                    bitmap.Dispose();
            }

            if (!cancellation.IsCancellationRequested)
                picture.Background = CreateBrush(_bitmaps[path]);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
            picture.Child = Create(path);
        }
    }

    private Bitmap Load(string path)
    {
        return _bitmaps.TryGetValue(path, out Bitmap loaded) ? loaded : _bitmaps[path] = Decode(path);
    }

    private static ImageBrush CreateBrush(Bitmap bitmap) => new(bitmap) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };

    private static Bitmap Decode(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Bitmap.DecodeToWidth(stream, DecodedWidth);
    }
}
