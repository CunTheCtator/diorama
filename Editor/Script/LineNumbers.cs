using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace Diorama.Editor;

public sealed class LineNumbers : LineNumberMargin
{
    private const double RightGap = 18;
    private const double LeftGap = 10;
    private const int SmallestDigitCount = 3;

    private static readonly IBrush NumberBrush = new SolidColorBrush(Color.FromRgb(140, 140, 140));

    private readonly IBrush _currentBrush;
    private readonly IBrush _currentFill;

    public LineNumbers(IBrush currentBrush, Color currentFill)
    {
        _currentBrush = currentBrush;
        _currentFill = new SolidColorBrush(currentFill);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        int digitCount = (Document?.LineCount ?? 1).ToString(CultureInfo.InvariantCulture).Length;
        string widest = new('9', digitCount < SmallestDigitCount ? SmallestDigitCount : digitCount);
        return new Size(LeftGap + CreateText(widest, NumberBrush).Width + RightGap, 0);
    }

    public override void Render(DrawingContext drawingContext)
    {
        drawingContext.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        if (TextView is not { VisualLinesValid: true })
            return;

        foreach (VisualLine line in TextView.VisualLines)
        {
            int number = line.FirstDocumentLine.LineNumber;
            bool isCurrent = number == TextArea.Caret.Line;

            if (isCurrent)
                drawingContext.FillRectangle(_currentFill, new Rect(0, line.VisualTop - TextView.VerticalOffset, Bounds.Width, line.Height));

            FormattedText text = CreateText(number.ToString(CultureInfo.InvariantCulture), isCurrent ? _currentBrush : NumberBrush);
            double y = line.GetTextLineVisualYPosition(line.TextLines.First(), VisualYPosition.TextTop) - TextView.VerticalOffset;
            drawingContext.DrawText(text, new Point(Bounds.Width - RightGap - text.Width, y));
        }
    }

    private FormattedText CreateText(string text, IBrush brush) => new(
        text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(TextArea.FontFamily), TextArea.FontSize, brush);
}
