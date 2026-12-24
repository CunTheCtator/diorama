using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public abstract class Plugin : IDisposable
{
    public virtual string Id => GetType().GetCustomAttribute<PluginIdAttribute>()?.Id ?? GetType().Name;

    public virtual IReadOnlyCollection<string> VariableNames => Array.Empty<string>();

    protected DioramaEngine Engine { get; private set; }

    public virtual void Load()
    {
    }

    public virtual void Reset()
    {
    }

    public virtual void Update(float deltaSeconds)
    {
    }

    public virtual void Draw(SpriteBatch spriteBatch)
    {
    }

    public virtual JsonNode Save() => null;

    public virtual void Restore(JsonNode state)
    {
    }

    public virtual void Dispose()
    {
    }

    protected void ShowNotice(string text) => Engine.ShowNotice(text);

    protected void ShowScreen(Screen screen) => Engine.PushScreen(screen);

    protected T Get<T>() where T : Plugin => Engine.PluginHost.Get<T>(this);

    protected void ShowMenu<T>(string title, IEnumerable<T> items, Func<T, string> getText, Action<T> pick, bool? canClose = null)
    {
        Engine.PluginHost.ShowMenu(this, title, items, getText, pick, canClose);
    }

    protected Task Wait(float seconds) => Engine.PluginHost.Wait(seconds);

    protected Task WaitForClick() => Engine.PluginHost.WaitForClick();

    protected Task<float> NextFrame() => Engine.PluginHost.WaitForFrame();

    protected Task<T> PickFromMenu<T>(string title, IEnumerable<T> items, Func<T, string> getText)
    {
        return Engine.PluginHost.PickFromMenu(this, title, items, getText);
    }

    internal void Attach(DioramaEngine engine) => Engine = engine;
}
