using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public sealed partial class CharactersForm : SettingsForm
{
    private const double SmallestSize = 0.2;
    private const double LargestSize = 2;
    private const double ImageRatio = 80.0 / 84.0;
    private const string DefaultColor = "#ffffff";

    private readonly Thumbnails _thumbnails = new();

    private IReadOnlyDictionary<string, CharacterProfile> _characters = new Dictionary<string, CharacterProfile>();
    private NovelImage[] _images = Array.Empty<NovelImage>();
    private string _shownImages;
    private string _id;
    private string _expression;
    private string _outfit;
    private string _item;

    public override string Title => "Characters";

    private CharacterProfile Character => _characters[_id];
    private bool HasLayers => _images.Any(image => image.Layer == CharacterLayer.Face);

    public CharactersForm()
    {
        InitializeComponent();

        CharacterList.ItemTemplate = new FuncDataTemplate<CharacterItem>((item, _) => CreateListRow(item));
        CharacterList.ContextMenu = CreateMenu();
        CharacterList.SelectionChanged += (_, _) => OnSelected();
        AddCharacterButton.Click += async (_, _) => await AddCharacter();
        RenameButton.Click += async (_, _) => await Rename();
        AddExpressionsButton.Click += async (_, _) => await AddImages(HasLayers ? CharacterLayer.Face : CharacterLayer.Whole);
        AddOutfitsButton.Click += async (_, _) => await AddImages(CharacterLayer.Outfit);
        AddItemsButton.Click += async (_, _) => await AddImages(CharacterLayer.Item);
        OnTyped(NameBox, ChangeName);
        NameColorField.ColorChanged += color => Settings.Set(_id, "color", color, DefaultColor);
        SizeSlider.ValueChanged += (_, e) => ChangeSize(e.NewValue);
        OutfitBox.SelectionChanged += (_, _) => ChangeOutfit();
    }

    protected override void Check(SettingsFile settings) => CharacterProfile.AllFrom(settings);

    protected override void ShowSettings(SettingsFile settings)
    {
        _characters = CharacterProfile.AllFrom(settings);

        if (_id is null || !_characters.ContainsKey(_id))
            Choose(_characters.Keys.FirstOrDefault());

        CharacterItem[] items = _characters.Values
            .Select(character => new CharacterItem(character.Id, character.DisplayName, ToColor(character.NameColor)))
            .ToArray();

        if (CharacterList.ItemsSource is not IEnumerable<CharacterItem> shown || !shown.SequenceEqual(items))
            CharacterList.ItemsSource = items;

        CharacterList.SelectedItem = items.FirstOrDefault(item => item.Id == _id);
        EmptyText.IsVisible = _id is null;
        Fields.IsVisible = _id is not null;

        if (_id is null)
            ShowSample(null);
        else
            ShowCharacter();
    }

    private void ShowCharacter()
    {
        string[] oldNames = Character.OldNames.Where(name => name != _id).ToArray();

        Fill(NameBox, Character.DisplayName);
        Fill(IdBox, _id);
        OldNamesText.Text = $"Was called {string.Join(" and ", oldNames)} before. Saves from then still work.";
        OldNamesText.IsVisible = oldNames.Length > 0;
        NameColorField.Show(ColorField.ToHex(Character.NameColor));
        SizeSlider.Minimum = Math.Min(SmallestSize, Character.Scale);
        SizeSlider.Maximum = Math.Max(LargestSize, Character.Scale);
        SizeSlider.Value = Character.Scale;
        SizeText.Text = Character.Scale.ToString("0.00", CultureInfo.InvariantCulture);
        ShowImages();
    }

    private void ShowImages()
    {
        NovelImage[] images = new ImageLibrary(Novel.GameDirectory).GetImages().Where(image => image.Character == _id).ToArray();
        string state = string.Join('|', images.Select(image => $"{image.Path}:{System.IO.File.GetLastWriteTimeUtc(image.Path).Ticks}").Prepend(Character.Outfit).Prepend(_id));

        _images = images;

        if (state != _shownImages)
        {
            _shownImages = state;
            ExpressionGrid.Children.Clear();
            OutfitGrid.Children.Clear();
            ItemGrid.Children.Clear();
            _thumbnails.Clear();
            AddTiles(ExpressionGrid, CharacterLayer.Whole, name => _expression = name);
            AddTiles(ExpressionGrid, CharacterLayer.Face, name => _expression = name);
            AddTiles(OutfitGrid, CharacterLayer.Outfit, name => _outfit = name);
            AddTiles(ItemGrid, CharacterLayer.Item, name => _item = _item == name ? null : name);
        }

        string[] outfits = GetNames(CharacterLayer.Outfit).ToArray();
        OutfitRow.IsVisible = HasLayers && outfits.Length > 0;
        OutfitBox.PlaceholderText = $"There is no outfit '{Character.Outfit}', choose one";

        if (OutfitBox.ItemsSource is not IEnumerable<string> shown || !shown.SequenceEqual(outfits))
            OutfitBox.ItemsSource = outfits;

        OutfitBox.SelectedItem = Character.Outfit;
        LayersPanel.IsVisible = HasLayers;
        WholeImagesPanel.IsVisible = !HasLayers;
        WholeImagesText.Text = _images.Length == 0
            ? $"Add separate face images to give {Character.DisplayName} outfits and held items."
            : $"{Character.DisplayName}'s sprites are whole images. Add separate face images to give {Character.DisplayName} outfits and held items.";
        NoExpressionsText.IsVisible = ExpressionGrid.Children.Count == 0;
        NoExpressionsText.Text = $"No images yet. The one called '{CharacterImages.DefaultExpression}' is shown when a script names no expression.";
        ShowChosenImages();
    }

    private void ShowChosenImages()
    {
        string[] expressions = GetNames(CharacterLayer.Whole).Concat(GetNames(CharacterLayer.Face)).ToArray();

        if (!expressions.Contains(_expression))
            _expression = expressions.FirstOrDefault(name => name == CharacterImages.DefaultExpression) ?? expressions.FirstOrDefault();

        if (!GetNames(CharacterLayer.Outfit).Contains(_outfit))
            _outfit = null;

        if (!GetNames(CharacterLayer.Item).Contains(_item))
            _item = null;

        MarkChosen(ExpressionGrid, _expression);
        MarkChosen(OutfitGrid, _outfit ?? Character.Outfit);
        MarkChosen(ItemGrid, _item);
        ShowSample(new PreviewSample(PreviewSampleKind.Character, "Updates as you change the form")
        {
            Character = _id,
            Expression = _expression,
            Outfit = _outfit,
            Item = _item
        });
    }

    private IEnumerable<string> GetNames(CharacterLayer layer) => _images.Where(image => image.Layer == layer).Select(image => image.Name);

    private void AddTiles(UniformGrid grid, CharacterLayer layer, Action<string> choose)
    {
        foreach (NovelImage image in _images.Where(image => image.Layer == layer))
        {
            Button tile = _thumbnails.CreateTile(image, ImageRatio, layer == CharacterLayer.Face ? GetLayersBelowFace() : Array.Empty<NovelImage>());
            tile.Tag = image.Name;
            tile.Click += (_, _) =>
            {
                choose(image.Name);
                ShowChosenImages();
            };
            ToolTip.SetTip(tile, image.Name);
            grid.Children.Add(tile);
        }
    }

    private NovelImage[] GetLayersBelowFace()
    {
        return _images
            .Where(image => image.Layer == CharacterLayer.Body || image.Layer == CharacterLayer.Outfit && image.Name == Character.Outfit)
            .OrderBy(image => image.Layer)
            .ToArray();
    }

    private static void MarkChosen(UniformGrid grid, string name)
    {
        foreach (Control tile in grid.Children)
            tile.Classes.Set("chosen", Equals(tile.Tag, name));
    }

    private void Choose(string id)
    {
        _id = id;
        _expression = null;
        _outfit = null;
        _item = null;
    }

    private void OnSelected()
    {
        if (IsRefreshing || CharacterList.SelectedItem is not CharacterItem item || item.Id == _id)
            return;

        Choose(item.Id);
        Refresh();
    }

    private void ChangeName(string name)
    {
        if (_id is not null)
            Settings.Set(_id, "name", name);
    }

    private void ChangeSize(double size)
    {
        double rounded = Math.Round(size, 2);

        if (!IsRefreshing && Math.Abs(rounded - Character.Scale) >= 0.005)
            Settings.Set(_id, "scale", rounded.ToString("0.##", CultureInfo.InvariantCulture), "1");
    }

    private void ChangeOutfit()
    {
        if (IsRefreshing || OutfitBox.SelectedItem is not string outfit)
            return;

        _outfit = null;
        Settings.Set(_id, "outfit", outfit, CharacterProfile.DefaultOutfit);
        ShowChosenImages();
    }

    private async Task AddCharacter()
    {
        string name = await Dialogs.AskForName(
            Owner,
            "Name of the new character in scripts, for example taavi:",
            "Add",
            findProblem: text => CharacterNames.FindProblem(_characters.Values, text));

        if (name is null)
            return;

        Choose(name);
        Settings.AddBlock(name, $"name \"{char.ToUpper(name[0])}{name[1..]}\"");
        CharacterList.ScrollIntoView(CharacterList.SelectedItem);
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private async Task AddImages(CharacterLayer layer)
    {
        await ImageImport.Add(Owner, Novel, await ImageImport.Choose(Owner), ReportFilesChanged, _id, layer);
    }

    private Task Rename()
    {
        string name = _id;
        return Rename(name, () => new CharacterRename(Novel, name), Choose);
    }

    private async Task Delete()
    {
        if (_id is null)
            return;

        if (await Dialogs.Confirm(Owner, $"Delete {Character.DisplayName} from the characters? The images stay in the novel's folder.{DescribeUses()}", "Delete"))
            Settings.RemoveBlock(_id);
    }

    private string DescribeUses()
    {
        try
        {
            string[] uses = new CharacterRename(Novel, _id).Uses
                .Where(uses => uses.File.IsScript)
                .Select(uses => $"{uses.File.Name}: {uses.Description}")
                .ToArray();

            return uses.Length == 0 ? "" : $"\n\nScripts still use this character:\n{string.Join('\n', uses)}";
        }
        catch (GameFileException)
        {
            return "";
        }
    }

    private ContextMenu CreateMenu()
    {
        var rename = new MenuItem { Header = "Rename..." };
        var delete = new MenuItem { Header = "Delete..." };
        rename.Click += async (_, _) => await Rename();
        delete.Click += async (_, _) => await Delete();
        return new ContextMenu { ItemsSource = new[] { rename, delete } };
    }

    private static Control CreateListRow(CharacterItem item) => item is null ? null : new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 10,
        Children =
        {
            new Ellipse { Width = 12, Height = 12, Fill = new SolidColorBrush(item.Color) },
            new TextBlock { Text = item.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }
        }
    };

    private static Color ToColor(Microsoft.Xna.Framework.Color color) => Color.FromRgb(color.R, color.G, color.B);
}
