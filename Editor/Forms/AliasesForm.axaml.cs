using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Path = System.IO.Path;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public sealed partial class AliasesForm : SettingsForm
{
    private readonly Thumbnails _thumbnails = new();
    private readonly SoundPreview _soundPreview = new();

    private string _name;

    private AliasItem Selected => AliasList.SelectedItem as AliasItem;

    public override string Title => "Aliases";

    public AliasesForm()
    {
        InitializeComponent();
        AliasList.ItemTemplate = new FuncDataTemplate<AliasItem>((item, _) => item is null ? null : CreateRow(item));
        AliasList.ContextMenu = CreateMenu();
        AliasList.SelectionChanged += (_, _) => OnSelected();
        AddAliasButton.Click += async (_, _) => await AddAlias();
        DetachedFromVisualTree += (_, _) => StopSound();
    }

    public override void StopSound() => _soundPreview.Stop();

    protected override void Check(SettingsFile settings) => settings.CheckBlocks();

    protected override void ShowSettings(SettingsFile settings)
    {
        IReadOnlyList<NovelImage> images = new ImageLibrary(Novel.GameDirectory).GetImages();
        IReadOnlyList<NovelSound> sounds = new SoundLibrary(Novel.GameDirectory).GetSounds();
        var names = new AliasNames(Novel);
        AliasItem[] items = settings.Root.Entries.Select(entry => CreateItem(entry.Key, entry.Value.Value, images, sounds, names)).ToArray();

        if (AliasList.ItemsSource is not IEnumerable<AliasItem> shown || !shown.SequenceEqual(items))
        {
            StopSound();
            AliasList.ItemsSource = null;
            _thumbnails.Clear();
            AliasList.ItemsSource = items;
        }

        AliasList.SelectedItem = items.FirstOrDefault(item => item.Name == _name) ?? items.FirstOrDefault();
        _name = Selected?.Name;
        EmptyText.IsVisible = items.Length == 0;
        ShowImage(Selected?.Image);
    }

    private AliasItem CreateItem(string name, string path, IReadOnlyList<NovelImage> images, IReadOnlyList<NovelSound> sounds, AliasNames names)
    {
        string fullPath = Path.GetFullPath(Path.Combine(Novel.GameDirectory, path));
        bool exists = System.IO.File.Exists(fullPath);

        return new AliasItem(
            name,
            path,
            images.FirstOrDefault(image => image.Path == fullPath),
            sounds.FirstOrDefault(sound => sound.Path == fullPath),
            exists,
            exists ? names.FindWarning(name, fullPath) : "This file doesn't exist",
            exists ? System.IO.File.GetLastWriteTimeUtc(fullPath).Ticks : 0);
    }

    private Control CreateRow(AliasItem item)
    {
        var name = new TextBlock { Text = item.Name, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var path = new TextBlock { Text = item.Path, Classes = { "secondary" }, TextTrimming = TextTrimming.PrefixCharacterEllipsis };
        var texts = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center, Children = { path } };
        var changeButton = new Button { Content = "Change file", VerticalAlignment = VerticalAlignment.Center };
        var renameButton = new Button { Content = "Rename", VerticalAlignment = VerticalAlignment.Center };

        if (item.Warning is not null)
        {
            texts.Children.Add(new TextBlock
            {
                Text = item.Warning,
                TextWrapping = TextWrapping.Wrap,
                Foreground = this.FindResource(item.Exists ? "AccentBrush" : "ProblemBrush") as IBrush
            });
        }

        ToolTip.SetTip(name, item.Name);
        ToolTip.SetTip(path, item.Path);
        changeButton.Click += async (_, _) => await ChangeFile(item);
        renameButton.Click += async (_, _) => await Rename(item);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("80,110,*,Auto,Auto"), ColumnSpacing = 10, MinHeight = 45 };

        foreach (Control control in new[] { CreatePicture(item), name, texts, changeButton, renameButton })
        {
            Grid.SetColumn(control, row.Children.Count);
            row.Children.Add(control);
        }

        return row;
    }

    private Control CreatePicture(AliasItem item)
    {
        if (!item.Exists)
        {
            return new Rectangle
            {
                Width = 80,
                Height = 45,
                StrokeThickness = 1,
                RadiusX = 4,
                RadiusY = 4,
                Stroke = this.FindResource("ProblemBrush") as IBrush,
                StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 3 }
            };
        }

        return new Border
        {
            Height = 45,
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            Background = new SolidColorBrush(Color.FromRgb(52, 52, 52)),
            Child = item.Image is not null ? _thumbnails.Create(item.Image.Path)
                : item.Sound is not null ? new ListenButton(_soundPreview, item.Sound, Novel.GameDirectory) { HorizontalAlignment = HorizontalAlignment.Center }
                : null
        };
    }

    private void OnSelected()
    {
        if (IsRefreshing || Selected is null)
            return;

        _name = Selected.Name;
        ShowImage(Selected.Image);
    }

    private async Task AddAlias()
    {
        if (await new AliasWindow(Novel).ShowDialog<AliasChoice>(Owner) is not AliasChoice choice)
            return;

        _name = choice.Name;
        Settings.Set(null, choice.Name, choice.Path, isQuoted: true);
        AliasList.ScrollIntoView(AliasList.SelectedItem);
    }

    private async Task ChangeFile(AliasItem item)
    {
        AliasList.SelectedItem = item;

        if (await new AliasWindow(Novel, item.Name, item.Path).ShowDialog<AliasChoice>(Owner) is AliasChoice choice)
            Settings.Set(null, item.Name, choice.Path);
    }

    private Task Rename(AliasItem item)
    {
        AliasList.SelectedItem = item;
        return Rename(item.Name, () => new AliasRename(Novel, item.Name), name => _name = name);
    }

    private async Task Delete(AliasItem item)
    {
        if (await Dialogs.Confirm(Owner, $"Delete the alias '{item.Name}'? The file itself stays.{DescribeUses(item.Name)}", "Delete"))
            Settings.Remove(null, item.Name);
    }

    private string DescribeUses(string name)
    {
        try
        {
            string[] uses = new AliasRename(Novel, name).Uses
                .Where(uses => uses.File != File)
                .Select(uses => $"{uses.File.Name}: {uses.Description}")
                .ToArray();

            return uses.Length == 0 ? "" : $"\n\nIt's still used here:\n{string.Join('\n', uses)}";
        }
        catch (GameFileException)
        {
            return "";
        }
    }

    private ContextMenu CreateMenu()
    {
        var change = new MenuItem { Header = "Change file..." };
        var rename = new MenuItem { Header = "Rename..." };
        var delete = new MenuItem { Header = "Delete..." };
        change.Click += async (_, _) => await RunOnSelected(ChangeFile);
        rename.Click += async (_, _) => await RunOnSelected(Rename);
        delete.Click += async (_, _) => await RunOnSelected(Delete);
        return new ContextMenu { ItemsSource = new[] { change, rename, delete } };
    }

    private Task RunOnSelected(Func<AliasItem, Task> action) => Selected is null ? Task.CompletedTask : action(Selected);
}
