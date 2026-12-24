using System;
using System.Globalization;

namespace Diorama;

public static class ScriptValue
{
    public static double ToNumber(object value, string operation)
    {
        return value is double number
            ? number
            : throw new CommandException($"'{operation}' needs a number, but got {Describe(value)}.");
    }

    public static bool ToBool(object value, string operation)
    {
        return value is bool flag
            ? flag
            : throw new CommandException($"'{operation}' needs true or false, but got {Describe(value)}.");
    }

    public static object CheckNumber(double number, string operation)
    {
        return double.IsFinite(number)
            ? number
            : throw new CommandException($"'{operation}' has no valid result with these numbers.");
    }

    public static string ToText(object value) => value switch
    {
        double number => Math.Round(number, 10).ToString("0.##########", CultureInfo.InvariantCulture),
        bool flag => flag ? "true" : "false",
        _ => (string)value
    };

    public static string ToScriptName(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    public static string Describe(object value) => value is string text ? $"\"{text}\"" : ToText(value);
}
