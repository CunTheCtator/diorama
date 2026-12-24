using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class TextTagRegistry
{
    private readonly Dictionary<string, PluginTextTag> _tags = new();
    private readonly HashSet<string> _unknownTags = new();

    public bool HasEffects => _tags.Values.Any(tag => tag.IsEffect);
    public bool MovesText { get; set; } = true;

    internal double Time { get; private set; }

    public void RegisterUnknown(string name) => _unknownTags.Add(name);

    public string Expand(string text) => Expand(text, Array.Empty<string>());

    internal bool TryRegister(PluginTextTag tag) => !TextTagParser.IsBuiltIn(tag.Name) && _tags.TryAdd(tag.Name, tag);

    internal void Clear() => _tags.Clear();

    internal void Update(float deltaSeconds) => Time += deltaSeconds;

    internal PluginTextTag Find(string name) => _tags.GetValueOrDefault(name);

    internal bool IsUnknown(string name) => _unknownTags.Contains(name) && !_tags.ContainsKey(name);

    private string Expand(string text, IReadOnlyCollection<string> outerTags)
    {
        if (_tags.Count == 0 || string.IsNullOrEmpty(text))
            return text;

        return TextTagParser.ReplaceTags(text, (name, value) =>
        {
            if (Find(name) is not PluginTextTag tag)
                return null;

            if (tag.IsEffect)
            {
                tag.Check(value, checksFiles: false);
                return null;
            }

            if (outerTags.Contains(name))
                throw new CommandException($"The text of '{{{name}}}' has '{{{name}}}' in it again.");

            string replacement = Expand(tag.GetText(value), outerTags.Append(name).ToArray());

            return TextTagParser.FindProblem(replacement, this) is string problem
                ? throw new CommandException($"The text of '{{{name}}}' has a mistake: {problem}")
                : replacement;
        });
    }
}
