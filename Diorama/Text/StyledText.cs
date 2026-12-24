using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class StyledText
{
    public static readonly StyledText Empty = Plain("");

    public string Characters { get; }
    public IReadOnlyList<TextRun> Runs { get; }
    public IReadOnlyList<TextStop> Stops { get; }

    public StyledText(string characters, IReadOnlyList<TextRun> runs, IReadOnlyList<TextStop> stops)
    {
        Characters = characters;
        Runs = runs;
        Stops = stops;
    }

    public static StyledText Plain(string text) => Plain(text, TextLook.Normal);

    public static StyledText Plain(string text, TextLook look)
    {
        return new StyledText(text, new[] { new TextRun(0, text.Length, look) }, new List<TextStop>());
    }

    public static StyledText Parse(string text, TextTagRegistry tags = null) => TextTagParser.Parse(text, tags);

    public StyledText ToItalic()
    {
        TextRun[] runs = Runs.Select(run => run with { Look = run.Look with { IsItalic = true } }).ToArray();
        return new StyledText(Characters, runs, Stops);
    }

    public StyledText Append(StyledText other)
    {
        int offset = Characters.Length;

        return new StyledText(
            Characters + other.Characters,
            Runs.Concat(other.Runs.Select(run => run with { Start = run.Start + offset })).ToArray(),
            Stops.Concat(other.Stops.Select(stop => stop with { Index = stop.Index + offset })).ToArray()
        );
    }
}
