using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Diorama;

internal sealed class PluginMethod
{
    private readonly PluginHost _host;
    private readonly MethodInfo _method;

    public PluginInfo Plugin { get; }
    public ParameterInfo[] Parameters { get; }

    public PluginMethod(PluginHost host, PluginInfo plugin, MethodInfo method)
    {
        _host = host;
        _method = method;
        Plugin = plugin;
        Parameters = method.GetParameters();
    }

    public string FindProblem()
    {
        return FindAccessProblem() ?? (Plugin.IsAsync(_method) ? "the method can't be async; only commands can wait" : null);
    }

    public string FindActionProblem() => FindProblem() ?? (_method.ReturnType == typeof(void) ? null : "the method has to return void");

    public string FindCommandProblem()
    {
        if (FindAccessProblem() is string problem)
            return problem;

        if (_method.ReturnType == typeof(void))
            return Plugin.IsAsync(_method) ? "an async method has to return Task, not void" : null;

        return _method.ReturnType == typeof(Task) ? null : "the method has to return void, or Task to take time";
    }

    public GameFileException CreateError(string attribute, string problem) => PluginMembers.CreateError(Plugin, attribute, _method, problem);

    public object Invoke(params object[] values) => _method.Invoke(Plugin.Instance, BindingFlags.DoNotWrapExceptions, null, values, null);

    public void RunCommand(object[] values)
    {
        if (_method.ReturnType == typeof(Task))
            _host.Start(() => (Task)Invoke(values));
        else
            Invoke(values);
    }

    public void Run(string action, params object[] values)
    {
        _host.Run(new PluginCall(Plugin.Instance, action), () => Invoke(values.Take(Parameters.Length).ToArray()));
    }

    public void RunForPlayer(string action)
    {
        _host.Run(new PluginCall(Plugin.Instance, action) { IsFromPlayer = true }, () => Invoke());
    }

    private string FindAccessProblem()
    {
        return !_method.IsPublic || _method.IsStatic || _method.IsGenericMethod
            ? "the method has to be public, and neither static nor generic"
            : null;
    }
}
