using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal sealed class PluginValueFormat
{
    private const int MaxDepth = 40;

    private static readonly object Missing = new();
    private static readonly JsonSerializerOptions Options = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    private static readonly HashSet<Type> SimpleTypes = new()
    {
        typeof(string), typeof(bool), typeof(char), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint),
        typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(DateTime), typeof(TimeSpan), typeof(Guid)
    };

    private readonly DioramaEngine _engine;
    private readonly PluginData _data;
    private readonly Dictionary<Type, RecordShape> _shapes = new();

    public PluginValueFormat(DioramaEngine engine, PluginData data)
    {
        _engine = engine;
        _data = data;
    }

    public bool IsSupported(Type type) => IsSupported(type, new HashSet<Type>());

    public JsonNode Write(object value, Type type, int depth = 0)
    {
        if (depth > MaxDepth)
            throw new InvalidOperationException("the value contains itself, or is nested too deeply");

        type = Nullable.GetUnderlyingType(type) ?? type;

        if (value is null)
            return null;

        if (SimpleTypes.Contains(type))
            return JsonSerializer.SerializeToNode(value, type, Options);

        if (IsName(type))
            return GetName(value);

        if (GetDictionaryTypes(type) is (Type keyType, Type valueType))
        {
            var items = new JsonObject();

            foreach (DictionaryEntry entry in ToDictionary(value, keyType, valueType))
                items.Add(GetName(entry.Key), Write(entry.Value, valueType, depth + 1));

            return items;
        }

        if (GetItemType(type) is Type itemType)
            return new JsonArray(((IEnumerable)value).Cast<object>().Select(item => Write(item, itemType, depth + 1)).ToArray());

        if (value.GetType() != type)
            throw new InvalidOperationException($"a {value.GetType().Name} can't be saved as a {type.Name}");

        var record = new JsonObject();

        foreach (MemberInfo member in GetShape(type).Members)
            record[member.Name] = Write(RecordShape.GetValue(member, value), RecordShape.GetType(member), depth + 1);

        return record;
    }

    public object Read(JsonNode node, Type type, object example = null)
    {
        object value = ReadOrMissing(node, type, example);
        return value == Missing ? null : value;
    }

    private object ReadOrMissing(JsonNode node, Type declaredType, object example = null)
    {
        Type type = Nullable.GetUnderlyingType(declaredType) ?? declaredType;

        if (node is null)
            return !declaredType.IsValueType || type != declaredType ? null : throw new FormatException("a value is missing");

        if (SimpleTypes.Contains(type))
            return node.Deserialize(type, Options);

        if (IsName(type))
            return FindNamed(node.GetValue<string>(), type);

        if (GetDictionaryTypes(type) is (Type keyType, Type valueType))
            return ReadDictionary(node.AsObject(), keyType, valueType, example);

        if (GetItemType(type) is Type itemType)
            return ReadItems(node.AsArray(), type, itemType, example);

        JsonObject record = node.AsObject();
        return GetShape(type).Build(member => record.ContainsKey(member.Name)
            ? Read(record[member.Name], RecordShape.GetType(member))
            : throw new FormatException($"'{member.Name}' is missing"));
    }

    private object ReadItems(JsonArray node, Type type, Type itemType, object example)
    {
        object[] items = node.Select(item => ReadOrMissing(item, itemType)).Where(item => item != Missing).ToArray();

        if (type.IsArray)
        {
            Array array = Array.CreateInstance(itemType, items.Length);
            items.CopyTo(array, 0);
            return array;
        }

        Type listType = typeof(List<>).MakeGenericType(itemType);

        if (type.IsAssignableFrom(listType))
        {
            var list = (IList)Activator.CreateInstance(listType);

            foreach (object item in items)
                list.Add(item);

            return list;
        }

        Type setType = typeof(HashSet<>).MakeGenericType(itemType);
        object set = Activator.CreateInstance(setType, GetComparer(example, setType));
        MethodInfo add = setType.GetMethod("Add");

        foreach (object item in items)
            add.Invoke(set, new[] { item });

        return set;
    }

    private object ReadDictionary(JsonObject node, Type keyType, Type valueType, object example)
    {
        Type type = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);
        var dictionary = (IDictionary)Activator.CreateInstance(type, GetComparer(example, type));

        foreach ((string name, JsonNode item) in node)
        {
            object key = FindNamed(name, keyType);
            object value = ReadOrMissing(item, valueType);

            if (key != Missing && value != Missing)
                dictionary[key] = value;
        }

        return dictionary;
    }

    private object FindNamed(string name, Type type)
    {
        if (type == typeof(string))
            return name;

        if (type.IsEnum)
            return Enum.GetNames(type).Contains(name) ? Enum.Parse(type, name) : throw new FormatException($"'{name}' doesn't exist anymore");

        if (_data.IsRecord(type))
            return _data.Find(type, name) ?? Missing;

        if (type == typeof(CharacterProfile))
            return _engine.Characters.GetValueOrDefault(_engine.RenamedCharacters.GetCurrentName(name)) ?? Missing;

        if (type == typeof(Texture2D))
            return TextureLibrary.GetLayers(name).All(_engine.Files.Exists) ? _engine.Textures.Get(name) : Missing;

        return Convert.ChangeType(name, type, CultureInfo.InvariantCulture);
    }

    private bool IsName(Type type)
    {
        return type.IsEnum || type == typeof(CharacterProfile) || type == typeof(Texture2D) || _data.IsRecord(type);
    }

    private string GetName(object value) => value switch
    {
        not null when _data.IsRecord(value.GetType()) => _data.GetId(value),
        CharacterProfile character => character.Id,
        Texture2D texture => texture.Name,
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };

    private RecordShape GetShape(Type type)
    {
        if (!_shapes.TryGetValue(type, out RecordShape shape))
        {
            shape = RecordShape.Find(type);
            _shapes.Add(type, shape);
        }

        return shape;
    }

    private bool IsSupported(Type declaredType, HashSet<Type> checkedTypes)
    {
        Type type = Nullable.GetUnderlyingType(declaredType) ?? declaredType;

        if (!checkedTypes.Add(type) || SimpleTypes.Contains(type) || IsName(type))
            return true;

        if (GetDictionaryTypes(type) is (Type keyType, Type valueType))
            return IsKey(keyType) && IsSupported(valueType, checkedTypes);

        if (GetItemType(type) is Type itemType)
            return IsSupported(itemType, checkedTypes);

        return type != typeof(object) && RecordShape.Find(type) is RecordShape shape &&
               shape.Members.All(member => IsSupported(RecordShape.GetType(member), checkedTypes));
    }

    private bool IsKey(Type type)
    {
        return type == typeof(string) || type != typeof(Texture2D) && IsName(type) || type.IsPrimitive && type != typeof(IntPtr) && type != typeof(UIntPtr);
    }

    private static Type GetItemType(Type type)
    {
        if (type.IsArray)
            return type.GetArrayRank() == 1 ? type.GetElementType() : null;

        if (!type.IsGenericType || type.GetGenericArguments() is not [Type itemType])
            return null;

        return type.IsAssignableFrom(typeof(List<>).MakeGenericType(itemType)) || type.IsAssignableFrom(typeof(HashSet<>).MakeGenericType(itemType))
            ? itemType
            : null;
    }

    private static (Type Key, Type Value)? GetDictionaryTypes(Type type)
    {
        return type.IsGenericType && type.GetGenericArguments() is [Type key, Type value] &&
               key.IsAssignableTo(typeof(object)) && type.IsAssignableFrom(typeof(Dictionary<,>).MakeGenericType(key, value))
            ? (key, value)
            : null;
    }

    private static IDictionary ToDictionary(object value, Type keyType, Type valueType)
    {
        return value as IDictionary ?? (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(keyType, valueType), value);
    }

    private static object GetComparer(object example, Type type)
    {
        return example?.GetType() == type ? type.GetProperty("Comparer").GetValue(example) : null;
    }
}
