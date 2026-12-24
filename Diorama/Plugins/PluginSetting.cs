using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Diorama;

public sealed class PluginSetting
{
    private static readonly Regex InnerWord = new(@"(?<=[\p{Ll}\p{Nd}])\p{Lu}");

    private readonly Plugin _plugin;
    private readonly FieldInfo _field;
    private readonly RangeAttribute _range;

    public string Label { get; }
    public bool IsNumber => _range is not null;

    private object Value
    {
        get => _field.GetValue(_plugin);
        set => _field.SetValue(_plugin, value);
    }

    private PluginSetting(PluginInfo plugin, FieldInfo field, string label)
    {
        _plugin = plugin.Instance;
        _field = field;
        _range = field.GetCustomAttribute<RangeAttribute>();
        Label = label;
    }

    internal static IReadOnlyList<PluginSetting> FindAll(PluginInfo plugin)
    {
        var settings = new List<PluginSetting>();

        foreach ((SettingAttribute attribute, FieldInfo field) in PluginMembers.FindFields<SettingAttribute>(plugin))
        {
            var setting = new PluginSetting(plugin, field, attribute.Label);

            if (setting.FindProblem() is string problem)
                plugin.Report(PluginMembers.CreateError(plugin, $"Setting(\"{attribute.Label}\")", field, problem));
            else
                settings.Add(setting);
        }

        return settings;
    }

    public float GetPosition()
    {
        double value = Convert.ToDouble(Value, CultureInfo.InvariantCulture);
        return (float)((value - _range.Min) / (_range.Max - _range.Min));
    }

    public void MoveTo(float position)
    {
        double value = _range.Min + position * (_range.Max - _range.Min);

        if (_field.FieldType == typeof(int))
            Value = (int)Math.Round(value);
        else
            Value = (float)value;
    }

    public void Switch()
    {
        if (Value is bool isOn)
        {
            Value = !isOn;
            return;
        }

        Array values = Enum.GetValues(_field.FieldType);
        Value = values.GetValue((Array.IndexOf(values, Value) + 1) % values.Length);
    }

    public string GetText() => Value switch
    {
        bool isOn => isOn ? "On" : "Off",
        float number => number.ToString("0.##", CultureInfo.InvariantCulture),
        object value => InnerWord.Replace(value.ToString(), match => " " + match.Value.ToLowerInvariant())
    };

    private string FindProblem()
    {
        bool isNumber = _field.FieldType == typeof(int) || _field.FieldType == typeof(float);

        if (_field.IsStatic)
            return "the field can't be static";

        if (string.IsNullOrWhiteSpace(Label))
            return "the setting needs a text";

        if (isNumber)
            return _range is null || _range.Min >= _range.Max ? "a number needs a [Range]" : null;

        return _range is null && (_field.FieldType == typeof(bool) || _field.FieldType.IsEnum && Enum.GetValues(_field.FieldType).Length > 0)
            ? null
            : "a setting has to be a bool, an enum, or an int or float with a [Range]";
    }
}
