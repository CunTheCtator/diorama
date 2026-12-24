using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public sealed partial class ImagesView : UserControl
{
    private const int SceneColumns = 3;
    private const int CharacterColumns = 4;
    private const double SceneRatio = 16.0 / 9.0;
    private const double CharacterRatio = 80.0 / 84.0;

    private readonly Thumbnails _thumbnails = new();
    private readonly List<AssetGroup> _groups = new();

    private NovelFolder _novel;
    private ImageLibrary _library;
    private string _shownState;
    private string _filter = "";

    private Window Owner => (Window)TopLevel.GetTopLevel(this);

    public event Action<string> InsertRequested;
    public event Action<NovelImage> ImageChosen;
    public event Action FilesChanged;

    public ImagesView()
    {
        InitializeComponent();
    }

    public void Open(NovelFolder novel)
    {
        _novel = novel;
        _library = new ImageLibrary(novel.GameDirectory);
        _shownState = null;
        Refresh();
    }

    public void Refresh()
    {
        IReadOnlyList<NovelImage> images = _library.GetImages();
        IReadOnlyDictionary<string, string> names = _novel.CharacterNames;
        string state = string.Join('|', images.Select(image => $"{image.Path}:{File.GetLastWriteTimeUtc(image.Path).Ticks}").Concat(names.Values));

        if (state == _shownState)
            return;

        _shownState = state;
        Sections.Children.Clear();

        _thumbnails.Clear();
        _groups.Clear();

        foreach (IGrouping<string, NovelImage> section in images.GroupBy(image => image.Section))
        {
            NovelImage first = section.First();
            string title = first.Character is string id ? names.GetValueOrDefault(id, id) + section.Key[id.Length..] : section.Key;
            _groups.Add(CreateGroup(title, first.Kind, section));
        }

        Sections.Children.AddRange(_groups.Select(group => group.View));
        Filter(_filter);
    }

    public void Filter(string text)
    {
        _filter = text;
        int shownCount = _groups.Count(group => group.Filter(text));
        EmptyText.IsVisible = shownCount == 0;
        EmptyText.Text = _groups.Count == 0 ? "No images yet. PNG, JPG and WebP all work." : "No image has that name.";
    }

    public Task Upload(IReadOnlyList<(string FileName, byte[] Content)> files) => ImageImport.Add(Owner, _novel, files, () =>
    {
        Refresh();
        FilesChanged?.Invoke();
    });

    private AssetGroup CreateGroup(string title, ImageKind kind, IEnumerable<NovelImage> images)
    {
        bool isCharacter = kind == ImageKind.Character;
        (string Name, Control View)[] tiles = images
            .Select(image => (image.Name, CreateTile(image, isCharacter ? CharacterRatio : SceneRatio)))
            .ToArray();
        var grid = new UniformGrid { Columns = isCharacter ? CharacterColumns : SceneColumns, ColumnSpacing = 10, RowSpacing = 10 };
        grid.Children.AddRange(tiles.Select(tile => tile.View));

        var heading = new TextBlock { Text = title };
        heading.Classes.Add("group");
        return new AssetGroup(title, new StackPanel { Spacing = 10, Children = { heading, grid } }, tiles);
    }

    private Control CreateTile(NovelImage image, double ratio)
    {
        var menu = new List<MenuItem>();
        Button tile = _thumbnails.CreateTile(image, ratio);
        tile.Click += (_, _) => ImageChosen?.Invoke(image);
        ToolTip.SetTip(tile, image.Command is string tip ? $"{image.Name}\nDouble-click inserts {tip}" : image.Name);

        if (image.Command is string command)
        {
            tile.AddHandler(DoubleTappedEvent, (_, _) => InsertRequested?.Invoke(command), RoutingStrategies.Bubble, handledEventsToo: true);
            menu.Add(CreateMenuItem("Insert", () => InsertRequested?.Invoke(command)));
        }

        menu.Add(CreateMenuItem("Delete...", async () => await Delete(image)));
        tile.ContextMenu = new ContextMenu { ItemsSource = menu };
        return tile;
    }

    private static MenuItem CreateMenuItem(string text, Action action)
    {
        var item = new MenuItem { Header = text };
        item.Click += (_, _) => action();
        return item;
    }

    private async Task Delete(NovelImage image)
    {
        string path = Path.GetRelativePath(_novel.GameDirectory, image.Path);

        if (!await Dialogs.Confirm(Owner, $"Delete '{path}'? This can't be undone.", "Delete"))
            return;

        try
        {
            File.Delete(image.Path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await Dialogs.Tell(Owner, exception.Message);
        }

        Refresh();
        FilesChanged?.Invoke();
    }

    public async Task ChooseImages() => await Upload(await ImageImport.Choose(Owner));
}
