using AvaloniaEdit.Document;
using AvaloniaEdit.Indentation;

namespace Diorama.Editor;

public sealed class BlockIndentation : IIndentationStrategy
{
    public const string Step = "    ";

    public void IndentLine(TextDocument document, DocumentLine line)
    {
        if (line.PreviousLine is not DocumentLine previous)
            return;

        string previousText = document.GetText(previous);
        string indentation = previousText[..^previousText.TrimStart().Length];

        if (previousText.TrimEnd().EndsWith('{'))
            indentation += Step;

        document.Replace(TextUtilities.GetWhitespaceAfter(document, line.Offset), indentation);
    }

    public void IndentLines(TextDocument document, int beginLine, int endLine)
    {
    }
}
