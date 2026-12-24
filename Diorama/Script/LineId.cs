namespace Diorama;

public readonly record struct LineId(string Label, int Position)
{
    public const int LabelStart = -1;

    public override string ToString() => $"{Label}/{Position}";
}
