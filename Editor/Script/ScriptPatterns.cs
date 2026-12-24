using System.Text.RegularExpressions;

namespace Diorama.Editor;

public static class ScriptPatterns
{
    public static readonly Regex Label = new(@"^[ \t]*@label\s+([\p{L}\p{Nd}_]+)", RegexOptions.Multiline);
    public static readonly Regex Jump = new(@"@jump[ \t]+([\p{L}\p{Nd}_]+)");
}
