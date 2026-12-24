using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

internal sealed class DataTable
{
    private const string IdName = "Id";

    private readonly PluginInfo _plugin;
    private readonly FieldInfo _field;
    private readonly DataAttribute _attribute;
    private readonly PluginData _data;
    private readonly List<GameFileException> _problems = new();

    private ConstructorInfo _constructor;
    private PropertyInfo _id;
    private PluginParameter[] _parameters;
    private Dictionary<string, object> _records;
    private bool _isLoading;
    private bool _checksFiles;
    private bool _isUnreadable;

    public Type RecordType { get; }
    public string Path { get; }
    public bool IsBroken { get; private set; }

    private DataTable(PluginInfo plugin, DataAttribute attribute, FieldInfo field, Type recordType, PluginData data)
    {
        _plugin = plugin;
        _attribute = attribute;
        _field = field;
        _data = data;
        Path = GetPath(plugin, attribute.Name);
        RecordType = recordType;
    }

    public static IEnumerable<DataTable> FindAll(PluginInfo plugin, PluginData data)
    {
        foreach ((DataAttribute attribute, FieldInfo field) in PluginMembers.FindFields<DataAttribute>(plugin))
        {
            if (FindRecordType(field.FieldType) is Type recordType)
                yield return new DataTable(plugin, attribute, field, recordType, data);
            else
                plugin.Report(CreateError(plugin, attribute, field, "the field has to be a dictionary or a list, like IReadOnlyDictionary<string, Item>"));
        }
    }

    public static string GetPath(PluginInfo plugin, string name) => $"plugins/{plugin.Id}/{name}.cdio";

    public GameFileException CreateError(string problem) => CreateError(_plugin, _attribute, _field, problem);

    public void Check()
    {
        if (FindProblem() is not string problem)
            return;

        IsBroken = true;
        _plugin.Report(CreateError(problem));
    }

    public PluginContentFile Describe() => new(
        _plugin.Id,
        _plugin.Type,
        _attribute.Name,
        Path,
        HasRecords: true,
        _parameters.Where(parameter => parameter.Name != IdName).Select(parameter => parameter.Describe()).ToArray()
    );

    public IReadOnlyList<string> GetNames() => IsBroken ? Array.Empty<string>() : GetRecords().Keys.ToArray();

    private static GameFileException CreateError(PluginInfo plugin, DataAttribute attribute, FieldInfo field, string problem)
    {
        return PluginMembers.CreateError(plugin, $"Data(\"{attribute.Name}\")", field, problem);
    }

    private string FindProblem()
    {
        if (_attribute.Name is null or "" or PluginConfig.Name)
            return $"a data file can't be called '{_attribute.Name}'";

        if (_field.IsStatic)
            return "the field can't be static";

        _constructor = RecordType.GetConstructors().MaxBy(constructor => constructor.GetParameters().Length);
        _id = RecordType.GetProperty(IdName, typeof(string));

        if (RecordType.IsAbstract || _id is null || _constructor?.GetParameters().Any(IsId) != true)
            return $"{RecordType.Name} has to be a record with a text called {IdName}, like record {RecordType.Name}(string {IdName}, string Name)";

        _parameters = _constructor.GetParameters().Select(CreateParameter).ToArray();

        if (_parameters.FirstOrDefault(parameter => parameter.IsVariable) is PluginParameter variable)
            return $"'{variable.Name}' is a Variable, which only commands can take";

        return _parameters.Select(parameter => parameter.FindProblem()).FirstOrDefault(problem => problem is not null);
    }

    public void Forget(bool checksFiles)
    {
        _records = null;
        _checksFiles = checksFiles;
    }

    public object Find(string name) => IsBroken ? name : GetRecords().GetValueOrDefault(name) ?? (_isUnreadable && !_data.RunsPlugins ? name : null);

    public string GetId(object record) => (string)_id.GetValue(record);

    public IReadOnlyList<GameFileException> Fill()
    {
        if (IsBroken)
            return Array.Empty<GameFileException>();

        Dictionary<string, object> records = GetRecords();

        if (!_data.RunsPlugins)
            return _problems;

        bool isDictionary = _field.FieldType.GetGenericArguments().Length == 2;

        if (isDictionary)
        {
            var dictionary = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), RecordType));

            foreach ((string name, object record) in records)
                dictionary.Add(name, record);

            _field.SetValue(_plugin.Instance, dictionary);
        }
        else
        {
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(RecordType));

            foreach (object record in records.Values)
                list.Add(record);

            _field.SetValue(_plugin.Instance, list);
        }

        return _problems;
    }

    private Dictionary<string, object> GetRecords()
    {
        if (_isLoading)
            throw new CommandException($"The records in '{Path}' need each other in a circle.");

        if (_records is not null)
            return _records;

        var records = new Dictionary<string, object>();
        _problems.Clear();
        _isUnreadable = false;
        _isLoading = true;

        try
        {
            SettingsFile file = SettingsFile.Load(_data.Novel.Files, Path);
            file.Root.CheckKeys();

            foreach ((string name, SettingsBlock block) in file.Blocks)
                Read(name, block, records);
        }
        catch (GameFileException exception)
        {
            _problems.Add(exception);
            _isUnreadable = true;
        }
        finally
        {
            _isLoading = false;
        }

        _records = records;
        return records;
    }

    private void Read(string name, SettingsBlock block, Dictionary<string, object> records)
    {
        try
        {
            block.CheckKeys(_parameters.Where(parameter => parameter.Name != IdName).Select(parameter => parameter.Name).ToArray());
            object[] values = _parameters.Select(parameter => parameter.Name == IdName ? name : PluginConfig.Read(parameter, block, _checksFiles)).ToArray();
            records.Add(name, _data.RunsPlugins ? _constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, values, null) : name);
        }
        catch (GameFileException exception)
        {
            if (!_data.RunsPlugins)
                records.Add(name, name);

            _problems.Add(exception);
        }
        catch (Exception exception)
        {
            _problems.Add(new ScriptException(Path, block.Line, $"'{name}' can't be read: {PluginException.DescribeProblem(exception)}"));
        }
    }

    private PluginParameter CreateParameter(ParameterInfo parameter)
    {
        return new PluginParameter(parameter, IsId(parameter) ? IdName : ScriptValue.ToScriptName(parameter.Name), _data);
    }

    private static bool IsId(ParameterInfo parameter)
    {
        return string.Equals(parameter.Name, IdName, StringComparison.OrdinalIgnoreCase) && parameter.ParameterType == typeof(string);
    }

    private static Type FindRecordType(Type fieldType)
    {
        if (!fieldType.IsGenericType)
            return null;

        return fieldType.GetGenericArguments() switch
        {
            [Type key, Type value] when key == typeof(string) && fieldType.IsAssignableFrom(typeof(Dictionary<,>).MakeGenericType(key, value)) => value,
            [Type item] when fieldType.IsAssignableFrom(typeof(List<>).MakeGenericType(item)) => item,
            _ => null
        };
    }
}
