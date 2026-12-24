using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Diorama;

public sealed class ScriptReader
{
    private const string Extension = ".dio";

    private static readonly Regex LabelStart = new(@"^\s*@label\s+([\p{L}\p{Nd}_]+)");
    private static readonly Regex Jump = new(@"@jump\s+([\p{L}\p{Nd}_]+)");
    private static readonly Regex Variable = new(@"\$([\p{L}_][\p{L}\p{Nd}_]*)");

    private readonly Dictionary<string, Label> _labels = new();
    private readonly List<GameFileException> _problems = new();
    private readonly HashSet<string> _unreadLabels = new();
    private readonly HashSet<string> _unreadJumps = new();
    private readonly HashSet<string> _unreadVariables = new();

    public IReadOnlyCollection<Label> Labels => _labels.Values;
    public IReadOnlyList<GameFileException> Problems => _problems;
    public IReadOnlySet<string> UnreadLabels => _unreadLabels;
    public IReadOnlySet<string> UnreadJumps => _unreadJumps;
    public IReadOnlySet<string> UnreadVariables => _unreadVariables;

    public ScriptReader(GameFiles files)
    {
        foreach (string name in files.GetFiles("", Extension).Order(StringComparer.Ordinal))
            Read(files.ReadText(name), name);
    }

    private void Read(string text, string fileName)
    {
        try
        {
            Add(Parser.Parse(text, fileName));
        }
        catch (ScriptException exception)
        {
            _problems.Add(exception);
            ReadSections(text.ReplaceLineEndings("\n").Split('\n'), fileName, exception.Line);
        }
    }

    private void ReadSections(string[] lines, string fileName, int problemLine)
    {
        int[] starts = Enumerable.Range(0, lines.Length).Where(index => index == 0 || LabelStart.IsMatch(lines[index])).ToArray();

        for (int index = 0; index < starts.Length; index++)
        {
            int start = starts[index];
            string[] section = lines[start..(index + 1 < starts.Length ? starts[index + 1] : lines.Length)];

            try
            {
                Add(Parser.Parse(string.Join('\n', section), fileName, start + 1));
            }
            catch (ScriptException exception)
            {
                if (start + 1 > problemLine)
                    _problems.Add(exception);

                RememberUnread(section);
            }
        }
    }

    private void RememberUnread(IEnumerable<string> lines)
    {
        foreach (string line in lines)
        {
            _unreadLabels.UnionWith(FindNames(LabelStart, line));
            _unreadJumps.UnionWith(FindNames(Jump, line));
            _unreadVariables.UnionWith(FindNames(Variable, line));
        }
    }

    private static IEnumerable<string> FindNames(Regex pattern, string line)
    {
        return pattern.Matches(line).Select(match => match.Groups[1].Value);
    }

    private void Add(IEnumerable<Label> labels)
    {
        foreach (Label label in labels)
        {
            if (!_labels.TryAdd(label.Name, label))
                _problems.Add(Script.CreateDuplicateProblem(label, _labels[label.Name]));
        }
    }
}
