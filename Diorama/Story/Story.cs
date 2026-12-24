using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class Story : IDisposable
{
    private const int MaxBacklogLength = 200;
    private const float SkipSecondsPerLine = 0.05f;
    private const float SkipSceneSpeed = 10f;
    private const float LookBackFadeSeconds = 0.25f;
    private const float AutoBaseSeconds = 1.2f;
    private const float AutoSecondsPerCharacter = 0.045f;
    private const float SecondsAfterVoice = 0.6f;
    private const float SettlingSeconds = 1000f;

    public static readonly IReadOnlyCollection<Keys> UsedKeys = new[]
    {
        Keys.A, Keys.Space, Keys.Escape, Keys.F5, Keys.F9, Keys.LeftControl, Keys.RightControl
    };

    private readonly DioramaEngine _engine;
    private readonly SpriteBatch _spriteBatch;
    private readonly Transition _transition;
    private readonly DialogueBox _dialogueBox;
    private readonly NovelPage _novelPage;
    private readonly ChoiceList _choiceList;
    private readonly QuickBar _quickBar;
    private readonly List<SceneSnapshot> _backlog = new();
    private readonly List<PickedChoice> _choices = new();
    private readonly Queue<PickedChoice> _replayedChoices = new();

    private Interpreter _interpreter;
    private SavedLine _shownLine;
    private Present _present;
    private int _lookBackIndex;
    private bool _isLineRead;
    private bool _isSkipOn;
    private bool _isAutoOn;
    private bool _needsAutosave;
    private string _autosavedLabel;
    private float _waitedSeconds;
    private Checkpoint _checkpoint;
    private Checkpoint _leftLine;
    private LineId? _lastPosition;
    private bool _hasStartingValues;
    private bool _isReturning;

    public Script Script { get; }
    public Scene CurrentScene { get; private set; } = new();
    public bool CanSave => _interpreter.Position is not null;
    public bool IsRunningScript => _interpreter.IsRunning;
    public bool IsPaused => _interpreter.IsPaused;
    public ScriptPlace RunningPlace => IsRunningScript ? _interpreter.Place : null;
    public IReadOnlyList<SceneSnapshot> Backlog => _backlog;
    public bool IsLookingBack => _present is not null;
    public bool IsSkipping { get; private set; }

    private TextPanel TextPanel => _novelPage.IsOpen ? _novelPage : _dialogueBox;

    private bool CanSkipLine => IsLookingBack || _isLineRead || _engine.Settings.SkipsUnread;

    public Story(DioramaEngine engine, SpriteBatch spriteBatch, Script script)
    {
        _engine = engine;
        _spriteBatch = spriteBatch;
        Script = script;
        _interpreter = CreateInterpreter();
        _transition = new Transition(spriteBatch, DioramaEngine.StageSize);
        _dialogueBox = new DialogueBox(engine);
        _novelPage = new NovelPage(engine);
        _choiceList = new ChoiceList(engine);
        _quickBar = new QuickBar(
            engine,
            _dialogueBox.Area,
            CreatePluginItems()
                .Prepend(new QuickBarItem("Return", () => ReturnToPresent(LookBackFadeSeconds), () => true, () => IsLookingBack))
                .Append(new QuickBarItem("Backlog", OpenBacklog, () => IsLookingBack))
                .Append(new QuickBarItem("Auto", ToggleAuto, () => _isAutoOn))
                .Append(new QuickBarItem("Skip", ToggleSkip, () => _isSkipOn || IsSkipping))
                .ToArray()
        );
    }

    public void Start()
    {
        Reset(CreateInterpreter());
        _engine.Audio.StopMusic(_engine.Config.MusicStopSeconds);
        Begin(_engine.Config.StartLabel);
    }

    public void StartAt(string label, IReadOnlyDictionary<string, object> values)
    {
        Reset(CreateInterpreter(label));
        StartingValues.Fill(Script, _engine.Variables);

        foreach ((string name, object value) in values)
            _engine.Variables.Set(name, value);

        _hasStartingValues = true;
        Begin(label);
    }

    public void Stop() => Reset(CreateInterpreter());

    public void ChangeScene(Scene scene, float seconds, TransitionMask mask = null)
    {
        _transition.Start(() => CurrentScene.Draw(_spriteBatch, DioramaEngine.StageSize), seconds, mask);
        CurrentScene = scene;
    }

    public void SetNovelMode(bool isNovel)
    {
        if (isNovel == _novelPage.IsOpen)
            return;

        ShowLine(null);

        if (isNovel)
            _novelPage.Open();
        else
            _novelPage.Close();
    }

    public void ClearText()
    {
        _novelPage.Clear();
        ShowLine(null);
    }

    public void PauseScript() => _interpreter.Pause();

    public void Advance()
    {
        _engine.Audio.StopVoice();
        Run(interpreter => interpreter.Advance());
    }

    public void Update(float deltaSeconds, PlayerInput input)
    {
        _dialogueBox.TextSpeed = _engine.Settings.TextSpeed;
        _novelPage.TextSpeed = _engine.Settings.TextSpeed;

        if (!IsPaused)
        {
            HandleInput(input);
            CountDown(deltaSeconds);
            ReadAutomatically(deltaSeconds, HoldsSkip(input));
        }

        float sceneSeconds = IsSkipping ? deltaSeconds * SkipSceneSpeed : deltaSeconds;
        CurrentScene.Update(sceneSeconds);
        _transition.Update(sceneSeconds);
        _dialogueBox.Update(deltaSeconds);
        _novelPage.Update(deltaSeconds);

        _engine.PluginHost.Update(deltaSeconds);

        if (_needsAutosave && CanSave && !TextPanel.IsRevealing && !IsLookingBack && !IsSkipping)
        {
            _needsAutosave = false;
            _engine.Autosave();
        }
    }

    public PlayerInput ContinueCommand(float deltaSeconds, PlayerInput input, bool isOnTop)
    {
        if (isOnTop && HandleInputWhileBusy(input))
            input = WithoutClick(input);

        IsSkipping = CanSkipLine && (_isSkipOn || HoldsSkip(input));

        var frame = new PluginFrame(IsSkipping ? deltaSeconds * SkipSceneSpeed : deltaSeconds, IsContinuing(input), IsSkipping);
        return _engine.PluginHost.ContinueTask(frame) ? WithoutClick(input) : input;
    }

    public void Draw()
    {
        CurrentScene.Draw(_spriteBatch, DioramaEngine.StageSize);
        _transition.Draw();

        _engine.PluginHost.Draw(Layer.AboveScene, _spriteBatch);

        TextPanel.ShowsArrow = !_choiceList.IsOpen && !IsPaused;
        _novelPage.IsBehindChoices = _choiceList.IsOpen;
        _novelPage.Draw(_spriteBatch);
        _dialogueBox.Draw(_spriteBatch);
        _choiceList.Draw(_spriteBatch);

        if (TextPanel.IsVisible)
            _quickBar.Draw(_spriteBatch);

        _engine.PluginHost.Draw(Layer.AboveText, _spriteBatch);
    }

    public SaveData CaptureSave()
    {
        LineId position = _interpreter.Position
            ?? throw new SaveException("The game can't be saved right now.");

        return CaptureState(position);
    }

    public ReplayPoint CaptureReplay()
    {
        if (_checkpoint is null)
            return null;

        ReturnToPresent();

        try
        {
            Checkpoint last = _lastPosition is not LineId position ? _checkpoint
                : _interpreter.Position is null && _leftLine is not null ? _leftLine
                : CreateCheckpoint(GetStateBefore(CaptureState(position)));

            return new ReplayPoint(Script, _checkpoint, _choices.ToArray(), last, _lastPosition, _hasStartingValues);
        }
        catch (SaveException)
        {
            return null;
        }
    }

    public bool TryReplay(ReplayPoint point)
    {
        LineId? target = point.Target is LineId oldTarget ? ScriptMatcher.Find(point.Script, Script, oldTarget) : null;

        try
        {
            foreach (PickedChoice choice in point.Choices)
                _replayedChoices.Enqueue(choice);

            return TryReplay(point, target);
        }
        finally
        {
            _replayedChoices.Clear();
        }
    }

    private bool TryReplay(ReplayPoint point, LineId? target)
    {
        Restore(point, point.Start);
        Checkpoint start = _checkpoint;
        Interpreter interpreter = _interpreter;

        do
        {
            Settle();

            if (interpreter.CurrentChoices is null)
                interpreter.Advance();
            else if (_replayedChoices.TryDequeue(out PickedChoice picked) && FindChoice(picked) is Choice choice)
                Pick(choice);
            else
                return false;

            if (_interpreter != interpreter)
                return true;

            if (_checkpoint != start || interpreter.IsFinished || interpreter.IsPaused)
                return false;

            IsSkipping = true;
            ShowProgress();
            IsSkipping = false;
        }
        while (target is not null && interpreter.Position != target);

        if (interpreter.CurrentLine is Statement line)
            PlayVoice(line);

        _needsAutosave = false;
        return true;
    }

    public void ReturnTo(ReplayPoint point)
    {
        Restore(point, point.Last);
        ShowSavedLine();
        _needsAutosave = false;
    }

    private void Begin(string label)
    {
        Interpreter interpreter = _interpreter;
        _engine.PluginHost.Raise(GameEvent.NewGame);

        if (interpreter != _interpreter)
            return;

        EnterLabel(label);
        Advance();
    }

    private void EnterLabel(string label)
    {
        _engine.PluginHost.Raise(GameEvent.LabelEntered, label);
        SetCheckpoint(label);
    }

    private void ShowSavedLine()
    {
        _isReturning = true;

        try
        {
            Advance();
        }
        finally
        {
            _isReturning = false;
        }
    }

    private IEnumerable<QuickBarItem> CreatePluginItems()
    {
        return _engine.PluginHost.GetButtons<QuickBarButtonAttribute>().Select(button =>
            new QuickBarItem(button.Attribute.Text, () => ClickPluginButton(button), () => false, () => !IsLookingBack && button.IsVisible()));
    }

    private void ClickPluginButton(PluginButton button)
    {
        if (!IsPaused)
            button.Click();
    }

    private SaveData CaptureState(LineId position)
    {
        SceneSnapshot scene = CaptureScene();

        return new SaveData
        {
            SavedAt = DateTime.UtcNow,
            Label = position.Label,
            Position = position.Position,
            LabelLines = Script.Labels[position.Label].GetLineHashes(),
            IsAtMenu = IsMenu(position),
            Line = scene.Line,
            Background = scene.Background,
            Characters = scene.Characters,
            Music = scene.Music,
            Page = scene.Page,
            Camera = scene.Camera,
            Variables = new Dictionary<string, object>(_engine.Variables.All),
            Aliases = new Dictionary<string, string>(_engine.Aliases.Local),
            Outfits = new Dictionary<string, string>(_engine.Outfits.All),
            HeldItems = new Dictionary<string, string>(_engine.HeldItems.All),
            Plugins = _engine.PluginHost.CaptureStates(),
            PluginValues = _engine.PluginHost.CaptureValues(),
            Backlog = _backlog.ToArray()
        };
    }

    private bool IsMenu(LineId position)
    {
        return Script.Labels[position.Label].GetLines().FirstOrDefault(line => line.Id == position) is MenuStatement;
    }

    private static SaveData GetStateBefore(SaveData state)
    {
        return state.IsAtMenu is true
            ? state
            : state with
            {
                Line = null,
                Page = state.Page?.SkipLast(1).ToArray(),
                Backlog = state.Backlog.SkipLast(1).ToArray()
            };
    }

    private void SetCheckpoint(string label)
    {
        if (!_engine.CanReload)
            return;

        try
        {
            SetCheckpoint(CreateCheckpoint(CaptureState(new LineId(label, LineId.LabelStart))));
        }
        catch (SaveException exception)
        {
            SetCheckpoint((Checkpoint)null);
            _engine.ShowNotice(exception.Message);
        }
    }

    private void SetCheckpoint(Checkpoint checkpoint)
    {
        _checkpoint = checkpoint;
        _choices.Clear();
        _lastPosition = null;
        _leftLine = null;
    }

    private void KeepLeftLine()
    {
        if (!_engine.CanReload || _interpreter.Position is not LineId position)
            return;

        try
        {
            _leftLine = CreateCheckpoint(GetStateBefore(CaptureState(position)));
        }
        catch (SaveException)
        {
            _leftLine = null;
        }
    }

    private Checkpoint CreateCheckpoint(SaveData state)
    {
        return new Checkpoint(state, new Dictionary<string, object>(_engine.Variables.Globals), _engine.PluginHost.Globals);
    }

    private void Restore(ReplayPoint point, Checkpoint checkpoint)
    {
        LineId position = ScriptMatcher.Find(point.Script, Script, checkpoint.Position)
            ?? new LineId(checkpoint.State.Label, LineId.LabelStart);
        SaveData state = _engine.RenamedCharacters.Update(checkpoint.State) with { Position = position.Position };
        Interpreter interpreter = CreateInterpreter(position);
        Scene scene = CreateScene(state);

        Restore(state, scene, interpreter, _engine.PluginHost.PrepareRestore(state));
        _engine.Variables.RestoreGlobals(checkpoint.Globals);
        _engine.PluginHost.LoadGlobals(checkpoint.PluginGlobals.DeepClone().AsObject());
        _engine.PluginHost.Raise(GameEvent.Loaded);
        _backlog.AddRange(state.Backlog);
        _hasStartingValues = point.HasStartingValues;

        if (_hasStartingValues)
            StartingValues.Fill(Script, _engine.Variables);

        SetCheckpoint(checkpoint with { State = state });
    }

    private void Restore(SaveData data, Scene scene, Interpreter interpreter, Action restorePlugins)
    {
        Reset(interpreter);
        CurrentScene = scene;
        _engine.Variables.Replace(data.Variables);
        _engine.Aliases.ReplaceLocal(data.Aliases);
        _engine.Outfits.Replace(data.Outfits);
        _engine.HeldItems.Replace(data.HeldItems);

        restorePlugins();
        PlayMusic(data.Music);
        _autosavedLabel = data.Label;
        ShowText(data.Line, data.Page);
    }

    public void ShowStill(SavedLine line) => ShowLine(line);

    public void ShowChoices(IReadOnlyList<string> choices) => OpenChoices(choices.Select(choice => new ChoiceText(StyledText.Parse(choice))).ToArray(), hasTimer: false);

    public void HoverChoice(int index) => _choiceList.Hover(index);

    public void ShowActiveButton() => _isAutoOn = true;

    public void Settle()
    {
        CurrentScene.Update(SettlingSeconds);
        _transition.Stop();
        _novelPage.Update(SettlingSeconds);
        _engine.Audio.StopEffect();
        TextPanel.RevealAll();
    }

    private Choice FindChoice(PickedChoice picked)
    {
        ChoiceMenu menu = _interpreter.CurrentMenu;
        Choice found = menu.Choices.FirstOrDefault(choice => choice.Text == picked.Text)
            ?? menu.Choices[Math.Min(picked.Index, menu.Choices.Count - 1)];

        return found == menu.TimedChoice || !found.IsHidden && !found.IsDisabled ? found : null;
    }

    public Action PrepareLoad(SaveData savedData)
    {
        SaveData data = _engine.RenamedCharacters.Update(savedData);
        LineMatch match = ScriptMatcher.Find(data, Script);
        SaveData state = GetStateBefore(data with
        {
            Position = match.Id.Position,
            LabelLines = Script.Labels[data.Label].GetLineHashes(),
            IsAtMenu = data.IsAtMenu ?? IsMenu(match.Id)
        });
        Interpreter interpreter = CreateInterpreter(match.Id);
        Scene scene = CreateScene(data);
        Action restorePlugins = _engine.PluginHost.PrepareRestore(state);

        return () =>
        {
            Restore(state, scene, interpreter, restorePlugins);
            _backlog.AddRange(state.Backlog);
            _engine.PluginHost.Raise(GameEvent.Loaded);

            if (_engine.CanReload)
                SetCheckpoint(CreateCheckpoint(state));

            ShowSavedLine();
            TextPanel.RevealAll();
            _needsAutosave = false;

            if (!match.IsExact)
                _engine.ShowNotice("The story has changed. Going on from the closest line.");
        };
    }

    public void LookBack(int backlogIndex)
    {
        if (backlogIndex >= _backlog.Count - 1)
        {
            ReturnToPresent(LookBackFadeSeconds);
            return;
        }

        SceneSnapshot snapshot = _backlog[backlogIndex];
        string voicePath = snapshot.Line?.Voice is string voice ? SoundPaths.Find(_engine.Files, _engine.Aliases, SoundPaths.Voice, voice) : null;
        Scene scene = CreateScene(snapshot);

        _present ??= new Present(CurrentScene, _shownLine, _novelPage.Lines, _engine.Audio.CurrentMusic);
        _lookBackIndex = backlogIndex;
        _choiceList.Close();
        ShowRecorded(scene, snapshot.Line, snapshot.Page, snapshot.Music, LookBackFadeSeconds);

        if (voicePath is not null && !IsSkipping && _engine.Files.Exists(voicePath))
            _engine.Audio.PlayVoice(voicePath);
    }

    public void ReturnToPresent(float fadeSeconds = 0f)
    {
        if (_present is not Present present)
            return;

        _present = null;
        _isSkipOn = false;
        ShowRecorded(present.Scene, present.Line, present.Page, present.Music, fadeSeconds);

        if (_interpreter.CurrentChoices is not null)
            OpenChoices();
    }

    public void Dispose()
    {
        _choiceList.Dispose();
        _quickBar.Dispose();
        _novelPage.Dispose();
        _dialogueBox.Dispose();
        _transition.Dispose();
    }

    private Interpreter CreateInterpreter(LineId position)
    {
        Interpreter interpreter = CreateInterpreter(position.Label);

        if (position.Position != LineId.LabelStart)
            interpreter.TryMoveTo(position);

        return interpreter;
    }

    private Interpreter CreateInterpreter(string startLabel = null)
    {
        var interpreter = new Interpreter(
            Script, _engine.Commands, _engine.Variables, _engine.Aliases, startLabel ?? _engine.Config.StartLabel)
        {
            WasPicked = WasPicked
        };
        interpreter.LabelEntered += EnterLabel;
        interpreter.CommandFinished += command =>
        {
            if (command.Name == "scene")
                _engine.PluginHost.Raise(GameEvent.SceneChanged, command.Arguments[0]);
        };

        return interpreter;
    }

    private Scene CreateScene(SceneSnapshot data)
    {
        try
        {
            var scene = new Scene(data.Background is null ? null : new Sprite(_engine.Textures.Get(data.Background)));

            foreach (SavedCharacter character in data.Characters)
            {
                if (!_engine.Characters.TryGetValue(character.Name, out CharacterProfile profile))
                    continue;

                float x = character.X ?? StagePositions.GetX(character.Position);
                var sprite = new CharacterSprite(
                    character.Name,
                    x,
                    profile.Scale,
                    new Expression(character.Expression, _engine.Textures.Get(character.Image))
                );
                sprite.Move(x, character.Y, character.Size);
                sprite.Bob = character.Bob is SavedBob bob ? new Bob(bob.Height, bob.Seconds, bob.Times) : null;
                scene.Add(sprite);
            }

            if (data.Camera is SavedCamera camera)
                scene.Camera.MoveTo(camera.X, camera.Y, camera.Zoom);

            return scene;
        }
        catch (GameFileException exception)
        {
            throw new SaveException($"This scene can't be shown anymore: {exception.Message}");
        }
    }

    private void Reset(Interpreter interpreter)
    {
        _engine.PluginHost.StopTask();
        _interpreter.Stop();
        _interpreter = interpreter;
        _choiceList.Close();
        _transition.Stop();
        _backlog.Clear();
        SetCheckpoint((Checkpoint)null);
        _hasStartingValues = false;
        _present = null;
        _isSkipOn = false;
        _isAutoOn = false;
        _needsAutosave = false;
        _autosavedLabel = null;
        IsSkipping = false;
        ShowText(null, null);
        CurrentScene = new Scene();
        _engine.Variables.Clear();
        _engine.Aliases.ClearLocal();
        _engine.Outfits.Clear();
        _engine.HeldItems.Clear();
        _engine.Audio.StopEffect();
        _engine.Audio.StopVoice();

        _engine.PluginHost.Reset();
    }

    private bool HandleInputWhileBusy(PlayerInput input)
    {
        if (input.IsPressed(Keys.A))
            ToggleAuto();

        if (TextPanel.IsVisible && _quickBar.HandleInput(input))
            return true;

        if (!_isSkipOn || !IsContinuing(input))
            return false;

        _isSkipOn = false;
        return true;
    }

    private static bool HoldsSkip(PlayerInput input) => input.IsHeld(Keys.LeftControl) || input.IsHeld(Keys.RightControl);

    private static bool IsContinuing(PlayerInput input) => input.IsClicked || input.IsPressed(Keys.Space);

    private static PlayerInput WithoutClick(PlayerInput input) => input with
    {
        IsClicked = false,
        PressedKeys = input.PressedKeys?.Where(key => key != Keys.Space).ToArray()
    };

    private void HandleInput(PlayerInput input)
    {
        _choiceList.Update(input.MousePosition);

        if (input.ScrollDirection > 0)
        {
            OpenBacklog();
        }
        else if (input.IsPressed(Keys.A))
        {
            ToggleAuto();
        }
        else if (!IsLookingBack && _engine.PluginHost.PressKeys(input))
        {
            return;
        }
        else if (_quickBar.HandleInput(input))
        {
            return;
        }
        else if (_choiceList.IsOpen)
        {
            if (input.IsClicked && _choiceList.HoveredIndex >= 0)
                Choose(_interpreter.CurrentChoices[_choiceList.HoveredIndex]);
        }
        else if (IsContinuing(input))
        {
            if (_isSkipOn)
                _isSkipOn = false;
            else if (TextPanel.IsRevealing)
                Hurry();
            else
                Continue();
        }
    }

    private void Hurry()
    {
        _waitedSeconds = 0f;
        TextPanel.Hurry();
    }

    private void Continue()
    {
        if (IsLookingBack)
            _engine.LookBack(_lookBackIndex + 1);
        else
            Advance();
    }

    private void ReadAutomatically(float deltaSeconds, bool holdsSkip)
    {
        bool isAtLine = _interpreter.Position is not null && !_choiceList.IsOpen;
        _isSkipOn &= isAtLine && CanSkipLine;
        IsSkipping = isAtLine && CanSkipLine && (_isSkipOn || holdsSkip);

        if (IsSkipping)
            TextPanel.RevealAll();
        else if (!isAtLine || !_isAutoOn || TextPanel.IsRevealing && !TextPanel.IsWaitingForClick)
            return;

        float neededSeconds = IsSkipping ? SkipSecondsPerLine : GetAutoSeconds();
        _waitedSeconds += deltaSeconds;

        if (!IsSkipping && !TextPanel.IsWaitingForClick && _engine.Audio.IsVoicePlaying)
            _waitedSeconds = Math.Min(_waitedSeconds, neededSeconds - SecondsAfterVoice);

        if (_waitedSeconds >= neededSeconds)
        {
            if (TextPanel.IsWaitingForClick)
                Hurry();
            else
                Continue();
        }
    }

    private float GetAutoSeconds()
    {
        float seconds = AutoBaseSeconds + TextPanel.UnreadCount * AutoSecondsPerCharacter;
        return seconds / Math.Max(_engine.Settings.AutoSpeed, 0.1f);
    }

    private void OpenBacklog()
    {
        _engine.OpenTextLog();
    }

    private void ToggleAuto() => _isAutoOn = !_isAutoOn;

    private void ToggleSkip()
    {
        if (_isSkipOn || _choiceList.IsOpen)
            _isSkipOn = false;
        else if (CanSkipLine)
            _isSkipOn = true;
        else
            _engine.ShowNotice("This line is new. You can allow skipping new lines in the settings.");
    }

    private void CountDown(float deltaSeconds)
    {
        if (!_choiceList.IsOpen || _interpreter.CurrentMenu is not { TimedChoice: Choice choice } menu)
            return;

        if (menu.CountDown(deltaSeconds))
            Choose(choice);
        else
            _choiceList.TimeLeft = menu.TimeLeft;
    }

    private void Choose(Choice choice)
    {
        Run(_ => Pick(choice));
    }

    private bool WasPicked(string label, MenuChoice choice)
    {
        return _replayedChoices.TryPeek(out PickedChoice replayed)
            ? replayed.PickedBefore.Contains(choice.Text)
            : _engine.SeenLines.Contains(label, Script.FindChoiceKey(label, choice));
    }

    private void Pick(Choice choice)
    {
        string label = _interpreter.Position.Value.Label;
        List<Choice> choices = _interpreter.CurrentMenu.Choices.ToList();
        string[] pickedBefore = choices.Where(other => other.WasPicked).Select(other => other.Source.Text).ToArray();
        _choices.Add(new PickedChoice(choices.IndexOf(choice), choice.Text, pickedBefore));
        _engine.SeenLines.Add(label, Script.FindChoiceKey(label, choice.Source));
        _choiceList.Close();
        _engine.PluginHost.Raise(GameEvent.ChoicePicked, StyledText.Parse(choice.Text).Characters);
        _interpreter.Choose(choice);
    }

    private void Run(Action<Interpreter> action)
    {
        KeepLeftLine();
        Interpreter interpreter = _interpreter;
        action(interpreter);

        if (interpreter == _interpreter)
            ShowProgress();
    }

    private void ShowProgress()
    {
        _lastPosition = _interpreter.Position ?? _lastPosition;

        if (_interpreter.IsFinished)
        {
            _engine.PluginHost.Raise(GameEvent.EndingReached, _interpreter.Ending);

            if (_interpreter.Ending is string ending)
                _engine.UnlockEnding(ending);

            _engine.ShowTitle();
        }
        else if (_interpreter.CurrentChoices is not null)
            OpenChoices();
        else if (_interpreter.CurrentLine is not null)
            ShowNewLine(_interpreter.CurrentLine);
    }

    private void OpenChoices()
    {
        ChoiceMenu menu = _interpreter.CurrentMenu;
        OpenChoices(menu.VisibleChoices.Select(choice => ChoiceText.From(choice, _engine.Commands.TextTags)).ToArray(), menu.TimedChoice is not null);
        _choiceList.TimeLeft = menu.TimedChoice is null ? 1f : menu.TimeLeft;
        _needsAutosave = true;
    }

    private void OpenChoices(IReadOnlyList<ChoiceText> choices, bool hasTimer)
    {
        Point stageSize = DioramaEngine.StageSize;
        int height = _novelPage.IsOpen ? stageSize.Y : _dialogueBox.Area.Y;

        _choiceList.Open(
            choices,
            new Rectangle(0, 0, stageSize.X, height),
            hasTimer
        );
    }

    private void ShowRecorded(
        Scene scene, SavedLine line, IReadOnlyList<SavedLine> page, string music, float fadeSeconds)
    {
        _engine.Audio.StopVoice();
        ChangeScene(scene, fadeSeconds);
        PlayMusic(music);
        ShowText(line, page);
    }

    private void PlayMusic(string path)
    {
        if (path is null)
            _engine.Audio.StopMusic(_engine.Config.MusicStopSeconds);
        else
            _engine.Audio.PlayMusic(path, _engine.Config.MusicFadeSeconds);
    }

    private SceneSnapshot CaptureScene() => new()
    {
        Line = _shownLine,
        Background = CurrentScene.Background?.Texture.Name,
        Characters = CurrentScene.Characters
            .Where(character => character.IsShown)
            .Select(character => new SavedCharacter(
                character.Name,
                character.Expression.Name,
                character.Expression.Texture.Name,
                character.Position)
            {
                X = character.X,
                Y = character.Y,
                Size = character.Size,
                Bob = character.Bob is Bob bob ? new SavedBob(bob.Height, bob.Seconds, bob.Times) : null
            })
            .ToArray(),
        Camera = new SavedCamera(CurrentScene.Camera.X, CurrentScene.Camera.Y, CurrentScene.Camera.Zoom),
        Music = _engine.Audio.CurrentMusic,
        Page = _novelPage.Lines
    };

    private void ShowNewLine(Statement line)
    {
        ShowLine(SavedLine.From(line));
        PlayVoice(line);
        _isLineRead = !_engine.SeenLines.Add(line.Id.Label, Script.FindLineKey(line.Id));
        _backlog.Add(CaptureScene());

        if (_backlog.Count > MaxBacklogLength)
            _backlog.RemoveAt(0);

        if (!_isReturning)
            _engine.PluginHost.Raise(GameEvent.LineShown);

        if (_autosavedLabel != line.Id.Label)
        {
            _needsAutosave = _autosavedLabel is not null;
            _autosavedLabel = line.Id.Label;
        }
    }

    private void PlayVoice(Statement line)
    {
        if (IsSkipping || line is not DialogueStatement { Voice: string voice })
            return;

        try
        {
            _engine.Audio.PlayVoice(SoundPaths.Find(_engine.Files, _engine.Aliases, SoundPaths.Voice, voice));
        }
        catch (GameFileException exception)
        {
            throw new ScriptException(Script.Labels[line.Id.Label].FileName, line.Line, exception.Message);
        }
    }

    private void ShowLine(SavedLine line)
    {
        _waitedSeconds = 0f;
        _shownLine = line;
        _dialogueBox.SetLine(_novelPage.IsOpen ? null : line);

        if (_novelPage.IsOpen && line is not null)
            _novelPage.Add(line);
    }

    private void ShowText(SavedLine line, IReadOnlyList<SavedLine> page)
    {
        _waitedSeconds = 0f;
        _shownLine = line;
        _novelPage.Show(page);
        _dialogueBox.SetLine(page is null ? line : null);
        _dialogueBox.RevealAll();
    }

    private sealed record Present(Scene Scene, SavedLine Line, IReadOnlyList<SavedLine> Page, string Music);
}
