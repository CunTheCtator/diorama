using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Diorama.Editor;

public sealed class WrappedLineProperties : TextParagraphProperties
{
    private readonly TextParagraphProperties _properties;

    public override FlowDirection FlowDirection => _properties.FlowDirection;
    public override TextAlignment TextAlignment => _properties.TextAlignment;
    public override double LineHeight => _properties.LineHeight;
    public override bool FirstLineInParagraph => false;
    public override TextRunProperties DefaultTextRunProperties => _properties.DefaultTextRunProperties;
    public override TextDecorationCollection TextDecorations => _properties.TextDecorations;
    public override TextWrapping TextWrapping => _properties.TextWrapping;
    public override double Indent => 0;
    public override double ParagraphIndent { get; }
    public override double DefaultIncrementalTab => _properties.DefaultIncrementalTab;
    public override double LetterSpacing => _properties.LetterSpacing;

    public WrappedLineProperties(TextParagraphProperties properties, double indent)
    {
        _properties = properties;
        ParagraphIndent = indent;
    }
}
