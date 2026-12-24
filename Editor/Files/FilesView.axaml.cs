using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;

namespace Diorama.Editor;

using Button = Avalonia.Controls.Button;

public sealed partial class FilesView : UserControl
{
    private const double LargestFileShare = 0.6;

    private static readonly (string Title, string FileName)[] SettingsPages =
    {
        ("Characters", NovelFolder.CharactersFileName),
        ("Look", InterfaceLook.FileName),
        ("Gallery", GalleryConfig.FileName),
        ("Aliases", NovelFolder.AliasesFileName),
        ("Settings", NovelFolder.ConfigFileName)
    };

    private readonly ListBox[] _lists;

    private NovelFolder _novel;
    private bool _isUpdating;

    public event Action<string> FileChosen;
    public event Action<LabelItem> LabelChosen;
    public event Action<SearchResult, bool> ResultChosen;
    public event Action SearchClosed;
    public event Action NewScriptRequested;
    public event Action NewPluginRequested;
    public event Action RenameRequested;
    public event Action DeleteRequested;
    public event Action VsCodeRequested;

    public FilesView()
    {
        InitializeComponent();

        _lists = new[] { ScriptList, SettingsList, PluginList };

        foreach (ListBox list in _lists)
            list.SelectionChanged += (_, _) => OnFileSelected(list);

        ScriptList.ContextMenu = CreateFileMenu();
        PluginList.ContextMenu = CreateFileMenu(CreateMenuItem("Open in VS Code", () => VsCodeRequested?.Invoke()));
        PluginList.ContextMenu.Opening += (_, _) => UpdatePluginMenu();
        NewScriptButton.Click += (_, _) => NewScriptRequested?.Invoke();
        NewPluginButton.Click += (_, _) => NewPluginRequested?.Invoke();
        LabelList.SelectionChanged += (_, _) => ChooseLabel();
        LabelList.Tapped += (_, _) => ChooseLabel();
        SizeChanged += (_, _) => FitFiles();

        SearchBox.TextChanged += (_, _) => ShowResults();
        SearchBox.KeyDown += OnSearchKeyDown;
        ResultList.SelectionChanged += (_, _) => ChooseResult(isClick: ResultList.IsKeyboardFocusWithin);
        ResultList.Tapped += (_, _) => ChooseResult(isClick: true);
    }

    public void StartSearch(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
            SearchBox.Text = text;

        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    public void CloseSearch() => SearchBox.Text = "";

    public void ShowFiles(NovelFolder novel, NovelFile current)
    {
        _novel = novel;
        ILookup<string, NovelFile> files = novel.Files.ToLookup(file => file.Name);

        _isUpdating = true;
        Fill(ScriptList, novel.Files.Where(file => file.IsScript).Select(CreateItem), current);
        Fill(SettingsList, SettingsPages.Select(page => new FileItem(page.Title, page.FileName, files[page.FileName].Any(file => file.IsModified))), current);
        Fill(PluginList, CreatePluginItems(), current);
        NoPluginsText.IsVisible = PluginList.ItemCount == 0;
        PluginList.IsVisible = PluginList.ItemCount > 0;
        _isUpdating = false;
        ShowResults();
    }

    public void ShowLabels(NovelFile file, IReadOnlyList<LabelItem> labels, LabelItem current)
    {
        _isUpdating = true;
        LabelPanel.IsVisible = file is { IsScript: true };
        LabelHeading.Text = $"Labels in {file?.Name}";

        if (LabelList.ItemsSource is not IEnumerable<LabelItem> shown || !shown.SequenceEqual(labels))
            LabelList.ItemsSource = labels;

        LabelList.SelectedItem = current;
        _isUpdating = false;

        if (current is not null)
            LabelList.ScrollIntoView(current);

        FitFiles();
    }

    private void ShowResults()
    {
        string text = SearchBox.Text ?? "";
        bool isSearching = _novel is not null && !string.IsNullOrWhiteSpace(text);
        ResultPanel.IsVisible = isSearching;
        Rows.IsVisible = !isSearching;

        SearchResult[] results = isSearching ? ScriptSearch.Find(_novel, text).ToArray() : Array.Empty<SearchResult>();
        ResultHeading.Text = results.Length switch
        {
            0 => "Nothing found",
            1 => "Found in 1 line",
            _ => $"Found in {results.Length} lines"
        };

        if (ResultList.ItemsSource is IEnumerable<SearchResult> shown && shown.SequenceEqual(results))
            return;

        _isUpdating = true;
        int selected = ResultList.SelectedIndex;
        ResultList.ItemsSource = results;
        ResultList.SelectedIndex = SearchBox.IsFocused ? -1 : Math.Min(selected, results.Length - 1);
        _isUpdating = false;
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        int step = e.Key switch
        {
            Key.Enter => e.KeyModifiers == KeyModifiers.Shift ? -1 : 1,
            Key.Down => 1,
            Key.Up => -1,
            _ => 0
        };

        if (e.Key == Key.Escape)
        {
            CloseSearch();
            SearchClosed?.Invoke();
        }
        else if (step == 0)
        {
            return;
        }
        else if (ResultList.ItemCount > 0)
        {
            int first = ResultList.SelectedIndex < 0 && step < 0 ? 0 : ResultList.SelectedIndex;
            ResultList.SelectedIndex = (first + step + ResultList.ItemCount) % ResultList.ItemCount;
            ResultList.ScrollIntoView(ResultList.SelectedIndex);
        }

        e.Handled = true;
    }

    private void ChooseResult(bool isClick)
    {
        if (!_isUpdating && ResultList.SelectedItem is SearchResult result)
            ResultChosen?.Invoke(result, isClick);
    }

    private static FileItem CreateItem(NovelFile file) => new(file.Name, file.Name, file.IsModified);

    private IEnumerable<FileItem> CreatePluginItems()
    {
        PluginContentFile[] known = _novel.PluginCatalog.Files.OrderBy(file => file.HasRecords).ThenBy(file => file.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        string[] plugins = _novel.Files.Where(file => file.IsPlugin).Select(file => file.Name).ToArray();
        HashSet<string> modified = _novel.Files.Where(file => file.IsModified).Select(file => file.Name).ToHashSet();

        foreach (string plugin in plugins)
        {
            yield return new FileItem(plugin, plugin, modified.Contains(plugin));

            foreach (PluginContentFile file in known.Where(file => _novel.Plugins.FindFile(file.PluginType) == plugin))
                yield return new FileItem($"\u2003{ContentForm.GetPageName(file)}", file.Path, modified.Contains(file.Path));
        }

        foreach (PluginContentFile file in known.Where(file => !plugins.Contains(_novel.Plugins.FindFile(file.PluginType))))
            yield return new FileItem($"{file.PluginId}: {ContentForm.GetPageName(file)}", file.Path, modified.Contains(file.Path));

        foreach (NovelFile file in _novel.Files.Where(file => file.IsPluginContent && known.All(other => other.Path != file.Name)))
            yield return new FileItem(file.Name["plugins/".Length..], file.Name, file.IsModified);
    }

    private void UpdatePluginMenu()
    {
        string name = (PluginList.SelectedItem as FileItem)?.FileName;
        MenuItem[] items = PluginList.ContextMenu.ItemsSource.Cast<MenuItem>().ToArray();
        items[0].IsEnabled = name?.EndsWith(".cs") == true;
        items[1].IsEnabled = items[0].IsEnabled;
        items[2].IsEnabled = _novel.Files.Any(file => file.Name == name && !file.IsDraft);
    }

    private static void Fill(ListBox list, IEnumerable<FileItem> items, NovelFile current)
    {
        FileItem[] files = items.ToArray();

        if (list.ItemsSource is not IEnumerable<FileItem> shown || !shown.SequenceEqual(files))
            list.ItemsSource = files;

        list.SelectedItem = files.FirstOrDefault(item => item.FileName == current?.Name);
    }

    private ContextMenu CreateFileMenu(params MenuItem[] firstItems)
    {
        MenuItem rename = CreateMenuItem("Rename...", () => RenameRequested?.Invoke());
        MenuItem delete = CreateMenuItem("Delete...", () => DeleteRequested?.Invoke());
        return new ContextMenu { ItemsSource = firstItems.Append(rename).Append(delete).ToArray() };
    }

    private static MenuItem CreateMenuItem(string text, Action action)
    {
        var item = new MenuItem { Header = text };
        item.Click += (_, _) => action();
        return item;
    }

    private void FitFiles()
    {
        FileScroll.MaxHeight = LabelPanel.IsVisible ? Bounds.Height * LargestFileShare : double.PositiveInfinity;
    }

    private void OnFileSelected(ListBox list)
    {
        if (!_isUpdating && list.SelectedItem is FileItem item)
            FileChosen?.Invoke(item.FileName);
    }

    private void ChooseLabel()
    {
        if (!_isUpdating && LabelList.SelectedItem is LabelItem label)
            LabelChosen?.Invoke(label);
    }
}
