using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class PluginReplacements
{
    private readonly Dictionary<BuiltInScreen, ConstructorInfo> _constructors = new();

    public static bool IsReplacement(Type type) => type.GetCustomAttributes<ReplacesAttribute>().Any();

    public static (PluginReplacements Replacements, IReadOnlyList<PluginUseException> Problems) Find(
        IEnumerable<Type> screens, IReadOnlyCollection<Type> plugins, bool hasAllPlugins = true)
    {
        var replacements = new PluginReplacements();
        var problems = new List<PluginUseException>();

        foreach (Type screen in screens)
        {
            foreach (ReplacesAttribute attribute in screen.GetCustomAttributes<ReplacesAttribute>())
            {
                if (replacements.Add(attribute.Screen, screen, plugins, hasAllPlugins) is string problem)
                    problems.Add(new PluginUseException(screen, $"[Replaces(BuiltInScreen.{attribute.Screen})] can't be used on '{screen.Name}': {problem}."));
            }
        }

        return (replacements, problems);
    }

    public Type FindType(BuiltInScreen screen) => _constructors.GetValueOrDefault(screen)?.DeclaringType;

    public object[] FindArguments(BuiltInScreen screen, IReadOnlyList<Plugin> plugins)
    {
        return _constructors[screen].GetParameters()
            .Select(parameter => plugins.First(plugin => parameter.ParameterType.IsInstanceOfType(plugin)))
            .ToArray<object>();
    }

    public PluginScreen Create(BuiltInScreen screen, object[] arguments)
    {
        var created = (PluginScreen)_constructors[screen].Invoke(BindingFlags.DoNotWrapExceptions, null, arguments, null);
        created.Replaced = screen;
        return created;
    }

    private string Add(BuiltInScreen replaced, Type screen, IReadOnlyCollection<Type> plugins, bool hasAllPlugins)
    {
        if (!screen.IsSubclassOf(typeof(PluginScreen)))
            return "the class has to inherit from PluginScreen";

        if (screen.IsAbstract || screen.IsGenericType)
            return "the class can't be abstract or generic";

        ConstructorInfo[] constructors = screen.GetConstructors();
        Type[] needed = constructors.SelectMany(constructor => constructor.GetParameters()).Select(parameter => parameter.ParameterType).ToArray();

        if (constructors.Length != 1 || !needed.All(type => type.IsSubclassOf(typeof(Plugin))))
            return "the class needs one public constructor that takes nothing, or only plugins";

        if (hasAllPlugins && needed.FirstOrDefault(type => !plugins.Any(type.IsAssignableFrom)) is Type missing)
            return $"it needs the plugin {missing.Name}, which this novel doesn't have";

        return _constructors.TryAdd(replaced, constructors[0]) ? null : $"'{FindType(replaced).Name}' already replaces this screen";
    }
}
