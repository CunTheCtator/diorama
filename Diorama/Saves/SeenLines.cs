using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class SeenLines
{
    private readonly Dictionary<string, HashSet<string>> _keys = new();

    public IReadOnlyDictionary<string, HashSet<string>> Keys => _keys;

    public SeenLines()
    {
    }

    public SeenLines(IReadOnlyDictionary<string, object[]> savedLines, Script script)
    {
        foreach ((string label, object[] lines) in savedLines)
        {
            IEnumerable<string> keys = lines.Select(line => line is double position
                ? script.FindLineKey(new LineId(label, (int)position))
                : line as string);

            _keys[label] = keys.Where(key => key is not null).ToHashSet();
        }
    }

    public bool Contains(string label, string key) => _keys.TryGetValue(label, out HashSet<string> labelKeys) && labelKeys.Contains(key);

    public bool Add(string label, string key)
    {
        if (!_keys.TryGetValue(label, out HashSet<string> labelKeys))
        {
            labelKeys = new HashSet<string>();
            _keys.Add(label, labelKeys);
        }

        return labelKeys.Add(key);
    }
}
