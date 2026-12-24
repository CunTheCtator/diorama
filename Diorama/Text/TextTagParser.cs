using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Diorama;

public sealed class TextTagParser
{
    private const float MaxSize = 5f;
    private const string NormalBraceHint = "Write '{{' to show a normal '{'.";

    private const string NamePattern = @"[a-z][\p{L}\p{Nd}_]*";

    private static readonly Regex TagPattern = new($@"\G\{{(/?)({NamePattern})(?:=([^{{}}]*))?\}}");
    private static readonly Regex OpeningTagOrBrace = new($@"\{{\{{|\{{({NamePattern})(?:=([^{{}}]*))?\}}");
    private static readonly Regex TagName = new($@"^{NamePattern}\z");
    private static readonly HashSet<string> BuiltInNames = new() { "b", "i", "w", "color", "size", "speed" };

    private readonly string _source;
    private readonly TextTagRegistry _tags;
    private readonly bool _isChecking;
    private readonly bool _checksFiles;
    private readonly StringBuilder _characters = new();
    private readonly List<TextRun> _runs = new();
    private readonly List<TextStop> _stops = new();
    private readonly Stack<(string Name, TextLook OuterLook)> _openTags = new();

    private TextLook _look = TextLook.Normal;
    private int _runStart;
    private string _problem;

    private TextTagParser(string source, TextTagRegistry tags, bool isChecking = false, bool checksFiles = false)
    {
        _source = source;
        _tags = tags;
        _isChecking = isChecking;
        _checksFiles = checksFiles;
    }

    public static StyledText Parse(string source, TextTagRegistry tags = null) => new TextTagParser(source, tags).Read();

    public static string FindProblem(string source, TextTagRegistry tags = null, bool checksFiles = false)
    {
        var parser = new TextTagParser(source, tags, isChecking: true, checksFiles);
        parser.Read();
        return parser._problem;
    }

    public static string Escape(string text) => text.Replace("{", "{{");

    public static bool IsBuiltIn(string name) => BuiltInNames.Contains(name);

    public static bool IsTagName(string name) => TagName.IsMatch(name);

    public static IEnumerable<string> FindNames(string source)
    {
        return OpeningTagOrBrace.Matches(source).Where(tag => tag.Groups[1].Success).Select(tag => tag.Groups[1].Value);
    }

    public static string ReplaceTags(string source, Func<string, string, string> replace)
    {
        return OpeningTagOrBrace.Replace(source, tag => tag.Groups[1].Success
            ? replace(tag.Groups[1].Value, GetValue(tag.Groups[2])) ?? tag.Value
            : tag.Value);
    }

    public static bool IsTagAt(string source, int position)
    {
        return string.CompareOrdinal(source, position, "{{", 0, 2) == 0 || TagPattern.IsMatch(source, position);
    }

    private StyledText Read()
    {
        int position = 0;

        while (position < _source.Length)
        {
            if (_source[position] != '{')
            {
                _characters.Append(_source[position++]);
            }
            else if (position + 1 < _source.Length && _source[position + 1] == '{')
            {
                _characters.Append('{');
                position += 2;
            }
            else if (TagPattern.Match(_source, position) is { Success: true } tag)
            {
                if (!TryApply(tag))
                    _characters.Append(tag.Value);

                position += tag.Length;
            }
            else
            {
                Report($"There is a '{{' that doesn't start a text tag. {NormalBraceHint}");
                _characters.Append(_source[position++]);
            }
        }

        if (_openTags.TryPeek(out (string Name, TextLook) open))
            Report($"'{{{open.Name}}}' is never closed with '{{/{open.Name}}}'.");

        EndRun();
        _stops.RemoveAll(stop => stop.WaitsForClick && stop.Index == _characters.Length);

        return new StyledText(_characters.ToString(), _runs, _stops);
    }

    private bool TryApply(Match tag)
    {
        string name = tag.Groups[2].Value;
        string value = GetValue(tag.Groups[3]);

        if (!IsBuiltIn(name) && !_openTags.Any(open => open.Name == name))
        {
            if (_tags?.IsUnknown(name) == true || !_isChecking && _tags?.Find(name) is not { IsEffect: true })
            {
                AddUnknown(name, value, tag);
                return true;
            }

            if (_tags?.Find(name) is { IsEffect: false } && tag.Groups[1].Length == 0)
                return TryCheck(_tags.Find(name), value);
        }

        if (tag.Groups[1].Length > 0)
            return TryClose(tag.Value, name, value);

        if (name == "w")
            return TryAddStop(value);

        if (_tags?.Find(name) is { IsEffect: true } effect)
            return TryOpen(effect, value);

        TextLook look = name switch
        {
            "b" when value is null => _look with { IsBold = true },
            "i" when value is null => _look with { IsItalic = true },
            "color" when HexColor.Parse(value ?? "") is { } color => _look with { Color = color },
            "size" when ParseNumber(value) is > 0f and <= MaxSize and var size => _look with { Size = size },
            "speed" when ParseNumber(value) is > 0f and var speed => _look with { Speed = speed },
            _ => null
        };

        if (look is null)
        {
            Report(name switch
            {
                "b" or "i" => $"'{{{name}}}' doesn't take a value.",
                "color" => "'{color}' needs a color, like '{color=#ff8800}'.",
                "size" => $"'{{size}}' needs a number up to {MaxSize}, like '{{size=1.5}}' for one and a half times the normal size.",
                "speed" => "'{speed}' needs a number above 0, like '{speed=0.5}' for half the normal speed.",
                _ => $"Unknown text tag '{tag.Value}'. {NormalBraceHint}"
            });
            return false;
        }

        Open(name, look);
        return true;
    }

    private void Open(string name, TextLook look)
    {
        EndRun();
        _openTags.Push((name, _look));
        _look = look;
    }

    private bool TryOpen(PluginTextTag effect, string value)
    {
        bool isRead = TryCheck(effect, value);

        if (!isRead || _isChecking)
            Open(effect.Name, _look);
        else
            Open(effect.Name, _look with { Effects = _look.Effects.Append(new LetterEffect(effect, _tags, effect.Read(value))).ToArray() });

        return true;
    }

    private bool TryCheck(PluginTextTag tag, string value)
    {
        if (_isChecking && value is not null && TextFormatter.FindVariables(value).Any())
            return true;

        try
        {
            tag.Check(value, _checksFiles);
            return true;
        }
        catch (CommandException exception)
        {
            Report(exception.Message);
            return false;
        }
    }

    private void AddUnknown(string name, string value, Match tag)
    {
        bool isClosed = _source.IndexOf($"{{/{name}}}", tag.Index, StringComparison.Ordinal) >= 0;

        if (!isClosed)
            _characters.Append(string.IsNullOrEmpty(value) ? name : value);
    }

    private bool TryClose(string tag, string name, string value)
    {
        if (value is not null || !_openTags.TryPeek(out (string Name, TextLook OuterLook) open) || open.Name != name)
        {
            Report(_openTags.Any(openTag => openTag.Name == name)
                ? $"'{tag}' closes too early: '{{{_openTags.Peek().Name}}}' was opened later, so it has to be closed first."
                : $"'{tag}' has nothing to close.");
            return false;
        }

        EndRun();
        _look = open.OuterLook;
        _openTags.Pop();
        return true;
    }

    private bool TryAddStop(string value)
    {
        float? seconds = ParseNumber(value);

        if (value is not null && seconds is not > 0f)
        {
            Report("'{w}' needs a number of seconds, like '{w=0.5}', or nothing to wait for a click.");
            return false;
        }

        _stops.Add(new TextStop(_characters.Length, seconds));
        return true;
    }

    private void EndRun()
    {
        if (_characters.Length > _runStart)
            _runs.Add(new TextRun(_runStart, _characters.Length - _runStart, _look));

        _runStart = _characters.Length;
    }

    private void Report(string problem) => _problem ??= problem;

    private static string GetValue(Group value) => value.Success ? value.Value.Trim() : null;

    private static float? ParseNumber(string text)
    {
        return float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float number)
            ? number
            : null;
    }
}
