using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class PluginParts
{
    private readonly PluginInfo _info;
    private readonly List<string> _valueNames = new();

    public Plugin Plugin => _info.Instance;
    public IReadOnlyList<string> ValueNames => _valueNames;
    public IReadOnlyList<PluginCommand> Commands { get; }
    public IReadOnlyList<PluginFunction> Functions { get; }
    public IReadOnlyList<PluginOption> ChoiceOptions { get; }
    public IReadOnlyList<PluginOption> MenuOptions { get; }
    public IReadOnlyList<PluginTextTag> TextTags { get; }
    public IReadOnlyList<PluginButton> Buttons { get; }
    public IReadOnlyList<PluginSetting> Settings { get; }
    public PluginEvents Events { get; }
    public PluginDrawing Drawing { get; }
    public PluginConfig Config { get; }

    public IReadOnlyList<PluginField> SavedFields { get; private set; } = Array.Empty<PluginField>();
    public IReadOnlyList<PluginField> GlobalFields { get; private set; } = Array.Empty<PluginField>();
    public IReadOnlyList<PluginField> SettingFields { get; private set; } = Array.Empty<PluginField>();

    public PluginParts(PluginHost host, PluginInfo plugin, PluginData data)
    {
        _info = plugin;
        Commands = PluginCommand.FindAll(host, plugin, data);
        Functions = PluginFunction.FindAll(host, plugin, data);
        ChoiceOptions = PluginOption.FindForChoices(host, plugin, data);
        MenuOptions = PluginOption.FindForMenus(host, plugin, data);
        TextTags = PluginTextTag.FindAll(host, plugin, data);
        Buttons = PluginButton.FindAll(host, plugin);
        Settings = PluginSetting.FindAll(plugin);
        Events = new PluginEvents(host, plugin);
        Drawing = new PluginDrawing(host, plugin);
        Config = new PluginConfig(plugin, data);
    }

    public void FindFields(PluginValueFormat format)
    {
        SavedFields = PluginField.FindAll<SavedAttribute>(_info, format, attribute => attribute.Name);
        GlobalFields = PluginField.FindAll<GlobalAttribute>(_info, format, attribute => attribute.Name);
        SettingFields = PluginField.FindAll<SettingAttribute>(_info, format, attribute => attribute.Label);
    }

    public void Register(PluginHost host, CommandRegistry commands, VariableStore variables, PluginData data)
    {
        foreach (PluginCommand command in Commands)
        {
            if (!commands.TryRegister(command, variables))
                _info.Report(command.CreateError($"the command '@{command.Name}' already exists"));
        }

        foreach (PluginFunction function in Functions)
        {
            if (!commands.Functions.TryRegister(function))
                _info.Report(function.CreateError($"the function '{function.Name}' already exists"));
        }

        foreach (PluginTextTag tag in TextTags)
        {
            if (!commands.TextTags.TryRegister(tag))
                _info.Report(tag.CreateError($"the text tag '{{{tag.Name}}}' already exists"));
        }

        Register(ChoiceOptions, commands.ChoiceOptions, "choices");
        Register(MenuOptions, commands.MenuOptions, "menus");
        RegisterValues(host, commands.Functions, data);
    }

    private void Register(IEnumerable<PluginOption> options, OptionRegistry registry, string owners)
    {
        foreach (PluginOption option in options)
        {
            if (!registry.TryRegister(option))
                _info.Report(option.CreateError($"{owners} already have an option '#{option.Name}'"));
        }
    }

    private void RegisterValues(PluginHost host, FunctionRegistry functions, PluginData data)
    {
        foreach ((ValueAttribute attribute, PropertyInfo property) in PluginMembers.FindProperties<ValueAttribute>(_info))
        {
            string name = attribute.Name;
            string problem = property.GetMethod is not { IsPublic: true, IsStatic: false } ? "the property has to be public and not static"
                : !SettingsBlock.IsVariableName(name ?? "") ? "a value's name can only have letters, digits and _"
                : !data.IsScriptValue(property.PropertyType) ? $"a value can't have the type {property.PropertyType.Name}"
                : !functions.TryRegister(name, () => Read(host, data, property, name)) ? "another plugin or property already has this name"
                : null;

            if (problem is not null)
                _info.Report(PluginMembers.CreateError(_info, $"Value(\"{name}\")", property, problem));
            else
                _valueNames.Add(name);
        }
    }

    private object Read(PluginHost host, PluginData data, PropertyInfo property, string name)
    {
        object value = null;
        host.Run(
            new PluginCall(Plugin, $"'{name}'", IsCommand: true),
            () => value = data.ToScriptValue(property.GetValue(Plugin, BindingFlags.DoNotWrapExceptions, null, null, null), name)
        );
        return value;
    }
}
