using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

internal sealed class PluginHost
{
    private readonly DioramaEngine _engine;
    private readonly PluginValueFormat _format;
    private readonly PluginData _data;
    private readonly CanvasTexts _canvasTexts;
    private readonly List<Plugin> _plugins = new();
    private readonly Queue<PluginParts> _waitingParts = new();
    private readonly Dictionary<Plugin, PluginContext> _contexts = new();
    private readonly PluginContext _looseContext = new(new PluginCall(null, "code that waited"));

    private IReadOnlyList<PluginParts> _parts = Array.Empty<PluginParts>();
    private IReadOnlyList<Type> _screenTypes = Array.Empty<Type>();
    private PluginReplacements _replacements = new();
    private bool _hasFoundPlugins;
    private bool _isPrepared;
    private PluginCall _running;
    private PluginTask _task;
    private JsonObject _globals = new();

    public IReadOnlyList<Plugin> Plugins => _plugins;
    public IEnumerable<string> VariableNames => _plugins.SelectMany(plugin => plugin.VariableNames);
    public IEnumerable<PluginSetting> Settings => _parts.SelectMany(parts => parts.Settings);
    public bool IsBusy => _task is not null;
    public JsonObject Globals => _globals.DeepClone().AsObject();

    public PluginHost(DioramaEngine engine)
    {
        _engine = engine;
        _data = new PluginData(engine);
        _canvasTexts = new CanvasTexts(engine);
        _format = new PluginValueFormat(engine, _data);
        engine.Commands.Guard = GuardCommand;
    }

    public void Add(Plugin plugin)
    {
        if (_plugins.Exists(existing => existing.Id == plugin.Id))
            throw new GameFileException(PluginOrder.DescribeRepeated(plugin.Id));

        plugin.Attach(_engine);
        _contexts.Add(plugin, new PluginContext(new PluginCall(plugin, "code that waited")));
        _plugins.Add(plugin);
    }

    public T Get<T>(Plugin user) where T : Plugin
    {
        T plugin = _plugins.OfType<T>().FirstOrDefault()
            ?? throw new InvalidOperationException($"this novel doesn't have the plugin {typeof(T).Name}");

        return PluginOrder.GetNeeds(user.GetType()).Contains(plugin.Id)
            ? plugin
            : throw new InvalidOperationException($"the class needs [Needs(\"{plugin.Id}\")] to use {typeof(T).Name}");
    }

    public void Load(bool checksFiles)
    {
        if (!_hasFoundPlugins)
        {
            IReadOnlyList<Type> types = PluginLoader.LoadTypes(_engine.Files);

            foreach (Type type in types.Where(PluginLoader.IsPlugin).Except(_plugins.Select(plugin => plugin.GetType())).ToArray())
                Add(PluginLoader.Create(type));

            _screenTypes = types.Where(PluginReplacements.IsReplacement).ToArray();

            _hasFoundPlugins = true;
        }

        if (!_isPrepared)
        {
            IReadOnlyList<PluginInfo> sorted = PluginOrder.Sort(_plugins.Select(plugin => new PluginInfo(plugin)).ToArray());
            _replacements = FindReplacements(sorted);
            _parts = Prepare(sorted);
            _plugins.Clear();
            _plugins.AddRange(sorted.Select(plugin => plugin.Instance));

            foreach (PluginParts parts in _parts)
                _waitingParts.Enqueue(parts);

            _isPrepared = true;
        }

        LoadContent(checksFiles);

        while (_waitingParts.TryPeek(out PluginParts parts))
        {
            Start(parts);
            _waitingParts.Dequeue();
        }

        CheckVariableNames();
    }

    public void Update(float deltaSeconds)
    {
        foreach (PluginParts parts in _parts)
        {
            Run(new PluginCall(parts.Plugin, "Update"), () => parts.Plugin.Update(deltaSeconds));
            parts.Events.Update(deltaSeconds);
        }
    }

    public void Raise(GameEvent gameEvent, string name = null)
    {
        foreach (PluginParts parts in _parts)
            parts.Events.Raise(gameEvent, name);
    }

    public bool PressKeys(PlayerInput input)
    {
        foreach ((Keys key, PluginMethod method) in _parts.SelectMany(parts => parts.Events.Keys))
        {
            if (input.IsPressed(key))
            {
                method.RunForPlayer($"the key {key}");
                return true;
            }
        }

        return false;
    }

    public IReadOnlyList<PluginButton> GetButtons<T>() where T : PluginButtonAttribute
    {
        return _parts.SelectMany(parts => parts.Buttons).Where(button => button.Attribute is T).ToArray();
    }

    public void LoadSettings(JsonObject settings)
    {
        Fill(settings ?? new JsonObject(), parts => parts.SettingFields);
    }

    public JsonObject CaptureSettings(JsonObject saved)
    {
        JsonObject changed = Merge(saved ?? new JsonObject(), parts => parts.SettingFields);
        return JsonNode.DeepEquals(changed, saved ?? new JsonObject()) ? saved : changed;
    }

    public void Draw(Layer layer, SpriteBatch spriteBatch)
    {
        foreach (PluginParts parts in _parts)
        {
            var call = new PluginCall(parts.Plugin, "Draw");

            if (layer == Layer.AboveScene)
                Draw(call, spriteBatch, () => parts.Plugin.Draw(spriteBatch));

            if (parts.Drawing.Has(layer))
                Draw(call, spriteBatch, () => parts.Drawing.Draw(layer, spriteBatch, _engine, _canvasTexts));
        }
    }

    public void Reset()
    {
        foreach (PluginParts parts in _parts)
        {
            foreach (PluginField field in parts.SavedFields)
                field.Set(field.ReadStart());

            Run(new PluginCall(parts.Plugin, "Reset"), parts.Plugin.Reset);
        }
    }

    public void Dispose()
    {
        _canvasTexts.Dispose();

        foreach (Plugin plugin in _plugins)
        {
            try
            {
                Run(new PluginCall(plugin, "Dispose"), plugin.Dispose);
            }
            catch (GameFileException exception)
            {
                Console.Error.WriteLine(exception.Message);
            }
        }
    }

    public IReadOnlyDictionary<string, JsonNode> CaptureStates() => _plugins.ToDictionary(plugin => plugin.Id, CaptureState);

    public IReadOnlyDictionary<string, JsonObject> CaptureValues() => _parts
        .Where(parts => parts.SavedFields.Count > 0)
        .ToDictionary(parts => parts.Plugin.Id, parts => Write(parts.SavedFields));

    public Action PrepareRestore(SaveData data)
    {
        var values = new List<(PluginField Field, object Value)>();
        string[] problems = _parts
            .Where(parts => !TryRead(parts.SavedFields, data.PluginValues.GetValueOrDefault(parts.Plugin.Id), values))
            .Select(parts => parts.Plugin.Id)
            .ToArray();

        foreach (Plugin plugin in _plugins.Where(HasOwnRestore))
        {
            if (data.Plugins.GetValueOrDefault(plugin.Id) is JsonNode state)
                TryOutRestore(plugin, state);
        }

        return () =>
        {
            foreach ((PluginField field, object value) in values)
                field.Set(value);

            foreach (Plugin plugin in _plugins)
            {
                if (data.Plugins.GetValueOrDefault(plugin.Id) is JsonNode state)
                    Run(new PluginCall(plugin, "Restore"), () => plugin.Restore(state));
            }

            NotifyUnreadable(problems);
        };
    }

    public void LoadGlobals(JsonObject globals)
    {
        _globals = globals;
        Fill(globals, parts => parts.GlobalFields);
    }

    public bool TakeGlobalChanges()
    {
        JsonObject changed = Merge(_globals, parts => parts.GlobalFields);
        bool hasChanged = !JsonNode.DeepEquals(changed, _globals);
        _globals = changed;
        return hasChanged;
    }

    public void ShowMenu<T>(Plugin plugin, string title, IEnumerable<T> items, Func<T, string> getText, Action<T> pick, bool? canClose = null)
    {
        T[] choices = items.ToArray();

        if (choices.Length == 0)
            throw new CommandException($"The menu '{title}' has nothing to pick.");

        PluginCall call = (_running ?? new PluginCall(plugin, "")) with { Plugin = plugin, Action = "a menu pick", IsCommand = false };
        string[] texts = choices.Select(choice => getText(choice) ?? "").ToArray();
        _engine.PushScreen(new MenuScreen(_engine, title, texts, index => Run(call, () => pick(choices[index])), canClose ?? call.IsFromPlayer));
    }

    public Task<T> PickFromMenu<T>(Plugin plugin, string title, IEnumerable<T> items, Func<T, string> getText)
    {
        var source = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        if (!GetRunningTask(nameof(PickFromMenu)).IsStopped)
            ShowMenu(plugin, title, items, getText, source.SetResult, canClose: false);

        return source.Task;
    }

    public Task Wait(float seconds)
    {
        if (!float.IsFinite(seconds))
            throw new ArgumentOutOfRangeException(nameof(seconds), $"Wait(...) needs a number of seconds, not {seconds}.");

        float left = seconds;
        return GetRunningTask(nameof(Wait)).Wait(frame => (left -= frame.Seconds) <= 0f || frame.IsSkipping);
    }

    public Task WaitForClick()
    {
        return GetRunningTask(nameof(WaitForClick)).Wait(frame => frame.IsClicked || frame.IsSkipping, takesClick: true);
    }

    public Task<float> WaitForFrame() => GetRunningTask("NextFrame").Wait(_ => true);

    public void Start(Func<Task> start)
    {
        var task = new PluginTask(_running);
        _task = task;

        try
        {
            Run(task.Call, () => task.Start(start));
        }
        catch (GameFileException)
        {
            End(task);
            throw;
        }

        FinishTask(task);

        if (_task == task)
            _engine.PauseScript();
    }

    public bool CanContinueTask(Screen top) => _task is not null && (top is null || top.Owner?.Task == _task);

    public bool ContinueTask(PluginFrame frame)
    {
        PluginTask task = _task;
        bool takesClick = task.Continue(frame);
        ContinueTask();
        return takesClick;
    }

    public void ContinueTask()
    {
        PluginTask task = _task;
        task.Context.RunPosted(this);
        FinishTask(task);
    }

    public void StopTask()
    {
        if (_task is not null)
            End(_task);
    }

    public void StartFrame() => _canvasTexts.StartFrame();

    public void RunPosted()
    {
        foreach (PluginContext context in _contexts.Values)
            context.RunPosted(this);

        _looseContext.RunPosted(this);
    }

    public bool HasReplacement(BuiltInScreen screen) => _replacements.FindType(screen) is not null;

    public PluginScreen CreateReplacement(BuiltInScreen screen)
    {
        if (_replacements.FindType(screen) is not Type type)
            return null;

        object[] arguments = _replacements.FindArguments(screen, _plugins);
        var call = new PluginCall(arguments.FirstOrDefault() as Plugin, $"'{type.Name}'") { Replaced = screen };
        PluginScreen created = null;
        Run(call, () => created = _replacements.Create(screen, arguments));
        created.Owner = call;
        return created;
    }

    public IReadOnlyList<(string Text, Action Click)> FindVisibleButtons<T>() where T : PluginButtonAttribute
    {
        return GetButtons<T>().Where(button => button.IsVisible()).Select(button => (button.Attribute.Text, (Action)button.Click)).ToArray();
    }

    public void Claim(Screen screen)
    {
        if (_running is not null)
            screen.Owner = _running with { Action = $"'{screen.GetType().Name}'", IsCommand = false };
    }

    public void Open(PluginScreen screen)
    {
        screen.Attach(_engine);
        Run(screen, screen.Open);
    }

    public void Run(Screen screen, Action action)
    {
        if (screen.Owner is PluginCall owner)
            Run(owner, action);
        else
            action();
    }

    public void Draw(Screen screen, SpriteBatch spriteBatch)
    {
        if (screen.Owner is PluginCall owner)
            Draw(owner, spriteBatch, () => screen.Draw(spriteBatch));
        else
            screen.Draw(spriteBatch);
    }

    private void Draw(PluginCall call, SpriteBatch spriteBatch, Action draw)
    {
        try
        {
            Run(call, () =>
            {
                draw();
                CheckFinished(spriteBatch);
            });
        }
        catch (GameFileException)
        {
            FinishDrawing(spriteBatch);
            throw;
        }
    }

    public void RunOnLine(Plugin plugin, string name, Action action)
    {
        Run(new PluginCall(plugin, name, _engine.RunningPlace, IsCommand: true), action);
    }

    public void Run(PluginCall call, Action action)
    {
        try
        {
            Enter(call, action);
        }
        catch (Exception exception) when (exception is not (ScriptException or PluginException or PluginUseException) && !(call.IsCommand && exception is CommandException))
        {
            throw CreateProblem(call, exception);
        }
    }

    private void Enter(PluginCall call, Action action)
    {
        PluginCall previous = _running;
        SynchronizationContext previousContext = SynchronizationContext.Current;
        _running = call;
        SynchronizationContext.SetSynchronizationContext(FindContext(call));

        try
        {
            action();
        }
        finally
        {
            _running = previous;
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }
    }

    private PluginContext FindContext(PluginCall call)
    {
        if (call.Task is { IsStopped: false } task)
            return task.Context;

        return call.Plugin is null ? _looseContext : _contexts.GetValueOrDefault(call.Plugin, _looseContext);
    }

    private PluginTask GetRunningTask(string method)
    {
        return _running?.Task is { IsCompleted: false } task
            ? task
            : throw new InvalidOperationException($"{method}(...) only works while a command runs whose method returns Task");
    }

    private void FinishTask(PluginTask task)
    {
        if (!task.IsCompleted)
            return;

        End(task);
        Run(task.Call, task.ThrowProblem);
    }

    private void End(PluginTask task)
    {
        task.Stop();

        if (_task == task)
            _task = null;
    }

    private GameFileException CreateProblem(PluginCall call, Exception exception)
    {
        if (_engine.CanReload && exception is not CommandException)
            Console.Error.WriteLine(exception);

        if (exception is CommandException && call.Place is ScriptPlace place)
            return new ScriptException(place.FileName, place.Line, exception.Message);

        var problem = new PluginException(call, exception);
        return call.IsCommand || call.Place is null ? problem : new ScriptException(call.Place.FileName, call.Place.Line, problem.Message);
    }

    private CommandHandler GuardCommand(string name, CommandHandler handler)
    {
        Plugin plugin = _running?.Plugin;
        return command => Run(new PluginCall(plugin, $"'@{name}'", _engine.RunningPlace, IsCommand: true), () => handler(command));
    }

    private PluginReplacements FindReplacements(IEnumerable<PluginInfo> plugins)
    {
        (PluginReplacements replacements, IReadOnlyList<PluginUseException> problems) =
            PluginReplacements.Find(_screenTypes, plugins.Select(plugin => plugin.Type).ToArray());

        GameProblemsException.ThrowIfAny(problems);
        return replacements;
    }

    private IReadOnlyList<PluginParts> Prepare(IReadOnlyList<PluginInfo> plugins)
    {
        IReadOnlyCollection<string> knownCommands = _engine.Commands.Names.ToHashSet();

        try
        {
            foreach (PluginInfo plugin in plugins)
                _data.Add(plugin);

            _data.Check();
            PluginParts[] allParts = plugins.Select(plugin => new PluginParts(this, plugin, _data)).ToArray();

            foreach (PluginParts parts in allParts)
                Run(new PluginCall(parts.Plugin, "Load"), () => parts.Register(this, _engine.Commands, _engine.Variables, _data));

            PluginEvents.CheckKeys(allParts);
            return allParts;
        }
        catch (GameFileException)
        {
            _engine.Commands.Keep(knownCommands);
            _engine.Commands.Functions.Clear();
            _engine.Commands.ChoiceOptions.Clear();
            _engine.Commands.MenuOptions.Clear();
            _engine.Commands.TextTags.Clear();
            _data.Clear();
            throw;
        }
    }

    private void LoadContent(bool checksFiles)
    {
        GameProblemsException.ThrowIfAny(_data.Load(checksFiles)
            .Concat(_parts.SelectMany(parts => parts.Config.Load(_engine.Files, checksFiles)))
            .ToArray());
    }

    private void CheckVariableNames()
    {
        if (VariableNames.Concat(_engine.Config.Globals.Keys).FirstOrDefault(_engine.Commands.Functions.HasValue) is string name)
            throw new GameFileException(PluginCatalog.DescribeTakenName(name));
    }

    private void Start(PluginParts parts)
    {
        IReadOnlyCollection<string> knownCommands = _engine.Commands.Names.ToHashSet();

        try
        {
            Start(parts.Plugin);
            parts.FindFields(_format);
        }
        catch (GameFileException)
        {
            _engine.Commands.Keep(knownCommands);
            throw;
        }
    }

    private void Start(Plugin plugin)
    {
        try
        {
            Enter(new PluginCall(plugin, "Load"), plugin.Load);
        }
        catch (Exception exception)
        {
            if (_engine.CanReload)
                Console.Error.WriteLine(exception);

            throw new GameFileException($"The plugin '{plugin.Id}' can't start: {PluginException.DescribeProblem(exception)}");
        }
    }

    private JsonNode CaptureState(Plugin plugin)
    {
        JsonNode state = null;

        try
        {
            Run(new PluginCall(plugin, "Save"), () => state = plugin.Save());
            return state;
        }
        catch (GameFileException exception)
        {
            throw new SaveException($"The game can't be saved: {exception.Message}");
        }
    }

    private void TryOutRestore(Plugin plugin, JsonNode state)
    {
        JsonNode current = CaptureState(plugin);

        try
        {
            Run(new PluginCall(plugin, "Restore"), () =>
            {
                plugin.Reset();
                plugin.Restore(state);
            });
        }
        catch (GameFileException exception)
        {
            throw new SaveException($"This save can't be loaded: {exception.Message}");
        }
        finally
        {
            Run(new PluginCall(plugin, "Restore"), () =>
            {
                plugin.Reset();

                if (current is not null)
                    plugin.Restore(current);
            });
        }
    }

    private void Fill(JsonObject saved, Func<PluginParts, IReadOnlyList<PluginField>> getFields)
    {
        var values = new List<(PluginField Field, object Value)>();
        string[] problems = _parts
            .Where(parts => !TryRead(getFields(parts), saved[parts.Plugin.Id] as JsonObject, values))
            .Select(parts => parts.Plugin.Id)
            .ToArray();

        foreach ((PluginField field, object value) in values)
            field.Set(value);

        NotifyUnreadable(problems);
    }

    private JsonObject Merge(JsonObject saved, Func<PluginParts, IReadOnlyList<PluginField>> getFields)
    {
        JsonObject merged = saved.DeepClone().AsObject();

        foreach (PluginParts parts in _parts)
        {
            string id = parts.Plugin.Id;

            foreach (PluginField field in getFields(parts))
            {
                var values = merged[id] as JsonObject;

                if (values?.ContainsKey(field.Name) != true && field.IsAtStart)
                    continue;

                if (values is null)
                {
                    values = new JsonObject();
                    merged[id] = values;
                }

                values[field.Name] = field.Write();
            }
        }

        return merged;
    }

    private void NotifyUnreadable(IReadOnlyList<string> plugins)
    {
        if (plugins.Count > 0)
            _engine.ShowNotice($"Some saved values can't be read and start over: {string.Join(", ", plugins)}");
    }

    private static bool TryRead(IEnumerable<PluginField> fields, JsonObject saved, List<(PluginField Field, object Value)> values)
    {
        bool isReadable = true;

        foreach (PluginField field in fields)
        {
            isReadable &= field.TryRead(saved, out object value);
            values.Add((field, value));
        }

        return isReadable;
    }

    private static JsonObject Write(IEnumerable<PluginField> fields)
    {
        var values = new JsonObject();

        foreach (PluginField field in fields)
            values.Add(field.Name, field.Write());

        return values;
    }

    private static bool HasOwnRestore(Plugin plugin)
    {
        return plugin.GetType().GetMethod(nameof(Plugin.Restore), new[] { typeof(JsonNode) }).DeclaringType != typeof(Plugin);
    }

    private static void CheckFinished(SpriteBatch spriteBatch)
    {
        try
        {
            spriteBatch.Begin();
        }
        catch (InvalidOperationException)
        {
            throw new InvalidOperationException("it called Begin() on the SpriteBatch without calling End() after it");
        }

        spriteBatch.End();
    }

    private static void FinishDrawing(SpriteBatch spriteBatch)
    {
        try
        {
            spriteBatch.End();
        }
        catch (InvalidOperationException)
        {
        }
    }
}
