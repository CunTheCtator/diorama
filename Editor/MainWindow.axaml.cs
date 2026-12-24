using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Diorama.ReleaseBuilder;

namespace Diorama.Editor;

public sealed partial class MainWindow : Window
{
    private readonly EditorSettings _settings = EditorSettings.Load();

    private IReadOnlyDictionary<string, object> _chosenValues = new Dictionary<string, object>();
    private NovelFolder _novel;
    private FileActions _fileActions;
    private string _message;
    private bool _isClosingConfirmed;
    private bool _isBusy;

    public MainWindow()
    {
        InitializeComponent();

        NewButton.Click += async (_, _) => await CreateNovel();
        NewItem.Click += async (_, _) => await CreateNovel();
        OpenButton.Click += async (_, _) => await ChooseNovel();
        OpenItem.Click += async (_, _) => await ChooseNovel();
        ReleaseItem.Click += async (_, _) => await Release();
        LivePreviewItem.Click += (_, _) => SetLivePreview(!Preview.IsLive);
        Preview.TurnOnRequested += () => SetLivePreview(true);
        CheckButton.Click += async (_, _) => await CheckEverything();
        RunButton.Click += async (_, _) => await Play(prepared => prepared.Play());
        RunLabelButton.Click += async (_, _) => await PlayFromLabel();
        ValuesButton.Click += async (_, _) => await ChooseValues();
        Files.FileChosen += name => Script.Show(_novel.OpenSettings(name));
        Files.LabelChosen += label => Script.GoTo(label.Line);
        Files.ResultChosen += Script.Select;
        Files.SearchClosed += Script.FocusText;
        Files.NewScriptRequested += async () => ShowCreated(await _fileActions.CreateScript());
        Files.NewPluginRequested += async () => ShowCreated(await _fileActions.CreatePlugin());
        Files.RenameRequested += async () => await ChangeFile(_fileActions.Rename);
        Files.DeleteRequested += async () => await ChangeFile(_fileActions.Delete);
        Files.VsCodeRequested += async () => await OpenInVsCode();
        Script.VsCodeRequested += async () => await OpenInVsCode();
        Script.FileShown += RefreshFiles;
        Script.TextChanged += OnTextChanged;
        Script.CaretMoved += OnCaretMoved;
        Script.Checked += OnChecked;
        Script.FormChanged += OnFormChanged;
        Script.FilesChanged += RefreshAssets;
        Script.SaveAll = SaveAll;
        Assets.InsertRequested += Script.InsertLine;
        Assets.ImageChosen += Preview.Show;
        Assets.FilesChanged += OnAssetsChanged;
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        Activated += (_, _) => LoadOutsideChanges();
        Closing += OnClosing;
        Closed += (_, _) => Preview.Close();

        Preview.IsLive = _settings.HasLivePreview;
        LivePreviewItem.IsChecked = Preview.IsLive;
        UpdateButtons();
    }

    public void OpenNovel(string path) => Show(() => NovelFolder.Open(path));

    private void Show(Func<NovelFolder> open)
    {
        try
        {
            NovelFolder novel = open();
            _novel = novel;
            _fileActions = new FileActions(this, novel);
            _message = null;
            _chosenValues = new Dictionary<string, object>();
            Files.CloseSearch();
            Preview.Open(novel);
            Assets.Open(novel);
            Script.Open(novel);
            _settings.LastNovel = novel.ProjectDirectory;
            _settings.Save();
        }
        catch (Exception exception) when (exception is GameFileException or IOException or UnauthorizedAccessException)
        {
            _message = exception.Message;
        }

        UpdateButtons();
    }

    public async Task<bool> SaveAll()
    {
        if (_novel is null)
            return true;

        foreach (NovelFile file in _novel.Files.Where(file => file.IsModified).ToArray())
        {
            try
            {
                if (file.IsChangedOnDisk &&
                    !await Dialogs.Confirm(this, $"'{file.Name}' was also changed by another program. Replace that version with yours?", "Replace"))
                {
                    return false;
                }

                file.Save();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                await Dialogs.Tell(this, $"'{file.Name}' can't be saved: {exception.Message}");
                return false;
            }
        }

        _message = null;
        RefreshFiles();
        return true;
    }

    private void SetLivePreview(bool isLive)
    {
        Preview.IsLive = isLive;
        LivePreviewItem.IsChecked = isLive;
        _settings.HasLivePreview = isLive;
        _settings.Save();
    }

    private async Task CreateNovel()
    {
        if (await ChooseFolder("Choose an empty folder for the new novel; its name becomes the title") is string path)
            Show(() => NovelFolder.Create(path));
    }

    private async Task ChooseNovel()
    {
        if (await ChooseFolder("Choose the novel's folder") is string path)
            OpenNovel(path);
    }

    private async Task<string> ChooseFolder(string title)
    {
        if (!await CanLeaveNovel())
            return null;

        IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title
        });

        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    private async Task CheckEverything()
    {
        bool isInOrder = await RunNovel("Checking...", () =>
        {
            using PreparedNovel prepared = PreparedNovel.Prepare(Novel.Load(_novel.ProjectDirectory));
            prepared.Check();
        });

        if (!isInOrder)
            return;

        ShowMessage("Everything is in order");
        Script.ShowProblems(Array.Empty<Problem>(), "Everything is in order, including all images and sounds");
    }

    private Task PlayFromLabel()
    {
        string label = Script.CurrentLabel.Name;
        Dictionary<string, object> values = FindStartingValues()
            .Where(variable => HasChosenValue(variable) && !_chosenValues[variable.Name].Equals(variable.Value))
            .ToDictionary(variable => variable.Name, variable => _chosenValues[variable.Name]);

        return Play(prepared => prepared.Play(label, values));
    }

    private async Task ChooseValues()
    {
        IReadOnlyList<StartingValue> variables = FindStartingValues();
        Dictionary<string, object> values = variables.Where(HasChosenValue).ToDictionary(variable => variable.Name, variable => _chosenValues[variable.Name]);
        var window = new StartValuesWindow(Script.CurrentLabel.Name, variables, values);

        if (await window.ShowDialog<Dictionary<string, object>>(this) is not Dictionary<string, object> chosen)
            return;

        _chosenValues = chosen;
        UpdateLabelButton();
        await PlayFromLabel();
    }

    private bool HasChosenValue(StartingValue variable)
    {
        return _chosenValues.TryGetValue(variable.Name, out object value) && value.GetType() == variable.Value.GetType();
    }

    private IReadOnlyList<StartingValue> FindStartingValues()
    {
        IReadOnlyDictionary<string, object> savedGlobals = ReadSavedGlobals();

        return Script.LatestCheck.StartingValues
            .Select(variable => variable.IsGlobal ? variable with { Value = savedGlobals.GetValueOrDefault(variable.Name) ?? variable.Value } : variable)
            .ToArray();
    }

    private IReadOnlyDictionary<string, object> ReadSavedGlobals()
    {
        try
        {
            return SaveStore.ForGame(_novel.Title).ReadGlobals();
        }
        catch (SaveException)
        {
            return new Dictionary<string, object>();
        }
    }

    private async Task Play(Func<PreparedNovel, CommandResult> play)
    {
        CommandResult result = null;
        Assets.StopPreview();
        Script.ShownForm?.StopSound();
        bool hasPlayed = await RunNovel("Playing...", () =>
        {
            using PreparedNovel prepared = PreparedNovel.Prepare(Novel.Load(_novel.ProjectDirectory));
            result = play(prepared);
        });

        if (!hasPlayed)
            return;

        ShowMessage(null);

        if (result.ExitCode != 0)
            await Dialogs.Tell(this, $"The novel stopped with a problem.\n\n{result.Output}");
    }

    private async Task Release()
    {
        if (await new ReleaseWindow().ShowDialog<ReleaseChoice>(this) is not ReleaseChoice choice)
            return;

        Novel novel = null;
        bool isReleased = await RunNovel("Releasing...", () =>
        {
            novel = Novel.Load(_novel.ProjectDirectory);
            NovelRelease.Build(novel, choice.Platforms, choice.HasInstaller, _ => { }, ShowNotes);
        });

        if (!isReleased)
            return;

        ShowMessage("Released");
        await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(NovelRelease.GetDirectory(novel)));
    }

    private void ShowNotes(ReleaseNotes notes) => Dispatcher.UIThread.Post(async () =>
    {
        if (await new ReleaseNotesWindow(_novel.GameDirectory, notes).ShowDialog<bool>(this))
            Script.Show(_novel.OpenGallery());
    });

    private async Task<bool> RunNovel(string status, Action action)
    {
        if (!await CanRunPlugins())
            return false;

        Exception problem = null;
        bool hasRun = await RunBusy(status, () =>
        {
            try
            {
                action();
            }
            catch (Exception exception) when (exception is ReleaseException or GameFileException or IOException or UnauthorizedAccessException)
            {
                problem = exception;
            }
        });

        if (problem is null)
            return hasRun;

        IReadOnlyList<string> messages = (problem as NovelProblemException)?.Problems ?? new[] { problem.Message };
        ShowMessage("Problems found");
        Script.ShowProblems(messages.Select(Problem.Parse).Concat(ProblemFinder.Find(_novel).Problems).ToArray(), "");
        Script.ShowProblemList(true);
        return false;
    }

    private async Task<bool> CanRunPlugins()
    {
        if (!_novel.HasPlugins || _settings.TrustedNovels.Contains(_novel.ProjectDirectory))
            return true;

        if (!await Dialogs.Confirm(
            this,
            "This novel has plugins. A plugin is a program that can do anything on your computer, so only continue if you trust whoever made it.",
            "I trust it"))
        {
            return false;
        }

        _settings.TrustedNovels.Add(_novel.ProjectDirectory);
        _settings.Save();
        return true;
    }

    private async Task<bool> RunBusy(string status, Action action)
    {
        if (_isBusy || !await SaveAll())
            return false;

        _isBusy = true;
        ShowMessage(status);

        try
        {
            await Task.Run(action);
            return true;
        }
        finally
        {
            _isBusy = false;
            ShowMessage(null);
        }
    }

    private void LoadOutsideChanges()
    {
        if (_novel is null || _isBusy)
            return;

        try
        {
            bool hasChanges = _novel.FindNewFiles();
            bool hasNewAssets = _novel.FindNewAssets();

            foreach (NovelFile file in _novel.Files.Where(file => !file.IsModified && file.IsChangedOnDisk))
            {
                file.Reload();
                hasChanges = true;
            }

            Assets.Refresh();
            Preview.Refresh();
            Script.RefreshForm();

            if (hasChanges)
            {
                Script.ShowCurrentVersion();
                RefreshFiles();
            }

            if (hasChanges || hasNewAssets)
                Script.CheckNow();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowMessage(exception.Message);
        }
    }

    private void ShowCreated(NovelFile file)
    {
        if (file is null)
            return;

        Script.Show(file);
        Script.CheckNow();
    }

    private async Task OpenInVsCode()
    {
        if (await SaveAll())
            await _fileActions.OpenInVsCode(Script.CurrentFile, Script.CurrentLine);
    }

    private async Task ChangeFile(Func<NovelFile, Task> change)
    {
        await change(Script.CurrentFile);
        Script.ShowCurrentVersion();
        RefreshFiles();
        Script.CheckNow();
    }

    private void OnTextChanged()
    {
        _message = null;
        RefreshFiles();
    }

    private void OnCaretMoved()
    {
        ShowLabels();

        if (Script.CurrentFile.IsScript)
        {
            Assets.ShowLine(Script.CurrentLine);
            Preview.ShowLine(Script.CurrentFile, Script.CurrentLine);
        }

        UpdateLabelButton();
    }

    private void OnChecked()
    {
        Files.ShowFiles(_novel, Script.CurrentFile);
        ShowLabels();
        UpdateLabelButton();
    }

    private void ShowLabels()
    {
        Files.ShowLabels(Script.CurrentFile, Script.Labels, Script.CurrentFile.IsScript ? Script.CurrentLabel : null);
    }

    private void OnAssetsChanged()
    {
        Preview.Refresh();
        Script.RefreshForm();
        RefreshFiles();
        Script.CheckNow();
    }

    private void RefreshAssets()
    {
        Assets.Refresh();
        OnAssetsChanged();
    }

    private void OnFormChanged()
    {
        Assets.IsVisible = Script.ShownForm is null;
        Preview.ShowSample(Script.ShownForm?.Sample);

        if (Script.ShownForm is not SettingsForm form)
            return;

        if (form.Image is null)
            Preview.HideImage();
        else if (form.Image.Path != Preview.ImagePath)
            Preview.Show(form.Image);
    }

    private void RefreshFiles()
    {
        Files.ShowFiles(_novel, Script.CurrentFile);
        Preview.RefreshTexts();
        UpdateButtons();
    }

    private void ShowMessage(string message)
    {
        _message = message;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool isOpen = _novel is not null;
        bool isReady = isOpen && !_isBusy;
        string title = _novel?.Title;

        Title = isOpen ? $"{title} - Diorama Editor" : "Diorama Editor";
        NovelText.Text = title ?? "No novel";
        StatusText.Text = _message ?? (!isOpen ? "" : _novel.Files.Any(file => file.IsModified) ? "Unsaved changes" : "Saved");
        Welcome.IsVisible = !isOpen;
        Workspace.IsVisible = isOpen;
        NovelButton.IsEnabled = !_isBusy;
        ReleaseItem.IsEnabled = isReady;
        CheckButton.IsEnabled = isReady;
        RunButton.IsEnabled = isReady;
        UpdateLabelButton();
    }

    private void UpdateLabelButton()
    {
        string label = Script.CurrentLabel?.Name;
        RunLabelButton.IsEnabled = _novel is not null && !_isBusy && label is not null;
        ValuesButton.IsVisible = Script.LatestCheck.StartingValues.Count > 0;
        ValuesButton.IsEnabled = RunLabelButton.IsEnabled;
        ValuesButton.Content = _chosenValues.Count > 0 ? $"Values ({_chosenValues.Count})..." : "Values...";
        RunLabelButton.Content = label is null ? "Play from label" : $"Play from {label.Replace("_", "__")}";
    }

    private async void OnKeyDown(object sender, KeyEventArgs e)
    {
        if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0)
            return;

        if (e.Key == Key.S)
        {
            e.Handled = true;
            await SaveAll();
        }
        else if (e.Key == Key.Enter && RunLabelButton.IsEnabled)
        {
            e.Handled = true;
            await PlayFromLabel();
        }
        else if (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Shift) && Workspace.IsVisible)
        {
            e.Handled = true;
            Files.StartSearch(Script.SelectedText);
        }
    }

    private async void OnClosing(object sender, WindowClosingEventArgs e)
    {
        if (_isClosingConfirmed || _novel is null || !_novel.Files.Any(file => file.IsModified))
            return;

        e.Cancel = true;

        if (await CanLeaveNovel())
        {
            _isClosingConfirmed = true;
            Close();
        }
    }

    private async Task<bool> CanLeaveNovel()
    {
        if (_novel is null || !_novel.Files.Any(file => file.IsModified))
            return true;

        return await Dialogs.Ask(this, "Save your changes first?", "Cancel", "Don't save", "Save") switch
        {
            "Save" => await SaveAll(),
            "Don't save" => true,
            _ => false
        };
    }
}
