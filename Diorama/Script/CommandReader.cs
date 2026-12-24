using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Diorama;

public static class CommandReader
{
    public static void CheckUsage(
        CommandStatement command,
        int minArguments,
        int maxArguments,
        string example,
        params string[] keywords)
    {
        if (command.Arguments.Count < minArguments || command.Arguments.Count > maxArguments)
            throw new CommandException($"'@{command.Name}' should look like '{example}'.");

        foreach (string keyword in command.Keywords.Keys)
        {
            if (!keywords.Contains(keyword))
                throw new CommandException($"'@{command.Name}' doesn't have a '#{keyword}' option.");
        }
    }

    public static string GetText(CommandStatement command, string keyword)
    {
        if (!command.Keywords.TryGetValue(keyword, out IReadOnlyList<string> values))
            return null;

        return values.Count == 1 ? values[0] : throw new CommandException($"'#{keyword}' needs exactly one value.");
    }

    public static float? GetNumber(CommandStatement command, string keyword, float min, float max)
    {
        if (GetText(command, keyword) is not string text)
            return null;

        return ParseNumber(text) is float number && number >= min && number <= max
            ? number
            : throw new CommandException(FormattableString.Invariant($"'#{keyword}' needs a number from {min} to {max}."));
    }

    public static Easing GetEasing(CommandStatement command) => GetText(command, "ease") switch
    {
        null or "smooth" => Easing.Smooth,
        "linear" => Easing.Linear,
        "in" => Easing.In,
        "out" => Easing.Out,
        _ => throw new CommandException("'#ease' needs one of: smooth, linear, in, out.")
    };

    public static float? ParseNumber(string text)
    {
        return float.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out float number)
            ? number
            : null;
    }
}
