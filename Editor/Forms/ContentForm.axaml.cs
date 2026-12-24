using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;

namespace Diorama.Editor;

public sealed partial class ContentForm : SettingsForm
{
    private readonly PluginValueRow[] _rows;

    private PluginContentFile _content;
    private string _record;
    private string _imageKey;

    public override string Title => $"{_content.PluginId}: {GetPageName(_content)}";

    public ContentForm()
    {
        InitializeComponent();
        _rows = Array.Empty<PluginValueRow>();
    }

    public ContentForm(PluginContentFile content) : this()
    {
        _content = content;
        _rows = content.Values.Select(CreateRow).ToArray();
        Rows.Children.AddRange(_rows);
        RecordPanel.IsVisible = content.HasRecords;
        NameRow.IsVisible = content.HasRecords;
        RecordList.ItemTemplate = new FuncDataTemplate<string>((name, _) => new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis });
        RecordList.ContextMenu = CreateMenu();
        RecordList.SelectionChanged += (_, _) => OnSelected();
        AddButton.Click += async (_, _) => await Add();
        RenameButton.Click += async (_, _) => await Rename();
    }

    public static string GetPageName(PluginContentFile content) => content.HasRecords ? NameText.ToTitle(content.Name) : "Settings";

    public bool TryUse(PluginContentFile content)
    {
        if (content.Shape != _content.Shape)
            return false;

        _content = content;
        Refresh();
        return true;
    }

    protected override void Check(SettingsFile settings)
    {
        if (_content.HasRecords)
            settings.Root.CheckKeys();
        else
            settings.CheckBlocks();
    }

    protected override void ShowSettings(SettingsFile settings)
    {
        string[] names = settings.Blocks.Keys.ToArray();

        if (!names.Contains(_record))
            _record = _content.HasRecords ? names.FirstOrDefault() : null;

        if (RecordList.ItemsSource is not IEnumerable<string> shown || !shown.SequenceEqual(names))
            RecordList.ItemsSource = names;

        bool hasFields = !_content.HasRecords || _record is not null;
        RecordList.SelectedItem = _record;
        EmptyText.IsVisible = !hasFields;
        Fields.IsVisible = hasFields;
        Fill(IdBox, _record ?? "");

        SettingsBlock block = _record is null ? settings.Root : settings.Blocks[_record];

        foreach ((PluginValueRow row, PluginValue value) in _rows.Zip(_content.Values))
            row.Show(value, hasFields ? block.GetText(value.Name, null) : null);

        ShowPicture();
    }

    private PluginValueRow CreateRow(PluginValue value)
    {
        var row = new PluginValueRow(value);

        if (row.TextBox is not null)
        {
            OnTyped(row.TextBox, row.ChangeText);
            row.TextBox.LostFocus += (_, _) => Refresh();
        }

        row.Changed += text => Change(value, text);
        row.AddImagesRequested += async () => await AddImages(value);
        return row;
    }

    private void Change(PluginValue value, string text)
    {
        if (value.Directory is not null)
            _imageKey = value.Name;

        Settings.Set(_record, value.Name, text, isQuoted: value.Kind == PluginValueKind.Text && text is not null ? true : null);
    }

    private void ShowPicture()
    {
        NovelImage[] pictures = _rows
            .OrderByDescending(row => row.Value.Name == _imageKey)
            .Select(row => FindPicture(row.Value, row.Text))
            .Where(picture => picture is not null)
            .ToArray();

        ShowImage(Fields.IsVisible ? pictures.FirstOrDefault() : null);
    }

    private NovelImage FindPicture(PluginValue value, string name)
    {
        if (value.Directory is null || string.IsNullOrEmpty(name))
            return null;

        string path = GetPicturePath(value, name);
        return System.IO.File.Exists(path) ? new NovelImage(path, ImageKind.Other) : null;
    }

    private string GetPicturePath(PluginValue value, string name)
    {
        return Path.GetFullPath(Path.Combine(Novel.GameDirectory, value.Directory, name + ".png"));
    }

    private void OnSelected()
    {
        if (IsRefreshing || RecordList.SelectedItem is not string name || name == _record)
            return;

        _record = name;
        Refresh();
    }

    private async Task Add()
    {
        string name = await Dialogs.AskForName(
            Owner,
            $"Name in scripts, for example {(_content.Name.StartsWith("item") ? "lantern" : "first")}:",
            "Add",
            findProblem: text => RecordRename.FindProblem(Settings.Parse().Blocks.Keys, text));

        if (name is null)
            return;

        _record = name;
        Settings.AddBlock(name, _content.Values
            .Where(value => !value.IsOptional)
            .Select(value => $"{value.Name} {FindFirstText(value, name)}")
            .ToArray());
        RecordList.ScrollIntoView(name);

        if (_rows.FirstOrDefault(row => row.TextBox is not null)?.TextBox is TextBox box)
        {
            box.Focus();
            box.SelectAll();
        }
    }

    private static string FindFirstText(PluginValue value, string name) => value.Kind switch
    {
        _ when value.IsList => "\"\"",
        PluginValueKind.Number => NumberText.Format(Math.Clamp(0, value.Minimum ?? 0, Math.Max(value.Minimum ?? 0, value.Maximum ?? 0))),
        PluginValueKind.Switch => "false",
        PluginValueKind.Choice => $"\"{value.Choices.FirstOrDefault()}\"",
        _ => $"\"{(value.Name == "name" ? NameText.ToTitle(name) : "")}\""
    };

    private Task Rename()
    {
        string name = _record;
        return Rename(name, () => new RecordRename(Novel, _content, name), newName => _record = newName);
    }

    private async Task Delete()
    {
        if (_record is not null && await Dialogs.Confirm(Owner, $"Delete '{_record}'?{DescribeUses()}", "Delete"))
            Settings.RemoveBlock(_record);
    }

    private string DescribeUses()
    {
        try
        {
            string[] uses = new RecordRename(Novel, _content, _record).Uses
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

    private async Task AddImages(PluginValue value)
    {
        string added = null;

        foreach ((string fileName, byte[] content) in await ImageImport.Choose(Owner))
        {
            string name = FileReader.SuggestName(fileName);
            string path = GetPicturePath(value, name);

            if (System.IO.File.Exists(path) && !await Dialogs.Confirm(Owner, $"There is already an image '{name}' in {value.Directory}. Replace it?", "Replace"))
                continue;

            try
            {
                ImageLibrary.Import(content, path);
                added ??= name;
            }
            catch (Exception)
            {
                await Dialogs.Tell(Owner, $"'{fileName}' can't be read as an image.");
            }
        }

        if (added is null)
            return;

        Change(value, added);
        ReportFilesChanged();
    }

    private ContextMenu CreateMenu()
    {
        var rename = new MenuItem { Header = "Rename..." };
        var delete = new MenuItem { Header = "Delete..." };
        rename.Click += async (_, _) => await Rename();
        delete.Click += async (_, _) => await Delete();
        return new ContextMenu { ItemsSource = new[] { rename, delete } };
    }
}
