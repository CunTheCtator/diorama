using System.Collections.Generic;
using System.Reflection;

namespace Diorama;

internal sealed class PluginButton
{
    private readonly PluginHost _host;
    private readonly PluginMethod _method;
    private readonly PropertyInfo _condition;

    public PluginButtonAttribute Attribute { get; }

    private PluginButton(PluginHost host, PluginMethod method, PluginButtonAttribute attribute, PropertyInfo condition)
    {
        _host = host;
        _method = method;
        _condition = condition;
        Attribute = attribute;
    }

    public static IReadOnlyList<PluginButton> FindAll(PluginHost host, PluginInfo plugin)
    {
        var buttons = new List<PluginButton>();

        foreach ((PluginButtonAttribute attribute, MethodInfo info) in PluginMembers.FindMethods<PluginButtonAttribute>(plugin))
        {
            var method = new PluginMethod(host, plugin, info);
            PropertyInfo condition = attribute.ShowWhen is string name ? PluginMembers.FindProperty(plugin, name) : null;
            string problem = method.FindActionProblem()
                ?? (method.Parameters.Length > 0 ? "the method can't take anything"
                    : string.IsNullOrWhiteSpace(attribute.Text) ? "the button needs a text"
                    : attribute.ShowWhen is not null && (condition?.PropertyType != typeof(bool) || !condition.CanRead) ? $"'{attribute.ShowWhen}' has to be a property that is true or false"
                    : null);

            if (problem is not null)
                plugin.Report(method.CreateError($"{attribute.GetType().Name.Replace("Attribute", "")}(\"{attribute.Text}\")", problem));
            else
                buttons.Add(new PluginButton(host, method, attribute, condition));
        }

        return buttons;
    }

    public bool IsVisible()
    {
        bool isVisible = true;

        if (_condition is not null)
        {
            _host.Run(
                new PluginCall(_method.Plugin.Instance, $"'{_condition.Name}'"),
                () => isVisible = (bool)_condition.GetValue(_method.Plugin.Instance, BindingFlags.DoNotWrapExceptions, null, null, null)
            );
        }

        return isVisible;
    }

    public void Click() => _method.RunForPlayer($"the button '{Attribute.Text}'");
}
