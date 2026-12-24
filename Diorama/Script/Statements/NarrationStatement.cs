namespace Diorama;

public sealed record NarrationStatement(LineId Id, int Line, string Text)
    : Statement(Id, Line);
