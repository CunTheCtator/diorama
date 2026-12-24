using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

internal sealed class PluginEvents
{
    private readonly List<(OnAttribute Event, PluginMethod Method)> _handlers = new();
    private readonly List<PluginMethod> _frameHandlers = new();

    public IReadOnlyList<(Keys Key, PluginMethod Method)> Keys { get; }

    public PluginEvents(PluginHost host, PluginInfo plugin)
    {
        foreach ((OnAttribute attribute, MethodInfo info) in PluginMembers.FindMethods<OnAttribute>(plugin))
        {
            var method = new PluginMethod(host, plugin, info);

            if (FindProblem(attribute, method) is string problem)
                plugin.Report(method.CreateError($"On(GameEvent.{attribute.Event})", problem));
            else
                _handlers.Add((attribute, method));
        }

        foreach ((EveryFrameAttribute _, MethodInfo info) in PluginMembers.FindMethods<EveryFrameAttribute>(plugin))
        {
            var method = new PluginMethod(host, plugin, info);

            string problem = method.FindActionProblem()
                ?? (CanTakeOnly(method, typeof(float)) ? null : "the method can only take the seconds since the last frame, as a float");

            if (problem is not null)
                plugin.Report(method.CreateError("EveryFrame", problem));
            else
                _frameHandlers.Add(method);
        }

        var keys = new List<(Keys, PluginMethod)>();

        foreach ((OnKeyAttribute attribute, MethodInfo info) in PluginMembers.FindMethods<OnKeyAttribute>(plugin))
        {
            var method = new PluginMethod(host, plugin, info);
            string problem = method.FindActionProblem()
                ?? (method.Parameters.Length > 0 ? "the method can't take anything"
                    : Story.UsedKeys.Contains(attribute.Key) ? "the engine already uses this key"
                    : null);

            if (problem is not null)
                plugin.Report(CreateKeyError(method, attribute.Key, problem));
            else
                keys.Add((attribute.Key, method));
        }

        Keys = keys;
    }

    public static void CheckKeys(IEnumerable<PluginParts> allParts)
    {
        var users = new Dictionary<Keys, PluginInfo>();

        foreach ((Keys key, PluginMethod method) in allParts.SelectMany(parts => parts.Events.Keys))
        {
            if (!users.TryAdd(key, method.Plugin))
                method.Plugin.Report(CreateKeyError(method, key, $"the plugin '{users[key].Id}' already uses this key"));
        }
    }

    public void Raise(GameEvent gameEvent, string name)
    {
        foreach ((OnAttribute attribute, PluginMethod method) in _handlers)
        {
            if (attribute.Event == gameEvent && (attribute.Only is null || attribute.Only == name))
                method.Run(gameEvent.ToString(), name);
        }
    }

    public void Update(float deltaSeconds)
    {
        foreach (PluginMethod method in _frameHandlers)
            method.Run("EveryFrame", deltaSeconds);
    }

    private static GameFileException CreateKeyError(PluginMethod method, Keys key, string problem) => method.CreateError($"OnKey(Keys.{key})", problem);

    private static string FindProblem(OnAttribute attribute, PluginMethod method)
    {
        bool hasName = attribute.Event is not (GameEvent.NewGame or GameEvent.Loaded or GameEvent.LineShown);

        if (method.FindActionProblem() is string problem)
            return problem;

        if (hasName ? !CanTakeOnly(method, typeof(string)) : method.Parameters.Length > 0)
            return hasName ? "the method can only take one text" : "the method can't take anything";

        return !hasName && attribute.Only is not null ? "this event has no name, so it can't have Only" : null;
    }

    private static bool CanTakeOnly(PluginMethod method, Type type)
    {
        return method.Parameters.Length == 0 || method.Parameters.Length == 1 && method.Parameters[0].ParameterType == type;
    }
}
