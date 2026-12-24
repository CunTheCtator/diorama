using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public class DioramaEngine : Game, INovelContent
{
    public static readonly Point StageSize = new(1920, 1080);

    private static readonly Point SmallWindowSize = new(320, 180);
    private const int MaxPreviewTextures = 40;

    private readonly GraphicsDeviceManager _graphics;
    private readonly InputReader _inputReader = new();
    private readonly List<Screen> _screens = new();
    private readonly List<GameFonts> _outdatedFonts = new();
    private readonly bool _isChecking = LaunchOptions.Has(LaunchOptions.Check);
    private readonly bool _isPreviewing = LaunchOptions.Has(LaunchOptions.Preview);
    private readonly PreviewScripts _previewScripts = new();

    private IReadOnlyDictionary<string, object> _temporaryGlobals;
    private SpriteBatch _spriteBatch;
    private VirtualScreen _virtualScreen;
    private Transition _transition;
    private Story _story;
    private Notice _notice;
    private ErrorScreen _errorScreen;
    private PlayerSettings _savedSettings;
    private string _autosaveName;
    private FolderWatcher _watcher;
    private ReplayPoint _replayPoint;
    private bool _hasLoadedPluginGlobals;
    private bool _canKeepPluginGlobals;
    private bool _hasShownTitle;
    private bool _hasLoadedPreview;
    private string _sampleBackground;
    private PluginException _screenFailure;

    public GameFiles Files { get; private set; }
    public GameConfig Config { get; private set; }
    public InterfaceLook Look { get; private set; }
    public IReadOnlyDictionary<string, CharacterProfile> Characters { get; private set; }
    public RenamedCharacters RenamedCharacters { get; private set; }
    public CommandRegistry Commands { get; } = new();
    public VariableStore Variables { get; }
    public AliasTable Aliases { get; } = new();
    public LayerTable Outfits { get; } = new();
    public LayerTable HeldItems { get; } = new();
    public CharacterImages CharacterImages { get; }
    public TextureLibrary Textures { get; private set; }
    public Texture2D Logo { get; private set; }
    public AudioPlayer Audio { get; private set; }
    public GameFonts Fonts { get; private set; }
    public SaveStore Saves { get; private set; }
    public GalleryConfig GalleryConfig { get; private set; }
    public Gallery Gallery { get; private set; }
    public GalleryProgress GalleryProgress { get; private set; } = new();
    public SeenLines SeenLines { get; private set; } = new();
    public PlayerSettings Settings { get; private set; }
    public SaveSlot LatestSave { get; private set; }
    public IReadOnlyList<PluginSetting> PluginSettings => PluginHost.Settings.ToArray();
    public IReadOnlyList<SceneSnapshot> TextLog => _story.Backlog;
    public IReadOnlyList<Plugin> Plugins => PluginHost.Plugins;
    public Scene CurrentScene => _story.CurrentScene;
    public bool CanSave => _story.CanSave;
    public bool IsSkipping => _story.IsSkipping;
    public bool CanReload => _watcher is not null && !_isPreviewing;

    internal PluginHost PluginHost { get; }
    internal ScriptPlace RunningPlace => _story?.RunningPlace;

    private bool IsPlaying => !_isChecking && !_isPreviewing;

    static DioramaEngine()
    {
        NativeLibraries.Load();
    }

    public DioramaEngine(params Plugin[] plugins)
    {
        DisplayMode display = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;

        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = IsPlaying ? display.Width : SmallWindowSize.X,
            PreferredBackBufferHeight = IsPlaying ? display.Height : SmallWindowSize.Y,
            HardwareModeSwitch = false,
            SynchronizeWithVerticalRetrace = !_isPreviewing,
            IsFullScreen = IsPlaying
        };

        Window.AllowUserResizing = true;
        Window.ClientSizeChanged += OnWindowResized;

        IsMouseVisible = true;

        Variables = new VariableStore { Functions = Commands.Functions };
        CharacterImages = new CharacterImages(this);
        BuiltInCommands.Register(Commands, this, this);
        Variables.GlobalsChanged += KeepGlobals;

        PluginHost = new PluginHost(this);

        foreach (Plugin plugin in plugins)
            PluginHost.Add(plugin);
    }

    public void ChangeScene(Scene scene, float seconds = 0f, TransitionMask mask = null)
    {
        _story.ChangeScene(scene, seconds, mask);
    }

    public TransitionMask CreateMask(Texture2D image) => TransitionMask.FromImage(_spriteBatch, image);

    public Expression LoadExpression(CharacterProfile character, string expression)
    {
        string path = CharacterImages.FindPath(character, expression, Outfits.Find(character.Id), HeldItems.Find(character.Id));
        return new Expression(expression, Textures.Get(path));
    }

    public void CheckImage(string path) => Textures.Check(path);

    public void CheckSound(string path) => Audio.Check(path);

    public string FindBackground(string name) => BackgroundImages.Find(Files, Aliases, name);

    public void UnlockImage(string path)
    {
        if (!_isPreviewing && GalleryProgress.Images.Add(Gallery.GetFile(path)))
            ShowSaveProblems(() => Saves.WriteGallery(GalleryProgress));
    }

    public void UnlockEnding(string name)
    {
        if (GalleryProgress.Endings.Add(name))
            ShowSaveProblems(() => Saves.WriteGallery(GalleryProgress));
    }

    public void SetNovelMode(bool isNovel) => _story.SetNovelMode(isNovel);

    public void ClearText() => _story.ClearText();

    public void PushScreen(Screen screen)
    {
        if (_story.IsRunningScript)
            _story.PauseScript();

        PluginHost.Claim(screen);
        _screens.Add(screen);

        if (screen is PluginScreen pluginScreen)
            PluginHost.Open(pluginScreen);
    }

    public void OpenPauseMenu() => Open(BuiltInScreen.PauseMenu);

    public void OpenSaveScreen() => Open(BuiltInScreen.Save);

    public void OpenLoadScreen() => Open(BuiltInScreen.Load);

    public void OpenSettings() => Open(BuiltInScreen.Settings);

    public void OpenGallery() => Open(BuiltInScreen.Gallery);

    public void OpenTextLog()
    {
        if (TextLog.Count > 0 && !_story.IsPaused)
            Open(BuiltInScreen.TextLog);
    }

    public IReadOnlyList<(string Text, Action Click)> GetTitleButtons() => PluginHost.FindVisibleButtons<TitleButtonAttribute>();

    public IReadOnlyList<(string Text, Action Click)> GetPauseMenuButtons() => PluginHost.FindVisibleButtons<PauseMenuButtonAttribute>();

    public void ShowNotice(string text) => _notice.Show(text);

    public void StartNewGame()
    {
        ReplaceScreens();
        _story.Start();
    }

    public void ShowTitle()
    {
        SaveProgress();
        Autosave();
        _autosaveName = null;
        FindLatestSave();
        _hasShownTitle = true;

        Screen builtIn = PluginHost.HasReplacement(BuiltInScreen.Title) ? null : new TitleScreen(this);
        ReplaceScreens();
        _story.Stop();

        if (builtIn is null)
            Open(BuiltInScreen.Title);
        else
            _screens.Add(builtIn);

        if (_screens.LastOrDefault() is not (TitleScreen or PluginScreen { Replaced: BuiltInScreen.Title }))
            return;

        if (Config.TitleScreen.Music is string music)
            Audio.PlayMusic(SoundPaths.Find(Files, Aliases, SoundPaths.Music, music), Config.MusicFadeSeconds);
        else
            Audio.StopMusic(Config.MusicStopSeconds);
    }

    public IReadOnlyList<SaveSlot> GetSaves()
    {
        IReadOnlyList<SaveSlot> slots = Array.Empty<SaveSlot>();
        ShowSaveProblems(() => slots = Saves.GetSlots());
        return slots;
    }

    public void SaveNew() => ShowSaveProblems(() => WriteSave(Saves.GetNewName(), "Saved"));

    public void Save(string slotName) => ShowSaveProblems(() => WriteSave(slotName, "Saved"));

    public void Quicksave() => ShowSaveProblems(() => WriteSave(SaveSlot.Quicksave, "Quicksaved"));

    public void Quickload()
    {
        if (Saves.Exists(SaveSlot.Quicksave))
            LoadSave(SaveSlot.Quicksave);
        else
            ShowNotice("There is no quicksave yet");
    }

    public void Autosave() => ShowSaveProblems(() =>
    {
        KeepPluginGlobals();

        if (!CanSave)
            return;

        _autosaveName ??= Saves.GetNewAutosaveName();
        WriteSave(_autosaveName);
    });

    public void DeleteSave(string slotName) => ShowSaveProblems(() =>
    {
        Saves.Delete(slotName);
        FindLatestSave();
    });

    public void LoadSave(string slotName) => ShowSaveProblems(() =>
    {
        Action restore = _story.PrepareLoad(Saves.Read(slotName));

        if (SaveSlot.Autosaves.Contains(slotName))
            _autosaveName = slotName;

        ReplaceScreens();
        restore();
    });

    public void LookBack(int backlogIndex)
    {
        if (_story.IsPaused)
            return;

        foreach (Screen screen in _screens)
            screen.Finish();

        ShowSaveProblems(() => _story.LookBack(backlogIndex));
    }

    public void ChangeSettings(PlayerSettings settings)
    {
        bool changesDisplay = settings.IsFullScreen != _graphics.IsFullScreen;

        Settings = settings;
        Audio.MusicVolume = settings.MusicVolume;
        Audio.EffectVolume = settings.EffectVolume;
        Audio.VoiceVolume = settings.VoiceVolume;
        Commands.TextTags.MovesText = settings.MovesText;

        if (changesDisplay)
            ApplyDisplayMode();
    }

    public void SaveProgress() => ShowSaveProblems(() =>
    {
        KeepPluginGlobals();
        Saves.WriteSeenLines(SeenLines);
        Settings = Settings with { Plugins = PluginHost.CaptureSettings(Settings.Plugins) };

        if (Settings != _savedSettings)
        {
            Saves.WriteSettings(Settings);
            _savedSettings = Settings;
        }
    });

    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        if (_story is not null && _errorScreen is null && IsPlaying)
        {
            ShowErrors(() =>
            {
                SaveProgress();
                Autosave();
            });
        }

        base.OnExiting(sender, args);
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _virtualScreen = new VirtualScreen(GraphicsDevice, StageSize);
        _transition = new Transition(_spriteBatch, StageSize);

        if (_isChecking)
        {
            CheckGame();
            return;
        }

        if (_isPreviewing)
            return;

        ShowErrors(() =>
        {
            LoadGame();
            EnterGame();
        });
    }

    protected override void UnloadContent()
    {
        foreach (Screen screen in _screens)
            screen.Dispose();

        PluginHost.Dispose();

        _watcher?.Dispose();
        _errorScreen?.Dispose();
        _notice?.Dispose();
        _story?.Dispose();
        Fonts?.Dispose();

        foreach (GameFonts fonts in _outdatedFonts)
            fonts.Dispose();

        Audio?.Dispose();
        Textures?.Dispose();
        Files?.Dispose();
        _transition.Dispose();
        _virtualScreen.Dispose();
        _spriteBatch.Dispose();
    }

    protected override void Update(GameTime gameTime)
    {
        if (!IsPlaying)
            return;

        PlayerInput input = _inputReader.Read(_virtualScreen, IsActive);
        ReloadChanges();

        if (_errorScreen is null)
            ShowErrors(() => UpdateGame((float)gameTime.ElapsedGameTime.TotalSeconds, input));
        else if (input.IsPressed(Keys.Escape))
            Exit();

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (!IsPlaying)
            return;

        _virtualScreen.Begin();

        if (_errorScreen is null)
        {
            ShowErrors(() =>
            {
                DrawGame();
                _transition.Draw();
                _notice.Draw(_spriteBatch);
                PluginHost.Draw(Layer.AboveEverything, _spriteBatch);
            });
        }

        _errorScreen?.Draw(_spriteBatch);

        _virtualScreen.Present(_spriteBatch);

        base.Draw(gameTime);
    }

    internal void PauseScript() => _story.PauseScript();

    private void EnterGame()
    {
        if (Settings is null)
            LoadPlayerProgress();

        if (_replayPoint is not null)
            Replay(_replayPoint);
        else if (!_hasShownTitle && LaunchOptions.Has(LaunchOptions.Play) && LaunchOptions.GetValue(LaunchOptions.Label) is string label)
            StartAt(label, StartingValues.Read(LaunchOptions.GetValue(LaunchOptions.Values)));
        else
            ShowTitle();
    }

    private void StartAt(string label, IReadOnlyDictionary<string, object> values)
    {
        if (values.Keys.Any(Config.Globals.ContainsKey))
        {
            _temporaryGlobals = Variables.Globals.ToDictionary(global => global.Key, global => values.GetValueOrDefault(global.Key) ?? global.Value);
            LoadGlobalVariables();
        }

        _story.StartAt(label, values);
    }

    private void KeepGlobals()
    {
        if (_temporaryGlobals is not null)
            _temporaryGlobals = new Dictionary<string, object>(Variables.Globals);
        else if (!_isPreviewing)
            ShowSaveProblems(() => Saves.WriteGlobals(Variables.Globals));
    }

    private void ReloadChanges()
    {
        if (_watcher?.TakeChanges() is not { Count: > 0 } changedFiles)
            return;

        _replayPoint ??= _story?.CaptureReplay();
        _errorScreen?.Dispose();
        _errorScreen = null;

        foreach (string file in changedFiles)
        {
            Textures?.Forget(file);
            Audio?.Forget(file);
        }

        if (changedFiles.Contains(Config?.Font) || changedFiles.Contains(Config?.BoldFont))
            ForgetFonts();

        ShowErrors(() =>
        {
            CloseScreens();
            _transition.Stop();
            LoadGame();
            ShowNotice("Reloaded");
            EnterGame();
            _replayPoint = null;
        });
    }

    private void Replay(ReplayPoint point)
    {
        try
        {
            if (_story.TryReplay(point))
                return;

            CloseScreens();
            _story.ReturnTo(point);
        }
        catch (SaveException exception)
        {
            ShowTitle();
            ShowNotice(exception.Message);
        }
    }

    private void ForgetFonts()
    {
        if (Fonts is not null)
            _outdatedFonts.Add(Fonts);

        Fonts = null;
    }

    internal bool TakePreviewChanges()
    {
        string[] changedFiles = _watcher?.TakeChanges().Where(file => !EditedGameFiles.IsText(file)).ToArray() ?? Array.Empty<string>();

        foreach (string file in changedFiles)
            Textures?.Forget(file);

        if (changedFiles.Contains(Config?.Font) || changedFiles.Contains(Config?.BoldFont))
            ForgetFonts();

        _hasLoadedPreview &= changedFiles.Length == 0;
        return changedFiles.Length > 0;
    }

    internal void SetPreviewTexts(IReadOnlyDictionary<string, string> texts)
    {
        Files ??= new EditedGameFiles(GameFiles.Open());
        ((EditedGameFiles)Files).Texts = texts;
        _previewScripts.Read(texts);
        _hasLoadedPreview = false;
    }

    internal (PreviewPicture Picture, int Line, string Music, string Problem) DrawPreview(string fileName, int line)
    {
        IReadOnlyList<Label> labels = _previewScripts.GetLabels(fileName);
        PreparePreview();

        var player = new PreviewPlayer(this, _story);
        PreviewPath path = PreviewPath.Find(_story.Script, labels, Config.StartLabel, line);
        player.Show(path);

        return (CapturePreview(_story.Draw), path.Line, player.Music, player.Problem);
    }

    internal (PreviewPicture Picture, string Problem) DrawPreview(PreviewSample sample)
    {
        PreparePreview();

        if (sample.Kind is PreviewSampleKind.TitleScreen or PreviewSampleKind.Gallery or PreviewSampleKind.SettingsScreen)
            return (DrawScreenPreview(sample), null);

        _sampleBackground ??= ShownImageFinder.Find(_story.Script, Config.StartLabel, Files, Aliases.CopyGlobal()).FirstOrDefault(Files.Exists) ?? "";

        string problem = new PreviewSampleScene(this, _story).Show(sample, _sampleBackground);

        using Screen overlay = sample.Kind == PreviewSampleKind.PauseMenu ? new PauseMenu(this) : null;
        return (CapturePreview(() =>
        {
            _story.Draw();
            overlay?.Draw(_spriteBatch);
        }), problem);
    }

    private PreviewPicture DrawScreenPreview(PreviewSample sample)
    {
        LoadLogo();
        Settings = new PlayerSettings { TextSpeed = Config.TextSpeed };
        Gallery = Gallery.Create(GalleryConfig, _story.Script, Config.StartLabel, Files, Aliases);

        using Screen screen = sample.Kind switch
        {
            PreviewSampleKind.Gallery => CreateGalleryPreview(sample),
            PreviewSampleKind.SettingsScreen => new SettingsScreen(this),
            _ => new TitleScreen(this)
        };
        return CapturePreview(() => screen.Draw(_spriteBatch));
    }

    private GalleryScreen CreateGalleryPreview(PreviewSample sample)
    {
        GalleryProgress = GalleryProgress.ForPreview(Gallery, sample.ShowsEndings, sample.Page);
        var screen = new GalleryScreen(this);
        screen.Show(sample.ShowsEndings, sample.Page);
        return screen;
    }

    private PreviewPicture CapturePreview(Action draw)
    {
        PreviewPicture picture = Thumbnail.CapturePreview(_spriteBatch, StageSize, draw);
        GraphicsDevice.Present();
        return picture;
    }

    private void PreparePreview()
    {
        if (Textures?.Count > MaxPreviewTextures)
        {
            Textures.Dispose();
            Textures = null;
            _hasLoadedPreview = false;
        }

        if (!_hasLoadedPreview)
        {
            LoadSettings();
            UseScript(_previewScripts.CreateScript());
            _hasLoadedPreview = true;
            _sampleBackground = null;
        }

        LoadGlobalVariables();
    }

    private Script LoadGame()
    {
        Files ??= GameFiles.Open();
        LoadSettings();
        PluginHost.Load(checksFiles: false);
        LoadPluginGlobals();

        Script script = ScriptLoader.Load(Files, RenamedCharacters);
        IEnumerable<string> outsideVariables = PluginHost.VariableNames.Concat(Config.Globals.Keys);
        ScriptChecker.Check(script, Commands, Characters, outsideVariables, GalleryConfig.Endings.Select(ending => ending.Name));
        Gallery = Gallery.Create(GalleryConfig, script, Config.StartLabel, Files, Aliases);
        UseScript(script);
        return script;
    }

    private void UseScript(Script script)
    {
        var story = new Story(this, _spriteBatch, script);
        _story?.Dispose();
        _story = story;
    }

    private void LoadSettings()
    {
        if (!_isChecking)
            _watcher ??= Files.Watch();

        (string Font, string BoldFont)? oldFonts = Config is null ? null : (Config.Font, Config.BoldFont);
        Config = GameConfig.From(SettingsFile.Load(Files, "config.cdio"));
        Look = InterfaceLook.Load(Files);
        GalleryConfig = GalleryConfig.Load(Files);
        Characters = CharacterProfile.AllFrom(SettingsFile.Load(Files, "characters.cdio"));
        RenamedCharacters = new RenamedCharacters(Characters.Values);
        Window.Title = Config.Title;

        if (oldFonts != (Config.Font, Config.BoldFont))
            ForgetFonts();

        Textures ??= new TextureLibrary(GraphicsDevice, Files);
        Audio ??= new AudioPlayer(Files);
        Fonts ??= FontLoader.Load(Files, Config.Font, Config.BoldFont);
        Saves ??= SaveStore.ForGame(Config.Title);
        _notice ??= new Notice(this);

        Aliases.LoadGlobal(Files);
        LoadGlobalVariables();

        if (IsPlaying)
            LoadLogoAndIcon();
    }

    private void LoadPluginGlobals()
    {
        if (_hasLoadedPluginGlobals)
        {
            KeepPluginGlobals();
            PluginHost.LoadGlobals(PluginHost.Globals);
            return;
        }

        _hasLoadedPluginGlobals = true;
        ShowSaveProblems(() =>
        {
            PluginHost.LoadGlobals(Saves.ReadPluginGlobals());
            _canKeepPluginGlobals = true;
        });
    }

    private void KeepPluginGlobals() => ShowSaveProblems(() =>
    {
        if (PluginHost.TakeGlobalChanges() && _canKeepPluginGlobals && _temporaryGlobals is null)
            Saves.WritePluginGlobals(PluginHost.Globals);
    });

    private void CheckGame()
    {
        Files = GameFiles.Open();
        var source = new NovelSource(Files);
        IReadOnlyList<string> problems = FindProblems(source);

        if (problems.Count == 0)
        {
            foreach (string image in Gallery.Create(GalleryConfig, source.Script, Config.StartLabel, Files, Aliases).UnusedImages)
                Console.WriteLine(ReleaseChecker.UnusedImagePrefix + image);

            foreach (Label label in source.FindUnusedLabels())
                Console.WriteLine($"{ReleaseChecker.UnusedLabelPrefix}{label.Name} ({label.FileName}, line {label.Line})");
        }

        foreach (string problem in problems)
            Console.WriteLine(problem);

        Environment.ExitCode = problems.Count > 0 ? 1 : 0;
        Exit();
    }

    private IReadOnlyList<string> FindProblems(NovelSource source)
    {
        if (!source.HasAllSettings)
            return source.FindFileProblems();

        try
        {
            LoadSettings();
            PluginHost.Load(checksFiles: true);
        }
        catch (GameFileException exception)
        {
            return source.FindFileProblems().Append(exception.Message).ToArray();
        }

        return source.FindProblems(Commands, PluginHost.VariableNames, this);
    }

    private void LoadLogo() => Logo = Config.GetLogoPath(Aliases) is string path ? Textures.Get(path) : null;

    private void LoadLogoAndIcon()
    {
        LoadLogo();

        if (Config.GetIconPath(Aliases) is string iconPath)
            WindowIcon.Set(Window.Handle, Textures.Get(iconPath));
    }

    private void LoadPlayerProgress()
    {
        ShowSaveProblems(() => SeenLines = Saves.ReadSeenLines(_story.Script));
        ShowSaveProblems(() => GalleryProgress = Saves.ReadGallery().WithFiles(FindUnlockedFile));
        ShowSaveProblems(() => _savedSettings = Saves.ReadSettings());

        _savedSettings ??= new PlayerSettings { TextSpeed = Config.TextSpeed };
        ChangeSettings(_savedSettings);
        PluginHost.LoadSettings(_savedSettings.Plugins);
    }

    private string FindUnlockedFile(string image)
    {
        return image.Contains('/') || Files.Exists(image) ? image : Gallery.GetFile(FindBackground(image));
    }

    private void ApplyDisplayMode()
    {
        DisplayMode display = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        int windowWidth = display.Width * 2 / 3;

        _graphics.IsFullScreen = Settings.IsFullScreen;
        _graphics.PreferredBackBufferWidth = Settings.IsFullScreen ? display.Width : windowWidth;
        _graphics.PreferredBackBufferHeight = Settings.IsFullScreen ? display.Height : windowWidth * StageSize.Y / StageSize.X;
        _graphics.ApplyChanges();
    }

    private void LoadGlobalVariables()
    {
        IReadOnlyDictionary<string, object> savedValues =
            _temporaryGlobals ?? (IsPlaying ? Saves.ReadGlobals() : new Dictionary<string, object>());

        Variables.ClearGlobals();

        foreach ((string name, object startingValue) in Config.Globals)
            Variables.DeclareGlobal(name, savedValues.GetValueOrDefault(name) ?? startingValue);
    }

    private void ShowErrors(Action action)
    {
        try
        {
            action();
        }
        catch (PluginException exception) when (exception.Call.Replaced is not null)
        {
            _screenFailure ??= exception;
        }
        catch (GameFileException exception)
        {
            Console.Error.WriteLine(exception.Message);
            string hint = CanReload ? "Correct it and save the file to go on, or press Esc to close" : "Press Esc to close";
            _errorScreen = new ErrorScreen(StageSize, exception.Message, hint);
        }
    }

    private void ShowSaveProblems(Action action)
    {
        try
        {
            action();
        }
        catch (SaveException exception)
        {
            Console.Error.WriteLine(exception.Message);
            ShowNotice(exception.Message);
        }
    }

    private void UpdateGame(float deltaSeconds, PlayerInput input)
    {
        Audio.Update(deltaSeconds);
        _transition.Update(deltaSeconds);
        _notice.Update(deltaSeconds);
        Commands.TextTags.Update(deltaSeconds);

        ReplaceFailedScreen();
        PluginHost.RunPosted();
        PluginHost.StartFrame();

        Screen screen = _screens.LastOrDefault();

        if (input.IsPressed(Keys.Escape) && CanPause(screen))
        {
            OpenPauseMenu();
        }
        else
        {
            if (PluginHost.CanContinueTask(screen))
                input = _story.ContinueCommand(deltaSeconds, input, isOnTop: screen is null);

            if (screen == _screens.LastOrDefault() && screen?.IsFinished != true)
                UpdateTop(screen, deltaSeconds, input);
        }

        RemoveFinishedScreens();

        if (PluginHost.CanContinueTask(_screens.LastOrDefault()))
        {
            PluginHost.ContinueTask();
            RemoveFinishedScreens();
        }

        if (_screens.Count == 0 && _story.IsPaused && !PluginHost.IsBusy)
            _story.Advance();
    }

    private void UpdateTop(Screen screen, float deltaSeconds, PlayerInput input)
    {
        if (screen is not null)
            PluginHost.Run(screen, () => screen.Update(deltaSeconds, input));
        else if (input.IsPressed(Keys.F5))
            Quicksave();
        else if (input.IsPressed(Keys.F9))
            Quickload();
        else
            _story.Update(deltaSeconds, input);
    }

    private static bool CanPause(Screen screen)
    {
        return screen is null || screen.CanPause && screen is not PluginScreen { Replaced: not null };
    }

    private void RemoveFinishedScreens()
    {
        Screen[] finished = _screens.Where(screen => screen.IsFinished).ToArray();

        foreach (Screen screen in finished)
        {
            screen.Dispose();
            _screens.Remove(screen);
        }

        foreach (PluginScreen screen in finished.OfType<PluginScreen>())
        {
            if (screen.Replaced == BuiltInScreen.Settings)
                SaveProgress();
            else if (screen.Replaced == BuiltInScreen.Title && _screens.Count == 0)
                ShowTitleAgain(screen);
        }
    }

    private void ShowTitleAgain(PluginScreen closed)
    {
        _screens.Add(new TitleScreen(this));
        ShowNotice($"The plugin screen '{closed.GetType().Name}' closed itself. The built-in title screen opens instead.");
    }

    private void Open(BuiltInScreen kind)
    {
        PluginScreen replacement = null;

        try
        {
            replacement = PluginHost.CreateReplacement(kind);
            Push(replacement ?? CreateScreen(kind));

            if (replacement is not null)
                PluginHost.Open(replacement);
        }
        catch (PluginException exception) when (exception.Call.Replaced == kind)
        {
            Replace(exception, isMissing: replacement is null);
        }
    }

    private Screen CreateScreen(BuiltInScreen kind) => kind switch
    {
        BuiltInScreen.Title => new TitleScreen(this),
        BuiltInScreen.PauseMenu => new PauseMenu(this),
        BuiltInScreen.Save => new SaveScreen(this, isSaving: true),
        BuiltInScreen.Load => new SaveScreen(this, isSaving: false),
        BuiltInScreen.Settings => new SettingsScreen(this),
        BuiltInScreen.Gallery => new GalleryScreen(this),
        _ => new BacklogScreen(this, TextLog)
    };

    private void Push(Screen screen)
    {
        if (_story.IsRunningScript)
            _story.PauseScript();

        _screens.Add(screen);
    }

    private void ReplaceFailedScreen()
    {
        if (_screenFailure is not PluginException failure)
            return;

        _screenFailure = null;
        Replace(failure, isMissing: false);
    }

    private void Replace(PluginException failure, bool isMissing)
    {
        BuiltInScreen kind = failure.Call.Replaced.Value;
        int index = _screens.FindIndex(screen => IsReplacement(screen, kind));
        Console.Error.WriteLine(failure.Message);

        if (index < 0 && !isMissing)
        {
            ShowNotice(failure.Message);
            return;
        }

        if (index >= 0)
        {
            foreach (Screen screen in _screens.Skip(index))
                screen.Dispose();

            _screens.RemoveRange(index, _screens.Count - index);
        }

        Push(CreateScreen(kind));
        ShowNotice($"{failure.Message.TrimEnd('.')}. The built-in screen opens instead.");
    }

    private static bool IsReplacement(Screen screen, BuiltInScreen kind) => screen is PluginScreen { Replaced: BuiltInScreen replaced } && replaced == kind;

    private void ReplaceScreens()
    {
        _transition.Start(DrawGame, Config.FadeSeconds);
        CloseScreens();
    }

    private void CloseScreens()
    {
        foreach (Screen screen in _screens)
            screen.Dispose();

        _screens.Clear();
    }

    private void DrawGame()
    {
        int firstVisible = _screens.FindLastIndex(screen => !screen.IsOverlay);

        if (firstVisible < 0)
            _story.Draw();

        foreach (Screen screen in _screens.Skip(Math.Max(firstVisible, 0)))
            PluginHost.Draw(screen, _spriteBatch);
    }

    private void FindLatestSave()
    {
        LatestSave = GetSaves().Where(slot => slot.Summary is not null).MaxBy(slot => slot.SavedAt);
    }

    private void WriteSave(string slotName, string message)
    {
        WriteSave(slotName);
        SaveProgress();
        ShowNotice(message);
    }

    private void WriteSave(string slotName)
    {
        _story.ReturnToPresent();
        SaveData data = _story.CaptureSave();
        byte[] thumbnail = Thumbnail.Capture(_spriteBatch, StageSize, _story.Draw);

        Saves.Write(slotName, data, thumbnail);
    }

    private void OnWindowResized(object sender, EventArgs e)
    {
        int width = Window.ClientBounds.Width;
        int height = Window.ClientBounds.Height;

        if (width <= 0 || height <= 0)
            return;

        if (_graphics.PreferredBackBufferWidth == width &&
            _graphics.PreferredBackBufferHeight == height)
            return;

        _graphics.PreferredBackBufferWidth = width;
        _graphics.PreferredBackBufferHeight = height;
        _graphics.ApplyChanges();
    }
}
