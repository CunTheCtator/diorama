using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class PluginTextTag
{
    private readonly PluginHost _host;
    private readonly PluginMethod _method;
    private readonly PluginParameter[] _parameters;

    public string Name { get; }
    public bool IsEffect { get; }
    public PluginUsage Usage => new(Name, _parameters.Select(parameter => parameter.Describe()).ToArray(), Array.Empty<PluginValue>());

    private PluginTextTag(PluginHost host, PluginMethod method, string name, PluginData data)
    {
        _host = host;
        _method = method;
        Name = name;
        IsEffect = method.Parameters.FirstOrDefault()?.ParameterType == typeof(Letter);
        _parameters = method.Parameters.Skip(IsEffect ? 2 : 0)
            .Select(parameter => new PluginParameter(parameter, data) { Title = $"'{{{name}}}'" })
            .ToArray();
    }

    public static IReadOnlyList<PluginTextTag> FindAll(PluginHost host, PluginInfo plugin, PluginData data)
    {
        var tags = new List<PluginTextTag>();

        foreach ((TextTagAttribute attribute, MethodInfo info) in PluginMembers.FindMethods<TextTagAttribute>(plugin))
        {
            var tag = new PluginTextTag(host, new PluginMethod(host, plugin, info), attribute.Name, data);

            if (tag.FindProblem(info.ReturnType) is string problem)
                plugin.Report(tag.CreateError(problem));
            else
                tags.Add(tag);
        }

        return tags;
    }

    public GameFileException CreateError(string problem) => _method.CreateError($"TextTag(\"{Name}\")", problem);

    public void Check(string value, bool checksFiles) => Read(value, checksFiles);

    public object[] Read(string value, bool checksFiles = false)
    {
        if (_parameters.Length == 0)
            return value is null ? Array.Empty<object>() : throw new CommandException($"'{{{Name}}}' doesn't take a value.");

        if (!string.IsNullOrEmpty(value))
            return new[] { _parameters[0].Read(new[] { value }, checksFiles: checksFiles) };

        return _parameters[0].IsOption
            ? new[] { _parameters[0].DefaultValue }
            : throw new CommandException($"'{{{Name}}}' needs a value, like '{{{Name}={_parameters[0].FindChoices().FirstOrDefault() ?? _parameters[0].Name}}}'.");
    }

    public string GetText(string value)
    {
        object[] values = Read(value);
        string text = null;
        _host.RunOnLine(_method.Plugin.Instance, $"'{{{Name}}}'", () => text = (string)_method.Invoke(values));
        return text ?? "";
    }

    public void Apply(IReadOnlyList<Letter> letters, float time, object[] values)
    {
        object[] arguments = values.Prepend(time).Prepend(null).ToArray();

        _host.Run(new PluginCall(_method.Plugin.Instance, $"'{{{Name}}}'"), () =>
        {
            foreach (Letter letter in letters)
            {
                arguments[0] = letter;
                _method.Invoke(arguments);
            }
        });
    }

    private string FindProblem(Type returnType)
    {
        if (!TextTagParser.IsTagName(Name ?? ""))
            return "a tag's name can only have letters, digits and _, and starts with a small letter";

        if (_method.FindProblem() is string problem)
            return problem;

        if (IsEffect && returnType != typeof(void))
            return "a method that takes a Letter has to return void";

        if (IsEffect && _method.Parameters.ElementAtOrDefault(1)?.ParameterType != typeof(float))
            return "the method has to take a Letter and then the time as a float";

        if (!IsEffect && returnType != typeof(string))
            return "the method has to return a string, or take a Letter and the time to change how letters are drawn";

        if (_parameters.Length > 1)
            return "a tag can only have one value";

        if (_parameters.Any(parameter => parameter.IsArray || parameter.IsVariable))
            return $"'{_parameters[0].Name}' can't be an array or a Variable";

        return _parameters.Select(parameter => parameter.FindProblem()).FirstOrDefault(text => text is not null);
    }
}
