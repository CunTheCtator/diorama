namespace Diorama.Editor;

public sealed record SearchResult(string FileName, int Line, int Offset, int Length, string Before, string Match, string After)
{
    public string Place => $"{FileName}, line {Line}";
}
