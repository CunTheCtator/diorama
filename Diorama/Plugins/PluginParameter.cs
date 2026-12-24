using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class PluginParameter
{
    private readonly Type _declaredType;
    private readonly Type _type;
    private readonly object _defaultValue;
    private readonly PluginData _data;
    private readonly OneOfAttribute _allowed;
    private readonly FileInAttribute _file;

    public string Name { get; }
    public RangeAttribute Range { get; }
    public string Title { get; init; }
    public bool IsOption { get; }
    public bool IsArray { get; }
    public bool IsVariable => _type == typeof(Variable);
    public bool IsName => _type.IsEnum || _type == typeof(CharacterProfile) || _data.IsRecord(_type);

    public bool IsCharacter => _type == typeof(CharacterProfile);
    public string Directory => _file?.Directory;
    public string RecordFile => _data.IsRecord(_type) ? _data.GetPath(_type) : null;
    public PluginValueKind Kind => IsNumber ? PluginValueKind.Number
        : _type == typeof(bool) ? PluginValueKind.Switch
        : IsVariable ? PluginValueKind.Variable
        : IsName || _allowed is not null || _file is not null ? PluginValueKind.Choice
        : PluginValueKind.Text;

    private bool IsNumber => _type == typeof(int) || _type == typeof(float) || _type == typeof(double);

    public PluginParameter(ParameterInfo parameter, PluginData data)
        : this(parameter, parameter.Name, data)
    {
    }

    public PluginParameter(ParameterInfo parameter, string name, PluginData data)
        : this(name, parameter.ParameterType, parameter, data)
    {
        IsOption = parameter.HasDefaultValue;
        _defaultValue = parameter.HasDefaultValue ? parameter.DefaultValue : null;
    }

    public PluginParameter(string name, Type type, ICustomAttributeProvider attributes, PluginData data)
    {
        Name = name;
        Title = $"'{name}'";
        IsArray = type.IsArray;
        _declaredType = type;
        _data = data;
        Type itemType = IsArray ? type.GetElementType() : type;
        _type = Nullable.GetUnderlyingType(itemType) ?? itemType;
        Range = Find<RangeAttribute>(attributes);
        _allowed = Find<OneOfAttribute>(attributes);
        _file = Find<FileInAttribute>(attributes);
    }

    public PluginValue Describe() => new(this, IsOption, DefaultValue switch
    {
        null => null,
        bool isOn => isOn ? "true" : "false",
        Enum => ScriptValue.ToScriptName(DefaultValue.ToString()),
        object value => Convert.ToString(value, CultureInfo.InvariantCulture)
    });

    public IReadOnlyList<string> FindChoices()
    {
        if (_type == typeof(bool))
            return new[] { "true", "false" };

        if (_type.IsEnum)
            return Enum.GetNames(_type).Select(ScriptValue.ToScriptName).ToArray();

        if (IsCharacter)
            return _data.Novel.Characters?.Keys.ToArray() ?? Array.Empty<string>();

        if (_data.IsRecord(_type))
            return _data.GetNames(_type);

        if (_allowed is not null)
            return _allowed.Values;

        return _file is null ? Array.Empty<string>() : FindFiles().Distinct().Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public string FindProblem()
    {
        bool isText = _type == typeof(string);

        if (!isText && !IsNumber && !IsVariable && !IsName && _type != typeof(bool))
            return $"'{Name}' has the type {_type.Name}, which can't be used here";

        if (Range is not null && !IsNumber)
            return $"'{Name}' isn't a number, so it can't have [Range]";

        return (_allowed is not null || _file is not null) && !isText ? $"'{Name}' isn't text, so it can't have [OneOf] or [FileIn]" : null;
    }

    public object Read(IReadOnlyList<string> values, VariableStore variables = null, bool checksFiles = false)
    {
        if (!IsArray)
            return Read(values[0], variables, checksFiles);

        return CreateArray(values.Select(value => Read(value, variables, checksFiles)).ToArray());
    }

    public object DefaultValue => _defaultValue is not null && _type.IsEnum ? Enum.ToObject(_type, _defaultValue) : _defaultValue;

    public object ReadSetting(string text, bool checksFiles)
    {
        string[] values = IsArray ? text.Split(' ', StringSplitOptions.RemoveEmptyEntries) : new[] { text };
        return Read(values, checksFiles: checksFiles);
    }

    public object ReadValue(object value)
    {
        if (IsNumber)
            return ConvertNumber(value as double? ?? throw new CommandException($"{Title} needs a number, not {ScriptValue.Describe(value)}."), ScriptValue.ToText(value));

        if (_type == typeof(bool))
            return value as bool? ?? throw new CommandException($"{Title} needs true or false, not {ScriptValue.Describe(value)}.");

        return value is string text ? Read(text) : throw new CommandException($"{Title} needs a text, not {ScriptValue.ToText(value)}.");
    }

    public Array CreateArray(IReadOnlyList<object> values)
    {
        if (!_data.RunsPlugins)
            return values.ToArray();

        Array array = Array.CreateInstance(_declaredType.GetElementType(), values.Count);

        for (int index = 0; index < values.Count; index++)
            array.SetValue(values[index], index);

        return array;
    }

    public object FindNamed(string name)
    {
        if (_type.IsEnum)
            return Enum.GetNames(_type).FirstOrDefault(value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase)) is string found ? Enum.Parse(_type, found) : null;

        if (!IsCharacter)
            return _data.Find(_type, name);

        return _data.Novel.Characters is null ? name : _data.Novel.Characters.GetValueOrDefault(name);
    }

    public CommandException CreateMissingError(string name)
    {
        return new CommandException(_type.IsEnum ? $"{Title} needs one of: {string.Join(", ", Enum.GetNames(_type).Select(ScriptValue.ToScriptName))}."
            : _type == typeof(CharacterProfile) ? $"Unknown character '{name}'."
            : _data.DescribeMissing(_type, name));
    }

    public object ReadOption(CommandStatement command, VariableStore variables = null, bool checksFiles = false)
    {
        if (!command.Keywords.TryGetValue(Name, out IReadOnlyList<string> values))
            return DefaultValue;

        if (values.Count == 0 && _type == typeof(bool))
            return true;

        return values.Count == 1 ? Read(values, variables, checksFiles) : throw new CommandException($"{Title} needs exactly one value.");
    }

    private object Read(string text, VariableStore variables = null, bool checksFiles = false)
    {
        if (_type == typeof(string))
            return ReadText(text, checksFiles);

        if (IsNumber)
            return ReadNumber(text);

        if (_type == typeof(bool))
            return text switch
            {
                "true" => true,
                "false" => false,
                _ => throw new CommandException($"{Title} needs true or false, not '{text}'.")
            };

        if (IsVariable)
        {
            return SettingsBlock.IsVariableName(text)
                ? new Variable(variables, text)
                : throw new CommandException($"{Title} needs the name of a variable, not '{text}'.");
        }

        return FindNamed(text) ?? throw CreateMissingError(text);
    }

    private string ReadText(string text, bool checksFiles)
    {
        if (_allowed is not null && !_allowed.Values.Contains(text))
            throw new CommandException($"{Title} needs one of: {string.Join(", ", _allowed.Values)}.");

        if (checksFiles && _file is not null && !FindFiles().Contains(text))
            throw new CommandException($"There is no file '{text}' in '{_file.Directory}'.");

        return text;
    }

    private IEnumerable<string> FindFiles() => _data.Novel.Files.GetFiles(_file.Directory, "").Select(Path.GetFileNameWithoutExtension);

    private object ReadNumber(string text)
    {
        const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
        return ConvertNumber(double.TryParse(text, style, CultureInfo.InvariantCulture, out double number) ? number : double.NaN, text);
    }

    private object ConvertNumber(double number, string text)
    {
        bool isWhole = _type == typeof(int);
        bool isAllowed = double.IsFinite(number) && (!isWhole || number == Math.Truncate(number) && Math.Abs(number) <= int.MaxValue);
        string kind = isWhole ? "a whole number" : "a number";

        if (Range is not null && (!isAllowed || number < Range.Min || number > Range.Max))
            throw new CommandException(FormattableString.Invariant($"{Title} needs {kind} from {Range.Min} to {Range.Max}, not '{text}'."));

        return isAllowed
            ? Convert.ChangeType(number, _type, CultureInfo.InvariantCulture)
            : throw new CommandException($"{Title} needs {kind}, not '{text}'.");
    }

    private static T Find<T>(ICustomAttributeProvider attributes) where T : Attribute
    {
        return attributes.GetCustomAttributes(typeof(T), false).OfType<T>().FirstOrDefault();
    }
}
