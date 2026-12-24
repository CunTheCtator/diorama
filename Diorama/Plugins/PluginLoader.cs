using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

namespace Diorama;

internal static class PluginLoader
{
    public static IReadOnlyList<Type> LoadTypes(GameFiles files)
    {
        List<Assembly> assemblies = files.GetFiles("plugins", ".dll")
            .Order(StringComparer.Ordinal)
            .Select(name => LoadAssembly(name, files.Read(name)))
            .ToList();

        if (LaunchOptions.GetValue(LaunchOptions.Plugins) is string path)
            assemblies.Add(LoadAssembly(Path.GetFileName(path), File.ReadAllBytes(path)));

        if (Assembly.GetEntryAssembly() is Assembly program)
            assemblies.Add(program);

        return assemblies.Distinct().SelectMany(GetTypes).ToArray();
    }

    public static bool IsPlugin(Type type)
    {
        return type.IsSubclassOf(typeof(Plugin)) && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) is not null;
    }

    private static Assembly LoadAssembly(string name, byte[] content)
    {
        try
        {
            return AssemblyLoadContext.Default.LoadFromStream(new MemoryStream(content));
        }
        catch (Exception exception) when (exception is BadImageFormatException or FileLoadException)
        {
            throw new GameFileException($"The plugin file '{name}' can't be loaded: {exception.Message}");
        }
    }

    private static IEnumerable<Type> GetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            throw new GameFileException(
                $"The plugin file '{assembly.GetName().Name}' can't be loaded: {exception.LoaderExceptions[0]?.Message}");
        }
    }

    public static Plugin Create(Type type)
    {
        try
        {
            return (Plugin)Activator.CreateInstance(type);
        }
        catch (TargetInvocationException exception)
        {
            throw new GameFileException($"The plugin '{type.Name}' can't start: {exception.InnerException?.Message}");
        }
    }
}
