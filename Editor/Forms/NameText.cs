using System.Text.RegularExpressions;

namespace Diorama.Editor;

public static class NameText
{
    private static readonly Regex InnerWord = new(@"(?<=[\p{Ll}\p{Nd}])\p{Lu}(?=\p{Ll}|$)");

    public static string ToTitle(string name)
    {
        string text = InnerWord.Replace(name.Replace('_', ' '), match => " " + match.Value.ToLowerInvariant());
        return char.ToUpperInvariant(text[0]) + text[1..];
    }
}
