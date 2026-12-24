using System.Collections.Generic;

namespace Diorama;

internal sealed class LetterEffect
{
    private readonly PluginTextTag _tag;
    private readonly TextTagRegistry _tags;
    private readonly object[] _values;
    private readonly double _startTime;

    public bool IsActive => _tags.MovesText;

    public LetterEffect(PluginTextTag tag, TextTagRegistry tags, object[] values)
    {
        _tag = tag;
        _tags = tags;
        _values = values;
        _startTime = tags.Time;
    }

    public void Apply(IReadOnlyList<Letter> letters)
    {
        for (int index = 0; index < letters.Count; index++)
            letters[index].Index = index;

        _tag.Apply(letters, (float)(_tags.Time - _startTime), _values);
    }
}
