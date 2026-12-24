using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class PluginOption
{
    private readonly PluginHost _host;
    private readonly PluginMethod _method;
    private readonly Type _targetType;
    private readonly PluginParameter[] _parameters;
    private readonly int _minCount;
    private readonly bool _takesMany;

    public string Name { get; }
    public PluginUsage Usage => new(Name, _parameters.Select(parameter => parameter.Describe()).ToArray(), Array.Empty<PluginValue>());

    private PluginOption(PluginHost host, PluginMethod method, Type targetType, string name, PluginData data)
    {
        _host = host;
        _method = method;
        _targetType = targetType;
        _parameters = method.Parameters.Skip(1)
            .Select(parameter => new PluginParameter(parameter, data) { Title = method.Parameters.Length == 2 ? $"'#{name}'" : $"'{parameter.Name}' of '#{name}'" })
            .ToArray();
        _minCount = _parameters.Count(parameter => !parameter.IsOption);
        _takesMany = _parameters.LastOrDefault()?.IsArray == true;
        Name = name;
    }

    public static IReadOnlyList<PluginOption> FindForChoices(PluginHost host, PluginInfo plugin, PluginData data)
    {
        return FindAll<ChoiceOptionAttribute>(host, plugin, data, typeof(Choice), attribute => attribute.Name);
    }

    public static IReadOnlyList<PluginOption> FindForMenus(PluginHost host, PluginInfo plugin, PluginData data)
    {
        return FindAll<MenuOptionAttribute>(host, plugin, data, typeof(ChoiceMenu), attribute => attribute.Name);
    }

    public GameFileException CreateError(string problem)
    {
        return _method.CreateError($"{(_targetType == typeof(Choice) ? "ChoiceOption" : "MenuOption")}(\"{Name}\")", problem);
    }

    public void Run(object target, IReadOnlyList<string> values)
    {
        object[] arguments = Read(values, checksFiles: false).Prepend(target).ToArray();
        _host.RunOnLine(_method.Plugin.Instance, $"'#{Name}'", () => _method.Invoke(arguments));
    }

    public void Check(IReadOnlyList<string> values, bool checksFiles) => Read(values, checksFiles);

    private static IReadOnlyList<PluginOption> FindAll<T>(
        PluginHost host, PluginInfo plugin, PluginData data, Type targetType, Func<T, string> getName) where T : Attribute
    {
        var options = new List<PluginOption>();

        foreach ((T attribute, MethodInfo info) in PluginMembers.FindMethods<T>(plugin))
        {
            var option = new PluginOption(host, new PluginMethod(host, plugin, info), targetType, getName(attribute), data);

            if (option.FindProblem() is string problem)
                plugin.Report(option.CreateError(problem));
            else
                options.Add(option);
        }

        return options;
    }

    private object[] Read(IReadOnlyList<string> values, bool checksFiles)
    {
        if (values.Count < _minCount || values.Count > _parameters.Length && !_takesMany)
            throw new CommandException(DescribeUsage());

        return _parameters
            .Select((parameter, index) => index < values.Count
                ? parameter.Read(parameter.IsArray ? values.Skip(index).ToArray() : new[] { values[index] }, checksFiles: checksFiles)
                : parameter.DefaultValue)
            .ToArray();
    }

    private string DescribeUsage()
    {
        if (_parameters.Length == 0)
            return $"'#{Name}' doesn't take anything after it.";

        string names = string.Join(' ', _parameters.Select(parameter => parameter.IsArray ? parameter.Name + "..." : parameter.Name));
        string[] optional = _parameters.Where(parameter => parameter.IsOption).Select(parameter => $"'{parameter.Name}'").ToArray();
        return $"'#{Name}' should look like '#{Name} {names}'{(optional.Length > 0 ? $"; {string.Join(" and ", optional)} can be left out" : "")}.";
    }

    private string FindProblem()
    {
        if (!SettingsBlock.IsVariableName(Name ?? ""))
            return "an option's name can only have letters, digits and _";

        if (_method.FindActionProblem() is string problem)
            return problem;

        if (_method.Parameters.FirstOrDefault()?.ParameterType != _targetType)
            return $"the method has to take a {_targetType.Name} first";

        if (_parameters.SkipLast(1).Any(parameter => parameter.IsArray))
            return "an array has to be the last argument";

        if (_parameters.FirstOrDefault(parameter => parameter.IsVariable) is PluginParameter variable)
            return $"'{variable.Name}' is a Variable, which only commands can take";

        return _parameters.Select(parameter => parameter.FindProblem()).FirstOrDefault(text => text is not null);
    }
}
