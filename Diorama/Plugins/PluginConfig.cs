using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class PluginConfig
{
    public const string Name = "config";

    private readonly PluginInfo _plugin;
    private readonly List<(FieldInfo Field, PluginParameter Parameter, object StartingValue)> _fields = new();

    public PluginConfig(PluginInfo plugin, PluginData data)
    {
        _plugin = plugin;

        foreach ((ConfigAttribute attribute, FieldInfo field) in PluginMembers.FindFields<ConfigAttribute>(plugin))
        {
            var parameter = new PluginParameter(attribute.Name, field.FieldType, field, data);
            string problem = field.IsStatic ? "the field can't be static"
                : string.IsNullOrWhiteSpace(attribute.Name) || attribute.Name.Any(char.IsWhiteSpace) ? "it needs a name without spaces"
                : _fields.Exists(other => other.Parameter.Name == attribute.Name) ? "the name is used twice"
                : parameter.IsVariable ? "a Variable can only be used in commands"
                : parameter.FindProblem();

            if (problem is not null)
                plugin.Report(PluginMembers.CreateError(plugin, $"Config(\"{attribute.Name}\")", field, problem));
            else
                _fields.Add((field, parameter, plugin.Instance is null ? null : field.GetValue(plugin.Instance)));
        }
    }

    public IReadOnlyList<GameFileException> Load(GameFiles files, bool checksFiles)
    {
        string path = DataTable.GetPath(_plugin, Name);
        var problems = new List<GameFileException>();

        if (_fields.Count == 0)
            return problems;

        try
        {
            SettingsBlock settings = files.Exists(path) ? SettingsFile.Load(files, path).Root : new SettingsBlock(path, path, 1);
            settings.CheckKeys(_fields.Select(field => field.Parameter.Name).ToArray());

            foreach ((FieldInfo field, PluginParameter parameter, object startingValue) in _fields)
            {
                object value = settings.Has(parameter.Name) ? Read(parameter, settings, checksFiles) : startingValue;

                if (_plugin.Instance is not null)
                    field.SetValue(_plugin.Instance, value);
            }
        }
        catch (GameFileException exception)
        {
            problems.Add(exception);
        }

        return problems;
    }

    public PluginContentFile Describe()
    {
        return _fields.Count == 0 ? null : new PluginContentFile(
            _plugin.Id,
            _plugin.Type,
            Name,
            DataTable.GetPath(_plugin, Name),
            HasRecords: false,
            _fields.Select(field => new PluginValue(field.Parameter, isOptional: true, _plugin.GetStartingText(field.Field))).ToArray()
        );
    }

    public static object Read(PluginParameter parameter, SettingsBlock block, bool checksFiles)
    {
        if (parameter.IsOption && !block.Has(parameter.Name))
            return parameter.DefaultValue;

        string text = block.GetText(parameter.Name);

        try
        {
            return parameter.ReadSetting(text, checksFiles);
        }
        catch (CommandException exception)
        {
            throw block.CreateError(parameter.Name, exception.Message);
        }
    }
}
