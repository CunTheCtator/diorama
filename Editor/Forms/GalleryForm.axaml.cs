using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public sealed partial class GalleryForm : SettingsForm
{
    private const string ImagesBlock = "images";
    private const string HiddenBlock = "hidden";
    private const string EndingsBlock = "endings";
    private const double DragDistance = 6;
    private const double ScrollEdge = 40;
    private const double ScrollStep = 14;

    private readonly Thumbnails _thumbnails = new();
    private readonly Dictionary<string, GalleryTile> _tiles = new();

    private GalleryImages _images;
    private GalleryOrder _order;
    private string _shownState;
    private string[] _hiddenFiles = Array.Empty<string>();
    private string[] _visibleFiles = Array.Empty<string>();
    private IReadOnlyList<GalleryItem> _endings = Array.Empty<GalleryItem>();
    private bool _showsEndings;
    private int _page;

    private GalleryTile _pressedTile;
    private Point _pressedPoint;
    private bool _isDragging;
    private (GalleryTile Tile, bool IsAfter)? _dropPlace;

    public override string Title => "Gallery";

    public GalleryForm()
    {
        InitializeComponent();
        EnabledSwitch.IsCheckedChanged += (_, _) =>
        {
            if (!IsRefreshing)
                Settings.Set(null, "enabled", EnabledSwitch.IsChecked == true ? "true" : "false", "true");
        };
        AddEndingButton.Click += async (_, _) => await AddEnding();
    }

    protected override void ForgetFiles() => _images = null;

    protected override void Check(SettingsFile settings) => GalleryConfig.From(settings);

    protected override void ShowSettings(SettingsFile settings)
    {
        GalleryConfig config = GalleryConfig.From(settings);
        _images ??= new GalleryImages(Novel);
        _order = new GalleryOrder(_images, settings.GetBlock(ImagesBlock));
        _hiddenFiles = config.Hidden.Select(_images.FindFile).Where(file => file is not null).Distinct().ToArray();
        _visibleFiles = _order.Files.Except(_hiddenFiles).ToArray();
        _endings = config.Endings;

        EnabledSwitch.IsChecked = config.IsEnabled;
        EnabledText.Text = config.IsEnabled
            ? "Players open it from the title screen. An image is locked until a script has shown it."
            : "Players don't see it. Titles, order and endings are kept for when you turn it on again.";
        GalleryPanel.IsVisible = config.IsEnabled;

        if (_images.State != _shownState)
        {
            _shownState = _images.State;
            ImageGrid.Children.Clear();
            HiddenRows.Children.Clear();
            _tiles.Clear();
            _thumbnails.Clear();
        }

        ShowImages();
        ShowHidden();
        ShowEndings();
        ShowPreview(config.IsEnabled);
    }

    private void ShowImages()
    {
        GalleryTile[] tiles = _visibleFiles.Select(file => _tiles.GetValueOrDefault(file) ?? CreateTile(file)).ToArray();

        if (!ImageGrid.Children.SequenceEqual(tiles))
        {
            ImageGrid.Children.Clear();
            ImageGrid.Children.AddRange(tiles);
        }

        foreach (GalleryTile tile in tiles)
            tile.Show(_order.GetTitle(tile.File), IsUnused(tile.File));

        int unusedCount = _visibleFiles.Count(IsUnused);
        NoImagesText.IsVisible = tiles.Length == 0;
        UnusedText.IsVisible = unusedCount > 0 || !_images.HasReadAllScripts;
        UnusedText.Text = !_images.HasReadAllScripts ? "Unused images can't be marked until the problem in the scripts is fixed."
            : unusedCount == 1 ? "1 image is not used in any script, so players can never unlock it."
            : $"{unusedCount} images are not used in any script, so players can never unlock them.";
    }

    private bool IsUnused(string file) => _images.HasReadAllScripts && _images.UnusedFiles.Contains(file);

    private GalleryTile CreateTile(string file)
    {
        var tile = new GalleryTile(file, Path.GetFileNameWithoutExtension(file), _thumbnails.CreateLater(GetPath(file)));
        _tiles.Add(file, tile);
        OnTyped(tile.TitleBox, title =>
        {
            if (title == _order.GetTitle(file))
                return;

            _order.SetTitle(file, title);
            WriteOrder($"title of {file}");
        });
        tile.TitleBox.GotFocus += (_, _) => ShowImagePage(file);
        tile.HideRequested += () => Settings.Set(HiddenBlock, FindHiddenName(file) ?? _images.GetName(file), "true");
        tile.Picture.PointerPressed += (_, e) => OnPressed(tile, e);
        tile.Picture.PointerMoved += (_, e) => OnMoved(e);
        tile.Picture.PointerReleased += (_, _) => OnReleased();
        tile.Picture.PointerCaptureLost += (_, _) => StopDragging();
        tile.Picture.ContextMenu = CreateMenu(file);
        return tile;
    }

    private ContextMenu CreateMenu(string file)
    {
        var toStart = new MenuItem { Header = "Move to the start" };
        var toEnd = new MenuItem { Header = "Move to the end" };
        toStart.Click += (_, _) => Move(() => _order.Move(file, 0));
        toEnd.Click += (_, _) => Move(() => _order.Move(file, _order.Files.Count - 1));
        return new ContextMenu { ItemsSource = new[] { toStart, toEnd } };
    }

    private void Move(Action move)
    {
        move();
        WriteOrder($"order {Guid.NewGuid()}");
    }

    private void WriteOrder(string undoName) => Settings.SetAll(ImagesBlock, _order.GetSettings(), undoName);

    private void ShowHidden()
    {
        HiddenPanel.IsVisible = _hiddenFiles.Length > 0;

        if (HiddenRows.Children.Select(row => (string)row.Tag).SequenceEqual(_hiddenFiles))
            return;

        HiddenRows.Children.Clear();
        HiddenRows.Children.AddRange(_hiddenFiles.Select(CreateHiddenRow));
    }

    private Control CreateHiddenRow(string file)
    {
        var picture = new Border
        {
            Width = 80,
            Height = 45,
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            Opacity = 0.6,
            Child = _thumbnails.CreateLater(GetPath(file))
        };
        var name = new TextBlock { Text = Path.GetFileNameWithoutExtension(file), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var showButton = new Button { Content = "Show in gallery", VerticalAlignment = VerticalAlignment.Center };
        showButton.Click += (_, _) => ShowAgain(file);
        ToolTip.SetTip(name, file);
        Grid.SetColumn(name, 1);
        Grid.SetColumn(showButton, 2);

        return new Grid
        {
            Tag = file,
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 14,
            Children = { picture, name, showButton }
        };
    }

    private void ShowAgain(string file)
    {
        while (FindHiddenName(file) is string name)
            Settings.Remove(HiddenBlock, name);
    }

    private string FindHiddenName(string file) => Settings.Parse().GetBlock(HiddenBlock).Entries.Keys.FirstOrDefault(name => _images.FindFile(name) == file);

    private void ShowEndings()
    {
        EndingRow[] rows = EndingRows.Children.OfType<EndingRow>().ToArray();

        if (!rows.Select(row => row.EndingName).SequenceEqual(_endings.Select(ending => ending.Name)))
        {
            rows = _endings.Select(ending => CreateEndingRow(ending.Name)).ToArray();
            EndingRows.Children.Clear();
            EndingRows.Children.AddRange(rows);
        }

        for (int index = 0; index < rows.Length; index++)
        {
            Fill(rows[index].TitleBox, _endings[index].Title);
            rows[index].TitleBox.Classes.Set("wrong", false);
        }

        EndingHeadings.IsVisible = rows.Length > 0;
        NoEndingsText.IsVisible = rows.Length == 0;
    }

    private EndingRow CreateEndingRow(string name)
    {
        var row = new EndingRow(name);
        OnTyped(row.TitleBox, title =>
        {
            row.TitleBox.Classes.Set("wrong", title.Trim().Length == 0);

            if (title.Trim().Length > 0)
                Settings.Set(EndingsBlock, name, title);
        });
        row.TitleBox.GotFocus += (_, _) => ShowEndingPage(name);
        row.TitleBox.LostFocus += (_, _) => Refresh();
        row.RenameButton.Click += async (_, _) => await Rename(name, () => new EndingRename(Novel, name), _ => { });
        row.RemoveButton.Click += async (_, _) => await RemoveEnding(name);
        return row;
    }

    private async Task AddEnding()
    {
        string name = await Dialogs.AskForName(
            Owner,
            "Name of the ending in scripts, for example trueEnding. '@end trueEnding' then unlocks it:",
            "Add",
            findProblem: text => EndingRename.FindProblem(_endings.Select(ending => ending.Name), text));

        if (name is null)
            return;

        Settings.Set(EndingsBlock, name, name, isQuoted: true);
        TextBox titleBox = EndingRows.Children.OfType<EndingRow>().First(row => row.EndingName == name).TitleBox;
        titleBox.Focus();
        titleBox.SelectAll();
    }

    private async Task RemoveEnding(string name)
    {
        if (await Dialogs.Confirm(Owner, $"Remove the ending '{name}'?{DescribeUses(name)}", "Remove"))
            Settings.Remove(EndingsBlock, name);
    }

    private string DescribeUses(string name)
    {
        try
        {
            string[] uses = new EndingRename(Novel, name).Uses
                .Where(uses => uses.File != File)
                .Select(uses => $"{uses.File.Name}: {uses.Description}")
                .ToArray();

            return uses.Length == 0 ? "" : $"\n\nScripts still use it, and need to be changed:\n{string.Join('\n', uses)}";
        }
        catch (GameFileException)
        {
            return "";
        }
    }

    private void ShowImagePage(string file)
    {
        _showsEndings = false;
        _page = Array.IndexOf(_visibleFiles, file) / GalleryScreen.ImagesPerPage;
        ShowPreview(true);
    }

    private void ShowEndingPage(string name)
    {
        _showsEndings = true;
        _page = _endings.TakeWhile(ending => ending.Name != name).Count() / GalleryScreen.EndingsPerPage;
        ShowPreview(true);
    }

    private void ShowPreview(bool isEnabled)
    {
        if (!isEnabled || _visibleFiles.Length + _endings.Count == 0)
        {
            ShowSample(new PreviewSample(PreviewSampleKind.TitleScreen, "The title screen has no Gallery button now"));
            return;
        }

        if (_visibleFiles.Length == 0 || _endings.Count == 0)
            _showsEndings = _visibleFiles.Length == 0;

        int count = _showsEndings ? _endings.Count : _visibleFiles.Length;
        int itemsPerPage = _showsEndings ? GalleryScreen.EndingsPerPage : GalleryScreen.ImagesPerPage;
        _page = Math.Clamp(_page, 0, (count - 1) / itemsPerPage);

        string caption = GalleryProgress.CountLockedInPreview(Math.Min(itemsPerPage, count - _page * itemsPerPage)) switch
        {
            0 => "The gallery",
            1 => "The last one shows how locked ones look",
            _ => "The last two show how locked ones look"
        };
        ShowSample(new PreviewSample(PreviewSampleKind.Gallery, caption) { ShowsEndings = _showsEndings, Page = _page });
    }

    private void OnPressed(GalleryTile tile, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(tile).Properties.IsLeftButtonPressed)
            return;

        _pressedTile = tile;
        _pressedPoint = e.GetPosition(ImageGrid);
        e.Pointer.Capture(tile.Picture);
    }

    private void OnMoved(PointerEventArgs e)
    {
        if (_pressedTile is null)
            return;

        Point point = e.GetPosition(ImageGrid);
        Vector distance = point - _pressedPoint;

        if (!_isDragging && distance.Length < DragDistance)
            return;

        _isDragging = true;
        _pressedTile.Opacity = 0.4;
        ScrollNearEdge(e.GetPosition(Scroller).Y);
        ShowDropPlace(point);
    }

    private void ScrollNearEdge(double y)
    {
        double step = y < ScrollEdge ? -ScrollStep : y > Scroller.Bounds.Height - ScrollEdge ? ScrollStep : 0;
        Scroller.Offset += new Vector(0, step);
    }

    private void ShowDropPlace(Point point)
    {
        GalleryTile nearest = ImageGrid.Children.OfType<GalleryTile>()
            .OrderBy(tile => Math.Max(0, Math.Max(tile.Bounds.Top - point.Y, point.Y - tile.Bounds.Bottom)))
            .ThenBy(tile => Math.Abs(tile.Bounds.Center.X - point.X))
            .First();
        bool isAfter = point.X > nearest.Bounds.Center.X;
        double halfSpacing = ImageGrid.ColumnSpacing / 2;

        _dropPlace = (nearest, isAfter);
        DropMark.IsVisible = true;
        DropMark.Height = nearest.Picture.Bounds.Height;
        Avalonia.Controls.Canvas.SetLeft(DropMark, (isAfter ? nearest.Bounds.Right + halfSpacing : nearest.Bounds.Left - halfSpacing) - DropMark.Width / 2);
        Avalonia.Controls.Canvas.SetTop(DropMark, nearest.Bounds.Top);
    }

    private void OnReleased()
    {
        GalleryTile tile = _pressedTile;
        (GalleryTile Tile, bool IsAfter)? place = _isDragging ? _dropPlace : null;
        bool isClick = tile is not null && !_isDragging;
        StopDragging();

        if (isClick)
            ShowImagePage(tile.File);
        else if (place is (GalleryTile neighbor, bool isAfter))
            Move(() => _order.MoveNextTo(tile.File, neighbor.File, isAfter));
    }

    private void StopDragging()
    {
        if (_pressedTile is not null)
            _pressedTile.Opacity = 1;

        _pressedTile = null;
        _isDragging = false;
        _dropPlace = null;
        DropMark.IsVisible = false;
    }

    private string GetPath(string file) => Path.Combine(Novel.GameDirectory, file);
}
