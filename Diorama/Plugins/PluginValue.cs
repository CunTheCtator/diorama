using System.Collections.Generic;

namespace Diorama;

public sealed class PluginValue
{
    private readonly PluginParameter _parameter;

    public string Name => _parameter.Name;
    public PluginValueKind Kind => _parameter.Kind;
    public bool IsList => _parameter.IsArray;
    public bool IsCharacter => _parameter.IsCharacter;
    public bool IsOptional { get; }
    public string DefaultText { get; }
    public double? Minimum => _parameter.Range?.Min;
    public double? Maximum => _parameter.Range?.Max;
    public string Directory => _parameter.Directory;
    public string RecordFile => _parameter.RecordFile;
    public IReadOnlyList<string> Choices => _parameter.FindChoices();
    public string Shape => $"{Name}|{Kind}|{IsList}|{IsOptional}|{DefaultText}|{Minimum}|{Maximum}|{Directory}|{RecordFile}";

    internal PluginValue(PluginParameter parameter, bool isOptional, string defaultText)
    {
        _parameter = parameter;
        IsOptional = isOptional;
        DefaultText = defaultText;
    }

    public string FindProblem(string text)
    {
        try
        {
            _parameter.ReadSetting(text, checksFiles: true);
            return null;
        }
        catch (CommandException exception)
        {
            return exception.Message;
        }
    }
}
