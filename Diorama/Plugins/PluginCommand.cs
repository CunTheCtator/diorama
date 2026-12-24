using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class PluginCommand
{
    private readonly PluginMethod _method;
    private readonly PluginParameter[] _parameters;
    private readonly PluginParameter[] _arguments;
    private readonly string _example;

    public string Name { get; }
    public PluginUsage Usage => new(
        Name,
        _arguments.Select(argument => argument.Describe()).ToArray(),
        _parameters.Where(parameter => parameter.IsOption).Select(option => option.Describe()).ToArray()
    );

    private PluginCommand(PluginMethod method, string name, PluginData data)
    {
        _method = method;
        Name = name;
        _parameters = method.Parameters
            .Select(parameter => new PluginParameter(parameter, data) { Title = parameter.HasDefaultValue ? $"'#{parameter.Name}'" : $"'{parameter.Name}'" })
            .ToArray();
        _arguments = _parameters.Where(parameter => !parameter.IsOption).ToArray();
        _example = string.Join(' ', _arguments
            .Select(argument => argument.IsArray ? argument.Name + "..." : argument.Name)
            .Concat(_parameters.Where(parameter => parameter.IsOption).Select(option => "#" + option.Name))
            .Prepend("@" + name));
    }

    public static IReadOnlyList<PluginCommand> FindAll(PluginHost host, PluginInfo plugin, PluginData data)
    {
        var commands = new List<PluginCommand>();

        foreach ((CommandAttribute attribute, MethodInfo info) in PluginMembers.FindMethods<CommandAttribute>(plugin))
        {
            var method = new PluginMethod(host, plugin, info);
            var command = new PluginCommand(method, attribute.Name, data);

            if (command.FindProblem() is string problem)
                plugin.Report(command.CreateError(problem));
            else
                commands.Add(command);
        }

        return commands;
    }

    public GameFileException CreateError(string problem) => _method.CreateError($"Command(\"{Name}\")", problem);

    public void Run(CommandStatement command, VariableStore variables) => _method.RunCommand(Read(command, variables, checksFiles: false));

    public void Check(CommandStatement command, bool checksFiles) => Read(command, null, checksFiles);

    public IEnumerable<string> FindVariables(CommandStatement command)
    {
        for (int index = 0; index < _arguments.Length; index++)
        {
            if (_arguments[index].IsVariable)
            {
                foreach (string name in GetValues(command, index))
                    yield return name;
            }
        }

        foreach (PluginParameter option in _parameters.Where(parameter => parameter.IsOption && parameter.IsVariable))
        {
            if (command.Keywords.TryGetValue(option.Name, out IReadOnlyList<string> values) && values.Count == 1)
                yield return values[0];
        }
    }

    private object[] Read(CommandStatement command, VariableStore variables, bool checksFiles)
    {
        bool takesMany = _arguments.LastOrDefault()?.IsArray == true;
        CommandReader.CheckUsage(
            command,
            _arguments.Length,
            takesMany ? int.MaxValue : _arguments.Length,
            _example,
            _parameters.Where(parameter => parameter.IsOption).Select(parameter => parameter.Name).ToArray()
        );

        return _parameters.Select(parameter => parameter.IsOption
            ? parameter.ReadOption(command, variables, checksFiles)
            : parameter.Read(GetValues(command, Array.IndexOf(_arguments, parameter)), variables, checksFiles)).ToArray();
    }

    private IReadOnlyList<string> GetValues(CommandStatement command, int index)
    {
        IEnumerable<string> values = command.Arguments.Skip(index);
        return (_arguments[index].IsArray ? values : values.Take(1)).ToArray();
    }

    private string FindProblem()
    {
        if (Name is null || !SettingsBlock.IsVariableName(Name))
            return "a command's name can only have letters, digits and _";

        if (_method.FindCommandProblem() is string problem)
            return problem;

        if (_parameters.FirstOrDefault(parameter => parameter.IsOption && parameter.IsArray) is PluginParameter option)
            return $"'{option.Name}' is an option, so it can't be an array";

        if (_arguments.SkipLast(1).Any(argument => argument.IsArray))
            return "an array has to be the last argument";

        return _parameters.Select(parameter => parameter.FindProblem()).FirstOrDefault(problem => problem is not null);
    }
}
