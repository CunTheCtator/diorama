namespace Diorama;

public sealed record DialogueStatement(LineId Id, int Line, string Speaker, string Text, bool IsThought)
    : Statement(Id, Line)
{
    public string Voice { get; init; }
}
