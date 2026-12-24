namespace Diorama.Editor;

public sealed record FileItem(string Title, string FileName, bool IsModified)
{
    public override string ToString() => IsModified ? $"{Title}  \u2022" : Title;
}
