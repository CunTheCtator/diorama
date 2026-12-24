using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class Script
{
    private readonly Dictionary<string, Label> _labels = new();
    private readonly Lazy<IReadOnlyDictionary<LineId, string>> _lineKeys;

    public IReadOnlyDictionary<string, Label> Labels => _labels;

    public Script(IEnumerable<Label> labels, RenamedCharacters renamedCharacters = null)
    {
        _lineKeys = new Lazy<IReadOnlyDictionary<LineId, string>>(CreateLineKeys);

        foreach (Label label in labels)
        {
            if (_labels.TryGetValue(label.Name, out Label existing))
                throw CreateDuplicateProblem(label, existing);

            _labels.Add(label.Name, renamedCharacters is { IsEmpty: false } ? label with { RenamedCharacters = renamedCharacters } : label);
        }
    }

    internal static ScriptException CreateDuplicateProblem(Label label, Label existing)
    {
        return new ScriptException(
            label.FileName,
            label.Line,
            $"Label '{label.Name}' already exists in {existing.FileName}, line {existing.Line}."
        );
    }

    public string FindChoiceKey(string label, MenuChoice choice)
    {
        IEnumerable<MenuChoice> earlier = Labels[label].GetLines()
            .OfType<MenuStatement>()
            .SelectMany(menu => menu.Choices)
            .TakeWhile(other => !ReferenceEquals(other, choice));

        return $"{LineHash.Get(choice)}:{earlier.Count(other => other.Text == choice.Text)}";
    }

    public string FindLineKey(LineId id) => _lineKeys.Value.GetValueOrDefault(id);

    private IReadOnlyDictionary<LineId, string> CreateLineKeys()
    {
        var keys = new Dictionary<LineId, string>();

        foreach (Label label in _labels.Values)
        {
            foreach (IGrouping<string, KeyValuePair<int, string>> sameLines in label.GetLineHashes().GroupBy(line => line.Value))
            {
                int count = 0;

                foreach (int position in sameLines.Select(line => line.Key).Order())
                {
                    count++;
                    keys.Add(new LineId(label.Name, position), count == 1 ? sameLines.Key : $"{sameLines.Key}#{count}");
                }
            }
        }

        return keys;
    }
}
