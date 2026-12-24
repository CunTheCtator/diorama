using System;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Diorama.Editor;

using TextFormatter = Avalonia.Media.TextFormatting.TextFormatter;

public sealed class WrapIndentFormatter : TextFormatter
{
    private const double LargestWidthShare = 0.5;

    private readonly TextFormatter _formatter;

    private ITextSource _source;
    private TextLine _firstLine;

    public WrapIndentFormatter(TextFormatter formatter)
    {
        _formatter = formatter;
    }

    public override TextLine FormatLine(
        ITextSource textSource, int firstTextSourceIndex, double paragraphWidth, TextParagraphProperties paragraphProperties, TextLineBreak previousLineBreak = null)
    {
        if (paragraphProperties.FirstLineInParagraph || paragraphProperties.TextWrapping == TextWrapping.NoWrap)
            return _formatter.FormatLine(textSource, firstTextSourceIndex, paragraphWidth, paragraphProperties, previousLineBreak);

        if (firstTextSourceIndex == 0)
        {
            _source = textSource;
            _firstLine = _formatter.FormatLine(textSource, 0, paragraphWidth, paragraphProperties, previousLineBreak);
            return _firstLine;
        }

        double indent = textSource == _source ? MeasureIndent() : 0;

        if (indent > 0 && indent < paragraphWidth * LargestWidthShare)
            paragraphProperties = new WrappedLineProperties(paragraphProperties, indent);

        return _formatter.FormatLine(textSource, firstTextSourceIndex, paragraphWidth, paragraphProperties, previousLineBreak);
    }

    public override TextLine FormatLine(
        ITextSource textSource, int firstTextSourceIndex, double paragraphWidth, TextParagraphProperties paragraphProperties, TextLineBreak previousLineBreak, TextRunCache textRunCache)
    {
        return _formatter.FormatLine(textSource, firstTextSourceIndex, paragraphWidth, paragraphProperties, previousLineBreak, textRunCache);
    }

    private double MeasureIndent()
    {
        int length = 0;

        while (length < _firstLine.Length && _source.GetTextRun(length) is { Length: > 0 } run)
        {
            ReadOnlySpan<char> text = run.Text.Span;
            int spaceCount = text.Length - text.TrimStart().Length;
            length += spaceCount;

            if (spaceCount < run.Length)
                break;
        }

        return length < _firstLine.Length ? _firstLine.GetDistanceFromCharacterHit(new CharacterHit(length)) : 0;
    }
}
