using System.Globalization;
using System.Text.RegularExpressions;

namespace Diorama.Editor;

public sealed record Problem(string FileName, int Line, string Message)
{
    private static readonly Regex Location = new(@"^(?<file>[^,]+\.(?:c?dio|cs))(?:, line (?<line>\d+))?: (?<message>.+)$", RegexOptions.Singleline);

    public static Problem Parse(string text)
    {
        return Location.Match(text) is { Success: true } match
            ? new Problem(
                match.Groups["file"].Value,
                match.Groups["line"].Success ? int.Parse(match.Groups["line"].Value, CultureInfo.InvariantCulture) : 0,
                match.Groups["message"].Value)
            : new Problem(null, 0, text);
    }

    public override string ToString() => FileName is null ? Message : Line == 0 ? $"{FileName}: {Message}" : $"{FileName}, line {Line}: {Message}";
}
