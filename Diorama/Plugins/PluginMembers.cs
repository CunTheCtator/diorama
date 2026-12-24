using System;
using System.Collections.Generic;
using System.Reflection;

namespace Diorama;

internal static class PluginMembers
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static IEnumerable<(T Attribute, FieldInfo Field)> FindFields<T>(PluginInfo plugin) where T : Attribute
    {
        for (Type type = plugin.Type; type != typeof(Plugin); type = type.BaseType)
        {
            foreach (FieldInfo field in type.GetFields(All | BindingFlags.DeclaredOnly))
            {
                if (field.GetCustomAttribute<T>() is T attribute)
                    yield return (attribute, field);
            }
        }
    }

    public static IEnumerable<(T Attribute, MethodInfo Method)> FindMethods<T>(PluginInfo plugin) where T : Attribute
    {
        foreach (MethodInfo method in plugin.Type.GetMethods(All))
        {
            foreach (T attribute in method.GetCustomAttributes<T>())
                yield return (attribute, method);
        }
    }

    public static IEnumerable<(T Attribute, PropertyInfo Property)> FindProperties<T>(PluginInfo plugin) where T : Attribute
    {
        foreach (PropertyInfo property in plugin.Type.GetProperties(All))
        {
            if (property.GetCustomAttribute<T>() is T attribute)
                yield return (attribute, property);
        }
    }

    public static PropertyInfo FindProperty(PluginInfo plugin, string name) => plugin.Type.GetProperty(name, All);

    public static GameFileException CreateError(PluginInfo plugin, string attribute, MemberInfo member, string problem)
    {
        return new PluginUseException(member, $"The plugin '{plugin.Id}' can't use [{attribute}] on '{member.Name}': {problem}.");
    }
}
