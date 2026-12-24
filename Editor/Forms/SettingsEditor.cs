using System;
using System.Collections.Generic;
using System.Linq;
using AvaloniaEdit.Document;

namespace Diorama.Editor;

public sealed class SettingsEditor
{
    private const string Indentation = "    ";

    private static readonly TimeSpan LongestPauseInUndoStep = TimeSpan.FromSeconds(1);

    private readonly NovelFile _file;
    private DateTime _lastChange;

    private TextDocument Document => _file.Document;
    private string NewLine => _file.Text.Contains("\r\n") ? "\r\n" : "\n";

    public SettingsEditor(NovelFile file)
    {
        _file = file;
    }

    public SettingsFile Parse() => SettingsFile.Parse(_file.Text.ReplaceLineEndings("\n").Split('\n'), _file.Name);

    public SettingsFile ParseWithout(string blockName, string key)
    {
        string[] lines = _file.Text.ReplaceLineEndings("\n").Split('\n');

        if (Find(blockName)?.Entries.GetValueOrDefault(key) is SettingsEntry entry)
            lines[entry.Line - 1] = "";

        return SettingsFile.Parse(lines, _file.Name);
    }

    public void Set(string blockName, string key, string value, string defaultValue = null, bool? isQuoted = null)
    {
        SettingsBlock block = Find(blockName);
        string text = Format(value ?? "", isQuoted == true);

        if (block is null)
        {
            if (value != defaultValue)
                AddBlock(blockName, $"{FormatKey(key)} {text}");

            return;
        }

        Change($"{blockName}.{key}", () =>
        {
            if (!block.Entries.TryGetValue(key, out SettingsEntry entry))
            {
                if (value != defaultValue)
                    InsertLine(block, $"{FormatKey(key)} {text}");
            }
            else if (value is null || value == defaultValue && !HasComment(entry))
            {
                RemoveLine(entry);
            }
            else if (value != entry.Value || isQuoted is bool needsQuotes && needsQuotes != entry.IsQuoted)
            {
                int start = Document.GetLineByNumber(entry.Line).Offset + entry.ValueColumn;
                Document.Replace(start, entry.ValueLength, isQuoted is null && entry.IsQuoted ? Format(value, true) : text);
            }
        });
    }

    public void Remove(string blockName, string key)
    {
        SettingsEntry entry = Find(blockName).Entries[key];
        Change($"remove {blockName}.{key}", () => RemoveLine(entry));
    }

    public void SetAll(string blockName, IReadOnlyList<(string Key, string Value)> settings, string undoName)
    {
        SettingsBlock block = Find(blockName);

        if (block is null)
        {
            if (settings.Count > 0)
                AddBlock(blockName, settings.Select(setting => $"{FormatKey(setting.Key)} {Format(setting.Value, true)}").ToArray());

            return;
        }

        string oldText = GetContent(block, out int start);
        string newText = string.Concat(ReplaceSettings(block, settings).Select(line => line + NewLine));
        int sameAtStart = oldText.Zip(newText).TakeWhile(pair => pair.First == pair.Second).Count();
        int sameAtEnd = oldText[sameAtStart..].Reverse().Zip(newText[sameAtStart..].Reverse()).TakeWhile(pair => pair.First == pair.Second).Count();

        if (oldText != newText)
            Change(undoName, () => Document.Replace(start + sameAtStart, oldText.Length - sameAtStart - sameAtEnd, newText[sameAtStart..^sameAtEnd]));
    }

    public void AddBlock(string name, params string[] settings)
    {
        string separator = FinishLastLine();

        if (_file.Text.Trim().Length > 0)
            separator += NewLine;

        IEnumerable<string> lines = settings.Select(setting => Indentation + setting).Prepend($"{name} {{").Append("}");
        Change($"add {name}", () => Document.Insert(Document.TextLength, separator + string.Concat(lines.Select(line => line + NewLine))));
    }

    public void RemoveBlock(string name)
    {
        SettingsBlock block = Parse().Blocks[name];
        int firstLine = block.Line;
        int lastLine = block.EndLine;

        if (firstLine > 1 && IsEmpty(firstLine - 1))
            firstLine--;
        else if (lastLine < Document.LineCount && IsEmpty(lastLine + 1))
            lastLine++;

        int start = Document.GetLineByNumber(firstLine).Offset;
        DocumentLine last = Document.GetLineByNumber(lastLine);
        Change($"remove {name}", () => Document.Remove(start, last.Offset + last.TotalLength - start));
    }

    public void Change(string name, Action change)
    {
        UndoStack undoStack = Document.UndoStack;

        if (Equals(undoStack.LastGroupDescriptor, name) && DateTime.UtcNow - _lastChange < LongestPauseInUndoStep)
            undoStack.StartContinuedUndoGroup(name);
        else
            undoStack.StartUndoGroup(name);

        try
        {
            using (Document.RunUpdate())
                change();
        }
        finally
        {
            undoStack.EndUndoGroup();
        }

        _lastChange = DateTime.UtcNow;
    }

    private string GetContent(SettingsBlock block, out int start)
    {
        DocumentLine firstLine = Document.GetLineByNumber(block.Line);
        start = firstLine.Offset + firstLine.TotalLength;
        return Document.GetText(start, Document.GetLineByNumber(block.EndLine).Offset - start);
    }

    private IEnumerable<string> ReplaceSettings(SettingsBlock block, IReadOnlyList<(string Key, string Value)> settings)
    {
        string indentation = GetIndentation(block);
        var newLines = new Queue<string>(settings.Select(setting => CreateLine(block, setting.Key, setting.Value, indentation)));
        HashSet<int> settingLines = block.Entries.Values.Select(entry => entry.Line).ToHashSet();
        int lastSettingLine = settingLines.DefaultIfEmpty(block.EndLine - 1).Max();

        for (int number = block.Line + 1; number < block.EndLine; number++)
        {
            if (!settingLines.Contains(number))
                yield return Document.GetText(Document.GetLineByNumber(number));
            else if (newLines.TryDequeue(out string line))
                yield return line;

            while (number == lastSettingLine && newLines.TryDequeue(out string line))
                yield return line;
        }

        while (newLines.TryDequeue(out string line))
            yield return line;
    }

    private string CreateLine(SettingsBlock block, string key, string value, string indentation)
    {
        if (!block.Entries.TryGetValue(key, out SettingsEntry entry))
            return $"{indentation}{FormatKey(key)} {Format(value, true)}";

        string line = Document.GetText(Document.GetLineByNumber(entry.Line));
        return value == entry.Value ? line : line[..entry.ValueColumn] + Format(value, true) + line[(entry.ValueColumn + entry.ValueLength)..];
    }

    private SettingsBlock Find(string name)
    {
        SettingsFile settings = Parse();
        return name is null ? settings.Root : settings.Blocks.GetValueOrDefault(name);
    }

    private void RemoveLine(SettingsEntry entry)
    {
        DocumentLine line = Document.GetLineByNumber(entry.Line);
        Document.Remove(line.Offset, line.TotalLength);
    }

    private void InsertLine(SettingsBlock block, string text)
    {
        if (block.EndLine == 0)
        {
            InsertOutsideBlocks(block, text);
            return;
        }

        Document.Insert(Document.GetLineByNumber(block.EndLine).Offset, GetIndentation(block) + text + NewLine);
    }

    private string GetIndentation(SettingsBlock block)
    {
        if (block.Entries.Count == 0)
            return Indentation;

        string line = Document.GetText(Document.GetLineByNumber(block.Entries.Values.Max(entry => entry.Line)));
        return line[..^line.TrimStart().Length];
    }

    private void InsertOutsideBlocks(SettingsBlock root, string text)
    {
        int lastLine = root.Entries.Values.Select(entry => entry.Line).DefaultIfEmpty().Max();

        if (lastLine == 0)
        {
            if (Parse().Blocks.Count > 0)
                Document.Insert(0, text + NewLine);
            else
                Document.Insert(Document.TextLength, FinishLastLine() + text + NewLine);

            return;
        }

        DocumentLine line = Document.GetLineByNumber(lastLine);
        Document.Insert(line.EndOffset, NewLine + text);
    }

    private string FinishLastLine() => _file.Text.Length == 0 || _file.Text.EndsWith('\n') ? "" : NewLine;

    private bool HasComment(SettingsEntry entry)
    {
        string line = Document.GetText(Document.GetLineByNumber(entry.Line));
        return line[(entry.ValueColumn + entry.ValueLength)..].Trim().Length > 0;
    }

    private bool IsEmpty(int line) => string.IsNullOrWhiteSpace(Document.GetText(Document.GetLineByNumber(line)));

    private static string FormatKey(string key)
    {
        return key.StartsWith("//") || key.Any(character => char.IsWhiteSpace(character) || character is '{' or '}') ? $"\"{key}\"" : key;
    }

    private static string Format(string value, bool isQuoted)
    {
        bool needsQuotes = value.Length == 0 || value.Contains("//") || value.Any(character => char.IsWhiteSpace(character) || character is '{' or '}');
        return isQuoted || needsQuotes ? $"\"{value}\"" : value;
    }
}
