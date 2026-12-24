namespace Diorama.Editor;

public sealed record LabelItem(string Name, int Line, bool IsUnused = false)
{
    public override string ToString() => Name;
}
