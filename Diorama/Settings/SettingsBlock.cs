using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed class SettingsBlock
{
    private static readonly Regex VariableName = new(@"^[\p{L}_][\p{L}\p{Nd}_]*$");

    private readonly string _fileName;
    private readonly string _description;
    private readonly Dictionary<string, SettingsEntry> _entries = new();

    public int Line { get; }
    public int NameColumn { get; init; }
    public int EndLine { get; internal set; }

    public IReadOnlyDictionary<string, SettingsEntry> Entries => _entries;

    public SettingsBlock(string fileName, string description, int line)
    {
        _fileName = fileName;
        _description = description;
        Line = line;
    }

    public void Add(string key, SettingsEntry entry)
    {
        if (!_entries.TryAdd(key, entry))
            throw new ScriptException(_fileName, entry.Line, $"'{key}' is set twice in {_description}.");
    }

    public ScriptException CreateError(string key, string message) => new(_fileName, _entries[key].Line, message);

    public void CheckKeys(params string[] allowedKeys)
    {
        foreach ((string key, SettingsEntry entry) in _entries)
        {
            if (!allowedKeys.Contains(key))
                throw new ScriptException(_fileName, entry.Line, $"Unknown setting '{key}' in {_description}.");
        }
    }

    public string GetText(string key)
    {
        if (!_entries.TryGetValue(key, out SettingsEntry entry))
            throw new ScriptException(_fileName, Line, $"'{key}' is missing from {_description}.");

        return entry.Value;
    }

    public string GetText(string key, string defaultValue)
    {
        return _entries.TryGetValue(key, out SettingsEntry entry) ? entry.Value : defaultValue;
    }

    public float GetPositiveNumber(string key, float defaultValue)
    {
        return GetOptional(key, defaultValue, "a number above 0", text =>
            ParseNumber(text) is float number && number > 0f ? number : null);
    }

    public float GetNumber(string key, float defaultValue)
    {
        return GetOptional(key, defaultValue, "a number, like 1.5", ParseNumber);
    }

    public Color GetColor(string key, Color defaultValue)
    {
        return GetOptional(key, defaultValue, HexColor.Expected, HexColor.Parse);
    }

    public bool GetBool(string key, bool defaultValue)
    {
        return GetOptional(key, defaultValue, "true or false", text => text switch
        {
            "true" => true,
            "false" => false,
            _ => (bool?)null
        });
    }

    public float GetFraction(string key, float defaultValue)
    {
        return GetOptional(key, defaultValue, "a number from 0 to 1", text =>
            ParseNumber(text) is float number && number <= 1f ? number : null);
    }

    public LookPosition GetAlignment(string key, LookPosition defaultValue)
    {
        return GetOptional(key, defaultValue, "left, center or right", text => text switch
        {
            "left" => LookPosition.Left,
            "center" => LookPosition.Center,
            "right" => LookPosition.Right,
            _ => (LookPosition?)null
        });
    }

    public bool Has(string key) => _entries.ContainsKey(key);

    public T GetOptional<T>(string key, T defaultValue, string expected, Func<string, T?> convert)
        where T : struct
    {
        if (!_entries.TryGetValue(key, out SettingsEntry entry))
            return defaultValue;

        return convert(entry.Value)
            ?? throw new ScriptException(_fileName, entry.Line, $"'{key}' needs {expected}.");
    }

    public IReadOnlyDictionary<string, object> GetVariables()
    {
        return _entries.ToDictionary(pair => pair.Key, pair => ToVariable(pair.Key, pair.Value));
    }

    public static bool IsVariableName(string name) => VariableName.IsMatch(name) && name is not ("true" or "false");

    private object ToVariable(string name, SettingsEntry entry)
    {
        if (!IsVariableName(name))
            throw new ScriptException(_fileName, entry.Line, $"'{name}' can't be used as a variable name.");

        if (entry.IsQuoted)
            return entry.Value;

        if (entry.Value is "true" or "false")
            return entry.Value == "true";

        const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;

        return double.TryParse(entry.Value, style, CultureInfo.InvariantCulture, out double number)
            ? number
            : throw new ScriptException(_fileName, entry.Line, $"'{name}' needs true, false, a number, or text in quotes.");
    }

    public static float? ParseNumber(string text)
    {
        return float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float number)
            ? number
            : null;
    }
}
