using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Rendering;

namespace Diorama.Editor;

public sealed class LineMarker : IBackgroundRenderer
{
    private readonly IBrush _fill;

    public IReadOnlyCollection<int> Lines { get; set; } = new HashSet<int>();
    public KnownLayer Layer => KnownLayer.Background;

    public LineMarker(Color fill)
    {
        _fill = new SolidColorBrush(fill);
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        textView.EnsureVisualLines();

        foreach (VisualLine line in textView.VisualLines.Where(line => Lines.Contains(line.FirstDocumentLine.LineNumber)))
            drawingContext.FillRectangle(_fill, new Rect(0, line.VisualTop - textView.ScrollOffset.Y, textView.Bounds.Width, line.Height));
    }
}
