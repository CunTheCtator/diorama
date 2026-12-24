using System;
using System.Collections.Generic;
using System.Linq;
using AvaloniaEdit.Document;

namespace Diorama.Editor;

public static class ScriptSearch
{
    private const int MaxLeadingLength = 14;

    public static IReadOnlyList<SearchResult> Find(NovelFolder novel, string text)
    {
        return novel.Files
            .Where(file => file.IsScript)
            .SelectMany(file => Find(file, text))
            .ToArray();
    }

    private static IEnumerable<SearchResult> Find(NovelFile file, string text)
    {
        string content = file.Text;
        int offset = content.IndexOf(text, StringComparison.OrdinalIgnoreCase);

        while (offset >= 0)
        {
            DocumentLine line = file.Document.GetLineByOffset(offset);
            int end = Math.Min(offset + text.Length, line.EndOffset);
            string before = content[line.Offset..offset].TrimStart();

            yield return new SearchResult(
                file.Name,
                line.LineNumber,
                offset,
                end - offset,
                before.Length > MaxLeadingLength ? $"\u2026{before[^MaxLeadingLength..]}" : before,
                content[offset..end],
                content[end..line.EndOffset].TrimEnd()
            );

            offset = line.EndOffset < content.Length ? content.IndexOf(text, line.EndOffset, StringComparison.OrdinalIgnoreCase) : -1;
        }
    }
}
