using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Diorama.Editor;

public sealed partial class UploadWindow : Window
{
    private const string NewCharacter = "New character...";

    private static readonly string[] KindNames = { "Background", "Illustration (CG)", "Character", "Interface (dialogue box, buttons...)", "Mask for scene changes", "Other (logo, icon...)" };
    private static readonly string[] LayerNames = { "Whole picture", "Body (under everything)", "Outfit", "Face", "Held item (over everything)" };
    private static readonly Regex HexColor = new("^#[0-9a-fA-F]{6}$");

    private readonly NovelFolder _novel;
    private readonly ImageLibrary _library;
    private readonly byte[] _content;
    private readonly Bitmap _bitmap;

    private ImageKind Kind => (ImageKind)KindBox.SelectedIndex;
    private bool IsNewCharacter => Kind == ImageKind.Character && Equals(CharacterBox.SelectedItem, NewCharacter);
    private CharacterLayer Layer => Kind == ImageKind.Character ? (CharacterLayer)LayerBox.SelectedIndex : CharacterLayer.Whole;
    private string ImageName => Layer == CharacterLayer.Body ? CharacterImages.Body : NameBox.Text;
    private string Character => IsNewCharacter ? IdBox.Text : CharacterBox.SelectedItem as string;

    public UploadWindow()
    {
        InitializeComponent();
    }

    public UploadWindow(NovelFolder novel, ImageLibrary library, string fileName, byte[] content, string title)
        : this()
    {
        _novel = novel;
        _library = library;
        _content = content;

        using var stream = new MemoryStream(content);
        _bitmap = new Bitmap(stream);

        Title = title;
        Preview.Source = _bitmap;
        SizeText.Text = $"{fileName}\n{_bitmap.PixelSize.Width} x {_bitmap.PixelSize.Height}";
        KindBox.ItemsSource = KindNames;
        CharacterBox.ItemsSource = new Suggestions(novel).CharacterIds.Append(NewCharacter).ToArray();
        CharacterBox.SelectedIndex = 0;
        LayerBox.ItemsSource = LayerNames;
        LayerBox.SelectedIndex = 0;
        NameBox.Text = FileReader.SuggestName(fileName);
        KindBox.SelectedIndex = (int)(_bitmap.PixelSize.Width > _bitmap.PixelSize.Height ? ImageKind.Background : ImageKind.Character);

        KindBox.SelectionChanged += (_, _) => UpdateForm();
        LayerBox.SelectionChanged += (_, _) => UpdateForm();
        CharacterBox.SelectionChanged += (_, _) => UpdateForm();

        foreach (TextBox box in new[] { NameBox, IdBox, DisplayNameBox, ColorBox })
            box.TextChanged += (_, _) => UpdateForm();

        SkipButton.Click += (_, _) => Close();
        AddButton.Click += async (_, _) => await Add();
        Closed += (_, _) => _bitmap.Dispose();
        UpdateForm();
    }

    public void SelectKind(ImageKind kind) => KindBox.SelectedIndex = (int)kind;

    public void SelectCharacter(string character, CharacterLayer layer)
    {
        KindBox.SelectedIndex = (int)ImageKind.Character;
        CharacterBox.SelectedItem = character;
        LayerBox.SelectedIndex = (int)layer;
    }

    private void UpdateForm()
    {
        CharacterPanel.IsVisible = Kind == ImageKind.Character;
        NewCharacterPanel.IsVisible = IsNewCharacter;
        NameLabel.IsVisible = NameBox.IsVisible = Layer != CharacterLayer.Body;
        NameLabel.Text = Layer switch
        {
            _ when Kind != ImageKind.Character => "Name in scripts",
            CharacterLayer.Outfit => $"Outfit ('{CharacterImages.DefaultExpression}' is worn until a script names another)",
            CharacterLayer.Item => "Item, for example clipboard",
            _ => $"Expression ('{CharacterImages.DefaultExpression}' is shown when a script names none)"
        };

        string problem = FindProblem();
        AddButton.IsEnabled = problem is null;
        ResultText.Text = problem ?? $"Saved as {Path.GetRelativePath(_novel.GameDirectory, GetPath())}";
    }

    private string FindProblem()
    {
        if (!Dialogs.IsName(ImageName))
            return "The name can only have letters, digits and _.";

        if (Layer == CharacterLayer.Item && ImageName == CharacterImages.NoItem)
            return $"An item can't be called '{CharacterImages.NoItem}': '#holding {CharacterImages.NoItem}' takes the item away.";

        if (!IsNewCharacter)
            return FindLayerProblem();

        if (!Dialogs.IsName(IdBox.Text))
            return "The character's name in scripts can only have letters, digits and _.";

        if (CharacterBox.Items.Contains(IdBox.Text))
            return $"The character '{IdBox.Text}' already exists.";

        if (string.IsNullOrWhiteSpace(DisplayNameBox.Text) || DisplayNameBox.Text.Contains('"'))
            return "The character needs a name on screen, without quotes in it.";

        return string.IsNullOrEmpty(ColorBox.Text) || HexColor.IsMatch(ColorBox.Text)
            ? null
            : "The color should look like #4a7fb5, or be left empty for white.";
    }

    private string FindLayerProblem()
    {
        if (Layer == CharacterLayer.Whole || _library.FindLayerSize(Character, GetPath()) is not { } size || size == _bitmap.PixelSize)
            return null;

        return $"Every layer of a character needs the same size; the others are {size.Width} x {size.Height}.";
    }

    private string GetPath() => _library.GetPath(Kind, Character, ImageName, Layer);

    private async System.Threading.Tasks.Task Add()
    {
        string path = GetPath();

        if (File.Exists(path) && !await Dialogs.Confirm(this, $"'{Path.GetFileName(path)}' already exists there. Replace it?", "Replace"))
            return;

        try
        {
            ImageLibrary.Import(_content, path);

            if (IsNewCharacter)
                AddCharacter();

            Close();
        }
        catch (Exception exception) when (exception is GameFileException or IOException or UnauthorizedAccessException)
        {
            await Dialogs.Tell(this, exception.Message);
        }
    }

    private void AddCharacter()
    {
        NovelFile file = _novel.CharactersFile;
        string newLine = file.Text.Contains("\r\n") ? "\r\n" : "\n";
        string color = string.IsNullOrEmpty(ColorBox.Text) ? "" : $"    color {ColorBox.Text}\n";
        string separator = file.Text.Trim().Length == 0 ? "" : "\n";
        string block = $"{separator}{IdBox.Text} {{\n    name \"{DisplayNameBox.Text.Trim()}\"\n{color}}}\n";

        if (file.Text.Length > 0 && !file.Text.EndsWith('\n'))
            block = "\n" + block;

        file.Document.Insert(file.Document.TextLength, block.Replace("\n", newLine));
        file.Save();
    }
}
