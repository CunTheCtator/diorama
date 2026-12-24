namespace Diorama;

public readonly record struct TextRun(int Start, int Length, TextLook Look)
{
    public int End => Start + Length;
}
