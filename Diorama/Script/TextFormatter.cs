using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Diorama;

public static class TextFormatter
{
    private static readonly Regex VariablePattern = new(@"\[([\p{L}_][\p{L}\p{Nd}_]*)\]");

    public static string Format(string text, VariableStore variables)
    {
        return VariablePattern.Replace(text, match =>
            TextTagParser.Escape(ScriptValue.ToText(variables.Get(match.Groups[1].Value))));
    }

    public static IEnumerable<string> FindVariables(string text)
    {
        return VariablePattern.Matches(text).Select(match => match.Groups[1].Value);
    }
}
