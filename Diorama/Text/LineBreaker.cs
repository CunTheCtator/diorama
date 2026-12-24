using System;
using System.Collections.Generic;

namespace Diorama;

public static class LineBreaker
{
    private const string NeverFirst = "、。，．・：；！？」』）】〉》〕］｝ー～…‥ぁぃぅぇぉっゃゅょァィゥェォッャュョ々";
    private const string NeverLast = "「『（【〈《〔［｛";

    public static IReadOnlyList<(int Start, int End)> Split(string text, float maxWidth, Func<int, int, float> measure)
    {
        var lines = new List<(int, int)>();
        int lineStart = 0;
        int lineEnd = 0;

        foreach (int next in FindBreaks(text))
        {
            if (next > lineEnd && lineEnd > lineStart && measure(lineStart, GetTextEnd(text, lineStart, next)) > maxWidth)
            {
                lines.Add((lineStart, lineEnd));
                lineStart = lineEnd;
            }

            while (measure(lineStart, GetTextEnd(text, lineStart, next)) > maxWidth)
            {
                int end = FindFittingEnd(text, lineStart, next, maxWidth, measure);

                if (end >= next)
                    break;

                lines.Add((lineStart, end));
                lineStart = end;
            }

            lineEnd = next;

            if (lineEnd > 0 && text[lineEnd - 1] == '\n')
            {
                lines.Add((lineStart, lineEnd));
                lineStart = lineEnd;
            }
        }

        if (lineEnd > lineStart || lines.Count == 0)
            lines.Add((lineStart, lineEnd));

        return lines;
    }

    private static IEnumerable<int> FindBreaks(string text)
    {
        for (int index = 1; index < text.Length; index++)
        {
            if (CanBreakBetween(text[index - 1], text[index]))
                yield return index;
        }

        yield return text.Length;
    }

    private static bool CanBreakBetween(char left, char right)
    {
        if (left == '\n')
            return true;

        if (char.IsWhiteSpace(right))
            return right == '\n';

        return char.IsWhiteSpace(left) ||
            (IsEastAsian(left) || IsEastAsian(right)) && !NeverFirst.Contains(right) && !NeverLast.Contains(left);
    }

    private static bool IsEastAsian(char character)
    {
        return character is >= '\u2e80' and <= '\u9fff' or >= '\uf900' and <= '\ufaff' or >= '\uff00' and <= '\uffef';
    }

    private static int GetTextEnd(string text, int start, int end)
    {
        while (end > start && char.IsWhiteSpace(text[end - 1]))
            end--;

        return end;
    }

    private static int FindFittingEnd(string text, int start, int end, float maxWidth, Func<int, int, float> measure)
    {
        int fitting = start + 1;

        while (fitting < end && measure(start, fitting + 1) <= maxWidth)
            fitting++;

        if (fitting < end && char.IsLowSurrogate(text[fitting]))
            fitting += fitting > start + 1 ? -1 : 1;

        return fitting;
    }
}
