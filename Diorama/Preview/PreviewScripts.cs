using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class PreviewScripts
{
    private readonly Dictionary<string, ParsedFile> _files = new();

    public void Read(IReadOnlyDictionary<string, string> texts)
    {
        foreach (string removed in _files.Keys.Where(name => !texts.ContainsKey(name)).ToArray())
            _files.Remove(removed);

        foreach ((string name, string text) in texts.Where(file => file.Key.EndsWith(".dio")))
        {
            if (_files.GetValueOrDefault(name) is not ParsedFile file || file.Text != text)
                _files[name] = Parse(name, text);
        }
    }

    public Script CreateScript()
    {
        return new Script(_files
            .OrderBy(file => file.Key, StringComparer.Ordinal)
            .SelectMany(file => file.Value.Labels)
            .DistinctBy(label => label.Name));
    }

    public IReadOnlyList<Label> GetLabels(string fileName)
    {
        if (_files.GetValueOrDefault(fileName) is not ParsedFile file)
            throw new GameFileException($"'{fileName}' doesn't exist.");

        return file.Problem is null ? file.Labels : throw file.Problem;
    }

    private ParsedFile Parse(string name, string text)
    {
        try
        {
            return new ParsedFile(text, Parser.Parse(text, name), null);
        }
        catch (GameFileException exception)
        {
            return new ParsedFile(text, _files.GetValueOrDefault(name)?.Labels ?? Array.Empty<Label>(), exception);
        }
    }

    private sealed record ParsedFile(string Text, IReadOnlyList<Label> Labels, GameFileException Problem);
}
