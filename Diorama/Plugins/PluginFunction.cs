using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class PluginFunction
{
    private readonly PluginMethod _method;
    private readonly PluginHost _host;
    private readonly PluginData _data;
    private readonly PluginParameter[] _parameters;
    private readonly int _minCount;
    private readonly bool _takesMany;

    public string Name { get; }
    public PluginUsage Usage => new(Name, _parameters.Select(parameter => parameter.Describe()).ToArray(), Array.Empty<PluginValue>());

    private PluginFunction(PluginHost host, PluginMethod method, string name, PluginData data)
    {
        _host = host;
        _method = method;
        _data = data;
        _parameters = method.Parameters.Select(parameter => new PluginParameter(parameter, data)).ToArray();
        _minCount = _parameters.Count(parameter => !parameter.IsOption);
        _takesMany = _parameters.LastOrDefault()?.IsArray == true;
        Name = name;
    }

    public static IReadOnlyList<PluginFunction> FindAll(PluginHost host, PluginInfo plugin, PluginData data)
    {
        var functions = new List<PluginFunction>();

        foreach ((FunctionAttribute attribute, MethodInfo info) in PluginMembers.FindMethods<FunctionAttribute>(plugin))
        {
            var method = new PluginMethod(host, plugin, info);
            var function = new PluginFunction(host, method, attribute.Name, data);

            if (function.FindProblem(info.ReturnType) is string problem)
                plugin.Report(function.CreateError(problem));
            else
                functions.Add(function);
        }

        return functions;
    }

    public GameFileException CreateError(string problem) => _method.CreateError($"Function(\"{Name}\")", problem);

    public object Call(IReadOnlyList<ScriptExpression> arguments, VariableStore variables)
    {
        if (!IsCountAllowed(arguments.Count))
            throw new CommandException(DescribeUsage());

        object[] values = _parameters.Select((parameter, index) => ReadArgument(parameter, index, arguments, variables)).ToArray();
        object result = null;
        _host.Run(new PluginCall(_method.Plugin.Instance, $"'{Name}()'", IsCommand: true), () => result = _data.ToScriptValue(_method.Invoke(values), Name));
        return result;
    }

    public IEnumerable<string> FindProblems(IReadOnlyList<ScriptExpression> arguments, Func<string, bool> isKnownVariable)
    {
        if (!IsCountAllowed(arguments.Count))
        {
            yield return DescribeUsage();
            yield break;
        }

        for (int index = 0; index < arguments.Count; index++)
        {
            if (FindProblem(_parameters[Math.Min(index, _parameters.Length - 1)], arguments[index], isKnownVariable) is string problem)
                yield return problem;
        }
    }

    private static string FindProblem(PluginParameter parameter, ScriptExpression argument, Func<string, bool> isKnownVariable)
    {
        if (argument is VariableExpression word)
        {
            if (parameter.IsName && parameter.FindNamed(word.Name) is not null || isKnownVariable(word.Name))
                return null;

            return parameter.IsName ? parameter.CreateMissingError(word.Name).Message : ScriptChecker.DescribeUnsetVariable(word.Name);
        }

        try
        {
            if (argument is LiteralExpression literal)
                parameter.ReadValue(literal.Value);

            return null;
        }
        catch (CommandException exception)
        {
            return exception.Message;
        }
    }

    private static object ReadArgument(PluginParameter parameter, int index, IReadOnlyList<ScriptExpression> arguments, VariableStore variables)
    {
        if (parameter.IsArray)
            return parameter.CreateArray(arguments.Skip(index).Select(argument => ReadArgument(parameter, argument, variables)).ToArray());

        return index < arguments.Count ? ReadArgument(parameter, arguments[index], variables) : parameter.DefaultValue;
    }

    private static object ReadArgument(PluginParameter parameter, ScriptExpression argument, VariableStore variables)
    {
        if (parameter.IsName && argument is VariableExpression word)
        {
            if (parameter.FindNamed(word.Name) is object found)
                return found;

            if (!variables.Has(word.Name))
                throw parameter.CreateMissingError(word.Name);
        }

        return parameter.ReadValue(argument.Evaluate(variables));
    }

    private bool IsCountAllowed(int count) => count >= _minCount && (_takesMany || count <= _parameters.Length);

    private string DescribeUsage()
    {
        string names = string.Join(", ", _parameters.Select(parameter => parameter.IsArray ? parameter.Name + "..." : parameter.Name));
        string[] optional = _parameters.Where(parameter => parameter.IsOption).Select(parameter => $"'{parameter.Name}'").ToArray();

        return $"'{Name}' should look like '{Name}({names})'{(optional.Length > 0 ? $"; {string.Join(" and ", optional)} can be left out" : "")}.";
    }

    private string FindProblem(Type returnType)
    {
        if (!SettingsBlock.IsVariableName(Name ?? ""))
            return "a function's name can only have letters, digits and _";

        if (_method.FindProblem() is string problem)
            return problem;

        if (!_data.IsScriptValue(returnType))
            return $"a function can't return {(returnType == typeof(void) ? "nothing" : returnType.Name)}";

        if (_parameters.SkipLast(1).Any(parameter => parameter.IsArray))
            return "an array has to be the last argument";

        if (_parameters.FirstOrDefault(parameter => parameter.IsVariable) is PluginParameter variable)
            return $"'{variable.Name}' is a Variable, which only commands can take";

        return _parameters.Select(parameter => parameter.FindProblem()).FirstOrDefault(text => text is not null);
    }
}
