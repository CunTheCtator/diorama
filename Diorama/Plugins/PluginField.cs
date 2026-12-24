using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Diorama;

internal sealed class PluginField
{
    private readonly Plugin _plugin;
    private readonly FieldInfo _field;
    private readonly PluginValueFormat _format;
    private readonly object _firstValue;
    private readonly JsonNode _start;

    public string Name { get; }
    public bool IsAtStart => JsonNode.DeepEquals(Write(), _start);

    private PluginField(PluginInfo plugin, FieldInfo field, string name, PluginValueFormat format)
    {
        _plugin = plugin.Instance;
        _field = field;
        _format = format;
        Name = name;

        if (_plugin is null)
            return;

        _firstValue = field.GetValue(_plugin);
        _start = Write();
    }

    public static IReadOnlyList<PluginField> FindAll<T>(PluginInfo plugin, PluginValueFormat format, Func<T, string> getName) where T : Attribute
    {
        var fields = new Dictionary<string, PluginField>();

        foreach ((T attribute, FieldInfo field) in PluginMembers.FindFields<T>(plugin))
        {
            string name = getName(attribute);
            string problem = field.IsStatic ? "it can't be static"
                : string.IsNullOrWhiteSpace(name) ? "it needs a name"
                : !format.IsSupported(field.FieldType) ? $"the type {field.FieldType.Name} can't be saved"
                : fields.ContainsKey(name) ? $"the name '{name}' is used twice"
                : null;

            if (problem is not null)
                plugin.Report(new PluginUseException(field, $"The plugin '{plugin.Id}' can't save '{field.Name}': {problem}."));
            else
                fields.Add(name, new PluginField(plugin, field, name, format));
        }

        return new List<PluginField>(fields.Values);
    }

    public JsonNode Write()
    {
        try
        {
            return _format.Write(_field.GetValue(_plugin), _field.FieldType);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            throw new SaveException($"The plugin '{_plugin.Id}' can't save '{Name}': {exception.Message}.");
        }
    }

    public object ReadStart() => _format.Read(_start, _field.FieldType, _firstValue);

    public bool TryRead(JsonObject values, out object value)
    {
        if (values is null || !values.TryGetPropertyValue(Name, out JsonNode node))
        {
            value = ReadStart();
            return true;
        }

        try
        {
            value = _format.Read(node, _field.FieldType, _firstValue);
            return true;
        }
        catch (Exception exception) when (exception is JsonException or FormatException or InvalidOperationException or InvalidCastException
            or OverflowException or ArgumentException or GameFileException or TargetInvocationException)
        {
            Console.Error.WriteLine($"The plugin '{_plugin.Id}' can't read '{Name}': {exception.Message}");
            value = ReadStart();
            return false;
        }
    }

    public void Set(object value) => _field.SetValue(_plugin, value);
}
