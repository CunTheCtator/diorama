using System;
using System.Linq;

namespace Diorama;

public static class LaunchOptions
{
    public const string Play = "--play";
    public const string Check = "--check";
    public const string Preview = "--preview";
    public const string Label = "--label";
    public const string Values = "--values";
    public const string Game = "--game";
    public const string Plugins = "--plugins";

    private static readonly string[] Arguments = Environment.GetCommandLineArgs();

    public static bool Has(string name) => Arguments.Contains(name);

    public static string GetValue(string name)
    {
        int index = Array.IndexOf(Arguments, name);
        return index >= 0 ? Arguments.ElementAtOrDefault(index + 1) : null;
    }
}
