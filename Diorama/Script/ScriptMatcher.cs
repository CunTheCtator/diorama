using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public static class ScriptMatcher
{
    public static LineId? Find(Script oldScript, Script newScript, LineId id)
    {
        if (!newScript.Labels.TryGetValue(id.Label, out Label label))
            throw new SaveException($"The label '{id.Label}' doesn't exist anymore.");

        if (id.Position == LineId.LabelStart)
            return id;

        return FindByHash(oldScript.Labels[id.Label].GetLineHashes(), id.Position, label)?.Id;
    }

    public static LineMatch Find(SaveData save, Script script)
    {
        if (!script.Labels.TryGetValue(save.Label, out Label label))
            throw CreateVersionError();

        LineMatch match = save.LabelLines.ContainsKey(save.Position)
            ? FindByHash(save.LabelLines, save.Position, label)
            : FindByText(save, label);

        return match ?? new LineMatch(new LineId(label.Name, LineId.LabelStart), false);
    }

    private static LineMatch FindByHash(IReadOnlyDictionary<int, string> oldLines, int position, Label label)
    {
        KeyValuePair<int, string>[] oldOrder = oldLines.OrderBy(line => line.Key).ToArray();
        KeyValuePair<int, string>[] newOrder = label.GetLineHashes().OrderBy(line => line.Key).ToArray();

        if (newOrder.Length == 0)
            return null;

        int wantedIndex = Array.FindIndex(oldOrder, line => line.Key == position);
        int index = FindMatch(
            oldOrder.Select(line => line.Value).ToArray(),
            newOrder.Select(line => line.Value).ToArray(),
            wantedIndex
        );

        return new LineMatch(
            new LineId(label.Name, newOrder[index].Key),
            newOrder[index].Value == oldOrder[wantedIndex].Value
        );
    }

    private static LineMatch FindByText(SaveData save, Label label)
    {
        Statement[] lines = label.GetLines().ToArray();
        Statement saved = lines.FirstOrDefault(line => line.Id.Position == save.Position);

        if (saved is not null && CanBe(saved, save.Line))
            return new LineMatch(saved.Id, true);

        Statement nearest = lines
            .Where(line => HasText(line, save.Line))
            .MinBy(line => Math.Abs(line.Id.Position - save.Position));

        return nearest is null ? throw CreateVersionError() : new LineMatch(nearest.Id, true);
    }

    private static bool CanBe(Statement statement, SavedLine line)
    {
        return statement is MenuStatement
            || HasText(statement, line)
            || TextFormatter.FindVariables(SavedLine.From(statement).Text).Any();
    }

    private static bool HasText(Statement statement, SavedLine line)
    {
        return line is not null
            && SavedLine.From(statement) is SavedLine current
            && (current.Speaker, current.Text) == (line.Speaker, line.Text);
    }

    private static int FindMatch(string[] oldLines, string[] newLines, int wantedIndex)
    {
        int shorterLength = Math.Min(oldLines.Length, newLines.Length);
        int sameAtStart = 0;
        int sameAtEnd = 0;

        while (sameAtStart < shorterLength && oldLines[sameAtStart] == newLines[sameAtStart])
            sameAtStart++;

        while (sameAtEnd < shorterLength - sameAtStart && oldLines[^(sameAtEnd + 1)] == newLines[^(sameAtEnd + 1)])
            sameAtEnd++;

        if (wantedIndex < sameAtStart)
            return wantedIndex;

        if (wantedIndex >= oldLines.Length - sameAtEnd)
            return wantedIndex + newLines.Length - oldLines.Length;

        int index = FindChangedMatch(
            oldLines[sameAtStart..^sameAtEnd],
            newLines[sameAtStart..^sameAtEnd],
            wantedIndex - sameAtStart
        );

        return Math.Min(sameAtStart + index, newLines.Length - 1);
    }

    private static int FindChangedMatch(string[] oldLines, string[] newLines, int wantedIndex)
    {
        int[,] matchCounts = CountMatches(oldLines, newLines);
        int oldIndex = 0;
        int newIndex = 0;
        int lastOldMatch = -1;
        int lastNewMatch = -1;

        while (oldIndex < oldLines.Length && newIndex < newLines.Length)
        {
            if (oldLines[oldIndex] == newLines[newIndex])
            {
                if (oldIndex == wantedIndex)
                    return newIndex;

                if (oldIndex > wantedIndex)
                    break;

                lastOldMatch = oldIndex++;
                lastNewMatch = newIndex++;
            }
            else if (matchCounts[oldIndex + 1, newIndex] >= matchCounts[oldIndex, newIndex + 1])
            {
                oldIndex++;
            }
            else
            {
                newIndex++;
            }
        }

        int nextNewMatch = oldIndex < oldLines.Length ? newIndex : newLines.Length;
        int expected = Math.Min(lastNewMatch + wantedIndex - lastOldMatch, nextNewMatch - 1);

        return expected > lastNewMatch ? expected : nextNewMatch;
    }

    private static int[,] CountMatches(string[] oldLines, string[] newLines)
    {
        var counts = new int[oldLines.Length + 1, newLines.Length + 1];

        for (int oldIndex = oldLines.Length - 1; oldIndex >= 0; oldIndex--)
        {
            for (int newIndex = newLines.Length - 1; newIndex >= 0; newIndex--)
            {
                counts[oldIndex, newIndex] = oldLines[oldIndex] == newLines[newIndex]
                    ? counts[oldIndex + 1, newIndex + 1] + 1
                    : Math.Max(counts[oldIndex + 1, newIndex], counts[oldIndex, newIndex + 1]);
            }
        }

        return counts;
    }

    private static SaveException CreateVersionError() => new("This save was made with a different version of the script.");
}
