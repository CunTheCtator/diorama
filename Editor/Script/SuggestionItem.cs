using System;
using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;

namespace Diorama.Editor;

public sealed class SuggestionItem : ICompletionData
{
    public string Text { get; }
    public object Content => Text;
    public object Description => null;
    public IImage Image => null;
    public double Priority => 0;

    public SuggestionItem(string text)
    {
        Text = text;
    }

    public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
    {
        textArea.Document.Replace(completionSegment, Text);
    }
}
